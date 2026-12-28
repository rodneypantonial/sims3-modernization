# Handoff: route-frames-c-1228 (group C, branch bugfix/route-frames-c-1228, base 73326d37b)

Stopped at the context limit. Not pushed.

Done (one commit each): `RheEnterHook.EnterHook` (static tables by task id, cached static delegate), `DfFind`/`DfGuard`
(game delegate `WaitForSim.WaitForSimDelegate`, `DfRouteFn` kept declared), `SwfCycle` (`SwfPlan`/`SwfProbed`/`SwfPushStep`,
state refetched after `Replan`), `BPdHook.RunHook` (`PdEndAsNobody`, shim struct kept declared), strict list in
`tools/selftest/waitinglocals/run.ts`, regenerated `CheckLiveMap.cs`.

Run: 1.67 build OK, waitinglocals OK (frames checked in the built IL, direct callers CycleHook / DfGuard / DfFind included).

Still open:
1. EA 1.69 build (`TS3_REF_DIR=game-copy/assemblies-ea169`), hookbodies, saveaudit, householdexempt, standwait*,
   dancefloorlistdiag, rabbitholedirect / rhhousehold selftests.
2. hookbodies allow.txt lines: "one transient restart at load, accepted by Rodney for all older releases".
3. Fix-ledger rows.
4. Show the strict list fails on the old bodies (check out 73326d37b's four sources, run waitinglocals, restore).
5. `junction` game-copy in this worktree: remove only with tools/worktree-clean.ts.

Behaviour notes:
- An entry resumed from a save has no table entry: `RheMark` answers false (EA's own failure path) and no relaxed entry follows.
- The saved delegate is a method reference to `Fixes.RheMark` (our declaring type, as for any hook frame); no object of ours.
- `prankditchempty`'s live check no longer tests `sPdDoor` (generator follows the hook body only).
