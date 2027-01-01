# Release test chains (2027-01-01)

Branch `bugfix/release-chains-0101` from e090e226b0. File work only: nothing pinned, armed or run in game.
Start a chain after the repin: `bash tools/harness/chains/release-0101-NN.sh`. It calls chain.ts of its own checkout, which runs preflight and the audit first.
Do not copy the files into the watchdog backlog: the path to chain.ts is relative to the file.

| chain | group | jobs | min | stops on a FAIL | queues, in order |
|---|---|---|---|---|---|
| release-0101-01 | 1 | 5 | 52 | yes | pair-mismatch-1230-ea, cloud-step-stall-smoke-1231-ea, release-1-matrix-ea, release-5-misc-ea |
| release-0101-02 | 1 | 19 | 229 | yes | release-1-matrix-ea, spawnclear-proof-merged1-1230-ea, reload-world-1229-ea, release-4-saveown-ea, release-1-matrix-ea, release-3-lotrepair-ea, release-1-matrix-ea, release-2-famswitch-ea, release-5-misc-ea |
| release-0101-03 | 1 | 4 | 32 | yes | clouding-on-proof-1230-ea, grave-save-1231-ea, lot-page-copy-1228-ea169, lot-repair-page-1228-ea169 |
| release-0101-04 | 1 | 10 | 129 | no | recloud-walk-stale-forced-1231-ea, epvenue-second-newgame-1231-ea, proof-errortrap-1231-ea, proof-firedamp-1231-ea, proof-fireparty-1231-ea, proof-npccancel-1231-ea, proof-shopstock-1231-ea, clouded-frozen-requeue-contract-r7-0101 |
| release-0101-05 | 1 | 3 | 201 | no | clouding-savematrix-frozen-requeue-quiet-town-1231, npc-trip-0101-ea |
| release-0101-06 | 1 | 2 | 153 | no | npc-trip-0101-ea, proof-j3-1231-ea |
| release-0101-07 | 1 | 12 | 231 | no | proof-j4-clouding-1231-ea, proof-j5-1231-ea, proof-j6-1231-ea, homewake-force-1231-ea169, proof-j2-1231-ea |
| release-0101-08 | 1 | 13 | 222 | no | proof-j2-1231-ea, farwake-1231-ea, release-route-sample-1231-ea, release-resortstaff-ea, release-proof-three-1231-ea, slcancel-leftover-1230-ea |
| release-0101-09 | 1 | 8 | 156 | no | resort-guests-1231-ea, visit-home-rerun1-1231-ea, clouding-off-l1-rerun1-1231-ea, release-1-matrix-ea, proof-stone-1231-ea |
| release-0101-10 | 2 | 2 | 202 | no | npc-visitor-service-0101-ea |
| release-0101-11 | 2 | 1 | 100 | no | npc-trip-0101-ea |
| release-0101-12 | 2 | 8 | 159 | no | rabbithole-resort-1231-ea, homes-at-load-1231-ea, homewake-force-1231-ea169 |
| release-0101-13 | 2 | 6 | 232 | no | homewake-matrix-1231-ea, recloud-gap-detach-1231-ea, proof-routetied-cancel-0101-ea |
| release-0101-14 | 2 | 1 | 110 | no | proof-routetied-cancel-0101-ea |
| release-0101-15 | 2 | 1 | 108 | no | clouding-recskip-gates-rerun1-1224 |
| release-0101-16 | 1 | 2 | 65 | yes | clouding-several-switch-0101-ea, clouding-edit-town-0101-ea |
| release-0101-17 | 2 | 6 | 197 | yes (FAIL, HOLLOW) | rabbithole-cloud-1231-ea (smoke first; rhcloud-cityhall-off by hand) |
| release-0101-18 | 2 | 4 | 155 | yes (FAIL, HOLLOW) | rabbithole-gaps-0101-ea |

Group 1: 76 jobs, 1405 min. Group 2: 29 jobs, 1263 min. Minutes come from release-queues-0101.md and release-queue-state-1231.md; for the npc and routetied jobs they are time limits.
The three jobs added on `bugfix/release-audit-0101` go at the end of release-0101-06 (87 min free); what does not fit goes to 09 (84 min free) or 04 (111 min free).
Order changed in one place: homewake-on and -off run before the homewake matrix, as the matrix queue note asks.

## Stop rules

Set in the files: chains 01, 02 and 03 use --stop-on-fail for the chain and for each queue. This also stops on a FAIL that is not about saves.
The other chains go on after a FAIL. No `stopQueueOnFail` or `independentJobs` value in a queue was changed.

A person must apply:
1. No file uses --after: that option starts the next chain also when the one before it stopped. Read the verdict, then start the next chain.
2. Chain 01: a FAIL by the mod means no further chain. HOLLOW: fix the repro, run that job again, go on. A HOLLOW row also ends the queue with exit 1, so it stops chains 01 to 03 too [read in queue.ts].
3. Chains 04 to 16: stop by hand only on a crash, save loss or `census=differs` (`chain.ts stop <name>`).
4. A step over 200 ms: let the chain finish, hold the next one.
5. homewake matrix (13): only after homewake-on and -off passed in 12.
6. Run resortguest-ctl or save-own-control only when the main job fails or is unclear.

## Group 2: switch on and read back (22 jobs, read in the files, not run)

- Fixed: npctrip-osvisitor and npctrip-service-1 set their switches without reading them (now `reflect_get` = true); recloud-gap-detach jobs 1 and 2 read the switch only later (now right after the set).
- Already right: npctrip-guest, homes-at-load (4), homewake-matrix (2), homewake-on, gap-detach savematrix (--script-on reads back), rabbithole on jobs (ini value and the RabbitHoleCloud=1 line), proof-routetied-cancel (2).
- Controls that stay off and read back off: rhcloud-cityhall-off, rhcloud-resort-off, homewake-off.
- npc-visitor-service-0101-ea is out of drafts, pins OPEN. `act=settle` is set in CloudedOtherSimsVisitors.cs, `act=left` in CloudedOtherSims.cs:244 [read in code].

## Checks

test-audit `--at write` on the three changed queues: no V; one J left (require-stricter, recloud-gap-destroy). Pins were not reported as unregistered there.
final-repin self-check ok (88 table jobs); its dry run with clfinal-ea169 gives only missing-build warnings. Job names and uniqueness checked when the chain files were written.
After the merge of `bugfix/release-gaps-0101`: queue, save-matrix, final-repin, queue-wiring, repro-wiring self-checks and check-docs-code pass; test-audit on the two recskip queues shows only unregistered-pin. Not run: selftest-all, gate, queue dry run, the chain-level audit (`--at start`).

## Added later

clouding-several-switch-0101-ea and clouding-edit-town-0101-ea (audit branch) are in release-0101-16: about 65 min (estimates), job limits 175 and 150 min. Not in the group totals above.
