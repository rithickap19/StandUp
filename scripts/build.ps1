[CmdletBinding()]
param(
    [string]$IsccPath,
    [switch]$SkipPublish
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    if (!$SkipPublish) {
        dotnet publish src/StandUp.App -c Release -r win-x64 --self-contained -p:PublishReadyToRun=true -o publish
        if ($LASTEXITCODE -ne 0) { throw 'StandUp publish failed.' }
    }

    if (!$IsccPath) {
        $compiler = Get-Command ISCC.exe -ErrorAction SilentlyContinue
        if ($compiler) {
            $IsccPath = $compiler.Source
        } else {
            $IsccPath = @(
                (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
                (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe')
            ) | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
        }
    }

    if (!$IsccPath) { throw 'Inno Setup 6 was not found. Pass the ISCC.exe path using -IsccPath.' }

    $version = ([xml](Get-Content -LiteralPath 'Directory.Build.props' -Raw)).Project.PropertyGroup.Version
    $output = Join-Path $root "dist\StandUp-Setup-$version.exe"
    & $IsccPath '/Qp' "installer\StandUp.iss" "/DAppVersion=$version"
    if ($LASTEXITCODE -ne 0) { throw 'Inno Setup compilation failed.' }

    if ((Get-Item -LiteralPath $output).Length -gt 80MB) { throw 'Installer exceeds the 80 MB budget.' }
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $output).Hash
    "$hash  $([IO.Path]::GetFileName($output))" | Set-Content -LiteralPath "$output.sha256" -Encoding ascii
    Get-Item -LiteralPath $output, "$output.sha256"
} finally {
    Pop-Location
}
