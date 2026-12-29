# Handoff: stereo keep port to the clouding release line (stereo-keep-1229)

Port done (`kCloudedStereoState`, default ON, docs/405 section 36). Harness ops ported (91e4f6398). EA queue written: `tools/harness/queues/stereo-keep-1229-ea.json` (smoke, fix ON, control fix OFF, due case; about 35-45 min). `--dry-run` green. Not folded, not gated, not run.

Build: `ts3fixes.package.stereo-keep-1229-ea169` (builds.json, lineage clouding-release). Asi, ini and agent are the clouding-final-1229 release pins.

The queue reads on, sound ref, `Sound.IsPlaying()` for one community stereo. Not read: station, broadcaster, a Sim reacting; no home stereo job (the fix does not touch home stereos). Only the game run can prove the music is audible and that the control arm shows the fault.

`CloudedStereo.cs` is not ported (conflicts with this fix).

## Open
- Suites recloud, recloudtrigger, saveguard, householdexempt: all rc=0 after the ops port. Full `selftest-all` not run.
- `test-audit.ts` suggests `fold-queue.ts` (saves about 16 min); not applied, each arm keeps its own job.

## stereo-smoke FAIL in chain118-stereo, fixed in the test (2026-12-29)
- Verdict: hollow repro (verified from the results row). `cloudedborn: REFUSED native born not live`; native log `SKIP clouded: ... Born=0`.
- Cause 1 (verified): the queue jobs did not set `Clouded.Born` (iniBase has `Born=0`).
- Cause 2 (read from the steps, not run): `recloud-stereo-smoke-ip` stopped in game 1, which has no born lots. It is now the first 16 steps of `recloud-stereo-kept-ip`.
- Product not judged: the stereo code never ran. stereo-kept, stereo-kept-off and stereo-due were skipped (stopQueueOnFail).
- Next: run `tools/harness/queues/stereo-keep-rerun1-1229-ea.json` (dry run exit 0, not started). No rebuild needed. `selftest-all` not run (chain119 was measuring).
