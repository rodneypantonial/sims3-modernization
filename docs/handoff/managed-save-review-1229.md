# managed-save-review-1229 handoff

Done: both reviews' points, rethrow checks for the re-cloud save wait and finish (behaviour), save guard retry (behaviour) and the DesimSave sites (source). Retry loop: Sleep failing for over kTripStuckMs (1.1 s) ends it (was up to 10 s, 30 s for travel or move). A cut travel hold now also gives the short-lot warning (SgTripLoss).

Passed on this head: savebarrier, saveguard, recloud (new part), clearnpc, travelhold, mod build (TS3_REF_DIR = main checkout game-copy/assemblies).

Left:
- unloaddesim result not confirmed, full recloud run result not confirmed.
- New tests not run against the old code to prove they fail (short repair, ClearNpcCore.Clear, Recreate, DsKeep in finally, DsBuild / DsMake, hold task reset, retry loop).
- Not changed: a reset of the trip-home task still cancels the trip home (state clean, ThHomeOff).
- Untracked empty .merge_file_vHzmAC in the worktree root: do not commit.
