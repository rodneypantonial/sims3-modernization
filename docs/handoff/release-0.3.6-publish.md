# v0.3.6 publish checklist (morning 2026-12-20)

Prepared on `release-notes/v0.3.6-1220` from rc4 d928468ec0. Nothing is public. Times are estimates. RC = the final sha on release/0.3.6.

## Decide first (Rodney)
1. Save issue: A (ship, fix in 0.3.7; keep the OPTION A block in CHANGELOG, remove its two comment lines) or B (fix first; new build, new gates; delete the block).
2. `kHeckleFailScaleHh` is ON. The import note of PR #1103 says it raises deaths of household magicians on a failed Box of Danger from about 3% to 13%, and leaves the call to Rodney. No approval found. OFF means a new package and new game runs.
3. `kVaccinationFill` is ON although its import turned it off (it runs a retyped copy of an EA method, which v0.3.5 took out). Same cost to change.
4. Many imports were OFF "until a behaviour repro runs" and went ON in the defaults pass f133b5c5fa. CHANGELOG "Tested" says so. OK as is?

## Steps
| # | Step | Who | Time | OK? |
|---|---|---|---|---|
| 1 | Steam result: `node tools/harness/verdict.ts tools/harness/queues/v036-steam-v036rc4b-1219.json` | agent | 5 min after the run | no |
| 2 | EA queue: fix check below, then Lenovo runs `node tools/harness/queue.ts tools/harness/queues/v036-ea-v036rc4b-1219.json` | Lenovo | ~45 min | no |
| 3 | Fill every `TO-FILL`: `grep -n TO-FILL CHANGELOG.md README.md`; write docs/release-notes/v0.3.6.md (files, hashes, tests) | agent | 10 min | no |
| 4 | After the rc4 queue ends: `git switch release/0.3.6 && git merge --no-ff merge/v036rc4-1219 && git merge --no-ff release-notes/v0.3.6-1220`, push to dev | agent | 5 min | yes |
| 5 | `node tools/harness/gate-check.ts` at RC, normal shell and PowerShell with System32 first on PATH | agent | 15-30 min | no |
| 6 | `node tools/release/pre-gate.ts --ref <RC> --tag v0.3.6 --prev-ini <v0.3.5 ini> --prev-package <v0.3.5 package> --package <main>/game-copy/ts3fixes.package.v036rc4b-steam167 --json pre-gate.json` | agent | 10 min | no |
| 7 | Dry run (command below, without `--yes`); read the list of public files | agent | 10 min | no |
| 8 | Read CHANGELOG v0.3.6, name the RC sha | Rodney | 10 min | **yes, explicit** |
| 9 | Same command with `--yes`: public PR, merge, tag v0.3.6, CI, GitHub release | agent | ~12 min | covered by 8 |
| 10 | Build and attach the EA zip (below); download all assets and compare hashes | agent | 10 min | covered by 8 |
| 11 | `node tools/builds.ts add <dir>/ts3native.asi --name ts3native.asi.rel036 --commit <tag commit> --note "v0.3.6 release asi (published asset ts3native-v0.3.6.zip)"` | agent | 2 min | no |
| 12 | Merge release/0.3.6 into master, push to dev only, after the test chains end | agent | 15 min | yes |
| 13 | Announcement, ModTheSims (release/mts/CHECKLIST.md), answers on the imported PRs | Rodney sends | 15 min | **yes, each text** |

Publish command (token in GH_TOKEN, never printed):
`node tools/publish-public.ts release v0.3.6 --ref <RC> --strip-extra tools/public-strip-preview.json --native-version 0.36.372-v036rc4 --message-file <msg> --ini <main>/game-copy/ts3native.ini.v036rc4b-steam167 --package <main>/game-copy/ts3fixes.package.v036rc4b-steam167`

EA zip: copy the three `*.v036rc4b-ea169` files to an empty folder as ts3native.asi, ts3native.ini, ts3fixes.package, zip as ts3native-ea169-v0.3.6.zip, then `gh release upload v0.3.6 ts3native-ea169-v0.3.6.zip -R rodneypantonial/sims3-modernization`.

## sha256 (docs/data/builds.json, set v036rc4b)
| File | sha256 |
|---|---|
| asi Steam (the public CI build will differ) | 567d7a7e99a3fd5376e7265895dbf33e13a1d4f331e81877cb135c8cf3e6d044 |
| ini Steam | bfc16375a838c97aae55540f9bd4b076d371518878490c22edd3bf6cf9bdfa4e |
| asi EA | 47c2e04eb707b08a5088f6cbb5aa0b6bd7a8d1085b5948348353249a7e1ef41f |
| ini EA | 5f10565f2a7075679f6069456ca3df017b69213cfbb3e707b6fccec722a0e60b |
| ts3fixes.package, both editions | b5b98ab9ed5084a6b2d27902198a2b39ac6b11c1b4c5d1c64886f7ed079383e4 |

## Gaps against docs/RELEASE.md
- rc4's docs/PLAYERS.md lacked 286 ON switches, which would fail the public release job. This branch lists them; the final check is pre-gate P7.
- Gate: the last recorded full gate (71c2f33d7a) failed on 45 mutation records and 10 old queues. The later handoff note records three mutant runs; no green gate is recorded. The PowerShell run is open.
- pre-gate P7 failed its self-check on the first rc4 (`kGoHomeShortcut: command not found`), cause unchecked.
- EA queue: the showerpeeplan regex was reported without the `ts3fixes: ` prefix. The rc4 handoff says rc4b fixed it. Not checked here: check before step 2.
- RELEASE.md asks for the save matrix and a soak. Neither is in the rc4 queues as the handoff lists them. The save test failed on rc3 (decision 1).
- `[Cleanup]` and the household 12-hour release have no Steam game result found; loading a save made while mounting a horse has no test.
- docs/data/retired-modules.json: not checked for modules renamed since v0.3.5.

## Announcement draft (not sent)
> v0.3.6 is out for Steam 1.67 and the EA app. It fixes the moodlet panel that could get stuck in v0.3.5, brings 27 pull requests by Dalexlol with fixes for the game's own bugs (moving house, dating, trips, food, pets, Seasons), and makes many fixes work for your own Sims too. Back up your saves before you update. Known issue: some Sims who were busy when you saved can start over after loading; v0.3.5 has this too, and a fix is planned for v0.3.7. Thanks to Dalexlol and Redemptor.

With option B, drop the known issue sentence.
