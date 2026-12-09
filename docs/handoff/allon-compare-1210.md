# Handoff: bugfix/clouded-allon-compare-1210 (2026-12-10, stopped at the context limit)

Worktree `.claude/worktrees/allon-compare-1210` (game-copy junction made), base dev `merge/clouded-cost-1208r` a05a201fa (staleref f3e97b1b9 already in it). Pushed to dev.

## Done (committed, pushed, selftest cloudedcensus green up to a base FAIL)
- Fix 1, docs/370 §192, ledger §764 reserved + written: `CloudedCore.ReplayTwins` (id + same-spot, 0.05); replay-kept ids in `sCbReplayKept` via `CbKeepLate(.., replay=true)` (3 callers in CloudedSpecial.cs). Exact by ids; plain kept spawns keep the class rule.
- Fix 2, docs/370 §193, ledger §765: `sCbSaveHidden` + `CloudedCore.CarriedHidden` into `CbStateMk(..., carriedHidden)` at the CbFinish page-in. [inferred] which compare read 19/20 (EA log not here); RcReloadSame untouched.

## Not done
- Fix 3 (Egypt +8, TrySpawnWeatherStone tagging, docs/370 §194, ledger §766 reserved): needs the decompile of TrySpawnWeatherStone and its native parts; tag spawns made inside the call during re-cloud-out (CloudedWeatherStone.cs:81 is the nearest hook; WeatherStone.Instance), count exactly those as expected, report the rest as a diff. No blanket class exemption.
- Fix 4 (France, `differs lot=0xB128002A0B0B08A0 objects=64/66 missing TreasureChestKeystonePanelx2`, remade=4): take the page-in compare after the late kept spawns attach (attach signal, no timer; look at CbTreasureKeepChests/CbKeepLate atCheck path in CloudedSpecial.cs, CbFinish order: CbTreasureCheck runs before CbStateMk), fallback pair remade same-class panels through the late-spawn record. Needs its own § (§195, reserve a ledger id).
- Build `ts3fixes.package.clouded-allon-compare-1210` (1208r all-on tuning, feature ON, debug OFF) + builds.json + `node tools/builds.ts check`.
- `node tools/selftest-all.ts` once (no timeout wrapper).
- Queue `clouded-allon-compare-1210` copying the EA China/Egypt roundtrip job pattern for SV/BP, regexCases, dry-run to jobfail 0, feature switches not forbidden.
- fix-ledger.jsonl lines for the commits (not appended yet).

## Base FAILs seen (not mine)
- cloudedcensus run.ts stops at `season replay: Instantiator.cs missing kCloudedSeasonReplay = false` (all-on defaults); later checks in that run do not execute.
- cloudedmasterpush: kCloudedMasterPush / kSpeakerReloadFix must exist default off (4 FAIL), same cause.
- The run.ts §188 wiring check failed on the Steam mirror (`Late, Hidden`); fixed with a regex in fix 1.
