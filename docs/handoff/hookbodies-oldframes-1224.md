# Dropped released frames: what stays waived (2026-12-24)

Branch `bugfix/hookbodies-oldframes-1224` from a2e4a11430. No shipped code changed, no build made. Decision (Rodney 2026-12-24, relayed
by the main agent): a frame that drops only once, on the first load of an older save, is left. No fix, no mechanism.

## Counts (tools/old-frames-table.ts, full list docs/data/old-frames-drops.tsv)
- 531 released methods (103 hooks, 428 helpers and lambdas) drop and are not proven sleep-free. hookbodies compares hooks only.
- 71 (22 hooks) landed on master 20b72d2f94 and drop since the third fold. 125 (21 hooks) are v0.3.5 frames that v0.3.6 already drops.
  The other 335 (60 hooks) drop on master too, but not in v0.3.6. Clouding or not was not split per commit.
- The paths over-approximate virtual calls: "may be in a save", not "is".

## Once or on every reload: NOT confirmed for all hooks
- Normal case [read in code]: ReadTask loads by name + checksum; SsRemap (SavedStacks.cs) only handles entries the game dropped. A new
  save holds the new body's checksum, so it lands. Loading the old save again drops the frame again.
- Exception [inferred, docs/242 line 27 + SsSumTable.Add]: a hook class that does not derive from the game class is not found by name,
  and SsRemap refuses a checksum two methods share. Such a frame would drop on every reload of a NEW save.
  250 patch-table hooks fit offline (plain class, shared checksum, sleep not ruled out). It is a candidate list, not a run-time proof.
  The offline check leaves out the stubs, whose checksums win over ours, and matches `class X` by text.
- Six waived hooks are in it; their rows say OPEN, not "once": MtShellHooks.NameHook, MtShellHooks.AddrHook,
  RhHhCareerHook.LeaveHook, RhHhSchoolLeaveHook.LeaveHook, PoolNoLaneHook.TestHook, PoolNoLaneHook.DTestHook.

## Possible permanent harm (picked by hook name and purpose; bodies and cleanup NOT read; all other hooks: not checked)
LsfGhostHook.GhostHook, OccWolfRevertHook.RevertHook, RouteBackoffHook.BtStart, RouteBackoffHook.UfPre / UfArrive / UfGhostCut,
HbwHook.WaitHook, CbLotHook.MoveInHook / MoveOutHook, RhHhOppMgrHook.DoneHook, RhHhSimHook.GradHook, RhHhStaticHooks.GradHook,
DrPlDestroyHook.DestroyHook, BDvHook.DisposeHook, CbStoneHook.SpawnHook; helpers Fixes.CpExitWait (rabbit hole exit), Fixes.RaFinish (fade).

## Open
- hookbodies --base=v0.3.6 FAILs: 113 changed bodies and 1 local type (before this branch too, same allow rows). Rows are tagged
  @v0.3.5; not added for v0.3.6, because each needs the once-only answer first.
- Settle the exception: how the game resolves a plain hook class by name (native table read), then the 250 candidates.
- RouteBackoffHook.UbwPreSim and SteadyGigHook.MissedHook already said "frames land"; the four other landing rows are corrected.
