# Handoff: family moved onto a clouded home lot (2026-12-27)

Status: WIP. The Move dialog refusal is written and compiles for EA 1.69; it has NO selftest of its own and no game run. Base 955fc05bd.

## Built: Move dialog onto a clouded lot
- `CloudedMoveIn.cs`: `CmiModelHook.ApplyHook` runs before `GameplayMovingModel.Apply`, outside MoveFix's hook. It pages the target lot in
  and waits up to 20 s (20 ms step) behind EA's "Processing" dialog. Lot still out: `OnCanceled`, log line `cloudedborn: move refused lot=`,
  notice with the lot name, and EA's Apply does not run.
- `CloudedBorn.cs` `MovingShowHook` returns false for that model (`CmiShown`). `MovingShowHook_v035` keeps the released body (docs/1021).
- No new switch: without clouded lots both hooks only call EA.
- `OnCanceled` (IL 1621463) only clears and destroys `mTempHousehold`. All six callers of `MovingDialog.Show` discard its result, so a
  refused move acts like a cancelled one there. [verified]
- The page-in can clear while the dialog is open (the native defers need ScriptTick / CbStep). [inferred]
- `ChangeHouseboatSize` can swap the target lot inside EA's Apply, after our wait; the new hull lot is not clouded. [inferred]

## Next step: selftest, then `selftest-all.ts`
Add `tools/selftest/cloudedmovein/run.ts` (list it in `tools/selftest-pure.txt` and in the CSC map of `selftest-all.ts`, as `playpick`).
Compile the shipped `CloudedMoveIn.cs` with stubs for the Sims3 types, `HlBorn`, `HlPage`, `SaveRun` and the logs, and a fake Apply that packs,
pays and moves. Cases: lot in at once, in after some steps, never in (no pack, no pay, temp household dropped, Show false, name in the
notice), world shutting down, no target lot, next move after a refused one. Control: the fake Apply without the hook must fail the
"never in" case. Mutants on the wait, the limit, the refusal and `CmiShown`; source check that the patch sits after `ApplyMoveFix`.
Later: family switch, Edit Town merge and split, Bin.PlaceHousehold, repro queue, package, registry and ledger rows, docs entry.
The lists below are the original analysis; its step 1 and the Apply part of step 2 are done.
Marks: [verified] = read in our source or in the EA 1.69 IL. [inferred] = not checked.
Our files are in `mods/ts3fixes/src/`. IL line numbers are for the local EA 1.69 disassembly of Sims3GameplaySystems and UI.

## Fault: reachable in the code, not seen in a game
1. `CbLotHook.MoveInHook` (CloudedBorn.cs:3426) calls `CbFirst` once, or `HlPageSync` (three tries in the same frame) with
   `kCloudedHomesAtLoad` on (source default false). Neither result stops the move: `MoveInOrig` always runs. [verified]
2. `CbPageIn` can return false for a transient reason: flush settle, nested load, native event, lag. No frame passes before the move. [verified]
3. Later page-ins call native first. Only on -7 (objects stand on the lot) does `CbClearEnsure` decide (CloudedBorn.cs:1321). For the active
   household's lot or the active lot, not half loaded, it logs `household-born lot=` and returns -7 every time. The backoff is 5 s doubling to 5 min. [verified]
4. That EA's mailbox and trash can are what stands there after a move is [inferred]. An empty native list would still let the lot load.
5. Play on a picked family: `PlayPickPageIn` (CloudedPlayPick.cs) ignores the backoff, waits up to 60 s, then plays anyway. [verified]
   A live switch goes through `PlumbBob.ForceSelectActor` / `DoSelectActor`; no page-in hook of ours was found there. [verified by grep of the patch sites only]

## Finding that changes the fix: MoveInHook is too late to refuse
`GameplayMovingModel.Apply` (IL 1620064) runs destructive steps before `Lot.MoveIn` (IL 1620392 and 1620481): it clears and destroys
`mTempHousehold`, can pack the furniture, calls `Household.MoveOut`, sets the family funds, and renames the household. [verified]
Skipping only `MoveInOrig` would leave a family without a home and with changed funds. Refuse at the start of `Apply`.
- `MoveDialog.DialogTask` (UI IL 370299) calls `Apply` from a OneShotFunctionTask, and `Apply` itself calls `Simulator.Sleep`. Waiting there is possible. [verified]
- After `Apply` the dialog always sets result 1 and closes, so `MovingDialog.Show` can report true for a refused move. Its callers are Phone,
  Computer (two calls), NPCAskToMoveIn and SocialCallback (two calls). [verified] What they do on true was not read.
- `ChooseLotHook` is no model for this: it calls `CbFirst` once per candidate and ignores the result too. [verified]
- About 20 other EA sites call `Lot.MoveIn` (Bin.PlaceHousehold, BinCommon, story progression, travel, roommates). NPC homes may page in
  later (`BornHouseholdPageIn`), so they need no refusal. `GameEntryMovingModel` (Edit Town merge and split) and Bin still need a look.

## Next steps
1. Read `GameplayMovingModel.OnCanceled`, the method at IL 1619104, the target lot field, and what the `MovingDialog.Show` callers do on true.
2. Patch `GameplayMovingModel.Apply`: if the target lot is born, retry `CbFirst` with `Simulator.Sleep(0)` between tries, as `PpWaitThenPlay`
   does (20 ms step, with a time limit). Still out: undo as the cancel path does, notice with the lot name, no `ApplyOrig`, and make
   `MovingDialog.Show` return false through the existing `MovingShowHook`. Close EA's progress dialog before the notice if one is open.
3. Family switch: at the active-household change, clear `sCbBackoff` and `sCbFails` for the new home and load it before the household becomes
   active, because `CbClearEnsure` refuses only the active household. Decide what Play does past the 60 s limit.
4. Selftest with mutants, a control that fails without the fix, EA 1.69 package, builds.json row, ledger row, docs entry with pre-mortem,
   index line. Queue: `sSgFailIn` (CbPageIn, test only) already refuses page-ins, but only while `sSaveBarrier` is set, so the repro
   needs a test switch or agent command that refuses one lot outside a save.

## Second line: open question, not to be built as it stands
For a whole page (not half loaded), loading beside what stands on the family's lot brings the page's own objects next to them: a second mailbox
or trash can, and overlap with things the family placed [inferred]. Removing the newer mailbox is not safe, it can hold the family's mail [inferred].
The `half` path is different: native skips objects that are already in, so it does not prove the whole-page case safe.
