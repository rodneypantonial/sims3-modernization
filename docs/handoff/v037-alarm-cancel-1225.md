# v037-alarm-cancel-1225 handoff (2026-12-25)

Branch `bugfix/v037-alarm-cancel-1225` from 979e535137. Port of 70e1a21ae, 9101628fe, d2b29b93c (docs/512 §6).

- Done: sets `v037alarm-1225-steam167` / `-ea169` in builds.json (packages in the main checkout's game-copy), queue
  `v037-alarm-cancel-ea-1225` (dry-run OK), release notes, CHANGELOG, PLAN, docs.
- PASS: ageupabort, ageupswap, hookbodies, waitinglocals; check-live-map (in build-fixes).
- householdexempt is not in the v0.3.7 tree; the copy from dev/master does not compile here (CloudedHomesCore.cs,
  CloudedHouseholdCore.cs missing). Untracked copy of it left in C:\ts3wt\_selftest-logs.
- Not done: independent review, gate, selftest-all, any game run, merge into merge/v037-final-1224, repin of
  `v037-savematrix-1225` and `townmatch-1223` (both still on v037-1226).

## Test-code port (2026-12-25, part 1; stopped at the context cap)

- Done: `AgeUpLeftoverCheck.cs` (`Fixes.AgeUpLeftoverCheck`: due, after, keep) and `AgeUpCheckCore.cs`, ageupabort
  selftest PASS, one Steam-layout package compile (`--tag v037alarm2-1225`, exit 0, not registered).
- Docs: release notes point at set `v037alarm-1225` (native stays v037-1226); docs/1024 and 512 state the approval.
- Repin also needed: `v037-savematrix-1225` and `townmatch-1223` (both still on v037-1226).
- Left: (1) `repro.ts` keepTo/keepFrom from 5a3fa4daf (`git apply --3way` conflicts in repro.ts; apply by hand;
  walk-target.ts applies cleanly). (2) repros from bugfix/ageup-abort-outfits-1224: `ageup-leftover`,
  `ageup-leftover-save`, `ageup-abort-save`, `ageup-abort-reload`, `ageup-outfits-save`, `ageup-outfits-reload`;
  change the path of every due/after/keep step to `Ts3Fixes.Fixes.AgeUpLeftoverCheck`.
  (3) New check for "a next aging alarm exists": only true after the next daily pass (00:06), Sim old enough, aging on;
  accept alarm armed with time left or one further stage, HOLLOW if no pass ran; read it again after save and reload.
  (4) Register `v037alarm2-1225` rows for both editions, repin the EA queue, add the jobs with new save names
  (suffix `-v037`), dry-run. (5) preconditions CSV only if a new agent command is added (none so far).
  (6) Run ageupswap, hookbodies, waitinglocals selftests again (not rerun after this part).

## State after the second port session (2026-12-25, stopped at the context cap)

- Done: set `v037alarm2-1225` (Steam, EA) registered, release notes point at it; repro.ts keepTo/keepFrom; repros
  `ageup-leftover`, `-leftover-save`, `-abort-save`, `-abort-reload`, `-outfits-save`, `-outfits-reload` (not run);
  EA queue `v037-alarm-cancel-ea-1225` repinned with 7 more jobs incl. the save matrix; repro-loop.ts allows
  `delta` in until.all (the repro runner already reads it). ageupabort, ageupswap, hookbodies, waitinglocals PASS.
- Cancel reached by: ageup-leftover, ageup-leftover-save, ageup-abort-reload, ageup-outfits-reload. The reload jobs
  assert `ageupabort_alarm_cancelled` (HOLLOW); the control's next birthday after its cancel shows EA's day pass
  armed a new alarm after a reload. No check saves and reloads after a cancel and reads the alarm again.
- BLOCKER: queue dry-run exits 2. The `keep state` waits of the two reload repros use `until.progress`, which this
  tree's repro.ts does not read. Fix: port progressSignal / progressStuck / progressBad (and the import) from
  `bugfix/ageup-abort-outfits-1224` repro.ts and its helper, then dry-run again. Do not just delete the key
  (the wait-progress gate then fails).
- Left: the blocker; step 5 repin `v037-savematrix-1225`, `townmatch-1223`, smoke jobs of `v037-ea-1224`
  (`node tools/harness/repin.ts v037alarm2-1225-steam167 --queues <q>`; check no running chain first); step 6
  docs/51 entry on the re-arm inference, PLAN/docs/512 rows.

## Third session (2026-12-25)

- Done: `until.progress` port (commit 7e97fabb2), EA queue dry run exit 0; repins of `v037-ea-1224` (exit 0), `v037-savematrix-1225`, `townmatch-1223` (exit 2 before and after: Steam v037-1226 asi/ini absent in game-copy, rewind-spike.exe not built); docs/51 §880, PLAN, docs/512 rows.
- Refs check `ForceWitchWandsHandlers.cs:151`: file identical at 6fbfa17e17 (test agent only, not shipped fixes). The line reads the `Singleton` field of `JellyBeanBush.EatJellyBeanAutonomously`; edition not determined.
- Open: save-after-cancel alarm read (needs a mods/ change, ledger §880); independent review from 6fbfa17e17.
