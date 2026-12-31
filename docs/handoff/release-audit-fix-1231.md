# Handoff: chain-audit part 2 test fixes (2026-12-31)

Source list: lane note chain-audit-part2-1231. Branch bugfix/release-audit-fix-1231.

Done: 37 (29c469fdbd), 39 + 40 (6ea1900f93), 41 (no change needed), inside-day steps 17 and 25 plus a new `recloud-rhstay paged=False` step (c3051a74a5).

inside-day, left (from code, not run):
- Poll race: rhnpc has no test hold, so a job that ends before the first recloud-poll is re-sent. It can then fail a good build, never pass a bad one. Earlier logs show re-cloud stage=done 0.3-1.8 s on other lots (probe-out/china-fix2l-4c30.log).
- Step 21 `asked N started M` still accepts 0 0; the new rhstay step carries the page-in proof.

Open, not edited:
- 42 (homes-at-load China / France / su-ea logRequire `vacant=1`, China note). Read so far: the line is CbRulesLine (CloudedSpecial.cs:212), printed at the born mark (CloudedBorn.cs ~835) only when VacantRow and CbVacantOn (CloudedBorn.cs:705). Travel homes stay loaded, so the line would come from the SV games these jobs start with [inferred]. Check CbVacantOn and a recorded run before adding it. Queue: tools/harness/queues/homes-at-load-1231-ea.json (logRequire near line 500); su-ea is in another queue file.
- City hall `pick_lot` 1000 m lot existence (6ea1900f93): not checked.
- regexCases on the four rhcloud jobs (`status left`, `recloud-auto: on`, three in inside-eject) and the unused `rh-keep` case of cityhall-on: not checked.
- 33-35 and resortstaff-keep: next agent.
- test-audit.ts on rabbithole-cloud-1231-ea and rabbithole-resort-1231-ea: not run.
