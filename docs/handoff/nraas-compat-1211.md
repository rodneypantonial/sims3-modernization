# Handoff: NRaas compat lane (feature/nraas-compat-1211, 2026-12-11)

Base: dev `feature/far-sim-takeover-1211` @cb64a4cf9. Worktree `.claude/worktrees/nraas-compat-1211` (game-copy junction linked).
Stopped at the context cap (hook warning). WIP commit, gate NOT run yet.

## Built (ts3fixes, builds clean with `node tools/setup/build-fixes.ts`)
- `NraasCompatCore.cs` (pure decisions) + `NraasCompat.cs` (game side), hooks by name through CompatResolve:
  - kind `StuckReset` (20): `NRaas.OverwatchSpace.Alarms.StuckCheck+ResetTask.Perform(Sim, Vector3, string)` in NRaasOverwatch
    (cite: NRaasOverwatch/OverwatchSpace/Alarms/StuckCheck.cs:145, callers :115 :224 :246 :269). Skip when switch
    `overwatchshim` on, Sim not HouseholdExempt, and our T3 park holds it (`sFpSims` same Sim, or `FarIsSimHeld`). docs/386 L3.
  - L2: `UdRecoverRefused` gate is now `NraasCompatCore.RecoverGate(UdOn(), ShortcutOn("overwatchshim"))`, so the existing
    G2 refusal (RecoverMissingSimTask.Allowed, CrRm0/CrRm1) also works with the clouding stub off. docs/386 L2 was already
    built in base (rerun-open-1209) under `unloaddesim`.
  - kind `InspectPass` (21): SP `NRaas.StoryProgressionSpace.Managers.ManagerLot.PassesHomeInspection(stats, Lot,
    ICollection<SimDescription>, FindLotFlags)` (ManagerLot.cs:603; callers MoveInScenario.cs:208, OutOfNest*.cs). Switch
    `storyprogressionshim`: clouded target lot (`CbIndex >= 0`) passes; any mover IsPlayerDesc or null list = mod's body. docs/386 L4.
- Switches (Instantiator tunables, default OFF): `kCompatOverwatchShim` (overwatchshim = [Compat] OverwatchShim),
  `kCompatStoryProgressionShim` (storyprogressionshim = [Compat] StoryProgressionShim). No-op without the mod (no target loaded).
- Selftest `tools/selftest/nraascompat` PASS; `compatresolve` extended for kinds 20/21, PASS; mutation 3 killed / 0 survived,
  recorded (`gate-check --record-mutation`). `tools/mutate-clouding.ts` file filter now includes `NraasCompat` (harness tool change).

## Findings to put into docs/386 §12 (new section) and docs/51 §832 (reserved ledger id ledger-832)
- [verified, NRaas/Helpers/HomeInspection.cs:48-60, :115] `HomeInspection` returns no failures when the lot has no objects at all
  (`mEmpty`), so a fully terrain-only clouded lot already passed; G4 bites only on clouded lots that keep some objects
  [inferred]. The L4 pass equals that empty-lot answer; it also skips SP's optional career-item check for that target [inferred, minor].
- [verified, ResetCheck.cs:126-160] Overwatch ResetCheck resets through `ResetSimTask.Perform`, not StuckCheck's ResetTask: not
  covered; only for Sims stuck in aging, which FS-8 wakes [inferred]. CleanupVehicles (CleanupVehicles.cs:216+) deletes loose
  vehicles; T4 inventory vehicles not checked [open].
- Woohooer: no shim built. Live-only scans `STCDesire.cs:67` (LotManager.Actors) and `ScanRoom.cs:53` act only on Sims with a
  body; a T4 Sim joins when woken (census docs/891: "none needed"). Liveness depends on docs/891 F1 live-pool floor, not a
  Woohooer hook. Decision for Rodney: confirm no `woohooershim`.
- SP live scans (ManagerSituation.cs:399, NightlyLotScenario.cs:70) act on live Sims only; population counts use descriptions.
- L1 (G1, CreateObjectWithOverrides page-in for NRaas' own Sim build) NOT built: design in docs/386 §7 / §11.1 of
  `feature/farmod-l1l4-1207`.

## Counters
None reserved: `registry.ts reserve fixes` refuses (maintainer block 6000-6999 full, highest 6999). The 6550-6969 gap looks
free in `registry.ts list` but the tool only reserves past the highest. Capped log lines (`nraas-compat: ...`, n= / hh=) carry
the counts instead. Decision for Rodney: new maintainer block or `--at` option.

## Left (next agent, Sonnet is enough except L1)
1. `node tools/builds.ts` register `ts3fixes.nraas-compat-1211` (sha256) in docs/data/builds.json.
2. docs/386 §12 + docs/51 §832 + PLAN.md line + fix ledger (docs/data/fix-ledger.jsonl) + doc "static review" and
   "pre-mortem" entries.
3. Queues (dry-run only, NO compat NRaas packages in game-copy/compat-mods: need NRaasOverwatch.package,
   NRaasStoryProgression.package (+ modules), NRaasWoohooer.package from nraas.net): `nraas-ow-stuck` (park an elder T3, run
   StuckCheck twice: on = no reset), `nraas-ow-recover`, `nraas-sp-inspect`, each with clouding + far-sim ON and the shim
   on/off arms, plus an all-OFF liveness arm; regexCases for `nraas-compat: overwatch-stuck skip`, `sp-inspect clouded-pass`,
   `household-parked ... hh=` (must be absent); `"gateBranch": "feature/nraas-compat-1211"`.
4. `node tools/selftest-all.ts --changed`, `node tools/harness/gate-check.ts --branch feature/nraas-compat-1211 --json`.
5. Push: `git push dev HEAD:feature/nraas-compat-1211` with the personal token helper.
