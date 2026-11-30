param([string]$OutputDirectory = 'package')
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$packageRoot = Join-Path $root $OutputDirectory
$telemetryTarget = Join-Path $packageRoot 'TelemetryStudio'
$ppkTarget = Join-Path $packageRoot 'FormulaPpk'
$nodeFallback = Join-Path $env:USERPROFILE '.cache\codex-runtimes\codex-primary-runtime\dependencies\node\bin\node.exe'
$nodeCommand = Get-Command node -ErrorAction SilentlyContinue
$nodePath = if ($nodeCommand) { $nodeCommand.Source } else { $nodeFallback }
if (!(Test-Path -LiteralPath $nodePath)) { throw 'Node.js実行ファイルが見つかりません。Node.js 22 x64をインストールして再実行してください。' }
Remove-Item -LiteralPath $packageRoot -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Path $telemetryTarget -Force | Out-Null
& (Join-Path $root 'build.ps1') -OutputDirectory $ppkTarget -SelfContained
if ($LASTEXITCODE -ne 0) { throw 'PPK本体のビルドに失敗しました。' }
Copy-Item -LiteralPath (Join-Path $root 'vehicle-viewer\dist') -Destination (Join-Path $telemetryTarget 'dist') -Recurse -Force
Copy-Item -LiteralPath (Join-Path $root 'vehicle-viewer\server.mjs') -Destination $telemetryTarget -Force
Copy-Item -LiteralPath (Join-Path $root 'vehicle-viewer\Start.ps1') -Destination $telemetryTarget -Force
Copy-Item -LiteralPath (Join-Path $root 'vehicle-viewer\Start.cmd') -Destination $telemetryTarget -Force
Copy-Item -LiteralPath (Join-Path $root 'vehicle-viewer\Stop.ps1') -Destination $telemetryTarget -Force
Copy-Item -LiteralPath (Join-Path $root 'vehicle-viewer\Stop.cmd') -Destination $telemetryTarget -Force
New-Item -ItemType Directory -Path (Join-Path $telemetryTarget 'runtime') -Force | Out-Null
Copy-Item -LiteralPath $nodePath -Destination (Join-Path $telemetryTarget 'runtime\node.exe') -Force
Copy-Item -LiteralPath (Join-Path $root 'vehicle-viewer\README.md') -Destination (Join-Path $telemetryTarget 'README.md') -Force
Write-Host "配布用ファイルを作成しました: $packageRoot"

