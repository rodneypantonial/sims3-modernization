# Re-clouded graves lose their dead Sim (2026-12-13)

Branch `bugfix/recloud-grave-desc-1213` off dev `merge/integration-1212d` @c17c7fbcd. Not run in the game.

## Cause [verified, source + 1212c logs]
`CiUrnsRelease` sets `Urnstone.DeadSimsDescription` null at the page-out and holds the Sim in memory. `CbFinish` returns through
`RcFinish` for a re-clouded lot, before `CiPageIn`, so `CiReattach` never ran. All four lots in the logs kept their urn live
(`keepkind kind=urnstone`): the urn never left, only its reference was cleared. The `urn out` lines have no `urn in` line.

## Fix: every way a lot comes back
| Path | Before | Now |
|---|---|---|
| Re-cloud page-in (`RcFinish`; normal, must-load, save, travel) | never | `CiLotIn` after `RcReattach`, before the census |
| Born page-in, check equal | `CiPageIn` | same |
| Born page-in, native rc -21 and check differs | never (parked born urns too) | `CiLotIn` in `CbFinish` |
| Page-out refused / aborted after the release (begin, seed, keep arm, write) | `CiReattach` each | same |
| Page-out: keep ids refused, native fault (-20, -99), hull or detach failure, a throw | never | `CiOutEnd`, `finally` of both page-out drivers |
| Page-in failed (other rc) | - | only live urns; the rest stays held for the retry |
| Unchanged grave lot (`same=1`) at a save | stays out, held Sim is in no save | `same = false` while urns are held: page row, so the save pages it in |
| World quit | held Sims of the old world stayed and could reach the next world's urn | `CiUrnsWorldQuit` |

Once per release: an attached ref leaves its list, a second call finds nothing. `CiResPageIn` (id remap) runs first, as in `CiPageIn`.
The save barrier finishes waiting checks (`CbSaveFlush`) before EA writes, so no Alienware-owned function is changed.

## What `nulled=` covers
Every reference field (no value types, no strings) of every script object in the lot's vector that was set at the page-out and is null
at the page-in. Seen in 411 `recloud in` lines on this laptop: `Urnstone.DeadSimsDescription` (13 lines), `ChairSectional.mBuildBuySuite` (2).

| Reference cleared or lost at a page-out | In `nulled=` | Restored on the re-cloud path |
|---|---|---|
| `Urnstone.DeadSimsDescription` | yes | fixed here |
| `Career.mCareerLoc` (job / school building) | no, the Sim holds it | fixed here (same missed call) |
| `BuffInstanceHaunted.mUrnStone` (haunted NPC) | no, the buff holds it | fixed here (same missed call) |
| `PlantDefinition` fields | yes | yes, by name (`repaired=`) |
| `VisualEffect` fields (e.g. `JunkPile.mFullVFX`) | yes | EA startup, `RcRestoreFx`, `RcReslotFx`; the census counts them |
| `BuyModeSuite` fields (`ChairSectional`, `Cabinetry`, `SwingSet`, `BoxStall`) | yes | EA's getter makes a new one; no saved data |
| Kept items' container and slot | no | yes, `RcReattach` |
| Houseboat hull and its lot | no | yes, `RcHullRebind` |
| References to objects outside the lot (tokens) | yes, if unresolved | yes by id; failures are `unresolved=N` (known open item, not changed here) |
| Any other type | yes | not expected; now reported as lost |

## Detection
New line after `recloud in`, when a field is null and neither repaired nor one EA makes again:
`recloud: FAIL refs-lost lot=0x8C41002E8A3EC4D0 lost=1 [48EE0030CDBF8AE0:Urnstone.DeadSimsDescription]`.
`queue.ts` `NEVER_LOG` fails every job that logs it, without a queue entry. Builds up to 1212c do not log it: forbid
`recloud in .*nulled=[1-9]` in their queues.

## Saves already written with the loss
- Detectable [verified, decompiled 1.67]: the urn is saved with `DeadSimsDescription` null, but keeps `mOriginalHouseholdId`,
  `MinuteOfDeath`, `mTimeOfDeath` and the epitaph. A grave EA left empty has none of these set [inferred].
- The Sim may still be in that first save: `Relationship.sAllRelationships` is saved, and relatives' `Genealogy.mSim` points to it.
- The next load removes it step by step [verified, rule]: only an urn or a household calls `Fixup`, and `PostLoadFixUp` drops the
  relationships of every description without it. After one more save only the family tree can still hold it.
- Repair: possible in principle for a save not loaded and saved again since (find the dead Sim without an urn). The urn has no id of its
  Sim, so a lot with several empty graves is ambiguous. Not built. No save with the loss was read here [inferred].
- Only test builds with `kCloudedRecloud` and `kCloudedStableIds` can have written one.

## Left
See the end of this file for checks; anything not listed there is open.
