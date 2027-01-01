# Rabbit-hole cloud: three missing game jobs (handoff, 2027-01-01)

Branch `test/rabbithole-jobs-0101`, worktree `C:\ts3wt\rabbithole-jobs-0101`: `test/rabbithole-inside-0101` @ 64738d7bf6 plus
`bugfix/rabbithole-door-0101` @ 6cfb1a98a0 merged (e046e5a7b8). Stopped at the context cap: **no job, repro or agent op is written yet**.

## To write (order C, A, B; commit each when it passes)
Rules: new queue `tools/harness/queues/rabbithole-gaps-0101-ea.json` only (another agent owns `rabbithole-cloud-1231-ea.json` and the
chains in `C:\ts3wt\rabbithole-tests-0101`); repros appended to `tools/harness/repros.json` before the sweep block; `mods/ts3fixes`
unchanged; EA 1.69; pins OPEN; agent ops print one parseable line and refuse household, selected and unknown-scope Sims; decision
logic in a pure class with selftest and mutants; every regex has a good and a bad regexCases line.

- All jobs, logForbid: `recloud stage=done .*max-step-us=([2-9][0-9]{5}|[0-9]{7,}) ` and
  `recloud-auto: step max us=([2-9][0-9]{5}|[1-9][0-9]{6,}) at=`; logRequire at least one `stage=done .*max-step-us=`. Job text says what is forced.
- C `rhcloud-sim-on-lot`: ordinary community lot and a rabbit hole lot. Cloud, put a visible NPC on it, read that it stands there
  (else HOLLOW), page in. Forbid `cloudedborn: settled lot=<lot> .*lag=view`; require `census=equal` and a justified limit on request-to-loaded.
- A `rhcloud-award-jig`: award jig live (setup as repro `award-keep-check`), read it exists, take out, page in: no refusal or wait
  from the jig, jig exactly once, `census=equal`. Part 2: ceremony created while the lot is out, then page in: whole, no -7 loop.
- B `rhcloud-door-npc`: cancel an inside NPC's visit, read that it is on the door jig's users and not hidden, cloud at once.
  Forbid `at the door (retry)`; require lot out; Sim description exactly once after. HOLLOW if never at the door.

## Found (verified by reading)
- Pattern to copy: queue `rabbithole-cloud-1231-ea.json` (jobs `rhcloud-inside-*`), repro `rhcloud-inside-day-sv-1231` (boot, second
  pass, clock, re-cloud, save, reload) and `rhcloud-cityhall-sv-1231` (`list_lots` "city hall" keeps LOT, `pick_lot` + `camera` moves far,
  `recloud:{{hex:LOT}}` with retryOn, `recloud-auto:counts-snap:` / `counts-diff:`).
- Existing ops through `reflect_call Ts3Fixes.Fixes.CloudedBornCheck`: `recloud:0x<lot>`, `recloud-poll`, `recloud-in:0x<lot>`,
  `recloud-auto:off`, `recloud-rhsnap|rhids|rhwho|rhstay|rheject` (CloudedRecloud.cs `RcHarnessOp`, CloudedRabbitHoleLive.cs).
- `Fixes.AwardKeepCheck("setup")` (EventChecks.cs) opens a ceremony for the active Sim; the mayor comes from a one-shot task. The other
  two values run `GiveAward.Cleanup`, which ends the ceremony: do not call them in job A. Whether `CityHall.AwardJig` exists right
  after setup is not checked; the op must read it. RkBegin keeps `hall.AwardJig` (CloudedRabbitHoleLive.cs about line 325).
- First-try Sim exclusion: `CbClearEnsure` (CloudedBorn.cs about line 1528) counts Sims off only when `tries == 0` and extra objects
  remain; household lots never get there. `settled lot=` prints only after an earlier failed try (about line 2021).
- Door rule: `RkBegin` counts `door++` only when `CloudedRhCloudCore.DoorHolds(UdOn(), lot seen or hole on screen or near viewers)`.
- New agent op: copy `RhInsideHandlers.cs` / `RhInsideCore.cs`, register next to `RegisterRhInside()` in `SystemHandlers.cs`,
  selftest as `tools/selftest/rhinside/run.ts`.

## Checks still to run
ts3agent compile 1.69 and 1.67; self-checks of fix-repro-check, interaction-sweep-report, fixes-require; test-audit.ts on the queue;
dry run. One at a time. No selftest-all, gate or game run. `pw-stuck-save-sv` fails from the old base: known.

## Job C written (2027-01-01); A and B open
- Queue `rabbithole-gaps-0101-ea.json` (job `rhcloud-sim-on-lot`), repro `rhcloud-sim-on-lot-sv-0101`; add A and B to the same queue.
- New agent op `rh_onlot {mode: put|check, lot}` (`RhOnLotHandlers.cs` / `RhOnLotCore.cs`, selftest `tools/selftest/rhonlot`, 7/7 mutants).
  Registered at `SystemHandlers.cs` next to `RegisterRhInside()`. For B it does not cancel visits or read door users.
- Boot steps for A and B: every step of repro `rhcloud-cityhall-sv-1231` before its first `clock_hour` (born game, second pass, `recloud-auto:off`).
- Request-to-loaded limit: `log_match` step with `until` maxS (non-soft). First try: `log_match` of `settled lot={{hex16:LOT}} .*lag=view`, mustMatch `^log_match: none$`.
- `pick_lot {sim:"active"}` gives the selected Sim's home (used as the far camera spot).
- Compile: `TS3_REF_DIR=<main>/game-copy/assemblies-ea169` (1.69) or `.../assemblies` (1.67), `node tools/harness/build-agent.ts`.
- `test-audit.ts` needs `--at write`; only `unregistered-pin` is left (pins OPEN). `--dry-run` stops at the missing pins and creates a
  `game-copy` junction in this worktree: remove the worktree only with `tools/worktree-clean.ts`.
- Failing from the base, not from job C: `fixes-require` / `fix-repro-check` (`pw-stuck-save-sv`), `interaction-sweep-report --self-check`
  (10 `npctrip-*` / `pw-*` entries after the sweep block).

## Job A written (2027-01-01); B open
- Queue jobs `rhcloud-award-jig` (ceremony, then out and back) and `rhcloud-award-jig-out` (out, then ceremony, then page-in); repros
  `rhcloud-award-jig-sv-0101`, `rhcloud-award-jig-out-sv-0101`. Ceremony FORCED by `AwardKeepCheck("setup")`, never ended.
- New read-only agent op `rh_jig {mode: note|check}` (`RhJigHandlers.cs` / `RhJigCore.cs`, selftest `tools/selftest/rhjig`, 6/6 mutants).
- Not checked until run: when the jig appears (180 s bound, else HOLLOW) and whether setup runs with City Hall out (else HOLLOW).
- ts3agent compiles on 1.69 and 1.67; test-audit leaves only `unregistered-pin`.

## Job B written (2027-01-01); chain release-0101-18
- Queue job `rhcloud-door-npc`, repro `rhcloud-door-npc-sv-0101`; agent op `rh_door {mode: step|who, lot}` (selftest `tools/selftest/rhdoor`, 10/10 mutants).
- The op requires the product's own at-door condition (on the hole's or proxy's use list, `RkHidden` false, no hidden flag). The door jig's users list is only
  reported (`jig=0|1`), not required: not verified that EA ever lists a Sim there, and the product does not read it.
- `at the request`: the take-out job may reach `RkBegin` some frames later; if the NPC has left by then the job passes without exercising the door rule.
- Chain `tools/harness/chains/release-0101-18.sh` (C, A, A, B, about 155 min planned). Not run: dry run, selftest-all, gate, game.
