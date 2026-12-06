# 02 — Architecture (C# / .NET 10, Windows Forms)

Related: [PRD](01-PRD.md) · [UI/UX](03-UI-UX-SPEC.md) · [Installer](04-INSTALLER-SPEC.md) · [Performance](05-PERFORMANCE.md)

All code below is a **sketch**. Compile it, verify APIs against current docs, and keep the *contracts* (interfaces, schema, rules) intact. Contracts are frozen per AGENTS.md R8.

---

## 1. Architecture decision records (ADRs)

| ID | Decision | Alternatives considered | Reason |
|----|----------|------------------------|--------|
| D1 | **C# + .NET 10 LTS + Windows Forms** | WPF, WinUI 3, MAUI (heavier: more assemblies, composition/XAML engines); Win32 + Native AOT (lowest memory, but all UI hand-built) | WinForms is the lightest managed UI stack, has a first-class tray API (`NotifyIcon`), standard controls give UI Automation for free, and a 260×64 widget does not need more. Win32/AOT stays as the escape hatch in `05` §8. |
| D2 | **Two assemblies:** `StandUp.Core` (pure logic) + `StandUp.App` (Windows UI/platform) | Single project | Core is unit-testable with a fake clock, and the UI can be disposed and recreated without losing state. Parallel agents work against Core interfaces. |
| D3 | **Self-contained, ReadyToRun, `win-x64`, not single-file** | Framework-dependent or .NET Framework 4.8.1 | Zero prerequisites and no admin. ReadyToRun reduces JIT work and memory. The product owner accepted an installer up to 80 MB for v1. |
| D4 | **One-shot timer to next deadline**, UTC wall-clock deadlines; 1 Hz UI timer **only while the widget is visible** | Periodic 1 s tick everywhere | No wake-ups while in tray; correct after sleep because every wake re-reads the clock. |
| D5 | **Dispose the Form when hidden** (`LowMemoryMode`), then `GC` + working-set trim | Keep hidden Form alive | Forms, handles, GDI objects and managed UI state are released; only tray icon + engine remain. |
| D6 | **Inno Setup 6** for the installer | WiX (MSI/Burn; custom UI is heavy), NSIS, MSIX | Easy custom wizard pages in Pascal Script, per-user install, `{param:}` for silent install, `uninsdeletevalue` for clean autostart removal. |
| D7 | **Audio via MCI (`winmm.dll`)**; notifications via `NotifyIcon.ShowBalloonTip` | NAudio; WinRT `MediaPlayer`; WinRT toast library | Zero NuGet dependencies and no WinRT projection memory. **Pre-approved fallback:** NAudio (`WaveOutEvent` + `MediaFoundationReader`), loaded lazily, if MCI volume/format behavior is unreliable (decision gate in M5). |
| D8 | **JSON settings via `System.Text.Json` source generation** in `%LOCALAPPDATA%\StandUp\` | Registry, XML, reflection-based JSON | Human-readable, atomic write, no reflection-heavy serializer init. |

## 2. Runtime model

```
StandUp.exe (single process, one UI thread)
│
├─ UI thread (WinForms message loop, started by Application.Run(TrayApplicationContext))
│    ├─ TrayApplicationContext   owns NotifyIcon + ContextMenuStrip
│    ├─ SingleInstance          owns the mutex and hidden message window
│    ├─ WindowCoordinator        creates/disposes WidgetForm; position persistence; memory trim
│    ├─ WidgetForm (on demand)   compact view + lazily created SettingsPanel; 1 Hz repaint timer
│    └─ AlertService             audio (MCI) + balloon tips
│
├─ Engine timer callback (ThreadPool, one-shot)  → raises events → marshalled to UI thread
└─ Microsoft.Win32.SystemEvents (internal thread, built-in) → PowerModeChanged, SessionSwitch, TimeChanged
```

Rules: the engine is thread-safe (a lock around state, events raised **outside** the lock); the App layer marshals every engine event to the UI thread with a captured `SynchronizationContext` before touching any control.

## 3. Solution and project settings

Single source of naming: `Directory.Build.props` defines `Product`, `Company`, and `Version`. The App assembly takes its name from `Product`. The Inno script receives the version via `/DAppVersion=`.

`src/StandUp.App/StandUp.App.csproj` (excerpt):

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net10.0-windows</TargetFramework>
    <AssemblyName>$(Product)</AssemblyName>
    <UseWindowsForms>true</UseWindowsForms>
    <ApplicationHighDpiMode>PerMonitorV2</ApplicationHighDpiMode>
    <ApplicationManifest>app.manifest</ApplicationManifest>
    <ApplicationIcon>Resources\app.ico</ApplicationIcon>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>

    <!-- footprint -->
    <InvariantGlobalization>true</InvariantGlobalization>
    <SatelliteResourceLanguages>en</SatelliteResourceLanguages>
    <ConcurrentGarbageCollection>false</ConcurrentGarbageCollection>
    <ServerGarbageCollector>false</ServerGarbageCollector>
    <TieredPGO>false</TieredPGO>

    <!-- publish -->
    <RuntimeIdentifier>win-x64</RuntimeIdentifier>
    <SelfContained>true</SelfContained>
    <PublishReadyToRun>true</PublishReadyToRun>
    <PublishSingleFile>false</PublishSingleFile>
  </PropertyGroup>
  <PropertyGroup Condition="'$(Configuration)'=='Release'">
    <DebugType>none</DebugType>
  </PropertyGroup>
  <ItemGroup>
    <!-- GC compacts more aggressively; tune in M8 (0–9) -->
    <RuntimeHostConfigurationOption Include="System.GC.ConserveMemory" Value="5" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\StandUp.Core\StandUp.Core.csproj" />
    <Content Include="Resources\default-chime.wav" CopyToOutputDirectory="PreserveNewest" />
  </ItemGroup>
</Project>
```

`StandUp.Core.csproj`: `net10.0`, `Nullable` enabled, **no package or framework references beyond the shared framework**.

## 4. Core: timer engine (`StandUp.Core.Engine`)

### 4.1 Public contract (frozen)

```csharp
public enum Phase { Working, Break }

public sealed record EngineTiming(TimeSpan Interval, TimeSpan Break);

public sealed record TimerSnapshot(
    Phase Phase,
    bool IsPaused,
    DateTimeOffset? EndsAtUtc,    // null while paused
    TimeSpan Remaining,           // authoritative while paused; informational otherwise
    TimeSpan PhaseLength,         // for the progress line
    int CompletedBreaks);

public sealed class BreakEventArgs(TimeSpan lateness) : EventArgs
{
    public TimeSpan Lateness { get; } = lateness;   // how long after the deadline we actually fired
}

public interface ITimerEngine : IDisposable
{
    TimerSnapshot Snapshot { get; }
    event EventHandler<TimerSnapshot> SnapshotChanged;   // any state change
    event EventHandler<BreakEventArgs> BreakStarted;
    event EventHandler<BreakEventArgs> BreakEnded;

    void Start();
    void Pause();
    void Resume();
    void TogglePause();
    void SkipBreak();                       // Break -> Working (full interval)
    void AddTwoMinutesToBreak();            // Extends this break only (FR-15)
    void StartBreakNow();                   // Working -> Break
    void Restart();                         // -> Working (full interval)
    void ApplyTiming(EngineTiming timing);  // restarts the current work cycle (FR-31)
    void UpdateBreakLength(TimeSpan duration);  // changes future breaks only (FR-31)
    void NotifyAway(TimeSpan awayFor);      // lock/sleep ended after awayFor (FR-06)
    void NotifySystemResumed();             // re-evaluate against the wall clock now
}

// Constructed as: new TimerEngine(TimeProvider time, EngineTiming timing)
```

### 4.2 States and transitions

States: `Working`, `WorkingPaused`, `Break`, `BreakPaused`.

| From | Event | To | Side effects |
|------|-------|----|--------------|
| Working | deadline reached | Break (`now + Break`) | raise `BreakStarted` |
| Working | `StartBreakNow` | Break | raise `BreakStarted` |
| Working | `Pause` | WorkingPaused (`Remaining` frozen) | snapshot |
| WorkingPaused | `Resume` | Working (`now + Remaining`) | snapshot |
| Break | deadline reached | Working (`now + Interval`) | raise `BreakEnded`, `CompletedBreaks++` |
| Break | `SkipBreak` | Working (`now + Interval`) | snapshot (no `BreakEnded` alert) |
| Break or BreakPaused | `AddTwoMinutesToBreak` | Same phase and pause state, with two additional minutes | Update snapshot and re-arm only if running |
| Break | `Pause` / BreakPaused `Resume` | as above | snapshot |
| any | `Restart` | Working (`now + Interval`), unpaused | snapshot |
| any | `ApplyTiming` | Working restarted with new interval (paused stays paused with `Remaining = Interval`) | snapshot |
| any | `UpdateBreakLength` | Same phase and countdown | Next break uses the new length |

### 4.3 Scheduling rules

1. Deadlines are stored as **UTC `DateTimeOffset`** from `TimeProvider.GetUtcNow()`.
2. Exactly **one** `ITimer` created with `TimeProvider.CreateTimer`, one-shot; re-armed after every transition. Never periodic.
3. On every callback **re-read the clock**: if `now < deadline`, re-arm for the remaining time (timer fired early or clock moved); if `now >= deadline`, transition and compute `lateness = now - deadline`.
4. Paused states have **no armed timer**.
5. Events are raised after releasing the lock; handlers must not call back synchronously into engine methods that re-enter the lock.
6. The engine never reads `DateTime.Now`, never uses `Thread.Sleep`, never allocates per second.
7. If a pause freezes zero remaining time, resuming completes that phase immediately. A clock rollback beyond the platform timer's maximum delay uses a one-shot capped at that maximum and rechecks the deadline on wake.

### 4.4 Away / sleep rules (FR-04, FR-06)

- `NotifySystemResumed()`: re-run rule 3 immediately.
- `NotifyAway(awayFor)` is called by the App layer on unlock/resume with the time the PC was locked/asleep.
  - If `awayFor >= Break` (current timing): treat as a break taken → `Working` with a fresh full interval, **no `BreakStarted` alert**; if currently in `Break` → `Working` fresh, no end alert.
  - Otherwise: normal rule 3 processing (a work deadline that passed while away triggers `BreakStarted` with its `lateness`).
- **Alert freshness:** `BreakStarted` always alerts. `BreakEnded` alerts **only if `Lateness <= 10 s`**. (Enforced in `AlertService`, tested in Core via `Lateness` values.)

## 5. Core: settings (`StandUp.Core.Settings`)

### 5.1 Model (frozen schema, `schemaVersion = 1`)

```csharp
public enum ThemeMode { System, Light, Dark }
public enum SoundSource { Default, Custom }

public sealed record SoundSettings
{
    public bool Enabled { get; init; } = true;
    public SoundSource Source { get; init; } = SoundSource.Default;
    public string? CustomFileName { get; init; }      // file name only, inside %LOCALAPPDATA%\StandUp\sounds\
    public int Volume { get; init; } = 80;            // 0..100
}

public sealed record WindowPlacement { public int? X { get; init; } public int? Y { get; init; } } // virtual-screen px

public sealed record AppSettings
{
    public int SchemaVersion { get; init; } = 1;
    public int IntervalMinutes { get; init; } = 60;   // 1..480
    public int BreakMinutes { get; init; } = 5;       // 1..60 and < IntervalMinutes
    public SoundSettings Sound { get; init; } = new();
    public bool StartWithWindows { get; init; } = true;
    public bool StartMinimizedOnLogin { get; init; } = true;
    public bool AlwaysOnTop { get; init; } = true;
    public bool ShowWidgetOnBreak { get; init; } = true;
    public bool LowMemoryMode { get; init; } = true;
    public ThemeMode Theme { get; init; } = ThemeMode.System;
    public WindowPlacement Window { get; init; } = new();
}
```

JSON uses indented camelCase property names and camelCase enum strings. The enum converter defaults unknown values without losing other settings. The source-generated context includes `AppSettings` and `InstallSeed`. Explicit JSON constructors use the same defaults as new settings instances when fields are omitted.

### 5.2 Validation (Core, pure)

```csharp
public sealed record ValidationError(string Field, string Message);
public static class SettingsValidator
{
    public static IReadOnlyList<ValidationError> Validate(AppSettings s);   // for UI Save → reject with messages
    public static AppSettings Sanitize(AppSettings s);                       // for load/seed → clamp & repair, never throws
}
```

Rules: interval 1–480; break 1–60; `break < interval` (sanitize: `break = min(break, interval - 1)`; if interval is 1 → interval 2); volume 0–100; `CustomFileName` must be a plain file name (no path separators, no `..`) with extension `.mp3`/`.wav`, otherwise reset to default sound; unknown enum → default.

### 5.3 Store (App, `FileSettingsStore : ISettingsStore`)

```csharp
public interface ISettingsStore
{
    AppSettings Current { get; }
    event EventHandler<AppSettings> Changed;
    SaveResult Save(AppSettings candidate);     // validates; atomic write; raises Changed
}
public sealed record SaveResult(bool Ok, AppSettings Settings, IReadOnlyList<ValidationError> Errors);
```

- Paths: `AppPaths.DataDir = %LOCALAPPDATA%\StandUp\`; `settings.json`; `sounds\`; `install-seed.json`; `logs\standup.log`.
- **Atomic write:** write `settings.json.tmp` → `File.Replace`/`File.Move(overwrite)`.
- **Corrupt file:** rename to `settings.corrupt-<yyyyMMddHHmmss>.json` (keep at most 3), load defaults, log a warning, show a one-time non-blocking notice.
- **First run seed:** if `settings.json` is missing and `install-seed.json` exists, read each installer field independently, preserve valid choices, and use defaults for invalid fields. Validate the break against the resolved interval, then sanitize the result to preserve a valid interval/break pair. Malformed JSON or an unsupported seed schema version falls back to all defaults. Delete the seed only after the first settings write succeeds, or when settings already exist. Seed schema in `04-INSTALLER-SPEC.md` §6.

### 5.4 Formatting

`TimeFormat.Format(TimeSpan remaining, Span<char>/string)` → `M:SS` through 1 h (`60:00`), `H:MM:SS` above 1 h. Round **up** to whole seconds. Allocation-free overload (`TryFormat`) for the 1 Hz path.

## 6. App composition (`StandUp.App`)

### 6.1 Startup (`Program.Main`)

1. `ApplicationConfiguration.Initialize()` (PerMonitorV2 from csproj).
2. `SingleInstance.TryAcquire()` → if another instance exists: signal it to show its widget, exit.
3. Parse args (`--autostart`).
4. Build the object graph manually (composition root, no DI container): `FileSettingsStore` → `TimerEngine(TimeProvider.System, timing)` → `AlertService` → `WindowCoordinator` → `TrayApplicationContext`.
5. `engine.Start()`; subscribe `SystemEvents` (via `PowerSessionEvents`).
6. Show the widget unless `--autostart && settings.StartMinimizedOnLogin`. `Application.Run(context)`.
7. On exit: unsubscribe static events, dispose engine, release mutex, dispose tray icon (remove from tray).

### 6.2 `TrayApplicationContext`

Owns `NotifyIcon` (working, break, and paused icons) and the tray menu. `SingleInstance` owns the hidden message window and signals the tray context to reveal the widget. Left-click toggles the widget. The tooltip refreshes on phase changes and on `NotifyIcon.MouseMove`, throttled to once per five seconds during mouse movement.

### 6.3 `WindowCoordinator`

- `ShowWidget(bool activate)`: create `WidgetForm` if null; restore (clamped) position; `Show()` (non-activating when `activate == false`); start the 1 Hz UI timer.
- `HideWidget()`: persist position; stop the UI timer; if `LowMemoryMode` → dispose the Form and `MemoryTrimmer.TrimSoon()`; else `Hide()`.
- `OpenSettings()`: ensure widget shown; call `WidgetForm.ShowSettings()`.
- Position clamp: fit a previously saved rectangle within the intersecting monitor's working area. If the monitor is unavailable, use the primary working area's bottom-right corner with a 16 px margin.

### 6.4 `AlertService` (frozen behavior)

| Event | Sound | Notification | Widget |
|-------|-------|--------------|--------|
| `BreakStarted` | custom/default sound if enabled | Balloon: "Time to stand up" / "Take a {n}-minute break. Stretch, walk, rest your eyes." | If `ShowWidgetOnBreak`: show one full-screen overlay per monitor |
| `BreakEnded` (lateness ≤ 10 s) | soft end sound if enabled | Balloon: "Break over" / "Back to it. Next break in {m} minutes." | none |

Fallbacks: custom file missing/unplayable → default chime + one-time notice; no audio device → silent + log. Clicking a balloon focuses the active break overlay or shows the widget.

One overlay session owns the monitor windows and a shared 1 Hz repaint timer. It renders snapshots from the Core engine and forwards Skip and Add 2 minutes to that engine. The compact widget is hidden during an overlay and restored afterward if previously visible. Ending or skipping the break disposes the entire overlay session.

MCI aliases belong to the thread that opens them. The audio cleanup timer posts back to the UI thread to close the alias.

While the session is locked or suspended, the alert service defers a break-start alert. It delivers a deferred alert when the user returns if the engine is still on break after applying the away rule. Break-end alerts expire after ten seconds, including time spent waiting for the UI thread.

## 7. Platform services (`StandUp.App.Platform`)

| Service | Implementation notes |
|---------|---------------------|
| `SingleInstance` | Named `Mutex` (`StandUp.Mutex`, same name used by Inno `AppMutex`). Signal: `RegisterWindowMessage("StandUp.Show")` broadcast via `PostMessage(HWND_BROADCAST…)` to the hidden top-level window in the first instance. **No permanent extra thread.** |
| `PowerSessionEvents` | Subscribes to power, session lock, and time-change events. Measures away duration with the clock's timestamp and combines overlapping lock and suspend periods. When the machine is both awake and unlocked, it applies the away rule before processing the deadline. It unsubscribes on exit. The widget handles appearance changes through `WM_SETTINGCHANGE`. |
| `Autostart` | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, value `StandUp` = `"<exe path>" --autostart`. Same value name as the installer. Setting toggled → write/delete value. |
| `AudioPlayer` | MCI via `mciSendStringW`: `open "<path>" type mpegvideo alias su_alert` → `setaudio su_alert volume to <0–1000>` → `play su_alert`; read `status su_alert length`; one-shot timer `min(length, 30 s)` → `close su_alert`. Open the device **only while playing**. Verify `.wav` and `.mp3` volume control on Win 10 and Win 11; if unreliable → D7 fallback. |
| `MemoryTrimmer` | `TrimSoon()` debounced ~3 s after the last Form disposal: `GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true)`; `GC.WaitForPendingFinalizers()`; `SetProcessWorkingSetSize(handle, -1, -1)` (or `EmptyWorkingSet`). Called on transitions only — **never on a timer** (working-set trimming just re-faults pages if repeated). |
| `Log` | Tiny file logger, warn+ in Release, 256 KB cap with one backup. No logging framework. |
| `AppPaths` | Single place for all paths. |

## 8. UI architecture (details in `03-UI-UX-SPEC.md`)

- `WidgetForm`: borderless, non-taskbar, optional TopMost, `ShowWithoutActivation => true`, DPI-aware layout computed from `DeviceDpi / 96f`. Standard flat `Button`s with `Segoe MDL2 Assets` glyphs, each with `AccessibleName` and a `ToolTip`. Only the 2 px progress line and background are custom-painted.
- `SettingsPanel`: a `UserControl` **created on first open and disposed when closed**; the Form resizes to fit.
- 1 Hz UI timer (`System.Windows.Forms.Timer`) aligned to the next whole second; started in `OnVisibleChanged(true)`, stopped when hidden/disposed. It computes `Remaining = EndsAtUtc - now` itself; it does **not** call the engine per tick.
- `Theme`: pure static color tokens for light/dark; `Theme.Resolve(ThemeMode)` reads `AppsUseLightTheme` when `System`.

## 9. Security and privacy

- No elevation (`requestedExecutionLevel asInvoker` in `app.manifest`), no services, no sockets, no network namespaces referenced.
- Custom sound: only `.mp3`/`.wav`, ≤ 10 MB, copied into `sounds\` under a fixed name `custom-alert.<ext>`; the path is never taken from JSON (only the file name, validated).
- Settings/seed parsing failures are non-fatal; no deserialization of polymorphic types.
- Only data stored: settings, copied sound, rolling log. No identifiers, no telemetry.

## 10. Error handling

Every boundary (file I/O, MCI, registry, tray, JSON) catches expected exceptions, logs once, and degrades per R6. `Application.ThreadException` and `AppDomain.UnhandledException` log and, for non-fatal UI errors, keep the tray alive. Never show a modal error dialog during a break popup.

## 11. Dependency allow-list

| Project | Allowed |
|---------|---------|
| `StandUp.Core` | none (shared framework only) |
| `StandUp.App` | none (P/Invoke via hand-written `NativeMethods`; `LibraryImport` source-generated P/Invoke preferred) |
| Tests | `xunit`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`, `Microsoft.Extensions.TimeProvider.Testing`; optional `FlaUI.UIA3` for smoke tests |
| Pre-approved fallback | `NAudio` in App only, if D7 gate triggers |
| Build-time | built-in .NET analyzers; Inno Setup 6 |

Anything else requires written approval with size + memory impact.
