# Handoff: bugfix/compile-timeout-repin-only-1212 (2026-12-12)

Stopped at the 200k context cap. Worktree: `.claude/worktrees/compile-repin-1212`.

Done and committed (cffe5f3c1): repin.ts and propagate.ts. Self-tests pass; mutants repin.ts 13/13, propagate.ts 1/1 killed.

**NOT committed: `tools/selftest-all.ts`** (compile-check fix). It is built in the worktree and `--self-check` passed before the
mutant run. The mutant run was still going at the stop and rewrites this file, so a commit then could have held a mutant.

Left, in order:
1. Wait until `gate-check.ts --run-mutants tools/selftest-all.ts` has ended (it restores the file). If it died, start it again: the next
   run restores the original from `probe-out/mutation/inflight` (main checkout). Command:
   `node tools/harness/gate-check.ts --run-mutants tools/selftest-all.ts --check "node tools/selftest-all.ts --self-check"`.
   New mutants: "compile timeout falls through", "unfinished recheck passes".
2. Read the `selftest-all.ts` diff: the line `if (r.timedOut || (r.code !== 0 && !r.out.trim())) return COMPILE_UNKNOWN;` and
   `if (e) { bad.push(f);` must be there. Run `--self-check`, commit, push.
3. One full `node tools/selftest-all.ts --timing` with no game job or chain, `gate-check --full-timing` against master, merge,
   `agent-merge.cjs finish`.

PLAN.md and docs/1010 already describe both fixes.
