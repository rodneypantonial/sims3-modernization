# Release queue state (2026-12-31, branch bugfix/release-audit-fix-1231, joined with merge/clouding-final-1231 a263245b75)

## Audit
`test-audit.ts --at write` on 35 queues, 79 jobs (the last four table rows were added after that run). Left: `unregistered-pin`, J pending-once (bp-reload-world-1229), J budget and 3 judged false alarms (pins and ini are renewed at
Read 12-31: pending-once is safe (the status step before it retries 900 s until left 0 and checks 0). The four queues added to the table leave V dead-switch (resort-guests, clouding-off-l1), V wait-progress (resort-guests, visit-home), J budget, J require-stricter.
the final build). Repin must also renew the ini: release-queues-1230-ea169 lacks StaleRestore, OlderPage, UnboundHoldSteps.
Trigger = cloudedrecloudauto: off where the job declares it in offOnPurpose or ini; on where releaseDefaults.
Minutes: history median of the job, else of its run kind and save, else (marked *) the queue-merge estimate from timeouts.

| queue | jobs (minutes, trigger) | min | findings |
|---|---|---|---|
| release-1-matrix-ea | release-matrix-bp-smoke-ea (4, off)<br>release-matrix-bp-trip-ea (4, on)<br>release-matrix-alarmcarry-ea (4, off)<br>release-matrix-damaged-ea (4, off)<br>release-matrix-pageinfirst-ea (4, off) | 20 | none |
| release-2-famswitch-ea | sv-famswitch-yes-save (4, off)<br>sv-famswitch-et-yes (4, off) | 7 | none |
| release-3-lotrepair-ea | lot-repair-older-ea169 (4, off)<br>lot-repair-save-mid-ea169 (4, off)<br>page-copy-save-ea169 (4, off) | 11 | none |
| release-4-saveown-ea | safespot-asleep-save-ea (3, on)<br>save-own-a (4, on)<br>save-own-b (6*, on)<br>save-own-c (6*, n/a: no native build) | 18 | none |
| release-5-misc-ea | trip-wait-stuck (4, off)<br>recloud-marker-last-sv (4, off)<br>hhcleanup-keep-recorded-ea (6, on)<br>hhcleanup-keep-unrecorded-ea (6, on) | 20 | none |
| release-4b-saveown-control-ea | save-own-control (4, on) | 4 | none |
| release-0-trip-smoke-rerun4-1230-ea | release-matrix-trip-smoke-ea (15, on) | 15 | none |
| spawnclear-proof-merged1-1230-ea | smoke-refuse-first-spawnclear-proof-merged1-1230-ea (28*, off) | 28 | none |
| pair-mismatch-1230-ea | smoke-pair-mismatch-1230-ea (7, off) | 7 | none |
| release-resortstaff-ea | resortstaff-smoke (11, on)<br>resortstaff-keep (4, off) | 15 | none |
| clouding-on-proof-1230-ea | save-queue (4, off) | 4 | none |
| grave-save-1231-ea | tb-grave-stay-1231 (4, on) | 4 | none |
| reload-world-1229-ea | bp-reload-world-1229 (12, on)<br>bp-reload-world-inworld-1229 (12, on)<br>bp-reload-world-compaction-1229 (12, on) | 35 | none |
| lot-page-copy-1228-ea169 | page-copy-save-ea169 (4, off)<br>page-copy-hdr-ea169 (4, off) | 7 | none |
| lot-repair-page-1228-ea169 | lot-repair-older-ea169 (4, off)<br>lot-repair-trip-ea169 (4, off) | 7 | none |
| recloud-walk-stale-forced-1231-ea | sv-walkstale-control (4, on)<br>sv-walkstale-fix (4, on) | 7 | none |
| epvenue-second-newgame-1231-ea | epvenue-second-newgame (4, off) | 4 | none |
| proof-errortrap-1231-ea | proof-errortrap-1231 (4, off) | 4 | none |
| proof-firedamp-1231-ea | cloud-firedamp-sv (4, off) | 4 | none |
| proof-fireparty-1231-ea | cloud-fp-party-br (4, off)<br>cloud-fp-meteor-ol (4, off) | 7 | none |
| proof-npccancel-1231-ea | sv-proof-npccancel (4, on) | 4 | none |
| proof-shopstock-1231-ea | clouded-shopstock-proof-ea (103*, off) | 103 | unregistered-pin 1 |
| proof-j3-1231-ea | sv-proof-j3-recloud (4, on) | 4 | none |
| proof-j4-clouding-1231-ea | j4-smoke (4, off)<br>j4-sv-gates (4, off)<br>j4-ip-water (4, off)<br>j4-tombs-egypt (4, off)<br>j4-timestatue-ol (4, on)<br>j4-horsejump-ap (4, off) | 22 | none |
| proof-j5-1231-ea | proof-j5-1231-guards (4, off)<br>proof-j5-1231-masterpush (4, on)<br>proof-j5-1231-recskip (4, off) | 11 | none |
| proof-j6-1231-ea | cloud-j6-aged-sv (4, off) | 4 | none |
| homewake-force-1231-ea169 | homewake-on-1231-ea169 (4, off)<br>homewake-off-1231-ea169 (4, off)<br>homewake-refuse-1231-ea169 (4, off) | 11 | unregistered-pin 4 |
| proof-j2-1231-ea | j2-all (4, off)<br>j2-lease (4, off)<br>j2-packs (4, off)<br>j2-cars (4, off) | 15 | none |
| homes-at-load-1231-ea | homes-at-load-sv-ea (4, off)<br>homes-at-load-china-ea (4, off)<br>homes-at-load-france-ea (4, off)<br>homes-at-load-su-ea (4, off) | 15 | unregistered-pin 4 |
| farwake-1231-ea | farwake-1231-ea (4, off) | 4 | unregistered-pin 4 |
| homewake-matrix-1231-ea | homewake-matrix-smoke-ea (4, on)<br>homewake-matrix-trip-ea (4, on) | 9 | unregistered-pin 4 |
| rabbithole-cloud-1231-ea | rhcloud-cityhall-on (4, on)<br>rhcloud-cityhall-off (4, on)<br>rhcloud-inside-day (4, on)<br>rhcloud-inside-eject (4, on) | 15 | unregistered-pin 3 |
| rabbithole-resort-1231-ea | rhcloud-resort-on (4, on)<br>rhcloud-resort-off (4, on) | 7 | none |
| release-route-sample-1231-ea | route-sample-smoke (4, on)<br>route-sample-npc (4, on)<br>route-sample-walk (4, on) | 11 | none |
| release-proof-three-1231-ea | proof3-recloudkeep (9, on)<br>proof3-farcareer (20, on)<br>proof3-keepstone (12, on) | 41 | none |
| slcancel-leftover-1230-ea | slcancel-leftover-drain-1230-ea (18, off)<br>slcancel-leftover-mid-1230-ea (23, off) | 41 | not audited here |
| resort-guests-1231-ea | resortguest (16, on)<br>resortguest-ctl (13, on) | 29 | not audited here |
| visit-home-rerun1-1231-ea | visit-home-off-1230 (22, on)<br>visit-home-on-1230 (30, on)<br>visit-home-shipped-1230 (25, on)<br>arrive-hitch-1230 (22, on) | 99 | not audited here |
| clouding-off-l1-rerun1-1231-ea | l1-generic-families (15, on) | 15 | not audited here |

## Chains (at most 240 min each, release blockers first), total 1447 min

Run times (replaces the minutes in the table above): total 1447 min, 87 jobs in the chains (88 in the table; final-repin's count is unchanged). Per job: median of earlier PASS runs of the
same job ("measured"), else the job note's estimate; * = neither, history median of all jobs of its run kind and save
(that lump of unrelated repros is where the table's 4 came from). Route sample: the queue note's 45 min over 3 jobs.

### Chain 1: 238 min, 19 jobs (release blockers)
- pair-mismatch-1230-ea: 8
- release-1-matrix-ea `?--only=release-matrix-bp-smoke-ea`: 25
- release-5-misc-ea `?--only=trip-wait-stuck`: 4*
- reload-world-1229-ea: 27, 12, 14
- spawnclear-proof-merged1-1230-ea: 28
- release-1-matrix-ea `?--only=release-matrix-bp-trip-ea,release-matrix-damaged-ea,release-matrix-pageinfirst-ea`: 50, 4*, 12
- release-2-famswitch-ea: 4*, 4*
- release-3-lotrepair-ea: 4*, 4*, 4*
- release-4-saveown-ea: 10, 12, 6, 6

### Chain 2: 194 min, 19 jobs (release blockers; proofs of features ON as shipped)
- release-5-misc-ea `?--only=recloud-marker-last-sv,hhcleanup-keep-recorded-ea,hhcleanup-keep-unrecorded-ea`: 4*, 12, 12
- release-4b-saveown-control-ea: 12
- clouding-on-proof-1230-ea: 4*
- grave-save-1231-ea: 20
- lot-page-copy-1228-ea169: 4*, 4*
- lot-repair-page-1228-ea169: 4*, 4*
- recloud-walk-stale-forced-1231-ea: 4*, 4*
- epvenue-second-newgame-1231-ea: 4*
- proof-errortrap-1231-ea: 12
- proof-firedamp-1231-ea: 15
- proof-fireparty-1231-ea: 15, 20
- proof-npccancel-1231-ea: 25
- proof-shopstock-1231-ea: 15

### Chain 3: 237 min, 15 jobs (proofs of features ON as shipped)
- proof-j3-1231-ea: 35
- proof-j4-clouding-1231-ea: 8, 18, 45, 18, 15, 17
- proof-j5-1231-ea: 14, 8, 10
- proof-j6-1231-ea: 33
- homewake-force-1231-ea169: 4*, 4*, 4*
- proof-j2-1231-ea `?--only=j2-all`: 4*

### Chain 4: 239 min, 12 jobs (proofs of features ON as shipped; switches OFF as shipped)
- proof-j2-1231-ea `?--only=j2-lease,j2-packs,j2-cars`: 45, 35, 24
- farwake-1231-ea: 14
- release-route-sample-1231-ea: 15, 15, 15
- release-resortstaff-ea: 8, 14
- homes-at-load-1231-ea `?--only=homes-at-load-sv-ea,homes-at-load-china-ea,homes-at-load-france-ea`: 14, 20, 20

### Chain 5: 235 min, 7 jobs (switches OFF as shipped)
- homes-at-load-1231-ea `?--only=homes-at-load-su-ea`: 22
- homewake-matrix-1231-ea: 22, 46
- rabbithole-cloud-1231-ea: 40, 35, 35, 35

### Chain 6: 186 min, 9 jobs (switches OFF as shipped; then late proofs of features ON)
- rabbithole-resort-1231-ea: 40, 35
- release-proof-three-1231-ea: 9, 20, 12 (note estimates; time limits 75, 100, 75)
- slcancel-leftover-1230-ea: 18, 23 (note estimates; queue says "repin": false, the repin tool repins it on purpose)
- resort-guests-1231-ea: 16, 13 (note estimates)

### Chain 7: 118 min, 6 jobs (late proofs; untested clouding features that ship off)
- visit-home-rerun1-1231-ea: 22, 30, 25, 22 (note estimates; arrive-hitch worst case 68)
- clouding-off-l1-rerun1-1231-ea: 15 (note estimate; ships off)
- release-1-matrix-ea `?--only=release-matrix-alarmcarry-ea`: 4*

## Audit fixes (chain-audit items 1, 2, 4, 5, 8, 9, 11 to 14)
- Applied. Dropped from the chains: release-0 trip smoke only. lot-repair-older and page-copy-save run in both release-3 and the
  1228 ea169 queues: compared 12-31, not identical (build pins and agent package, iniBase; 1228 sets ini Clouded.Born=1;
  release-3 adds callSites=false, iniDiffOk, a longer logForbid for page-copy-save and neverLogControl for lot-repair-older).
  Both kept.
- require-stricter in l1-generic-families: kept. The repro lets `once:<callback>` pass on purpose and the queue's count regex
  FAILs it; JunkPile count 2 or more is the documented expectation. pending-once (reload-world-1229-ea): safe, see above.
- Silent-wait guards: every release re-cloud wait has progress on native_log recloud lines (maxS - 5; gapb-farwake NPC wait
  115 s, FAIL not hollow). Audit V left: unregistered-pin 20 (final repin). J left: budget, older-lines and two require-stricter
  (alarmcarry, trip-wait-stuck), not judged in this round.
- Item 5 (safespot-asleep-save): unchanged. The hold starts at earliest at arm time and lasts 120 s; the save is asked at about 90 s and the held task does not run during the save [inferred]. Open: no step checks that the hold began before the save.
- Item 8: no other queue requires or reports `slices=`, so the sliced catch-up has no proving job.

## Not done
- Sim-check time before a re-clouding (8 to 50 ms in one step?) is now measured by sv-proof-j3-recloud (UserDiag on, line
  required; queue.ts reports total-ms max and worst-ms max). No time limit FAILs yet; set one after the first run.
- epvenue-second-newgame (queue epvenue-second-newgame-1231-ea) rewrite: done in edf1ed978a (keeps whichever EP venue goes out), not run in game.
- route-sample dialog_expect windows are 900 s (the agent cap): if a new game takes longer, the repro needs a second
  dialog_expect. Not run in game.
- Queues were not dry-run and nothing ran in game. release-resortstaff-rerun1-1230-ea is excluded in the queue list.

## Not done (audit findings round, stopped at the context limit)
- history.ts `estimate()` is unchanged: it still falls back to run kind + save before the note's [est N min]; change it to
  job, same repro, note, kind, queue (the table and `test-audit.ts` budget lines still show the 4).
- No queue dry run, no selftest-all; time-limit mutants not run (merger).
- Table above the chains keeps the old minutes.
