# Save-unsafe hook frames in the clouding fold: handoff (2026-12-22), branch bugfix/fold-waitinglocals-1222

Base: bugfix/dalexlol-proven-1222 @00ba27ac4b. Static only, no game run. **No fix is written yet**: the first agent reached its context limit after the triage.

## What goes wrong
When the game saves, it writes the script stack of every sleeping Sim, with each frame's locals, arguments and stack values; a value of our own class, a closure or an enumerator cannot be written, so that Sim's whole task fails to save. At the next load the Sim is reset once and loses the running and queued interactions (docs/1016, docs/51 section 873).

## Run
`TS3_REF_DIR=<main checkout>/game-copy/assemblies node tools/selftest/waitinglocals/run.ts`: exit 1, 54 findings plus 10 stale allow lines. The sleep triage also needs the `game-copy` junction (added in this worktree; remove the worktree only with tools/worktree-clean.ts). Triage: `node tools/waiting-hook-sleep.ts build/selftest-waitinglocals/real/Ts3Fixes.dll --report build/sl.json --emit-allow`.

## Groups (54 findings)
| Group | n | Verdict | Reason |
|---|---|---|---|
| Rabbit hole career hooks, `List<RhHhLent>` over the EA call: RhHhSchoolHook.AssignHook, RhGateManagerHook.AcqHook, RhGateCareerHook.LeaveHook/PromHook/DemHook, RhGateXpHook.XpHook, RhGateHouseholdHook.AddHook, RhGateStaticHooks.ActiveHook (2), RhHhPsHook.CarpoolHook/StartHook/EndHook | 12 | REAL | EA's body can sleep (career selection dialog, job creation) [static witness path]. Callers inside Sim interactions were found for AcqHook (ShowStage.StageJoinPerformanceCareer.Run), PromHook (WorkInRabbitHole.AfterExitingRabbitHole), XpHook (PerformanceTrick.Run), StartHook (ProSports.PlayGame.InRabbitHole); AssignHook through AgeUp.Run. The other six have a sleep witness but no Sim-task caller was confirmed: treated as REAL until disproved. It only bites while a career is lent (list not null) [inferred: a null local is saveable] |
| MtShellHooks / MtHooks, except the next row | 10 | NOT REAL | sleep triage: every call in the live range is closed and sleep-free. v0.3.6 already had the proofs; the fold changed the hook signatures (static to instance), so the 10 allow lines went stale |
| FlLotHook (2), IpCsHook (2), EtcDeleteHook, FslHudHook, CbEnsureLate `CbCheck`, RcSavePageInAll `RcLot` | 8 | NOT REAL | same sleep triage proof |
| MtHooks.AlwaysHook, AddrHook | 2 | UNDECIDED | open in v0.3.6 too (known-offenders.txt, old signature). Triage: unresolved call / a long witness path through Lot.get_Address |
| RouteBackoffHook.UfPre_v035, UfArrive_v035, UfGhostCut_v035 | 3 | probably NOT REAL | no caller or delegate to them in the DLL [read from IL]. Reflection by name, and frames resumed from v0.3.5 saves, were not checked. They do hold `UfGhostLine` over a sleep, so they are REAL if anything reaches them |
| PwGuarded (2) and its closure body (1) | 3 | probably NOT REAL | closure body runs in a LoopTask (plain task, never saved, docs/1043 G5). All EA callers of World.WaitForLot found are load-screen, CAS and blueprint UI code; their task type was not read |
| CbHomesHooks.DeedsHook, UniHook | 2 | probably NOT REAL | only caller chain: LiveModeState.Startup, OnArrivalAtVacationWorld, LocateHomeAndPlaceSimsAtVacationWorld; task type not read |
| CbRunChecks, CbJudgeLateRun, RcSaveFinish (3), CbEnsureLate enumerator, RcSavePageInAll (4), CbSaveFlush (2), SgRetry, SmLateRun | 14 | probably NOT REAL | reached only from CbTask.Simulate, the SbRunOnce delegate and the save hooks [read from IL]; the save hooks finish this work before they call EA's save. Still to read: base type of CbTask, the task that runs SbRunOnce, whether a Sim's own task can call the save (travel) |

"Probably" rows are not proofs: no allow line was added for them.

## Blind spot in the checker
CloudedRhGateSlots.cs has 48 more hook bodies with the same local over the EA call (RhSProm00-15, RhSDem00-15, RhSLvl00-15). Their stub is named `O`, not `*Orig`, so the checker does not find them. Fix them with the REAL group and teach `isOrigName` about them.
known-offenders.txt also still lists other RhHh hooks with the same local.

## Next steps
1. One shared fix for all RhHhLent hooks: `RhHhLend`, `RhGate`, `RhHhLendPeers`, `RhHhPsLend`, `RhLjEnter` return a SaveHold number (`long`, 0 = nothing lent), `RhHhUnlend` / `RhLjExit` take it, Get then Drop. Callers change only `List<RhHhLent> l` to `long l`. Special cases: `kLjSkip` needs its own number (such as -1); `RhLjEnter` and `ActiveHook` merge two lists; move ActiveHook's loop to a helper so its enumerator leaves the frame.
   Check first: SaveHold clears everything at 4096 records and at world quit/load. A lost record here means the stand-in location is not taken back, which is more than the "EA fallback" SaveHold.cs assumes.
2. Remove the fixed RhHh lines from known-offenders.txt; regenerate the 18 sleep-free allow lines with `--emit-allow` and drop the 10 stale ones.
3. Settle the "probably" and UNDECIDED rows by reading the task types, then fix or allow with that proof.
4. selftest-all: a deferred run prints only a count (`timing: deferred N TIMING checks`, line 1073). Print waitinglocals by name there, and make run.ts say clearly when the reference assemblies are missing.
5. Run waitinglocals and the rabbit hole selftests. Mutation rows are waived to 12-25.
