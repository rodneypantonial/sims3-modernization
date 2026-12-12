# 407. Build lane quality gate (2026-12-10)

Rule: AGENTS.md "Build lane quality gate". Tool: `tools/harness/gate-check.ts` (`--branch <b> [--base <ref>] [--json]`, `--record-mutation`, `--self-check`). Exit 0 pass, 2 fail.

## Evidence the checks read
- selftest: `probe-out/selftest/<tree sha>.json` in the main checkout, written by every `tools/selftest-all.ts` run (tree of the working copy via a temp index, so it still matches after the commit; `partial: true` for `--only` / `--ci` runs, which fail the gate). A different tree = stale.
- mutation: `probe-out/mutation/<blob sha of the file>.json` from `gate-check.ts --record-mutation <file> --killed N [--survived N --equivalent a,b]`; needs killed >= 1 and no survivor outside `equivalent`. A `.ts` with an inline `MUTANTS` list in its self-check counts without a record. Core file = `mods/*/src/*Core.cs` or logic under `tools/**/*.ts`; it also needs a selftest naming it (or a `--self-check` for a tool).
- docs: a changed `docs/*.md` has "pre-mortem" and "static review"; code changed also needs PLAN.md and `docs/data/fix-ledger.jsonl` in the diff.
- build and queues: native/mods change needs a `builds.json` row naming the lane slug; each changed queue passes `queue.ts --dry-run` in the branch's worktree (its parse enforces `regexCases` for every log regex).
- household (WARN): added line with cap/skip/throttle/teleport/defer in `.cs/.cpp/.h` and no `HhExempt` / `HouseholdExempt` within 30 lines.

A pass writes `probe-out/gate/<branch>.json {sha}`.

## Wiring
- ts3-merger agent and ts3-agent-merge skill run it on every input branch before folding; exit 2 = refuse that branch.
- queue.ts: a queue with `"gateBranch": "<branch>"` refuses to start (live only, not `--dry-run`) unless the stamp sha equals the branch tip; `"gateWaived": "<reason>"` overrides. Queues without `gateBranch` are not checked (the build's source branch cannot be derived from the pinned set name), so lanes set it and the merger gates fold inputs.
- ts3-lane-builder agent carries the 9-step checklist.

## Rule: player options at apply time (2026-12-10, docs/409 row 9, 15, rule 4)
Any far-model, catch-up or clouding life event or day plan (age, death, move, occult, pregnancy, career day, NPC day plan) reads EA's own option at the moment it is applied, never cached: no field, no value copied at start, no read in a setup pass. The option can change mid-game (free will, Seasons holiday calendar, story progression, aging). A pure core takes the option as a parameter or a probe delegate; the game side calls EA's getter inside the call. Pin it with a shape test (no field, getter inside the body) and a mutant that caches it. Household, selected and unknown-scope Sims are excluded before the option is read.

## Pre-mortem
- Stamp written from a dirty tree that differs after the commit: tree key mismatches, gate fails (safe side).
- Queue hook not live-tested (a chain held the queue lock before the hook): read-checked only; first live use must confirm the refusal text.
- Household check is a line heuristic: false positives are WARN only, misses are possible; the rule-reviewer stays the real check.
- Mutation records are self-reported by the lane; the gate checks presence and counts, not that the mutants were meaningful.

## Static review
Diff reviewed against this doc: checks 1-5 map 1:1 to the lines above; `--self-check` covers every check (pass and fail cases).

## Speed (2026-12-12, branch `bugfix/gate-check-speed-1212`)
- **Cause [measured]:** one `queue.ts --dry-run` took 61-70 s on the loaded machine, ~85% of it in `preflight.ts` `matchRule` (can this log regex match a line of the pinned build). Each dry-run is its own process, so every queue computed the same regexes against the same builds again. Hundreds of queues: a lane built on an unmerged fold diffs against master, so every queue of the fold counts as changed (~634 for a lane on `merge/1208z-1211`, 1 against that fold head).
- **Verdict cache:** `tools/harness/dryrun-memo.ts`, preloaded into each dry-run with `node --import`, keeps `matchRule` verdicts in `probe-out/gate-memo` of the main checkout. It is a pure function; the key holds the regex, the flag, every candidate string of the pinned build and the text of the lane's own `preflight.ts` plus imports. Every dry-run still runs. A whole dry-run is not cached: it reads saves, the Bin state, installed worlds and git, which no list of inputs covers. The wrapper is added at load time, so lanes get it without a commit. Second run of the same queue: 3 s, same output.
- **Base:** a changed queue that is byte-identical to the base's tip is dropped (with several merge bases `git diff base...branch` lists queues the base already holds). For a lane on an unmerged fold pass `--base <fold head>`; that gate covers only the lane, so the fold head needs its own pass.
- **Run it from any checkout:** `node tools/harness/gate-check.ts --branch <lane>` reads the commit, and dry-runs in the worktree that has the lane checked out, with that worktree's `queue.ts`. The stamp is the same file with the same fields. Conditions: the lane is checked out in some worktree, and the selftest stamp of its tree exists (`selftest-all.ts` still runs in the lane). New row `tip`: FAIL when the branch moved during the gate, WARN when its worktree has uncommitted edits.
- Dry-runs: at most 4 at once whatever `--jobs` says, low priority, killed (a FAIL that says so) after 600 s instead of 120 s.

### Pre-mortem (speed)
- A later `matchRule` reads something outside its arguments (a file, an env var): the key misses it. `PREFLIGHT_DEBUG` is the only such read today and only prints.
- `matchRule`'s signature changes: the wrapper finds no match and the gate is slow again, never wrong.
- `--base` names a fold that never passed the gate: the fold's own queues go unchecked. The gate does not test this.
- Two gates at once run 8 dry-runs; the limit is per gate.

### Static review (speed)
Diff reviewed against this section: no row removed, the dry-run verdict is still exit code 0 and nothing else; `--self-check` covers a changed input (strings, code, regex, flag) and failing dry-runs in the parallel run; mutants killed 12 of 12 (gate-check) and 10 of 10 (dryrun-memo).
