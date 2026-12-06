# AGENTS.md — StandUp (native Windows, C# / .NET)

> **Every agent reads this file first**, then the documents in `docs/` in numerical order.
> This file holds the rules that apply to every task. If a task prompt conflicts with this file, stop and ask.

**Working title:** StandUp (rename later). Product name, assembly name and installer `AppName` must each be defined in exactly one place (see `docs/02-ARCHITECTURE.md` §3).

---

## 1. Product in one paragraph

StandUp is a tiny Windows desktop widget that reminds the user to stand up and rest. Every **interval** (default **60 min**) it starts a **break** (default **5 min**) with a sound and a Windows notification. The widget is small (about 260×64 px), shows a countdown and a pause button, opens a settings panel on demand, and goes to the system tray when minimized. It ships as a single per-user **installer `.exe`** whose wizard lets the user set the interval, break length and an optional alert sound. **Low memory use is a headline feature**, not a nice-to-have.

## 2. Non-negotiable rules

| # | Rule | Why |
|---|------|-----|
| R1 | **Memory is a feature.** The budgets in `docs/05-PERFORMANCE.md` are release gates. | Core promise of the product |
| R2 | **`StandUp.Core` owns all logic** (timer state machine, settings model/validation, formatting). Forms contain no business logic. | Testable, UI can be disposed at any time |
| R3 | **No polling.** The engine uses one one-shot timer aimed at the next deadline. The only periodic timer is a 1 Hz UI repaint timer that exists **only while the widget is visible**. | CPU, battery, wake-ups |
| R4 | **Hidden = disposed.** When the widget goes to the tray (default `LowMemoryMode`), the Form is disposed, then GC + working-set trim run. | Biggest single memory saving |
| R5 | **Fully offline.** No `HttpClient`, no `System.Net.*`, no telemetry, no auto-update in v1. | Privacy, memory, simplicity |
| R6 | **Works with zero config.** Missing, corrupt or partial settings fall back to defaults. Never crash on bad input. | Reliability |
| R7 | **Least privilege.** Per-user install, no admin, no service, no scheduled task. Writes only to the install dir, `%LOCALAPPDATA%\StandUp\`, and one `HKCU\...\Run` value. | Trust, security |
| R8 | **Contracts are frozen.** The public interfaces in `StandUp.Core` and the settings JSON schema change only by editing `docs/02-ARCHITECTURE.md` in the same PR. | Parallel agents stay compatible |
| R9 | **Docs are code.** Behavior change ⇒ doc change in the same PR. | Avoid drift |
| R10 | **No new NuGet package without written approval** (see allow-list, `docs/02` §11). | Memory, attack surface |

## 3. Locked technology

| Area | Choice |
|------|--------|
| Language / runtime | **C# 14 on .NET 10 (LTS)** — verify the current LTS before starting and pin it in `global.json` |
| UI | **Windows Forms** (code-only, no designer files), standard controls with flat styling |
| Packaging of the app | `win-x64`, **self-contained**, ReadyToRun, **not** single-file |
| Installer | **Inno Setup 6** script `installer/StandUp.iss` (per-user, custom wizard page) |
| Tests | **xUnit** + `Microsoft.Extensions.TimeProvider.Testing` (`FakeTimeProvider`) |
| CI | GitHub Actions, `windows-latest` |
| Audio | Windows MCI via P/Invoke (`winmm.dll`); pre-approved fallback: NAudio (see `docs/02` D7) |
| Notifications | `NotifyIcon.ShowBalloonTip` (renders as a Windows toast on Win 10/11) |
| Persistence | `System.Text.Json` with **source generation** → `%LOCALAPPDATA%\StandUp\settings.json` |

## 4. Banned without written approval

- WPF, WinUI 3 / Windows App SDK, .NET MAUI, UWP, Electron, Tauri, WebView2, CEF, any web-tech UI
- TypeScript, Node, Rust, or any non-C# code in the shipped app (installer scripting in Inno Setup Pascal and build scripts in PowerShell are the only exceptions)
- UI kits (Guna, MaterialSkin, DevExpress…), MVVM frameworks, DI containers, MediatR, AutoMapper
- Newtonsoft.Json, reflection-based serialization, `Regex` on startup paths, `HttpClient`, WinRT projections
- `Thread.Sleep` / `Task.Delay` loops used as ticking mechanisms
- Per-second LINQ or string-concatenation garbage in any hot path

## 5. Repository layout (target)

```
StandUp/
├─ AGENTS.md
├─ docs/                          # 01-PRD … 08-AGENT-PROMPTS
├─ StandUp.sln  global.json  Directory.Build.props  .editorconfig
├─ src/
│  ├─ StandUp.Core/               # net10.0 — NO UI, NO Windows-only APIs
│  │  ├─ Engine/    ITimerEngine.cs  TimerEngine.cs  TimerSnapshot.cs  EngineTiming.cs  Phase.cs
│  │  ├─ Settings/  AppSettings.cs  SettingsValidator.cs  SettingsJsonContext.cs  ISettingsStore.cs  InstallSeed.cs
│  │  └─ Formatting/ TimeFormat.cs
│  └─ StandUp.App/                # net10.0-windows — WinForms, WinExe
│     ├─ Program.cs  TrayApplicationContext.cs  WindowCoordinator.cs
│     ├─ Ui/        WidgetForm.cs  SettingsPanel.cs  Theme.cs  Glyphs.cs
│     ├─ Platform/  AudioPlayer.cs  Autostart.cs  SingleInstance.cs  PowerSessionEvents.cs
│     │             MemoryTrimmer.cs  NativeMethods.cs  AppPaths.cs  FileSettingsStore.cs  Log.cs
│     ├─ Services/  AlertService.cs
│     ├─ Resources/ app.ico  tray-working.ico  tray-break.ico  tray-paused.ico  default-chime.wav
│     └─ app.manifest
├─ tests/
│  ├─ StandUp.Core.Tests/
│  └─ StandUp.App.Tests/          # optional smoke tests
├─ installer/    StandUp.iss  README.md
├─ scripts/      build.ps1  measure-memory.ps1
└─ .github/workflows/ci.yml
```

## 6. Commands

```powershell
dotnet restore
dotnet build -c Release -warnaserror
dotnet test -c Release
dotnet run --project src/StandUp.App                       # run the app
dotnet publish src/StandUp.App -c Release -r win-x64 --self-contained -p:PublishReadyToRun=true -o publish
iscc installer\StandUp.iss /DAppVersion=1.0.0              # builds the installer from .\publish
pwsh scripts/measure-memory.ps1 -ExePath .\publish\StandUp.exe -BudgetMB 40
```

## 7. Coding standards

- `Nullable` enabled, `TreatWarningsAsErrors`, built-in .NET analyzers at `latest-recommended`. File-scoped namespaces, `sealed` by default, records for immutable data, `readonly` where possible.
- **Code-only WinForms**: no `.Designer.cs`, no `.resx` other than none (icons are embedded files). Cache `Font`/`Brush`/`Pen`; dispose every GDI object and every `Form`/`Control` you create.
- No `async void` except event handlers. No empty `catch`. Errors are logged through `Log` (warn+ in Release) and the app continues.
- Public types in `StandUp.Core` carry XML doc comments. Core never references `System.Windows.Forms`, `Microsoft.Win32`, or `System.Drawing`.
- All time comes from an injected `TimeProvider`; never call `DateTime.Now`/`UtcNow` directly in Core.
- Unsubscribe from static events (`SystemEvents.*`) on exit; they are a classic leak.

## 8. Working agreements

1. Work **one milestone at a time** (`docs/06-DEVELOPMENT-PLAN.md`). Branch: `feat/m3-widget-form`. Conventional commits (`feat:`, `fix:`, `perf:`, `docs:`, `test:`).
2. Every PR description has: **What**, **How tested**, **Memory/CPU impact** (measured numbers if the PR touches engine, window lifecycle, UI weight, or dependencies), **Docs updated**.
3. Keep PRs small (< 600 changed lines excluding lockfiles and generated files).
4. **Stop and ask** (do not guess) when: a requirement is ambiguous, a Core interface must change, a budget cannot be met, a banned dependency seems necessary, or Windows/.NET/Inno behavior differs from the docs. Record the finding in the PR.
5. Code samples in these docs are **sketches**. Verify every API against current Microsoft and Inno Setup documentation and compile it before relying on it.

## 9. Definition of Done (every task)

- [ ] Acceptance criteria met and referenced by ID (FR-xx, US-xx, TC-xx)
- [ ] `dotnet build -warnaserror` and `dotnet test` green
- [ ] No new package/dependency without approval; publish size and memory within `docs/05` budgets
- [ ] Manual check on real Windows for anything touching windows, tray, audio, notifications, power events or the installer
- [ ] Docs and contracts updated; no TODOs without a linked issue

## 10. Glossary

- **Interval / work phase:** time until the next break (default 60 min).
- **Break:** rest period (default 5 min).
- **Snapshot:** immutable `TimerSnapshot` describing engine state for the UI.
- **Tray-only state:** app running with no Form alive; only the tray icon, engine timer and hidden message window exist.
- **Seed file:** `install-seed.json` written by the installer, consumed once by the app on first run.
