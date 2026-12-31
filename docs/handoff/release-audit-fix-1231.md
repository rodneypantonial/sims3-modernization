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
