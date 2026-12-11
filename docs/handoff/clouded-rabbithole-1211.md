# Handoff: clouded rabbit-hole re-cloud by far-sim (2026-12-11, WIP, context cap)

Branch `feature/clouded-rabbithole-1211` off `feature/far-sim-takeover-1211` cb64a4cf9. Reserved: docs/1003 (doc-1003), docs/51 §831 (ledger-831).
Counter slots: NOT reserved: the maintainer block 0-1999 / 6000-6999 is full (registry.ts refuses, highest 6999). Use log lines only, or ask Rodney for a block.

## Done
- `mods/ts3fixes/src/CloudedRhCloudCore.cs`: pure rules `Decide` (off / keep / far-first / cloud), `ExitRule` (stay far / live at exit / hold home), `DueOutH`, `WakeVeto`. Not wired, no selftest yet.

## Findings [verified]
- Inside list: `RabbitHole.RabbitHoleProxy.ActorsUsingMe` (RabbitHole.cs:5303 add on entry, :5436 remove on exit). The old `RhRecloudRefusal` counts `rh.ActorsUsingMe`, not the proxy list: count both.
- `WorkInRabbitHole.InRabbitHole` (WorkInRabbitHole.cs:268-281): a cancel ends `DoLoop` false, EA still calls `FinishWorking()` and sends `kWorkCanceled`. A far take (`FxTakeForUnload`: CancelAllInteractions, reset, FadeOut) therefore pays the hours worked; the far career step must not pay that shift again (double-pay risk, check in the queue).
- Re-cloud today: `RhRecloudGate` (CloudedRabbitHoleLive.cs:289) refuses every lot holding a rabbit hole (`CloudedCareersSettleCore.RecloudRefusal`, docs/370 §201). `RcOut` pages the whole native vector: there is NO per-object keep at re-cloud, so the rabbit-hole object itself is destroyed (`RabbitHole.Dispose` -> `CareerLocation.Dispose` -> `RepairLocation`), i.e. the §201 G1-G5 career losses come back for every worker of the lot, not only those inside.
- `RecloudDecide` rule kSimRefers (a Sim works there) lifts only with `DesimClear` (unloaddesim on).
- Far take = `FarSurface.TakeForUnload(s, lotId, reason, out refuse)`; held pos `sFt4Pos[id] = t.At` (FarTake.cs ~205); T4 near wake in FarSimT4.cs ~196 (Dalexlol's file, mark `[Steam ...]`).

## Decision for Rodney (blocks wiring)
Rodney's design meets §201 head-on: clouding the lot destroys the rabbit hole. Options:
1. (recommended) native re-cloud keep: `OutWrite` leaves the rabbit hole + door jigs (`KeepKind`) live, the rest pages (needs ts3native + the keep tier's RUN FIRST jobs `sv-`/`bp-careers-settle-keep`).
2. re-enable the old §159 park path (`RhRecloudDetach`) under the switch: jobs of every worker park, rejected by §201 as not correct by construction.

## Next (after the decision)
1. Switch `cloudedrhcloud` (`Instantiator.kCloudedRhCloud = false`, `Fixes.SwDefault` case). In `RhRecloudGate`: facts via `IsPlayerSim`/`HouseholdExempt` (inside) and `IsPlayerDesc` (bound workers); `Decide`; far-first = `TakeForUnload` per inside NPC, refused -> keep; set the hold at the rabbit-hole exit; track `{id, dueOut}`.
2. Carry blockers (keep): Stadium (ProSports game day), University / AcademicCareer, household opportunity or career event targeting the rabbit hole, map tag (`MtRecloudRefusal`).
3. `WakeVeto` in Ft4 frame; at due out `ExitRule` home -> `sFt4Pos[id] = home.EntryPoint()`.
4. `tools/selftest/rhcloud` (csc, template tools/selftest/farrhl1/run.ts) + mutants; register in selftest-all.
5. Queue `clouded-rabbithole-1211` (SV; household Sim at work keeps the lot; NPC workers far then back at the exit; liveness), dry-run; docs/1003, docs/51 §831, PLAN.md; gate-check.
