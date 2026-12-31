# Release queue state (2026-12-31, branch bugfix/release-audit-fix-1231, joined with merge/clouding-final-1231 a263245b75)

## Audit
`test-audit.ts --at write` on 34 queues, 76 jobs. Left: `unregistered-pin` only (pins and ini are renewed at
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

## Chains (at most 240 min each, release blockers first), total 462 min

### Chain 1: 232 min
- pair-mismatch-1230-ea
- release-1-matrix-ea `?--only=release-matrix-bp-smoke-ea`
- release-5-misc-ea `?--only=trip-wait-stuck`
- reload-world-1229-ea
- spawnclear-proof-merged1-1230-ea
- release-1-matrix-ea `?--only=release-matrix-bp-trip-ea,release-matrix-alarmcarry-ea,release-matrix-damaged-ea,release-matrix-pageinfirst-ea`
- release-2-famswitch-ea
- release-3-lotrepair-ea
- release-4-saveown-ea
- release-5-misc-ea `?--only=recloud-marker-last-sv,hhcleanup-keep-recorded-ea,hhcleanup-keep-unrecorded-ea`
- release-4b-saveown-control-ea
- release-0-trip-smoke-rerun4-1230-ea
- release-resortstaff-ea
- clouding-on-proof-1230-ea
- grave-save-1231-ea
- lot-page-copy-1228-ea169
- lot-repair-page-1228-ea169
- recloud-walk-stale-forced-1231-ea
- epvenue-second-newgame-1231-ea
- proof-errortrap-1231-ea
- proof-firedamp-1231-ea
- proof-fireparty-1231-ea
- proof-npccancel-1231-ea

### Chain 2: 230 min
- proof-shopstock-1231-ea
- proof-j3-1231-ea
- proof-j4-clouding-1231-ea
- proof-j5-1231-ea
- proof-j6-1231-ea
- homewake-force-1231-ea169
- proof-j2-1231-ea
- homes-at-load-1231-ea
- farwake-1231-ea
- homewake-matrix-1231-ea
- rabbithole-cloud-1231-ea
- rabbithole-resort-1231-ea
- release-route-sample-1231-ea

## Not done
- Sim-check time before a re-clouding (8 to 50 ms in one step?) is now measured by sv-proof-j3-recloud (UserDiag on, line
  required; queue.ts reports total-ms max and worst-ms max). No time limit FAILs yet; set one after the first run.
- epvenue-second-newgame rewrite (queue epvenue-second-newgame-1231-ea): at least one venue out and back complete, refusals
  allowed by name, none out = HOLLOW. See commits d41a97bf8d, a8f33b3d3c on bugfix/recloud-gap-1231.
- route-sample dialog_expect windows are 900 s (the agent cap): if a new game takes longer, the repro needs a second
  dialog_expect. Not run in game.
- Queues were not dry-run and nothing ran in game. release-resortstaff-rerun1-1230-ea is excluded in the queue list.
