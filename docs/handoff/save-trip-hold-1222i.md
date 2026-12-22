# Handoff 9: save-trip-hold-1222 (context cap)

## Done (saveaudit run.ts: 122 PASS, 0 FAIL)
- Item 3: `buStubs` IsPlayerDesc now answers true for a null household; new case with a disposed record.
- Item 4 confirmed: `BuReattach` / `BuLastTry` called `Fixup()` on a disposed record (it sets the record valid again)
  and could count it repaired (9636). Now `BuDisposed` (no household, invalid, no genealogy) skips Fixup in both,
  keeps the urn, logs `bornurn: trip home record disposed, not repaired, urn kept` and counts 9637.
- Test-only ops `CloudedBornCheck("urnbreak"|"urnmend")`: one parked urn is not restored (never the active household's).
- ts3fixes NOT rebuilt or registered. Queue NOT touched. Code changed since e75e8e3027: CloudedBorn.cs (op),
  CloudedBornUrn.cs; needs a delta review.

## Left
1. Build ts3fixes, register `ts3fixes.package.save-trip-hold-1222c` (lineage save-audit-1222, --no-repin), repin only this queue.
2. Repro `save-trip-hold-sv` + queue logRequire, game 2 in SV before the trip:
   - (a) `reflect_call @sim.Household.AllActors[1].Kill ["Electrocution"]` (index 1 may be the active Sim: check; one member = HOLLOW),
     read its `SimDescription.SimDescriptionId` first, wait, then `urnsref`; `urns` after the trip must be equal.
   - (b) `hold`, `urnbreak` (mustMatch `testbreak urn=0x`), `save_game Repro-TripHold-1222` three times (1st refused,
     2nd written, 3rd copies the 2nd); `save_hash` after the 2nd; extend save-hash.ts `save_check` with `keep:<label>`:
     a `<name>.sims3.keep-*` folder whose hashFolder equals the label. (Trip-home copy itself stays unstaged.)
   - (c) `travel_vacation {world:egypt, days:5, cost:1000}` without `until`, funds before/after, then `urnmend`, `unhold`.
     Unverified: that the hold refuses here and the harness does not re-send the trip.
   - (d) `reflect_call @sim.SimDescription.VisaManager.GetDaysSpentInWorld ["Egypt"]` before and after.
   - (e) HOLLOW: needs a build (harness op putting a dead NPC urn on a born vacation lot and disposing its record).
   - logRequire candidates (copied from source): `travel-hold: board refused by the hold`, `travel-hold: travel cost refunded `,
     `bornurn: trip check, parked [0-9]+ not attached [1-9]`, `save-guard: full copy before the write kind=`,
     `save keep: full copy of the old save made` (native), `travel-hold: go travel tries=`, `travel-hold: board ok `,
     `travel-hold: visa days held back entries=`.
3. Item 5 not started: PLAN.md, "trip home urns" ledger row, travel-save-hold-1213.md section 7: ownerless delete is
   unreachable with EA's code (Dispose nulls the household, unknown = household); the urn is kept.
4. Queue dry-run.
