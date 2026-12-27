# Far events F3 (NPC party) handoff 12-27 (3)

Branch `feature/far-events-npcparty-1227`, core part 4 (4a9c07ccf8) merged (528abd0d0a). Compiles, farevents selftest ok.
Switches off. Nothing run in game. selftest-all not run. No background runs alive.

## Done this round
- Guests are in the party at the reveal: `BringNpcGuests` is invoked directly. Its only sleep found is `ForcePlaceSim`
  (`Sleep(0)` in a yielding context), skipped by `FevNpcHook.PlaceHook` while bringing. If that patch is refused (inlining
  shape), the adapter does not register and logs MISSING: the smoke job must assert adapters.
- Over 20 guests: the list EA sees during the call is the guests already on the lot plus D6 room; restored after, with
  core fillers added to the guest list.
- Host or partner with a body elsewhere: moved home, hidden, from `HhInvolved` while staging (core has no adapter call;
  a core `virtual` in `FevBuild` would be cleaner). How often the host is away was not measured [inferred: common enough
  for NPCs out at work or in town].
- `View(r)` override (loaded lot). farevents lane source rules were on a commented-out line; fixed.

## Build (not yet registered)
`TS3_REF_DIR=<main>/game-copy/assemblies node tools/setup/build-fixes.ts --on kFarEvents,kFarEvNpcParty --tag farevents-npcparty`
`build/ts3fixes-on-kFarEvents-kFarEvNpcParty.package` sha256 923845c2c4f9aa62cd011605962b15d4cf391f4829f47d7fd35bdf050a312aa7
(built with View added).

## Mutants (for Duet)
`node tools/harness/run-mutants.ts mods/ts3fixes/src/FarEventNpcParty.cs --check "node tools/selftest/farevents/run.ts"`
(needs TS3_SELFTEST_FULL=1 without --dry). `--dry` run: 5 killed, 0 survived. The "0 scripts selected" was the default check.

## Next
1. Test op `FevNpcPartyTest("start"|"state"|"look"|"away")`, called by `reflect_call`: start =
   `NpcParty.StartNpcParty(SimClock.Add(SimClock.CurrentTime(), TimeUnit.Hours, h), OutfitCategories.Everyday,
   PartyType.NpcParty)`, repeat after `Exit()` until `CbIndex >= 0`; refuse when `!FevOn`. state: phase, `FevStatus()`,
   guests on the lot, `sNpcParty` child type, counters 9503-9509.
2. Queue from repro `far-eventcrowd-sv`: smoke first (adapters, switch read-back), then unseen to end, viewed before
   start, viewed midway. `"gateBranch"`, `regexCases`, dry-run. 40-50 min [inferred].
3. Register `ts3fixes.far-events-npcparty-1227` in builds.json (`tools/builds.ts`), docs/1064 F3 status, registry counters
   (9509 = +6 fetched is inside the reserved ten), PLAN.md, gate-check.
4. `node tools/static/refs-resolve-check.ts` skipped here (no `build/Ts3Fixes.dll` / game-copy in worktree).
   check-docs-code and check-live-map passed.
5. Open: no repro step that saves mid-build until core part 5 (being written) is merged.

## Notes
- EA's `GetRoutableIndoorPositions(Host, 10u)` may place fewer guests than built; the rest stand on the lot [inferred].
- run-mutants reports a stale inflight journal: far-events-core-1227 `FarEvent.cs` differs from a killed mutant run
  (`probe-out/mutation/inflight/b4d312e5...json` in the main checkout). Core lane should check that file by hand.
- Stray `C:/ts3wt/f3-build.log`, `C:/ts3wt/f3-edit.py` left (delete blocked by hook).
