[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$version = ([xml](Get-Content -LiteralPath (Join-Path $root 'Directory.Build.props') -Raw)).Project.PropertyGroup.Version
$setup = Join-Path $root "dist\StandUp-Setup-$version.exe"
$appDir = Join-Path $env:LOCALAPPDATA 'Programs\StandUp'
$dataDir = Join-Path $env:LOCALAPPDATA 'StandUp'
$settings = Join-Path $dataDir 'settings.json'
$seed = Join-Path $dataDir 'install-seed.json'
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'

if ((Test-Path -LiteralPath $appDir) -or (Test-Path -LiteralPath $dataDir)) {
    throw 'This smoke test requires a fresh Windows profile.'
}

function Invoke-Setup([string]$Arguments) {
    $process = Start-Process -FilePath $setup -ArgumentList $Arguments -PassThru -Wait -WindowStyle Hidden
    if ($process.ExitCode -ne 0) { throw "Setup exited with code $($process.ExitCode)." }
}

$chime = Join-Path $root 'publish\default-chime.wav'
$silent = '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART'
Invoke-Setup "$silent /Interval=45 /Break=10 /Sound=""$chime"" /Autostart=1"
if (!(Test-Path -LiteralPath $seed)) { throw 'Installer did not create a seed.' }
if (!(Test-Path -LiteralPath (Join-Path $dataDir 'sounds\custom-alert.wav'))) {
    throw 'Installer did not copy the custom sound.'
}

$command = Get-ItemPropertyValue -LiteralPath $runKey -Name 'StandUp'
if ($command -ne ('"' + (Join-Path $appDir 'StandUp.exe') + '" --autostart')) {
    throw 'Autostart command does not point to the installed app.'
}

$app = Start-Process -FilePath (Join-Path $appDir 'StandUp.exe') -ArgumentList '--autostart' -PassThru -WindowStyle Hidden
try {
    for ($attempt = 0; $attempt -lt 30 -and ((Test-Path -LiteralPath $seed) -or !(Test-Path -LiteralPath $settings)); $attempt++) {
        if ($app.HasExited) { throw "Installed app exited with code $($app.ExitCode)." }
        Start-Sleep -Milliseconds 500
    }

    if ((Test-Path -LiteralPath $seed) -or !(Test-Path -LiteralPath $settings)) {
        throw 'Installed app did not consume its installer seed.'
    }
    $before = Get-Content -LiteralPath $settings -Raw
    $preferences = $before | ConvertFrom-Json
    if ($preferences.intervalMinutes -ne 45 -or $preferences.breakMinutes -ne 10 -or
        $preferences.sound.customFileName -ne 'custom-alert.wav' -or !$preferences.startWithWindows) {
        throw 'Installed app did not retain the installer choices.'
    }

    Invoke-Setup "$silent /Interval=30 /Break=2 /Autostart=0"
    if (!$app.WaitForExit(5000) -or $app.ExitCode -ne 0) { throw 'Upgrade did not close the app cleanly.' }
    if ($before -ne (Get-Content -LiteralPath $settings -Raw)) { throw 'Upgrade rewrote settings.' }
    if ($command -ne (Get-ItemPropertyValue -LiteralPath $runKey -Name 'StandUp')) {
        throw 'Upgrade rewrote the startup command.'
    }
} finally {
    if (!$app.HasExited) { $app.Kill() }
    $app.Dispose()
}

$uninstaller = Get-ChildItem -LiteralPath $appDir -Filter 'unins*.exe' -File | Select-Object -First 1
if (!$uninstaller) { throw 'Uninstaller executable missing.' }
$process = Start-Process -FilePath $uninstaller.FullName -ArgumentList $silent -PassThru -Wait -WindowStyle Hidden
if ($process.ExitCode -ne 0) { throw "Uninstall exited with code $($process.ExitCode)." }
if ((Test-Path -LiteralPath (Join-Path $appDir 'StandUp.exe')) -or
    (Get-ItemProperty -LiteralPath $runKey -Name 'StandUp' -ErrorAction SilentlyContinue)) {
    throw 'Uninstall left behind the executable or startup value.'
}
if (!(Test-Path -LiteralPath $settings)) { throw 'Silent uninstall should preserve user settings.' }
'Installer smoke passed: per-user install, seed, custom sound, autostart, upgrade, and uninstall.'

