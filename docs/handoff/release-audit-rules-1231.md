# release-audit rules (2026-12-31), handoff

Rules done (items 7, 10, 16, 22, 27, 32, busy-resend) in tools/harness/audit/lint-wait.ts and history.ts. Commits
b2a000c021..a72ca9e255 before 8d724f4ef3 do not load lint-wait from item 32 on (duplicate const); do not bisect on them.
Not run: selftest-all, mutants.

## Hits adjudicated (no queue or repro edited)

False alarms, rules fixed: save-nowait 27 (repro.ts `startSave` waits for the disk after every save_game except
`save_as`; the far-j2-all-sv own `until` is redundant); busy-resend 9 (instate, auto:status, askstate, rhout only read);
off-unsaid 7 (livecensus is logs-only); pending-once where a drain wait precedes; estimate-note (same-save median of
unrelated repros; the note's time is now used).

True faults (to apply in repros.json / queues):

| queue | repro / job, step | change |
|---|---|---|
| release-2-famswitch-ea | family-switch-picker-yes-save-sv and family-switch-et-yes-sv, #19 `until` | add `"sameMaxS": 150` |
| proof-j4-clouding-1231-ea | clouded-j4-sv-gates, recloud-kind:spawnseed `until`; proof-j6-1231-ea cloud-j6-aged-sv, both recloud-kind:venue | add `"retryOn": {"path":"","matches":"^recloud: recloud refused lot=0x[0-9A-F]{16}: .*\\(retry\\)","maxS":80}` |
| proof-j4-clouding-1231-ea | job j4-sv-gates logRequire "spawngate check verify-clear ok " (step 17 soft) | move to logReport |
| proof-j4-clouding-1231-ea | jobs j4-ip-water (step 27 soft), j4-tombs-egypt (step 47 soft) logRequire "roundtrip listed ... differs 0 " | move to logReport |
| release-5-misc-ea, reload-world-1229-ea | trip-wait-stuck-1228, bp-reload-world-1229: `status` step before pause (inferred race: page-in checks may still be queued) | add `"until"` on status, `"matches": "status left 0 .* checks 0 "`, everyS 5, maxS 300, sameMaxS 150 |

Unjudged: require-stricter 2 (release-matrix-alarmcarry-ea captured=[1-9], trip-wait-stuck tries=[1-9]), older-lines 1
(trip-wait-stuck-1228 value_check stuck/read/filled/refill), 1 new V wait-progress from later commits (rerun the audit).
