# recloud-homes-1224 handoff (2026-12-24, second agent)

Branch `feature/recloud-homes-1224`, not pushed, not run in game. Needs fold.

## Done
- `kCloudedRecloudHomes` default ON, household checks repeated at the commit, per-cause skip tally.
- Native and managed compile; recloudtrigger 203 mutants killed, 0 survived.
- Late-spawned resident: covered by existing page-in hooks (docs/416 sec. 6), no code change.
- Build `ts3fixes.package.recloud-homes-1224` (tuning acd1fac6176e, from 322bfc317f). Queue `tools/harness/queues/recloud-homes-1224.json`, dry run rc 0, pins thirdfold1223t-steam167 asi/ini/agent.

## Left
1. Owned-object count from lane household-leftovers-1224: add it to the `RtCounts` output (`mods/ts3fixes/src/CloudedRecloudTrigger.cs`) or as a step beside `same(...)` in `tools/harness/gen/recloud-auto-visits-1212.mjs` (regenerate the homes entry in repros.json in place), then rebuild and register.
2. selftest-all, gate-check (incl. `--record-mutation`), fix-ledger row if the gate asks, push.
3. The dry run created a `game-copy` junction in this worktree: remove the worktree only with `tools/harness/cleanup.ts worktrees`.

## Rule review of 11c081879b: PASS, five minors (2026-12-24, third agent)
1. `UnloadDesim.cs:671-683` (suspected): `BeforeEnter` ignores a failed or deferred page-in; `RtHomesOn` does not require the `Instantiate` hooks patched.
2. `CloudedVenues.cs:204` (verified): arrival guard installed only with `kCloudedVenues` on, against `CloudedArrive.cs:13`.
3. `CloudedRecloud.cs` `RcObjectsRefusal`/`RcFacts` (suspected): no fire check seen for an empty NPC home.
4. `gen/recloud-auto-visits-1212.mjs` (verified): save only after the home is back; need save+reload with `home-outs` >= 1, also several homes out.
5. Same file `SAME` (verified): new NPC household or added object fails falsely; match `new=[0-9]+`, objects `lost=0`.

## State after the third agent (2026-12-24, context limit)
Fixed: unloaddesim test compile (C# 5, pre-existing at 11c081879b); minor 1 (`sUdInstOk` in `RtHomesOn`); minor 2 (`ApplyArrivalGuard` always, `sCaGuardOk` in `RtHomesOn`; saves can now hold a `VnSim` frame with venues off, savedstacks path as v0.3.4); minor 3 (no fire check found, "lot on fire (retry)" added).
`BeforeEnter` still ignores a failed/deferred page-in; the arrival guard (retry next tick) is the backstop [inferred].
Left:
- Minor 4 and 5 (`gen/recloud-auto-visits-1212.mjs`, `RtCounts` `lost=N`, regexCases, regenerate repros.json entry).
- Unchecked review points: parties/services read again at commit; mail, bills, cars, plants, death elsewhere, story progression for a home that is out; `CbPageInForSave` with several homes out.
- Compile (nothing compiled since fix 1), register under a new name, repin, dry-run; selftest-all. `recloud` selftest after fix 3: rc 0, 205 of 205 mutations and 45 wiring mutations caught.
