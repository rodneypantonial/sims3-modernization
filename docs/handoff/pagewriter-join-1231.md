# Page writer join: steps 3-5 wired, step 2 NOT built (2026-12-31)

## Done
- Step 3 (fe3db528a8): `PwSavePass` and `PwSaveLost` (`CloudedPwAdapter.cs`), `PwPlay.TakeLost` (`CloudedPwAdapterCore.cs`), one warning in `PwSaveWarn` (`CloudedSaveBarrier.cs`), with a safety copy; the save or trip always goes on.
- Step 4 (3b08ecfb62): `PwPort.IdsLost` = `sCiDangling + sCiUrnDangling`; later page-in losses reach the same warning through `TakeLost`.
- Step 5 (e64b214041): wiring rows in `adapter.ts` for switch 0.

## Step 2 not built: pre-mortem
A take that always fails leaves its lot loaded and saved the normal way (no data at risk). Step 2 would add a page-out inside a save. Read offline, not run:
- Save cancelled or failing halfway: the lot would be out with its row staged only for this write. NOT closed: whether the native page store and row staging accept a page-out made inside the save window, and which save gets the row.
- `RcOut` also runs `CxDrain`, `FpoBegin` and a synchronous drop. Only `SaveInProgress()` (`CloudedRecloud.cs`, `RcOutIter`) is a known save refusal; the rest of that path was never exercised inside a save. NOT closed.
- Lot with household, selected or unknown-scope Sims, lot being viewed: the existing `RcOutIter` refusals would stay, not verified from the save pass.
- Page-out failing: the lot stays in only if every failure path above is safe in a save; not verified.
- Gain is small: without save-without-page-in, `RecloudSavePageInCount` in the same pass may page the lot in again.
So it is not built. To build it: first prove in the game that a re-cloud inside a save window is safe (cancelled save included), or take marked lots at a loading screen that is not a save.

## Test runs (mutants on)
- `adapter.ts`: ok 185, 34/34. `savebarrier`, `savecomplete`: rc 0.
- Open, in files steps 3-5 did not change (not run at a0a0402866 to compare): `pagewriter/run.ts` 150/155, survivor "in play a refused release goes to EA", 4 not proven; `recloud` fails the docs/399 S2 wiring check (yield / stepped-guard count in `RcOutIter`); `householdexempt` lists 4 unlisted scope sites (`CloudedIdentityUrn.cs`, two in `CloudedPwAdapter.cs`, `CloudedPwTake.cs`) to review and list in `sites.json`.

## Not verified
The game-side bodies (`CloudedPwAdapter.cs`) are covered by source wiring rows and the compile only. No game run, gate or selftest-all.

---

# Page writer join: step 1 of 5 wired, steps 2-5 open (context limit, 2026-12-31)

## Done
Step 1 WaitMs: `PwPlay.WaitMs` (CloudedPwAdapterCore.cs), `PwWaitMs` (CloudedPwAdapter.cs), refusal at the top of `RcOut(id, sliced)` (CloudedFrozenPageOut.cs, under `#if TS3_PAGEWRITER`), `Mended` removed from port, adapter and test. `node tools/selftest/pagewriter/adapter.ts`: ok 176. Fake `Port` now has a settable `Play` (false = out of play). `tools/setup/build-fixes.ts:2232` already defines TS3_PAGEWRITER (no temporary edit needed). ts3fixes NOT compiled yet.

## Steps 2-5: design from the code read (nothing written)
Out of play, existing signals only: `PwPort.OutOfPlay()` = `try { return SaveInProgress() || sSaveBarrier || GameStates.IsTravelling || GameStates.IsEditTownState; } catch { return false; }`. Do not use `CxSyncNow()` (true for `!sCbSaveHooked` = unknown). `sSaveBarrier` is set by `SaveFreeze`; family switch goes through Edit Town.

- PwPlay: `kFails = 3`, per-lot fail count; a failed take = end not Kept/Half and (`mToEa` or `end == PwEnd.Retry`). `Marked(lot)`, `MarkedLots()`; log once with the last reason. `Begin` returns "marked". `Whole(lot)` and `Abort(.., Load)` clear. `WaitMs` for a marked lot: `A.OutOfPlay() && !Run.Broken(lot) ? 0 : kPauseMaxMs` (the take's own pause is up to 90 s and must not block the save; in play the answer stays above 0 so EA's writer never runs).
- TRAP: `RcOutIter` refuses `SaveInProgress()` (CloudedRecloud.cs:1753) and `RcStep` does not run in a save, so a marked lot is taken only by a one-call `RcOut(id)` from the save pass with that refusal bypassed by a flag set around that call. `RcOut(id)` (not stepped) skips the own-writer branch and uses EA's writer. It also skips `PwBroken`: WaitMs above covers it.
- TRAP: run marked lots only at CloudedSaveBarrier.cs:921 (`SbPass`), once (`sSbPassN == 1`), after the slice flush, never from `PwSaveWarn` (rows are already staged there). New partial `PwSaveTake(bool travel)`; try/catch per lot, log, save goes on. Skip `CbIndex(id) >= 0`. A complete-save mode may page the lot in again in a later pass: acceptable (loaded again).
- Edit Town / family switch page lots in (`CbPageAll("edit town")`) and have no own run: the next save or trip takes marked lots. Report this.
- Step 3: `PwSavePass` = `if (sPwPlay == null) return; PwLeave(0, travel ? "travel" : "save"); broken = sPwPlay.Run.Owed + sPwPlay.Run.HalfOwed;`. New partial `PwSaveLost(ref int lost)` called from `PwSaveWarn` only (:907); warn once on `broken > 0 || lost > 0` with `SbCopyText(SbCopyOld(travel))`.
- Step 4: `IdsLost()` = `sCiDangling + sCiUrnDangling`. `TakeLost` = delta of `Run.LostRefs` plus delta of `sCiDangling + sCiUrnDangling` (covers page-in losses via `CiReattach`, CloudedIdentity.cs:152/:160; take the baseline at `PwPlay` creation; `CiMarkClear` zeroes the counters on load, so reset the baseline in `PwWorldLoad`). Nothing when `sPwPlay == null`.
- Step 5: tests and `adapter.ts` wiring rows: with switch 0 `sPwPlay == null`, so `PwWaitMs`, `PwSavePass`, `PwSaveTake`, `PwSaveLost` do nothing; `PwBegin` has one call site under `PwOn()`. Failing-first: 3 failures then out of play (WaitMs 0, listed); 3 failures in play (`Begin` "marked", WaitMs > 0); `TakeLost` with a `Port.IdsLost` that counts in `Reattach`; `Whole` clears the mark. Mutants in `adapter.ts` for each.

## Then
pagewriter (`run.ts`, `adapter.ts`) with the full mutant list, savebarrier, savecomplete, recloud, householdexempt, ts3fixes compile EA 1.69 (`game-copy/assemblies-ea169`) and Steam 1.67 (`game-copy/assemblies`), absolute `TS3_REF_DIR` into the main checkout. One heavy job at a time, 30 min, rc 124 = no verdict. No asi build, selftest-all, gate or game run.

---

# Page writer join: take fixes merged, wiring NOT done (context limit, 2026-12-31)

## State
- `merge/pagewriter-join-1231`: merged `bugfix/pw-take-review-1231` a2063a624b into 8e4c7e00e5, no conflicts. Nothing compiled or tested on the merge. No source wiring yet.

## Wiring to do (contract: docs/handoff/pw-take-review-1231.md)
1. `CloudedPwAdapterCore.cs`, class `PwPlay` (~line 297): `public long WaitMs(ulong lot) { Hold h; long ms = Run.WaitMs(lot, false); if (mHold.TryGetValue(lot, out h)) ms = Math.Max(ms, h.Until - P.LiveMs()); return ms; }`
   and `int mLostSeen; public int TakeLost() { int n = Run.LostRefs - mLostSeen; mLostSeen = Run.LostRefs; return n; }`.
   Remove `Mended` from `IPwPort` (line 39), `PwAdapter` (264), `PwPort` (`CloudedPwAdapter.cs:105`) and the test `Port` (`PwAdapterTest.cs:46`).
2. `CloudedPwAdapter.cs`: `static long PwWaitMs(ulong id) { return sPwPlay != null && PwOn() ? sPwPlay.WaitMs(id) : 0; }` (`sPwPlay` first: with the switch never on, no `pw-own switch` log line appears from `RcOut`).
3. `CloudedFrozenPageOut.cs:345`, first line of `RcOut(id, sliced)`, before `CxDrain`: `if (PwWaitMs(id) > 0) return "recloud: REFUSED own page pause lot=0x" + id.ToString("X16");`
4. The save part is not implemented at all: `static partial void PwSavePass` (`CloudedSaveBarrier.cs:903`) has no body, so a save or trip pays nothing today. In `CloudedPwAdapter.cs`:
   `static partial void PwSavePass(bool travel, ref int broken) { if (sPwPlay == null) return; PwLeave(0, travel ? "travel" : "save"); broken = sPwPlay.Run.Owed + sPwPlay.Run.HalfOwed; }`
   (`PwLeave` already does the `Abort` and the owed log line.)
5. Lost refs: do not count them in `PwSavePass` (the settle passes at `CloudedSaveBarrier.cs:921` drop the number). Add `static partial void PwSaveLost(ref int lost)` (body `if (sPwPlay != null) lost = sPwPlay.TakeLost();`), call it only from `PwSaveWarn` (:907), and on `broken > 0 || lost > 0` call `SgNotice(text + SbCopyText(SbCopyOld(travel)))` once, with a lost-link text when only `lost > 0`.
6. Tests: `PwAdapterTest.cs` for `WaitMs` (in play: `GateNo` set gives a pause of 10000; hold: make `Port.OutOfPlay` settable, refusal at open gives 40000) and `TakeLost` (make `Port.IdsLost` count in `Reattach`; two save aborts then `TakeLost() == 1`, then 0). `adapter.ts` wiring rows and mutants for switch 0: `RcOut` refuses only through `PwWaitMs`; `PwWaitMs`, `PwSavePass`, `PwSaveLost` do nothing while `sPwPlay == null`; `PwBegin` has one call site, under `PwOn()` (`CloudedRecloud.cs:1953`).

## Answers from code
- Q3, FINDING (not changed): in play the pause is `10 s * n^2`, capped at 360 s (`CloudedPwTake.cs:68`, `:530`), and repeats without end. EA's writer is never used: `CloudedPwTake.cs:165`, `:194`; `OutOfPlay()` is hard-wired false (`CloudedPwAdapter.cs`, `PwPort`); `CloudedRecloud.cs:1953-1968` has no fallback. So a lot whose take always fails is never clouded while the switch is on. The 40-640 s `PwPlay` hold needs `EaWrite` and so does not happen with `OutOfPlay()` false. Proposal (Rodney decides, against "EA never asked in play"): after 3 failed takes of a lot, leave our writer off for that lot and let the normal re-cloud path (EA's writer) take it, at the next loading screen or save if the in-play freeze is not acceptable.
- Q4: job and school case is covered for the take's own reattach: `CiAttach` fails when `CareerLoc` is set or has no match (`CloudedIdentity.cs:852`), the ref is dangling (`Core.Reattach`), `sCiDangling` rises (`CloudedIdentity.cs:828`), `mLost` gets the lot and a save or trip counts `LostRefs` (`CloudedPwTake.cs:559`). An object id not back yet stays held and is warned about as owed.
  NOT covered: (a) urn refs: `PwPort.IdsLost` returns only `sCiDangling`, not `sCiUrnDangling` (`CloudedIdentityUrn.cs:314`); likely fix `return sCiDangling + sCiUrnDangling;`. (b) refs lost at a later page-in of an own-written page (`CloudedIdentity.cs:152`, `:160`) do not pass through the take (same as for EA-written pages).

## Then
pagewriter (`run.ts`, `adapter.ts`) with the full mutant list, savebarrier, savecomplete, recloud, ts3fixes compile for EA 1.69 and Steam 1.67 (absolute `TS3_REF_DIR`). One heavy job at a time, 30 min limit, rc 124 = no verdict. No asi build, selftest-all, gate or game run.
