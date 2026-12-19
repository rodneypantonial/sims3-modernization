# Clouding gap queues for EA 1.69, Lenovo (2026-12-19): merged, NOT built

Branch `test/clouding-gaps-lenovo-1219`, worktree `C:/ts3wt/clouding-gaps-lenovo-1219` (has the `game-copy` junction). The first agent stopped at its context cap after the merges. Nothing is built, repinned, dry-run or run in game.

## Taken

| branch | sha |
|---|---|
| `test/clouding-combined-1219` (base) | 0081c42a3 (that branch has moved on since, at least to 303dc24b2) |
| first agent pin, start of all three branches | 0e6bdb849 |
| `test/clouding-gaps-a2-1219` | 976d5aab46 |
| `test/clouding-gaps-b2-1219` | e3aa2b1c37 |
| `test/clouding-gaps-b-pick-1219` | 1e9f3402fd (contains `bugfix/repro-pickers-1219` @4a067f87d, so no separate merge is needed) |

## Conflicts

- `tools/builds.ts`, `tools/harness/queue.ts` (0e6bdb849): the base side kept, with `cycle.ts`. 18c1d73f6 is the reworked version of the same pin fix.
- `tools/harness/repros.json`: merged per entry id against the merge base. 3 entries added from B2 and 3 from B1; no id was changed on both sides.
- `tools/harness/repro.ts`: one condition, both kept: `recloud_free` hollow answers (base) and `tiers` hollow answers (B1). The wiring check in `tools/selftest/reprostep/run.ts` pins the combined line.
- `PLAN.md`: both entries kept.
- No conflict in `mods/`. The diff against the base there only adds lines (0 removed); `native/` is unchanged. The occurrence counts of `RcHand`, `RcBegin`, `RcAnswer`, `GiveBack` and `kRcAnsKept` equal the base, and `situation_clear` is present. `docs/registry.md` and the reservations are unchanged, so the branches reserve no new slot.

## Switch answer (2026-12-19, second agent, code read only)

One package with the shipped defaults is enough; no `--on` variant is needed. Nothing is changed in the repros or queues yet, so as they stand six jobs would still depend on the baked packages.

| Job | Runtime switch today | To do with the default package |
|---|---|---|
| `gapb-farwake` | Yes: step 12 `patches` sets `unloaddesimfarblock` and `unloaddesimfarwake` to true; steps 18 and 21 read back `at-home=True/[1-9]` and `wake-cld=True/[1-9]` | Drop only the logRequire `settings on: ... kUnloadDesimFarBlock`: that line lists the values at start, and `tuningPinMiss` in `queue.ts` refuses it when the package tuning is off. Steps 18 and 21 are the stronger read-back |
| `gapb2-homeskeep` | Yes: `patches` sets `clouddesimkeep`; `state on=1 keep=1` is required twice | Nothing |
| `gapb2-generic-producers`, `-decay`, `-processes` | No | Add the steps below (`kCloudedGenericProducers`, `kCloudedGenericDecay`, `kCloudedGenericProcesses`) |
| `gapb2-recordskip` | No (the ini key `Clouded.RecordSkip` is set by the job) | Add the steps below (`kCloudedRecordSkip`) |
| `gapb2-homesatload` | No | Add the steps below (`kCloudedHomesAtLoad`) |

Steps for the last five repros: after step 2 and before the first `load_world`, `reflect_set` with path `Ts3Fixes.Instantiator.<switch>` and value true; then `reflect_get` of the same path with a `mustMatch` for true, directly after the set and again after the last world load (for `homes-at-load-china` also after the arrival in China, before `markforce`). Replace the logRequire `settings on: ... <switch>` with those read-backs; keep the proving lines as they are.

Why this works [verified in source]: `GcFamilyOn` (GenericCatchUp.cs), `RsOn` (CloudedRecSkip.cs), `HlOn` and the `MarkGate` call (CloudedBorn.cs:748) read the static field at each call, and the HomesAtLoad hooks are applied whatever the switch says. `ReflectSet` writes any field, returns the new value and bumps the switch generation. Not proven: that the value survives a world load and a trip (the second read-back tests that), and the exact text `reflect_get` prints for a bool. Repro `far-gapb-liveness-sv` sets `kFarSimFloorCount` the same way, but after the load, and has not run.

The repros `clouded-recskip-sv` and `homes-at-load-china` are also used by `clouded-recskip-1205.json` and `ea-homes-at-load-1211.json`. Check those two for an OFF arm before editing the shared repros.

`native/` is identical to 0081c42a3 (`git diff --quiet`), so asi and ini stay `rc1219d-fold-1219-ea169`.

`gapb-occult`: move it out of the runnable job list. B1 handoff: "Not run; needs Rodney OK (Dalexlol area, docs/2020)." and "docs/2020 says switch OFF only because NOT RUN; mask 0x80000605 already ON."

The second agent stopped at its context cap after this reading: no build, repin, registry check, selftest or dry run was done. Continue at step 1 below; step 2 is answered.

## Next steps

1. Build `ts3fixes` and `ts3agent` as `clouding-gaps-lenovo-1219-ea169`, with no game or queue running and no existing `game-copy` file overwritten. Register both without a repin and check the references against EA 1.69. asi and ini stay `rc1219d-fold-1219-ea169`.
2. Decide the switch variants first. According to the lane handoffs, B1 `gapb-farwake` pins a package with `kUnloadDesimFarBlock` baked on, and B2 a package with `kCloudedGenericProducers`, `kCloudedGenericDecay`, `kCloudedGenericProcesses`, `kCloudedRecordSkip` and `kCloudedHomesAtLoad` baked on (`build-fixes.ts --on`). One package with the shipped defaults may leave those jobs hollow. Check whether the repros flip the switches at run time; if not, build extra variants of the set with the same `--on` lists. Do not bake them into the package of the other jobs.
3. Repin the three queues to edition `ea`, the new set and `gateBranch` `test/clouding-gaps-lenovo-1219`, with the version read-back and `regexCases`. Jobs with a `pinReason` (for example `gapb-sitkeep`, agent package `pickers-1219-steam167`) are skipped by `repin.ts`: edit those by hand to the new agent package, which has `pick_lot` and `household:N` from this merge. No `gateWaived`, no weaker `mustMatch`, `logRequire` or `logForbid`.
4. Run the focused selftests, then preflight and dry run: `TS3_LAUNCH=ea TS3_EXE=Sims3Launcher.exe node tools/harness/queue.ts <queue> --dry-run`.
5. After `test/clouding-combined-1219` passes its own gate: merge its final head here, rebuild if `mods/` changed, then selftest-all and the gate.

Planned queue order: `clouding-gap-a2-1219.json` (3 jobs), `clouding-gap-b-1219.json` (4), `clouding-gap-b2-1219.json` (6). There is no start command yet: the queues still carry the pins of their lanes and must not be started on this laptop.

## Not proven

- The merged C# has not been compiled.
- The new test ops (`gapa2-*`, `farnpc-visit`, `farview`, `catchupplace`) were not reviewed line by line for the household, selected-Sim and unknown-scope exemptions. The merge removed no existing exemption (no removed line in `mods/`).
- `registry.ts check` was not run on the merged tree.
- Passed here: `tiers.ts --self-check` and the `reprostep` selftest. No other selftest was run.
- The lane handoffs (`clouding-gaps-a2-1219.md`, `clouding-gaps-b-1219.md`, `clouding-gaps-b2-1219.md`) list the open questions per job. None of the jobs has run. B1 says `gapb-occult` needs Rodney's OK.
