# Handoff: third fold into merge/integration-1212e (2026-12-13 evening, EA laptop)

Worktree `.claude/worktrees/cand-review-1213`, branch `merge/fold-int1212e-1213` on top of eed9f922e (pushed to dev under that
name after every step). Nothing ran in the game. Markers: [run] = command run here and read, [code] = read in the merged source.

## In (three-way merges, one commit each, in this order)
| Branch | Tip | Merge commit | Settled by hand |
|---|---|---|---|
| bugfix/cand-review-1213 (far-Sim candidate with review fixes) | 9f6117041 | a33f0ec12 | `DesimSave.cs` (reset, save order), `queue.ts` NEVER_LOG, version line, docs/51 numbers, docs/370, index |
| bugfix/no-active-household-pagein-1213 | 7146c7df1 | 67ba2ec8e | version line, docs/51 section, householdexempt `sites.json`, swap-stack table recomputed |
| bugfix/child-placeholder-1213 | 2532b4707 | 2c7fabcbe | `queue.ts` NEVER_LOG, docs/51 section |
| bugfix/repro-faults-1213 | 262c29c11 | 15e5808e8 | `live-tour.ts` (both sends kept), `repros.json` merged by row |
| bugfix/publish-strip-guard-1213 | d73357f89 | 74755196d | none |
| bugfix/bigpark-census-1213 (coordinator, 21:00 PHT) | 0f674d325 | 2a78b6bc6 | PLAN, docs/51 |
| bugfix/tester-results-1084-1213 (coordinator, 21:00 PHT) | 8229eeee6 | 08ea0daea | PLAN |

Not merged, as told: `feature/rabbitholecloud-on-1213`, `bugfix/beside-skip-ea-default-1213` (game jobs pending).

## Numbers that met, and who moved
- **Native version line: 0.36.364-int1212e** (355 the base, 356-nohh1213 the lane, 362 the candidate, 363 after the first merge).
- **docs/51 sections.** 849 to 857 stay the candidate's. The base's 849 (held Sims) is **858**, its 850 (planned route) **859**
  (`docs/416` follows). The no-household lane's 851 is **860**. The child-placeholder lane's 852 is **993** (agent-merge put it
  past the reserved range). PLAN rows, fix-ledger line, index lines and lane handoffs follow.
- **Ledger ids.** The park crowd ids V-1213-40 .. I-1213-47 met the base's I-1213-40 .. 42 (held Sims): they are **70 .. 77**.
  Still double, from before this fold: the stand-down ids V-1213-20 .. 26 and the base's I-1213-20 .. 27. Not renamed.
- docs/370: 229.2 (grave lookup, base), 230, 231 (travel save, candidate), 232 (spawned object, bigpark).

## Combined flow, read for ordering faults [code]. None found
- `DsBeforeSave`: G3 drop, fades ended, `DsHouseholdSave(false)`, drain, `DhTick(true)`, `UhTick`, `DsHouseholdSave(true)`,
  `HeldSaveScan`, `DvBeforeSave`, makes, `HeldSaveEnd`. A household member the save makes has its body before the held scan.
- `UdTick`: `DhTick`, `DsHouseholdTick`, `UhTick`, `DvTick`, `HeldBackTick`, `DsResumeTick`. PosHook ends with `FcGoLive`, `HeldBackTick`.
- `HeldBodiless` asks `FcHeld` = a far record exists. A record G3 drops (evicted household) is no longer held, so the sweep
  cleans its giver or father reference at the next pass; a later move-in makes a new body without it. Same as before HeldRefs.
- `RcWhyNot` route loop: route-cross pass, then tied, then situation-kept (`DhKeeps`), then the trigger's own refusal. The pass
  only lets a lot go whose Sim is near and not headed there.
- `RtNpcHold`: hidden worker first (`StaysInside`), then on-lot / uses / route end, then the route-cross refusal.
- `GwPush` / `GwOwners`: untouched by the candidate. A far Sim without a body has no career location: stale, no push, as before.
- No active household: `IsPlayerDesc` answers household for everyone, so the G1 orphan pass and the save's makes leave the
  homes the no-household lane now loads alone. Save-load list: every lot kept in (`HouseholdTargetKeep` unknown).
- ChildPlaceholder: the G1 orphan pass takes the exact type `Sim.Placeholder` only; `CphNote` lists ChildPlaceholder objects
  and `sDs` claims; `CphCheckKids` counts a far record as a reason.
- `live-tour.ts`: the candidate's `place_sim` every 10 s, behind the lane's "event place only once open" gate and 2 h bound.

## Found and fixed at the fold
- `clouded-desim-refs-sv`, `-off-sv`, `-ctl-sv` (candidate) used scratch names `delete_scratch` refuses: found by the lane's new
  `repro-order-check.ts`. Renamed `Repro-...` (d7fa4f640).
- `unloaddesim` pins: G1-last pin failed on the F-C comment (also on cand-review itself); reinstate-arm pin failed on the
  `CphWorldStart` line of the child-placeholder lane. Both pins still ask the order.
- `faron` failed on the base already: `kCloudedHbSailLive` is on by default there and stood in the `--on` list.

## Switches (6f453d668)
`kEventCrowd` and `kCloudedDesimReturn` are **on by default** (source and package XML). `tools/setup/far-on.json` asks them as
`tunablesOn`; its `--on` list is 11 tunings. A package arm "without the crowd" now needs `--on kEventCrowd=False`.

## EA 1.69 compile of the eed9f922e tip (asked by the Alienware) [run]
ts3fixes and ts3agent compile against `game-copy/assemblies-ea169`. `tools/static/refs-resolve-check.ts` with
`--game assemblies-ea169`: 0 unresolved, 0 ambiguous name-only GetMethod, 0 missing by-name members, 0 public-only lookups of
non-public members.

## Known, not this fold's
- `queue.ts --self-check` refuses on this laptop while `TS3_LAUNCH=ea` is set; run self-checks with it unset.
- `registry.ts check`: 5 problems, all on the base (slots without a row, old overlaps with fixes-6060).
- `agent-merge.cjs finish` was not run for any branch: the Alienware lanes have no worktree here, and this fold works in the
  candidate's worktree.
