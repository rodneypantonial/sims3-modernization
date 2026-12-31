# Far events F3 (NPC party) handoff 12-27 (6)

Branch `feature/far-events-npcparty-1227`, core feb69f37e9 merged. Switches off. Nothing run in game. No background runs alive.

Build: `ts3fixes.package.far-events-npcparty-1227-b` (sha256 8949753073ac..., staged in main `game-copy/`). The entry
without `-b` is older.

## Paths that end or advance a held party (EA code, `Sims3.Gameplay.Situations`)
| Path | Now |
|---|---|
| Stage alarms (`DoDisplayInvitation`, `DoPartyStartingSoon`, `DoNpcInvitationPhoneCall`) | re-armed while `FevNpcRules.Stopped` |
| Waiting stage (lot-change listener) | `Hold` returns false |
| Pulse, end time with no guests (`NpcParty.cs:1749-1753`) | `PulseHook` skips while stopped; repeating alarm works again on release; core's End at `r.End` exits the party |
| Host deleted / home lot changed (`HostedSituation.cs:119-134`) | EA `Exit` -> `CleanUp` sets `sNpcParty = null` (`NpcParty.cs:1061`): `EaObject` null, core sweep drops record and claims |
| Cancel (`Party.cs:263-276`; `Lot.cs:6103`, `PlumbBob.cs:392`, `RentScheduler.cs:54`) | same |

`Stopped`: record Staging, or Held on a clouded or after-load kept (`Far`) lot; never household; ends 1 game hour after `r.End`.
Proof: `NpcRulesTest.cs` (pure rule, 6 hand mutants) and source rules. Exit / drop paths are read in code only.
Hold is runtime only: after a load it relies on the core's load scan running before EA's first tick (unproven).

Core note (not changed): the sweep's `FevPark` has no alive check, so a Planned record of a gone party can log one
`HOLD-FAILED` until the daily scan drops it.

## Open
1. Smoke queue, not written. Repro in `tools/harness/repros.json` (`far-events-npcparty`): steps 0-6 and 12-13 of
   `far-eventcrowd-sv` with patches `farevents`, `farevnpcparty` on and `eventcrowd` off, then `reflect_call`
   `Ts3Fixes.Fixes.FevNpcPartyTest`, all `mustMatch`:
   - `start 6` -> `^npcparty start lot=0x`; `away` -> `^npcparty away`; `set_speed ultra`
   - until `^npcparty state party=1 .*phase=Held shown=0 .*errors=0 .*deferred=[1-9]`
   - `save_game {name: Repro-FevNpc}`, `load_save {file: Repro-FevNpc.sims3, reload: true}`, `autonomy` household off,
     then the same state match (`party=1 .*phase=Held`)
   - past start: `look` -> until `^npcparty state party=1 .*brought=[1-9]` with `onlot=[1-9]`, `shown=1`
   - end arm (second job, never looked at): until `party=0 .*ended=[1-9]`
   - order lines: `FevOrder` / `FevLog` go to `RecentLog` + `DiagLine`, not `ts3native.log` as far as checked (check
     `DiagLine` before putting `farevents: order load-scan .*held=1` then `first-frame` in a `logRequire`).
   Queue: bases as `follow-up-fold-1224` (asi, ini, agent), `fixesPackage` = the staged `-b` file,
   `gateBranch` this branch, `scriptErrorsMax: 0`. Then `queue.ts --dry-run` and read the text.
2. Registry counters 9503-9510, docs/index.md line, PLAN.md, fix ledger.

## Part 7 (12-27): stopped at the context cap. BLOCKER: Hold breaks the contract
- docs/1064 line 274 (hold contract) says an adapter that writes nothing "(NPC party today) must return false".
  `FevNpcParty.Hold` returns true and writes nothing (only `sFevNpcHeld`). The F8 claim is right [read in code].
- Runtime re-hold after a load depends on the core load scan (or `late-load` when the household is null there, which
  runs after `FevOrder("first-frame")`) coming before EA's first tick. Not proven; a save loaded without the mod runs EA on.
- Choose before the smoke: (a) `Hold` returns false (lane holds nothing; midway view and held save/load fall away), or
  (b) park in the save: remove EA's stage and pulse alarms in `Hold`, re-arm in `Resume`, add `Parked` and a `Scan`
  cleanup for switch off. A save without the mod then keeps a stuck NPC party, so (b) needs that cleanup story decided.
- Done: commit 8c149a09ed adds `farevents: order ea-tick stopped=<bool>` (once per world) and `started=` in the test
  op state. Order lines do reach ts3native.log: `DiagLine` -> userdiag.cpp `UdOtherLine`, "ts3fixes: " prefix,
  [UserDiag] Enabled=1 default, 400 lines per key [read in code].
- NOT done: build of 8c149a09ed (`build-fixes.ts --on kFarEvents,kFarEvNpcParty` exited 1, cause not read, log
  C:/ts3wt/tmp-fevnpc/build.log; `-b` does not have the ea-tick line), farevents selftest after that commit, repro and
  smoke queue, registry 9503-9510, docs/index.md, PLAN.md, fix ledger, rule review.
- Smoke plan when unblocked: far-eventcrowd-sv steps 0-6, 12-13 (patches farevents, farevnpcparty on, eventcrowd off);
  `start 6`, `away`, ultra until `deferred=[1-9]` and `phase=Held`; save_game, load_save reload, same state, run some
  sim time; logRequire `order (load-scan|late-load) .*household=True records=[1-9][0-9]* held=[1-9]` 1 and
  `order ea-tick stopped=True` 2; ultra until `started=1`, `look`, until `shown=1` then mustMatch
  `shown=1 onlot=[1-9]`; until `party=0` with `ended=0 errors=0` (EA's own end). Second job, never looked:
  `party=0 .*ended=[1-9]`.

## Part 8 (12-27): option (a) done, stopped at the context cap
- 5b3e5b5afe: `FevNpcParty.Hold` returns false; stage alarm and pulse hooks, `FevNpcRules` + its test, lead fetch removed. Parts 1-7
  above about holding are history. Household, selected and unknown-scope guests are never in EA's bring (selectable ones too).
- farevents selftest PASS (47 mutants). Build compiles with `TS3_REF_DIR=<main checkout>/game-copy/assemblies`.
  Registered `ts3fixes.package.far-events-npcparty-1227-c` (sha 56bdf8e4729d, `--on kFarEvents,kFarEvNpcParty`, in main `game-copy/`).
- Core view, read in code: `FevView` accepts Planned records, so a camera at the started party's shown lot calls `View` every 2 s.
  A clouded lot is not staged (`Stageable` takes Held only): it shows first, guests follow within about 2 s.
- Core lacks (not edited): (1) "clouded until complete" for a not-held event; (2) `Room` does not count `Built` of a Planned record
  (20-over-all-events cap), and takes no claims or lot hold for it. Each poll logs nothing; `HOLD-FAILED` is logged once per record and is expected.

Open, in order:
1. Repro `far-events-npcparty` + smoke queue. Steps: `far-eventcrowd-sv` 0-6, 12, 13 (patches farevents, farevnpcparty on, eventcrowd
   off); test op `Ts3Fixes.Fixes.FevNpcPartyTest`: `start 6` `^npcparty start lot=0x`, `away`, `state` `phase=Planned .*shown=0`;
   `save_game {name: Repro-FevNpc}`, `load_save {file: Repro-FevNpc.sims3, reload: true}`, state `party=1`; ultra until `started=1`,
   `look`, until `shown=1 onlot=[1-9]` and `brought=[1-9]` `errors=0`; check `guests=` unchanged by the reload (not duplicated).
   Second job, never `look`: until `party=0 .*brought=0 .*errors=0` (EA's own end). `scriptErrorsMax: 0`,
   `gateBranch` this branch, `fixesPackage` the `-c` file; `queue.ts --dry-run`, read the text.
2. Registry 9503-9510, docs/index.md, docs/1064 line 274 wording ("NPC party today" now returns false), PLAN.md, fix ledger.
3. ts3-rule-reviewer, selftest-all, gate-check. None run.

## Part 9 (12-27): smoke queue ready, stopped at the context cap
- 278ce122cc: repros `far-events-npcparty-sv` and `-unseen-sv`, queue `tools/harness/queues/far-events-npcparty-smoke-1227.json`, builds `ts3fixes.package` and `ts3agent.package` `.far-events-npcparty-1227-d` (lineage farevnpc, in main `game-copy/`). `queue.ts --dry-run` preflight ok, both jobs.
- farevents selftest PASS before the last test-op edit (`first=`); the package build after it succeeded.
- Docs, registry rows, PLAN, ledger done. No background runs alive.
- Open: ts3-rule-reviewer, `selftest-all`, `gate-check.ts --branch feature/far-events-npcparty-1227`.
- Unproven: all game behaviour (EA finds an NPC host on a clouded lot; the record returns after a load; a look unclouds the lot and brings guests; EA ends within 900 s of ultra).

## Part 10 (12-27): review fixes and gate. No background runs alive.
- Head before this note: 64815b79d1 (pushed). Build `ts3fixes.package.far-events-npcparty-1227-e` (agent stays `-d`), queue repinned, dry-run ok.
- Review of 333c3bf3c9 said FAIL. Fixed: end matches require `over=1` (was the vacuous `ended=0`), no empty guest bring, doc marks. The new head is not re-reviewed.
  Open, core file, not edited: `FevFail` writes only to `AppliedLog`, so the queue's `logForbid "farevents: .* MISSING"` cannot see hook, scan or view throws (`errors=0` in the state matches covers the adapter's own catches).
- Also fixed: farevents selftest classed PURE, two swap-stack rows, NPC party repros moved before the `sweep-*` block, `gateBranch` on the queue, core test fix 8b65e83460 cherry-picked.
- Gate at 64815b79d1: selftest 152 PASS 0 FAIL (TIMING deferred), build+queues, household, docs, tip, pushed PASS. FAIL:
  - test-audit save-matrix bundle-1105: `CloudedSaveBarrier.cs` / `DesimSave.cs` changes come from the core branch; only core builds are named. Needs a saveMatrix job (core lane or the fold).
  - mutant-left: open mutant journal in the core-live worktree (`far-events-core-live-1227`, `FarEvent.cs`). Not this lane's; its next `--run-mutants` repairs it.
- This note changes the tree: rerun `selftest-all.ts` before the next gate.
- Smoke not started (gate not PASS). Start when no chain runs:
  `node C:/ts3wt/far-events-npcparty-1227/tools/harness/queue.ts C:/ts3wt/far-events-npcparty-1227/tools/harness/queues/far-events-npcparty-smoke-1227.json`

## Part 11 (12-27): on the gated core (ca75e091f6)
- Merged clean. F3 now overrides `StageLive` (true = started, EA still owes guests): the core builds them behind the clouded lot, then `View` runs EA's bring. `Hold` is never called, so no HOLD-FAILED line.
- `FevNpcBring`: on-lot guests first; cap = `Room` + own `Built` (staged/live), every brought guest counts. This differs from the core handoff's extra-only formula, which could pass 20.
- Queue and repro: after `look` the record is `phase=Live`. Part 10's "Gate" lines are about the old head.
- Open: rule review of this delta, selftest-all, gate-check, smoke. Nothing run in game.
- Stopped at the context cap after merge commit c403cf8c72 (farevents selftest ok, 52 mutants). NOT done:
  1. Build `TS3_REF_DIR=<main checkout>/game-copy/assemblies node tools/setup/build-fixes.ts --on kFarEvents,kFarEvNpcParty --tag far-events-npcparty-1227-f`
     (not compiled since the merge), stage in main `game-copy/`, `builds.ts register --lineage farevnpc` (check the printed version
     read-back), repin `far-events-npcparty-smoke-1227.json` (`fixesPackage` still `-e`, the old core). Agent `-d` predates the
     core's agent sources if any changed; check `builds.ts check`.
  2. `builds.ts --self-check`, registry check, check-docs-code, merge-reached selftests (cloudedmodplaced, cloudedsliced, desimrefs,
     frozenpageout, householdexempt, savebarrier, venuegate), queue `--dry-run` (read `V superseded`, `preflight: FAIL`).
  3. Rule review of `ca75e091f6..HEAD`, then gate and smoke.

## Part 12 (12-27): D6 cap fixes after review
- `FevNpcRoom` (replaces Part 11 formula): counts other events' hidden bodies and the host, so host + brought guests <= 20; only guests still in EA's list are invited. Cases in the farevents selftest. Package `-g`. Not game tested.

## Part 13 (12-28): chain refusal fixed. No background runs alive after selftest-all.
- `fevnpc-smoke` refused before launch: the `ts3agent.package.far-events-npcparty-1227-d` row had no `commit` (registered without `--commit`).
- Rebuilt from clean head addc146547, byte-identical (311073c0c538); registered as `-h` with `builds.ts add --commit`, queue repinned by hand
  (auto-repin skips a queue that also pins the follow-up-fold set). Other pins had commits and matching hashes.
- `queue.ts --dry-run` now exits 2 for a gateBranch queue with a compiled pin that no row gives a commit (`noCommit`, gate-stamp.ts). Needs a short review.
- Not pushed. The gate must pass again on the new head before the chain starts (the old stamp's builds.json has no `-h` row).

## EA 1.69 (branch feature/far-events-npcparty-ea-1228, 2026-12-28)
Base 7d7aef9436. `ts3fixes.package.far-events-npcparty-1227-g-ea169` and `ts3agent.package.far-events-npcparty-1227-h-ea169`
built against `game-copy/assemblies-ea169`; refs-resolve-check 0 unresolved (Ts3Fixes, Ts3Agent, Ts3AgentPlugin with
Ts3Agent.dll on `--game`) [verified]. All 105 ts3fixes InternalCall names are in the `follow-up-fold-1224-ea169` asi
[verified by string scan]. Queue `far-events-npcparty-smoke-ea169` (repro `far-events-npcparty-ea169-sv` = Steam steps with
save `Repro-FevNpcEa169`; unseen repro shared, it saves nothing), dry run exit 0, NOT RUN. Gate not run, not pushed.

## Part 14 (12-28): hook frame (`bugfix/fevnpc-hookframe-1228`)
- `FevNpcHook.InitHook` kept a `FevRec` local; moved to static `FevNpcAdd` (never yields). `PlaceHook` holds no value of our types.
- Review fixes (one commit each, source rules in the farevents selftest): one bring per record (`FevRec.Tried`, a throw or a child left waiting counts an error); no bring while a household or unknown-scope guest is invited; bring only in `WaitForSelectableGuestToArrive` and not once `SomeGuestsHaveArrived`; ForcePlaceSim hook removed, bring runs with `Simulator.YieldingDisabled` [inferred that CheckYieldingContext(false) then reads false; logged `fevnpc: yieldctx=0|1`, both smoke queues forbid 1].
- Household refusal counter (+3) can no longer count: the bring stops before it. Smoke queues not run.
- Repin before any run: `ts3fixes` package pins in `far-events-npcparty-smoke-1227.json` and `-ea169.json`, new builds.json rows (`ts3fixes.package.far-events-npcparty-*`, 1.67 and `-ea169`). Not packaged or registered here.
