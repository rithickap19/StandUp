# StandUp — Product Requirements Document (PRD)

**Status:** Approved for development (v1.0 scope)  **Owner:** _TBD_  **Date:** 2026-12-06  **Doc version:** 2.0 (native C# / .NET)

Related: [Architecture](02-ARCHITECTURE.md) · [UI/UX](03-UI-UX-SPEC.md) · [Installer](04-INSTALLER-SPEC.md) · [Performance](05-PERFORMANCE.md) · [Plan](06-DEVELOPMENT-PLAN.md) · [Tests](07-TEST-PLAN.md)

Priorities use MoSCoW: **M** Must (blocks v1.0), **S** Should (target v1.0, may slip to v1.1), **C** Could.

---

## 1. Problem statement

People who work at a computer sit for hours without noticing. StandUp gives them a reliable reminder that uses little memory, with a full-screen countdown during breaks and a compact widget during work.

**For whom:** desk-bound knowledge workers (developers, designers, analysts, students) on Windows.
**Why now:** remote and hybrid work keeps people seated longer, and a utility that runs all day must not become a resource problem itself.

## 2. Target user and jobs-to-be-done

**Persona — "Priya", remote software engineer.** Sits 8+ hours, loses track of time while focused, runs many apps, notices wasteful RAM usage, installs only tools she can set up quickly.

**Job:** *"When I'm deep in work, nudge me to stand up for a few minutes on a schedule I chose, without getting in my way or slowing my machine."*

## 3. Goals and non-goals

**Goals**
1. Reliable reminder every N minutes with an M-minute break (defaults 60 / 5).
2. Tiny always-available widget: countdown + pause, settings on demand, tray when minimized.
3. One-file installer capturing interval, break length and optional sound during setup.
4. Smallest practical memory/CPU footprint for a managed (.NET) desktop app (NFR-01/02, `05-PERFORMANCE.md`).
5. Built as a **native Windows application in C#** (.NET, Windows Forms).

**Non-goals (v1):** cloud sync, accounts, telemetry, statistics dashboards, exercise suggestions, multiple schedules, macOS/Linux/mobile, auto-update, localization (English only), Windows kiosk mode.

## 4. Success metrics

There is **no telemetry** (privacy + memory). Success is measured by engineering and QA evidence.

| Type | Metric | Target |
|------|--------|--------|
| Primary | Break reminder fires within ±1 s of its deadline while the PC is awake | 100% over a 24 h soak |
| Primary | Memory, tray-only state (private working set of the process) | ≤ 20 MB |
| Primary | Memory, widget visible | ≤ 40 MB; hard ceiling 55 MB |
| Secondary | Download-to-running time with default choices | ≤ 60 s |
| Secondary | Clean install, upgrade and uninstall pass on Win 10 22H2 and Win 11 VMs | 100% of test cases |
| Guardrail | Network connections opened by the app | 0 |
| Guardrail | Crashes in a 7-day soak | 0 |
| Guardrail | Memory growth after 24 h vs 10-min baseline | ≤ 5% |

## 5. User flows

**Install**
```
[Run StandUp-Setup.exe] → [Welcome]
   → [Reminder settings page: interval / break / sound / start-with-Windows]
        ├── invalid value → [message, stay on page]
        └── valid → [Install] → [Finish: "Launch StandUp" ✓] → [Widget shows 60:00 counting down]
```

**Daily loop**
```
[Working: countdown] ──(deadline)──► [Break: sound + toast + full-screen countdown]
        ▲                                         │ (deadline or Skip)
        └─────────────────────────────────────────┘
Pause at any time: [Paused: frozen] ──Resume──► same phase continues
Minimize or close widget → [Tray] ; tray click → [Widget]
```

## 6. User stories and acceptance criteria

**US-01 Set preferences at install** — *As a user, I want to choose interval, break length and an optional alert sound while installing so it works my way from first launch.*
- Given a fresh install, when I accept the defaults, then the app runs with 60 / 5 and the bundled chime.
- Given I enter 45 / 10 and pick `ding.mp3`, when the app first runs, then the widget counts down from 45:00, breaks last 10:00, and `ding.mp3` plays at each break start.
- Given I enter an invalid value (0, 999, text, break ≥ interval), when I click Next, then I see a specific message and cannot proceed.

**US-02 See the time left** — *As a user, I want a tiny always-visible countdown.*
- Given the widget is visible, then it shows remaining time and phase (Working / Break / Paused) in a window no larger than 260×64 px (at 100% DPI).

**US-03 Take a break** — *As a user, I want a clear signal to step away and a countdown that tells me when to come back.*
- Given the work interval ends, then within 1 s sound plays if enabled, Windows receives a notification, and the enabled full-screen overlay covers every monitor with the break countdown.
- Given the overlay is visible, **Skip break** ends the break and **Add 2 minutes** extends the countdown on every monitor.
- Given the break ends, then a soft end sound plays, a notification says the break is over, and the next work interval starts automatically.

**US-04 Pause** — *As a user, I want to pause when I'm in a meeting.*
- Given any running phase, when I press Pause, then the countdown freezes and shows "Paused"; when I press Resume, it continues from the remaining time.

**US-05 Change settings** — *As a user, I want to adjust values later.*
- Given I open Settings and save valid values, then they persist across restarts and apply per FR-31.
- Given I enter an invalid value, then Save is disabled and the field explains how to fix it.

**US-06 Stay out of the way** — *As a user, I want the app in the tray when I don't need to see it.*
- Given the widget is visible, when I click minimize or close, then it goes to the tray and the app keeps running; when I click the tray icon, then the widget returns. Quit exists only in the tray menu.

**US-07 Skip or start early** — *As a user, I want to skip a break or take one now.*
- Given I'm on break, when I press Skip, the work interval restarts. Given I'm working, when I choose "Start break now" from the tray, a break starts immediately.

**US-08 Start with Windows** — *As a user, I want it to run after I sign in.*
- Given "Start with Windows" is on, when I sign in, then the app starts in the tray (unless I turned off "Start minimized on login").

**US-09 Clean removal** — *As a user, I want uninstall to leave nothing behind.*
- Given I uninstall, then app files, shortcuts and the startup entry are removed, and I can choose to delete my settings.

## 7. Scope

**In scope (v1.0):** everything marked M or S in §8–§9.
**Out of scope:** Non-goals above, plus snooze (C), do-not-disturb / fullscreen-app detection (C), per-weekday schedules, custom break messages, ARM64 build (planned v1.1).

## 8. Functional requirements

### 8.1 Timer engine
| ID | Pri | Requirement |
|----|-----|-------------|
| FR-01 | M | After `intervalMinutes` of work, enter a break of `breakMinutes`; after the break, automatically start the next work interval. |
| FR-02 | M | Defaults 60 / 5. Valid ranges: interval 1–480, break 1–60, and `break < interval`. |
| FR-03 | M | Pause/Resume freezes/continues the active countdown (work or break). |
| FR-04 | M | Transitions happen within ±1 s of the wall-clock deadline. After sleep/hibernate the engine re-evaluates immediately on resume. |
| FR-05 | S | Skip break; Start break now; Restart timer (tray menu; Skip also on the widget during a break). |
| FR-06 | S | Away detection: if the PC was locked/asleep for ≥ break length, count it as a break and restart the work interval **without alerting**. Rules in `02-ARCHITECTURE.md` §4.4. |

### 8.2 Alerts
| ID | Pri | Requirement |
|----|-----|-------------|
| FR-10 | M | At break start, play sound if enabled, show a Windows notification, and show the full-screen countdown on every monitor when `showWidgetOnBreak` is enabled. |
| FR-11 | M | At break end: soft end sound + notification "Break over". Stale end alerts (more than 10 s late) are suppressed. |
| FR-12 | M | Sound: bundled default chime, or a user file (`.mp3` or `.wav`, ≤ 10 MB, played at most 30 s). Volume 0–100, mute toggle, **Test** button. |
| FR-13 | M | Missing/corrupt/unsupported audio, or no audio device: fall back to the default chime (or silence) and show a non-blocking notice. Never crash. |
| FR-14 | M | The overlay covers the entire desktop on every monitor until the break ends or is skipped. Its controls can take focus. Windows system shortcuts and secure screens remain available. |
| FR-15 | M | Every overlay offers **Skip break**, **Add 2 minutes**, and **Mute sound**. Skip stops the playing alert and ends the break. Each extension updates all overlays. Mute stops audio for the current break, including its ending chime, without changing saved sound preferences. |

### 8.3 Widget and tray
| ID | Pri | Requirement |
|----|-----|-------------|
| FR-20 | M | Frameless widget ≈ 260×64 px (96 DPI): time (`M:SS` up to and including `60:00`, `H:MM:SS` above 1 h), phase label, Pause/Resume, Settings, Minimize. During a break also Skip. |
| FR-21 | M | Draggable; position persisted; restored position is clamped onto a visible monitor. |
| FR-22 | M | Minimize **and** close hide to tray. Quit only via the tray menu. |
| FR-23 | M | Tray icon: left-click toggles widget; menu (Show/Hide, Pause/Resume, Start break now, Skip break, Settings, Quit); tooltip shows status. |
| FR-24 | S | Theme: System / Light / Dark. |
| FR-25 | S | Always-on-top option (default on). |

### 8.4 Settings
| ID | Pri | Requirement |
|----|-----|-------------|
| FR-30 | M | Settings panel opens **inside the widget window** (the window grows; no second window). Fields per §10. |
| FR-31 | M | Inline validation. Save writes atomically. Changing the interval **restarts the current work cycle**. Changing only the break length preserves the active countdown and applies to the next break. Other settings apply immediately or at the next break. |
| FR-32 | M | Settings persist across restarts and upgrades. |
| FR-33 | S | "Low-memory mode" toggle (dispose UI when hidden). Default on. |

### 8.5 Installer
| ID | Pri | Requirement |
|----|-----|-------------|
| FR-40 | M | Single `.exe` installer, **per-user**, no admin prompt. |
| FR-41 | M | Custom wizard page: interval (default 60), break (default 5), optional audio file (Browse, may be blank), "Start with Windows" checkbox. |
| FR-42 | M | Validate in the installer; the app **re-validates** and falls back to defaults on bad data. |
| FR-43 | M | Chosen audio is **copied** into the app data folder (original can be moved/deleted later). |
| FR-44 | M | Upgrade over an existing install keeps settings and skips the settings page. |
| FR-45 | M | Uninstaller removes app, shortcuts and startup entry; offers to delete settings. |
| FR-46 | C | Silent install: `/VERYSILENT /Interval=45 /Break=10 /Sound="C:\x.mp3" /Autostart=0`. |

### 8.6 App lifecycle
| ID | Pri | Requirement |
|----|-----|-------------|
| FR-50 | M | Single instance: a second launch shows the existing widget. |
| FR-51 | M | `--autostart` launch honors "Start minimized on login". |
| FR-52 | M | The Autostart toggle in Settings reflects and changes the real Windows startup entry. |

## 9. Non-functional requirements

| ID | Requirement |
|----|-------------|
| NFR-01 | Memory (private working set, `StandUp.exe`): tray-only ≤ 20 MB; widget visible ≤ 40 MB (ceiling 55 MB); settings open ≤ 50 MB. Details and measurement in `05-PERFORMANCE.md`. |
| NFR-02 | CPU: tray-only average < 0.1%; widget visible < 0.5%. No polling; engine sleeps until the next deadline. |
| NFR-03 | Installer ≤ 80 MB and installed size ≤ 220 MB (self-contained runtime). See Open Question 1. |
| NFR-04 | Startup: tray ready ≤ 700 ms; widget visible ≤ 300 ms after tray click (warm), ≤ 1 s cold. |
| NFR-05 | No network I/O. No telemetry. |
| NFR-06 | Privacy: only `settings.json`, the copied sound file and a small rolling log are stored, in `%LOCALAPPDATA%\StandUp\`. |
| NFR-07 | Reliability: tolerate missing audio device, corrupt settings, deleted sound file, clock changes, sleep/resume, DPI changes, monitor unplug. |
| NFR-08 | Accessibility: keyboard operable, UI Automation names on all controls, WCAG 2.1 AA contrast, correct at 100–200% scaling, respects "reduce animations". |
| NFR-09 | OS: Windows 10 22H2 and Windows 11, x64. |
| NFR-10 | Security: no elevation, no services, no listening sockets; registry writes limited to one `HKCU\...\Run` value; all file input validated. |

## 10. Settings and defaults

| Setting | Default | Range / values |
|---------|---------|----------------|
| `intervalMinutes` | 60 | 1–480 |
| `breakMinutes` | 5 | 1–60, must be < interval |
| `sound.enabled` | true | — |
| `sound.source` | `default` | `default` \| `custom` |
| `sound.volume` | 80 | 0–100 |
| `startWithWindows` | true (installer checkbox pre-checked) | — |
| `startMinimizedOnLogin` | true | — |
| `alwaysOnTop` | true | — |
| `showWidgetOnBreak` | true | Show full-screen break overlay |
| `lowMemoryMode` | true | — |
| `theme` | `system` | `system` \| `light` \| `dark` |

Full schema and validation: `02-ARCHITECTURE.md` §5.

## 11. Risks

| ID | Risk | Likelihood | Mitigation |
|----|------|-----------|------------|
| R-1 | .NET + WinForms exceeds the memory budget | Medium | Dispose UI when hidden, GC + working-set trim, runtime config knobs, no heavy assemblies; escalation gate in `05` §8 |
| R-2 | Self-contained runtime makes the installer large | High | Accepted for v1 (no admin, no prerequisites); alternatives in Open Question 1 |
| R-3 | Toasts suppressed by Focus Assist | High | Break sound and full-screen overlay still work when enabled. |
| R-4 | Unsigned installer triggers SmartScreen | High (until signed) | Plan code signing before public release; document for beta users |
| R-5 | Timer drift after sleep or manual clock change | Medium | Wall-clock deadlines, re-evaluation on every wake and on power/time events, fake-clock tests |
| R-6 | MCI volume/format quirks | Medium | Format allow-list (mp3/wav), fallback to default chime, pre-approved NAudio fallback (`02` D7) |

## 12. Open questions

1. **Installer size (resolved).** Up to 80 MB is acceptable for v1. Ship the self-contained .NET 10 build as specified in Architecture D3.
2. **Product name and installer identity (resolved).** Use StandUp for v1. The installer script defines the stable `AppId`.
3. Code-signing certificate source and budget.
4. Default chime: commission or CC0 asset (record the license in `assets/LICENSES.md`).
5. Distribution channel for v1.0 (GitHub Releases vs. website).

## 13. Launch plan

1. **Internal alpha** after M7: installer on clean Win 10 / Win 11 VMs.
2. **Beta** after M9 test matrix passes: ≤ 20 users, feedback through a plain issue tracker (no telemetry).
3. **v1.0:** signed installer, README with install steps and screenshots, release notes (value first: "tiny, quiet, offline"), SHA-256 checksum published.
4. **Support/rollback:** issue tracker; known-issues list (Focus Assist, SmartScreen); previous installer stays downloadable; settings schema is versioned.
