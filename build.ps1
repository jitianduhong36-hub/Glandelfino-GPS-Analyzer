param(
    [string]$OutputDirectory = 'dist',
    [switch]$SelfContained
)
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_HOME = Join-Path $PSScriptRoot '.build-home'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$oldAppData = $env:APPDATA
$env:APPDATA = Join-Path $PSScriptRoot '.build-home/AppData'
$env:NUGET_PACKAGES = Join-Path $PSScriptRoot '.build-home/packages'
Push-Location $PSScriptRoot
try {
    $restoreArgs = @('restore', 'app/FormulaPpk.csproj', '--configfile', 'NuGet.Config')
    if ($SelfContained) { $restoreArgs += @('-r', 'win-x64') }
    & dotnet @restoreArgs
    if ($LASTEXITCODE -ne 0) { throw 'Restore failed' }
    $publishArgs = @('publish', 'app/FormulaPpk.csproj', '-c', 'Release', '--no-restore', '-o', $OutputDirectory)
    if ($SelfContained) {
        $publishArgs += @('-r', 'win-x64', '--self-contained', 'true', '-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true', '-p:DebugType=None')
    }
    & dotnet @publishArgs
    if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'README.md') -Destination (Join-Path $OutputDirectory 'README.md') -Force
} finally { $env:APPDATA = $oldAppData; Pop-Location }
