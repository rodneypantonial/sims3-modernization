# Release evidence data v0.3.6 (2026-12-20)

Data: docs/data/release-evidence/v0.3.6-contributor.json. Branch docs/release-evidence-data-1220.

## How PRs were chosen and fetched
- `gh pr view N -R rodneypantonial/sims3-modernization --json body,comments` (bodies and comments).
- First pass: 56 PRs by keyword excerpts. This pass re-read in full: 1003, 1004, 1013, 1019, 1025, 1026, 1039, 1040, 1046, 1115, 1116.
- v0.3.5..c3b4b3e957 has 7634 commits; v0.3.5 is not an ancestor of the candidate (merge-base 358a092b3b), so the range includes old contributor imports (#148 to #332) and cannot decide membership alone. The switch list `node tools/release/evidence.ts --list v0.3.5 c3b4b3e957` is the better join.
- #1026 is closed but imported and shipped in v0.3.4 (maintainer comment): kept with that note. #992, #1048: NOT added, text not read. #1174 content is covered by the #1178 entries. "Fix #901..#934, #941..#957, #979" commits are our review fixes on 12-04..12-06 PRs; membership in this release not established, not added.

## Statuses
in-game = bug seen in a normal run or a built-up real situation; decision-step = forced probe called only the decision; offline = selftest only; none = PR says not proven; n/a-result = forced test could not build the case; unclear = not read or not stated.
- #1013 reclassified: wish fixes with repros are decision-step (checks on EA data and simulated events); soaks show hooks load, not that fixes fired. Six are offline; wishlifetimeload none.
- #1115/#1116: early comment says behaviour repros NOT run (12-14); later forced probe forced-1214 gave PASS off/on. So decision-step.
- #1019 windowreachmemo decision-step (forced loop; no real spread alarm); #1025 reachmemodish unclear (memo key changed after the proof), puddle none; #1046 tendclip/tendskip in-game (one forced layout each); #1040 readyowndone in-game (A/B soaks, measured).

## Switch join
List spelling `kFooBar`; hh twins end in `Hh` or `Household`. Join: lowercase, strip leading k, `household` -> `hh`. The list holds only switches changed to ON.
ON with no in-game or decision-step evidence: kBasementGreetHh (offline), kEvilFireLaugh, kBsLtwGuard, kLtwRetest, kBoardingMoveIn, kAutoMoveLotPick, kPrivateLotCarpool, kMausoleumGhostGuard, kStudyBuffBonus (n/a-result); plus the new `unclear` entries.
Listed contributor switches with no entry before: added as `unclear` (PR from commit subject): simbotwatergate, mermaidhydrophobic, hecklefailscale, horsethoughtballoon, dancetargetexit, mournguard, frankentopicbot, ltwcashcount, ltwrecurse, ltwcountnull, ltwcareerhighest, petaginground, overmaxgoal, horsethrowrider, horsemountltr, horsesleepspot, shoostrayroute, litterboxnausea, lazyracing, barcrepes, ingrpickfirst, registeradultonly, putawaydestroy, movesharegiver, zombiegohomehh, movefinishminutes, movefinishnearmeters. About 80 hh twins have no own entry (base entry stands in).

## Our claims
- (a) v036-steam-v036rc4b-1219: smoke FAIL (forbidden-log rule), NPC stall venue HOLLOW. Rerun queue v036-steam-v036rc4b-rerun1-1220 (both jobs; pin v036rc4b-steam167, asi commit 06be150f13, merge/v036rc4-1219). verdict.ts: VOID, two same-date results files (worktrees bugfix-npcstall-venue-arrive-1220, bugfix-v036-rc4-smoke-rule-1220); reading by path refused by the log guard. VERDICT UNKNOWN.
- (b) v036-fireclip-rounds-1220: pin v036rc5d-steam167 (merge/v036rc5d-1220, asi commit 0e0ae8587e; fixes package rc5c + review fixes a3c773b80a). Job 1 PASS.

## Unresolved
Rerun verdict (a); #992, #1048; 15 unclear entries; release-notes Tested wording (the shell dropped four switch names, check docs/release-notes/v0.3.6.md "Not seen working"); rc5d and EA app results still TO-FILL.
