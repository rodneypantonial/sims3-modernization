# Handoff: release evidence gate (2026-12-20)

Built: `tools/release/evidence.ts` (--list, --check, --write-notes, --collect, --self-test), data in `docs/data/release-evidence/`, publish-public.ts release refusal (--yes), docs/RELEASE.md "Test evidence", ts3-release-wrapup skill.

## Open
- `v0.3.6-contributor.json` comes from branch docs/release-evidence-data-1220 (not on this branch yet; --check fails clearly without it).
- `v0.3.6-ours.json` is a collect of known queue names; the rc4b release queue name was not found (probe-out reads are blocked). Re-run `--collect` with the right names (`name=<tested build sha>` fills the stale check; without a sha the build is "unknown", shown not blocking).
- Verdict names are families ("fireclip"), switches are exact ids (kFireClipHh): map by hand in `<tag>-ours-map.json`; otherwise our PASS rows prove nothing for a switch.
- Unmapped-commit check is noisy (~2900 commits for v0.3.5..c3b4b3e957: code edited without naming a switch). Rodney decides how to bulk-ignore (`ignorePatterns`).
- Open proofs in `v0.3.6-open-proofs.json`: fire-save-half, privacyshoo-ea-rerun (rerun4 queue v036-ea-privacyshoo-rerun4-1220) stay open; savematrix-armwait-1220b recorded done from PR #3 comment 7884756750 (no build sha stated).
- `ranges.json` pins rel c3b4b3e957: move it when rc folds.
- acceptances.json is empty on purpose.

## Session 2 (2026-12-20), stopped at the context cap: items 1-3 are designed, NOT implemented
Verified: tag v0.3.5 is not an ancestor of c3b4b3e957. Real base = b817d1aa21 (ranges.json "base" and "baseReason"). evidence.ts does not read "base" yet: gather() must use it for the net diff and for `git log base..rel` (author and PR lookup).
Design to build in evidence.ts:
- Net diff `git diff -w -U0 base rel -- tools/setup/build-fixes.ts native/ts3native mods/ts3fixes/src ':(exclude)native/ts3native/out*'`. Drop and count (by lines): test files (`*-test.h`, `*-test.cpp`, `selftest*`, `*.cmd`), comment-only lines, whitespace.
- Attribute each hunk to switches by identifier tokens in the changed code and the hunk header function (exact norm match; containment only for names of 8+ chars). Fallback: file-level when the file at rel references at most 3 switches (marked "file-level"). Hunks that only hit switches shipping OFF at rel: dropped and counted. Hunks hitting ON switches make that switch an item (PR #1178: BuffGridTick.cs and BuffGridReuse.cs, default True at both ends). Unattributed hunks: report grouped by file. Then delete the pr1178 entry from manual-items.json and add a self-test (synthetic diff, plus a live check when the refs exist).
- Stale = a hunk attributed to the switch in the net diff from the evidence build commit (builds.json `commit` of the job's fixesPackage/asi pin) to rel.
- New status "ran-on" (ours PASS on a release-defaults pin where builds.json `tuning` has the switch True, effect not asserted), ranked after decision-step, never passing.
- v0.3.6-ours-map.json per job (`queue/job` -> asserts[], ranOn[], why), derived from the queue job `run.repro`, logRequire, fixesRequire, nativeRequire. Empty so far.
- Queue definitions are in git, not in this worktree: c3b4b3e957 and bugfix/privacyshoo-rc5d-pin-1220 hold 32 v036/rc5 queue files; rc1-rc3 (v036-steam-rc1-0306, v036-steam-v036rc2-0306, v036-ea-*-0306) sit in other worktrees. verdict.ts finds definitions and results across worktrees itself. A directory listing of the results folder was refused by the log-guard hook; no workaround tried.
Coordinator facts to apply: rc4b rerun = v036-steam-v036rc4b-rerun1-1220, pin v036rc4b-steam167 (asi commit 06be150f13, branch merge/v036rc4-1219); verdict gives VOID because two worktrees hold same-date results, try verdict.ts from each checkout, leave VOID if refused. v036-fireclip-rounds-1220 ran on v036rc5d-steam167 (asi commit 0e0ae8587e). Contributor join: lowercase, drop leading k, household -> hh; a household twin with no entry of its own shows "covered by base entry only", not tested.

## Session 3 (2026-12-20): items 1-6 built in tools/release/evidence.ts (self-test ok)
- Base from ranges.json (`base`); net diff `base..rel` attributed to switches (`classify`), off-only hunks dropped and counted, unattributed hunks listed by file; pr1178 manual entry removed (caught by the self-test + live diff).
- Stale = hunks of the fix changed between the evidence build commit and rel (`changedSince`); non-sha build = "build unknown".
- Status `ran-on`; `applyMap` reads `<tag>-ours-map.json` (array of {queue, job, switches, level, buildSha, source, note}); household twin without own entry = "covered by base entry only".
- v0.3.6 trial (contributor data from docs/release-evidence-data-1220, ours-map absent): 513 fixes: 1 ours, 30 contributor in game, 86 decision-step, 0 ran-on, 1 offline, 395 none; 81 twins base-only; 136 unattributed hunks in 54 files (top: PetFixCore, SocialRelCore, UnseenFallback, MoveHangCore, LtwFixCore).
- Not done: ours-map file itself (other branch), mapping verdict rows to switches, tuning from builds.json, per-switch bulk ignore for unattributed groups, 395 "none" list review (many may be containment over-attribution; check ON-hit noise).
