# Merge 50a797763 (bugfix/buff-carry-fix2-1223) into feature/pagein-native-1231: NOT done (second attempt)

Stopped by the context budget guard; merge aborted. Code conflicts are solved and scripted, the rest is listed below. Ticket: `probe-out/propagate/pagein-maxreq-1231-ea-50a797763.md`.
In the final merge commit: `git rm docs/handoff/merge-buff-carry-into-pagein-1231.md docs/handoff/merge-buff-carry-resolve.cjs docs/handoff/merge-buff-carry-eol.cjs`.

## Steps (from the worktree root)
1. `git merge --no-edit 50a7977630985a021b82a3ffae24a1d4e600d93b`, `node tools/agent-merge.cjs`.
2. `git -C . checkout --conflict=diff3 -- mods/ts3fixes/src docs tools/selftest-all.ts tools/selftest-clock-trap.mjs tools/harness/save-matrix.ts tools/selftest/farsimbuffs/run.ts PLAN.md` (undoes agent-merge's work on PLAN.md, registry.md, docs/51: union for those; leaves PatchHandlers.cs resolved).
3. `node docs/handoff/merge-buff-carry-eol.cjs --fix mods/ts3fixes/src/Fixes.cs mods/ts3fixes/src/DesimSave.cs docs/405-native-event-reentry-audit.md` (line-ending conflicts: Fixes.cs then merges clean, +5 lines).
4. `node docs/handoff/merge-buff-carry-resolve.cjs`: resolves CloudedRecloud, DesimSave, DirectSave, FarSimRebuild, FarTake, UnloadDesim, RecloudCore, FarBuff. Ran OK on all; NOT compiled, result not reviewed after writing.

## Left
- selftest-clock-trap.mjs: ours (copies all property descriptors, so keeps theirs' `ts3Hidden`).
- selftest-all.ts (1 hunk): ours (same `supersede` on both sides; only ours' mutant comment matches the line).
- farsimbuffs/run.ts: theirs' `has(...)` line (with `|| RiFarRefuses(s)`), keep ours' proof-line assert above it.
- save-matrix.ts (7 hunks): union. #0, #2 both sides; #1 ours' option lines plus `held: { type: 'string' },`; #6 ours' block plus theirs' `if (p.held) {...}` block (check `p` is in scope: ours renamed the neighbour line to `at.`). Hunks 3-5 not looked at. Then `--self-check`.
- PLAN.md, docs/51, ai-usage, index, change-ledger jsonl: union (change-ledger hunk has a non-empty base: do not duplicate its 8 base lines). docs/405: one hunk after step 3, keep both sections.
- repros.json (1 hunk, ours 179134 / base 6 / theirs 2493 lines): merge driver refused the keyed merge (ours not in writer's format). Merge by repro id from stages 1/2/3, keep ours' format.

## Counter collision: real
docs/registry.md (merged) lists 9680-9687 lostsim-recreate (DesimSave.cs kDsRe), 9684-9689 buff-carry-1222 (ReinstState.cs), 9688-9690 save-trip-hold-1222. Overlap 9684-9687 and 9688-9689: the features write the same PatchCounters slots, so readings mix. Renumber the incoming buff-carry block (kRs) to a free 6-slot range (registry rows, ReinstState.cs, any queue/harness/selftest reading 9684-9689). Readers not checked.
