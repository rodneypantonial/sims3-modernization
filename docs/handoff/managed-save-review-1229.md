# managed-save-review-1229 handoff

Done: review points of 4c79de2566 (ResetException rethrow: short, recreate and repair passes, DsBuild, DsMake, switched-to passes, ClearNpcCore.Clear, travel hold tasks). clearnpc, unloaddesim, travelhold selftests pass.

Left:
- savebarrier, saveguard, recloud selftests and the full mod build not confirmed on this head.
- New tests not run against the old code to prove they fail.
- No check yet for the CloudedRecloud save wait/finish rethrows and the CloudedSaveGuard retry rethrow. Decision moves into Core not done.
- PLAN.md entry not written. Suggested: "12-29 bugfix/managed-save-review-1229: save code passes a destroyed save task on up instead of swallowing it; not folded."
- Not changed: a reset of the trip-home task still cancels the trip home (state clean, ThHomeOff); the CloudedSaveGuard retry's 50 ms wait loop swallows non-reset Sleep errors (bounded by the retry clock).
- Untracked empty .merge_file_vHzmAC in the worktree root: do not commit.
