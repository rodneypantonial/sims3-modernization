# v0.3.5 / v0.3.6 seat route frames (oldsave-third-rerun1-1224 FAIL)

Cause: 8e10bc8adb (third fold only; not in v0.3.5, v0.3.6, master) changed ScChairHook/ScStoolHook.RouteHook and waived the
hookbodies row, so a released save's walking frame was dropped: EA cancels that one action. Fix: released bodies kept as
RouteHook_v035, waiver rows removed. Harness: make restores autonomy before saving (else "did something new: NONE" is forced),
load logs `savedstack hooks` (remapped N), oldsave-verdict has a kept-frame PASS path (self-check cases).

Not done:
- Rerun never run. Queue: tools/harness/queues/oldsave-third-rerun2-1224.json. Verdict: `node tools/harness/oldsave-verdict.ts oldsave-third-rerun2-1224`.
- Reload 267 to 271: 4 new adults on community lots (wellness center, overlook, cemetery, library), unique ids and names.
  Role fill on load is inferred, no control run. The count check is unchanged, so the rerun may FAIL on it again.
- VenuePickHook.PickHook/FindHook have the same kind of waiver (tools/selftest/hookbodies/allow.txt): check them.
- ScriptError xml of make and load: no exception line matched, not analysed.
