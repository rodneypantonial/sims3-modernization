# Handoff: desim return (2026-12-12, third agent, context cap). Code and selftest written, NOT COMPILED, NO CHECK RUN

Branch `bugfix/desim-return-1212` from `merge/integration-1212d` @e8593fa72. Design: docs/handoff/liveness-release-gate-1212.md sec. 5.

## Built (mods/ts3fixes/src)
- `DesimReturn.cs` (new), pure rules `RetClaim` / `RetStep` in `UnloadDesimCore.cs`. Both switches default OFF in code and TUNING_XML.
- `kCloudedDesimReturn` (`clouddesimreturn`): claims (`sDs`) whose Sim is gone go on `sUdRsLater`; `DrTick` replaces `UdReinstateLaterTick`:
  one make per second, oldest first, entry point unseen, home not being clouded or queued, no save, not paused. 3 tries, 10 s apart
  [assumed], then "gave up": the claim stays, so the next save or load still makes it.
- `kCloudedHomesKeepOccupied` (`clouddesimkeep`): `KoHold` in `RcOutIter` (second pass, save-complete, in-play trigger) and in `HlStep`
  before a houseboat unit op. Harness re-clouds are not asked. An out home with a waiting resident pages in, one per 10 s [assumed].
- A Sim EA made ends the claim (`DsBuilt`); the make needs `CreatedSim == null`. Household, selected, unknown: `UdRsDecide` -> `IsPlayerDesc`.
- Counters 9248-9255 (reserved `fixes-9248`): removed, returned, by others, waiting (gauge), gave up, load entries made, home page-ins,
  homes kept. Log line `desimreturn: removed= back= other= gone= waiting= ...` when a value changes; harness op `cloudedborn desimreturn`.
  Per world: removed = back + other + gone (Sims with a home only).

## Point 3: yes [verified in code]
`UdLive` -> `ClearArea(clouded: true)` fades the Sim, counts it as "desim in flight", returns false; `UdLive` then gives the must-load
reason and `CbStep` pages the lot in, without its resident. With `clouddesimreturn` on, `ClearArea` removes nobody on a lot that is
already out; the lot pages in as before, with the Sim.

## Saves [read in code, not run]
No mod data. The claims are memory only. `DsBeforeSave` makes every claim (or direct save arms it) before EA writes, also one that gave up:
the file holds the same Sims as today. After a carry save `DsResumeTick` removes the Sims of out homes again, as today; they then wait again.

## Review 2026-12-12 (second agent): found by reading, fixed, NOT COMPILED
- A clouded home paged in for a resident who is away, dead or has a role: `RetDecide` asks the clouded home last, `UdAway` before each act.
- A Sim that moved out was made at its old address: no home now = dropped.
- One entry that threw stopped the whole return every second: a throw is a failed try of that Sim only (`DrFail`).
- The oldest home that cannot load took every page-in slot: after a request its resident goes to the end of the list.
- `KoHold` kept homes of far-held residents (far-Sim owns them) and of away residents loaded for good: both no longer hold a home.
- No make in travel, CAS, build / buy, Edit Town, play flow (`DrHeld`). A harness op other than `recloud:<ids>` counts as busy for all homes.
- Cost: the away scan and the camera test run only for an entry that may act now. The log line no longer repeats when the camera moves.
- Duplicate Sim, world change, save: no fault found. Cycle with the 1212d trigger: bounded by its minimum live time and out cap, plus the 10 s page-in gap.

## Written, not run
- `tools/selftest/unloaddesim`: RetClaim, RetDecide, RetStep cases, 11 source pins, 15 mutants (`run.ts --mutate`). A text check
  found each mutant anchor once and each pin true; nothing was compiled.
- `householdexempt`: the sweep now reads DesimReturn.cs, one row added. DesimSave.cs is still outside the sweep (7 scope lines).
- `-on` package list in integration-1212d.md has both switches. The package is not built.

## Left, in this order
Repro: take a household whose home is far from the seed lot (a seed lot within 250 m of a household Sim made runs hollow). `run-mutants.ts --dry` really runs mutants.
1. (STILL NOT STARTED) Sunset Valley repro and queue draft `tools/harness/queues/desim-return-1212.json` (NOT STARTED): force a re-cloud of one loaded community
   lot with an unseen visitor whose home is loaded; removed > 0, back + other = removed, gone = 0, name live once, home loaded; save, reload,
   same residents. Forbid `household-touched`. Second case: second pass with a resident at home, `homes-kept` >= 1. Placeholder pins,
   `gateBranch`, regexCases, no `$` after growing lines, no events = hollow; control with both switches off must show gone > 0
   (the counters and `cloudedborn desimreturn` count with the switches off too).
2. Homes estimate and vanilla question: DONE, see the two sections below.
3. When a game job of 0.36.348-int1212c runs: compile, unloaddesim, householdexempt, recloudtrigger, savecomplete, cloudinggates, then `--mutate`.
4. PLAN.md, fix ledger, docs/index.md, docs/registry.md slot text, docs/51 (3 tries, 10 s, 10 s assumed), gate.

## Homes the keep switch holds loaded (offline estimate, 2026-12-12)
| | Sunset Valley | Bridgeport |
|---|---|---|
| home lots in the world file | 63 | 53 |
| with a household (docs/data/clouded-world-scan-1205.csv) [counted] | 38 | 31 (23 apartment lots) |
| with a Sim on the lot at a new game (docs/370 sec. 12) [measured] | 37 | 24 |
| lots the second pass fed in one log (2026-12-12 fold smoke) [counted] | 41, of them 26 with a household | no log with the second pass |

So at a load the keep switch holds up to 26 of those 41 Sunset Valley lots loaded (37 homes in all at most), and 24 to 31 homes in Bridgeport
[inferred: residents are at home at a load]. Only 15 of the 41 then still cloud. By day, with residents at work, fewer are held: not measured.
This undoes most of the NPC home clouding: a decision for Rodney before the switch goes on. Far-held residents do not hold a home.

## Vanilla: residents without a Sim after a load
- EA makes no resident at a load. The Sims are objects in the save; `SimDescription.PostLoadFixUp` only makes boarding-school children without
  EP4, the travel code only travellers and new children [verified in the decompiled code, also docs/324 sec. 5.3]. A resident saved without a Sim
  stays without one until something in EA asks for it.
- That is rare: 17 load counts in old logs, 15 with no such resident, 2 with one (the same job twice) [counted].
- Rule (2026-12-12): the live population matches vanilla. The code did more than that: every such resident paged its home in.
  Changed: only a claim (`sDs`) pages a home in or holds it (`RetLoadsHome`, `KoHold`). Others wait until their home comes in by itself.
  Unchanged from master: a resident without a Sim whose home is loaded is still made once after a load (repairs saves of older builds).
- A game restart, without mod data: every save we write holds a Sim for each NPC we removed (`DsBeforeSave`), or, with kDirectSimSave, EA's own
  `SendSimHome` alarm for it, which `DvLoad` turns back into a claim. So a resident that has neither is not ours. Exceptions: a travel save
  written after a failed make (logged "TRAVEL save written with no Sim"), and saves of builds from before the save fix: those wait for their home.
- Also changed: `DsClaim` is the one way to make a claim (stub, direct save load, failed T4 rebuild), so `removed` counts all of them. With both
  switches off the failed T4 rebuild is now also a claim, so the next save makes that Sim. An NPC `DvTick` still holds is not made (`DrFar`).

## Pre-mortem
- Many waiting residents after a load: homes page in one per 10 s; a save-load deferred home pages in in one call (a hitch).
- A home the camera looks at all the time keeps its resident waiting (`wait-seen`).
- How many homes fewer cloud: see the estimate above, not measured in play; read `homes-kept` and the second-pass "fed=" line in the first run.
