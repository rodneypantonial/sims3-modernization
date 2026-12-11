# Handoff: houseboat SAILING clouding lane (2026-12-11)

Branch `feature/clouded-hb-sailing-1211` (worktree `.claude/worktrees/clouded-hb-sailing-1211`, game-copy junction linked) off dev
`feature/far-clouding-1208y-1211` @e4c464d6f. Design: docs/394 (§15 = this lane). Ledger docs/51 §811. Reserved: ts3fixes
6251-6264, native v236 `0x6D14-0x6D2B`. Lane announced on dev PR #3.

## State: STOPPED for main's go (coordinator 12-11: evaluate the hybrid before building T1+)
Done: T0 static RE (docs/394 §15.2); hybrid evaluation (§15.3); `HbSailCore.cs` rules + `tools/selftest/hbsail` (design-neutral
parts: gate, tables, double-book guard, seen-save policy, alarm odds; the path/ETA part is only needed by the §2.4 design); the
`HouseboatVisual` alignment fix (`clouded-hbvis.inl`, compiled + native selftest ok, not registered, not run).

**Action for main now:** the 28-hbdock queue runs `HouseboatVisual=1` on the 1208y set, which has the unaligned `movaps` bug
(§15.2). Expect `hbvis fault` / stand-down on odd capture rows. Fold the fix into the 1208y set and repin, or accept a FAIL there.

## Decision for main / Rodney: hybrid (recommended) or §2.4 native per-frame design
| | Hybrid: live hull (keep row), deck + dock clouded | §2.4: hull pages out, moving imposter |
|---|---|---|
| Sailing | EA's driverless autopilot (`LeavePort(null)`, `SetPortGangway`, `ReturnToPort(null)`) | our waypoint replay |
| Path recorder T1 | not needed | needed (1 IP recording run) |
| Per-frame transform | none if I-811-3 holds; else one pose call per frame | native per-frame driver |
| Arrival override T5 | not needed (EA docks the live hull; the unit re-forms at the new port, §14.3 pairing) | needed, new EA state |
| Stand-in alarm (Q5) | still needed (EA's alarm needs a crew Sim on the lot), but only triggers EA's path | needed, triggers our trip |
| Saves | EA state (live hull); deck pages in via save-complete | finish/override before every save |
| Risks | live hull over a paged-out lot: any hull `Dispose` deletes the lot (guard needed); I-811-3 unproven | more code, I-749-8/10 unproven |
| Memory gain | hull object stays (10 hulls on IP; small) | hull out too |
| Estimate | ~5-6 builds, 4 runs | ~10-14 builds, 7 runs |

Pushback: none on the hybrid. The per-frame design wins only if I-811-3 fails (EA drops the renderer of a clouded lot); then the
hybrid still keeps EA sailing and needs only the per-frame pose of §15.2 bound to the live hull's pose (no path recorder).

## Option C (Rodney 12-11) evaluated: docs/394 §15.4
C1 (stand-in object with the baked model) reduces to B: the bake is already a lot-id-keyed model resource in group `+0x264`,
which EA links to the hull; a game object on top only adds save and household risk. C2 (deck clouded only while unseen, page
in near the camera) is the fallback if H0 fails. **Recommend B, then C2, then A.**

## Remaining tasks in order (hybrid)
1. **H0 RUN FIRST (IP, 1 job):** keep one NPC hull live with its deck + dock clouded (`ImposterVeto=1`), force a driverless sail from a
   ts3fixes test step, read back `+0x3D5`/`+0x2A8`, the attach and a screenshot; arrival `SetDocked`. Decides I-811-3 / I-811-4.
2. **H1 keep kind 5 (hull of an NPC unit):** keep row for the hull (docs/413 keep rows; base on `feature/clouded-pins-keep-1211`,
   which holds kind 4 gangways, not on this dev base yet), deck + dock cloud; `Dispose` guard (`hbsail: hull-destroy-blocked`).
   Household gate: `HbSailCore.Gate` with `Fixes.HouseholdExempt` / `HhExempt`; unknown scope = household.
3. **H2 stand-in alarm (Q5)** on clouded NPC boats with EA's odds, then EA's driverless path; destination via keep kind 4
   (the port pages in at `SetPortGangway`, docs/370 §217.3). Double-book fix switch `kHbDockDoubleBookFix` (Q3, default ON):
   re-test `IsUnoccupiedPortLot` in the same tick before `SetPortGangway` (our trips; EA's player `MoveToPort` would need an
   interaction replacement: decide).
4. **H3 seen save / household target (Q1):** wait for the dock up to 30 sim-min, then snap (EA placement calls, §15.2).
5. **H4 visual fallback** only if H0 fails: C2 (page the deck in near the camera, seen-NPC 2 s rule); A's per-frame pose last.
6. **H6 helm proxy (docs/394 §15.5):** one ts3fixes definition on the live hull while the deck is clouded, household / selected
   Sims only: lists the helm's sail entries, a pick pages the unit in (household target page-in, ~5 s edge wait), re-lists on the
   real helm and pushes the matching entry as vanilla.
7. **H5 T8** move dialog: kept gangways already list correctly (kind 4); check `CbPageAll` with a sailing hull.
8. Queues (IP, `independentJobs: true`, reachability dry-run): NPC boat sails while clouded; seen-save mid-trip; household boards an
   NPC boat; save/load roundtrip; double-booking fix. Chain `probe-out/queue/backlog/29-hb-sailing.sh` (waits for 28-hbdock END,
   then no chain/game job), armed detached.
If main picks §2.4 instead: T1 path recorder, T3 per-frame driver, T4, T5 + I-749-12, T6, T8, Q5 alarm (docs/394 §11), `HbSailCore`
already has the path/ETA rules.
