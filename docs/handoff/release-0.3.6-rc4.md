# v0.3.6 rc4 (2026-12-19, merge/v036rc4-1219, local only)

Base release/0.3.6 @2d16664a81 (rc3). Folded: import/dalexlol-1178-1219 (PR #1178, buffgridtick/buffgridreuse default OFF), bugfix/npcstall-venue-lot-1219, bugfix/npcstall-venue-visit-1219 (harness repros only; PLAN.md conflict kept both lines), rc3 queue result md. Not folded: bugfix/rerun4-hollow-pickers-1219 (test-only, later), bugfix/moveflagkeep-stuck-1219 (STATUS: goes into v0.3.6 only after its game test passes; not run yet; findings (c) and (d), f255df74c cherry-pick and the agent-command rebuild stay with that fold).
Native code unchanged vs rc3 (only the version tag 0.36.372-v036rc4); agent package identical to rc3 (54027983eae7).

Sets v036rc4-steam167 and v036rc4-ea169 (lineage release-v036, registered --no-repin), flat in main game-copy.
Queues: tools/harness/queues/v036-steam-v036rc4-1219.json (smoke + npcstall-venue with fixed repro), v036-ea-v036rc4-1219.json (smoke). Both read back buffgridtick/buffgridreuse OFF (logForbid + regexCases); to flip ON later change logForbid to logRequire in these two files, kBuffGridTick/kBuffGridReuse in Instantiator.cs and build-fixes.ts TUNING_XML, and the CHANGELOG v0.3.6 entry.

## State at stop (coordinator changed inputs mid-run)
- Incremental selftest (selftest-v036rc4.log in this worktree, 09:45-09:57 UTC, BelowNormal): 162 PASS, 3 FAIL, 1 RETRY(test-audit 60 s timeout). FAILs: (1) tools/selftest/hookbodies: BuffGridTickHook.ChangedHook body differs from v0.3.5 and the released body is not kept (PR 1178 change; needs ChangedHook_v035 kept body, or the buffgrid-on-1219 rework); (2) tools/publish-public.ts --self-check: public-strip rule "Repro GIF windows" matches tools/harness/profile-world.ts (from the npcstall lot branch); (3) tools/release/pre-gate.ts --self-check P7: "kGoHomeShortcut: command not found" (probably environment, unchecked). Gate-check NOT run (inputs still moving).
- Still to fold, per coordinator: npcstall-venue-visit tip 2a26841839 (+ maybe one stamp commit) replacing defe0c3067; bugfix/buffgrid-on-1219 (tip e496799f8e; switches stay OFF until confirmed; no final packages until then); bugfix/rerun4-hollow-pickers-1219 5da237906d (its queue/agent pins are rc3); moveflagkeep.
- Any new ts3fixes source means rebuilding ts3fixes (~20 s) and re-registering; asi/agent bytes stay.
