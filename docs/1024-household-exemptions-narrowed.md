# 1024. Household exemptions narrowed: rule change and site audit (2026-12-17)

Branch `bugfix/household-exemption-audit-1217`. Static audit and code change; NOT RUN in game. Ledger: docs/51 §854.
ADR: docs/adr/0011 (supersedes 0006).

## 1. Rule

Rodney, 2026-12-17: the rule "Household Sims stay untouched" is dropped. Household and selected Sims, and Sims of
unknown scope (they count as household), are exempt **only** from:

- teleports (any position change that skips the walk, unseen-fallback jumps, snap to destination),
- faked results (a value, motive, outcome or state the Sim did not earn by running EA's code),
- paths that change save data (what the save writes, page-out without page-in, de-sim, born-paged descriptions).

Throttles, caps, deadlines, skips, relaxed or unseen routing, cached or worker-computed answers, go-live paths and EA
bug fixes apply to all Sims. The old rule came from the first routing fixes, when confidence was low.

Gone-Sim and born-urn ownership rules still decide who counts as household where an exemption remains.

`[Experimental] HouseholdToo` (docs/271) lifted the exemption only on realistic sites (cached or worker answers, the
exact go-live path) and never on teleports, fakes, cuts or save changes. Those realistic sites lose their exemption
here, so the switch no longer changes anything; the shared predicates (`HhExempt` native, `Fixes.HouseholdExempt`
managed) stay in the code, and the switch's code is removed in a later change.

## Native rows (branch `bugfix/hh-audit-1217-native`, ts3native `0.36.351-hh1217n`, built, selftest ok, NOT RUN in game)

Scope now comes from ts3fixes `KdScopeOp(why)` fed by `UfWhyCut` (managed lane): unseen household = 2, seen household = 3, scope 1 =
unknown / gone / not live only. The native sites below no longer test it.

| Site (file) | Before | Now |
|---|---|---|
| `DsMayTake` (`doorshare-core.h`, `doorshare.cpp`) | household / unknown / selected-Sim command refused (`DS_NO_SCOPE`, `DS_NO_COMMAND`) | takes shared answers for every job; enum slots kept for the counter layout; `[RouteSnap] DoorShareHousehold` DEAD |
| `DoorMemoX` (`hostcalls.cpp`) | memo served to NPC scopes only (`doorgen.exempt`) | every scope; `doorgen.exempt` always 0 |
| FglMemo (`fglprof.cpp`) | memo answer only `HhExempt(true)` false | every scope (`g_fglMemoHhTest` gone) |
| `PccScopeCuttable` (`plancand-rule.h`) | scope 2/3 only | scope 0..3 |
| `NmScopeOk` (`routespeed.cpp`) | NPC routers | every router; `[RouteSpeed] NeighbourMemoAll` DEAD |
| `WxScopeOk` (`worldpre.cpp`) | NPC routers | every router; `[WorldPrecompute] WaterScanAll` DEAD |
| `ArOwnGateOk` (`ts3native.cpp`) | scope refusal unless `HhExempt` | scope part gone (worker runs the game's own IC, exact); prerequisite and guard refusals stay |
| `HhExempt` (native) | shared predicate | removed, no native caller left; `g_hhToo` stays (q 14 to ts3fixes) |

Kept on purpose: `KdExempt` (`plandeadline.cpp`) is UNCHANGED. A KindDeadlines cut aborts the plan into a no-path, and ts3fixes then
runs its unseen-only recovery (teleport, no-retry window): a cut ends in a teleport = a faked result, so household and unknown
scope (0, 1) stay exempt (hard rule: unknown = household) and seen NPC (3) keeps its 2 s ceiling rule. This overrides the lane
session-3 note "unknown scope loses the deadline exemption" `[verified]` in code; Rodney may override.

Counters now always 0: `hhTooLift`, `arScopeRefused`, `wxScope`, `nmScopeMiss`, `doorgen.exempt`. Dead switches for the lane handoff:
`[RouteSnap] DoorShareHousehold`, `[RouteSpeed] NeighbourMemoAll`, `[WorldPrecompute] WaterScanAll`.

Version read-back (for the lane queue): regex `^ts3native 0\.36\.351-hh1217n ` with regexCases
match `ts3native 0.36.351-hh1217n 2026-12-17 15:00:00`, noMatch `ts3native 0.36.350-v035rc1 2026-12-12 13:21:55` and
`ts3native 0.36.351-hh1217 2026-12-17 15:00:00`.

Tests: native `selftest.exe` (blocks Ds, AskLent/DoorMemoX, FglProf, PlanCand, RouteSpeed, WorldPre, own gate rewritten to the new
answers). The `*-host-test.cpp` host builds need clang (not installed here); they include the same test headers the selftest runs.
Mutants (6, each a full native build + selftest): see the gate record. No game run: a correctness queue (BP 10 min, switch
read-back, `scriptErrorsMax: 0`) belongs to the lane build.

## Pre-mortem (native rows)

- A memo answer served to a household Sim is stale: the DmxShadow/NmServe shadow compare turns the memo off for the session on the first mismatch; the 6 mutants (own gate, memo scope, door kind, mode 1 memo, seen-NPC cut, FGL memo shadow) are all killed. [verified]
- A dead switch (DoorShareHousehold, NeighbourMemoAll, WaterScanAll) is read by a stale ini and expected to act: the ini now says it is dead; retire list in the lane handoff.
- Build output committed by mistake (native/ts3native/C): removed from the index; check .gitignore on the next fold.

## 2. Managed site inventory (rows: `docs/data/hh-audit-1217/class*.tsv`, file:line, class, mechanism, switch, reason)

Classified rows (c1/c2/c3/c4 groups, 940 counted): REMOVE 209, KEEP-teleport 81, KEEP-save 48, KEEP-fake 26, KEEP 2, TEST 24, NA 542 (not
an exemption: labels, stats, probes). Applied on the lane: `UfWhyCut` (the household line dropped; `UfWhy` stays for teleports, `HouseholdLine`
in `UnseenFallbackCore.cs`), `SafeUfWhyCut`, and per-site removals in c1/c3/c4. Kept with a reason: PutDownPlace:105 (teleport),
OutfitWaitSaved:70/72 and CompatResolve:370 (persisted alarm = save), VehicleLeaks:333 (still-using not proven), BookCarry:255 (test tooling),
BirthRoute placement (`IsPlayerSim`, a jump). Rodney 2026-12-17: `UnseenOutfitNoSpin` stays ON for household Sims while unseen; `singedreacthh`
stays OFF (new behaviour, not an EA fix).

Dead switches (code no longer reads them; retire at the next fold from Instantiator tuning, harness switch tables and docs): rhskiphhunseen,
bookskiphhunseen, slidehanghh, goalhhexempt (teleport only now), carpetfailmemohh, celebwaitreacthh, autographfanhh, celebimpresshh,
stairwaitendhh, alarmteardown2hh, autonomyfailcooldownhh, stairwaitendhh; native DoorShareHousehold, NeighbourMemoAll, WaterScanAll. Unused
counters: [1049] [1317] [4231] [1395] [1269 household part] [5738].

## Static review (managed)

Diff of `mods/ts3fixes/src` vs the branch base read against §1: every removed line was an exemption outside teleports, fakes and save
paths; the 24 hook bodies whose source changed (tools/selftest/hookbodies/allow.txt, one line each) only lost or moved such a test, they
gained no logic. BirthRoute :221 is a trailing comment word (gate false positive), reworded; the placement jump at :349 keeps `IsPlayerSim`.

## Pre-mortem (managed)

- A Sim asleep in one of the 24 changed hook bodies resets once on the first load after the update (same cost as any hook body change) [inferred].
- A household Sim now gets cuts, deadlines and skips the old code spared: ends in a teleport only where `UfWhy` (not `UfWhyCut`) is still used, so a cut
  never fakes a result for a controlled Sim [verified in the c1/c3/c4 diffs]; selftest `unseenfb` + 6/6 `HouseholdLine` mutants killed.
- A stale ini sets a dead switch and expects an effect: listed above for retirement; harmless until retired.
- Counter slots left unused read 0 in dumps; registry cleanup at the fold.

## HouseholdToo (moved from CLAUDE.md, 2026-12-20)

`[Experimental] HouseholdToo` (ts3native.ini, default 0, docs/271) only ever lifted realistic sites, which no longer have an exemption, and it never applied to teleports, fakes or save changes, so it now changes nothing; its code is removed later.

## Enforcement in code (rules-to-code L8 + L7, 2026-12-21, NOT RUN in game)

- `tools/hh-lint.ts` (`--self-test`): lints added lines of mods/native `.cs/.cpp/.h`. FAIL 1: a teleport / snap / fake-result / save-write line with no `IsPlayerSim`, `HhExempt` or `HouseholdExempt` within 30 lines. FAIL 2 (exemption creep, forbidden since 12-17): an exemption token beside a cap / skip / throttle / deadline / defer / go-live / relaxed / unseen kind and no teleport / fake / save kind. `hh-allow: <reason>` in the window silences a line; the reason is the site-table row. `gate-check.ts` row 5 `household` now calls it and FAILs (was a WARN on cap/skip words). [verified: self-tests, tree-wide scan of the branch diff clean]
- Constant asserts (`hh-lint.ts --consts`, also in `--self-test`): `kSeatSnapHh` default true with the unseen-at-Sim-and-seat text (seatsnap, 11-28); `kWwCap >= 400` (long hard ceiling); no wish edit call in `Cloud*.cs` (household wishes never cancelled, 12-10). Not anchorable in code yet (no constant exists): the 5 s page-in edge wait and the "short snap only after EA's route failed" rule; the memory `household-still-valid-decisions` stays until those two have a constant or selftest. Older household memories (before 12-17) can go (Rodney 12-21).
- L7: `.claude/hooks/rule-review-stamp.ts` (SubagentStart footer; SubagentStop of `ts3-rule-reviewer` parses the last line `VERDICT: PASS|FAIL sha=<sha>` and writes `probe-out/gate/<full sha>.review.json`). `gate-check.ts` row 7 `review`: WARN on a lane, FAIL with `--full-timing` unless a PASS stamp names the head.
- Pre-mortem: lint false positives on words like `cap` in comments inside code blocks or `snap` in unrelated names (tune the word list, use `hh-allow`); a reviewer that omits the verdict line is told once by the stop hook; a doc-only commit after the review changes the head and needs a new stamp.
- Static review: diff checked against this section; no game code changed.
- Mutation and Linux check (2026-12-21, Duet, no game): `hh-lint.ts` 34 mutants killed (window edges, hh-allow scope and reason, every site and soft kind, the three constant asserts on a fake tree), `rule-review-stamp.ts` 24 killed (verdict regex anchors and sha length, FAIL stamps, footer, fail-open, commit check, stamp in the main checkout, end to end in a temp repo); 7 gate-check markers for rows 5 and 7 killed by hand on Linux (its self-check stops earlier here at the Windows-only grandchild assert, so its record needs a Windows run). Tree-wide, hh-lint flags 258 lines of master mods/native (171 site, 87 creep) and would have failed 8 of the last 40 master commits touching mods/native; most are false hits (words in trailing comments, strings, switch-name lists, counter names, `savewrite.cpp` save-phase timing, EA's own teleports copied in EA bug fixes, exemptions in a scope helper more than 30 lines away). Expect `hh-allow` lines or a narrower word list on the first lanes that touch those files. [verified: run-mutants records, hhscan]
## 3. `npcstallend`: 12 sim-hours for household Sims (Rodney, 2026-12-19)

Branch `bugfix/npcstallend-household-12h-1219`. EA 1.69 test PASS 2026-12-19 (test branch `test/npcstallend-stall-hold-1219` @379cb0b76, result commit 7beafb061, PR #3 comment 7857681528): holds forced; NPC ended at 3.2 sim-h (limit 3); household autonomous ended at 12.2 (limit 12); household player-ordered kept, last seen held at 12.79 sim-h. Not tested: Steam in game, natural stalls, ordered holds beyond 12.79 h. The queue gate was waived for `mutant-left` only. The deadline still applies to all Sims. NPC: 3 sim-hours as before.
Household, selected or unknown-scope Sim (`IsPlayerSim`; `HouseholdExempt` is never wider): 12 sim-hours for an autonomous head
interaction, never for a player-ordered one; an unreadable priority counts as ordered. Reason: 8 household cuts in the rc1219
logs, all ordinary autonomous activity (work from home 7, painting 1), none a hang.

Ordered = priority level UserDirected or above, or EA's `InteractionFlags.UserDirected` flag. Evidence [verified, decompiled EA 1.69
`Sims3GameplaySystems`, a local `Sims3GameplayObjects` whose edition was not checked]:
- `PieMenu` creates every order with level UserDirected and the UserDirected flag. `InteractionInstance.UpdateLoop` (fun exit) sets only
  `mPriority.Value` to the minimum; the level stays UserDirected. The flag is never removed from a running instance.
- `InteractionUtil.CreateInstance(trigger, ...)` (used by `TryPushAsContinuation`) copies priority and flags. `PushAsContinuation` with a
  definition takes the head's priority or the caller's, and `SetAsContinuation` copies the UserDirected flag from the trigger or the head.
- Work from home is one instance for all three stages (indefinite, 2 h, 4 h); a 2 h or 4 h stage ends it. Computer posture retries push the
  same instance again. Painting continues with `GetPriority()`. WorkOut and training use `InheritedPriority()`.
- The Autonomous flag is not usable: `PlayCatchObject` pushes its social with `isAutonomous: false` even when autonomy started it, and
  `SocialInteraction.CreateSocialB` raises the partner of an autonomous social to NonCriticalNPCBehavior. The first version of this branch
  read both as ordered and would never have ended them; the level limit is now UserDirected and the flag is UserDirected.
- The `Nick Alto` cuts (7 in the rc1219 EA logs) all read `prio Autonomous autonomous`: autonomy started them, not an order.

[inferred] A child pushed outside the continuation path with a hard-coded Autonomous level (32 call sites create such instances) loses the
order; novels and invention were not read separately and rely on the shared rules above. A script push at UserDirected or above is kept.

Log lines end with `; household|NPC, priority <level>[ autonomous][ userflag], limit <n> h`. Counter 4101 now counts ordered household
interactions kept past 12 h. Between 3 and 12 h nothing is counted or logged and the start time is kept.

## Broken Sim at a save: repair, do not remove (Rodney 2026-12-22)

| Date | Rule | Source |
|---|---|---|
| 2026-12-22 | "No don't remove broken sim. As much as possible, we fix the sim and give it a safe state." | Rodney |
| 2026-12-22 | Never-played NPCs may still be removed as a last resort. | **our reading, not confirmed by Rodney** |
| 2026-12-22 | `recreatelostsim` (`kRecreateLostSim`, DesimSave.cs `DsRecreate`, default OFF, not run in game): when the repair fails, the Sim is built again on its own record. It changes save data (outfits, job, school) of household and selected Sims **without an exemption**. No valid outfit left: changed clothes and, if needed, a changed face, with a message. Job data unreadable: no job, and the save goes on, household Sims included; career and level are kept if they still read; the message says the job was lost; the safety copy holds the old state. No own usable outfit and no clean donor (humans): random non-CC EA clothes for the age and gender, else EA's fixed default, household and selected Sims included, same message (Rodney 2026-12-23). | Rodney (decisions 1 and 2, docs/handoff/lostsim-recreate-facts-1222.md) |
| 2026-12-23 | A broken pet gets the stock non-CC EA outfit closest to the original; nothing is borrowed from another pet; a broken Sim is never removed. Open: the CC check reads only `CASPart` keys, so CC coat patterns (preset XML) or blends (`SimOutfit.Blends`) can still pass `DsPetClean`. | Rodney; open point: rule review |

- `kClearLostNpc` removes only a Sim proven never played: our played set (docs/14 section 8.6) was recorded since the town was a new game, the household is not in it, and no member has lifetime happiness or a visible life event (EA gives both only to selectable Sims). Anything else, or a failed read, keeps the save refused (`ClearNpcCore.History`).
- `DsRepair` (`repairlostsim`, DesimSave.cs, default OFF): Rodney 2026-12-22, "Repair household sims too". It covers NPCs, households played earlier, the active household, the selected Sim and unknown scope. Conditions: no working body, checked right before the repair; for every scope but a never-played NPC only after the safety copy of the save succeeded; own outfit and lot first; removal stays forbidden. Decided, not built yet: at 97f1829e3a the code has none of these conditions (docs/handoff/lostsim-repair-1222.md, section C).
- The played-set stamp (`played: seal`) is written at every save whatever `repairlostsim` says; `clearnpc` needs it. It holds the sim clock and the mark of the saved .nhd; a stamp without a mark, or any other mismatch, means the set is not complete and nobody is removed.
- EA stores no played flag [verified: decompiled `Household` fields]. So a town started before this build never loses a Sim.
- [inferred, not run in the game] `GameStates.IsNewGame` is still true at world load of a new game. Limit: a save made under an older save name without the mod keeps the old set's mark; the trace check covers that.
