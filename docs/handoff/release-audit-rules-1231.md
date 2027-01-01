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

## Items 44-48 (2026-12-31, no game run)
- 44 applied to three waits (family-switch picker-yes and et-yes #19, rhcloud inside-day #23).
- 45 applied (retryOn and regexCases, one j4 wait and two j6 waits).
- 46 kept the lines required; made hard: j4-sv-gates steps 17 and 23, j4-ip-water 27, special-egypt 47. Cost: a failing
  sv-gates or ip-water step now stops the destroy-gate or houseboat part behind it. Both round-trip steps still allow
  `pending N`, while logRequire needs equal = listed (pending 0); the CloudedBornLeft = 0 wait before them should give that.
- 47 applied to trip-wait-stuck-1228 only. bp-reload-world-1229 step 17 already has mustMatchRetryS 900: no change.
- 48 false alarms, nothing changed. captured=[1-9]: repro step 22 requires global=[1-9], and global <= captured.
  tries=[1-9]: CloudedTravelHold.ThHold counts the attempt before it logs STUCK, so tries >= 1. older-lines: STUCK needs
  game 2's trip; pagein-native left=0 cannot print while >= 20 lots are held; refill's earlier window is closed by the
  atMost 0 check and saveguard-fail; manifest-read is inferred to print only at a save load (no save is loaded before).
- test-audit left: those J hits and `unregistered-pin` on rabbithole-cloud-1231-ea (known).
