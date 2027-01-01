# Page writer: Open and Detach against the freeze limit (200 ms per step in play, target 50)

## Detach: not split

Facts read from code (`CloudedRecloud.cs` `RcSliceDetach`, `RcDetach`); nothing measured with the writer on.

One call does: gap compare (lot, kept objects, timers, scope) with the commit's lists; `UnParent` per kept slotted
object (the only per-kept-object step); `RcSliceTimers` (ends the Global timer hold, captures alarms); home, master-state
and festival captures; `RcDeadOutside` and `RcSliceIndex` (walks of the token map); destroy ring start; `RcEmpty`
(swaps the dictionary of each kept object's container inventory).

Stopped halfway:
- The gap compare holds for the instant it runs. A game tick after it can move a kept object, and the rest of the detach
  would act on a lot nobody compared. Comparing again is impossible once some objects are unparented.
- Between `UnParent` calls the lot is live: kept objects lie off their slot while the slot owner is still there; a Sim
  routing or using either one sees a state EA never makes.
- The row is already in (lot booked out). A save or page-in would have to finish the detach first, and an error in a later
  slice leaves a half detached lot that `RcDropThrew` books but cannot undo.
- `RcEmpty` must stay last: nothing after it may throw before the destroys.

Splitting is not safe, and 62 ms (Steam, 153 objects; 27-71 ms elsewhere) is under the 200 ms limit. Left as one call.
It stays above the 50 ms target.

The detach logs `pw-own detach lot= objects= slices=1 longest= total=` (ms).

## Open: sliced

`PwAdapter.OpenSlice`: script scan in chunks of 8 (type and task context read once, handed to the seal), seal, then
`Hold` in chunks of 8, about 5 ms a slice. Doors and native open in the last slice. When it spanned more than one slice,
the last one first compares the page ids and lot ids with the start and asks the task contexts of all objects in one
native call; a difference refuses, retried as before. A type change with no context is left to the check's `task-states`
compare. A shadow take stays one call. Log line `pw-own open lot= objects= slices= longest= total=` (ms).
The seal is still one call. Nothing measured.
