# 227. Unseen-check cost probe and the central unseen table

Status 2026-11-02: probe merged to master and built (game-copy/ts3native.asi.unseencost1, ts3fixes.package.unseencost1; native selftest and selftest-all pass), not run yet; first data from the unseen-anim-ab rerun (probe on in both arms). ts3fixes switch `unseencost` (off, test runs only), ts3native `[UnseenCost] Enabled=0` (0.36.154, counters v148 `uc*`), ts3fixes counters 690-743. Queue `tools/harness/queues/unseen-cost-probe.json`, report `tools/harness/unseen-cost-report.ts`.

## 1. Why

Rodney's idea (2026-11-02): every one of our unseen fixes asks "can the player see this Sim?" its own way, several times per Sim per tick. One central, cached answer per tick would make the rules consistent and could save time. Before building it, measure what the checks cost now and how often the same Sim is asked twice in one tick. [inferred] until the probe runs: the checks are cheap one by one; the question is the sum and the repeats.

## 2. What the probe measures

Per check site: calls, top-level calls (not inside another timed site), and 1 call in 16 per site timed (script: `StopWatch` us, wrap-safe uint clock; native: QPC ticks summed in 64 bits). The sites nest (`SimUnseen` -> `FarFromViewers` -> `RefreshViewers`; `UfcTaskSimUnseen` -> `UfcListed` + `UnObjClass`), so per-site ms/s is inclusive and the total adds the top-level calls only.

| Part | Sites (index) |
|---|---|
| script (`UnseenCost.cs`, `kUc*`) | 0 `FarFromViewers`, 1 `RefreshViewers`, 2 `SimUnseen`, 3 `TownieUnseen`, 4 GoHome `Unseen`, 5 `UfPosUnseen`, 6 `UfLotSeen`, 7 `UfGoalUnseen`, 8 `DisposeSpreadUnseen`, 9 `EveryN.Unseen` (the 3 throttle gates), 10 `UfWhy` |
| native (`unseencost.cpp`, `UC_*`) | 0 `UnObjClass`, 1 `UtWhy` (the [UnseenThrottle] list rule), 2 `UtViewerWhy`, 3 `UfcAgentUnseen`, 4 `UfcTaskSimUnseen`, 5 `UfcListed`, 6 `AaNearVisible`, 7 `UnRefreshCamera` |

Also: the script checks' interop calls (`World.IsObjectOnScreen` from the unseen checks, `UfCamAsk`, `RefreshViewers` reads that did the work), and the repeat ratio: script Sim asks / distinct Sims per sim tick (sites 2, 3, 4, 8, 10), native `UnObjClass` asks / distinct objects per locomotion pass (`unPasses`, sim thread). The ratio is what a per-tick table saves on the classification itself.

Counters: ts3fixes `[690 + 4 i]` calls, `[+1]` top-level, `[+2]` timed, `[+3]` timed us (site i 0..10); `[734]` IsObjectOnScreen, `[735]` UfCamAsk, `[736]` RefreshViewers reads, `[737]` Sim asks, `[738]` distinct Sims summed over ticks, `[739]` ticks with the probe on, `[740-743]` calibration pairs / us, floor pairs / us (agent names `unseencost_*`). ts3native v148 at `0x55F0`: `ucReady`, `ucN[8]`, `ucTop[8]`, `ucSampled[8]`, `ucUs[8]`, `ucAsks`, `ucDistinct`, `ucPasses`, `ucSelfN`, `ucSelfNs`, `ucFloorN`, `ucFloorNs` (docs/registry.md).

## 3. The probe's own cost (measurement-tool cost rule)

Each wrapped call pays a counter increment and a depth count; every 16th also two clock reads. That cost is measured in the run, not assumed:

- **calibration:** every ~1024 script calls (top level only, so it never sits inside a timed call) 16 Begin/End pairs plus Sim notes run on scratch counters; every 4096 native calls 64 wrapped no-op calls plus 64 table notes. Their time / count = the probe's cost per call.
- **floor:** one bare clock pair per calibration; each timed sample carries one clock read, so the report subtracts the floor from every sample's mean.
- **nested overhead:** the probe cost of nested calls lies inside the top-level samples; the report subtracts (calls - top-level calls) x cost per call from the total.

The report prints the probe's own ms/s. If it passes ~2-3% of the sim budget, the numbers are suspect (tool-cost rule) and the run is a correctness run only.

## 4. Decision rule

From `node tools/harness/unseen-cost-report.ts unseen-cost-probe-<date>-<job>` on BP and IP (10 min each, release ini + fixes plus every unseen consumer on, so all sites run):

- **Build the central per-tick unseen table** only if the total unseen-check cost (script + native, top level, probe subtracted) is **> ~2 ms/s** on either world, **or** the repeat ratio is **>= 3** (most asks are repeats of one Sim in one tick).
- Else do not build it for speed. The consistency argument alone (one rule set) can still justify it later, as a refactor (docs/23 #18, after Mono).

## 5. Design sketch (only if §4 says build)

- **Native per-frame table** (ts3native, sim thread): at the start of each locomotion pass (where `UnRefreshCamera` runs now), walk the Sims once and set per Sim one bit word: on screen (frustum test, the `UnObjClass` sphere), within camera reach (max(80 m, 2 x camera height)), within 80 m of an active-household Sim (the household table ts3fixes pushes now), active household / selectable, parented. Lots get the same bits from their bounding circle (today's `UfLotSeen` rule). Keyed by object id, a few hundred entries, rebuilt each pass: no stale answers.
- **Script fetch once per tick:** ts3fixes reads the table once per sim tick over the existing GetOption2 channel (a block read keyed by tick number) into a `Dictionary<ulong, int>`; `RefreshViewers`' camera reads move into the same step.
- **All predicates read it:** `FarFromViewers`, `SimUnseen`, `TownieUnseen`, GoHome `Unseen`, `UfWhy`, `UfPosUnseen` (for Sims; free positions keep the point test), `UfLotSeen`, `DisposeSpreadUnseen`, and natively `UnObjClass` callers, `UtViewerWhy`, `AaNearVisible`, the `Ufc*` checks. Each keeps only its own extra conditions (posture, followers, routing state).
- **Consistent rules:** one definition of "unseen" (frustum + reach + household distance + not selectable) for every fix; today the script uses `IsObjectOnScreen` (EA's model bounds) and native a fixed 1 m sphere (`UnObjClass` shortcut), so a Sim can be "seen" by one and "unseen" by the other in the same tick [verified in the source: unseen.cpp `UnObjClass`, Fixes.cs `TownieUnseen`].
- **Cost to beat:** the measured total from §4 minus one table build (one frustum test per Sim per pass) and one fetch per tick.
