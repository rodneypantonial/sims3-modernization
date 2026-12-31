# resortguest-tests-1231

Rerun: `tools/harness/queues/resort-guests-1231-ea.json` (pins OPEN: build of bugfix/resort-guests-1230). Not run.

- resortguest-ctl FAILed on the test, not the guest: the step `mustMatch` ran on `{"result":"..."}` with a `^lot=` anchor. The holder=0 room in the cut log line is a different, older room; the guest's own room had holder = guest (full answer in the queue jsonl, rooms=2). Same fix for the `same=yes` steps. The required line now needs holder = guest and door owner = guest, before any re-cloud.
- The never-allowed `lot-limit:` rule already lets `needed-load` through (queue.ts). The one hit was `queued-take-out ... lot=0x08F300531997D750 ms=60246 end=refused` (auto trigger in the control, page-in check in flight 60 s): a real refusal, still forbidden, may fail the rerun again. Open.
- Lines from the one producer (`CloudedLimits.Line`): take-out (finished), load (finished or refused), needed-load (goes first), play-load (refused), queued-take-out (refused). Refused counts; finished is a limit overrun with nothing dropped, but the global rule still fails it (not changed).
- ctl ts3native.log: 52 `rc=-21` = 28 `born pagein-native` (fewer than vanilla 1: 0x08F300546D514270 159 of 212, later check line 212; equal 0; more 27) + 24 `sliced-pagein: done` (no vanilla count). 13 `wbd-late` (12 lots), all passes=600, then the check's `pagein` line at passes=541 (counter reset to 540). Duration unknown: the native log has no per-line times. The main job's log has none of either.
