# Third fold: three selftest failures (2026-12-24)

Branch `bugfix/third-fold-selftests-1224` from ac73f94668. Stopped on the context limit. No code or test list changed yet.

## waitinglocals: cause [verified]
- The check and `waiting-hooks.txt` come from the v0.3.6 line; master has no such list. The merged master/clouding code never ran this check.
- v0.3.6 patches MapTag with static hooks (`ResetHook(MapTagManager)`); the fold has instance swaps (`ResetHook()`): 10 stale lines.
- Earlier work exists and is NOT in the fold: `bugfix/fold-waitinglocals-1222` @193cc57d23 (triage in `docs/handoff/fold-waitinglocals-1222.md` there). It fixes the 12 career hook frames (SaveHold number), the invalid workplace id written to the save, the rebind after a lend, and makes the checker see stubs named `O` (128 slots).

## The 55
- (a) 10, signature drift: MtShellHooks.LotIdHook; MtHooks.ResetHook (2), TargetHook, GuidHook, CustomHook, PosHook, FilterHook, IconHook, IconsHook. Fresh `no-sleep` lines from `node tools/waiting-hook-sleep.ts <dll> --emit-allow`. Bodies not diffed one by one against v0.3.6.
- (b candidates) 6, tool says sleep-free: FlLotHook.NameHook, VenueHook, EtcDeleteHook.ProcessHook, FslHudHook.RelHook, IpCsHook.EngHook, PlaceHook. `CloudedMapTag.cs`/others; all on master, none in v0.3.6.
- Open question on the triage [inferred]: it only counts calls between first and last use of the local. A sleep AFTER the last use still has the value in the slot if nothing clears it. Seen after last use for NameHook, VenueHook, EtcDelete (CloudedNative.Version unresolved), ResetHook (2), TargetHook, IconHook, IconsHook. NameHook/VenueHook return early when the local is non-null, so the later sleep runs with null [read, NameHook only partly]. Read each body before relying on the line.
- (c, not proven) 39: all `yes`/`unknown` in the triage.
  - 12 career hooks (RhHhSchool.Assign, RhGateManager.Acq, RhGateCareer.Leave/Prom/Dem, RhGateXp.Xp, RhGateHousehold.Add, RhGateStatic.Active x2, RhHhPs.Carpool/Start/End), `CloudedRhGate.cs` / `CloudedRhHhProSports.cs`: REAL per earlier triage, fixed on 193cc57d23. 13 findings with Active's enumerator counted.
  - 2 MtHooks.AlwaysHook, AddrHook (`CloudedMapTag.cs`): undecided; open in v0.3.6 too.
  - 3 RouteBackoffHook.Uf*_v035; 3 PwGuarded + closure body; 2 CbHomesHooks.Deeds/Uni; UdDescHook.PosHook; 15 save/rc path (CbRunChecks, CbJudgeLateRun, RcSaveFinish 3, CbEnsureLate 2, RcSavePageInAll 5, CbSaveFlush 2, SgRetry) and SmLateRun: earlier triage "probably not real", task types not read.
  - CbEnsureLate CbCheck and RcSavePageInAll RcLot are sleep-free per finding but their method is not, so no `no-sleep` line is emitted.
- BtStart (`BoatTrip.cs:786`) is NOT among the 55 and not a violation in the fold's build.
- v0.3.6 has `MtHooks.AlwaysHook`/`AddrHook`; master has 53 of the 55 (same method and type; not the closure body, not UdDesc.PosHook).

## Not started
- householdexempt: look at `duet/followup-test-pins-1223` @4329e1f33 (dev), take only the sites.json part, keep the author, confirm the household rule.
- proven-fixes: `repairlostsim`, `seasonsdeadsim`: find the commits that changed the defaults. Change no default.

## Next
1. Merge 193cc57d23 into the fold line (mod code: new ts3fixes build needed).
2. Re-run waitinglocals, then add the (a) and (b) lines and settle the rest.
3. The two not-started checks.

## Worktree
`game-copy` here is a junction to the main checkout: remove only with `tools/worktree-clean.ts`. Run with `TS3_REF_DIR=<main>/game-copy/assemblies`.

## Second agent (2026-12-24)
- householdexempt: keeper line listed, PASS. Duet 4329e1f333 re-pins another line, nothing taken.
- proven-fixes: self-check ok. No default changed.
- 193cc57d23 merged (c4a710c042). savebarrier, savehold, rhhousehold PASS; ts3fixes compiles (waitinglocals build). No release build registered, no selftest-all, no game run.
- waitinglocals: 43 new and 10 stale left, no career hook among them. Parallel triage decides.
- Invalid workplace id: the code path is in master 20b72d2f94 (CloudedRabbitHoleHousehold.cs:897, :909-913, switches ON) and v0.3.6 (:843, :855-859, switches OFF). Not seen in a game.
- Open: repairlostsim ON commit 1ba0755203 says merge to master only after queue repairlostsim-smoke-1223 passes.
