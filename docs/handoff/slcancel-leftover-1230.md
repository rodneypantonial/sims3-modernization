# Handoff: slcancel-leftover-1230

Branch `bugfix/slcancel-leftover-1230`, worktree `C:\ts3wt\slcancel-leftover-1230`, base bb1c255654. Design: docs/384 §17.

## Open
1. DONE: native selftest green (`out-slc\ts3native.asi`, build.cmd); mutant without `ClSlReap` in `ClSlCancel` fails at clouded-sliced-test.h:303.
2. EA set (ts3fixes, agent, ts3native.asi from one build), builds.json row (branch, commit, lineage), PLAN.md, fix-ledger row.
3. Forced repro queue (not written): start a sliced page-in, quit to menu mid-slice, new load of the same world in the same process, page the lot in, require `leftovers .. destroyed=[1-9]` and `owned-elsewhere=0`, forbid `identity collisions=[1-9]`, all objects, save and reload. HOLLOW without `cancelled lot=.* why=quit slices=[1-9]`. Needs audit before any run.
4. selftest-all, gate-check, push: not allowed for this lane.

## Answers
- v0.3.7 has no sliced page-in (`clouded-sliced.inl` not in the tag): not affected. Release base bb1c255654 is.
- Other cancel reasons: only quit calls `ClSlCancel`; `ClSlDrop` (lot left the world tree, pending quit) had the same leftovers, fixed too. Faulted fiber still leaves them.
- References/save [inferred]: the lot's objects take fresh ids; managed `CiResPageIn` remaps only released references and held urns. Outside references by old id (inventory, ownership, Sim state) point at the hidden orphan, then at nothing after a restart if saved.

## State 2026-12-30, second agent (stopped at context cap)
Committed, NOT verified (no build result, no mutant, no dry run):
- `SlicedPageInCheck`: `quitwant:<n>` holds after n slices (plain `quitwant` = 1), `quitid` (decimal lot id), `quithex` (X16).
- clouded-sliced-test.h: `ClSlDrop` (lot gone) leftover asserts. Mutant still to run: remove `ClSlReap` in `ClSlDrop`. This replaces a second live job.
- precheck.ts need `quitMidSlice`.
- A native build (`build.cmd out-slc`, log `C:\ts3wt\_selftest-logs\slcancel-leftover-1230-build.log`) was running at commit time: check it.

## Review verdict: SAFE TO RUN. Do these BEFORE building the EA set
1. `ClSlReap` (clouded-sliced-ops.inl ~l.90): `__try` inside the loop, count faults in the `leftovers` line. Rerun native selftest and mutant.
2. Repro covers two quit moments: (a) mid-create, (b) the slice right after the script drain (`CL_SL_END`, clouded-sliced.inl:153). If (b) needs a trigger, make it test-only and inert in player settings.
3. Both require: destroyed = made (zero-record skips logged separately), owned-elsewhere=0, 0 faults, 0 collisions after loading the world again, no managed exception.
4. Check whether ts3fixes still reads remap pairs naming destroyed ids after a mid-session drop. Report; fix only if small and proven.
5. docs/51 lines: 0x935760 (1.67) has only two direct callers, 0xC7135D add and 0xC701C6 remove, so objects still in the loader have no owner [verified 1.67]; 0xD745A0 queues only ids known to the script host [verified 1.67]; quit right after the drain queues managed Dispose [inferred].

## Repro design (not written)
- Base: repros.json `quit-sliced-ip` (IP, hold fill, `quitwant:20` instead of `quitwant`; 1 slice may make 0 objects). New entry above the `sweep-*` block.
- Before the quit: `quithex` and `quitid` with `"keep": {"q": ""}` / `{"qd": ""}` (empty path keeps the whole answer).
- After quit and new load, `log_match` steps: `cancelled lot=0x{{q}} why=quit slices=[1-9]` and `leftovers lot=0x{{q}} made=[1-9]` (preNeed `quitMidSlice` = HOLLOW); `owned-elsewhere=0`; `destroyed=[1-9]`.
- Page in: `SlicedPageInCheck want:{{q}}`; require `born pagein-native lot=0x{{q}} rc=0 objects=\d+ vanilla=\d+ census=ok`; `identity collisions=[1-9]\d* .*page-in lot=0x{{q}}` must answer `^log_match: none$`.
- Pause, `lot_objects {lot: {{qd}}}` keep `n: "objects"`; `save_game Repro-slcancel-leftover` (name in no repro today); `load_save reload`; `want:{{q}}` again (REFUSED not clouded = loaded from the save); `lot_objects` must show `"objects":{{n}}`; repeat the collision check.
- Queue: copy shape from queues/quit-reload-join-1229-reload-ea-rerun3-1230.json; `gateBranch` this branch; iniBase game-copy/ts3native.ini.release-queues-1230-ea169 (main checkout); logRequire / logForbid; regexCases for every regex.
- Then: EA set (ts3fixes via tools/setup/build-fixes.ts, agent, asi), builds.json (tools/builds.ts), fix-ledger row, docs/384 §17 note, check-docs-code, test-audit, dry run.

## Note (same day, after 183a4cf4ce)
- `build.cmd out-slc` ended `selftest ok`, but someone else edited clouded-sliced{-ops.inl,.inl,-test.h} during the run (review items 1 and 2: per-object `__try`, `quitwant:drain` native hold bit). Those edits are uncommitted and not mine; the build result does not prove them. Rebuild.
