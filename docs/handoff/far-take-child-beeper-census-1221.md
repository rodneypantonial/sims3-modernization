# Handoff: far take children / beeper, census build (2026-12-21)

Branch `feature/far-take-child-beeper-design-1221`. Stopped at the context cap before any code. Nothing runs.
Decisions recorded in docs/1041 §16 (incl. Rodney's changed answer 2: classmate friends taken with wake on demand).

## Build (census only, no behaviour change)
Switch `farcost` (OFF by `SwDefault` default; do not add to any shipped ini). New files:
- `mods/ts3fixes/src/FarCbCensusCore.cs` (pure): grade drift (`Drift(prevPerf, prevDay, perf, day)`, skip delta < 0.05 day,
  sums n / signed / abs), fire-without-Sim exact match (`LawEnforcement.ReportsCallback` + the three `School` work-day
  handlers; read their names in `game-copy/il-ea169/cls/Career.il`, School inherits them), saturating int add for us sums.
  Test `tools/selftest/farcbcensus/{run.ts,FarCbCensusTest.cs}` (template: `tools/selftest/levelpin/run.ts`), add to
  `tools/selftest-all.ts` list next to `farcareer` (line ~281).
- `mods/ts3fixes/src/FarCbCensus.cs` (partial Fixes):
  - op `cloudedborn farcbcensus` (dispatch next to `farcensus`, `CloudedBorn.cs:2910`), returns `REFUSED farcost off`
    when off. Walk as `UhCensus` (`FarTake.cs:455`); for an NPC whose `CensusWhy` is `age` and who is a human Child,
    re-ask `UD.CensusWhy` with ageOk = `FwOccultOk(d)`; if `eligible`, count child-take plus flags (independent):
    classmate (`d.CareerManager.School.Coworkers` holds an `IsPlayerDesc` desc and `Relationship.Get(..)` AreFriends),
    schoolModded (`School.GetType() != typeof(School)`), daycare (any active-household desc `Occupation is Daycare`),
    service (`Services.AllServices` any `IsAnySimActiveOnLot(d.LotHome)`). For `career`: re-ask with careerOk true,
    count Medical / LawEnforcement and page-running (reflection `Occupation.mIsSpecialWorkTime` (family) and
    `mPunishForMissingWork` (private on Medical / LawEnforcement)).
  - wake estimate: household children with a School; sum of far-eligible classmate friends in their Coworkers; walk
    `AlarmManager.Global` queue as `FhsCount` (`FarHoldSims.cs:283`, needs `sFhsRead`) for owners = candidate desc or
    Sim, due within 24 sim hours, counted by `FhsCbName`, split list / wake; top 8 names in the line.
  - grade: live NPC children with School, `Performance` per id stored at first call; second call prints perDay.
  - cost (switch on only): wrap `Ft4Frame` call (`FarSimShadow.cs:256`), `FcTick()` (`UnloadDesim.cs:537`),
    `FhsDue(this)` (`FarHold.cs:62`), body of `FcSettle` (`FarCareer.cs:241`) with `CbNowUs()`; counters 9651-9654
    (us), 9655 settle calls, 9656 cost frames; held sum/max (`sFt4.Count`) in statics; line gives ms/s over real time
    since the first measured frame.
- Registry: 9651-9656 used by the census (rest of 9617-9656 stays reserved, design). Update docs/registry.md row.

## Then
1. Build EA 1.69 (managed build scripts), register `fixes.far-child-beeper-census-1221` with `--lineage`.
2. repros.json `far-census-sv` + Bridgeport twin: set `farcost` 1, recloud NPC homes (ts3agent), `farcbcensus`,
   idle 10 min at speed 3, `farcbcensus` again, `farcensus`; regexCases for each regex.
3. Queue `far-child-beeper-census-1221` (RUN FIRST, `gateBranch`, `gateWaived` test-only), dry-run, chain `--after`
   the newest `probe-out/queue/chain-*.log` with autoshare.
4. Static check: player phone / visit invites reach the far drop (docs/1041 §16.1 last row).
5. selftest-all (incremental), gate-check `--base` = last gated sha of this branch (not master), push, PR #3 comment.
Teen-elder lane not needed for the census; the take build rebases on it later.

## Added 12-21 (Rodney): reflect-failed
Census counts slot 9624 per failed field lookup and logs `farcbcensus: reflect failed <Class>.<field>` once per field
per session (HashSet of "Class.field"). Covers every row of docs/1041 §16.2 (also the existing `sFhs*` and
`mSimDescription` lookups: check them for null at census time). Goal 0; a miss gets a managed fallback, no native.
So census counters: 9624 reflect failed, 9651-9656 cost (handoff above).
