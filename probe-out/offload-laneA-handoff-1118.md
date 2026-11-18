# Offload lane A handoff 2026-11-18 (~17:45 PHT)

Source list: probe-out/offload-inventory-1118.md §3-§4. Lane A = items 1 (JobQueue), 2 (lot streaming + thumbnail), 3 (routing remainder).

## State

Branch `feature/offload-a-1118`, worktree `.claude/worktrees/offload-a-1118`, commits d8e342a8c + d71b58dd1 (rule-review
fixes). ts3-rule-reviewer: 1 MAJOR (thumb hook not gated) + 3 minor, all fixed in d71b58dd1. selftest-all 262 PASS 0 FAIL,
native selftest ok. NOT merged: the main checkout has uncommitted docs/registry.md + registry-reservations.json edits
(other lanes' reservations), so the merge goes to ts3-merger / `tools/agent-merge.cjs` (then `finish feature/offload-a-1118`).
Merge note: `resV211[16]` must be replaced by laneB's v211 fields; sizeof stays 0x68A0.

Build: `ts3native.asi.offload-a-1118` 0.36.278-offloada1, sha256 c80e0dcc0b4df0120378d69679fd30c28e13ae010ab069fac5fa755128f126cd,
ini acd37738b2c0e0f00b1992ea9ab91c2b11a710cc556c3696e064e80a196e9e56 (both in docs/data/builds.json; copies in
game-copy/ts3native.asi.offload-a-1118 / game-copy/ts3native.ini.offload-a-1118). Base = master 0.36.277-unseenmeas1.

1. **[JobQueue] SimSkipShared + Workers** (docs/36 §8 #13/#14, jobqueue.cpp): no rot. All 10 addresses have EA 1.69 and
   retail 1.67 rows; `node tools/ts3addr-check.ts` ok, `node tools/retail-port-check.ts --other game-copy/retail/TS3W.exe`
   1499/1499 rows 0 FAIL [verified 11-18]. Counters v23 jq* (+0xBF0), `--ab simskipshared` (native-switches.ts +0xBF4),
   agent.js names, repro `jobqueue-shared` all exist. Sim pump time per pass comes from [LotStream] `pumpUs` (RunJobs
   entry detour; JobQueue uses the vtable slot 0xFD97C8, both coexist), so no new JobQueue counter was needed. Defaults
   stay `SimSkipShared=0`, `Workers=1`. Apex area: after timing, send Apex a proposal with proof (memory
   apex-area-experiments-first); S3SS signature window 0xD81FC3 is untouched (slot patch, not call site).
2. **Lot streaming + thumbnail**: new `[LotStream] Thumb=1` (default 0) times `ThumbnailManager_CreateThumbnailTexture
   0xD5D910` on the sim thread (thiscall, 5 args, `ret 0x14` [verified asm]); counters v212 `thumbCalls/thumbUs/
   thumbMaxUs/thumbOffSim` at 0x6890, `lsReady` bit 128; selftest case. Placeholder `resV211[16]` at 0x6850 holds laneB's
   v211 (`[GC] SubTimers gct*`): the merger swaps it for laneB's fields. No offload built: lot add/remove touch the scene
   and script objects on the sim thread (not pure decode/IO), and the thumbnail call creates the D3D texture and queues
   the request under lock 0x1088330 in the same call, so deferring it changes when the texture exists for the IC caller
   [inferred, docs/43 §1/§4]. Diag first.
   Caveat: `[LotStream]` stands down when an Apex Lot* feature is on (apex.cpp AXF_LOT); the diag queue's logRequire
   on "OK   lot stream" then FAILs the job visibly. Rerun that job with Apex's lot features off; never set
   `[Compat] ApexStandDown=0` (both would hook the same sites).
3. **Routing remainder**: not started (static only, below).

## Queues (written, dry-run checked, NOT launched)

- `tools/harness/queues/offload-a-diag-1118.json` **RUN FIRST** (~45 min): BP + IP 10 min, `--ab simskipshared` 2-min
  slices, LotStream + Thumb + SyncWait timers. Decides whether 1 is worth timing (shared jobs on the pump >= ~1 ms/s in
  the off arm) and whether a thumbnail offload design is worth it (thumbUs >= ~1 ms/s or thumbMaxUs >= 50 ms).
- `tools/harness/queues/offload-a-jobqueue-correct-1118.json` (correctness, ~45 min): CAS repro `jobqueue-shared` + BP/IP
  10 min with SimSkipShared=1 Workers=2; gates jqReady>=7, jqSimSkipPasses>=1, jqWorkerJobs>=1, 0 script errors.
  Missing before default ON: a save + reload spot check from the save matrix.
- `tools/harness/queues/offload-a-jobqueue-time-1118.json` (timing, needs quiet machine, ~90 min incl. smoke): ABBA
  `--ab simskipshared` 27 min BP + IP, Workers=2 both arms. Run only after the diag shows work and correctness passes.

## Next agent (routing remainder, item 3): exact brief

Goal: own-task A10 replans async, route-IC plans async, fewer sim waits behind route jobs. Static first, then design
doc, then build in pieces. Household + selected Sim exact (vanilla); unknown scope = household.

What already exists (read, do not rebuild):
- `[RouteAsync] Kinds` (docs/87 §5 design A10, counters v40 ar*): bit mask of IC collect detours 1 = Replan 0x765490,
  2 = PlanFromPoint 0x765240, 4 = ReplanFromPosition 0x765550; `KindsMode` 0 = shadow. Built 0.22.0, **never run** with
  own-task Kinds; `ForeignKinds=4` (docs/176) ships ON. `KindDeadlines` (v134), `KdExemptSeen` (v165, docs/264).
- `[RouteAsync] H2Ic` (docs/177 §4, counters v102 hx*): a start hold during 7 footprint-writing script ICs. It is a
  race guard that Kinds/async route ICs need, not an offload by itself; OFF, A/B queue route-goal-ab.json never run.
  `RefcountGuard` (docs/177 §7) is the paired guard.
- Waits behind jobs: P6 was STOPPED (docs/adr, "P6 stopped"); do not reopen P6 A_HOLD without Rodney. The live levers are
  CutOnWait (docs/850), KdUncutCeilMs (docs/264), JobYield (docs/183). docs/134 (sync fallbacks), docs/185 (post-plan
  callbacks), docs/240 (async jig sync) list the known async hazards.
Steps:
1. RUN FIRST queue (write it, do not launch): one `[RouteJobPhases]` / syp* diag job per world (BP, IP, SV) on master
   that splits the route 65 / 53 / 11 ms/s into sync plans by reason (own Replan / PlanFromPoint / ReplanFromPosition /
   IC plans) vs waits behind jobs (rtLock, rtJob). Build only for the largest reason.
2. Static (ts3-static-re, REA on game-copy): for Kinds bits 1 and 2 on own-task plans, list the managed callers
   (Route.Replan / PlanFromPoint users in the script DLLs), what they read right after the IC returns (script-visible
   ordering: a caller that uses the route result in the same tick cannot go async), data touched by the job vs the sim
   thread (+0x918 lock, footprint refcounts -> needs H2Ic + RefcountGuard), and the household / selected / unknown
   exemption point (reuse `HhExempt`; household and selected stay sync = vanilla).
3. Design doc: reserve the number with `node tools/registry.ts reserve doc --for "routing offload remainder"`, index line
   in docs/index.md, new inferences in docs/51 (reserve a ledger section the same way).
4. Build in pieces behind default-off switches (e.g. `Kinds` own-task gated to unseen NPCs only, `H2Ic=1` +
   `RefcountGuard=1` as its prerequisites in the same arm), each with selftest, builds.json row, a correctness queue
   (BP 10 min, read-back regexes with regexCases, scriptErrorsMax 0, household untouched) and a timing queue (ABBA
   `--ab asyncreplan`, needs quiet machine).
Compile rules: no MSBuild/cl/csc while a TIMING job runs (night chain 22:00-~08:00 PHT; `node tools/harness/track.ts
status`, chain-night-1118.sh); one compile at a time; no game launches.

## Open questions for Rodney

- JobQueue default ON needs Apex's agreement (engine job placement is their area): OK to send the proposal once timing
  shows >= 3-5 ms/s?
- If the diag shows the thumbnail fill is large: is a deferred-texture design (texture created on the device thread,
  placeholder until ready, script-visible only through the request state) acceptable, or diag only?

## Agent 2 (routing remainder, item 3) — 2026-11-18 ~17:30 PHT

Branch `feature/offload-a2-1118`, worktree `.claude/worktrees/offload-a2-1118`, docs/288, ledger §517, counters v213.
Build `ts3native.asi.offload-a2-1118` 0.36.281-offloada2, sha256 347e593a35e7611617d696bf4d358b9b916ff41426f5cc40e61aa4dad21b3e54,
ini ed928671d0dd54e2fbeac9f60828c2b5d71b9e0c86e6d57e30cb94d69d86bbfc (game-copy copies, builds.json rows).
Built: `ArOwnGateOk` — own-task `[RouteAsync] Kinds` STARTs only for routes ts3fixes reports unseen (scope 2); KindsMode 1 also
needs H2Ic (7/7, Mode 1) + RefcountGuard (Mode 1). No new switch (household rule on a default-off switch); `Kinds=0` stays.
HouseholdToo lifts the scope part only. MERGED to master 71796e571 (v213 fills the slot gc-markhelpers-p2 held as resV213[2]);
laneB v211 gct* already in master.
Queues (dry-run clean, NOT launched): `offload-a2-route-diag-1118` **RUN FIRST** (BP/IP/SV, ~45 min), then
`offload-a2-kinds-correct-1118` (~30 min), `offload-a2-kinds-time-1118` (needs quiet machine, ~75 min). Decision rule docs/288 §3.

### For whoever reads the diag results (Rodney's answers 11-18)
- JobQueue (`offload-a-diag-1118` / timing): once timing shows >= 3-5 ms/s, send Apex the proposal with the numbers.
- Thumbnails: if `offload-a-diag-1118` shows the thumbnail fill large (thumbUs >= ~1 ms/s or thumbMaxUs >= 50 ms), build the
  deferred-texture design (texture on the device thread, placeholder until ready, script-visible only via request state),
  default off.
- Route diag: Kinds=3 correctness + timing only if unseen own Replan/PlanFromPoint sync time >= ~3 ms/s (arShadow x mean
  arSyncUs); if waits (haUs[0] + haUs[2]) dominate, park Kinds; P6 stays stopped (ADR 0005).

### Next (after the route diag)
- Diag says Kinds worth it: run `offload-a2-kinds-correct-1118` (first live H2Ic Mode 1 use), check the refusal split for
  route-event callbacks / GoHereWith leader replans (ledger I-517-3), then the timing queue; save + reload spot check before ON.
- Diag says waits dominate: park Kinds (docs/288 §3); no P6 work without Rodney.

## offload-a-diag-1118 results (read 11-18, daytime run)

Both jobs VOID by the noise gate (bp: clock fell to 137%; ip: others 52% of game CPUs). Counter deltas are still usable for shares, not for absolute ms/s.
- Thumbnail fill (0xD5D910 on the sim thread, ~720 s window): bp 18 calls, 87 us total, max 13 us (0.0001 ms/s, 0.025 calls/s); ip 0 calls. Far below the 1 ms/s / 50 ms bar. thumbOffSim 953 / 1144 (off-sim calls dominate). Call: NO-BUILD deferred-texture; thumbnails are not a sim-thread cost on these worlds.
- Lot streaming timers did not stand down (ApexStandDown=1 only for the Apex-owned switches; lsMode=1, lsReady=191). bp: 909 lot adds, lotAdd 25 ms total (0.035 ms/s, max 177 us), lotRemove 3.8 ms. ip: no new adds in window. lotScore (814 -> 21.7k calls) 0.63 ms/s bp, 1.78 ms/s ip, max single call 10 ms (bp) / 85 ms (ip, all-time max): the one timer worth a look.
- JobQueue (jqSimMode=0, diag only): jqSimSkipPasses 15.8k/16.2k of ~28k pumps (~57%), jqSimSharedJobs +1.6k bp / +0.7k ip, jqRenderJobs +61k / +79k, worker jobs +155k / +90k. No ms/s timing yet (VOID, no timing arm) so the Apex proposal waits for a quiet-machine timing run.

### Route diag result (offload-a2-route-diag-1118, 11-18, daytime; Kinds=7 KindsMode=0 shadow, 600 s/world)
Source: probe-out/queue/offload-a2-route-diag-1118-2026-11-18-{bp-route-split-1014,ip-route-split-1027,sv-route-split-1108}-native.json (`after`, assumed ~0 at start).
Unseen = arShadow x mean(arSyncUs/arSyncN), per 600 s. Household/selected/seen/unknown stay sync (arScopeRefused: BP 221, IP 370, SV 499).
| World | unseen Replan | unseen PlanFromPoint | unseen R+PFP | unseen ReplanFromPosition | all own sync (R/PFP/RFP) | waits haUs0+haUs2 | all syp sync | noise |
|---|---|---|---|---|---|---|---|---|
| BP | 4.5 | 13.4 | 17.9 ms/s | 14.0 | 7.1/20.9/16.1 | 33.9 | 55.1 | VOID (others 50% CPU), shares only |
| IP | 5.8 | 28.1 | 33.9 ms/s | 42.8 | 8.8/40.5/55.6 | 56.6 | 109.6 | medium (30%) |
| SV | 2.3 | 12.7 | 15.0 ms/s | 1.2 | 3.7/20.2/1.7 | 33.5 | 31.5 | VOID in verdict (clock drop 134%), counters usable as shares |
Mean per call (ms): R 8-20, PFP 7-20, RFP 13-37 (large; includes sim-thread wait inside the IC path, unverified split).
Gate (>= ~3 ms/s unseen own Replan/PlanFromPoint): passed in all 3 worlds (15-34 ms/s). Waits (34-57 ms/s) are larger than the Kinds target but not dominant over all plan time. CONTINUE: Kinds=3 correctness (offload-a2-kinds-correct-1118), then timing in a quiet window. Household/selected stay sync. Numbers are inflated by machine load; per-call costs are the weaker figure, call counts (shadow) are solid.

### Added 11-18: own ReplanFromPosition queues (Kinds=4, same build offload-a2-1118)
- `tools/harness/queues/offload-a2-kinds4-correct-1118.json` (BP + IP 10 min; gates arStartedReplanFromPosition/arCollectedReplanFromPosition >= 1) and `offload-a2-kinds4-time-1118.json` (quiet machine, ABBA asyncreplan). Dry-run + self-check clean, NOT run. Reason: route diag unseen own ReplanFromPosition sync BP 14.0 / IP 42.8 / SV 1.2 ms/s.
