# 07 — Test Plan

Related: [PRD](01-PRD.md) · [Architecture](02-ARCHITECTURE.md) · [Plan](06-DEVELOPMENT-PLAN.md)

Strategy: **automate everything in `StandUp.Core`** with a fake clock; **smoke-test the App** where cheap; **manually verify** anything involving real windows, tray, audio, notifications, power events and the installer. Every test case lists the requirement it covers.

Tooling: xUnit, `Microsoft.Extensions.TimeProvider.Testing` (`FakeTimeProvider`), temp directories for file tests, optional FlaUI smoke tests, Windows 10 22H2 + Windows 11 VMs (clean snapshots).

---

## 1. Engine tests (`StandUp.Core.Tests`) — automated

All use `FakeTimeProvider`; `Advance()` drives timers. Defaults interval 60 min, break 5 min unless stated.

| ID | Scenario | Expected | Covers |
|----|----------|----------|--------|
| TC-ENG-01 | Start, advance 60 min | `BreakStarted` raised once; phase Break; `EndsAtUtc = now + 5 min` | FR-01 |
| TC-ENG-02 | In Break, advance 5 min | `BreakEnded` raised; phase Working; new deadline `now + 60 min`; `CompletedBreaks = 1` | FR-01 |
| TC-ENG-03 | Pause at 20 min elapsed, advance 3 h, Resume | No events during pause; resumes with 40 min remaining | FR-03 |
| TC-ENG-04 | Pause in Break at 2 min elapsed, Resume | 3 min remaining; ends correctly | FR-03 |
| TC-ENG-05 | `SkipBreak` during Break | Working, full interval; **no** `BreakEnded` event | FR-05 |
| TC-ENG-06 | `StartBreakNow` while Working | Break begins immediately; `BreakStarted` raised | FR-05 |
| TC-ENG-07 | `Restart` in any state (incl. paused) | Working, unpaused, full interval | FR-05 |
| TC-ENG-08 | `ApplyTiming(45/10)` mid-cycle | Working restarted with 45 min; next break lasts 10 min | FR-31 |
| TC-ENG-09 | `ApplyTiming` while paused | Stays paused, `Remaining = new interval` | FR-31 |
| TC-ENG-09a | Update only the break length during a paused break | Current countdown and phase length stay fixed. The next break uses the new length. | FR-31 |
| TC-ENG-10 | Timer callback fires early (clock behind deadline) | Re-arms for remainder; no transition | `02` §4.3 |
| TC-ENG-11 | Clock jumps +2 h past Working deadline (resume), then `NotifySystemResumed` | `BreakStarted` once with `Lateness ≈ 2 h − 60 min` | FR-04 |
| TC-ENG-12 | `NotifyAway(≥ Break)` while Working, both before and after the deadline | Fresh Working interval, **no** `BreakStarted` | FR-06 |
| TC-ENG-13 | `NotifyAway(< Break)` with deadline passed | Normal `BreakStarted` | FR-06 |
| TC-ENG-14 | Break deadline passed while away ≥ Break | Working fresh, no end alert | FR-06 |
| TC-ENG-15 | Snapshot semantics | Paused ⇒ `EndsAtUtc == null`, `Remaining` frozen; running ⇒ `EndsAtUtc` set | `02` §4.1 |
| TC-ENG-16 | Concurrency: 1,000 random calls from 4 threads | No exceptions, invariants hold (exactly one armed timer when running, none when paused) | R2, R3 |

## 2. Settings, validation, formatting tests — automated

| ID | Scenario | Expected | Covers |
|----|----------|----------|--------|
| TC-SET-01 | Defaults | 60/5/sound on/default/80/… as PRD §10 | FR-02 |
| TC-SET-02 | Validate: interval 0, 481, break 0, 61, break ≥ interval | Specific `ValidationError` per field | FR-02 |
| TC-SET-03 | Sanitize out-of-range values | Clamped; `break < interval` repaired; never throws | R6 |
| TC-SET-04 | Sanitize `CustomFileName` with `..`, `\`, `/`, wrong extension | Reset to default sound | NFR-10 |
| TC-SET-05 | JSON round-trip (source-generated context) | Equal records; camelCase; enums as strings | D8 |
| TC-SET-06 | Unknown/missing JSON fields | Defaults for missing, ignored for unknown | R6 |
| TC-SET-07 | Corrupt `settings.json` | Renamed `settings.corrupt-*.json`, defaults loaded, notice flagged; max 3 kept | NFR-07 |
| TC-SET-08 | Atomic write interrupted (simulate tmp file left behind) | Original intact; next save succeeds | FR-31 |
| TC-SET-09 | Seed merge: valid seed + no settings | `settings.json` created with seed values; seed deleted | FR-41, FR-42 |
| TC-SET-10 | Seed invalid (interval 999, bad sound name) | Defaults for bad fields; app runs | FR-42 |
| TC-SET-11 | Seed present *and* settings exist | Seed ignored/deleted; settings unchanged | FR-44 |
| TC-SET-12 | `TimeFormat`: 0 s, 59.1 s, 60 s, 59 m 59.5 s, 1 h, 1 h 1 s, 8 h | `0:00`, `1:00` (round-up), `1:00`, `60:00`, `60:00`, `1:00:01`, `8:00:00`; no allocation in `TryFormat` | FR-20 |

## 3. UI tests (manual, M3/M6)

| ID | Check | Covers |
|----|-------|--------|
| TC-UI-01 | Compact layout at 100/125/150/175/200% scaling; no clipping of `H:MM:SS` | NFR-08 |
| TC-UI-02 | All five states render per `03` §1 (use `--demo` in Debug) | FR-20 |
| TC-UI-03 | Drag from any non-button area; position persists after restart | FR-21 |
| TC-UI-04 | Light, dark, system theme; live switch via OS setting | FR-24 |
| TC-UI-05 | High Contrast mode legible | NFR-08 |
| TC-UI-06 | Keyboard only: Tab order, Space/Enter, focus ring visible | NFR-08 |
| TC-UI-07 | Narrator reads buttons and time label; phase change announced once | NFR-08 |
| TC-UI-08 | UI timer stops when hidden/minimized (log or ETW shows no ticks) | R3 |
| TC-SET-UI-01 | Open/close settings: window grows/shrinks, stays on-screen | FR-30 |
| TC-SET-UI-02 | Invalid interval/break show messages; Save disabled | US-05 |
| TC-SET-UI-03 | Browse: reject > 10 MB and wrong type with specified messages | FR-12 |
| TC-SET-UI-04 | Browse valid file: copied to `sounds\custom-alert.<ext>`; original deleted afterwards; Test still plays | FR-43 |
| TC-SET-UI-05 | Test button plays at selected volume; respects mute | FR-12 |
| TC-SET-UI-06 | Change interval → timer restarts, notice shown | FR-31 |
| TC-SET-UI-07 | Toggle Autostart → HKCU Run value appears/disappears | FR-52 |
| TC-SET-UI-08 | Esc cancels, Enter saves | `03` §2 |
| TC-SET-UI-09 | Settings opened during a break | `03` §9 |
| TC-SET-UI-10 | Panel disposed after close (memory returns toward B2) | R4 |

## 4. Lifecycle and alert tests (manual, real Windows)

| ID | Check | Covers |
|----|-------|--------|
| TC-LIF-01 | Minimize and close both hide to tray; process keeps running | FR-22 |
| TC-LIF-02 | Tray left-click toggles; double-click shows; menu items enabled/disabled per phase | FR-23 |
| TC-LIF-03 | With `LowMemoryMode`, no Form exists in tray-only state (Process Explorer: no window handle besides hidden message window) | R4 |
| TC-LIF-04 | Quit from tray removes tray icon immediately (no ghost icon) and releases the mutex | FR-22 |
| TC-LIF-05 | Second launch shows the existing widget; no second process | FR-50 |
| TC-LIF-06 | `--autostart` with "start minimized" on → tray only; off → widget shown | FR-51 |
| TC-LIF-07 | Position saved on hide; restored; clamped when the monitor was unplugged | FR-21 |
| TC-LIF-08 | Sleep 2 min and resume with 60-min cycle → no false alert; after sleeping past the deadline, behavior matches TC-ENG-11/12/13 | FR-04, FR-06 |
| TC-LIF-09 | Lock screen ≥ break length then unlock → silent fresh interval | FR-06 |
| TC-LIF-10 | Change system time manually (±1 h) → no crash; engine re-evaluates | NFR-07 |
| TC-ALR-01 | Break start: sound, toast, and full-screen overlay on every monitor within 1 s when enabled | FR-10 |
| TC-ALR-02 | Verify each overlay covers the monitor and taskbar. Add 2 minutes on one screen, verify every countdown updates, then skip on another. Verify natural completion dismisses all overlays as well. | FR-14, FR-15 |
| TC-ALR-03 | Break end: soft sound + toast; stale (> 10 s) end alert suppressed | FR-11 |
| TC-ALR-04 | Custom `.mp3` and `.wav` play; volume honored (verify MCI vs NAudio gate) | FR-12 |
| TC-ALR-05 | Delete the custom file → default chime + one-time notice | FR-13 |
| TC-ALR-06 | Corrupt/zero-byte audio file → default chime + notice; no crash | FR-13 |
| TC-ALR-07 | No audio device (disable device) → silent, no crash, logged | FR-13 |
| TC-ALR-08 | Bluetooth headset connect/disconnect around a break | NFR-07 |
| TC-ALR-09 | Focus Assist suppresses the notification. Sound and overlay still work when enabled. | R-3 |
| TC-ALR-10 | Sound stops by 30 s with a long file | FR-12 |
| TC-ALR-11 | While a long custom sound is playing, skip the break and verify playback stops. On the next break, mute from one overlay and verify playback stops, all buttons show Sound muted, and the countdown continues without an ending chime. | FR-15 |

## 5. Installer tests (clean VMs, M7)

| ID | Scenario | Expected | Covers |
|----|----------|----------|--------|
| TC-INS-01 | Fresh install, standard user, defaults | No UAC; 60/5/default chime; autostart value present; app launches from Finish | FR-40, FR-41 |
| TC-INS-02 | Custom 45/10 + `ding.mp3` | First run shows 45:00; break 10:00; ding plays; `sounds\custom-alert.mp3` exists | US-01, FR-43 |
| TC-INS-03 | Invalid interval/break/sound entries | Exact messages from `04` §4; cannot proceed | FR-42 |
| TC-INS-04 | Sound path with spaces and non-ASCII characters | Copied and playable | FR-43 |
| TC-INS-05 | Delete original sound after install | Still plays | FR-43 |
| TC-INS-06 | Autostart unchecked | No `Run` value; app does not start at sign-in | US-08 |
| TC-INS-07 | Upgrade over modified settings | Page skipped; settings intact; running app closed and relaunched | FR-44 |
| TC-INS-08 | Re-run same installer | No data loss | FR-44 |
| TC-INS-09 | Uninstall, answer No to delete data | App, shortcut, `Run` value removed; `%LOCALAPPDATA%\StandUp` kept | FR-45 |
| TC-INS-10 | Uninstall, answer Yes | Data directory removed | FR-45 |
| TC-INS-11 | `/VERYSILENT` no params | Defaults seeded; no UI | FR-46 |
| TC-INS-12 | `/VERYSILENT /Interval=45 /Break=10 /Sound="C:\My Sounds\a.mp3" /Autostart=0` | Values applied | FR-46 |
| TC-INS-13 | Install while the app is running | Setup detects/closes it (AppMutex + Restart Manager) | `04` §2 |
| TC-INS-14 | Windows 10 22H2 and Windows 11 both pass TC-INS-01…13 | — | NFR-09 |

## 6. Manual regression matrix (M9)

Run the lifecycle, alert and settings cases on each row:

| Dimension | Values |
|-----------|--------|
| OS | Windows 10 22H2, Windows 11 (latest) |
| DPI | 100%, 125%, 150%, 200%; mixed-DPI dual monitor |
| Theme | Light, Dark, High Contrast |
| Power | Sleep/resume, hibernate, lock/unlock, fast user switching, lid close |
| Audio | Speakers, Bluetooth headset, no device, muted system volume |
| Notifications | Normal, Focus Assist (priority only / alarms only) |
| Settings file | Missing, corrupt, hand-edited out-of-range values, read-only profile folder |
| Time | Manual clock change, time-zone change, DST boundary |

## 7. Performance and soak tests

See `05-PERFORMANCE.md` §4–§5 (B1–B9, S1–S4). Record results in the release PR.

## 8. Security and privacy checks (M9)

- [ ] No outbound connections during a 1 h run (Resource Monitor → Network; `netstat -ano` for the PID)
- [ ] Manifest `asInvoker`; no UAC at install, run, or uninstall
- [ ] Registry writes limited to the one `Run` value (Process Monitor capture)
- [ ] File writes limited to install dir and `%LOCALAPPDATA%\StandUp\` (Process Monitor)
- [ ] Malicious `settings.json` (path in `customFileName`, huge numbers, deep nesting) handled safely
- [ ] Installer signed (release) and checksum published

## 9. Defect severity (Nielsen scale)

0 none · 1 cosmetic · 2 minor (fix if time) · 3 major (fix before release) · 4 catastrophic (blocks release). Release requires **zero** open severity 3–4 defects.

## 10. Requirement traceability (summary)

| Requirement | Verified by |
|-------------|-------------|
| FR-01…06 | TC-ENG-01…16, TC-LIF-08…10 |
| FR-10…15 | TC-ALR-01…10 |
| FR-20…25 | TC-UI-01…08, TC-LIF-01…07 |
| FR-30…33 | TC-SET-UI-01…10, TC-SET-01…08 |
| FR-40…46 | TC-INS-01…14, TC-SET-09…11 |
| FR-50…52 | TC-LIF-05…06, TC-SET-UI-07 |
| NFR-01…04 | `05` B1–B9, S1–S4 |
| NFR-05, 10 | §8 |
| NFR-07 | TC-ALR-05…08, TC-LIF-08…10, TC-SET-07 |
| NFR-08 | TC-UI-01, 05, 06, 07 |
