param([switch]$NoBrowser)
$ErrorActionPreference = 'Stop'
$viewerRoot = $PSScriptRoot
$stateRoot = Join-Path $env:LOCALAPPDATA 'FormulaTelemetryStudio'
New-Item -ItemType Directory -Path $stateRoot -Force | Out-Null
$bundledNode = Join-Path $viewerRoot 'runtime\node.exe'
$nodeCommand = Get-Command node -ErrorAction SilentlyContinue
$nodePath = if (Test-Path -LiteralPath $bundledNode) { $bundledNode } elseif ($nodeCommand) { $nodeCommand.Source } else { Join-Path $env:USERPROFILE '.cache\codex-runtimes\codex-primary-runtime\dependencies\node\bin\node.exe' }
if (!(Test-Path -LiteralPath $nodePath)) { throw 'Node.js実行環境が見つかりません。インストーラーを再実行するか、Node.js 22以上をインストールしてください。' }
$viewerUrl = 'http://127.0.0.1:8766'
$running = $false
try { $health = Invoke-RestMethod "$viewerUrl/health" -TimeoutSec 2; $running = $health.app -eq 'formula-vehicle-viewer' } catch {}
if (!$running) {
    $env:FORMULA_TELEMETRY_STATE_DIR = $stateRoot
    Start-Process -FilePath $nodePath -ArgumentList @('"' + (Join-Path $viewerRoot 'server.mjs') + '"') -WorkingDirectory $viewerRoot -WindowStyle Hidden -RedirectStandardOutput (Join-Path $stateRoot 'server.log') -RedirectStandardError (Join-Path $stateRoot 'server-error.log') | Out-Null
    for ($attempt = 0; $attempt -lt 30; $attempt++) {
        Start-Sleep -Milliseconds 200
        try { $health = Invoke-RestMethod "$viewerUrl/health" -TimeoutSec 1; if ($health.app -eq 'formula-vehicle-viewer') { $running = $true; break } } catch {}
    }
}
if (!$running) { throw "起動できませんでした。$stateRoot\server-error.log を確認してください。" }
if (!$NoBrowser) { Start-Process $viewerUrl }
