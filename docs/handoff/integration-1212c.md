# integration-1212c: handoff (2026-12-12, merges done, nothing compiled)

Branch `merge/integration-1212c` from `merge/integration-1212` bd5323e43, worktree `.claude/worktrees/merge-integration-1212c`. Version line `0.36.348-int1212c` (free in builds.json and in the 120 newest branches).

## In
| Commit | What |
|---|---|
| b84eb0b36 | bugfix/ea-idkeep-france-1211 @273833a81: world-builder data snapshot (docs/370 §219.7), twin line (§219.8), door twin drop (§219.9) |
| 4fac595d0 | bugfix/keepset-recloud-drop-1212 @d5b4e85ec (b1d3ba166 + control repro + handoff), docs/370 §223 |
| bdb5cd58d, 6fa1cd406, 7101ea084 | MovieSetPiece slot diag, cherry-picked from feature/keepset-recloud-drop-1212 without its tpgate merge (f5134468c); it compiled in its own lane |
| 12b0f8bc8 | feature/clouded-reentry-cpark-1211 @4acafc9c2: `kCloudedDestroyGate`, `kCloudedEpVenueRecloud` (docs/405 §9, §10) |

## Snapshot decision: in
docs/413 §4 retired it because the live-id rule was expected to bring a dead data object back with its data. The France r1 and China r1 runs refuted that (`made=0`); France r2 with the snapshot read 741 objects, `made=67`. No other path here restores the data. `identitykeep` now asserts the snapshot, with four mutants. docs/413 carries the correction. There is no switch that turns only the snapshot off.

## Checked by reading only
- Household: `RcOut` keeps its refusals for the EP-venue lots. The destroy gate delays a page-in by one step and decides nothing per Sim. `CbDropKeepTwins` returns on a lot with a household or an unknown lot.
- The two kill switches are separate `[Tunable]` fields in the ts3fixes tuning XML (build-fixes.ts). They are NOT keys of ts3native.ini: an off arm needs a package variant, `build-fixes.ts --on kCloudedDestroyGate=false` (check that `--on` takes false).
- `CbDropKeepTwins` and `CiDropCollisionTwins` destroy without the §9 gate (doors only today); consider `CbDestroyGated`, the identitykeep check names the plain call.

## KeepPinsCovered (feature/unpin-vehicles-1211), report only
`kCloudedKeepVehicles` here already covers the vehicle part. `KeepPinsCovered` guards something else: `CbKeepCloud` reads per object only `CldHookPin` and the vehicle hold, while `CldFacts` also pins by `CbSpecialHold` (§70) and `BuMarkHold` (urns, §71.4). A lot with a kept rabbit hole or role giver and such a hold can get a keep row, because the caller then clears `PinnedObject` [code read, not proven in game]. The guard looks needed; its vehicle code does not. Its kept-vehicle skip in the §50 replay (`IsKept`, counter 6250) is also absent in CloudedReplay.cs here; not checked whether another line covers it.

## Left (wait until `track.ts status` shows no hold)
1. `game-copy` junction in this worktree (missing), then compile native, ts3fixes and ts3agent at low priority. ReproHandlers.cs changed: the agent must be rebuilt.
2. Targeted: identitykeep, cloudedcensus, cloudinggates, cloudedspawngate, recloud, frozenpageout, keepkinds, householdexempt, native selftest; mutants of identitykeep (the theirs-side text replaces run on merged code now).
3. Set `integration-1212c`: asi, ini, ts3fixes, `-on` (`--on kCloudedHbSailLive=true`), agent; `-ctl` = this source with `CloudedRecloud.cs` without the §223 fix, seed ops kept, no lineage. Register with `register integration-1212c --lineage integration --no-repin`; without `--no-repin` it rewrites live queues.
4. Smoke queue, not armed, rewind off: (a) tombs: the EA queues `ea-idkeep-france-rerun3-1211` / `ea-idkeep-china-rerun2-1211` are the pattern, with Steam pins; the control arm needs a package without the snapshot; (b) `keepset-recloud-drop-1212.json` jobs; (c) page-out, page-in, save and reload on one normal world. regexCases and version read-backs to 0.36.348, dry-run.
5. Keep mark line gained ` wbd=N` after `census-count=N`: check queue regexes that end at `census-count`.
6. Gate: full `--timing` selftest, mutants, `gate-check.ts --branch merge/integration-1212c --base master --full-timing`.

Running processes of this agent: none.

## Second agent (2026-12-12, stopped at the context cap; the harness-landing hold was on the whole time)
**Nothing compiled, no selftest, mutant or dry run started, no build, no queue.**

- `KeepPinsCovered`: needed, taken over (docs/370 §224). Confirmed in this branch's code: `CldFacts` also pins by `CbSpecialHold`, `BuMarkHold` and (future world) `CwtPin`; `CbKeepCloud` checked hook pins and vehicle holds only, then both marks clear `PinnedObject`. The guard compares `f.Pins` with the keys checked per object. Files: CloudedBorn.cs, CloudedSecondMark.cs, CloudedRecloudKeep.cs (passes null), CloudedCore.cs. The branch's vehicle code and `IsKept` replay skip are not taken over.
- Checks written, NOT RUN: cloudedcensus cases + 2 mutants; identitykeep 2 wiring checks + 3 mutants (the handoff's four §219.7 mutants were there already).
- `game-copy` junction made in this worktree (node `symlinkSync` junction).
- Read: `1212b-on` differs from `1212b` only by `kCloudedHbSailLive=true`. The new `kCloudedDestroyGate` / `kCloudedEpVenueRecloud` are already True in the tuning XML, so `-on` needs only `--on kCloudedHbSailLive=true --tag integration-1212c-on`. `builds.ts` is `tools/builds.ts` (`add` takes asi / ts3fixes; ini and agent rows by hand).

Next, after the hold:
1. Compile native (`native/ts3native/build.cmd <out>`), `tools/setup/build-fixes.ts` (`TS3_BUILD_DIR`, `--tag`), ts3agent. Low priority while a game job runs.
2. Selftests of "Left" point 2 plus the new mutants.
3. Set `integration-1212c`: standard, `-on`; `-ctl` (CloudedRecloud.cs without the §223 fix, test ops kept); `-nowbd` = this source without the `CbWbdSnapTake();` call before `WbCompleteOrig()` (control for the identity test, source restored after the build). Controls without lineage. `register integration-1212c --lineage integration --no-repin`, then read back version and hashes.
4. Smoke queue, not armed, `"rewind": false`: (a) `clouded-integ-france` with the standard set and `-nowbd` (same repro in merge/repro-fixes-1212); pass = a `tomb treasure replay` line with `made=[1-9]`, control = `made=0` only; (b) `clouded-keepset-drop-sv` and `clouded-keepset-drop-sv-ctl` (not in merge/repro-fixes-1212, they live here; that merge must keep them); (c) `clouded-saveload-sv` (page-in, save, reload; it has no re-cloud step, so check that (b) covers the page-out). Patterns: queues `ea-idkeep-france-rerun3-1211`, `keepset-recloud-drop-1212`. regexCases, version read-backs to 0.36.348, `gateBranch`, dry-run.
5. `clouded-saveload-sv` differs in merge/repro-fixes-1212: use it by name only, the fixed version comes with that merge.
6. PLAN.md, docs/index.md, fix ledger: §224 not entered yet.

Files for the Lenovo EA build (shared source, no EA addresses touched by §224): CloudedBorn.cs, CloudedCore.cs, CloudedSecondMark.cs, CloudedRecloudKeep.cs, CloudedRecloud.cs, CloudedReentryCore.cs, CloudedSpawnGate.cs, CloudedSpawnGateCheck.cs, CloudedVenues.cs, Instantiator.cs, tools/setup/build-fixes.ts, native clouded.cpp, clouded-sliced.inl, clouded-sliced-ops.inl, clouded-test.h, ts3native.cpp (version line), ReproHandlers.cs. Do not build from this commit for release: it has not been compiled.

Running processes of this agent: none.
