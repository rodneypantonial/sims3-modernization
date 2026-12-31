# Merge 50a797763 (bugfix/buff-carry-fix2-1223) into feature/pagein-native-1231: ABORTED, not done

Stopped by the context budget guard. `git merge --abort` run; no merge content is kept. Ticket: `probe-out/propagate/pagein-maxreq-1231-ea-50a797763.md`.

## Steps
1. `git merge --no-edit 50a7977630985a021b82a3ffae24a1d4e600d93b`, then `node tools/agent-merge.cjs` (resolves PatchHandlers.cs, registry.md, parts of PLAN.md and docs/51).
2. Still conflicted: PLAN.md, docs/{405,51,ai-usage,index}, docs/data/change-ledger/2026-12.jsonl, ts3fixes CloudedRecloud, DesimSave, DirectSave, FarBuff, FarSimRebuild, FarTake, Fixes, RecloudCore, UnloadDesim, repros.json, save-matrix.ts, selftest-all.ts, selftest-clock-trap.mjs, selftest/farsimbuffs/run.ts.
3. `git checkout --conflict=diff3 -- <files>` shows the base.

## Code resolutions worked out (not compiled)
- Fixes.cs: whole-file conflict (line endings). Take ours (`git cat-file blob :2`), add theirs' only 5 lines: the `[9664-9667]` comment before `[6036-6038]`, and cases desimbuffrefuse, reinstouter, desimbuffcarry, desimstatecarry before `case "farsimbuffs"`.
- CloudedRecloud.cs: RcLot = ours (`RhIds`) plus theirs `public int SeasonOut = -1;`. RcRouteClear: keep ours, add `if (EtSimGone(x.S)) continue;` after the `cross` line.
- DesimSave.cs: keep ours; add `if (names.Length == 0 || travel || sCnGo) RiStateSettle();` before the matching `HeldSaveEnd()` line.
- DirectSave.cs: ours `special` line plus `|| RiHolds(id)`.
- FarSimRebuild.cs: `s = RiMake(d, at); OppResume(d, s);`.
- FarTake.cs: ours lines (teen test, `UhPlaced`), with `Sim s = RiMake(d, lot.EntryPoint());`.
- UnloadDesim.cs: UdRsInstantiate = ours with both `d.Instantiate(...)` calls replaced by `RiMake(d, ...)`. Tick: keep `DsBedsTick` line and add `RiStateTick();`. UdReset: ours plus `RiReset();` after `FcReset();`.
- RecloudCore.cs: two independent additions, keep both blocks.
- FarBuff.cs: keep theirs `FbTake(s, -1)` / `FbTake(s, held)` next to ours `FbRead(s, plainOnly)`; give FbRead a third arg `held` (FbTake(s,-1) and FbTake(s) call `FbRead(s, false, -1)`; `FbRead(s, true)` callers pass -1; CloudedVisitorCheck.cs:159 too). Loop: ours endless filter, then theirs `held >= 0 && !ReinstStateCore.Carry(...)` line. Note ours drops non-carried endless buffs while theirs carries an endless state (ReinstState.cs line 70 builds its own `Endless = true` record). FbBack: `bool endless = r.Endless || r.B.mTimeoutCount == -1f; float left = endless ? r.Left : FB.LeftAtBack(...)`, keep ours `if (!endless)` write (check that theirs' endless record, Left=-1, then needs no write; after ReinstState.cs:481 sets Endless=false it must write 1f, so test `r.Endless` alone there is wrong if mTimeoutCount is still -1: verify).

## Open
- agent-merge reported counter collisions in ts3fixes: slots 9680-9687 vs 9684-9689, and 9684-9689 vs 9688-9690. Must be renumbered or explained before the merge is committed.
- Docs, repros.json (merge driver refused keyed merge: ours not in writer's format), save-matrix.ts (7 hunks) and the other tools files not looked at.
