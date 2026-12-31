# Page writer WP5 adapter: results and what is left (2026-12-31)

Continues "Second half: the adapter" in docs/handoff/pw-wp5-1231.md, which has the design, the switch and the list of what is missing.
The take's contract is the list "WP5's adapter must" in docs/handoff/pw-take-review-1231.md on bugfix/pw-take-review-1231 (0b6a4ba473, not merged here).

## Start here: tenth session (2027-01-01)
- EA 1.69 compile of 86b0ab322a FAILED: CloudedPwCheck.cs(50) CS0103 LotManager, a merge error. `using Sims3.Gameplay.Core;` added, NOT compiled again. Steam 1.67 and both asi: no result read. Scripts and logs: C:/ts3wt/_selftest-logs/namedmap-1231 (`bash compile.sh <tag>`, `asi.cmd ea169|steam167`).
- Name map compare: NOT built. The ninth session's plan stands, with these additions, read in the code:
  - It compares the names of shared static objects at our seed with the same names now. It does not read EA's page.
  - `RcBuildStatics` swallows a throwing `GetValue` (two places) and a missing PlantDefinition/mDictionary, so an unreadable field looks absent at both ends and would count as equal. Count these (new static, reset at its start); any count at the seed or at the compare must answer 0 (unknown). So must an empty map.
  - `PwPort` can call `mRecGame.NamedStatics()` directly for both `RecNamed` and `World.Named`; `IPwRecGame.Stale` can then go.
- No test and no mutant run.

## Start here: ninth session (2026-12-31)
Done: merged pw-check-fix-1231 (0cc72e3f58, clean). Step 3 (28d59c23e8): no `stale()` in the first test of `RwsDriver.Seal`, PwTest asks once; recloudwriteslice selftest ok. Neither exe compiled since the merge. No mutants run.

Name map compare, not started. Worked out, read from the code [inferred until built]:
- `PwRecGame` (CloudedPwRecGame.cs): `named = sRcStatics` right after `RcSeed` in `Seed`; null in `Make` and `PwPort.WorldGone`. `NamedStatics()`: 0 if null or throw, else `RcBuildStatics()`, then `SameStatics(named, sRcStatics, Kind|Type|Field|Key) ? 1 : -1`. `Stale() => NamedStatics() != 1`.
- Own step: `PwRec.Seal` passes `delegate { return false; }` to the driver; new `PwRec.Stale`, `IPwPort.RecStale()`. `PwAdapter.Slice` Seal: first entry RecSeal + EaQueued, return More; second entry RecStale (fail: Differs "statics"), time it into new `PwSnapshot.UsNamed`, return More; then EaQueued + NatSeal. Reset the flag in `Clear`.
- Check: `IPwWorld.Statics`/`StaticsDiffer` become `int NamedStatics()` (1 same, -1 Changed "statics", else Unknown); `UsExpected` adds `UsNamed`; `PwGameWorld.Named` (PwCount, null = 0) replaces `StaticSlots`; drop `PwStatics` and the `Statics` icall declaration; `World(..)` sets `Named`; `Ready` answers "task-states-not-known", never null yet. Check's own step stays capped at kLastUs 200 ms, not 50.
- Fakes and mutants to change: PwCheckTest.cs 18, 32, 35, 146-147, 203, 305-306; pwcheck/run.ts 112, 113, 116; PwAdapterTest.cs Port; GameTest.cs RcToken :236 (needs Kind/Type/Field/Key), add RcBuildStatics/sRcStatics, :69 and :155; recloudwriteslice/run.ts gameMutant `public bool Stale() { return true; }` and pwMutant `write.Seal(game.Stale,`.
Then: Outsider (design item 2), mutants (recloudwriteslice, pagewriter/adapter.ts, pagewriter/run.ts), both compiles.

## Start here: eighth session (2026-12-31)
Context budget ran out after reading: NO source, test, mutant or compile work. Only the docs/51 A3 line (I-pw5-swapcheck-1) was added.
Design: C:\ts3wt\_selftest-logs\pw-static-slots-design-1231.md. Open: compiles EA 1.69 + Steam 1.67 first, name map compare, Outsider, mutants, compiles again.

Found while reading (verified in the source):
- Its merge-order item: `pw-check-fix-1231` (dc785c5b62) is NOT an ancestor of this head. It changes `IPwWorld` too.
- `Stale` calls: `RecloudWriteSliceCore.cs:134` (first in `Seal`) and `:153`. `PwRec.Seal` always takes the `Seal` path (pre is not null),
  so drop `|| stale()` at :134 (keep `stale == null`): 2 compares per take (:153 and `Check`), in different steps.
  run.ts coreMutant `stale == null || stale() ||` then matches only :122.
- :153 shares its step with `Rest`, PreSave and the rest of `Seal`: 35 ms worst compare + that may pass 50 ms. Not measured.
- `statics-ms` log field: CloudedRecloudWriteProbe.cs:47. `RcSeed` household loop: CloudedRecloud.cs:1690; `sRcStatics` :118, nulled :159.
- Tests to change: pwcheck/PwCheckTest.cs 24-27, 132-133, 222-223 and pwcheck/run.ts 96-98; pagewriter/PwAdapterTest.cs 53, 55;
  recloudwriteslice/run.ts gameMutant on `public bool Stale() { return true; }`; GameTest.cs fakes 246-263.
- `UsExpected` (design item 3): no match in mods/ts3fixes/src at this head; probably from pw-check-fix-1231 [inferred].

## Start here: trap finished (2026-12-31)

Done:
- ts3fixes compiles EA 1.69 and Steam 1.67 (head f528415c17 code): rc 0, 0 unresolved.
- `PersistWriter.Begin` leaves the trap's lists empty, both editions [verified: decompiled ScriptCore, EA 1.69 and Steam 1.67]. `Begin` only clears `mVisited`; `mObjectsInOrder` and `TaskStateCollection.mTasks` start as new lists. Zero stays the compare.
- `NatSeal` 1 = more steps: `PwAdapter.Slice`, `case PwPhase.Seal` (CloudedPwAdapterCore.cs). `RecSeal` runs once; script hit, EA writer count and trap run on every step. Abort, page-in and load between steps end through `NatClose`.
- GameTest `GameTrap`: the trap on `PwRecGame.Trap/Held/Drop` with fakes of the game types.
- Mutants: recloudwriteslice 181 killed, 1 survived; the survivor (`int rc = -100`, never read) was equivalent and its mutant removed, set not rerun. adapter.ts 34 of 34. pagewriter/run.ts rc 0 (306674 checks).

Open:
1. Native split seal (pw-wp1) with the -22 object count, then `kSealCounted = true` (CloudedPwAdapter.cs). Until then the session step is refused, so no take passes.
2. docs/51 "A3" line: NOT added. No text for it was found in the handoffs or _selftest-logs searched.
3. Name map compare and Outsider check (C:\ts3wt\_selftest-logs\pw-static-slots-design-1231.md): not started.
4. selftest-all, gate-check, build registration, game: not run.

## Start here: seventh session (2026-12-31)
Done: `PreSaveRecords` has tests (fe41fe0a3d). `PwRecGame` and `PwPort.NatSlice`/`Rec*` have tests (GameTest.cs, fakes of the game; run.ts cuts the port members out of CloudedPwAdapter.cs).
Fault fixed [verified by that test]: `PwRecGame.Seed` wrote the header into its own stream and left `PersistWriter.mWriter` null, so no record could be written; it now calls `RwsWriterRecords.WriteHeader`.
recloudwriteslice mutants: 157, 155 killed, 0 not proven, 2 survived (port: `if (mRec == null)` guard; `RecStep` replaced by done). A check for each was added after the run; mutants NOT rerun.

Open, in this order:
1. Rerun `node tools/selftest/recloudwriteslice/run.ts --mutate` (about 2 to 5 min).
2. `tools/selftest/pagewriter/adapter.ts --mutate` (full adapter mutant run) and `tools/selftest/pagewriter/run.ts`.
3. Compiles for EA 1.69 and Steam 1.67: CloudedPwRecGame.cs changed since the last ones.
4. A load or page-in aborts an open take. Read only: `PwWorldLoad` (CloudedPwAdapter.cs) already aborts with `PwEvent.Load`; its callers and the page-in side were not checked.

## Earlier: sixth session (2026-12-31)
Reading only: no code, test, mutant or compile was run; nothing in "fifth session" changed. All five tasks of this session are still open.

Step 3 (StaticSlots, States), what the code says (read in head c305f2de83):
- `PwCheckCore.Seal` refuses `statics` when there is no slot, and takes all slots before the first read (CloudedPwCheckCore.cs, `Seal`). There is no append, unlike records.
- Native `PwCheckStatics` wants the address of each static slot (`*slots[i] != was[i]`, clouded-pw-check.inl). No managed or native source of those addresses was found in our code [inferred: not searched outside mods/ts3fixes/src and that file].
- WP4's rule: every static the page reads as raw words, two slots for `long`/`double`. Which statics our record write reads is not listed anywhere read so far.
- Existing pieces to look at first: `RwsWriterRecords.SameStatics` (RecloudWriteSliceRecords.cs, no caller in src) and `RcStaticFields()` (CloudedRecloud.cs:1501, reflection list).
- So step 3 needs a design answer (how slots are addressed, and how the list is known at Seal or appended later) before code. `Ready` and `Stale` stay as they are.

## Earlier: fifth session (2026-12-31)
Step 5 items 1 and 2 are built (e63190a4d0): `CloudedPwRecGame.cs`, `PwPort.Rec*` over one `PwRec`, `NatSlice` inside `PwRec.Run` (EA's writer stays empty,
so 0x94F3D0 has nothing queued: pw-seal-slice-design-1231). `records-not-wired` is gone; `Ready` now answers `statics-not-known`.
Compile EA 1.69 rc 0, Steam 1.67 rc 0 (0 unresolved); recloudwriteslice ok, adapter 138 ok. NOT run: both mutant sets, pagewriter run.ts, selftest-all, gate-check, the game.
`PreSaveRecords` (RecloudWriteSliceRecords.cs) has no test case and no mutant yet.

Task states: any entry in `mTasks` refuses (`task-body`), also without live frames (component-save-re-1231 "Q3 answer"); this replaces "TaskCtx 0 = all -1" below.
`Free` calls `RcDropTokensIdle`; a swapped lot is not in `sRcLots` until step 6 books it, so step 6 must book before `RecClose`, or page-in loses the token maps.
`Seed` adds the task states before the native roots, so their record number is lower than EA's (read back by type, not by number).

Open:
1. `StaticSlots` and `States` of `PwGameWorld` (step 3); until then `Stale` is true and `Seal` refuses.
2. A load or page-in must abort an open take (pw-q3-conditions-1231).
3. Script session open and closed in one step (it stays open over all slices), sim-thread check in native code, live-task count wired (-1 until then: the lot is refused).
4. The final check compares no native field (CloudedPwAdapterCore.cs, pw-ea-model-writers-1231): a missed change can lose data once the writer is live.
5. The native seal that takes `PwRec.Page`; pw-seal-slice-design-1231 section 4; step 6.

## Start here: fourth session (2026-12-31)
Step 5a partly built: `PwRec` + `IPwRecGame` in CloudedPwRecords.cs (IPwPort.Rec* logic, `Run` for the native step), tests and mutants in
Final: recloudwriteslice ok, mutants 116 killed + 1 survivor (a doubled guard, removed with its mutant; not rerun), adapter 138 ok; compile EA 1.69 rc 0, Steam 1.67 rc 0.
tools/selftest/recloudwriteslice (not the adapter test: it does not compile the record writer). Bytes equal to EA's writer: NOT shown, `PersistWriter` needs the game.
`PwPort.Rec*` still answers records-not-wired. Left:
1. `IPwRecGame` for the game (CloudedPwRecGame.cs): `Make` = `new PersistWriter()` + `Begin()`, `new FastStreamWriter()` into its `mWriter`, native writer from
   `LoadSaveManager_CreateNativeWriter()` (internal static, reflection; `Free` calls `..DestroyNativeWriter`), `new TaskStateCollection()`, then `new RwsWriterRecords(..)` with `Checked` on.
   `Seed`: header as `End` writes it (int 1280, int 1397375567, five int 0), `RcSeed(kinds, tm)` (put `kinds` in `PwLot`), then `AddObject(taskStates)` (its number is returned).
   `PreSave`: allow `VisualEffect`, `PersistableStopWatch`. `TaskCodes`: ids in `TaskStateCollection.mTasks`; none, or `PwNat.TaskCtx` 0 = all -1, else null.
   `Stale`: true (unknown) until statics (step 6). `Free` also runs `RcDropTokensIdle`.
2. `PwPort`: Rec* over one `PwRec`; `NatSlice` inside `PwRec.Run`, so the roots from 0x939220 go into our writer, in EA's order [inferred].
3. **Design gap, blocks a written page:** `PwNatSeal` ends the script session through 0x94F3D0, which writes the script resource with the session writer in one
   unsliced call (pw-wp1 "Script session"). Nothing native takes our `PwRec.Page` bytes. WP1 needs a seal that takes the bytes (session ended with +0x41 = 0, resource written by us).

## Start here: third session (2026-12-31)
Done: `PwNatOpen` -2 is "not now" (77e6380158; the signature already matched WP1 @ 65882cbac0). Step 5 is NOT built: the session ended at its context limit after reading.
Owed before `Open` (from `ClOutBeginImpl`, clouded.cpp:2963), not checked by the adapter: list owed (`g_clOwed`), copy pending, bad lot (`ClBad`), already clouded or page-in in flight, prune running (`CoDrain`).
These are native state; no managed query for them was seen [inferred], so put them in the Open icall or add one (step 6).
Leftover `<page>.temp`: the next Open of that lot deletes it, so it is disk space only. Deleting it at once is `PackCancel`'s job (step 6).

Step 5, what it needs:
- `PwPort.Rec*` over `PwRecordWrite` (CloudedPwRecords.cs): `RecOpen` = `Open(ours, seed)`, `RecStep` = `Step`, `RecSeal` = `Seal(stale, preSave, taskCodes)`, `RecCount` = record count, `RecClose` = `Abort`.
- Game parts nobody has written (pw-wp3 "Not done" 3): private `PersistWriter` + `FastStreamWriter` with the header, own `NativePersistWriter`, task states, roots in EA's order,
  `RwsWriterRecords` with `Checked` on, lot type scan, allowed PersistPreSave types, task codes, `RcDropTokensIdle`.
- `RcSeed` (CloudedRecloud.cs:1638) takes its writer from `LoadSaveManager.mObjectGroupWriter`, so it must run inside `PwRecordWrite.Open`'s seed.
- `StaticSlots` and `States` of `PwGameWorld`: not filled, so Seal still refuses `statics`.

WP4 rules (pw-wp4-1231.md "WP5 must" on bugfix/pw-check-review-1231 @ b21bb5f357, still changing, not merged):
- Fits only after the merge: call `Hold(w, s, from, n)` for every page object before reading it (else `not-held`), with slot and inventory objects in `pageIds`;
  `PwGameWorld.Children` (null = unknown); the test fake needs `Children` and the new `StaticsDiffer` answers (n equal, -(1 + slot) changed, 0 none); new `PwResult` order.
- For step 5: stamp in the slice that reads (the hasher callback does); every static the page reads as raw words (two slots for `long`/`double`);
  every mutable object the page encodes is a record; `TaskContexts` never a 0 stub (`PwNat.TaskCtx` answers -1 today).

## Done in the second session
| Step | State |
|---|---|
| 1 Compile | EA 1.69 rc 0, Steam 1.67 rc 0 on b7de18f7c2 plus the test fix; nothing had to change. After step 4: see "Test results" |
| 2 Mutant "no stamp" | The crash was in the test: the final check ended before its hash, `LastWas` stayed null, and an unhandled NullReferenceException ends the exe with 0xC0000005. The mutant now dies on named checks |
| 3 WP1's signatures | `PwNat.Open(id)`, `Start(ids)`, `Slice`, `Seal`, `Abort`; table below |
| 4 Second final check | `PwCheckCore.Again`: task gate, lot ids, rings. The full check with the hash runs once, before the releases |
| 5 Record writer glue, statics, task states | OPEN, not started |
| 6 Drop record, FpoGlobalRelease, pack icalls, publish lines | OPEN, not started. The adapter test is in `selftest-all.ts` and `selftest-pure.txt` |

## WP1's functions as bound (read in feature/pw-wp1-1231 @ 3ddb2481c7) [verified]
| Native | Managed | Note |
|---|---|---|
| `PwNatOpen(DWORD lot, ClU64 id)` | `Open(ulong id)` | The DWORD is EA's native lot pointer: `ClOutBeginImpl` gets it from `ClFindLot(id)`. The icall takes the id and must do that and the lot and world checks of `ClOutBeginImpl` itself |
| `PwNatStart(t, ops, ids, n)` | `Start(ulong[] ids)` | After the managed seed, once. It keeps the pointer to the ids, so the icall must copy them |
| `PwNatStep` | `Slice(budget)` | 1 = more, 0 = done, below 0 ended. The old stub had 0 and 1 swapped |
| `PwNatSeal` | `Seal()` | 0 = the temp page is complete, not renamed. The rename belongs in `IPwPort.Swap` |
| `PwNatAbort` | `Abort()` | From `NatClose` and `FreeBuffers` |

**Close between a good seal and the swap:** the take makes none. Native, Records and Bufs are cleared before the swap only on ways that give the page up.
Proven by the fake (a close throws its temp page away) and three mutants: close at the seal, close when posted, and the take clearing Native at the seal.
**Different from what the coordinator said:** after a good `PwNatSeal` the depth is 0, so `PwNatAbort` does nothing and does NOT delete the temp file.
A take that ends between seal and swap therefore leaves `<page>.temp` on disk until the next open of the same page name deletes it. WP1 or `PackCancel` should delete it.

## The take's contract, point by point
1. HalfOut: books through `RcDropThrew`, for any swapped lot (`PwPort.mOut`), not only the lot of the running take. False when the lot is not known.
2. Detach: Differs again on every later call. A detach that threw is not run a second time: its list may be gone, so the lot is booked half out.
3. Take numbers are in no file name of ours. PackCancel is still a stub.
4. Closers: stubs stand a second call; the real ones have to.
5. `PwTick` calls Step with no take running.
6. Save and travel: `PwLeave` calls `Abort(0, ...)` also with no take open and logs `pw-own owed at <save|travel> ids=<n> half=<n>`. OPEN: it is reached through
   `FpoFCancel` only, which callers skip when no frozen steps run (`sFpoIt == null`). Put a call at the save and travel entry itself.
7. Facts reads the lot's vector again; `QuietMiss` is not filled (shadow is not wired).
8. `LotOut` is `CbIndex(lot) >= 0`.

**CloudedPwTake.cs is changed by another agent** (no hand-over to EA's writer in play). Its new input, whether the game is in play, loading, saving, travelling or
quitting, is not passed in yet; unknown must count as play. `PwPlay.After` still answers phase `EaWrite` with `EaDone(lot, false)`: drop that when the phase is gone.

Step 6 must also book the swapped lot (`sRcLots`) before `RecClose`, else page-in loses its token maps (`Free` runs `RcDropTokensIdle`).

## Still refuses
| What | Brought by |
|---|---|
| `PwNat` (Ready, Open, Start, Slice, Seal, TaskCtx) | feature/pw-wp1-1231, plus icalls and the real `PwNatOps`, which nobody has built |
| `PwPackNat` | icalls over clouded-pw-pack.inl (already here), step 6 |
| `PwDoorsNat` | feature/save-pagefree-1231 (`ClDoorsTake`) |
| `PwAdapter.ScriptAllowed` | feature/recloud-tasklots-1231 |
| `Rec*` in `PwPort`, `StaticSlots`, `States` | step 5, WP3's code is here |
| `PwLot.Slice` (no-drop-record) | step 6 |

## Merge order before the first game run [inferred]
bugfix/pw-take-review-1231 with its follow-up, bugfix/pw-check-review-1231, feature/pw-wp1-1231, feature/save-pagefree-1231, feature/recloud-tasklots-1231;
then steps 5 and 6 and the icalls on the merged head, with `CL_IC_VERSION` and `PwCheckCore.kIcVersion` raised together. bugfix/pw-check-review-1231 also edits CloudedPwCheckCore.cs:
check that `Again` keeps its new rules. The adapter test must be run again after the take merge (it compiles the real take, and one mutant names `OneCall`).

## Pre-mortem
The icall behind Open given the lot id's low half as the lot pointer; Start keeping a pointer into a managed array; a release that destroys a page object, which the second check
sees as `destroyed` and undoes on every take (look for `at=Undo` first); an owed booking not paid before a save because no frozen steps ran.

## Test results
- `tools/selftest/pagewriter/adapter.ts --mutate`: 138 checks ok, 26 of 26 mutants killed, none by a crash.
- `tools/selftest/pwcheck/run.ts`: native ok, managed 195/195 (it has no case of its own for `Again`; the adapter test has).
- Game compiles with the code of step 4: EA 1.69 rc 0, Steam 1.67 rc 0, 0 unresolved references on both.
- Not run: `tools/selftest/pagewriter/run.ts` (CloudedPwTake.cs is unchanged), selftest-all, gate-check, the game. The changes in CloudedPwAdapter.cs (bookings, owed line at a save) are compiled only.

## Duet's record writer review: state at the context stop (head 5361151525 plus this note)

Plan with edits, tests and mutants: `C:\ts3wt\_selftest-logs\pw-duet-recwriter-plan-1231.md` (outside the repo). No source edit, test or mutant run in this session.

Done earlier: F1 (4afdfb43e8, `Seed` calls `WriteHeader`; test in `GameTest.cs`).

Open, one commit each, test must fail on the old code:
1. F4 (save data): plan edit 1 as written. `CloudedPwRecords.cs` `PwRecordWrite`, `RwsStatics.Holds` in `RecloudWriteSliceCore.cs`.
2. F3, managed part (save data): plan edit 2 (`EaQueued` in `PwRecGame` and `IPwPort`, asked before `rc = P.NatSeal();` in `CloudedPwAdapterCore.cs`). Do not wrap `NatStart` in `Run`. Careful: the plan's `Queued` uses `kPrivate` (NonPublic only); the `GameTest.cs` fake has a public `mObjectsInOrder`, and EA's visibility was not checked: pass Public too.
3. F5: plan edit 3. `GameTest.cs` compiles `PwRecGame`, so use a real test: fakes `ScriptCore.VisualEffect` and `Sims3.Gameplay.Core.PersistableStopWatch`, plus a same-short-name type that must give null; change the game mutants in `run.ts` that name `t.Name`. `ScriptCore.VisualEffect` is public in EA 1.69 and 1.67; `PersistableStopWatch` in 1.67 not checked, the compile will show it.
4. F6: (a) plan edit 5 (`WorldGone`, `CloudedPwAdapter.cs:22`); the `port` cut in `run.ts` (NatSlice..RecClose) does not include it. (b) A page-in does NOT abort an open take today: `PwEvent.PageIn` exists and `PwTakeTest.cs` covers it, but nothing raises it. Hook point: `RcBeforePageIn` (`CloudedRecloud.cs:2633`, called from `CloudedBorn.cs:1922` and `CloudedSliced.cs:469`). Add `PwPageIn()` next to `PwWorldLoad`: `if (sPwPlay != null && sPwPlay.Open) sPwPlay.Abort(0, PwEvent.PageIn, "page-in");` and call it first in `RcBeforePageIn`; wiring check in `tools/selftest/pagewriter/adapter.ts`. Reason: a page-in's end can drop the token maps our records read.
5. F2: wrong per the plan, change nothing. F7: goes away with the seal design, change nothing.

Then: `recloudwriteslice/run.ts --mutate` (earlier survivors: the `if (mRec == null)` guard and `RecStep` replaced by done, no refusal; checks added since, not proven), `pagewriter/adapter.ts --mutate`, `pagewriter/run.ts`, compiles for EA 1.69 and Steam 1.67.

For the native seal (S4): before `NatSeal`, both EA's writer count and EA's `sTaskStates` list must be empty (`ea-writer-used`); with more than one session over a take, ask before every close. The script session is opened and closed outside `PwRec.Run`.

## F4 and F3 done (2026-12-31)

- F4 0b84eed498: `statics-swapped` refuses the take; `Seal` is ok only with no refusal.
- F3 managed be2f5d8263: `EaQueued` asked before `NatSeal`; `NatStart` not wrapped. With no EA session open it answers -1 and refuses, so the native seal (S4) must hold the session open here.
- Results: recloudwriteslice 165 mutants killed, adapter 28/28; ts3fixes compile EA 1.69 rc 0, Steam 1.67 rc 0, 0 unresolved.
- Open: F5, F6, native seal. Not run: pagewriter/run.ts, selftest-all, gate-check, game. No build registered.

## F5 and F6 fixed (2026-12-31); checks still open

- F5: exact types in `PreSave` (CloudedPwRecGame.cs:76). Game test with same-short-name types failed first, then passed (`recloudwriteslice/run.ts` rc 0).
- F6: `PwPlay.PageIn` (CloudedPwAdapterCore.cs) ends a take before the swap; in Detach or Drop it does nothing, so a page-in never waits. `PwPageIn` is called in `RcBeforePageIn` after `TsBefore` (cloudedtwinslot's regex needs HsBeforePageIn and TsBefore first). `WorldGone` closes the records. `pagewriter/adapter.ts` failed first, then 153 ok.
- Native abort joined by name only: managed `PwNat.Abort()` (stub in CloudedPwNat.cs) on native `static void PwNatAbort()` in feature/pw-wp1-1231 (uncommitted there when read). Still owed: the icall registration. WP1 also says its `ClPageInPrep` calls `PwNatAbort()` itself; new results -7, -8, -9 are read as a failed step.
- Join check: WP1 now opens and ends the script session only at the seal (d49c0022cf). `EaQueued` answers -1 with no EA session, so every take would be refused unless the session is open when `EaQueued` is asked before `NatSeal`.
- To run: read `build/_m_ad.txt` (adapter mutants) and `build/_m_rw.txt` (slice mutants); ts3fixes compiles for EA 1.69 and Steam 1.67; `pagewriter/run.ts`. Not done: name map compare and Outsider check.
- Adapter mutants: 30 of 32. Open: `page-in does nothing` does not compile (in adapter.ts replace the call with `;`, not with nothing). `page-in without a take` survived: it needs a test with a half-out lot owed and no take open (`PageIn` must not pay it), or a note that it is equivalent.
- Slice mutants (`recloudwriteslice/run.ts --mutate`, head bd23a7aa79): 167 killed, 0 not proven, 0 survived. Only the adapter mutants above are open.

## EaQueued null rule and page-in mutants (2026-12-31); NOT safe to join

- **The "both statics null = 0" rule of `EaQueued` on this head is NOT safe to join** and is to be replaced by a trap writer and trap task list around the native calls (dev PR #3 comment 8258055853, A1; a fresh agent does it). With null statics, a native call into `SaveObject` outside our calls throws or returns quietly: the root is in neither writer and no count sees it. Before this rule every take was refused. The switch stays 0.
- One static null and the other not answers -1 (refuse), with a test in `GameTest.cs`.
- Agreed native op, not built here (part 2 agent, feature/pw-wp1-1231): object count at offset 12 of the temp page's script resource 06B981ED/0/1 in `PwNatSeal` or worker S6; other than the empty-writer count (not measured) is code -22, temp file discarded, this take refused, writer stays on. No managed change needed: any `Seal` result other than 0 already fails the take.
- Join still owes: the `PwNat.Abort()` icall on native `static void PwNatAbort()`. The managed stub is empty and `PwNat.Ready()` is false, so takes are refused without it.
- Page-in mutants repaired; adapter 156 checks, 32 of 32 mutants killed. Slice mutants 168 killed, 0 survived. ts3fixes compiles EA 1.69 rc 0, Steam 1.67 rc 0, 0 unresolved. `pagewriter/run.ts` rc 0 (306674 checks).
- Not done: name map compare, Outsider check, selftest-all, gate-check, game. No build registered.

## Trap session (Duet comment 8258055853)

Built: `PwRec.Trapped` (CloudedPwRecords.cs) around NatOpen, NatStart and NatSeal: fresh writer and task list in statics 1 and 2; -101 used or moved, -102 no trap; theirs restored also after a throw. `NatSlice` answers -100 when the write refused. recloudwriteslice, pagewriter/adapter.ts and run.ts pass with TS3_REF_DIR EA 1.69.

Open, in this order:
1. ts3fixes compile EA 1.69 and Steam 1.67: not run.
2. Mutants (recloudwriteslice, adapter.ts `--mutate`): not run.
3. `NatSeal` rc 1 = More for the split native seal: not built. The phase must not run `RecSeal` twice (guard on `mSealed < 0`), and EaQueued and the trap run on each call.
4. No GameTest check yet for `PwRecGame.Trap/Held/Drop`.
5. Native side: the split seal (rc 1 = more); -22 object count after commit, before rename. Then `kSealCounted = true` (CloudedPwAdapter.cs). Until then a seal call that runs EA's session (both statics null after) is refused. `PwNatSeal` today does, so no take passes.

Coverage [inferred, read from pw-wp1-1231]: open, start, script chunks, finish/commit/rename = trap. NatSlice = our own writer (PwRec.Run). Session step = EA's Begin replaces the trap, so only the -22 count sees what was queued before EndSaveObjects; after it, only native handle table and patches run. `PersistWriter.Begin` leaving `mObjectsInOrder` empty is also inferred; if not, every call is refused.

## Eleventh session: name map compare, edit list only (no code changed)

Stopped at the context limit after reading. Nothing below is built or tested. Every line was read at 07bd14e258. Apply it without reading again.

State at 07bd14e258 [verified, run]: `recloudwriteslice/run.ts` ok, `pwcheck/run.ts` native ok and managed 240/240.
**`pagewriter/adapter.ts` does not compile**: `Port` in `PwAdapterTest.cs` lacks `IPwWorld.Children` and `IPwWorld.LotObject`. `pagewriter/run.ts`, the mutants and both compiles were not run.

**Blocker outside the name map [verified]:** `PwCheckCore.Check` wants `s.Held == s.PageIds.Length`, and nothing in `CloudedPw*.cs` calls `PwCheckCore.Hold`. So `Final` always answers "not-held" and no page can pass; the adapter test's "written" cases cannot go green until the adapter calls it.
Hold must run after `PwCheckCore.Seal` in `PwAdapter.Open` and before `NatStart` reads the objects. Smallest form: one call there, `Hold(mWorld, mSnap, 0, ids.Length)`, refusal "children". It is one unsliced step (time in `UsHold`); a big lot needs slices.

### Edits (mods/ts3fixes/src)

1. `CloudedRecloud.cs` `RcBuildStatics`: new `static int sRcStaticsBad;` beside `sRcStatics` (:118). Set 0 at the start, `++` in both `catch (Exception)` of `GetValue`, `++` when `dict == null`.
2. `RecloudWriteSliceRecords.cs` `SameStatics` returns int: 0 when a map is null or `Count == 0`, -1 for another count, a missing object or another name, else 1. `recloudwriteslice/AdapterTest.cs` :141 and :152 use it as bool: compare with `!= 1`.
3. `CloudedPwRecGame.cs`: field `Dictionary<object, RcToken> named`. `Seed`, after `RcSeed`: `named = sRcStaticsBad == 0 ? sRcStatics : null;`. `Free` sets `named = null` (`PwPort.WorldGone` reaches it through `mRec.Close()`; when nothing is open, an earlier `Free` has cleared it).
   `public int NamedStatics()` replaces `Stale`: 0 when `named == null`; keep `sRcStatics`, `sRcStaticsUs` and `sRcScanUs`, call `RcBuildStatics()`, answer 0 when `sRcStaticsBad != 0`, else `SameStatics(named, sRcStatics, name)`; 0 on a throw; put the three back in `finally` (the two times belong to the next recloud-seed line).
   Name: `Kind|Type|Field|Key` of the `RcToken`. `RcBuildStatics` makes a new dictionary on each call, so `named` is not changed by another lot's seed.
4. `CloudedPwRecords.cs`: `IPwRecGame.Stale` becomes `int NamedStatics();`. `PwRec.Seal` passes `delegate { return false; }`. New `public int Stale() { return ours == null ? 0 : game.NamedStatics(); }`.
5. `CloudedPwAdapterCore.cs`: `int RecStale(ulong lot);` in `IPwPort` (1 same, -1 changed, 0 unknown). In `PwPhase.Seal`, after `mSealed = P.RecCount();` return `PwEvent.More`. Next step, while `mSnap.UsNamed < 0`: time `P.RecStale(lot)` with `P.NowUs()`; -1 is `Differs` "statics", any other value but 1 is `Refused` "statics-unknown"; 1 stores the time in `mSnap.UsNamed` and returns `More`. `Clear` drops `mSnap`, so it resets this flag too.
6. `CloudedPwAdapter.cs`: `RecStale` = `mRec == null ? 0 : mRec.Stale()`; `World` sets `w.Named = delegate { return RecStale(lot); }`; `Ready` answers "task-states-not-known" (`PwGameWorld.States` is still null). `RecStale` must stand between `NatSlice` and `RecClose`: `recloudwriteslice/run.ts` cuts that part out, and `IPortSlice` in `GameTest.cs` needs the member.
7. `CloudedPwCheckCore.cs`: `int NamedStatics();` replaces `Statics` and `StaticsDiffer`; `PwSnapshot` loses `Slots` and `Statics` and gets `public long UsNamed = -1;`.
   `Seal` drops its statics part: the adapter calls it in `Open`, before `RecOpen` seeds, so no name map exists yet. The baseline is the one of `PwRecGame.Seed`.
   `Check`: `UsNamed < 0` answers Unknown "not-named"; `UsExpected` adds `UsNamed`; below 0 is Changed "statics", any other value but 1 is Unknown "statics".
8. `CloudedPwCheck.cs`: drop the `Statics` icall, the `PwStatics` delegate, `StaticSlots`, `Statics` and `StaticsDiffer`; add `public PwCount Named;` with null = 0. The native side (`clouded.cpp`:5115, `ClIcPwStatics`) stays: `pwcheck-test.cpp`:161 tests it.

Constant false in `PwRec.Seal` [read, not tested]: `PwRec.Page` has no reader in `CloudedPw*.cs`. With edits 5 and 7 `NatSeal` is reached only after the compare answered 1, and `Check` refuses a snapshot with `UsNamed` -1. So a stale seal cannot pass unseen.

### Step cost

Not measured. No timing of `RcBuildStatics` alone was found in docs/. The compare is not sliced in this design: it is measured, once as its own step and once in the final check, where `UsNamed` counts against `kLastUs` (200 ms). Whether it meets the 5 ms target needs a game run (`statics=` in the recloud-seed line).
A static field that always throws, or a missing plant dictionary, refuses every page: safe, but the reason "statics-unknown" must be looked for in the first run.

### Tests

- `GameTest.cs`: give the fake `RcToken` Kind, Type, Field and Key. Cut the real `RcBuildStatics` out of `CloudedRecloud.cs` in `run.ts` as is done for `PwPort`, with fakes for `RcStaticFields`, `RcStaticType`, `RcParamFields`, `RcFindType`, `RcByRef` and `sRcScan.Types`; a class whose static constructor throws is the unreadable field. Cases: same, changed, added name, missing name, unreadable field, missing dictionary, empty map. :72 and :155 change.
- `PwTest.cs`:36 and :69: `Stale`/`Old` and the "changed" row go through `PwRec.Stale` now.
- `PwCheckTest.cs`: :12, :15, :18, :32, :35, :146-147, :203; :305-306 go away (Seal has no statics). `Sealed` sets `UsNamed`; :169-172 add it to the budget.
- `PwAdapterTest.cs` `Port`: add `Children`, `LotObject`, `RecStale`, `NamedStatics`; the compare step comes between "recseal" and "natseal".
- Mutants: `recloudwriteslice/run.ts` `write.Seal(game.Stale,`, `public bool Stale() { return true; }`, and the `SameStatics` rows near :175; `pwcheck/run.ts` "statics not compared", "statics no answer passes", "empty statics sealed"; `pagewriter/adapter.ts` new ones for a skipped compare and for 0 read as same.
