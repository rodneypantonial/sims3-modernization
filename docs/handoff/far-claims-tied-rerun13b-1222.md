# far-claims-tied rerun13 handoff, third (2026-12-22)

Replaces the state, plan and counters of far-claims-tied-rerun13-1222.md (its merge facts and log facts still hold).

State: code done, compiles for EA169, unloaddesim selftest and mutants green. Not packaged for a queue, not registered, not run in game. Switch `recloudrefusalrelease`, default ON.

## Design
- `RefusalRelease` (UnloadDesimCore.cs): take -> lot. A final refusal while the lot is loaded marks its takes once; Ft4Frame wakes them, one a real second, not while their home is out. After a release no re-cloud takes that lot's Sims for 10 min (wake-loop guard, `RcBeforeTakes`).
- Retry = `(retry)` or ` in flight`. The ended 60 s wait counts as final.
- Hooks: RcOutTry (every try), RcStep (ended wait), FpoFCancel, the trigger's pre-refusal.
- The refusal line names the class and current lot of the object (RcObjText). The class of FFD200F68991EE10 is still unknown. The object check before the takes was REMOVED: it could refuse lots whose object the takes would have freed.
- Counters 9678 (releases, final and stale) and 9679 (Sims woken), row in docs/registry.md. The counter array has 10000 slots.

## Risk review [verified in code, not in game]
1. Kept takes after `(retry)`: real, also for the player-facing trigger (after its 30 s cooldown the lot can be near, seen or occupied and is then never asked; a job that throws is no refusal either). Fixed: `UhStale`, once a second from Ft4Frame, never beside a re-cloud job, gives back the takes of a lot that is still loaded 5 min after its first take. A lot that went out drops its marks, so a later page-in is not touched. Log: `refusal-release ... why=still in after 300 s (stale)`.
2. The 10 min guard: not a fault. `Holds` is read only by RcBeforeTakes, so it keeps a lot loaded and stops no wake: approach, alarm, age and home wakes do not read it. A released Sim whose home is out waits and wakes once the home is in.
- Accepted: the 5 min run in real time, so a long pause counts; the cost is that one lot stays in for 10 more min.

## Results
- EA169 build: 0 unresolved against assemblies-ea169 and against the default assemblies.
- unloaddesim: all cases pass, `--mutate` 133 killed, 0 survived.
- The earlier selftest failure was a missing `using System;` in UnloadDesimCore.cs.

## Left
1. tools/selftest/recloud/run.ts in full with mutants (never finished on this tree; text pins on the RcOutIter call sites may need RcOutTry), then recloudtrigger, householdexempt. One at a time.
2. Package, then the builds.json row `ts3fixes.package.far-claims-tied-rerun13-1222-ea169`. Build: `TS3_REF_DIR=<ABSOLUTE worktree path>/game-copy/assemblies-ea169 node tools/setup/build-fixes.ts` (a relative path fails: CS0006). The build's own refs check reads the default assemblies; for EA169 also run `node tools/static/refs-resolve-check.ts build/Ts3Fixes.dll --game game-copy/assemblies-ea169 --src mods/ts3fixes/src`.
3. Queue far-claims-tied-rerun13-1222 from rerun12 (new pin, gateBranch), dry run, test-audit. Allow for the 10 min guard: a job that asks the same lot again after a release is refused with "asked again later".
4. docs/405, docs/51 (nothing proven in game), PLAN.md, fix ledger, gate-check `--record-mutation` (133 killed).
5. selftest-all, gate, push and chain: the merger agent.

## Gate base
203c6529e is gated; 84e918d3f (faraway15) was not when the first handoff was written.
