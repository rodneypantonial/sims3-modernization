# pagein-starve-1231: sliced page-in checks starved (release blocker)

Branch `bugfix/pagein-starve-1231` from 7c9ec8fd22. Built and tested offline, NOT RUN in game, not folded, build not registered.

## Cause
`CbRunChecks` walked `sCbChecks` newest first and stopped after `kMaxMs` (8 ms) a frame, so older checks got no pass while newer ones stayed queued [verified in code; that this is what held the nine lots of the 04:17 run is inferred].

## Fix
Each visit stamps the check (`CbCheck.Turn`); `CloudedSlicedCore.WalkOrder` takes the longest not walked first, ties newest first. No cursor to keep valid across adds, removals, exceptions or a world quit. A walk that reaches every check keeps the old order; `SpiRevealAtUnpause` resets the stamp so revealed lots go first in the same order; the save drain stays unlimited. No switch. Test op `sliced-pagein` `waits`: passes and age per loading lot.

## The wait is still minutes with many lots (open, needs a decision)
From `release-resortstaff-rerun5-1230-ea-...-resortstaff-keep-...-ts3native.log`:
- 15 of 23 finished page-ins had `passes=541`: they hit `kWbdMaxPasses` (600, then reset to 540 and one more) on a world-builder data object [verified].
- 5 `checks-wbd` dumps: 4884 frames, 84.6 s, 17 ms of checks a frame, 26 checks queued on average [verified]. About 1 to 2 checks reached a frame [inferred].
- 17 loading lots, 600 passes each: 17 x 600 / k frames = 10200 (k=1) or 5100 (k=2) frames. At an assumed 20 to 30 fps [inferred] that is about 3 to 8 minutes.
So the fix gives every lot progress, but all lots finish together late; the first begun is not early.

Proposal (not built):
1. Count the data-object ceiling in frames or game-unpaused seconds since the replay, not in visits (e.g. 600 frames, about 20 s). Risk: at the ceiling `CbWbdLateKill` removes the data object, and a check that goes past `kWbdMaxPasses` finishes with whatever is left, so objects can leave by themselves; a ceiling that runs out while paused or in a save must not apply.
2. Cheaper visits, behaviour identical: `CheckReady` is true from pass 60 whatever `CbStarted` returns, so `CbStarted` (the lot query) need not run after that. Saving not measured.

## Pre-mortem
- A check that joins during the walk waits one frame (before: newest first, it was walked next frame too).
- A check that throws is stamped first and goes to the back, so it cannot block the others.
- Parked and replaying checks are not stamped; a parked one is stamped 0 again at reveal.
- Passes of a new lot are now as slow as an old lot's while many wait: a lot near the camera can show later than before. The wait is shared, not shorter.
- Per frame: one `long[]`, one array and one sort of the queued checks (tens).
- Nothing is shown or saved before its check is done: `CbFinish` and the save drain are unchanged.

## Repro plan (game, later)
About 10 page-ins in a resort world (world-builder data lots), game running: note the first begun lot; poll `sliced-pagein waits`. Pass: passes of every loading lot rise between two polls, and the first begun is `activated` within a bound. Set the bound from the first run (by the calculation above, about 10 x 600 / k frames); no tighter bound until proposal 1 or 2 is in. No queue written yet.
