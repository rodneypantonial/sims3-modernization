# audit-deadswitch-1231 handoff

Done: test-audit rule 481 `dead-switch`; self-checks pass. Not pushed, not gate-checked.
selftest-all (incremental, head bd71f464e7): 695 PASS, 4 FAIL (builds.ts, cloudedpreload, frozenpageout, reprostep; this branch changes none of their inputs, not run on base), 1 UNLISTED left (tools/harness/final-repin-1231.js).
Left: error for a logRequire / logForbid key `^<managed line>` without the `ts3fixes: ` prefix; warning when timeoutMin < sum of the repro's until.maxS + waitS.
