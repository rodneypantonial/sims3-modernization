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
