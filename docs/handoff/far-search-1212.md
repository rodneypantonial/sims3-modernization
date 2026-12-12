# Far-Sim must-fixes 2 and 5: opportunity search and occults (2026-12-12, WIP)

Branch `bugfix/far-search-1212` from `merge/integration-1212d` @e8593fa72. Written only: not compiled, no selftest, no game run.

- **M2** `FarSimSearch.cs` / `FarSimSearchCore.cs`, switch `farsimsearch` (off), counters 9256-9265. Hook on the 5-argument
  `SocialComponent.FindSimsOfRelationshipType`. Away Sims come from `FqSource`; the unload stub adds its own source to `sFqSources`.
  A Sim named by an accepted household opportunity does not go far (`FqOppTie` in `FsExcl`'s tie rule, same switch).
- **M5** `FarSimWho.cs` / `FarSimWhoCore.cs`, switch `farsimoccult` (off = occults refused), counters 9266-9288, inside `Ft4AgeOk`.
  Second `cloudedborn farstate` line: refusals per reason, with `timedBuff` and `only-timedBuff`.

## To do
1. Compile (likely: wrong or missing `using`, `FullNameUnlocalized`, `sCtSim` access). Slots 9256-9299 are reserved (`fixes-9256`).
2. `tools/selftest/farsimsearch/` (run.ts + test) for both cores; the mutant markers in the cores name this path, it does not exist yet.
3. `householdexempt/sites.json` rows for `FarSimSearch.cs` (`IsPlayerSim(asker)`, `IsPlayerDesc(d)`, `ActiveHousehold` in the check).
4. Repros `farsim-search` (steps of `farsim-fs16-placeholder`, then `FarSimSearchCheck "find"`) and `farsim-search-off` (far off, `"control"`).
5. PLAN.md, fix ledger, docs/index.md, docs/51 entries.

## Open
- Search types not handled: VacationLocal, SimOnSpecificLot, FamilyMemberOfSource, BoyfriendOfSource.
- A build inside EA's search may page a clouded lot in: hitch; whether every caller tolerates it is [inferred].
- The FS-7 park (`farsimt3`, body kept) still takes occults.
- The stub ignores `FqOppTie` and still removes an opportunity's target.
