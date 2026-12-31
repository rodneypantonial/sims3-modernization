# Handoff: visitor lane merge (2026-12-31, branch merge/visitor-clear-1231, NOT gated, NOT run in game)

Merged: dev/bugfix/cvl-setup-homewake-1231 @ 2ac0c1c403 into af42db54e1. EA 1.69 ts3fixes and ts3agent compile; native asi compiles.

Update (second agent): whole-check budget merged (one RtCheckWhole, per-lot time), householdexempt, hookbodies,
recloudtrigger and cloudedsliced pass; two switch names added to the agent's list.
Left:
- fix-repro-check FAIL: repros.json regexCases that no step mustMatches (far-*, visited-lots-*, clouded-hbdock-live; first lines
  `/done=False/`, `/done=True/`, `/^true$/`). Not checked against af42db54e1 or the release line. Then rerun it.
- Not run: repro-wiring-selftest.ts, registry.ts check, queue.ts and save-matrix.ts self-checks, recloudtrigger --mutate,
  clearnpc, unloaddesim, keepkinds, visitorclear, visitorcount, othersims, cloudscope, desimrefs, EA 1.69 compile of
  ts3fixes and ts3agent, native selftest (native/ts3native/selftest-only.cmd or build.cmd).

## Third agent (2026-12-31, stopped at context cap)
- EA 1.69 compile of ts3fixes, ts3agent (refs game-copy/assemblies-ea169) and ts3native (/DTS3A_TABLE) at a42664c0c1: all rc 0. portalplan-test skipped (test only, no MonoPatcher unpacked).
- Native `build.cmd visitor-merge-1231-out` (Steam asi + selftest): rc 0 (the `DIAG rename ... error 5` lines do not fail it).
- fix-repro-check: 20 regexCases deleted, none a lost step [verified in history]: far-* and clouded-hbdock `done=False` were added by a0d36634cd to entries that never had the wait step; townie/child wait replaced on purpose by `visitorclear make` (f1c98f6ee5); nohh `^true$` became `^false$` in 1b8af0c933 (`^false$` case added). No repro id lost or doubled against af42db54e1 and 2ac0c1c403.
- Open: fix-repro-check still exits 1, `cloudedwholecheck: no repro turns it on and no exemption` (needs a repro or an exemption).
- Open: items 4 (registry.ts check), 5 (hookbodies yield check for VipRefreshHook, BEp4WhHook.FindHook, ScGateHook.StrayHook) and 6 (selftests, self-checks).

## Fourth agent (2026-12-31, stopped at context cap)
Done:
- `cloudedwholecheck` proof (5a088e9ebd): `recloud-auto:status` shows `whole= commit-checks= late= limit-us=`; repro `recloud-auto-rabbithole-sv` asks for them (hollow through its earlier until). fix-repro-check rc 0. ts3fixes EA 1.69 compile rc 0, refs check 0.
- rc 0: clearnpc, unloaddesim, keepkinds, visitorclear, visitorcount, othersims, cloudscope, desimrefs, householdexempt, hookbodies, repro-wiring-selftest `--self-check`.
Open:
1. recloudtrigger `--mutate` rc 1: 256 killed, 3 "anchor missing" in tools/selftest/recloudtrigger/run.ts (the source moved in the merge): `occupied lot ready` (line 257; source is now `if (RtOccupied(lot) && !VcOnlyLeavers(lot)) { v = ...`, CloudedRecloudTrigger.cs:265), `npc cancel: a block still cancels` (323; the text before "a household Sim queues" in CloudedRecloudNpcCancel.cs changed), `sim check: the commit check gets a time answer` (332; the `kMaxMs * 1000), null)` call is gone, the commit check is `RtCheckWhole`). Repoint each anchor, rerun.
2. save-matrix `--self-check` rc 1: assert "reload check" (save-matrix.ts:1570) expects `'--reload-check', ...strictArgs(j.run.matrix)]` on one queue.ts line; queue.ts now uses `reloadCheckArgs` (575, 5422). Check that 5422/575 still pass the strict args; if `reloadCheckArgs` drops them that is a real merge loss (release line 69f7842983 queue.ts:5379 has them).
3. queue `--self-check` rc 1: `no longer logged: clouded: identity collisions=` (bugfix/audit-deadswitch-1231 has it; not touched).
4. `registry.ts check` rc 1, 34 problems (/tmp log); comparison with 69f7842983 not done.
5. hookbodies yield check (allow.txt not edited). Static reachability on the callgraph (assemblies 1.67):
   - `ScGateHook.StrayHook` CAN sleep: EA `StrayPets.GetStrayForLot` > `Relationship.Get` > ... > `OutfitUtils.SetOutfit` > `Simulator.Sleep`. The list entry is wrong. Fix: frozen `StrayHook_v037` (the v0.3.7 body) plus its remap, as `StrayHook_v036` (docs/1021-old-hook-bodies.md); check `SepPick` too.
   - `VipRefreshHook`: `RefreshVIPRooms` and `VipRefresh` sleep-free; only unresolved call is `ResortGuestCore.DoorOwed` predicates (read `RgSkipRefresh`'s two lambdas, then write "verified").
   - `BEp4WhHook.FindHook`: `FindGoodLot` sleep-free; the one hit goes `WlsHorsePick` > `Sim.FullName` > `Localization` > ... > time traveler, very likely false (name keys take no tokens). Cut the `get_FullName` edges, rerun the reachability over the whole hook, then write "verified".

## Fifth agent (2026-12-31)
- Frozen `StrayHook_v037` and `FindHook_v037` (both hooks can reach `Simulator.Sleep` statically; `FindHook` via lot and Sim name getters, so frozen rather than argued away). Their allow.txt entries are gone; the now unused oldframes line for StrayHook@v0.3.6 too. `VipRefreshHook.RefreshHook` entry now says verified.
- save-matrix self-check: no strictness lost (`reloadCheckArgs` still appends `strictArgs`); only the assert was stale. rc 0.
- recloudtrigger `--mutate`: 259 killed, 0 survived, rc 0.
- registry.ts check: this branch adds no problem. A single-checkout copy of HEAD gives 0 (release 69f7842983 also 0); the 34 show only when the main checkout's ledger and source are scanned too, and this branch does not change the reservations file, registry.md or registry.ts.
- rc 0: hookbodies, oldframes, householdexempt, cloudedsliced, fix-repro-check, EA 1.69 ts3fixes compile.
- Not run: selftest-all, gate, game. Untracked scratch left in the worktree: native/ts3native/visitor-merge-1231-out/ (and ignored build/visitor-merge-1231*).
- Left: queue.ts self-check "identity collisions" (fixed on bugfix/audit-deadswitch-1231).
