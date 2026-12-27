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
