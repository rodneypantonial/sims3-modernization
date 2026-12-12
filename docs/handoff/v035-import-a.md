# v0.3.5 import lane A (branch import/v035-a, base master 58bc891e3)

Written 2026-12-12. No game run, offline only.

## Done (one commit per PR)
- #1024 pet idle re-arm, #1017 basementgreet (net after f57e24d2b, sweep already in master), #895 turnrealwalk,
  #1028 npcloopexit / posturecastguard / npcstallendlog, #1019 windowreachmemo, #1025 dish part only (shared memo + ReachMemoDish, no puddle).
## Left
- #1034, #1037, #1046, #1030 (fridgeskip part only), #1047, #1052; then regenerate docs/index-by-area.md (`node tools/docs-find.ts --write-index`),
  build (EA asi + ts3fixes against game-copy/assemblies-ea169), selftests, mutants, rule review, release-defaults commit, results file.
## Method
- Public history differs: apply `git diff <PR merge base> <PR head>` with `git apply --3way`, then re-add list-file lines by anchor.
  Beware: git apply here flips CRLF/LF on CRLF files (Fixes.cs is CRLF); check `git diff --cached --numstat` for whole-file diffs.
- Public PR heads are fetched as refs/pr/<n> in this repo (fetch origin pull/<n>/head).
