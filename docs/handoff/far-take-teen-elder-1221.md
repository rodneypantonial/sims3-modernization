# Handoff: far-take teen + elder NPCs (FS-16), 2026-12-21

Branch `feature/far-take-teen-elder-1221`, worktree `C:\ts3wt\far-take-teen-elder-1221`, from
`bugfix/far-claims-tied-wake-1221` @ 0ccaaf3c5. Why this base: newest clouding lane head with the far code (12-21 10:18),
already contains `bugfix/gapb-liveness-farwake4-1220`; `bugfix/gap2-rerun7-1220` only adds 4 festival-queue commits
(no far-take code), so it is not needed here.

Status: analysis done, NO code yet. First agent stopped at its context cap. Decision by Rodney 2026-12-21: far-take also
takes TEEN and ELDER NPCs; children stay refused, Medical / LawEnforcement stay refused.

## Where the change goes [verified, read]

- One predicate gates every take, hold at load and hold at save: `Ft4HumanAgeOk` (`mods/ts3fixes/src/FarSimT4.cs:63`),
  wrapped by `Ft4AgeOk` (+ occult rule). Callers: FarTake.cs:125/280/449/485/499, CloudedTeleportGate.cs:361,
  DirectSave.cs:195, UnloadDesim.cs:469, FarReproChecks.cs:115, FarOccultCheck.cs:91, FarSimWho.cs:31, Liveness.cs:307,
  FarSimT4.cs:261 (`T4.MustWake` ageOk: a held Sim that stops passing is rebuilt by the frame) and :310.
- Plan: `Ft4HumanAgeOk` = YA/Adult, or (Teen or Elder) when switch `fartakete` (name to confirm free) is on. Default ON
  (clouding feature rule). Keep the career rule `Ft4CareerOk` (FarSimT4.cs:66) unchanged.
- Counters: reserve 4 slots via `tools/registry.ts` / ts3-agent-merge skill: teen takes, elder takes, teen returns, elder
  returns (+ optional refused-by-reason if a case below gets a refusal). Count takes where FarTake.cs accepts (line ~125)
  and returns in `Ft4Ops.Forget` / rebuild path (FarSimT4.cs ~70-125).
- Census: FarTake.cs:485 `CensusWhy` "age" reason; add teen/elder split so the Sunset Valley far-away job
  (offered 18, age refusals 12, career 4, eligible 2) shows the gain.
- Docs to update: FarSimT4.cs header comment (":38 elders (P6) and teens never demoted" becomes switch-dependent),
  docs/355 §8.7 row "Never demoted" (line 547) and "Frame rebuild" (548), docs/349 P6 row, new doc (reserve number) +
  docs/index.md line, PLAN.md, fix ledger.

## What breaks for teens and elders, and the handling

| Case | Finding | Handling |
|---|---|---|
| Elder death by old age | `AgingManager.AgeTransitionWithoutCake(AgingState,bool)`: Age==Elder, not ghost, `CreatedSim == null` -> nobody is killed, only `CancelAgingAlarmsForSim` runs: the elder becomes immortal [verified, IL ea169] | The death alarm ("The Cake is a Lie and Then You Die", AgingManager day pass) is `AlarmManager.Global.AddAlarm(..., owner = SimDescription)` [verified, IL]. FS-8 Hook A (`FhsDue` -> `Ft4DueNote` owner SimDescription -> `Ft4DueWake`) rebuilds a held record before EA fires it; `FhsAny()` includes `sFt4.Count` and `ClwAny()` [verified, FarHoldSims.cs:73, :118, :167]. So covered when `farhold` is on. Add a selftest + a must-be-0 counter: elder held with no Sim when its death alarm fired (check in the wake path), and a belt: refuse an elder when Hook A is not patched (`!sFhsRead`) with a counted reason |
| Teen / elder age-up | same alarm path, non-elder goes to `AgeUp.Execute` with no Sim (EA's own path, docs/349 §2.2) [verified IL branch] | covered by Hook A wake; teen -> YA stays eligible |
| School | `School extends Career` [verified IL]; school alarms are description/occupation owned (docs/349 §2.2, School.cs:1311-1436); `Ft4DueNote` maps an `Occupation` owner to `OwnerDescription` | Hook A wakes the teen before go-to-school; EA runs the day as vanilla [inferred: same path as adult careers] |
| School bus / carpool | pickups are interactions pushed to a live Sim after the go-to-school alarm (docs/939 §1) | covered by the wake above [inferred] |
| Curfew | `Police.CurfewCheck` loop reads live `Sim` objects (`EnforceTeenCurfew` is a Sim method) [verified IL around Police] | a teen with no Sim is like any never-instantiated townie teen: no curfew [inferred] |
| Prom (M1) | `PromSituation.PushAllNpcTeensToLocationOneShot` instantiates every teen with no Sim (docs/349 M1) | P4 ("built by another path") drops our record and destroys our placeholder; verify P4 also clears a clouding take (`sUhNoPh`) record. Alternative if not: wake all held teens at prom start (counted) |
| Parent links, genealogy | description-level | nothing to do [inferred] |
| Pension (Retired) | paid to household funds with no Sim (docs/349 §2.2, Occupation.cs:3827-3839, not re-read) | nothing to do |
| Walker | TS3 has no walker object [inferred] | none |
| Ghost elders | `AgeTransitionWithoutCake` ghost branch needs `CreatedSim` for return-to-grave | already refused by the occult rule? check `FwOccultOk` covers `IsGhost`; if not, refuse ghosts |
| Pregnancy | P7 FsExcl already | unchanged |

## Next steps

1. Reserve counters + doc number (registry.ts), switch name, add to the switch list/ini the same way as other far switches
   (grep `farsimt4` in mods/ts3fixes and the ini templates).
2. Code: predicate, counters, census split, belt refusal when Hook A is missing.
3. Selftest: extend `tools/selftest/farsimt4/FarSimT4Test.cs` (pure predicate moved into FarSimT4Core.cs so it is
   testable: age x switch x career).
4. repros.json entry + trigger action (force a teen and an elder NPC far on Sunset Valley, return on approach) + queue
   with `gateBranch`, regexCases; dry-run.
5. Build ts3fixes, register `ts3fixes.far-take-teen-elder-1221` (lineage), selftest-all incremental, gate-check
   `--base <last gated sha>`, push dev, chain with one autoshare `--after` running chains, PR #3 comment.

ildasm (portable, nuget, allowed per Rodney 12-14): `C:\ts3wt\_x\ildasm\pkg\runtimes\win-x64\native\ildasm.exe`; IL dump
of ea169 Sims3GameplaySystems.dll at `C:\ts3wt\_x\ildasm\gs.il` (scratch, never commit). Runs still alive: none.
