<#
.SYNOPSIS
    Builds the Windows app and starts it in test mode: separate data folder, no sync (T-059).

.DESCRIPTION
    Sets HOMEUTILITIES_TEST_DATA (and HOMEUTILITIES_TEST_SAMPLE / _LANGUAGE) for the started process only, so the real data
    of the app is never opened. Works in Windows PowerShell 5.1 and PowerShell 7.

.PARAMETER DataFolder
    The test data folder. Default: <repository>\.testdata\default

.PARAMETER Sample
    Fill an empty test database with invented data (nothing happens when there are properties).

.PARAMETER Reset
    Delete the test folder first. Only a folder that the app created as a test folder is deleted.

.PARAMETER Configuration
    Build configuration. Default: Release.

.PARAMETER NoBuild
    Start the last build.

.PARAMETER Language
    ru or en; without it the test folder keeps its last language.
#>
[CmdletBinding()]
param(
    [string]$DataFolder,
    [switch]$Sample,
    [switch]$Reset,
    [string]$Configuration = 'Release',
    [switch]$NoBuild,
    [ValidateSet('ru', 'en')][string]$Language
)

$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent $PSScriptRoot
$appProject = Join-Path $repo 'src\HomeUtilities.App\HomeUtilities.App.csproj'
$framework = 'net10.0-windows10.0.19041.0'
$markerName = '.homeutilities-test-data'

function Stop-Script([string]$Message) {
    Write-Host "ERROR: $Message" -ForegroundColor Red
    exit 1
}

if (-not $DataFolder) { $DataFolder = Join-Path $repo '.testdata\default' }
# Relative paths are relative to the current PowerShell location.
$DataFolder = [System.IO.Path]::GetFullPath($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($DataFolder))

if ($Reset -and (Test-Path -LiteralPath $DataFolder)) {
    $marker = Join-Path $DataFolder $markerName
    if (-not (Test-Path -LiteralPath $marker -PathType Leaf)) {
        Stop-Script "-Reset: '$DataFolder' has no $markerName file, so it is not a test folder. Nothing was deleted."
    }
    # The marker goes last: after a failed delete (the test app is still open) -Reset can be repeated.
    Get-ChildItem -LiteralPath $DataFolder -Force | Where-Object { $_.Name -ne $markerName } |
        ForEach-Object { Remove-Item -LiteralPath $_.FullName -Recurse -Force }
    Remove-Item -LiteralPath $DataFolder -Recurse -Force
}

if (-not $NoBuild) {
    & dotnet build $appProject -f $framework -c $Configuration
    if ($LASTEXITCODE -ne 0) { Stop-Script "The build failed (exit code $LASTEXITCODE)." }
}

$target = & dotnet msbuild $appProject "-getProperty:TargetPath" "-p:TargetFramework=$framework" "-p:Configuration=$Configuration"
if ($LASTEXITCODE -ne 0) { Stop-Script 'The output folder of the build could not be read.' }
$exe = [System.IO.Path]::ChangeExtension(([string]$target).Trim(), '.exe')
if (-not (Test-Path -LiteralPath $exe)) { Stop-Script "The app was not found: $exe (run without -NoBuild)." }

# The app is started through the shell, so that it does not inherit the output handles of this script (a caller that reads
# the output would otherwise wait until the app is closed). It takes over the variables of this process, which are
# restored right after the start.
$variables = @{
    HOMEUTILITIES_TEST_DATA     = $DataFolder
    HOMEUTILITIES_TEST_SAMPLE   = $(if ($Sample) { '1' })
    HOMEUTILITIES_TEST_LANGUAGE = $Language
}
$previous = @{}
foreach ($name in $variables.Keys) { $previous[$name] = [Environment]::GetEnvironmentVariable($name) }
try {
    foreach ($name in $variables.Keys) { [Environment]::SetEnvironmentVariable($name, $variables[$name]) }
    $process = Start-Process -FilePath $exe -WorkingDirectory (Split-Path -Parent $exe) -PassThru
} finally {
    foreach ($name in $previous.Keys) { [Environment]::SetEnvironmentVariable($name, $previous[$name]) }
}

if ($process.WaitForExit(3000) -and $process.ExitCode -ne 0) {
    Stop-Script "The app ended with exit code $($process.ExitCode). See $env:TEMP\homeutilities-test-refused.log"
}

Write-Host "Started the test app, process id $($process.Id)." -ForegroundColor Green
Write-Host "Test data folder: $DataFolder"
