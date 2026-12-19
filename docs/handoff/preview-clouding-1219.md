# Public preview/clouding-1219: handoff 2 (2026-12-19, NOT pushed)

Local branch `preview-src/clouding-1219`, worktree = this folder. Rodney approved (12-19 evening) one new public branch `preview/clouding-1219`, without the recloud-slot fix. Not approved: public main, releases, binaries on GitHub, PR merges, comments, messages.

## Done
- Diff 1990709c5c..branch has 0 files under `native/` or `mods/`: the added lanes are test-only.
- `tools/public-strip.json`: duplicate selftest-pure block removed, `selftest-scope-guard` path allowed (as bf1f0b79cb), two rules for docs/370 and docs/51 removed because they match nothing. A one-pass check of both strip lists on a full export then had no other stale rule and 0 files with banned text. The publisher itself was not rerun after the last removal.
- `tools/public-strip-preview.json` is untracked: pass it with `--strip-extra`. It stays private.
- Zip for Rodney to send: `clouding-preview-1219.zip` in the Downloads folder `clouding-preview-1219` (README.txt + `game-copy/` with the four rc1219d-fold-1219-steam167 files, hashes equal to builds.json). No personal paths, e-mails or tokens found in the files. The ini has Rodney's first name 20 times in comments; changing it would break its registered hash. Rodney decides.
- Queue dry runs in a stripped export (no name scrub) with those four files, on our own PC: Egypt v2, Twinbrook, Isla Paradiso, Oasis Landing, ProSports all 0 fail, exit 0. Not checked on the tester's PC (needs the game, worlds, Apex + bridge).
- The tester's own GitHub issue 1084 says Steam 1.67: matches steam167. His issue 1165 (Steam Deck, Wine): clouding never starts, user folder not under Personal; fix proposed in PR 1166. Whether these builds contain that fix: not checked to the end (a search for CommonDocuments in `native` and `mods` found nothing).

## Open, in order
1. Publisher dry run to the end (it includes `selftest-all --ci`, long): `node tools/publish-public.ts sync --branch-only --branch preview/clouding-1219 --ref <sha> --strip-extra tools/public-strip-preview.json --message-file <f>` with GH_TOKEN = personal token. Then a separate privacy scan of the commit in the clone it keeps.
2. Incremental selftest and gate-check on the branch (base merge/rc1219d-prep-1219). Not run.
3. Baseline doc (spec below). Not started. May follow as a normal commit (`--append <tip>`).
4. Push with `--yes`, check head, file count and that public main is still b32674d3fd (it was at this handoff; the preview branch did not exist).
5. Go message: add the branch and doc links.

## Baseline doc spec
One doc in `docs/` plus the index line; scripts over verdict files, queue results and PR #3 comments, no raw game logs; a source for each result; "No record found" where there is none.
1. Tested commit, matching public commit, game versions (Steam 1.67, EA 1.69), Apex + bridge, packages with hashes.
2. Game tests per world/job on "Steam test machine" / "EA test machine": exact build, result, date. PASS, FAIL, HOLLOW, VOID apart and explained; HOLLOW never counts as passed. Older builds marked (Riverview and Sunset Valley on EA are such), with whether a later change touches them or "not checked".
3. Selftest and gate. Notes say 136 PASS, 0 FAIL and gate PASS for 1990709c5c; check `probe-out/selftest/` and `probe-out/gate/bugfix__rc1219d-queues-1219.json` (fullTiming false).
4. Not tested: the offered jobs, worlds without a result, EA 1.69 gaps.
5. Known problems, with recloud-slot and the results its fix makes obsolete.
6. Incremental testing: command for code checks, judgment for game jobs, only affected jobs rerun.
