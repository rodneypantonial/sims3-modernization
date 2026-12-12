# Handoff: liveness release gate (2026-12-12, context cap). Queue NOT ARMED, NOT DRY-RUN

Queue `tools/harness/queues/liveness-release-gate-1212.json`; facts in docs/1002. No liveness number from a game run exists.

## Unload stub (release question)
- Read in code (1212c): `ClearArea` has two callers: the live scan of born (clouded) lots (`UnloadDesim.cs:490`, "born") and a re-cloud
  that may de-sim (`CloudedRecloud.cs:1265`). Not a second load pass and not every page-out: the 1212d automatic trigger takes
  only lots with no Sim on them or heading there (docs/416). Affected: non-household NPCs on, or heading to, such a lot.
- Ways back: EA's `SimDescription.Instantiate` (roles, services, guests) and `UdReinstate` after a save load; its "later" list
  is filled in that same pass. No general return during play was found [inferred: `sDs` and EA's own go-home and work paths
  were not traced]. An NPC with no job for EA to call it would then stay gone until the next load: treat as a RELEASE BLOCKER until
  traced or measured.
- Upper bound: not established. The affected lots are the born ones: offline scan SV 22 of 92, BP 11 (16 with venues)
  of 82 (docs/370). The number of Sims follows from how many NPCs step on them; only a run or a counter gives it.
- Smallest fix (not built, 1-2 h + one live job): feed stub removals into the existing `UdReinstateLater` list, so `UdRsMake`
  makes them at their loaded home; add an unseen check and a limit of one per 3 sim frames. A clouded home waits, as today.

## Limit
- Run vanilla twice first. Live total, near, street, venue (time averages): ON/vanilla >= 0.9, and the two vanilla runs must be
  within 10% of each other; otherwise the result is INCONCLUSIVE, not PASS.
- Arrivals and visits are counts. Seeing a 10% drop (one-sided 5%, 80% power, Poisson) needs about 1,240 events per arm, 20% about
  310, 50% about 50. Report the ratio with its event count; below 50 vanilla events it cannot pass or fail on its own.
- A run with 0 samples, or 0 arrivals in vanilla, is hollow. `liveness-ratio.ts` passes OFF = 0 and does not gate `actors`: read both by hand.

## Queue (order = value; 2 sim days, about 50 min per job [estimate, docs/1002])
1. BP van, cl, cl, van; 2. SV the same (about 6.7 h together); 3. `sw` (clouding off, our other switches on) BP, SV;
4. `farg` (far stack + G1-G3) BP, SV (about 3.3 h more).
- G1, G2 and G3 act on far-Sim records only. With `farfirst` off and `[Far] Surface=0` they do nothing, so a "clouding + G" arm would
  equal `cl`. `farg` therefore turns the far stack on; it does not show whether clouding alone needs them. None returns stub bodies.
- Judge with `liveness-ratio.ts --on <logs> --off <logs>` (job ids carry no on/off token).
- Cannot prove: parties, festivals, role and service Sims, cars, single venues, or a small drop in visits.

## Need searches and refusals
- Refusals on a loading lot: the sliced status line has `npc-refused=` (counter 6024). Freeze refusals: no counter checked.
- Need searches that skip a clouded lot (empty `Lot.Map`): no counter found; only a lower `venue` shows it.

## Gaps that need code
| Gap | Effort |
|---|---|
| Vanilla package (all switches off except livecensus) + native ini with patches off; both pins are placeholders | 30-60 min |
| Stub trace to the end, then the fix above | 30 min + 1-2 h |
| Census package, read-only: live total per hour, bodies removed / returned, parties, festival and service Sims, cars, need-search skips | 1-2 h |
| `liveness-ratio.ts`: gate `actors`, hollow on OFF = 0, event counts | 20 min |

## Items for clouding-1219.json (bugfix/triage-states-1212; its format was not read)
Liveness gate: this queue PASS; stub return traced or fixed; vanilla spread measured.

Left: real pins, the SV save name, dry run and `test-audit.ts`, docs/index.md line, PLAN.
