# Rabbit hole queues check (2026-12-31)

Queues `rabbithole-cloud-1231-ea` and `rabbithole-resort-1231-ea`. Not run. No queue file changed.

- `recloudAuto` stays unset in all four jobs. Every take-out is forced by a `recloud:` op, and the automatic trigger can hold the single re-cloud slot; the repros also send `recloud-auto:off`.
- A PASS without a rabbit hole lot going out is not possible in the RabbitHoleCloud=1 jobs: the out answer and the `rh-keep kept>=1` line are step `mustMatch`es (FAIL), a resort without a tower is HOLLOW.
- Changed in repros.json: page-in and after-save compares require `gone=0` (no SimDescription lost, town-wide); first dialog window 1800 s to 900 s. The after-reload compare still does not check `gone`.
- timeoutMin (200/170/190/140) already exceeds the summed `maxS` and `waitS` (163/133/154/103 min).

## Not covered

- A Sim inside a rabbit hole during the take-out: the jobs run at 02:00 and do not require `inside-npc` above 0. A daytime job with the existing `recloud-rhnpc` op and `inside-npc=[1-9]` would cover this without a build.
- An NPC who leaves during the take-out (`RkStays`: still hidden). Smallest step: a test-only `CloudedBornCheck` op that sends one kept-inside NPC out between two page-out slices, then a daytime job that picks its lot with the existing `recloud-rhnpc` op, requires `inside-npc=[1-9]`, and checks that the NPC still exists and was judged again. Needs a ts3fixes build.

## Added later (2026-12-31, not run)

- Repros `rhcloud-inside-day-sv-1231` (Monday 10:00, `recloud-rhnpc`, HOLLOW without NPCs inside, ids checked after page-in and after save and reload) and `rhcloud-inside-eject-sv-1231` (`recloud-askhold`, new test ops `recloud-rheject`, `-rhout`, `-askrelease`, `-rhids`, `-rhwho`).
- After-reload `counts-diff` now requires `gone=0`. Risk, inferred: EA may remove unused Sim descriptions at load; a FAIL there needs the Sim named before it counts.
- EA 1.69 compile of ts3fixes passed (`build-rh-inside/`, tag rhinside1231-ea169; uncommitted, unregistered).

Left: register a ts3fixes build from this head and add the two jobs (est 35 min each, timeoutMin from summed waits) to a queue, then dry-run. No queue runs them yet. Unknown until run: whether a cancelled NPC can walk out while the take-out holds (else the eject job is HOLLOW).

## Queued (2026-12-31, not run)

- `rabbithole-cloud-1231-ea` now ends with `rhcloud-inside-day` (timeoutMin 195) and `rhcloud-inside-eject` (145). ts3native, ini and ts3fixes pins are OPEN: the ts3fixes build must contain 713f0e3a31. At pin time also set the `^ts3native OPEN ` line in both jobs, and repin the queue-level agent package with the rest. No dry-run was done. This replaces the "Left" line above.
- The inside repros' `reflect_call` waits got `sameMaxS` = `maxS` (test-audit wait-progress).
- `rhcloud-resort-ip-1231-off` had no after-reload compare because its lot never goes out (control). `gone` is town-wide: SimDescription ids of all households at the snap that are missing at the compare (`CloudedRecloudTrigger.cs` `RtCounts`, read in source). So EA removing a Sim would also raise it without clouding (inferred, not seen in a run). The resort off job now does save, reload and the same compare (timeoutMin 170); City Hall's off job already did. Rule, in the on jobs' notes: a `gone>0` FAIL counts against clouding only if the off job's `gone` is lower.
