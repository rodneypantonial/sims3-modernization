# Handoff: clouded other Sims, package S (2026-12-28)

## Base for R, V, M
`6e82d30a55801b6e33bbbd3cbce12a4349065755` (compiles on 1.67 and 1.69, not run in the game).
Own files: R `CloudedOtherSimsRole.cs`, V `CloudedOtherSimsService.cs`, M `CloudedOtherSimsMover.cs` and `CloudedOtherSimsTied.cs`.

## Uncommitted in the worktree (context cap reached)
`tools/selftest/cloudscope/`, `tools/selftest/othersims/` (both ok, with mutants) and this file. Commit them first.

## Rules for the builders
- A method that cannot prove that the body goes away answers `OsHold(type, "body would stay")` in its Ask. A Leave that returns
  false logs `act=failed` and the lot stays loaded.
- `kCloudedOtherSimsHold` holds whole types; `service` is one type and is held by default. Holding one service kind (butler) by name
  is not built: V adds it in its own file, or S extends `HeldBack`.
- Agent: `reflect_call Ts3Fixes.Fixes.CloudScopeCheck <sim hex>` and
  `reflect_call Ts3Fixes.Fixes.OtherSimsCheck "ask <sim>"`, `"lot <lot>"` or `"services"`.

## Corrections still to write into docs/12392
1. Sections 4.1, 4.2, 4.7 (coordinator's EA read): `EndService()` does not make the worker leave, it sets `mDestroyWorkerOnExit` to
   false. The body goes only through `Service.OnAssignmentFinished`, and only for a worker in the NPC household, `DeathStyle` 0, not
   socializing. Any other worker would stay without a service: hold. The butler is held until its recurrence is read.
2. Section 1.2 row 8 [verified, EA 1.69 S:1292501, S:552485]: EA puts urn ghosts (`GhostSpawn`) and lamp genies (`CreateGenie`) in the
   NPC household. Row 8 would call them "other household". The code treats the NPC household as no household for a dead Sim or a genie.

## Left
- Results of `householdexempt`, `waitinglocals`, `hookbodies` (were running; new sites may need rows in `sites.json`).
- Rows for the two new selftests in `tools/selftest-all.ts` (`CSC`) and `tools/selftest-pure.txt` (`PURE`), next to `visitorcount`.
- PLAN.md row, docs/51 entries of section 11, queue, regex cases, build registration, gate.
- The slot rule in `OsLeave` refuses every Sim in a slot, so the 120-minute resets of 5.2 (vehicle, rider, carrier) cannot start.
- `OsOnlyInitialItems` passes only an empty inventory; the items of `SeedNPCInventory` are not listed.
- "Same call" is not closed for death (`KillSimExecute` sleeps after `Remove`) and `NeighborAdoption.FinishAdoption` (a sleep before `Add`).
- Request to the owner of `CloudedRecloudTrigger.cs`: no page-out while `OsLeavingHolds(lot.LotId)` is true. `VcAsk` calls
  `OsAsk(s, lot, carriers)` for a Sim it does not handle and `OsLeave(s, lot, answer)` on `kLeave`.
