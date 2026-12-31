# release-audit-fix-1231, second fix agent: handoff

Done in 3ad5cd5633: audit items 17, 18, 19.

Open:
- 20 homes-at-load SV. The job already requires `why=play flow rc=0`, but venues are born with the switch off too
  (kCloudedVenues on), so that page-in does not prove the feature. Lead, not verified: the first-mark line
  `cloudedborn: rules lot=0x... vacant=1` (CloudedSpecial.cs:212-236, CloudedCore.cs:1120; VacantRow at
  CloudedBorn.cs:798). With the switch off and the household unknown, MarkHomeGate (CloudedCore.cs:356) marks no
  residential lot. Check VacantRow and kHitWords, then require it in the SV job with good and bad regexCases.
- 21 rhcloud cityhall-on and inside-day: not started.
- Houseboat wait (HbSailCheck status oneFlip, repros.json near line 540302; CloudedHbSail.cs 170-250): not started.
- test-audit.ts --at on farwake-1231-ea.json and homewake-force-1231-ea169.json if not run below.

## Third pass: items 20, 21, houseboat wait (done)
- Houseboat: `clouded-hbsail` trip wait had no `until.all` (repro.ts would throw in untilAll); added, with a oneFlip reason as in `clouded-j4-ip-water`. The trip starts inside the sail step, so the wait sees one flip. No source limit bounds a live trip (`kSeenWaitCapMinutes` is for save and helm waits only): maxS 900 kept.
- 20: homes-at-load SV job requires `cloudedborn: rules lot=... vacant=1` (with the switch off and household unknown, no residential lot is marked). China and France jobs not changed.
- 21: the recloud-auto off switch is a static, reload keeps it off; both rabbit hole jobs end with `recloud-auto:on`.
