# Handoff: recover refusal for desim-return's NPC (2026-12-25)

Branch `bugfix/recover-refused-desimreturn-1225`, base `merge/third-fold-1223` @ 7ebdbd1693, code commit 238b01c4cc.
Not built, not tested, not gated. No runs of mine alive.

## Cause (oldsave-reload-035, Lala Angelista)

Evidence in the third-fold worktree, `probe-out/queue/oldsave-third-rerun2-1224-*`.

- [verified, reload ts3native.log 3886-3887] `reinstate count made=0 failed=0`, `simless-by-us 0` at load; one removal in that world (`removed=1`, line 4009). So the only time Lala had no Sim is between fade (4008) and `desimreturn: made` (4048).
- [verified, NRaas source] ErrorTrap `CheckRecovery` (about 1 sim-minute after load) queues `RecoverMissingSimTask` only for a Sim with `CreatedSim == null`. So it looked inside that gap.
- [verified, NRaas source] The queued task asks `Allowed` (our hook), then `Instantiation.Perform`, which hands back an existing Sim (puts it in a safe spot, resets it) and the name is still logged.
- [inferred] The task ran after the make: `made`, `back=1 other=0` show ErrorTrap did not create her first. So a refusal only while she is missing (the original brief) would not have fired. No times in the native log; XML 03:58:55 local, world live 03:58:46 (+9 s).

## Change (done)

- `UnloadDesimCore.RecoverReturnRefused(stubOn, returnOn, player, now, until)`; `kRecoverOpenMin=60`, `kRecoverBackMin=10` sim-minutes [assumed].
- `DesimReturn.cs`: `sDrRecover` (id to deadline). Set in `DrNote` (removal) and `DrBuilt` (return), removed in `DrFail` on give-up, cleared in `DrReset`.
- `UnloadDesim.cs` `UdRecoverRefused`: new branch, NPC only (`IsPlayerDesc`), needs stub on and `DrOn()`; refuses with or without a Sim. Log `clouded-desim: recover-refused-return sim= by= has-sim= n=` (first 32).
- Differs from the brief: a just-returned NPC is refused for 10 sim-minutes, not allowed at once (see cause).
- Always ends: the deadline is set only at removal and return, never by asking; past it the mod's own answer. Sim time stands still only while paused, when the tasks do not run either.
- Selftest cases added in `tools/selftest/unloaddesim/UnloadDesimTest.cs` (waiting refused, past deadline, no entry / gave up, household, desim-return off, stub off).

## Open (in order)

1. Run the unloaddesim selftest; mutants for `RecoverReturnRefused` (drop `!player`, `returnOn`, `stubOn`; `<` to `<=`). No pure test for the set/remove sites.
2. Full `node tools/selftest-all.ts` (incremental), check-docs-code.
3. Build steam167 fixes package from the head as `ts3fixes.package.recoverret1225-steam167` (docs/BUILD.md; `tools/builds.ts register`). Check the name against `merge/v037-final-1224`'s builds.json. Never overwrite `vpickv035`.
4. Queue `tools/harness/queues/oldsave-third-rerun3-1225.json`: copy rerun2 from the third-fold worktree, keep make-035 pins, set `fixesPackage` of load and reload to the new package, `gateBranch` to the branch that will be gated, add `regexCases` for any new regex; dry-run. Read-back stays `kRepairLostSim`.
5. Repro that forces the gap: none found in the harness (`recover` steps in repros.json are unrelated), so the run alone does not prove the branch was hit; look for `recover-refused-return` in the reload log.
6. PLAN.md, fix ledger, docs/index.md line; then merger.

Note: `commit-msg` hook needs a body. Do not weaken the oldsave check.
