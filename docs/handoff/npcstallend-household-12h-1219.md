# Handoff: npcstallend, household 12 h (2026-12-19)

Branch `bugfix/npcstallend-household-12h-1219` from `fold/rc1219c-1219`. Rule and log format: docs/1024 §3. Claim posted on PR #3.

## Packages to pin (built from 5d672d420, compiled, not run in game)

| Edition | Name in builds.json | sha256 |
|---|---|---|
| Steam 1.67 | `ts3fixes.package.npcstall12h-1219-steam167` | `8e6615c77a17242a8c8e7c5da4ffb92052a70e9726174229edf4563e6dd3a860` |
| EA 1.69 | `ts3fixes.package.npcstall12h-1219-ea169` | `687b1497da02847992c53423db0de19671404e97b00317b81e5ae4397e06869a` |

Files: `C:\ts3wt\npcstallend-12h-1219\build\<name>` (not in git).

## For the repro and queue

- Ordered = priority level UserDirected or above, or EA's UserDirected flag. The Autonomous flag no longer counts. A repro must push
  the order the way the pie menu does (level UserDirected, better with the flag); a script push at Autonomous level is ended after 12 h.
- Log: `priority <level>[ autonomous][ userflag]`. Ordered past 12 h: `kept (ordered)` and counter 4101. Ended: counter 4100.

## Done

1. Order check in the decompiled code: docs/1024 §3, docs/51 I-1024-1 (verified) and I-1024-2 (open). The first version of the rule was
   wrong for autonomous PlayCatch and partners of autonomous socials; fixed in 5d672d420.
2. Packages, registry, changelog, PLAN.

## Open

1. `node tools/selftest-all.ts`, 0 FAIL: started 2026-12-19, log `C:\ts3wt\npcstall12h-selftest.log` (last line `EXIT n`). Result not read yet.
2. EA correctness queue pinned to the EA set plus the package above. Jobs: household autonomous painting past 3 sim-h, no cut; ordered
   activity past 12 sim-h, no cut, 4101 counts; forced household stall ends after 12; NPC stall ends after 3. Then audit, preflight, dry run.
3. PR #3 result comment asking the next fold to take it after the EA pass.
