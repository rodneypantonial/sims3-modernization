# Handoff: recloud-trigger-1211 (context cap, 3rd agent)
Main's decisions (12-11): (1) stutter: pre-check cheap refusals before queuing, slice the costly part at ~1 ms per step, max-us
counter; the triggered job's OWN refusal walk is sliced too, with a generation stamp re-checked before the facts act and at the
commit (stale = abort, retry later, never commit on a stale walk); (2) harness defaults `cloudedrecloudauto` OFF per job except
trigger jobs; (3) keep 30 s tight idle, [inferred] in docs/416, counters.

Done (compiles; selftests green):
- WIP 2 (1d7d978ba): sliced trigger round (scan -> household walks -> one `RtPreRefusal` per step), switch `cloudedrecloudauto`.
- WIP 3 (5775132cd): `RcSlicedWalk` (CloudedRecloud.cs) for jobs the trigger queued (`RtOurs(id)` = sRtPending): refs step, then
  RcRouteLots / RcHouseLots as resumable `RcReacher`s at `RecloudTriggerCore.kSliceUs` per step; `yield return false` ends the sim
  step (`FrozenPageOutCore.Drive`: `if (!it.Current) return kRunMore;`). RcPreDecide and the facts read it via sRcOp (restored).
  `RcGen` stamp (household id, selected Sim, Sim set, per UdPlayer Sim: 1 m position cell, lot, route-end cell, queue count + head
  target, posture container) + lot ids vs census (`RcStale`) checked before the facts step and at the commit; stale = refused
  "...walk stale... (retry)", counter 6284 (reserved fixes-6284). `RtBudget`: our jobs run F steps and drop slices at 1 ms.
  Selftests: recloudtrigger 52/52 mutants (core + 19 wiring), frozenpageout 299/299 (yield-false test; 2 drifted anchors fixed).
- 77d0eedec: queue.ts `recloudAutoFor` + job key `recloudAuto: true`; set off/on after the c0 gate and after each reloadJob,
  read back (`result.unlisted.cloudedrecloudauto`), self-check ok. HARNESS CHANGE (merge between game runs only).

Left:
1. docs/416: §5 stutter design (as above; unsliceable steps left: the refs read, census, seed+write, one Destroy -> 6280 shows them),
   30 s tight idle [inferred] + counters 6282/6283, 6284; §2 static review of the WIP 3 diff; §3 pre-mortem: stale-abort rate
   while household Sims walk (1 m cell; 6284 shows it; decision for Rodney: cell size), NPC route changes during the walk are not
   in the stamp (NPCs route constantly; teleport/route gates for clouded lots [inferred]), walk ~0.7 s = ~700 steps at 1 ms.
   docs/51 §813 line for the 30 s + stamp inferences; registry 6284 row is in; PLAN.md line; fix ledger entry.
2. Build at low priority (Start-Process `node tools/setup/build-fixes.ts --tag recloud-trigger-1211`, PriorityClass BelowNormal),
   register `ts3fixes.recloud-trigger-1211` in docs/data/builds.json with sha256, `node tools/builds.ts check`.
3. Queues (copy shape from tools/harness/queues/recloud-rc1k-1204.json; set `"gateBranch": "feature/clouded-recloud-trigger-1211"`,
   `recloudAuto: true`, `scriptErrorsMax: 0`, regexCases for every regex): 3 correctness (trigger starts + outs on a far idle lot
   with `recloud-auto:now`; household-untouched + exempt lots never picked; stale abort / job-max-step-us read from
   `recloud-auto:status`) + 1 hitch-p99 ON vs OFF timing queue (ABBA, "needs quiet machine"). Dry-run each. DON'T arm a chain.
4. `gate-check --record-mutation tools/selftest/recloudtrigger/run.ts --killed 52` (and frozenpageout 299), gate-check --branch.
5. `node tools/selftest-all.ts --changed`, then the full locked run in the background, no cap, not piped into tail.
