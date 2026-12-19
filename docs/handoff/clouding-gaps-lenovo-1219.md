# Clouding gap queues for EA 1.69, Lenovo (2026-12-19): merged, NOT built

Branch `test/clouding-gaps-lenovo-1219`, worktree `C:/ts3wt/clouding-gaps-lenovo-1219` (has the `game-copy` junction). The first agent stopped at its context cap after the merges. The EA 1.69 set is built and registered (see Build); nothing has run in game.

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

## Build (from 36230b48d, set `clouding-gaps-lenovo-1219-ea169`)

| file in `game-copy/` | sha256 |
|---|---|
| `ts3fixes.package.clouding-gaps-lenovo-1219-ea169` | `d774ff20935b32c656abee1fdaffa30ed04d63002a8a93e6de97d68fd9ba0599` |
| `ts3agent.package.clouding-gaps-lenovo-1219-ea169` | `78bbe783b20665ec5266763f8718ba9ca56e54de6775e5baaef7759575f7f027` |

- Built with `TS3_REF_DIR` on `game-copy/assemblies-ea169`, shipped defaults, no `--on`. The tuning values equal those of `clouding-combined-1219-ea169`. The merge caused no compile errors.
- `refs-resolve-check.ts --game game-copy/assemblies-ea169`: ts3fixes 0 unresolved. `Ts3AgentPlugin.dll` lists 5 types of its own loader `Ts3Agent.dll` (`Args`, `Dispatcher`, `Handler`, `Json`, `McpException`) and no game type. The check that `build-fixes.ts` runs itself always reads the Steam assemblies.
- `registry.ts check --root <this worktree>`: 0 problems. Without `--root` it also reads the main checkout, which is on an older branch, and reports 5 problems (4 overlapping reservations, 1 list of unreserved slots). None comes from this branch.
- `catchupplace` (36230b48d) now also refuses the active lot, the selected Sim's lot and unknown scope. Read in the B2 repros: they place on a lot without a household that was clouded earlier in game 2, so no refusal is expected. Not run in game.
- Off in this package: `kUnloadDesimFarBlock`, `kCloudedGenericProducers`, `kCloudedGenericDecay`, `kCloudedGenericProcesses`, `kCloudedRecordSkip`, `kCloudedHomesAtLoad`. The jobs that need them on must switch them at run time or use their own variant.

## Next steps

1. Done: built and registered, see Build.
2. Decide the switch variants first. According to the lane handoffs, B1 `gapb-farwake` pins a package with `kUnloadDesimFarBlock` baked on, and B2 a package with `kCloudedGenericProducers`, `kCloudedGenericDecay`, `kCloudedGenericProcesses`, `kCloudedRecordSkip` and `kCloudedHomesAtLoad` baked on (`build-fixes.ts --on`). One package with the shipped defaults may leave those jobs hollow. Check whether the repros flip the switches at run time; if not, build extra variants of the set with the same `--on` lists. Do not bake them into the package of the other jobs.
3. Repin the three queues to edition `ea`, the new set and `gateBranch` `test/clouding-gaps-lenovo-1219`, with the version read-back and `regexCases`. Jobs with a `pinReason` (for example `gapb-sitkeep`, agent package `pickers-1219-steam167`) are skipped by `repin.ts`: edit those by hand to the new agent package, which has `pick_lot` and `household:N` from this merge. No `gateWaived`, no weaker `mustMatch`, `logRequire` or `logForbid`.
4. Run the focused selftests, then preflight and dry run: `TS3_LAUNCH=ea TS3_EXE=Sims3Launcher.exe node tools/harness/queue.ts <queue> --dry-run`.
5. After `test/clouding-combined-1219` passes its own gate: merge its final head here, rebuild if `mods/` changed, then selftest-all and the gate.

Planned queue order: `clouding-gap-a2-1219.json` (3 jobs), `clouding-gap-b-1219.json` (4), `clouding-gap-b2-1219.json` (6). There is no start command yet: the queues still carry the pins of their lanes and must not be started on this laptop.

## Not proven

- The merged C# compiles but has not run in game.
- The new test ops (`gapa2-*`, `farnpc-visit`, `farview`) were not reviewed line by line for the household, selected-Sim and unknown-scope exemptions. The merge removed no existing exemption (no removed line in `mods/`).
- Passed here: `tiers.ts --self-check` and the `reprostep` selftest. No other selftest was run.
- The lane handoffs (`clouding-gaps-a2-1219.md`, `clouding-gaps-b-1219.md`, `clouding-gaps-b2-1219.md`) list the open questions per job. None of the jobs has run. B1 says `gapb-occult` needs Rodney's OK.

## Run-time switches done (2026-12-19, third agent)

Replaces the "To do" column of the switch table. Not run in game, not repinned.

- The five B2 repros set their switch with `reflect_set` before the first `load_world` and read it back with `reflect_get` (`^true$`, HOLLOW when off) after the set and after the last load; `homes-at-load-china` also in China on both visits. The matching `settings on` logRequires are gone, also the one of `gapb-farwake`.
- `reflect_get` returns a JSON bool, matched as `true` / `false` [verified in source]. No ts3fixes or ts3agent code writes these fields back at a world load [verified by grep]. EA tunes them in the start-up initializers, before the menu (docs/339); that EA does not tune again on a load or trip is [inferred], the later read-backs test it.
- `clouded-recskip-1205.json` and `ea-homes-at-load-1211.json` have no OFF arm on the shared repros: both jobs require the switch on.
- `clouded-gapa2-statue-ol`: both `gapa2-portal` steps are hard, accept only before=1 or spawned=1, and ask again every 15 s (25 min at most), else HOLLOW. That repeated `TrySpawnTimePortal` calls are harmless is [inferred].

### gapb-occult, taken out of clouding-gap-b-1219.json

Waits for Rodney's OK. To put it back, add this to `jobs`:

```json
{
 "id": "gapb-occult",
 "note": "[forced repro, queued only: needs Rodney OK, docs/2020 NOT RUN] kFarSimOccult ON (patch) + default type mask 0x80000605: occult NPC far round trip (census, arm, held, wake, compare), Baseline-BP. HOLLOW (N/A) when no occult NPC is far-eligible. Proof: compare \"round trip whole\".",
 "asi": "game-copy/ts3native.asi.rc1219d-fold-1219-steam167",
 "iniBase": "game-copy/ts3native.ini.rc1219d-fold-1219-steam167",
 "fixesPackage": "game-copy/ts3fixes.package.rc1219d-fold-1219-steam167",
 "pinReason": "rc1219d release candidate, untouched builds",
 "releaseDefaults": true,
 "save": "Baseline-BP",
 "gameArgs": [
  "-disablestoryprogression"
 ],
 "clearUserDirs": [
  "ts3native/lw/clouded/skip"
 ],
 "noiseCheck": false,
 "ini": {
  "Clouded.Verbose": 0,
  "UserDiag.LinesPerPrefix": 8000
 },
 "run": {
  "repro": "farsim-occult-roundtrip"
 },
 "timeoutMin": 60,
 "scriptErrorsMax": 0,
 "logRequire": {
  "^ts3native 0\\.36\\.370-rc1219n ": 1
 },
 "logForbid": {
  "^FAIL\\b": 0,
  "clouded: native fault": 0,
  "clouded: fault in": 0,
  "cloudedborn: .* threw": 0,
  "clouded: born manifest-fail": 0,
  "clouded: born mark-fail": 0,
  "[/]Users[/][^<]": 0,
  "clouded: born mark-refused": 0,
  "^ts3fixes: cloudedborn: differs lot=": 0,
  "^ts3fixes: cloudedborn: pagein lot=0x[0-9A-F]{16} why=.* census=differs": 0,
  "^ts3fixes: cloudedborn: foreign lot=": 0,
  "clouded: born manifest-read .* world file changed": 0,
  "cloudedborn: pagein lot=0x[0-9A-F]{16} why=must-load: tomb room or apartment shell": 0,
  "^ts3fixes: cloudedborn: kept-settle lot=0x[0-9A-F]{16} .* twins=[1-9]": 0,
  "^ts3fixes: cloudedborn: arch-twins lot=0x[0-9A-F]{16} .* busy=[1-9]": 0,
  "^ts3fixes: cloudedborn: household-born lot=0x": 0,
  "^ts3fixes: settings on: (.*, )?kCloudedRecordSkip(, |$)": 0,
  "cloudedborn: holder [^ ]+ FAIL": 0,
  "cloudedborn: (weather stone|penthouse check) threw": 0,
  "cloudedborn: time portal replay missing": 0,
  "cloudedborn: travel arrival threw": 0,
  "^ts3fixes: bornscript: .*threw": 0,
  "\\bFAIL\\b.*liveness": 0,
  "^ts3fixes: liveness hour: .* (errors|player) [1-9]": 0
 }
}
```

## Run-time switches done (2026-12-19, third agent)

Replaces the "To do" column of the switch table. Not run in game, not repinned.

- The five B2 repros set their switch with `reflect_set` before the first `load_world` and read it back with `reflect_get` (`^true$`, HOLLOW when off) after the set and after the last load; `homes-at-load-china` also in China on both visits. The matching `settings on` logRequires are gone, also the one of `gapb-farwake`.
- `reflect_get` returns a JSON bool, matched as `true` / `false` [verified in source]. No ts3fixes or ts3agent code writes these fields back at a world load [verified by grep]. EA tunes them in the start-up initializers, before the menu (docs/339); that EA does not tune again on a load or trip is [inferred], the later read-backs test it.
- `clouded-recskip-1205.json` and `ea-homes-at-load-1211.json` have no OFF arm on the shared repros: both jobs require the switch on.
- `clouded-gapa2-statue-ol`: both `gapa2-portal` steps are hard, accept only before=1 or spawned=1, and ask again every 15 s (25 min at most), else HOLLOW. That repeated `TrySpawnTimePortal` calls are harmless is [inferred].

### gapb-occult, taken out of clouding-gap-b-1219.json

Waits for Rodney's OK. To put it back, add this to `jobs`:

```json
{
 "id": "gapb-occult",
 "note": "[forced repro, queued only: needs Rodney OK, docs/2020 NOT RUN] kFarSimOccult ON (patch) + default type mask 0x80000605: occult NPC far round trip (census, arm, held, wake, compare), Baseline-BP. HOLLOW (N/A) when no occult NPC is far-eligible. Proof: compare \"round trip whole\".",
 "asi": "game-copy/ts3native.asi.rc1219d-fold-1219-steam167",
 "iniBase": "game-copy/ts3native.ini.rc1219d-fold-1219-steam167",
 "fixesPackage": "game-copy/ts3fixes.package.rc1219d-fold-1219-steam167",
 "pinReason": "rc1219d release candidate, untouched builds",
 "releaseDefaults": true,
 "save": "Baseline-BP",
 "gameArgs": [
  "-disablestoryprogression"
 ],
 "clearUserDirs": [
  "ts3native/lw/clouded/skip"
 ],
 "noiseCheck": false,
 "ini": {
  "Clouded.Verbose": 0,
  "UserDiag.LinesPerPrefix": 8000
 },
 "run": {
  "repro": "farsim-occult-roundtrip"
 },
 "timeoutMin": 60,
 "scriptErrorsMax": 0,
 "logRequire": {
  "^ts3native 0\\.36\\.370-rc1219n ": 1
 },
 "logForbid": {
  "^FAIL\\b": 0,
  "clouded: native fault": 0,
  "clouded: fault in": 0,
  "cloudedborn: .* threw": 0,
  "clouded: born manifest-fail": 0,
  "clouded: born mark-fail": 0,
  "[/]Users[/][^<]": 0,
  "clouded: born mark-refused": 0,
  "^ts3fixes: cloudedborn: differs lot=": 0,
  "^ts3fixes: cloudedborn: pagein lot=0x[0-9A-F]{16} why=.* census=differs": 0,
  "^ts3fixes: cloudedborn: foreign lot=": 0,
  "clouded: born manifest-read .* world file changed": 0,
  "cloudedborn: pagein lot=0x[0-9A-F]{16} why=must-load: tomb room or apartment shell": 0,
  "^ts3fixes: cloudedborn: kept-settle lot=0x[0-9A-F]{16} .* twins=[1-9]": 0,
  "^ts3fixes: cloudedborn: arch-twins lot=0x[0-9A-F]{16} .* busy=[1-9]": 0,
  "^ts3fixes: cloudedborn: household-born lot=0x": 0,
  "^ts3fixes: settings on: (.*, )?kCloudedRecordSkip(, |$)": 0,
  "cloudedborn: holder [^ ]+ FAIL": 0,
  "cloudedborn: (weather stone|penthouse check) threw": 0,
  "cloudedborn: time portal replay missing": 0,
  "cloudedborn: travel arrival threw": 0,
  "^ts3fixes: bornscript: .*threw": 0,
  "\\bFAIL\\b.*liveness": 0,
  "^ts3fixes: liveness hour: .* (errors|player) [1-9]": 0
 }
}
```
