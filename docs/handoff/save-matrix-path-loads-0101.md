# Save matrix `--path-loads` (2027-01-01)

Port of r7's `queueLoad` (44a2b4f8dc) to join2's save-matrix.ts. Branch `bugfix/save-matrix-path-loads-0101` from 5273da479b.

- `--path-loads` (needs `--recloud-first`, the reload case and a case with a save path; not with `--trip-reload` / `--stay`):
  the newest save of overwrite, back-to-back, unpaused, build-mode, travel-away (a copy) and travel-home is loaded after ON and OFF.
- Sides `path-<name>` in `extra` of reload-pending.json; queue.ts loads them through its existing extra loop (`--extra path-<name>`).
  Each gets the ON load's check: households, census, lot objects by id, 60 s of play, new errors against the OFF load.
- A path without a save stays listed with an empty name, so its load is a hollow FAIL. Only a build-mode save the game refuses is left out.
- queue.ts `pathLoadsLine`: "path-loads: N of M saves reloaded", a hollow FAIL when N < M or no path save is listed.
- With the option each path case takes a lot census and puts a lot out before its save (r7 did this under `--recloud-first`).
  back-to-back: the lot is out for the first save, the second save is the one loaded.
- In the travel job of the two queues named in join2-final-0101.md. Their `reload` smoke jobs have no path case and stay as they are.

Checks: save-matrix and queue self-checks rc 0, repro-wiring rc 0, queue-wiring rc 0.

Open:
- Never run in the game. The travel jobs load up to 6 more saves in the same 120 min `timeoutMin`, which was not changed or measured.
- test-audit.ts exits 2 on both queues: V dead-switch, no `recloudAuto` in the job (not from this change, decide there).
- Dry run: preflight refuses both queues, their pinned builds are not in this worktree.
- `clouding-savematrix-recloud-frozen-1229-rerun6-20261231` is not on this branch and was not changed: add `--path-loads` to its travel job.
- The mutants named in the comments were not run.
