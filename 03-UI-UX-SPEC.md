# 03 — UI / UX Specification (Windows Forms)

Related: [PRD](01-PRD.md) · [Architecture](02-ARCHITECTURE.md) §8 · [Performance](05-PERFORMANCE.md)

Design intent: **quiet, tiny, legible.** The widget is glanceable furniture, not an application. All sizes are **logical px at 96 DPI** and must be multiplied by `DeviceDpi / 96f` (PerMonitorV2). Re-layout on `DpiChanged`.

---

## 1. Compact widget (default view)

```
┌──────────────────────────────────────────────┐  260 × 64
│  42:15                         ⏸    ⚙    ─   │
│  Next break                                   │
│▔▔▔▔▔▔▔▔▔▔▔▔▔▔▔▔▔▔▔▔▔▔▔▔▔▁▁▁▁▁▁▁▁▁▁▁▁▁▁▁▁▁▁▁▁▁│  2 px progress line
└──────────────────────────────────────────────┘
```

| Element | Spec |
|---------|------|
| Window | Borderless (`FormBorderStyle.None`), `ShowInTaskbar = false`, `TopMost = settings.AlwaysOnTop`, not resizable, `ShowWithoutActivation = true` |
| Corners / border | Windows 11: ask DWM for rounded corners (`DWMWA_WINDOW_CORNER_PREFERENCE`). Windows 10: square corners. 1 px border in `border` token. Optional class drop shadow (`CS_DROPSHADOW`) if it renders cleanly. |
| Padding | 12 px left/right, 8 px top/bottom |
| Time label | `Segoe UI Variable Display` (fallback `Segoe UI`) 22 pt-equivalent ≈ 28 px, semibold, tabular digits where available. Format per `TimeFormat`. |
| Phase label | 11–12 px, `textMuted`: "Next break" · "Break time" · "Paused" |
| Buttons | 28×28 flat `Button`s, 4 px gap, glyph font `Segoe MDL2 Assets` 14 px: Pause `E769` / Resume `E768`, Skip (break only) `E893`, Settings `E713`, Minimize `E921`. **Verify glyphs visually**; if the font is missing, fall back to text (`⏸ ▶ ⚙ –`). |
| Progress line | 2 px at the bottom, filled proportion = elapsed / `PhaseLength`, color = phase accent. Updated by the 1 Hz timer. No animation. |
| Drag | Mouse-down on any non-button area drags the window (`ReleaseCapture` + `WM_NCLBUTTONDOWN` HTCAPTION, or `WM_NCHITTEST`). |

### States

| State | Time label | Phase label | Accent | Buttons |
|-------|-----------|-------------|--------|---------|
| Working | remaining work | "Next break" | `accentWork` | Pause · Settings · Minimize |
| Paused (working) | frozen | "Paused" | `accentPaused` | Resume · Settings · Minimize |
| Break | remaining break | "Break time" | `accentBreak` | Pause · **Skip** · Settings · Minimize |
| Paused (break) | frozen | "Paused" | `accentPaused` | Resume · Skip · Settings · Minimize |
| Notice | normal + a one-line notice replaces the phase label for 6 s (e.g. "Sound file missing — using default") | — | `accentPaused` | unchanged |

Hover: button background `surfaceHover`. Pressed: `surfacePressed`. Focus: 2 px focus ring in `focus` token (never remove focus visuals). Disabled: not used in compact view.

### Behavior

- **Minimize** and **close (Alt+F4 / system close)** both hide to tray (no Quit). Quit only in the tray menu.
- When the full-screen break overlay is enabled, each monitor shows a topmost borderless window covering the display, including the taskbar. Each window shows the same countdown and offers **Skip break**, **Add 2 minutes**, and **Mute sound**. Skip stops the alert sound and ends the break. Add 2 minutes extends the active break only. Mute stops the current alert, suppresses the ending chime, and changes the button to **Sound muted** on every monitor. Close or Alt+F4 leaves the countdown active. The compact widget returns to its previous visibility after the overlays close. Windows system shortcuts and secure screens remain available.
- Space/Enter activates the focused button. `Esc` in compact view does nothing.
- The 1 Hz timer runs only while the form is visible and not minimized; it is aligned to the next whole second.

## 2. Settings panel (inside the same window)

The window grows to **320 px wide, up to 480 px tall** (scroll inside if the screen work area is smaller) and keeps its top-left position (clamped on-screen). A header row replaces the time display: `←` Back button + title "Settings".

```
┌────────────────────────────────────────┐
│ ←  Settings                            │
├────────────────────────────────────────┤
│ Remind me every        [ 60 ▲▼] min    │
│ Break length           [  5 ▲▼] min    │
│ ── Sound ──────────────────────────────│
│ [✓] Play a sound                       │
│ (•) Default chime  ( ) Custom file     │
│     [ding.mp3                ][Browse] │
│ Volume  ────────●───────      [Test]   │
│ ── General ────────────────────────────│
│ [✓] Start with Windows                 │
│ [✓] Start minimized on login           │
│ [✓] Keep widget on top                 │
│ [✓] Show full-screen break overlay    │
│ [✓] Low-memory mode (free UI in tray)  │
│ Theme                  [ System   ▾ ]  │
│                                        │
│ Saving a new interval restarts the     │
│ current timer.                         │
│              [ Cancel ]  [  Save  ]    │
└────────────────────────────────────────┘
```

| Control | Spec |
|---------|------|
| Interval / Break | `NumericUpDown` (min 1/max 480, min 1/max 60). Inline error label under the field (red/`danger` token) when invalid: "Enter a number from 1 to 480." / "Break must be shorter than the interval." |
| Sound | Checkbox, two radio buttons, read-only path display (file name only), **Browse** (`OpenFileDialog`, filter `Audio (*.mp3;*.wav)`), **Test** (plays current selection at current volume), volume `TrackBar` 0–100. Custom radio disabled until a file is chosen. |
| General | `CheckBox`es and a `ComboBox` (DropDownList) for theme |
| Buttons | **Save** is the default (Enter); **Cancel** (Esc) discards and returns to compact. Save disabled while any field is invalid. After Save: return to compact and show notice "Settings saved" for 3 s only if the interval changed ("Timer restarted"). |
| Memory | Panel created on first open, disposed on Back/Save/Cancel. |

Validation uses `SettingsValidator.Validate` — the UI never re-implements rules.

## 3. Tray icon and menu

| Item | Behavior |
|------|----------|
| Left-click | Toggle widget (show/hide) |
| Double-click | Show widget |
| Menu | **Show widget / Hide widget** · **Pause / Resume** · **Start break now** (Working only) · **Skip break** (Break only) · **Restart timer** · **Settings…** · separator · **Quit StandUp** |
| Icon | Three `.ico` files (16/20/24/32/48 px frames): working (accent blue), break (green), paused (amber). Swapped on `SnapshotChanged` phase/paused changes only. |
| Tooltip | "StandUp — 42 min until break" · "StandUp — On break, 3 min left" · "StandUp — Paused". Rounded to whole minutes; updated on tray `MouseMove` (throttled 5 s). Max 127 characters. |

## 4. Notifications (balloon tips → Windows toasts)

| Moment | Title | Body |
|--------|-------|------|
| Break starts | Time to stand up | Take a {n}-minute break. Stretch, walk, rest your eyes. |
| Break ends | Break over | Back to it. Next break in {m} minutes. |
| Audio problem (once per session) | Sound unavailable | Using the default chime instead. |

Timeout ≈ 8 s. Clicking a balloon focuses the break overlay if active or shows the widget. Focus Assist may hide the notification while the sound and overlay still work.

## 5. Visual tokens

Defined once in `Theme.cs` as `Color` constants; no hard-coded colors elsewhere.

| Token | Light | Dark |
|-------|-------|------|
| `surface` | `#F5F6F8` | `#1F2430` |
| `surfaceHover` | `#E6E8EC` | `#2B3140` |
| `surfacePressed` | `#D8DBE1` | `#363D4F` |
| `border` | `#C9CDD4` | `#3A4153` |
| `text` | `#111827` | `#F3F4F6` |
| `textMuted` | `#4B5563` | `#A1A8B3` |
| `accentWork` | `#2563EB` | `#60A5FA` |
| `accentBreak` | `#15803D` | `#4ADE80` |
| `accentPaused` | `#B45309` | `#FBBF24` |
| `danger` | `#B91C1C` | `#F87171` |
| `focus` | `#1D4ED8` | `#93C5FD` |

Rules: **one accent per surface**; text contrast ≥ 4.5:1 (re-check dark); graphics/borders ≥ 3:1. Spacing scale 4 / 8 / 12 / 16 / 24 px. Corner radius 8 px (Win 11). Re-apply colors on `UserPreferenceChanged` when theme is `System`.

## 6. Motion

None required. Optional: 120 ms cross-fade of the phase label (opacity only) — **skip** unless it costs no allocations and the "reduce animations" system setting is respected (`SystemInformation.UIEffectsEnabled`). No timers or animation loops beyond the 1 Hz timer.

## 7. Accessibility checklist

- [ ] Every button has `AccessibleName` and `AccessibleDescription`. The time label uses WinForms' `AccessibleRole.Clock` and exposes "Time until next break" or "Break time remaining", depending on phase.
- [ ] Phase changes are announced through an off-screen/accessible label update (not every second).
- [ ] Tab order: Pause → (Skip) → Settings → Minimize; settings: top to bottom; Save/Cancel last. No keyboard traps; `Esc` leaves settings.
- [ ] Visible focus indicator on every focusable control, in light and dark.
- [ ] Windows High Contrast: use `SystemColors` when `SystemInformation.HighContrast` is true.
- [ ] Verified at 100 / 125 / 150 / 175 / 200% scaling and when dragging between monitors of different DPI.
- [ ] Screen reader pass (Narrator): widget, settings, tray menu.

## 8. Microcopy

| Place | Text |
|-------|------|
| Phase labels | Next break · Break time · Paused |
| Pause/Resume tooltips | Pause timer · Resume timer |
| Skip tooltip | Skip break |
| Settings tooltip | Settings |
| Minimize tooltip | Hide to tray |
| Browse error (too large) | That file is larger than 10 MB. Choose a shorter sound. |
| Browse error (type) | Choose an .mp3 or .wav file. |
| Settings save failure | Couldn't save settings. Check that your user folder is writable, then try again. |
| Settings reset notice | Settings were damaged and have been reset to defaults. |

Error formula: **what happened + why + how to fix it.** No modal dialogs for non-fatal problems.

## 9. Edge cases the UI must handle

Saved position off-screen (monitor unplugged) · DPI change while visible · very long custom file names (ellipsis) · theme change while open · system fonts missing `Segoe UI Variable` · `H:MM:SS` width (time label must not clip at 8 h) · settings opened during a break · tray click spam (debounce 250 ms) · Windows "reduce animations" on.

## 10. Debug widget demo

Run `dotnet run --project src/StandUp.App -- --demo` in Debug. Use keys 1–4 for Working, Paused, Break, and Paused-break, and 5 for a notice. Use L, D, and S for Light, Dark, and System. Escape exits the demo.
