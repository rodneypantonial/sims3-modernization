# release-audit-fix-1231 handoff (stopped at the context limit)

Source audit: lane note trigger-off-audit-1231 (main checkout memory).

Done:
- 9c47cf0e88: audited jobs set ON; bp-reload-world steps and timeoutMin; logRequire on save-own-b and release-matrix-bp-trip-ea;
  clouded-lot-repair-save-mid-sv sameMaxS 170, with asked-ms masked in repro-loop.ts sameStuck (harness change).
- 68148c221c: true reason on epvenue-second-newgame, pair-mismatch, j2 (all four stay OFF), famswitch yes-save and et-yes, resortstaff-keep.

Not done:
- Step 3, epvenue-second-newgame venue rewrite (repro of the same id in tools/harness/repros.json). Refusal reasons: branch
  bugfix/recloud-gap-1231, the code commits around 1ca6edb1bf (that commit's own message does not list them).
  Its offOnPurpose reason names Central Park; recheck it after the rewrite.
- Step 4, audit rules in tools/harness/audit/ (lint-repro.ts holds wait-progress): dead-switch rejects one reason text shared
  by many jobs, and "every re-cloud is forced" with no re-cloud op; wait-progress rejects sameMaxS > 90% of maxS.
  One good and one bad selftest case each. The remaining jobs with the two boilerplate reasons will then need their own reasons.
- Step 5, coverage (home taken out by the trigger, cloudedrecloudroutecross, cloudedrecloudroutesample): not looked at.
  Log prefixes seen in CloudedRecloudTrigger.cs: "recloud-auto: in lot=... home=" (line 60), "recloud-auto: rt-sample released"
  (105), "recloud-auto: rt-sample cost" (119). Not checked that any of them proves the effect.
- Step 6: test-audit.ts over the changed queues. repro-loop.ts --selftest passed before the reason edits; no other selftest run.

Notes:
- resortstaff-smoke: with the trigger on, step 14 fails if the resort goes out by itself (owned-lot exemption not checked).
- masterpush step 21 needs pending 0; it runs while paused, so the trigger cannot take there.
