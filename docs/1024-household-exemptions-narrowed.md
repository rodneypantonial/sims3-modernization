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

## hh-lint false hits (F4, 2026-12-22, branch `duet/hh-lint-noise-1222`, tools only, no game run)

Asked by the Alienware (PR #3 task list, item 4), on condition that the noise still reproduces first. Full-tree run, both before and after:
`node tools/hh-lint.ts --base $(git hash-object -t tree /dev/null)` (every line of tracked mods/native .cs/.cpp/.h counts as added).

- **Reproduced on master `c24905ed4`:** 258 hits, 171 site + 87 creep, the same numbers as Duet's 12-21 scan. False site classes seen again: words in
  trailing comments (StandWait.cs:248, StandWaitLocked.cs:105), strings and switch-name lists (PatchHandlers.cs:153, Batch582cChecks.cs:71,
  CheckLiveMap.cs:751), switch constants (Instantiator.cs:167, Fixes.cs:2520), `World.SnapToFloor` height queries (RouteRelax.cs:105,
  SpawnerMapTag79.cs:113), `savewrite.cpp` save-phase timing names (17 hits there, e.g. :159 `SaveWriteResolve`, :171 `SaveWriteText`), and
  exemptions in a scope helper more than 30 lines away (CrowdPort.cs:280 via `CpScope`, UnseenFallback.cs:1748/1853 via `UfWhy`).
- **Fixes in `tools/hh-lint.ts`:** (a) `blankCode` blanks `//` and `/* */` comments, normal and verbatim strings and char literals, line numbers
  kept; site and exemption words match only code (an exemption named only in a comment or string no longer counts: stricter). (b) `siteWord`: a
  site word starts at a word or camel-case boundary, never inside a `kName` switch constant; `SnapTo(?!Floor)`; the save kind is
  `SaveWrite(Hook|Orig)` (the write and its trampoline), not the timing names. (c) `SCOPE_HELPERS` (explicit list: `CpScope` in CrowdPort.cs,
  `UfWhy` in UnseenFallback.cs): the site's own method (brace scan, innermost) calls the helper directly or through one same-file method, and the
  helper's body or one same-file callee holds the exemption token. Not by distance; `UfWhyCut` is left off on purpose (household line cut).
  Creep keeps its kind words on the raw window (comments name the kind there); only its exemption token must be code.
- **After:** 138 hits, 52 site + 86 creep. Site: (a) removed 94, (b) 22, (c) 4; one new true kind word: apex-test.h:81, a C++ line starting
  with `*(LONG*)` that the old comment-line skip hid. The 52 left all name a real teleport or the save write: 29 EA teleports kept in EA bug
  fixes or our hooks on EA's teleport interactions (Batch582c/d, Batch589, GenieBanish, ServiceLeave, SituWatch, InUseDirect, FollowVeh,
  CheckLiveMap, Fixes.cs:279), 8 in ts3agent test handlers (DanceFloor, Repro), 14 the `[SaveWrite]` hook itself in native code (savewrite.cpp,
  its selftest and Apex hand-back, install call; native `HhExempt` is gone, so only `hh-allow` can clear them), and CrowdPort.cs:214, the
  definition of `CpRhTeleport` whose caller is gated. Each needs an `hh-allow: <row>` line or a rule decision, not a narrower lint.
- **Creep** (vs `docs/data/hh-audit-1217`, exact file:line, data unchanged): 86 = 23 KEEP (14 teleport, 5 fake, 3 save, 1 plain) + 15 NA +
  17 REMOVE + 31 unclassified (one comment-only token gone: ts3native.cpp:3403). No safe lexical rule for the KEEP/NA rows (NA are labels and
  counters, KEEP sit beside soft words with no teleport word in 30 lines): left for the Alienware (hh-allow lines citing the row, or reading the
  audit rows by file:line, which drifts as lines move). StairDup82.cs:115/139 (and :170) still FAIL as creep.

**Pre-mortem:**
- The brace scan mistakes a block for a method (lambda, initializer, keyword): keywords, `new X(...) {` and `.X(...) {` are refused; a wrong
  span only matters when it calls a listed helper, and the innermost span is used, so the error makes the lint stricter, not looser.
- A listed helper is changed to drop the household line: the self-test checks every `SCOPE_HELPERS` entry in its real file and fails.
- A site method calls `UfWhy` or `CpScope` for another Sim than the one it moves: the helper rule passes it. The rule only says the method asks
  the scope question; a reviewer still reads the site. Kept to one same-file hop to keep this small.
- An unusual literal (C++ raw string, digit separator `1'000`) would derail the blanker: none in the tree today (grep 2026-12-22); add the case
  when the first one lands.
- Creep still reads kind words from comments, so a comment "no teleport" beside a new exemption hides it (unchanged from L8).

**Static review:** diff read against `c24905ed4` (tools/hh-lint.ts only, plus this section, PLAN line, fix-ledger row, mutation record); no
game, mod, ini or save path touched; `lintHousehold(path, lines, added)` keeps its signature, so gate-check row 5 needs no change. Self-test:
34 new asserts (each fix's false hit gone and true hit kept, helper depth, list, verification, other-file helper, local function, if-block,
Allman definition line, StairDup82 shape, real-tree helper check). Mutation: 56 markers (34 old, 13 retargeted to the new code text, 22 new),
56 killed, 0 survived.
