# Triage: bp-careers-settle-* and sv-clouded-alarmcarry-1209 on build 1212d (2026-12-13)

Branch `bugfix/triage-bigpark-alarm-1213`, base `89f2055f3` (merge/fold-int1212e-1213). Read from the complete job logs. No code changed, nothing built, nothing run.

## A. bp-careers-settle-whole, lot 0x6C1100342B1C14A0 (Butterfly Esplanade)

**Our check was wrong (explanation A). No object of the lot is lost.**

- `parts ... objects=98 raw=118 ... spawn=19 outside=1 ... worth=73416 unlisted=0[]` [log line 4404]
- `objdiff ... total=21 ... missing=0[]`, 21 extra: 19 with `spawn=spawned` (insects, small pets, wildflowers, a gem, a seed), plus the keyboard and tip jar of a busker. [log]
- 20 of the 21 rows have `src=native+script`. Only one has `src=script`, so it is not in the lot's own list: `0xF87500F645D58C60 MinorPetBirdLarge, Yellow-Naped_Amazon, spawn=spawned`. It is the `outside=1`. [log]
- The worth is 527 short (73416 / 73943). EA's price range for this bird is 500 to 550 (handoff/bigpark-census-1213.md). Its price is not printed, so "the bird is the 527" is [inferred].
- `3183ec23b` (in this base; `0f674d325` only registers its builds) keeps such a bird out of the subtraction: count 98 + 1 = 99, outside 0, worth 73416 + 527 = 73943. It solves this log [arithmetic on the log, not run].
- The handoff of that branch expected `raw=100 spawn=1`. The real numbers are larger because 18 more spawns stood on the lot. The verdict stays the same.

**bp-careers-settle-keep does not show this fault.** The same lot passed: `rc=0 objects=99 vanilla=99 worth=73943 vanilla-worth=73943 census=equal` (line 4632). The log has no `differs` and no `objdiff` line, every `cloudedborn: pagein lot=` line is equal, and the repro ended PASS. Why the queue failed it is **not known**: the exchange folder has no queue log or results row. Ask for that row.

Neither job is the second mailbox fault: no `811c9dc5` in either log.

## B. sv-clouded-alarmcarry-1209, lot 0x0908001D21C2C960 (Crystal Springs)

Failed step: `recloud-in`, answer `recloud: in asked 0 started 0 pending 0 deferred 0`. The lot was already back, so the clock jumps ran with the lot loaded and the test proved nothing about missed time.

**The four alarm carry fixes do not explain it.** The carry worked: `out ... captured=13 global=0 left=0`, then `in ... captured=13 restored=13 owner-gone=0 target-skip=0`. [log]

**Cause: our mod guard ended the drop and paged the lot in.** Log lines 5227-5250:

    recloud: guard act=tombstone entry=E5 by=ea phase=D
    recloud: guard act=flush entry=E3 by=ea phase=D
    cloudedborn: pagein-after-flush ... why=guard-E3 deferred
    recloud in-why ... why=guard-E3 (after flush)

- EA destroyed an object of the lot between two drop slices. The guard chose "tombstone": let the destroy run, the lot stays out. [log]
- EA's `GameObject.Destroy` calls `UnParent()` itself [verified, reference]. Our `UnHook` guards that call as E3, and E3 in the drop phase always flushes and pages in [verified, `ModGuard.cs`, `ModGuardCore.Act`].
- So the tombstone answer undoes itself for a destroy that runs through `GameObject.Destroy`. That the E3 line here came from inside the E5 destroy is [inferred]: the lines are adjacent, the log has no stack.
- Not known: which object EA destroyed, and which EA caller did it. The guard line names neither.
- Same pair of lines on far-sim (handoff/far-sim-1212e.md point 5 quotes the E3 line), so it is not only this lot.

**Second finding [verified, source].** `MgTombPageIn` is called only in `CbFinish`, after the `recloud` path has left through `RcFinish`. `RcFinish` says so itself ("this path returns before CbFinish's CiPageIn"). Only re-clouded lots are ever frozen, so the tombstone list is not replayed there, and the log has no `guard tombstone` line. `RcFinish` does call `FpoKillAfterPageIn`, which is meant to apply the game's destroys again. Whether that covers a tombstoned id was **not checked**.

Can the player lose something? Nothing lost in this log: `census=equal objects=70/70 pose=equal state=equal`. The open risk is the opposite: 70 of 70 came back although EA had destroyed one, so an object EA removed may return. Cost otherwise: a wasted page-out.

### Fix design (not built)
1. `DrPlDestroyHook.DestroyHook` (`DeadRefsPerLot.cs`): when `MgDestroy` answered "tombstone", run `DestroyOrig()` with `sMgOwn++` / `sMgOwn--` in a `finally`. `MgDestroy` must then report three results, not a bool. Household, selected and unknown-scope actors never get a tombstone, so they keep the flush.
2. Read `FpoKillAfterPageIn` and `FpoDestroyNote`. If a tombstoned id is not among them, call `MgTombPageIn(k.Id)` in `RcFinish` next to `FpoKillAfterPageIn`.
3. Log: add the class, the id and the caller to the guard line; update `reGuard` in `tools/selftest/modguard/run.ts` with a real old and new line.
4. Tests: `tools/selftest/modguard` pins for 1 and 2, with mutants.
5. Check before building: with the lot no longer flushed, contained objects that EA destroys in the same call also run as "own" and get no tombstone of their own.

This fix is about 15 lines and outside `CheckReady`, the pass ceiling and `EnsureLotObjects`. It was not built because the triage reached its context limit.

### Test
`clouded-alarmcarry-sv` pauses only after `recloud out`. The lot can come back before that, as here. After the product fix, let the step fail with its reason: a check after the pause that the lot is still out.

## Next
- Build the fix above in this worktree (`.claude/worktrees/triage-1213b`), then `node tools/selftest/modguard/run.ts`.
- Rerun `sv-clouded-alarmcarry-1209` on the next build. No rerun queue was written.
- Ask Alienware for the queue log and results row of `bp-careers-settle-keep`.
