# Handoff: stereo keep port to the clouding release line (stereo-keep-1229)

Port done (`kCloudedStereoState`, default ON, docs/405 section 36). Harness ops ported (91e4f6398). EA queue written: `tools/harness/queues/stereo-keep-1229-ea.json` (smoke, fix ON, control fix OFF, due case; about 35-45 min). `--dry-run` green. Not folded, not gated, not run.

Build: `ts3fixes.package.stereo-keep-1229-ea169` (builds.json, lineage clouding-release). Asi, ini and agent are the clouding-final-1229 release pins.

The queue reads on, sound ref, `Sound.IsPlaying()` for one community stereo. Not read: station, broadcaster, a Sim reacting; no home stereo job (the fix does not touch home stereos). Only the game run can prove the music is audible and that the control arm shows the fault.

`CloudedStereo.cs` is not ported (conflicts with this fix).

## Open
- Suites recloud, recloudtrigger, saveguard, householdexempt after the ops port: logs `C:\ts3wt\stereo-keep-1229-<suite>.log`.
- `test-audit.ts` suggests `fold-queue.ts` (saves about 16 min); not applied, each arm keeps its own job.
