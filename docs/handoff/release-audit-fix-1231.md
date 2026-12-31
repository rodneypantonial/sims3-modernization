# Handoff: chain-audit part 2 test fixes (2026-12-31)

Source list: lane note chain-audit-part2-1231. Branch bugfix/release-audit-fix-1231.

Done: 37 (29c469fdbd), 39 + 40 (6ea1900f93). 41: no change needed; `recloud rh-keep` is printed by RkBegin
(CloudedRabbitHoleLive.cs ~370), called at CloudedRecloud.cs:1782, before the hold at :1908, and step 20 (rhids n>=1) needs it.

Open:
- 33-35 (resortstaff-keep-ip, release-resortstaff-ea.json note), 42 (homes-at-load China / France / su-ea logRequire and China note): not started, not verified.
- rhcloud-inside-day-sv-1231 steps 17 and 25 have the fault of item 37 (until resends recloud-rhnpc; a second re-cloud begins or it times out).
  Fix as in 37 (poll recloud-poll, `^recloud: running recloud:0x`, retryOn `^recloud: (?!running)`). Do not accept `recloud out` in the
  wait: at step 25 a refused begin would leave the first job's `recloud out` answer and pass on stale data.
- test-audit.ts on the touched queues (rabbithole-cloud-1231-ea, rabbithole-resort-1231-ea): not run.
