# Release test plan: audit applied (2027-01-01)

Branch `bugfix/release-audit-0101` from c57228f05c. File work only: nothing pinned, armed or run in game. Stopped at the context limit.
Changes to the chain table of `release-queues-0101.md` are listed here; that file belongs to `bugfix/release-gaps-0101`.

## A. Edits

1. safespot-asleep-save: done. The save follows the `safespothold: holding` line (wait up to 90 s, else HOLLOW). `log_match` is used, not
   `value_check`: the line holds no number and value_check would read NaN. `released` twice is right, not a fault: once after the save (SaveStackHooks.cs
   clears the hold), once from the loaded stack. The second one proves the sleeping task was really written [read in code, not seen in game].
2. cloud-step-quiet: done. Waits up to 600 s for `recloud-auto: start lot=`, then 60 s more; the queue requires the line.
3. trip-wait-stuck-1228: marks `stuck` and `refill` use the regex of their check. They also had to move before the trip and before the return:
   at the old place they would read the line just written and the check would always fail. Distinct lots: logRequire only counts lines. The repro
   already needs `roundtrip listed` 20 or more, which lists lots, so the 20 `hold end` lines are only a second sign.
4. npc-trip-0101-ea: pins OPEN, edition ea, out of drafts, in Q. `kept`, `resumed`, `saved` and `restored` match CloudedRecloudNpcCancel.cs and
   PlayedHouseholds.cs. `settle` and `left` are not in this queue but in npc-visitor-service-0101-ea: the line format `other-sims: type= sim= ... act=`
   exists (CloudedOtherSims.cs:418), the two act words were NOT traced to their callers.
5. frozen requeue r7: waits for `recloud in lot=0xF59000345CBEAE40`.
6. recloud-gap-detach: every take-out must answer `begun`. Only the take-out after the reload waits on recloud-poll (with retryOn). With the gap held
   the poll answers `running` until the save, so polling there would hang; those steps keep their 30 s.

## B. Order

Group 1, proof of what is ON: 76 jobs, about 1405 min. Start: pair-mismatch, cloud-step-stall-smoke (2), release-matrix-bp-smoke, trip-wait-stuck,
release-matrix-bp-trip, spawnclear, reload-world (3), safespot and save-own a, b, c; then the rest in the order of the old table, with npctrip-visit
before npctrip-save, the quiet-town smoke before its bp matrix (93 min), and proof-stone-1231-ea new.

Group 2, ships off, right after group 1: 22 jobs, about 948 min, of which 522 are time limits, not estimates:

| jobs | min |
|---|---|
| npctrip-osvisitor, npctrip-service-1, npctrip-guest | 86 L, 116 L, 100 L |
| rhcloud-cityhall-on, inside-day, inside-eject, with the control cityhall-off | 145 |
| rhcloud-resort-on, -off | 75 |
| homes-at-load (4) | 76 |
| homewake-matrix (2); homewake-on, -off | 68; 8 |
| recloud-gap-detach (3) | 54 |
| proof-routetied-cancel (2) | 220 L |

Both totals are computed from the minutes in the old table. Each total still has to be cut into chains of at most 240 min.
proof-routetied-cancel-0101-ea is not in the repin Q yet, nor is npc-visitor-service-0101-ea (still a draft).

Dropped as duplicates, compared job by job:
- lot-repair-older and page-copy-save in the 1228 queues: same repro as in release-3. Their extra `Clouded.Born=1` is the shipped value.
- j4-smoke: horsejump-ap loads the same world and asks for the same findclass line, twice.

Only if the main job fails or is unclear: resortguest-ctl, save-own-control.

## Stop rules (by hand: NOT set in the queues)

- First five jobs: any mod FAIL stops all chains. HOLLOW: fix the repro, go on.
- Chain 2: stop on a save, grave or page-copy FAIL.
- Later chains: only a crash, save loss or `census=differs` stops. A step over 200 ms: finish the chain, hold the next.
- release-5-misc-ea and proof-stone-1231-ea have `stopQueueOnFail: false`; recloud-gap-detach and r7 have true.

## C. Missing jobs

1. proof-stone-1231-ea: recloudAuto, retryOn (re-sends the stone re-cloud on a passing refusal), repin Q. Chain: group 1.
2. to 5. Not started: a job that requires `slices=` over 1, timed family switch and choose-lot, several lots at once, Edit Town place, move and bulldoze.
   What the harness can do for 3 and 5 was not checked.

## Next agent

- Check that each group 2 job turns its switch on and reads it back. Seen in text only for npctrip-guest and recloud-gap-detach jobs 1 and 2.
- Trace `act=settle` and `act=left`, fill the visitor draft, add both queues to Q.
- Look for stop settings in queue.ts and chain.ts, set them, cut the chains, then C2 to C5.

## Checks

`test-audit.ts --at write`: no V on the 7 changed queues. J left: require-stricter in release-5-misc-ea (1) and recloud-gap-detach-1231-ea (1).
queue-wiring, repro-wiring, repro-loop and final-repin self-checks pass. Not run: selftest-all, gate, queue dry run.
