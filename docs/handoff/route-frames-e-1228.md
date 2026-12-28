# Handoff: route-frames-e-1228 (branch bugfix/route-frames-e-1228, base 5b295e701)

Leftovers of the route-frames fix (groups A and B). Not run in game, not merged; needs a fold with A and B.

1. `LiveMeta` (AutLive.cs): fixed. The frame holds a `SaveHold` number (token on the pooled `LiveSearch`, no wrapper object) across
   `Simulator.Sleep(0)` and the game's B13 (`MetaOrig`, which also yields). Helpers that never sleep read the record; `finally` drops the
   token on every exit. `BestScores` and the dry snapshot moved to fields of `LiveSearch`. Record gone (a load) = the game's own search.
   `waitinglocals` strict list now has `::LiveMeta`; the old body fails it (locals `LiveSearch`, `Request`, `AutLiveCore.Heap`) [verified].
2. `CsHonk`, `CsSkip` (Batch589Logic.cs:407-408): no change. They only call `DoCarpoolPickupAndDropoff::Honk` (sound start) and
   `CheckIfSimShouldSkipCarpool` (land-connection checks through `StreetParking::ParkingIsOnSamePieceOfLand` and
   `Terrain::ArePointsConnectedByLand`); no `Simulator.Sleep` or route plan in those (EA 1.69 IL, Sims3GameplaySystems.il) [verified in
   IL; that the engine call `World::ArePointsConnectedByLand` does not yield is inferred]. So no frame of ours is on a saved stack there.
3. `SemRoutable(RoutableCacheHook, ...)`: kept. Its only callers are `RoutableCacheHook.RoutableCheck` (FewerPlans.cs:89-96) with `this`,
   so the saved stack already names the class as that caller's method class: another parameter type removes no name from a save. It would
   also change the method's signature for older saves. The value is the game's `Sim`. Same for `LiveMeta(AutMetaHook h, ...)`: the class is
   already the class of `MetaHook` below it, and `MetaOrig` needs that type.

hookbodies: PASS with no new allow.txt line (LiveMeta is not a compared hook body) [verified].
Tests (singly): build 1.67 and EA 1.69 refs, waitinglocals, hookbodies, saveaudit, householdexempt, autlive, autshadow, autqueue,
autonomyfix, savehold PASS. oldframes FAILs 2+2 rows (`CbTask.Simulate@v0.3.6`, `FarthestHook` closure `b__3a4@v0.3.6`): neither is in a file
this branch touches, so taken as inherited from the base [inferred, base not run]; open. No selftest-all, gate or game run.
