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
