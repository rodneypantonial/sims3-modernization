# born-fixes-1231 handoff (context cap)

1. Born clear before Mark: confirmed shape (CloudedBorn.cs:800-809, CloudedHouseboats.cs:365-378). Done: refusal logs only. Clear not moved:
   Mark(1) refusal not reachable (RowsFit, Mark(0) gate); CbStateMk throw and Mark(2) write failure stay possible; success clears the same
   objects from the still loaded lot (docs/370 line 5918). Open for Rodney: class B one-shots cleared at the first-visit mark do not come back.
2. `sCbListOwed = false` before `CbListOpened` (CloudedBorn.cs:585): not looked at.
3. Unattached urn (CloudedBornUrn.cs:341-368): confirmed any urn, household's own too, is left out if attach fails (null proxy :286,
   AttachObject throws twice :292-307, stuck, or restore failed with p.Back :354). BuMayDestroy guards destroy only. Old save copied or renamed first.
   No code change. Next: check whether p.Back + Failed leaves the page-in urn in the world without its description (:242-255).
