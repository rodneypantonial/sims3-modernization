# Handoff: reader proxy (docs/370 §52), 2026-12-05

Branch `gaps/reader-proxy-1205`, worktree `.claude/worktrees/reader-proxy-1205` (game-copy junction made). Merged
`gaps/holders-veh-1205`, `gaps/rh-roleskip-1205`, `gaps/f-desim-stub-1205` onto `gaps/e-classifier-1205` (conflicts taken as
unions; CloudedCore api 11 = UntaggedVenue, 12 = KeepKind/KeepPlan, 13 = reader proxy core). Stopped at the context cap.

## Done
- §52 reader table per family (static, two RE passes), `CloudedReaderProxyCore` in `CloudedCore.cs`, native `CL_PROXY = 32` kept
  by the mark, scan `--reader-proxy`, census self-test 7 checks + 4 mutants (21/21 killed). ts3fixes builds clean.
- selftest-all: 0 FAIL after fixing two merge leftovers (builds.json duplicate rows, CloudedReplay raw CreateDelegate -> Bind); rewind-smoke flaked once under load, passed on rerun.
- Native selftest: failed twice on timing asserts unrelated to clouded (`selftest.cpp:7300` SrRetry, `unseenfbc-test.h:503`)
  while game chains ran; the clouded block did not get to run. Rerun on a quiet machine before merging.

## Next (in order; nothing below exists yet)
1. Switch `kCloudedReaderProxy` (Instantiator, default False; `build-fixes.ts` XML; needs `kCloudedBorn`). In `CbMark`, after
   the keep block: when on and `r == kPinned`, collect the lot's pins (CldHookPin keys + OwnableHold reason); if
   `CloudedReaderProxyCore.ProxyLot(pins)` and every served family's live rule is built, clear `f.PinnedObject`, re-Decide,
   mark with `kFlagProxy` and **no** keep rows. Only lift a family whose rule below is built.
2. Resident vehicles (simplest, do first): in `UdDescHook` Inst/Off/Pos hooks, before the original, page in
   `desc.LotHome` when it is proxy-born (`CbFirst(home, "proxy home")`), any scope. Live check: the queue's NPC with a car
   drives its own car (not `GetNpcVehicle`), `TimeOfPurchase` and object id unchanged after page-in.
3. Role givers: per proxy lot, at mark, store the earliest window start/end (from `GetRoleTimes` / `RoleData.StartTime`) in a
   managed table rebuilt at born load from ... (no objects then: needs a native row field or sidecar; native rows carry only
   count/census/worth/flags; add a mark op or encode in a `k`-like row). Live: `CbScan` must-load when `Due(now, start, end,
   lead)`, lead = 150 sim-min (fill pass period 120 + margin) - check it against `RoleManagerTask` sleep math.
4. Rabbit holes: pre-hook `CareerManager.OnLoadFixup` (and school) so a job whose saved location owner id lies on a
   proxy-born lot is not dropped; page that lot in before the first reader (any job-list UI, `ScheduleCarpool`, work start
   - 3 h, any interaction on it), then rerun `Career.OnLoadFixup`. Household careers are the household-visible case: prove
   equal career level/location/alarms vs vanilla in the queue. Re-cloud must never dispose a rabbit hole with workers.
5. Shells: mark-time record `{count, [0] penthouse, min level}` + pre-hooks on the penthouse checks, camera, greeted-lot.
6. Coordinator adds: Oasis Landing time statue (page in ahead of `CauseEffectService.BuildTimeStatues` or replay
   `BuildStatue`), small §47 replays `TubeElevator`, `HoloGraphicPlantObject`, `StereoCommunity` (safe twice).
7. Build `ts3fixes.clouded-proxy-1205` with born + vacant + desim + proxy ON (read-back), register, queue
   `clouded-proxy-1205.json` from `clouded-rhskip-1205.json` (SV + BP: household Sim to work at a born rabbit-hole lot, NPC
   car on a born home, staffed venue visit, round trip equal, `scriptErrorsMax: 0`), dry-run.
