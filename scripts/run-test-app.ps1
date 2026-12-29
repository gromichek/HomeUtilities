<#
.SYNOPSIS
    Builds the Windows app and starts it in test mode: separate data folder, no sync (T-059).

.DESCRIPTION
    Sets HOMEUTILITIES_TEST_DATA (and HOMEUTILITIES_TEST_SAMPLE / _LANGUAGE) for the started process only, so the real data
    of the app is never opened. Works in Windows PowerShell 5.1 and PowerShell 7.

.PARAMETER DataFolder
    The test data folder. Default: <repository>\.testdata\default

.PARAMETER Data
    none, sample or large: fill an empty test database with invented data (nothing happens when there are properties).
    large is the data set of the timing runs (T-060). Default: none.

.PARAMETER Sample
    Short form of -Data sample.

.PARAMETER Perf
    Timing run (T-060): the app goes through the scenarios by itself, writes the result into <data folder>\perf and quits.
    The script waits for it, prints the path of the .md file and returns the exit code of the app. Do not use the PC
    meanwhile.

.PARAMETER Repeat
    With -Perf: how often each step is run. Default: 5.

.PARAMETER ExePath
    Start this build (for example a publish output) instead of building. It must be a test-only build.

.PARAMETER Label
    With -Perf: a note written into the result, for example ReadyToRun.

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
    [ValidateSet('none', 'sample', 'large')][string]$Data = 'none',
    [switch]$Sample,
    [switch]$Perf,
    [ValidateRange(1, 50)][int]$Repeat = 5,
    [string]$ExePath,
    [string]$Label,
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

if ($Sample) {
    if ($Data -eq 'large') { Stop-Script '-Sample and -Data large exclude each other.' }
    $Data = 'sample'
}

if ($ExePath) {
    $ExePath = [System.IO.Path]::GetFullPath($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ExePath))
    # Only a test-only build refuses to start without test mode; any other build could open the real data.
    $assembly = [System.IO.Path]::ChangeExtension($ExePath, '.dll')
    if (-not (Test-Path -LiteralPath $assembly -PathType Leaf)) { Stop-Script "-ExePath: '$assembly' was not found." }
    $text = [System.Text.Encoding]::ASCII.GetString([System.IO.File]::ReadAllBytes($assembly))
    if (-not $text.Contains('TestOnlyBuild')) {
        Stop-Script "-ExePath: '$ExePath' is not a test-only build (built with testonly.marker)."
    }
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

if ($ExePath) {
    $exe = $ExePath
} else {
    if (-not $NoBuild) {
        & dotnet build $appProject -f $framework -c $Configuration
        if ($LASTEXITCODE -ne 0) { Stop-Script "The build failed (exit code $LASTEXITCODE)." }
    }

    $target = & dotnet msbuild $appProject "-getProperty:TargetPath" "-p:TargetFramework=$framework" "-p:Configuration=$Configuration"
    if ($LASTEXITCODE -ne 0) { Stop-Script 'The output folder of the build could not be read.' }
    $exe = [System.IO.Path]::ChangeExtension(([string]$target).Trim(), '.exe')
}

if (-not (Test-Path -LiteralPath $exe)) { Stop-Script "The app was not found: $exe (run without -NoBuild)." }

$commit = $null
if ($Perf) {
    $commit = [string](& git -C $repo rev-parse --short HEAD)
    if (& git -C $repo status --porcelain --untracked-files=no) { $commit += ' (with uncommitted changes)' }
}

# The app is started through the shell, so that it does not inherit the output handles of this script (a caller that reads
# the output would otherwise wait until the app is closed). It takes over the variables of this process, which are
# restored right after the start.
$variables = @{
    HOMEUTILITIES_TEST_DATA     = $DataFolder
    HOMEUTILITIES_TEST_SAMPLE   = $(if ($Data -eq 'sample') { '1' } elseif ($Data -eq 'large') { 'large' })
    HOMEUTILITIES_TEST_PERF     = $(if ($Perf) { "$Repeat" })
    HOMEUTILITIES_TEST_COMMIT   = $commit
    HOMEUTILITIES_TEST_LABEL    = $(if ($Perf -and $Label) { $Label })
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

# Reading the handle now keeps the exit code readable in Windows PowerShell 5.1.
$null = $process.Handle

if ($Perf) {
    $started = Get-Date
    Write-Host "Timing run, process id $($process.Id). Do not use the PC until it ends."
    # The app ends a stuck run itself after 5 minutes; creating the large data comes before that.
    if (-not $process.WaitForExit(600000)) {
        Stop-Process -Id $process.Id -Force
        Stop-Script 'The timing run did not end within 10 minutes and was stopped.'
    }

    $result = Get-ChildItem -LiteralPath (Join-Path $DataFolder 'perf') -Filter '*.md' -ErrorAction SilentlyContinue |
        Where-Object { $_.LastWriteTime -ge $started } | Sort-Object LastWriteTime | Select-Object -Last 1
    if (-not $result) { Stop-Script "The app ended with exit code $($process.ExitCode) and wrote no result." }
    Write-Host "Result: $($result.FullName)"
    exit $process.ExitCode
}

if ($process.WaitForExit(3000) -and $process.ExitCode -ne 0) {
    Stop-Script "The app ended with exit code $($process.ExitCode). See $env:TEMP\homeutilities-test-refused.log"
}

Write-Host "Started the test app, process id $($process.Id)." -ForegroundColor Green
Write-Host "Test data folder: $DataFolder"
