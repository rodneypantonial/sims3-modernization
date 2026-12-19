# Clouding gap2 rerun branch (2026-12-19) - WIP, stopped for a laptop restart

Branch `test/clouding-gap2-rerun-1219`, worktree `C:\ts3wt\clouding-gap2-rerun-1219`, cut from `bugfix/clouding-gap2-recloud-1219` @42d926589, merged `bugfix/clouding-gap2-hollow-1219` @24fc3c657 (no conflicts; repros.json text merge). Harness only, no rebuild.

## Done
- `recloud-free.ts`: also handles `a tied Sim uses T: Name (retry)` (the destroy-gate refusal, TrashcanIndoorWithLid / Justine Keaton): cancel the queue, ask again, never for household or unknown Sims. Self-check cases added, `--self-check` OK.
- `clouded-destroy-gate-run-sv`: choose step keeps `{{homeLot}}`; the home re-cloud step is now `recloud_free` (op `recloud:{{homeLot}}`). The other two re-cloud steps of that repro stay one-shot.
- Queues: `tools/harness/queues/clouding-gap2-rerun-1219.json` (epvenue, destroy-gate, festival, festival-vanilla, claims-tied, far-away; regexCases union; gateBranch = this branch); `save-matrix-recloud-slot-rerun1-1219.json` gateBranch repinned. Same EA pins clouding-combined-1219-ea169.
- far-away E3: raw line `ts3fixes: recloud: guard act=flush entry=E3 by=ea phase=D lot=0x6C11001AE960E9F0` -> by=ea, not our bug (EA caller; not named in the line).

## Open (not run)
- Dry runs of both queues (started, killed by the restart): `node tools/harness/queue.ts <q> --dry-run`.
- Unconfirmed: `keep` path `homeId` of the npc_home_recloud choose answer (read from ReproHandlers.cs: key `homeId`).
- Other selftests: `node tools/harness/repro.ts` repro-loop / reprostep / queue-wiring-selftest, fixes-require; repros.json parse check.
- builds.json: no new row added; pinned rows are inherited from combined (commit 095013f7d is an ancestor). If the gate refuses, add a note row for this branch.
- Chain script, autoshare, selftest-all, gate: not written/run.

## Next
1. dry-run both queues, run the focused selftests above.
2. `node tools/harness/gate-check.ts --branch test/clouding-gap2-rerun-1219` (after the slot is free), selftest-all.
3. Write `probe-out/queue/chain-gap2-rerun.sh` like the other chains; start only on Rodney's go.
