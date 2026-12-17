# Handoff: narrow TIMING check inputs (bugfix/timing-inputs-narrow-1217, 2026-12-17)

Status: WIP, no code change yet. Context cap hit during analysis. Branch from master 52446dd6b5. Tooling only, no game run.
No background runs left alive.

## Task (from the orchestrator)
1. TIMING checks whose `planInputs` (tools/selftest-cache.ts) list a whole top-level dir (`docs`, `tools`, `mods`, `native`, ...):
   narrow to the files they really read; keep broad (with a reason) where a check reads arbitrary docs.
2. Report before/after rerun counts for (a) a one-doc diff, (b) a `docs/index.md` diff, (c) a code-only diff (docs/1015 §11).
3. Lane `selftest-all`, gate-check (run from main tools), merge to master, master `selftest-all` (forces TIMING; master has no TIMING
   stamp since 52446dd6b5), push dev master (+ refs/notes/gates on gate PASS). Update docs/1015 §11 with the counts.

## Findings [verified, measured with probe.ts on this worktree]
- Probe TIMING set: `TIMING` lines of tools/selftest-pure.txt + TIMEOUT_S keys = 62 checks (§11 measured 50 with the real classifier;
  use the same probe for before/after so the numbers compare).
- Baseline: 53 of 62 have a whole top-level input. one-doc diff (docs/1015-pipeline-gaps.md): rerun 46, carry 16.
  docs/index.md diff: rerun 46, carry 16. code diff (tools/registry.ts): rerun 47, carry 15.
- Cause: the import closure. 139 tools files name bare `'docs'`, 217 `'tools'`, 104 `native`, 44 `release`, 42 `mods` (who.ts).
  Most closures reach a hub (queue.ts, gate-check.ts, publish-public.ts, selftest-lock.ts, cleanup.ts...) that names ~20 top-level
  entries in non-self-check code paths. Hand-narrowing per file is not feasible; per-check narrowing from a measured trace is.

## Design (agreed in analysis, not yet built)
- `tools/selftest-trace.ts` (generator, test-only): runs each listed check's self-check (`selftest-all.ts --list` gives the command)
  with `NODE_OPTIONS=--import <hook>`; the hook (prototype `trace.mjs.txt`) records every repo path read via fs (sync + promises),
  module loads (`module.registerHooks` load) and spawn/exec argument tokens that name an existing path (`git ls-files docs`, csc .cs
  args, `HEAD:path`). Only a PASS run's trace is used.
- Per check C and top-level dir T in C's static inputs: if the trace reads T itself (readdir/stat of the top) keep broad; else list
  the traced paths under T/ (a path not in git maps to its longest git prefix; prefix == T -> keep broad), minus exact static inputs.
  Write `tools/selftest-inputs.json`: `{ "<check>": { "unit": "<unit blob/tree hash at trace>", "tops": { "docs": [...] } } }`.
- `planInputs`: in `addPath`, when p is a top-level name with a valid entry (unit hash still equal) and every listed path is in git,
  add the listed paths (scan true) instead of p; otherwise broad (fail closed). Add tools/selftest-inputs.json to `CARRY_MACHINERY`
  (selftest-lock.ts) so a change to it forces full TIMING.
- Self-check (selftest-cache.ts tmp repo): narrowed entry -> listed paths, no top; unit edited -> broad; listed path deleted -> broad.
  Mutants: `narrow-ignores-unit`, `narrow-missing-path`.
- Pre-mortem: a check that starts reading a new doc through an edited import (unit unchanged) carries a stale PASS; bounded by
  CARRY_DEPTH 3 and `--full-timing`; rerun the generator after big harness changes. The selftest-cache.ts entry must be traced
  after its own edit (its unit hash changes).

## Prototype files (docs/handoff/timing-inputs-narrow-1217/, .txt so selftest-all does not scan them)
- probe.ts.txt: `node probe.ts <root> [--detail] [--names <out>]` before/after counts via `carrySelect` + `planInputs`.
- who.ts.txt: which files add whole top-level entries.
- trace.mjs.txt: the read-trace hook (env TRACE_OUT, TRACE_ROOT). Tested: fs reads, `git ls-files docs/data -- HEAD:AGENTS.md`.
- runner.ts.txt: `SCRATCH=<dir> node runner.ts <root> <list.txt> <checks.txt>`, sequential, 600 s per check. A first run did
  12 checks in ~1.2 min (all exit 0), so the 62 should take minutes, except heavy csc/selftest-all ones.

## Next steps
1. Promote trace hook + runner into `tools/selftest-trace.ts` (+ hook file), classify it in tools/selftest-pure.txt, give it a
   `--self-check` (narrowing rules on a fixture trace).
2. Build the `selftest-inputs.json` reader in planInputs + self-check + mutants; record with gate-check `--record-mutation`.
3. Run the generator, then probe.ts for after counts; docs/1015 §11 (or new §12) with before/after; PLAN.md line.
4. Then task steps 3-5 above.

## Session 2 (2026-12-17): built, not yet gated (context cap again)
Built [verified by self-checks]:
- `tools/selftest-trace-hook.mjs` (preload, from the prototype; NO_SELF_CHECK entry in selftest-all.ts) and `tools/selftest-trace.ts`
  (generator, TIMING in selftest-pure.txt): `node tools/selftest-trace.ts [--only <check>...] [--stale] [--self-check]`. Runs each TIMING
  check (selftest-all --list + classOf, TIMEOUT_S scripts heavy) with the hook, one at a time under the shared TIMING lock; PASS only;
  `narrow()` = per top: top read itself -> broad, path not in git -> longest git prefix (== top -> broad), listed dir covers its files.
  Self-check: hook records fs sync/promises/readdir, module load, git args, `HEAD:path`, node child; narrow rules.
- `selftest-cache.ts`: `unitOf`, `INPUTS_FILE`, `narrowOf` (entry valid only while unit hash equal; a top whose listed path is gone
  stays whole), `planInputs(..., traced = true)`; narrowed paths added unscanned; a path first added unscanned still scans on a later
  scanning add. Self-check: narrowed, traced=false, unit edited, listed path gone, broken file. Mutants 5/5 killed (incl.
  `narrow-ignores-unit`, `narrow-missing-path`): record with gate-check `--record-mutation tools/selftest-cache.ts --killed 5`.
- `CARRY_MACHINERY` += `tools/selftest-inputs.json` (a regenerated file forces full TIMING).
Freshness decision: per-entry unit hash (fail closed) + `--stale`; the merger reruns the generator after a fold that edits harness
hubs (doc this in docs/1015 §12 + ts3-merger.md). Known hole (pre-mortem): an edited import (unit unchanged) that starts reading a new
doc carries a stale PASS, bounded by CARRY_DEPTH 3 / `--full-timing`; node children started with an env lacking NODE_OPTIONS are not traced.
Open: generator run result (tools/selftest-inputs.json, uncommitted if absent), probe after-counts
(`node docs/handoff/timing-inputs-narrow-1217/probe.ts.txt` copied to scratch as .ts, `<root>`), mutation of selftest-trace.ts narrow(),
docs/1015 §12 (static review + pre-mortem), PLAN.md line, fix-ledger line, docs/index.md 1015 line, lane selftest-all, gate-check,
merge, master selftest-all, push.
Generator run (session 2): started, 2 checks traced in several minutes (orchestrator-guard: `.claude` broad, 7 tops narrowed;
agent-merge.cjs: 8 tops narrowed), then stopped at the context cap (no process left). It now saves after every check, so a
killed run keeps its entries. Next agent: start it first, in the background, from the worktree:
`timeout 10800 node tools/selftest-trace.ts > <scratch>/gen.log 2>&1` (waits on the shared TIMING lock per check; slow when other runs
hold it). Then probe after-counts, docs, gate, merge as listed above.
