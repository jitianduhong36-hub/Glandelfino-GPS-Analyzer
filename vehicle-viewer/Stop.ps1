$ErrorActionPreference = 'Stop'
$pidFile = Join-Path $env:LOCALAPPDATA 'FormulaTelemetryStudio\server.pid.json'
if (!(Test-Path -LiteralPath $pidFile)) { Write-Host '起動中のビューアーはありません。'; exit }
$record = Get-Content -LiteralPath $pidFile -Raw | ConvertFrom-Json
$viewerProcess = Get-Process -Id $record.pid -ErrorAction SilentlyContinue
if ($viewerProcess) {
    $expectedStart = ([DateTimeOffset]$record.startedUtc).UtcDateTime
    if ($viewerProcess.Path -ne $record.node -or [Math]::Abs(($viewerProcess.StartTime.ToUniversalTime() - $expectedStart).TotalSeconds) -gt 3) { throw '別のプロセスの可能性があるため停止しませんでした。' }
    Stop-Process -Id $viewerProcess.Id
}
Remove-Item -LiteralPath $pidFile
Write-Host '解析ビューアーを停止しました。'
