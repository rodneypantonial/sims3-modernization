# Handoff: gapa2-timestatue triage (2026-12-20)

Source: queue clouding-gap-a2-rerun2-1219, job gapa2-timestatue, build gapa2-timeportal-1219-ea169 @24563313b.
Logs: C:\ts3wt\gapa2-timeportal-1219\probe-out\queue\clouding-gap-a2-rerun2-1219-2026-12-19-gapa2-timestatue*.

## Verdict: hollow repro + repro timing bug, NOT our bug (no fix code needed in CloudedTimeStatue.cs)

### Step 12 SOFT FAIL (trip 1, mark game): verify races EA's async statue build
- Answer: `cloudedtimestatue: verify statues 5 equal 2 differs 3 held 0 served 0 replayed 0 passes 1 paged 0 refused 0 [type=3 ... shown=0 want=... sculpture=1 proxies=0] [type=5 ...] [type=2 ...]`
- Trip 1 has no born lots (`born list Oasis_Landing.world.txt lots=0 (no list file)`, `pass served=0 born-lots=0`): every statue is vanilla, nothing of ours acted (held/served/replayed/paged 0).
- ts3native.log ~4188-4192: EA's BuildTimeStatues queued 5 `OneShotFunctionTask ... < TimeStatue.BuildStatue < CauseEffectService.BuildOrig < CtsHook.BuildTimeStatues`; only 2 were disposed (`ui tasks 5 -> 4 -> 3`) before the verify (0 s after arrival). 2 equal + 3 differs = 2 done + 3 pending: EA's create still in flight.
- Regex is fine. Repro fix: give step 12 (and the later verify/build reads, steps 27/30/31/35) an `until` polling the same reflect_call until `differs 0` (everyS 5, maxS 120), so a never-finishing build still fails.

### Step 25 HOLLOW (trip 2): statue lot paged in before the arrival pass
- ts3native.log 6104 `clouded: born pagein-native lot=0x5DE50055482D9E50 rc=-21 ... left=25` comes before 6107 `cloudedtimestatue: pass served=0 born-lots=0`; 6635 names the cause `why=venue queue VisitCommunityLotLabLecture` (CloudedVenues.cs:86 InsertInteraction hook; the interaction comes from a third-party mod on the EA laptop, `LynMods.StudentUnionLibrary.VisitCommunityLotLabLecture`, log 1301). Correct page-in (an NPC queued to the lot); the forced condition (statue lot clouded at the pass) never happened.
- sCtsBorn (CloudedTimeStatue.cs:94-107) is computed once per world at its first call, which was the pass, after the page-in: born-lots=0.
- Repro fix still to design (not started): force the statue lot clouded at a pass, e.g. after arrival re-cloud it (CloudedBornCheck `recloud:0x5DE50055482D9E50`, RcHarness, CloudedBorn.cs:2877; check it refuses nothing here) plus a test-only CloudedTimeStatueCheck op that resets sCtsBorn, then `build` (forced pass) and require `pass served=[1-9]`. Test-only op change = ts3fixes package rebuild (EA, TS3_REF_DIR=game-copy/assemblies-ea169).

## Not done
- No repros.json edit, no build, no queue clouding-gap-a2-timestatue-1220.json, no fix-ledger/docs/405 entry, no selftest/gate-check/push/chain/PR #3 post. Next agent: start from the two repro fixes above.
- Worktree C:\ts3wt\gapa2-timestatue-1220 on bugfix/gapa2-timestatue-1220 @834bfa153; game-copy junction NOT created yet.
