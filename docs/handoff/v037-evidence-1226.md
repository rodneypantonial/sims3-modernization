# v0.3.7 release evidence (2026-12-26)

Done: `docs/data/release-evidence/v0.3.7-contributor.json` (186 PRs of the release notes table), built from PR bodies and the author's comments by a pattern script, not read one by one. `build` is null everywhere. Same rule as v0.3.6: a forced off/on repro is `decision-step`, not `in-game`; `--check` therefore wants a recorded acceptance for those (Rodney's decision only).

Missing: `v0.3.7-ours.json`, after the final verdicts. Run in the worktree that holds the results, once the Steam and EA queues are done (queue=build sha; 335c0b9d8f is the product code, check each queue's pin first):

```
node tools/release/evidence.ts --collect v0.3.7 v037-steam-plain-smoke-1225=335c0b9d8f v037-alarm-cancel-steam-1225=335c0b9d8f v037-ea-1224=335c0b9d8f v037-alarm-cancel-ea-1225=335c0b9d8f v037-ageupabort-rerun1-1226=335c0b9d8f
```

EA queues ran on another laptop. A queue with no local results becomes a MISSING row. Put its verdicts in `v0.3.7-lenovo.json`, same shape as `v0.3.6-lenovo.json` (`queue`, `job`, `kind`, `fixes`, `build`, `source` = PR #3 comment id), and leave that queue out of `--collect`.

`--check` with an empty ours file: 291 new fixes (267 decision-step, 24 none), 85 older (2 decision-step, 83 none), 36 unattributed hunks in 16 files.
