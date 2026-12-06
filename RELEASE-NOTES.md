# StandUp 0.1.1

December 6, 2026 · Internal test build

StandUp is an offline break reminder for Windows. It defaults to 60 minutes of work followed by a 5-minute break. During work, a compact widget shows the countdown and can be hidden to the system tray.

## Changes since the previous test build

- Breaks show a full-screen countdown on every monitor by default. **Add 2 minutes** extends the current break and updates all displays.
- **Skip break** ends the break and stops the playing alert, including a custom sound.
- **Mute sound** stops the alert and silences the ending chime for the current break. The countdown continues and saved sound settings stay the same.

## Install or upgrade

Run `StandUp-Setup-0.1.1.exe` on Windows 10 22H2 or Windows 11 x64. Setup installs for your Windows account without administrator rights or a separate .NET installation.

On first install you can choose the reminder interval, break length, optional WAV or MP3 alert, and whether StandUp starts when you sign in. Upgrading keeps your saved settings and copied sound. The accompanying `.sha256` file contains the installer checksum.

This installer is unsigned and intended for internal testing. Windows SmartScreen may show a warning. The public release requires code signing.
