[CmdletBinding()]
param(
    [string]$IsccPath,
    [ValidatePattern('^[a-fA-F0-9]{40}$')]
    [string]$SignerThumbprint,
    [string]$SignToolPath,
    [ValidatePattern('^https?://[a-zA-Z0-9.-]+(?::[0-9]+)?(?:/[a-zA-Z0-9._/-]*)?$')]
    [string]$TimestampUrl,
    [switch]$SkipPublish
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

function Assert-Signature([string]$Path) {
    $signature = Get-AuthenticodeSignature -LiteralPath $Path
    if ($signature.Status -ne 'Valid' -or
        $signature.SignerCertificate.Thumbprint -ne $SignerThumbprint -or
        !$signature.TimeStamperCertificate) {
        throw "Expected a trusted, timestamped signature from the selected signer on $Path."
    }
}

if ($SignerThumbprint) {
    if (!$SignToolPath -or !$TimestampUrl) {
        throw 'Signing requires -SignToolPath and -TimestampUrl.'
    }
    $SignToolPath = (Resolve-Path -LiteralPath $SignToolPath).Path
    if ($SignToolPath -match '[\$%!]') {
        throw 'Use a SignTool path without Inno Setup or command processor expansion characters.'
    }
    $certificate = Get-Item -LiteralPath "Cert:\CurrentUser\My\$SignerThumbprint" -ErrorAction SilentlyContinue
    if (!$certificate -or !$certificate.HasPrivateKey) {
        throw 'The selected signing certificate and private key are unavailable in the current user certificate store.'
    }
} elseif ($SignToolPath -or $TimestampUrl) {
    throw 'Provide -SignerThumbprint to enable signing.'
}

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
    $compilerArguments = @('/Qp', 'installer\StandUp.iss', "/DAppVersion=$version")
    if ($SignerThumbprint) {
        $app = Join-Path $root 'publish\StandUp.exe'
        & $SignToolPath sign /sha1 $SignerThumbprint /fd SHA256 /tr $TimestampUrl /td SHA256 $app
        if ($LASTEXITCODE -ne 0) { throw 'StandUp signing failed.' }
        Assert-Signature $app
        $compilerArguments += '/DSignInstaller'
        $compilerArguments += ('/Sstandup=$q{0}$q sign /sha1 {1} /fd SHA256 /tr {2} /td SHA256 $f' -f $SignToolPath, $SignerThumbprint, $TimestampUrl)
    }
    & $IsccPath @compilerArguments
    if ($LASTEXITCODE -ne 0) { throw 'Inno Setup compilation failed.' }

    if ($SignerThumbprint) { Assert-Signature $output }
    if ((Get-Item -LiteralPath $output).Length -gt 80MB) { throw 'Installer exceeds the 80 MB budget.' }
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $output).Hash
    "$hash  $([IO.Path]::GetFileName($output))" | Set-Content -LiteralPath "$output.sha256" -Encoding ascii
    Get-Item -LiteralPath $output, "$output.sha256"
} finally {
    Pop-Location
}
