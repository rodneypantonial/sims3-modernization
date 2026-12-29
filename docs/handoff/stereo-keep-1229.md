# Handoff: stereo-keep-1229 (2026-12-29 PHT, not run in game)

Done: `bugfix/slice-absorb-1229` merged (e80c134db). Builds `ts3native.asi.stereo-keep-1229b-ea169` and
`ts3fixes.package.stereo-keep-1229b-ea169` (lineage clouding-release, commit e80c134db, copied to game-copy).
Queue `stereo-keep-rerun2-1229-ea` repinned, stereo-due first with the take-out time check; dry run exit 0.
Native build.cmd (Steam) passed its self-test; EA native self-test not run.

Open, for the next agent (do this before the gate, so there is one build and one gate):
1. Merge `bugfix/takeout-endframe-1229` @ b618d150f (switch `cloudedtakeoutenddefer`, ON; its handoff is
   `docs/handoff/takeout-endframe-1229.md` on that branch).
2. Check its recloud selftest ended green (`C:\ts3wt\_selftest-logs\takeout-endframe-1229-recloud.log`); else rerun after the merge.
3. Rebuild both packages under a new tag, register, repin the queue.
4. Add the jobs of `tools/harness/queues/drafts/takeout-endframe-1229-ea.json.draft` only if they really reach the 15 s cap
   in the fixed build; else a ring-off (`Clouded.DestroyRecord=0`) control job carries that check. Queue under about 50 min.
5. Dry run, commit, push to dev.

Suites on the e80c134db tree: cloudedini, cloudedsliced, slicequeue green; recloud, recloudtrigger, lostsim: see the agent report.
Also open: the queue lint P line (estimate drift, 85 vs 17 min) and the dry-run WARN (a forbid on
`recloud tolerated ... ponds-liquid` matches no format in the build).
