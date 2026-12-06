# StandUp

StandUp is an offline break reminder for Windows. It starts with a 60-minute work interval and a 5-minute break. A compact widget shows the countdown during work, and a full-screen overlay shows it during breaks.

## Install

Open the [GitHub Releases page](https://github.com/rithickap19/StandUp/releases) for installers. The x64 installer supports Windows 10 22H2 and Windows 11 and installs for your Windows account.

1. Run the installer and choose your work interval, break length, and alert sound.
2. Select **Launch StandUp** on the Finish page. The countdown starts immediately.
3. Open the widget’s **Settings** to change your preferences. Hide the widget to keep StandUp running in the notification area.

The break overlay offers **Skip break**, **Add 2 minutes**, and **Mute sound**. You can turn off the overlay in Settings. Windows Focus Assist can hide the notification while the sound and overlay still work if enabled.

Upgrades preserve settings. To remove StandUp, open **Installed apps** in Windows and choose **Uninstall**. The uninstaller offers to remove your saved preferences and copied sound.

## Build and verify

Use the .NET SDK pinned in [global.json](global.json). Run `dotnet build -c Release -warnaserror` and `dotnet test -c Release`. See the [installer build instructions](installer/README.md) for Inno Setup and Authenticode signing.

The [Windows test plan](07-TEST-PLAN.md) and [performance budgets](05-PERFORMANCE.md) define the production release checks. Unsigned artifacts are for internal testing and may trigger Windows SmartScreen.

## License

StandUp's source code and original assets are available under the [MIT License](LICENSE). The installer includes the separate license and notice files for the bundled .NET runtime.
