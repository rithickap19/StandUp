# StandUp installer

Install the .NET SDK pinned in [global.json](../global.json) and [Inno Setup 6](https://jrsoftware.org/inno-setup/downloads). From the repository root, run:

```powershell
powershell -NoProfile -File scripts/build.ps1
```

The build publishes the x64 app, compiles `installer\StandUp.iss`, and writes the installer and SHA-256 file under `dist\`. The version comes from `Directory.Build.props`. Use `-IsccPath` if the compiler is installed in a custom location. The Windows CI build installs the pinned Inno compiler and uploads the same artifacts.

The unsigned installer is for internal testing. Public builds require signing both the published app and installer using a trusted certificate and a timestamp service. Sign the app before compiling the installer, then pass `/DSignInstaller` and configure the `standup` Inno SignTool for the final installer and uninstaller.

Silent example:

```powershell
.\dist\StandUp-Setup-0.1.1.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /Interval=45 /Break=10 /Autostart=0
```

The installer preserves saved settings on upgrade. Use **Installed apps** in Windows to uninstall it. The uninstall prompt defaults to keeping settings and the copied custom sound. Silent uninstall keeps data.
