# 06 — Development Plan

Related: [AGENTS.md](../AGENTS.md) · [PRD](01-PRD.md) · [Architecture](02-ARCHITECTURE.md) · [Tests](07-TEST-PLAN.md) · [Agent prompts](08-AGENT-PROMPTS.md)

Work **one milestone at a time**. Each milestone lists tasks, dependencies, and acceptance criteria that reference FR/US/TC IDs. A task is done only when the **Definition of Done** in `AGENTS.md` §9 is met.

---

## 1. Critical path and parallel tracks

```
M0 Bootstrap ──► M1 Engine ─────┐
              ├► M2 Settings ───┼──► M4 Tray & lifecycle ──► M5 Alerts ──► M7 Installer ──► M8 Performance ──► M9 Release
              └► M3 Widget UI ──┘                         └► M6 Settings panel ┘
```

| Track | Agent role | Milestones |
|-------|------------|------------|
| A — Core | Core agent | M1, M2 |
| B — UI | UI agent | M3, M6 |
| C — Platform | Platform agent | M4, M5 |
| D — Installer & release | Installer agent | M7, M9 (packaging) |
| E — Quality | QA/Perf agent | M8, M9 (test matrix), tests across milestones |

**Contracts first.** M0 commits the frozen interfaces and records from `02-ARCHITECTURE.md` (`ITimerEngine`, `EngineTiming`, `TimerSnapshot`, `AppSettings` + nested records, `ISettingsStore`, `SettingsValidator`) as compiling code with stub implementations, so tracks A, B and C can work in parallel.

---

## M0 — Bootstrap  *(Track: any, 1 agent)*

**Goal:** empty but real solution that builds, tests and runs a tray icon.

Tasks
- [ ] `StandUp.sln`, `global.json` (pin SDK), `Directory.Build.props` (nullable, warnings-as-errors, analyzers, version), `.editorconfig`
- [ ] Projects: `StandUp.Core` (net10.0), `StandUp.App` (net10.0-windows, WinForms, settings per `02` §3), `StandUp.Core.Tests`
- [ ] Commit the frozen contracts with stub implementations (throwing `NotImplementedException` only inside stubs)
- [ ] `app.manifest` (asInvoker, PerMonitorV2, supported OS GUIDs for Win 10/11)
- [ ] `TrayApplicationContext` skeleton: `NotifyIcon` + menu with **Quit**; no Form
- [ ] CI workflow: restore, build `-warnaserror`, test, publish, upload artifact
- [ ] Resolve PRD Open Question 1 (installer size) with the product owner; record the outcome in `02` D3

**Acceptance:** `dotnet build -warnaserror` and `dotnet test` green in CI; running the app shows a tray icon and **Quit** exits cleanly; publish output created.

---

## M1 — Timer engine  *(Track A; depends on M0)*

Tasks
- [ ] Implement `TimerEngine` per `02` §4 (states, transitions, one-shot `ITimer` from `TimeProvider`, UTC deadlines, lock + events outside lock)
- [ ] `NotifySystemResumed`, `NotifyAway` rules (§4.4), `Lateness` on events
- [ ] `TimeFormat` (round-up seconds, `M:SS` / `H:MM:SS`, `TryFormat`)
- [ ] Unit tests TC-ENG-01…TC-ENG-16 with `FakeTimeProvider`

**Acceptance:** all TC-ENG pass; FR-01, FR-03, FR-04, FR-05, FR-06 (engine side) demonstrated by tests; code review confirms **no periodic timer, no `DateTime.Now`**, paused states hold no armed timer.

## M2 — Settings  *(Track A; depends on M0)*

Tasks
- [ ] `SettingsValidator.Validate` / `Sanitize` with every rule in `02` §5.2
- [ ] `SettingsJsonContext` (source-generated), camelCase, string enums
- [ ] `InstallSeed` model + merge logic (pure, in Core)
- [ ] `FileSettingsStore` (App): `AppPaths`, atomic write, corrupt-file handling (rename + keep ≤ 3), seed import on first run, `Changed` event
- [ ] Unit tests TC-SET-01…TC-SET-12 (Core: validation/merge; App: store using a temp directory)

**Acceptance:** FR-02, FR-31, FR-32, FR-42 satisfied; every invalid/corrupt/partial input yields a usable `AppSettings` without throwing.

## M3 — Widget UI  *(Track B; depends on M0; uses real Core via stubs or M1)*

Tasks
- [ ] `Theme` tokens (light/dark/system, high-contrast fallback) per `03` §5
- [ ] `WidgetForm` compact view per `03` §1: borderless, non-activating, drag, DPI-aware layout, glyph buttons with `AccessibleName` + tooltips, 2 px progress line
- [ ] 1 Hz aligned UI timer **only while visible**; computes remaining from `EndsAtUtc`; allocation-free formatting
- [ ] All five states (Working, Paused, Break, Paused-break, Notice)
- [ ] Debug-only demo harness (`--demo`) that drives the widget with a fake engine for visual checks (Debug builds only)

**Acceptance:** FR-20, US-02, NFR-08 (compact view) met; TC-UI-01…TC-UI-08 pass manually; no timer runs when the form is hidden/minimized (verified by test or log).

## M4 — Tray and lifecycle  *(Track C; depends on M1, M2, M3)*

Tasks
- [ ] `WindowCoordinator`: show/hide, dispose-on-hide (`LowMemoryMode`), position persistence + monitor clamp
- [ ] `TrayApplicationContext`: menu per `03` §3, icon swaps, tooltip via `MouseMove` (fallback allowed, document it)
- [ ] `SingleInstance` (mutex + registered-message broadcast, no extra thread)
- [ ] `--autostart` handling + `Autostart` service (HKCU Run) reconciled with settings
- [ ] `PowerSessionEvents` (suspend/resume, lock/unlock, time change, theme change) wired to `engine.NotifySystemResumed/NotifyAway`; **unsubscribe on exit**
- [ ] `MemoryTrimmer` (debounced GC + working-set trim after Form disposal)
- [ ] Minimize and close → tray; Quit only from tray

**Acceptance:** FR-21, FR-22, FR-23, FR-50, FR-51, FR-52, US-06, US-08 met; TC-LIF-01…TC-LIF-10 pass; tray-only state shows no Form and B1 is within 2× target (final tuning in M8).

## M5 — Alerts  *(Track C; depends on M4)*

Tasks
- [ ] `AudioPlayer` (MCI): open-on-play, volume, 30 s cap, close; handle missing file/device/format
- [ ] **Decision gate:** verify `.mp3` and `.wav` playback + volume on Win 10 and Win 11. If unreliable → adopt NAudio fallback (`02` D7) with lazy loading and re-measure memory
- [ ] `AlertService` behavior table (`02` §6.4) incl. freshness rule (`BreakEnded` lateness ≤ 10 s)
- [ ] Balloon notifications with copy from `03` §4; balloon click shows widget
- [ ] Full-screen break overlay on every monitor, with a shared countdown, Skip break, and Add 2 minutes (FR-14, FR-15)
- [ ] One-time notice for audio fallback; bundled default chime asset + license record

**Acceptance:** FR-10…FR-15, US-03 met. Verify the overlays across displays and test Skip, Add 2 minutes, and automatic dismissal.

## M6 — Settings panel  *(Track B; depends on M2, M3)*

Tasks
- [ ] `SettingsPanel` per `03` §2 (lazy create, dispose on close, window resize, Save/Cancel/Back, Esc/Enter)
- [ ] Inline validation via `SettingsValidator` (no duplicated rules); Save disabled while invalid
- [ ] Browse (`OpenFileDialog`) → validate type/size → copy to `sounds\custom-alert.<ext>` → store file name; Test button
- [ ] Autostart toggle calls `Autostart`; theme applies live; interval change restarts the cycle with the notice
- [ ] Keyboard, tab order, accessibility names, 100–200% DPI

**Acceptance:** FR-30…FR-33, US-05 met; TC-SET-UI-01…TC-SET-UI-10 pass; settings panel memory ≤ B3 after close returns to B2.

## M7 — Installer  *(Track D; depends on M2, M4)*

Tasks
- [ ] `installer/StandUp.iss` per `04` §2–§6: per-user, custom page, validation, seed + sound copy, autostart registry, uninstall prompt
- [ ] Upgrade detection (skip page), `AppMutex` + `CloseApplications`
- [ ] Silent parameters (FR-46, Could)
- [ ] `scripts/build.ps1` (publish + `iscc` + SHA-256) and CI step
- [ ] `installer/README.md`
- [ ] **Decision gate** (`04` §10): single page vs standard pages

**Acceptance:** `04` §11 checklist fully ticked; TC-INS-01…TC-INS-14 pass on clean Win 10 22H2 and Win 11 VMs.

## M8 — Performance  *(Track E; depends on M5, M6)*

Tasks
- [ ] `scripts/measure-memory.ps1` + CI gate (ceiling only)
- [ ] Measure B1–B9 on the reference machine; tune per `05` §2–§3, one change at a time with before/after
- [ ] Loaded-module audit; handle/GDI audit
- [ ] Soak S1–S3; open/close churn script
- [ ] If any ceiling is missed: run the escalation gate (`05` §8) and report

**Acceptance:** B1–B3 meet targets (or documented owner-approved exception); B4–B9 within limits; S1–S3 pass.

## M9 — Hardening and release  *(Track D+E; depends on M7, M8)*

Tasks
- [ ] Full manual matrix (`07` §6) on Win 10 22H2 + Win 11; DPI 100–200%; multi-monitor; sleep/resume; lock/unlock; Focus Assist; no audio device; corrupt settings; upgrade/uninstall
- [ ] S4 7-day run
- [ ] Security review (`02` §9): manifest, registry writes, file validation, no network (verify with Resource Monitor / `netstat` during a 1 h run)
- [ ] Accessibility pass with Narrator and High Contrast
- [ ] Code signing (if certificate available), SHA-256 checksum, version bump, tag
- [ ] README (install steps, screenshots, FAQ: Focus Assist, SmartScreen, how to uninstall), release notes, known issues

**Acceptance:** all Must requirements verified; zero Severity 3–4 defects (Nielsen scale); release artifacts attached.

---

## 2. Backlog (post-v1.0)

Snooze · fullscreen/DND detection · ARM64 build · stats ("breaks today") · custom break messages · per-weekday schedules · global hotkey · localization.

## 3. Estimation guide (relative)

| Milestone | Size |
|-----------|------|
| M0 | S |
| M1 | M |
| M2 | M |
| M3 | M |
| M4 | L |
| M5 | M |
| M6 | M |
| M7 | M |
| M8 | M |
| M9 | M |
