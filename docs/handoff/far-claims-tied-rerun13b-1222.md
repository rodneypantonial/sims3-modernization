# far-claims-tied rerun13 handoff, second (2026-12-22)

Replaces the state, plan and counters of far-claims-tied-rerun13-1222.md (its merge facts and log facts still hold).

State: WIP. The fix is written (switch `recloudrefusalrelease`, default ON). It has NOT been compiled, its selftest does NOT pass yet, and it has not run in game.

## Design
- `RefusalRelease` (UnloadDesimCore.cs): take -> lot. A final refusal while the lot is loaded marks its takes once; Ft4Frame wakes them, one a real second, not while their home is out. After a release no re-cloud takes that lot's Sims for 10 min (wake-loop guard).
- Retry = `(retry)` or ` in flight`. The ended 60 s wait counts as final.
- Hooks: RcOutTry (every try), RcStep (ended wait), FpoFCancel, the trigger's pre-refusal.
- RcBeforeTakes: a free object (no user, parent or inventory) whose current lot is another lot refuses before the takes.
- The refusal line names the class and current lot of the object (RcObjText). The class of FFD200F68991EE10 is still unknown.
- Counters 9678 (releases) and 9679 (Sims woken), reserved as fixes-9678, row in docs/registry.md.
- Known gap: an op that ends in `(retry)` and is never asked again (harness list) keeps its takes.

## Left
1. `node tools/selftest/unloaddesim/run.ts` stops with exit status 1 from a child process; the cause was not read (compiler error or a failing case). Fix it, then run `--mutate` (11 new "refusal release" mutants, never run).
2. PatchCounters must hold slot 9679 (int[9680]): size not checked.
3. Compile for EA169: `TS3_REF_DIR=game-copy/assemblies-ea169 node tools/setup/build-fixes.ts`, 0 unresolved.
4. tools/selftest/recloud/run.ts in full (its mutant pass has never finished on this tree), recloudtrigger, householdexempt. Text pins on the RcOutIter call sites may need RcOutTry.
5. builds.json, queue far-claims-tied-rerun13-1222 from rerun12 (new pin, gateBranch), dry run, test-audit, docs/405, docs/51, PLAN.md, fix ledger.

## Gate base
203c6529e is gated; 84e918d3f (faraway15) was not when the first handoff was written.
