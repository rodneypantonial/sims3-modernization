# v0.3.6 final candidate handoff (12-21, merger stopped at context limit)

Branch merge/v036-candidate-1220 (worktree .claude/worktrees/merge-v036-candidate-1220), local only, NOT pushed.

Done (committed):
- snap-out household switches OFF (Instantiator.cs 822/888/891, build-fixes.ts 1528/1561/1564); walls branch not folded.
- hh-regressions-1221 cherry-picked WITHOUT 13a674eca6 (objfailmemo): Rodney has not decided on it.
- registry row (BoatRoamCap [1395]), docs/1024 section, PLAN.md row.
- Built from this tree: ts3fixes (build-fixes --tag v036final-1221), agent, native/out-final (Steam asi, ini), native/out-ea169 (EA asi /DTS3A_TABLE, ea-ini rc). Staged in game-copy as *.v036final-1221-steam167 / -ea169.
- builds.json rows for both sets (8 rows, lineage release-v036). `builds.ts register` was started for steam167 and was still running (repin dry-runs) at handoff: check `git status`, rerun `node tools/builds.ts register v036final-1221-steam167 --lineage release-v036` then ea169 if no repin happened.
- release notes v0.3.6.md has the new sha256 values.

EA ini list decision: tools/ea-ini.ts without ALLOW/ALLOW_ON gives a byte-identical ts3native-ea169-rc.ini (and -test.ini) to the run with the v0.3.5 lists. Only the minimal ini differs. The release uses the rc ini, so no list needs a guess. EA ts3fixes = Steam package bytes (as rc5d); no game-copy/assemblies-ea169 exists.

NOT done: full selftest-all (--full), selftest-trace --stale, mutants per changed core file (ShowStageRelease, BoatRoamCap/Core, OutfitWait/Core, CelebrityFans/Core), rule review, gate-check, `builds.ts check` of the 8 files, repin of rc5d queues (v036-steam-v036rc5d-general-1220.json lives in worktree rc5d-steam-general-1220, 6 jobs; copy into this worktree and pin to v036final-1221-steam167 with version read-backs), final EA queue, chain script/arming, push to dev.
