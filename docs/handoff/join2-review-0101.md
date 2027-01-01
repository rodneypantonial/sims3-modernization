# join2-review-0101: rule review fixes on the joined clouding branch

Branch `bugfix/join2-review-0101` from ec28c70e8f. Status at the time: not built, no suite run. Since then the builds and suites passed on e67984b0f1 (reported by the release review).

## Done
- FloorOwnerScrub docs: default 1 on Steam, Steam run cited from commit e12102561e (`dev/feature/clouding-mem-0101`). "0 hits" is the detector; the fix acted (656 and 1800 stale draws skipped). The control queue there sets `EaCrashFixes.FloorOwnerScrub` to 0 (lines 34, 106; EA copy 34, 108).
- docs/416: merged requeue behaviour, log line, decision moved from docs/51. PLAN entry too.
- `RtNcAsk`: `c.S != s` returns null, so the caller keeps its "(retry)" refusal. Not "null = free": the scan runs in the same step as the cancel, so an entry that is not found is a live Sim the id does not find. Text check with mutant added in `tools/selftest/recloud/run.ts`.
- `CloudedRecloudTrigger.cs:498`: no guard. The list only goes to `CldSimRefs`, which uses `Contains`; a null entry changes nothing.
- `TrHeld` before `TrCapture`: left on purpose, reason in docs/416.
- `routing_now` reset listed as a write; double `cloudedvisitorclear` block dropped; section 885 is now 890.

## Queues changed in 2b65a396ae..ec28c70e8f (12 active)
- Every `regexCases` item matches as it should (own script). None names FloorOwnerScrub, so the longer counter line breaks none of them.
- Timeouts 20 to 120 min per job. No placeholder pin; every pinned name is in builds.json.
- Dry run is refused in this worktree: it has no game-copy, so each pinned file is missing. Not checked where game-copy exists. The pins are older builds, not the merged one.

## Left at the time (1 and 2 have since passed on e67984b0f1)
1. One at a time, in the background: recloud (at least 1500 s), recloudtrigger, check-docs-code, queue-wiring, repro-wiring.
2. fx 167 and fx 169 script builds.
3. Confirm that the new recloud text check fails without the `RtNcAsk` line (the mutant does this).
