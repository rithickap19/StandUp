# 05 — Performance and Memory Budget

Related: [PRD](01-PRD.md) NFR-01/02/04 · [Architecture](02-ARCHITECTURE.md) D3–D5 · [Tests](07-TEST-PLAN.md)

Low memory is a headline feature. These budgets are **release gates**. Numbers are targets calibrated for a self-contained .NET 10 WinForms app; M8 validates them on real hardware, and §8 says what to do if they cannot be met.

---

## 1. Budgets

Metric: **private working set of `StandUp.exe`**, steady state (5 min after the state is entered, no interaction), Release build, published as in `AGENTS.md` §6, on the reference machine (§6).

| ID | State | Target | Hard ceiling |
|----|-------|--------|--------------|
| B1 | Tray-only (no Form alive) | ≤ 20 MB (aim 10–15) | 25 MB |
| B2 | Widget visible, compact | ≤ 40 MB (aim 30) | 55 MB |
| B3 | Settings panel open | ≤ 50 MB | 65 MB |
| B4 | Growth after 24 h soak vs 10-min baseline, each state | ≤ 5% | 10% |
| B5 | CPU, 1-min average | tray-only < 0.1%, visible < 0.5% | tray-only 0.3%, visible 1% |
| B6 | Wake-ups | tray-only: engine deadlines only (+ tooltip if timer fallback); visible: 1/s | — |
| B7 | Startup | tray ready ≤ 700 ms; widget ≤ 300 ms after tray click (warm) | 1.5 s / 600 ms |
| B8 | Published size / installer size | ≤ 220 MB / ≤ 80 MB | — |
| B9 | Handles (tray-only) / GDI objects (visible) | ≤ 250 / ≤ 60 | — |

Budgets are measured, not guessed: every PR touching engine, window lifecycle, UI weight or dependencies reports before/after numbers (AGENTS.md §8).

## 2. Design rules (the memory commandments)

1. **Hidden = disposed** (`LowMemoryMode`): dispose `WidgetForm` and `SettingsPanel`, then `MemoryTrimmer.TrimSoon()` (aggressive blocking compacting GC + working-set trim). Trim on transitions only, never on a timer.
2. **No polling.** One one-shot engine timer. The 1 Hz UI timer exists only while the widget is visible and non-minimized.
3. **Few assemblies.** Avoid `System.Linq`-heavy code, `Regex`, `System.Net.*`, `System.Xml`, `System.Data`, WinRT, WPF, reflection-based JSON, `ResourceManager`/`.resx`. Check loaded modules in M8 (`Process.Modules` / Process Explorer) and justify every non-essential one.
4. **Source-generated JSON** only. Never instantiate a reflection `JsonSerializerOptions`.
5. **Cheap UI:** standard flat controls, no custom-drawn bitmaps, no gradients, no per-pixel alpha, no large images, no animations. Cache `Font`/`Brush`/`Pen`; dispose all GDI objects; icons are small `.ico` files.
6. **Audio device only while playing.** Close the MCI alias on completion or after 30 s.
7. **No leaks:** unsubscribe from `SystemEvents`, engine events and `NotifyIcon` events on exit and on Form disposal; no static references to Forms/controls; dispose `ToolTip`, `Timer`, `ContextMenuStrip`.
8. **Allocation hygiene on the 1 Hz path:** `TimeFormat.TryFormat` into a reused buffer/`string.Create`; no LINQ, no closures, no boxing.
9. **No logging noise:** warn+ only in Release, size-capped file.
10. **No background threads of our own.** (`SystemEvents` and the thread pool are the only extra threads.)

## 3. Runtime and publish configuration

Already in the csproj (`02` §3). Tune and measure each one individually in M8; keep only what helps.

| Setting | Value | Purpose |
|---------|-------|---------|
| `ConcurrentGarbageCollection` | `false` | No background GC thread |
| `ServerGarbageCollector` | `false` | Workstation GC |
| `TieredPGO` | `false` | Less instrumentation overhead |
| `System.GC.ConserveMemory` | 5 (try 0–9) | More aggressive compaction |
| `InvariantGlobalization` | `true` | No culture data loading (English-only app) |
| `PublishReadyToRun` | `true` | Less JIT, lower startup/memory |
| `SatelliteResourceLanguages` | `en` | Smaller publish |
| `System.GC.RetainVM` | `false` (default) | Return memory to the OS |

Experiments (only adopt if measured gain ≥ 5% and no regressions; verify they are supported for WinForms on the current SDK first): `TieredCompilation` quick-jit settings, `System.GC.HeapCount`/`GCHeapAffinitizeMask` (workstation: n/a), partial trimming of non-UI assemblies. **Do not** enable `PublishTrimmed` for the WinForms app unless the current Microsoft docs explicitly support it.

## 4. Measurement

### 4.1 Manual (Task Manager → Details → add column "Memory (private working set)"), plus:
- **Process Explorer / VMMap** for private vs shared breakdown.
- `dotnet-counters monitor --process-id <pid> System.Runtime` (GC heap size, gen sizes, allocation rate).
- `dotnet-gcdump collect` + PerfView for heap composition when B2 is missed.
- **Windows Performance Recorder / ETW** for wake-ups and CPU in the tray-only state.

### 4.2 Scripted

From the repository root, measure the published build after a five-minute warmup and sample CPU for one minute:

```powershell
powershell -NoProfile -File scripts/measure-memory.ps1 -StartHidden -BudgetMB 20 -HandleBudget 250
powershell -NoProfile -File scripts/measure-memory.ps1 -BudgetMB 40
```

Close any existing StandUp instance before launching a new sample. To measure an existing instance, pass `-ProcessId` and put it into the desired state before starting. Use `-BudgetMB 50` for a settings-open measurement and `-OutputPath` to save the JSON result. The script reports process private working set, average CPU as a percentage of total processor capacity, and process handles. Pass a handle budget only for the tray-only B9 measurement.

### 4.3 Debug-only memory log
A `#if DEBUG` flag `--memlog` appends `timestamp, privateWS, gcHeap, handles, gdiObjects` once per minute to `logs\mem.csv` for soak tests. Never compiled into Release.

## 5. Soak tests

| Test | Procedure | Pass |
|------|-----------|------|
| S1 24 h tray-only | Start, hide to tray, `--memlog` equivalent via the scripted sampler every 5 min | B1 holds; B4 growth ≤ 5% |
| S2 24 h widget visible | Same, widget visible, intervals 2 / 1 min to force ≥ 700 cycles | B2 holds; B4 |
| S3 Open/close churn | Script 1,000 hide/show cycles (and 500 settings open/close) | No handle/GDI/memory growth beyond 5% after trim |
| S4 7-day run | Normal intervals on a daily-use machine incl. sleep/resume and lock/unlock | 0 crashes; reminder accuracy ±1 s while awake |

## 6. Reference machine and reporting

Reference: Windows 11 22H2+ x64 VM, 4 vCPU, 8 GB RAM, 100% scaling, no other user apps running, Defender on. Also spot-check on a Windows 10 22H2 VM. Report in the PR: OS build, .NET runtime version, B1/B2/B3 numbers (median of 3 runs), and the delta against `main`.

On December 6, 2026, an installed-build diagnostic on a 16-logical-processor Windows 11 PC measured 6.1 MiB private working set and 853 process handles in tray-only state after a five-minute warmup and a one-minute CPU sample. Fresh-process probes started around 296–310 handles. Delaying tray-menu creation saved about five handles in paired probes, so that change was dropped. B9 still needs investigation and verification on the reference VM.

## 7. CI gate

`ci.yml` runs the scripted measurement on `windows-latest` for B1 and B2. Because hosted runners are noisy, CI **fails only above the hard ceiling** and records the number as an artifact; the *target* is verified on the reference machine before release (M9).

## 8. Escalation gate (if budgets are missed)

Follow in order, stopping when budgets are met; record each attempt with numbers in the PR:

1. Re-check commandments §2 (loaded assemblies, handle/GDI counts, GC settings, leaks).
2. Simplify the UI: fewer controls, single custom-painted surface for the compact view, lazy creation of everything not on screen.
3. Make `LowMemoryMode` behavior stricter (dispose tooltips/menus created by the Form, trim after every hide).
4. Time-boxed spikes (≤ 2 days each), reported side by side:
   - **Spike A:** compact widget as a hand-written Win32 window with Native AOT (C# + `CsWin32`/P/Invoke, no WinForms).
   - **Spike B:** the same app on **.NET Framework 4.8.1** WinForms (see PRD Open Question 1).
5. Product owner picks: relax the ceiling, or adopt Spike A/B. The Core/App split keeps `StandUp.Core` reusable in all cases.

## 9. Performance acceptance checklist

- [ ] B1–B9 measured and recorded on the reference machine
- [ ] S1–S4 completed with results attached to the release PR
- [ ] Loaded-module list reviewed; no unexplained assemblies
- [ ] No timers running in tray-only state (verify with ETW / `dotnet-counters`)
- [ ] Release build has no `--memlog` or debug-only code paths
