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

1. proof-stone-1231-ea: recloudAuto, retryOn, repin Q. Group 1. The retry is right [read in code]: `weather_stone_dup` with phase `recloud` returns
   after `CbOp("recloud:<lot>")` (ReproHandlers.cs:804-822), before any stone is created. Only phases `make` and `made` create stones.
2. Sliced page-in: done, no new job. `slices=` on the `clouded-catchup:` line belongs to kCloudedCatchUpCost, NOT to kCloudedSlicedPageIn;
   kCloudedCatchUpFrameUs=1 forces only that one. The page-in's own line is `sliced-pagein: done lot=... rc=0 slices=n`
   (clouded-sliced-ops.inl:243); a page-in in one call does not write it. cloud-j6-aged-sv now keeps the lot id (step 44, `agedLot`) and has two
   new steps for that lot: page-in in 2 or more slices after its re-cloud, and catch-up in 2 or more slices. The queue requires both lines too.
   The number of page-in slices is not forced: a small lot could finish in one slice, and the job then FAILs.
3. Several lots at once: written, not run. clouding-several-switch-0101-ea, one job (about 30 min, estimate; limit 145), pins OPEN. Four lots go out
   one after another (page-out has one slot, so several lots cannot go OUT at once), then one `recloud-in` must answer `asked 4 started 4`; twice.
   All four must come back `census=equal` twice. stepLimit paths: recloud, pagein-slice, pagein-finish, page-first.
4. Normal family switch: in the same job, after the two rounds. Goth home out, nothing keeps it out, Play on Goth in the picker; `play pick ... born=1
   paged=1` is required, live within 180 s, no dialog, same object count. Total time = stamp of the `picker_play` step to the stamp of the next step
   in the job log (1 s polling). It is read by hand: no queue check compares it with a limit except the 180 s.
   Choose-lot (RealEstateManager.ChooseLot, path `choose-lot`): NOT covered. No agent op was found that opens EA's property choice, so the path
   would always read HOLLOW; it is not in stepLimit.paths.
   The 200 ms limit does NOT judge the `page-first` step of the switch [read in code]: leaving live mode pauses the clock (docs/205 sec. 2.3c), CsState
   tests the pause before play, and stepVerdict skips `pause` (or `load` with a loading screen up). The same holds for `page-all` at the Edit Town
   entry. The limit is unchanged; queue.ts now adds a line to the result with the longest time of every path named in stepLimit.paths, also under
   50 ms, and `NOT JUDGED over 200` when a skipped one was longer. It is the longest of the whole job per path, not of one step.
   The total switch time is still read from the job log.
5. Edit Town: written, not run. clouding-edit-town-0101-ea, repro clouding-edit-town-sv, one job (about 25 min, estimate; limit 150), pins OPEN.
   Four lots out, read back with RcIsOut right before the entry (else HOLLOW), enter, all four in again, place and bulldoze on an empty plot
   (et_lot_cycle), move the lot 0x6C11001BA64BDBA0 (et_move_lot), bulldoze one more of the four, leave, the move still there and the
   bulldozed lot empty, then the other two cloud again and come back. census=equal once for the moved and the bulldozed lot, twice for the others.
   Still about 25 min: one page-out less, one bulldoze more (estimate). No autopilot accept from before the entry on: a blocking dialog fails the wait.
   Gaps:
   - Entering Edit Town pages EVERY clouded lot in (CloudedBorn.cs:3167, :3117), so an edit beside a lot that is still clouded cannot happen.
     et_lot_cycle picks the first fitting empty plot by id; nothing makes it a neighbour of the four lots.
   - The moved lot is not clouded again at its new plot, and nothing is saved and reloaded: the edit is proven kept for this session only.
   - Bulldozing a lot that was clouded: built, not run. `et_move_lot {action: bulldoze, lot}` and `bulldoze_result`
     (StartPathHandlers.cs, rules in EtBulldozeCore.cs). It makes the calls of EA's tool after its confirm: EditTownModel.BulldozeLot, then
     ResetMaptags [read in the EA 1.69 IL]; the confirm dialog itself is not shown. Refused: unknown id, a lot with a household or an unknown
     owner, the active lot (also the active household's home, or one of its Sims on the lot), a locked or not valid lot, an empty lot.
     The repro bulldozes 0x6C11001AFEEEF710 (residential, vacant). `old_back` counts objects of the old lot, by type and place, that were gone
     when the bulldoze ended and are there again. It must be 0 with `empty` true in Edit Town, in live mode, and after the last page-in.
     A community lot ends in EA's message dialog, which blocks: take a residential one.
     Not covered: the skip list or page file of the bulldozed lot after a save and reload; clouding the empty lot itself.
     The repro needs an agent package with this op. It compiles against EA 1.69 (assemblies-ea169) and game-copy/assemblies; not installed,
     not registered.
   - First run: if et_move_lot says no empty plot fits, or the lot is refused, put another of the four lots in `from`.

Seen for 3 to 5 (names and comments only, not tried):
- queue.ts FAILs a `clouding-step:` line over 200 ms in play in every clouding job. Job key `stepLimit: { "paths": [...] }` makes the job HOLLOW when a
  named path never reported a time. No queue uses it yet. Use it for 3 and 4; path names are in CloudedStepCore.
- family-switch-picker-yes-save-sv and family-switch-et-yes-sv hold the lot out on purpose and include a 20 s wait and a dialog. Their total time
  says nothing about a normal switch: time a switch before `saveguard-keepout`, or with the lot free to load.
- `recloud-in` queues every lot that is out (CloudedRecloud.cs:3670), so it can bring several back at once.
- `et_lot_cycle` places a library lot on an empty plot and bulldozes it, in Edit Town or live mode; `stay`, `lot`, `{result: true, check: true}`.
  It picks an empty unowned plot itself, so bulldozing a clouded lot with objects may not be possible with it. Check `et_move_lot` (enter, move,
  result) for the move, and `lot_objects` and `save_census` for the count afterwards.

## Next agent

- Pin clouding-several-switch-0101-ea and clouding-edit-town-0101-ea and add them to Q in final-repin-1231.js.
- Group 2: check that each job turns its switch on and reads it back. Seen in text only for npctrip-guest and recloud-gap-detach jobs 1 and 2.
- Trace `act=settle` and `act=left`, fill the visitor draft, add it and proof-routetied-cancel-0101-ea to Q in final-repin-1231.js.
- Cut the chains. Stop settings that exist in queue.ts: `stopQueueOnFail` (job or queue level, or --stop-on-fail), `independentJobs` (not together with
  a queue-level true). A HOLLOW-PRE row does not stop a queue (queue.ts:2069). chain.ts: a search for stopQueueOnFail, stopChain, stopOn and
  maxMinutes found nothing; its own stop rules were not read.
- Editing repros.json: `JSON.stringify(x, null, 2)` gives the file back byte for byte, so a small script is safe.

## Checks

Fifth session, the bulldoze op: etbulldoze self-check 9/9. queue.ts mutant "a skipped long step not marked": killed (that one mutant, by a
one-off script, baseline passed). The 7 mutants in EtBulldozeCore.cs are NOT run: run-mutants.ts refuses them on a lane, so they are for the
merger: `run-mutants.ts mods/ts3agent/src/plugin/EtBulldozeCore.cs --check "node tools/selftest/etbulldoze/run.ts"`. realism.ts --self-check
failed on 36488956a7 already (the result poll in live mode was read as Edit Town); fixed.

Fourth session: clouding-edit-town-0101-ea and the path times in queue.ts; results in the commit messages. Queue dry run not done (pins OPEN).

Third session: clouding-several-switch-0101-ea; see the commit message. Queue dry run not done (pins OPEN).

Second session (2027-01-01): results for proof-j6-1231-ea are in the commit message. Group 1 gets no new minutes from C2.
First session:

`test-audit.ts --at write`: no V on the 7 changed queues. J left: require-stricter in release-5-misc-ea (1) and recloud-gap-detach-1231-ea (1).
queue-wiring, repro-wiring, repro-loop and final-repin self-checks pass. Not run: selftest-all, gate, queue dry run.

## Second audit (branch bugfix/release-audit2-0101, 2027-01-01; replaces C3 to C5 where they differ)

- several-switch: seven candidate lots per round (`soft: "ok"`, 120 s of retries each); four or more must be out at the ask, else HOLLOW. The candidates
  have page-out lines in older logs; those counts do not separate forced page-outs from second-pass ones. 0x6C11001AFEEEF710 and 0x6C11001FE4606BD0 are out.
  Goth: same retries and HOLLOW as the lots; RcIsOut is read right before the pick. Object count: report only. Estimate 40 min, limit 175.
- Edit Town: moves the vacant lot 0x6C11001FE4606BD0; a refusal or no fitting plot is HOLLOW (reason in the ERROR of that step). It still needs its four
  named lots, two of them with weak page-out evidence (0x6C11001AFEEEF710, 0x6C11001FE4606BD0): this is the larger HOLLOW risk.
- Census counts in logRequire can include the page-in at the start. log_match steps count after the last `recloud: in asked` line instead; for the
  page-in at the Edit Town entry the RcIsOut steps and the forbidden `census=differs` are the proof.
- Both: kCloudedRecloudAuto is read back; only the dialog "Mod Scripts Found" is accepted at the menu.
- recskip-count-1224 is no longer run: the gates job ends with its 60 s unpaused and `status`. It counts after the gates paged lots in, so the
  number of records left is not comparable with a count-only game.
- Chain 16 has --stop-on-fail: any failed or HOLLOW first job stops it, not only one before step 23.
- Not done: the test-audit.ts rule for a per-lot log count that an earlier step can also log. recloud-in without a lot names no lot, so the rule needs
  a table of which step can log which line.
- No game run, no queue dry run (pins OPEN).
