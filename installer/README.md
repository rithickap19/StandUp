# StandUp installer

Install the .NET SDK pinned in [global.json](../global.json) and [Inno Setup 6](https://jrsoftware.org/inno-setup/downloads). From the repository root, run:

```powershell
powershell -NoProfile -File scripts/build.ps1
```

The build publishes the x64 app, compiles `installer\StandUp.iss`, and writes the installer and SHA-256 file under `dist\`. The version comes from `Directory.Build.props`. Use `-IsccPath` if the compiler is installed in a custom location. The Windows CI build installs the pinned Inno compiler and uploads the same artifacts.

The installer includes StandUp's MIT license and the upstream license and notice files from the resolved .NET runtime packs.

The unsigned installer is for internal testing. To build with a trusted certificate and private key in the current user's Windows certificate store, use the certificate thumbprint, the Windows SDK SignTool path, and your provider's RFC 3161 timestamp URL:

```powershell
.\scripts\build.ps1 -SignerThumbprint $thumbprint -SignToolPath $signTool -TimestampUrl $timestampUrl
```

The build signs the app before packaging it, signs the installer and uninstaller through Inno Setup, and verifies that the app and installer have trusted, timestamped signatures before writing the checksum. For a managed signing service, configure its client as Inno's `standup` SignTool and verify the same signatures before publishing.

Silent example:

```powershell
.\dist\StandUp-Setup-0.1.1.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /Interval=45 /Break=10 /Autostart=0
```

The installer preserves saved settings on upgrade. Use **Installed apps** in Windows to uninstall it. The uninstall prompt defaults to keeping settings and the copied custom sound. Silent uninstall keeps data.
