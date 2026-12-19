# gap2 rerun3 (2026-12-19/20): handoff

Lane branch `bugfix/gap2-rerun3-1219` (dev), worktree `C:\ts3wt\gap2-rerun3-1219`, from `bugfix/gapa2-protest-lights2-1219` @e84a910a5.
Input: queue clouding-gap2-rerun2-1219, logs in `C:\ts3wt\gap2-rerun2-fixes-1219\probe-out\queue` (triage packs there).

## Done
- **gap2-claims-tied: hollow repro (control half).** Not our fix code. Evidence (ts3native.log of job 1835):
  - `desimrefs: kept sim=Jamie Jolina situation=VisitSituation lot=0x6C11001CBF267060 home=1` (farnpc moved Erin Kennedy onto
    the Jolina home; EA started a visit, desimsitkeep keeps its host, correct).
  - after `tied-clear-arm`: `recloud refused lot=0x6C11001CBF267060: a household lives here (desim kept: keep Jamie Jolina; )`
    then `far repro check: WRONG: Erin Kennedy body True, lot loaded True, taken False ... (tied-control expect fixed)`.
  - Fix: `tools/harness/recloud-free.ts` new arg `clearKept`: on a "desim kept: keep X" refusal whose X has a "desimrefs: kept"
    situation line, X's visit is ended through situation_clear (household refused, as for route blockers). Set only on the control
    step of repro far-claims-tied-sv (repros.json); the tied step still takes that refusal as its answer. Self-check cases on the
    real lines (match, no kept line = hollow, "far in flight" non-match). No mod code changed: package stays gapa2-protest-lights3-1219-ea169.

## Not done (next agent)
1. **gap2-destroy-gate FAIL** (no `native-defer kind=pagein ... src=ourdestroy`): classify from job 1816 logs (grep `ourdestroy`,
   `native-defer`, `destroy-gate`, `recloud`, the repro clouded-destroy-gate-run-sv steps). Our gate vs repro never reaching the destroy.
2. **gap2-festival HOLLOW**: `recloud: REFUSED lot 0x7D6F001A00D62480 is held by the preload ring (docs/384 sec. 4)`. Teach
   recloud-free.ts to wait for the ring to release (bounded, like the busy slot) or pick a lot outside the ring; regex case on that real line.
3. Rerun queue `tools/harness/queues/clouding-gap2-rerun3-1219.json` (failed jobs, `gateBranch` = this branch, package
   gapa2-protest-lights3-1219-ea169 unless mod code changes), dry run exit 0; builds.json note, fix-ledger, docs/405 entry.
4. `node tools/selftest-all.ts --base 75a37317a`, gate, chain at the real tail, autoshare; PR #3 short verdict.
