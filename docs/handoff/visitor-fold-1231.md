# Visitor fold 2026-12-31 (branch `merge/visitor-fold-1231`, NOT RUN in game)

From `31f78f2938` (release line): merged `merge/visitor-clear-1231` (5633b1ab7b), then the Alienware's cvl rerun11 test commit (462053cdb0).
`kCloudedVisitorClear` and `kCloudedOtherSims` stay false.

- Choices: trigger keeps both route sampling (release line) and the visitor lane's `RecloudOn()` route cross; `recloudAutoFor` stays in `recloud-auto.ts`; docs/416 Sim check section is now 11.
- Repros `visited-lots-townie-sv` / `-child-sv`: steps from 462053cdb0, `regexCases` from the release side.
- New: the pre-check asks the page-in ring (`RtRingGate`) before `VcClearNow`, so a distance refusal no longer sends visitors away first. A later refusal (movement during the job) still can.
- Checks 2026-12-31: EA 1.69 ts3fixes and ts3agent build 0, ts3native build and selftest ok; the 18 lane selftests, recloudtrigger --mutate (304 killed, 0 survived), self-checks and repro checks exit 0.
- Fixed on the way: the mutant "lost counts added objects" had a stale anchor already at 31f78f2938; `slowReply` import; three pinned-shape selftests.
- Not done: gate, chain, game run, selftest-all, builds.json rows, repins.
