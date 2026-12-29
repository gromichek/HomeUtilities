<#
.SYNOPSIS
    Builds the Android app and starts it on the sessions' own virtual device HomeUtilitiesTest (T-064).

.DESCRIPTION
    Starts the virtual device when it is not running (and creates it when it does not exist), builds Debug for Android,
    installs and starts the app, and prints the serial of the device. Every adb command that changes something names this
    device, after it has answered that it is HomeUtilitiesTest: other emulators, phones and tablets are never touched.
    Runs only in a clone with testonly.marker and without secrets.json and signing.props.
    The last output line is the serial. Works in Windows PowerShell 5.1 and PowerShell 7.

    The Android SDK with the packages "emulator" and "system-images;android-36;default;x86_64" must be installed.

.PARAMETER NoBuild
    Install and start the last build.

.PARAMETER Reset
    Clear the data of the app on this device before it is started.

.PARAMETER Screenshot
    Only save the screen of the running device into this PNG file: nothing is built, installed or restarted.
#>
[CmdletBinding()]
param(
    [switch]$NoBuild,
    [switch]$Reset,
    [string]$Screenshot
)

$ErrorActionPreference = 'Stop'

$deviceName = 'HomeUtilitiesTest'
$package = 'io.github.gromichek.homeutilities'
$image = 'system-images;android-36;default;x86_64'
$framework = 'net10.0-android'
$repo = Split-Path -Parent $PSScriptRoot
$appFolder = Join-Path $repo 'src\HomeUtilities.App'
$appProject = Join-Path $appFolder 'HomeUtilities.App.csproj'

function Stop-Script([string]$Message) {
    Write-Host "ERROR: $Message" -ForegroundColor Red
    exit 1
}

# Runs a program and returns its output lines. Windows PowerShell turns redirected error output into a terminating error
# when the preference is Stop, so it is relaxed for the call.
function Invoke-Tool([string]$Path, [string[]]$Arguments) {
    $ErrorActionPreference = 'Continue'
    & $Path @Arguments 2>&1 | ForEach-Object { "$_" }
}

function Invoke-Device([string]$Serial, [string[]]$Arguments) {
    Invoke-Tool $adb (@('-s', $Serial) + $Arguments)
}

function Get-DeviceName([string]$Serial) {
    [string](Invoke-Device $Serial @('emu', 'avd', 'name') | Select-Object -First 1)
}

function Get-TestDeviceSerial {
    foreach ($line in (Invoke-Tool $adb @('devices'))) {
        if ($line -match '^(emulator-\d+)\s' -and (Get-DeviceName $Matches[1]).Trim() -eq $deviceName) {
            return $Matches[1]
        }
    }
}

function Wait-Until([scriptblock]$Condition, [int]$Seconds, [string]$What) {
    $end = (Get-Date).AddSeconds($Seconds)
    while (-not (& $Condition)) {
        if ((Get-Date) -gt $end) { Stop-Script "Timed out after $Seconds s: $What." }
        Start-Sleep -Seconds 2
    }
}

function Wait-Boot([string]$Serial) {
    Wait-Until {
        ([string](Invoke-Device $Serial @('shell', 'getprop', 'sys.boot_completed'))).Trim() -eq '1' -and
        ([string](Invoke-Device $Serial @('shell', 'pm', 'path', 'android'))) -like 'package:*'
    } 300 "$Serial has not finished booting"
}

if (-not (Test-Path -LiteralPath (Join-Path $appFolder 'testonly.marker'))) {
    Stop-Script "This clone has no src\HomeUtilities.App\testonly.marker. The script runs only in a test clone."
}
foreach ($private in 'secrets.json', 'signing.props') {
    if (Test-Path -LiteralPath (Join-Path $appFolder $private)) {
        Stop-Script "src\HomeUtilities.App\$private exists. A test clone has no Google client and no release key."
    }
}

$sdk = @($env:ANDROID_HOME, $env:ANDROID_SDK_ROOT, "${env:ProgramFiles(x86)}\Android\android-sdk", "$env:LOCALAPPDATA\Android\Sdk") |
    Where-Object { $_ -and (Test-Path -LiteralPath (Join-Path $_ 'platform-tools\adb.exe')) } | Select-Object -First 1
if (-not $sdk) { Stop-Script 'The Android SDK was not found (set ANDROID_HOME).' }
$adb = Join-Path $sdk 'platform-tools\adb.exe'

if ($Screenshot) {
    $serial = Get-TestDeviceSerial
    if (-not $serial) { Stop-Script "$deviceName is not running." }
    $file = [System.IO.Path]::GetFullPath($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Screenshot))
    $null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $file)
    # Saved on the device and pulled: a redirect in Windows PowerShell would damage the binary data.
    $null = Invoke-Device $serial @('shell', 'screencap', '-p', '/sdcard/test-screen.png')
    $output = Invoke-Device $serial @('pull', '/sdcard/test-screen.png', $file)
    if ($LASTEXITCODE -ne 0) { Stop-Script "The screenshot was not saved: $output" }
    Write-Output $file
    exit 0
}

$serial = Get-TestDeviceSerial
if (-not $serial) {
    $emulator = Join-Path $sdk 'emulator\emulator.exe'
    if (-not (Test-Path -LiteralPath $emulator)) { Stop-Script "The package 'emulator' is not installed in $sdk." }

    $avdHome = $env:ANDROID_AVD_HOME
    if (-not $avdHome) { $avdHome = Join-Path $env:USERPROFILE '.android\avd' }
    $config = Join-Path $avdHome "$deviceName.avd\config.ini"
    if (-not (Test-Path -LiteralPath $config)) {
        if (-not (Test-Path -LiteralPath (Join-Path $sdk ($image -replace ';', '\')))) {
            Stop-Script "The package '$image' is not installed in $sdk."
        }
        if (-not $env:JAVA_HOME) {
            $env:JAVA_HOME = Get-ChildItem "$env:ProgramFiles\Android\openjdk" -Directory -ErrorAction SilentlyContinue |
                Sort-Object Name | Select-Object -Last 1 -ExpandProperty FullName
        }
        Write-Host "Creating the virtual device $deviceName."
        $avdManager = Join-Path $sdk 'cmdline-tools\latest\bin\avdmanager.bat'
        # With a device profile avdmanager asks nothing (an answer piped from Windows PowerShell 5.1 can arrive damaged).
        $ErrorActionPreference = 'Continue'
        & $avdManager create avd --name $deviceName --package $image --device medium_phone | Out-Host
        $ErrorActionPreference = 'Stop'
        if (-not (Test-Path -LiteralPath $config)) { Stop-Script 'The virtual device was not created.' }

        # A phone of 400 x 900 dp.
        $settings = [ordered]@{
            'hw.lcd.width'      = '1080'
            'hw.lcd.height'     = '2430'
            'hw.lcd.density'    = '432'
            'hw.ramSize'        = '3072'
            'hw.gpu.enabled'    = 'yes'
            'hw.gpu.mode'       = 'auto'
            'skin.name'         = '1080x2430'
            'skin.path'         = '1080x2430'
            'showDeviceFrame'   = 'no'
        }
        $lines = @(Get-Content -LiteralPath $config | Where-Object { -not $settings.Contains(($_ -split '=')[0].Trim()) })
        $lines += $settings.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" }
        [System.IO.File]::WriteAllLines($config, [string[]]$lines)
    }

    # A free pair of console and adb ports; the serial follows from the console port.
    $used = [System.Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners().Port
    $port = 5580..5680 | Where-Object { $_ % 2 -eq 0 -and $used -notcontains $_ -and $used -notcontains ($_ + 1) } |
        Select-Object -First 1
    $serial = "emulator-$port"

    Write-Host "Starting $deviceName as $serial."
    $env:ANDROID_SDK_ROOT = $sdk
    # Started through the shell (no redirection), so that it does not keep the output handles of this script.
    $process = Start-Process -FilePath $emulator -ArgumentList '-avd', $deviceName, '-port', $port, '-no-snapshot', '-no-boot-anim' -PassThru
    Write-Host "Emulator process id $($process.Id)."
    Wait-Until {
        if ($process.HasExited) { Stop-Script 'The emulator ended. Start it by hand to see why.' }
        (Get-DeviceName $serial).Trim() -eq $deviceName
    } 120 "$serial does not answer as $deviceName"
}
Wait-Boot $serial

# Russian system language, once: the image without Google services allows it as root.
if (([string](Invoke-Device $serial @('shell', 'getprop', 'persist.sys.locale'))).Trim() -ne 'ru-RU') {
    Write-Host 'Setting the system language to Russian.'
    $null = Invoke-Device $serial @('root')
    $null = Invoke-Device $serial @('wait-for-device')
    $null = Invoke-Device $serial @('shell', 'setprop persist.sys.locale ru-RU; setprop sys.boot_completed 0; stop; start')
    Wait-Boot $serial
}

if (-not $NoBuild) {
    # The assemblies are inside the APK: without fast deployment a plain "adb install" is enough.
    & dotnet build $appProject -f $framework -c Debug -p:EmbedAssembliesIntoApk=true "-p:AndroidSdkDirectory=$sdk" | Out-Host
    if ($LASTEXITCODE -ne 0) { Stop-Script "The build failed (exit code $LASTEXITCODE)." }
}
$apk = Join-Path $appFolder "bin\Debug\$framework\$package-Signed.apk"
if (-not (Test-Path -LiteralPath $apk)) { Stop-Script "The APK was not found: $apk (run without -NoBuild)." }

if ((Get-DeviceName $serial).Trim() -ne $deviceName) { Stop-Script "$serial is no longer $deviceName." }
$output = Invoke-Device $serial @('install', '-r', '-d', $apk)
if ($LASTEXITCODE -ne 0) { Stop-Script "The installation failed: $output" }

$null = Invoke-Device $serial @('shell', 'am', 'force-stop', $package)
if ($Reset) {
    $output = Invoke-Device $serial @('shell', 'pm', 'clear', $package)
    if ("$output" -notmatch 'Success') { Stop-Script "The app data was not cleared: $output" }
    Write-Host 'The app data on this device was cleared.'
}
$activity = Invoke-Device $serial @('shell', 'cmd', 'package', 'resolve-activity', '--brief',
    '-a', 'android.intent.action.MAIN', '-c', 'android.intent.category.LAUNCHER', $package) | Select-Object -Last 1
$output = Invoke-Device $serial @('shell', 'am', 'start', '-n', "$activity".Trim())
if ($LASTEXITCODE -ne 0 -or "$output" -match 'Error') { Stop-Script "The app was not started: $output" }

Write-Host "Started the app on $deviceName ($serial)." -ForegroundColor Green
Write-Output $serial
