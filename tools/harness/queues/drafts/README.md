# Queue drafts awaiting a build

`*.json.draft` files are not queues: the gate and queue.ts do not pick them up. Each file's `note` lists what is missing before it moves to the parent folder.
# Draft queues
Queues for tests that are still open but cannot run yet. To use one: fill in what is listed here, move it back to the parent folder without `.draft`, then pass `queue.ts --dry-run`.
- `othersims-death-1228.json.draft` (repros `othersims-death-*`, no other queue runs them): build `ts3fixes.package.clouded-death-1228-ea169` with `--on kCloudedOtherSims,kCloudedOtherSimsDeath`, stage and register it in `docs/data/builds.json`. Check the other EA pins (follow-up-fold-1224) against the branch under test.
- `clouded-other-r-1228.json.draft` (Steam, repros `clouded-other-r-{smoke,return,item,birthday}-sv`, no other queue runs them): add `asi`, `iniBase`, `fixesPackage` and `agentPackage` pins to the queue or each job (the agent package needs op `os_role`). Jobs `-save` and `-off` are covered for EA by `othersims-kinds-ea169-1228.json` (`othersims-join-role-sv` contains the save trip; `clouded-other-r-off-sv`).
- `npc-visitor-service-0101-ea.json.draft` (repros `npctrip-osvisitor-sv`, `npctrip-service-sv`), EA 1.69: every `FILL` is a pin of the joined build that holds `feature/npc-trip-resume-0101` at 25429e5ae5 or later (`gateBranch`, and `asi`, `iniBase`, `fixesPackage`, `agentPackage` per job plus the queue-level `agentPackage`). The agent needs `throw_party {include}`, `os_visitor` and `service_order`. See `docs/handoff/npc-trip-queues-0101.md`.
