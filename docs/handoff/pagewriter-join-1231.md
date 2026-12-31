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
