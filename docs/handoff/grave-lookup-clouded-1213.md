# Handoff: grave lookup while the lot is out (2026-12-13)

Branch `bugfix/grave-lookup-clouded-1213`, from `bugfix/errortrap-cloud-compat-1213` (0d2456e67). WIP: code written, **not compiled, no test run**. Stopped on the context limit.

## Read (verified in source)
- MasterController `Sims/Basic/FindGrave.cs:76` and `Town/ReconstituteTheDead.cs:46,69` end in NRaas Common `Helpers/Urnstones.cs:202` `CreateGrave`. It asks NRaas's own `FindGhostsGrave` (`:94`, a scan over loaded urns), then `PrivateCreateGrave` (`:336`). That one calls `GlobalFunctions.CreateObject` and `SetDeadSimDescription`, never EA's `Urnstone.CreateGrave`. EA's `FindGhostsGrave` is only asked in the first loop of Reconstitute and in the Find Grave test, so a hook on EA's methods alone is not enough.
- NRaas Common is compiled into each NRaas mod, so each assembly needs its own hook class (as in `CompatResolve.cs`).
- `sCiUrns` (lot to urns) and `sCiHeld` (dead Sim id) know every grave that a re-cloud took out. They are not saved and need not be: lots re-clouded in a session are left out of the deferred list (`CloudedSaveLoad.cs`, "re-clouded") and load whole. Graves born out stay loaded (`kCloudedKeepUrns`). Urns in an inventory are skipped by `UrnDecide` and stay loaded.
- Graves of the household's dead, or of Sims related to the household, never go out (`UrnDecide`).

## Built (not compiled)
- `GraveLookupCore.cs`: `Decide`, `Refused`, `NewWindow`, `Line`. `GraveLookup.cs`: EA hooks (`FindGhostsGrave(ulong)`, `CreateGrave` with 4 arguments), NRaas hooks (20 slots), `GlReal`. Switch `kCloudedGraveLookup` (on, needs clouding live and `kCloudedStableIds`). Calls: `Fixes.ApplyTuned`, `CloudedBorn` world load, `build-fixes.ts` tuning.
- Refused: no grave returned and none made. Reasons: save-running, travelling, page-in-running, lot-unknown, page-in-failed-before, time-budget (2 s of page-ins per 10 s), page-in-failed, not-bound, page-out-running. One log line per Sim until the reason changes.

## To do
1. Steam compile. Check the visibility of `CbPageIn`, `CiUrn`, `sCbChecks` and the `using` list.
2. `tools/selftest/gravelookup` (model: `tools/selftest/errortrapcloud`) with `// mutant:` markers: grave out, grave in, no grave (EA makes one as always), page-in not possible, save running, clouding off, time budget, lot in with the urn gone, wiring lines.
3. `selftest-all --changed` at low priority, after the other agent's full run (waitfor tool).
4. PLAN.md, fix ledger, docs/index.md, docs/370 sec. 229.2 (the code comments already point to it), docs/51: close I-1213-26 once the tests pass, and add the two inferred points below.

## Inferred, to check
- Right after `CbPageIn` returns, the urn object can be found by its id and `CiUrnsReattach` works before the script start of the lot. If not, the lookup answers `not-bound` and the normal check gives the grave its Sim a few frames later.
- `GrimReaperSituation.cs:678` uses the result of `CreateGrave` without a null test. It can only be reached with a refused lookup for a Sim that dies while its own older grave is out; not seen possible, not proven.
