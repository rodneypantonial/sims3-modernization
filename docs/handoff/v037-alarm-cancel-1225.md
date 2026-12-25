# v037-alarm-cancel-1225 handoff (2026-12-25)

Branch `bugfix/v037-alarm-cancel-1225` from 979e535137. Port of 70e1a21ae, 9101628fe, d2b29b93c (docs/512 §6).

- Done: sets `v037alarm-1225-steam167` / `-ea169` in builds.json (packages in the main checkout's game-copy), queue
  `v037-alarm-cancel-ea-1225` (dry-run OK), release notes, CHANGELOG, PLAN, docs.
- PASS: ageupabort, ageupswap, hookbodies, waitinglocals; check-live-map (in build-fixes).
- householdexempt is not in the v0.3.7 tree; the copy from dev/master does not compile here (CloudedHomesCore.cs,
  CloudedHouseholdCore.cs missing). Untracked copy of it left in C:\ts3wt\_selftest-logs.
- Not done: independent review, gate, selftest-all, any game run, merge into merge/v037-final-1224, repin of
  `v037-savematrix-1225` and `townmatch-1223` (both still on v037-1226).
