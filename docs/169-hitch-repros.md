# 169. Hitch repros

Repros that fire one hitch cause many times per run, so a fix can be measured without waiting for play to cause it. Other agents add the script and routing sections; this file was created with the main-thread section only.

## Main thread

**Built 2026-10-22, static only: agent compiled, queue dry-run ok, never run in game.** Ledger §268.

Camera stutter in a BP camera pan is led by the services stage (docs/167 §7: 85% of the time in frames >= 100 ms). Inside it, three main-slot services hold most of it: CAS/SimService 29%, World/Service 20% (lot streaming), SwarmSystem 16% (particles) [measured, `freeze-measure-2026-10-22-bp-freeze-pan`]. Each repro below sets the triggering state directly and re-creates it in a loop for the whole window. Nothing waits for a natural event.

**Owner:** these are engine services, **Apex Radiance's area** (engine, visuals, lookups, allocator, memory; issue #32). We own routing, script and Mono. The repros, agent commands and pass rule serve both projects: Apex can measure an engine fix with them, and we use them to confirm our offload work leaves the main thread alone.

### Agent commands (`mods/ts3agent/src/plugin/Handlers/MainThreadReproHandlers.cs`)

| Command | What it does | Counters (`{status:true}`) |
|---|---|---|
| `camera_jumps {order: far\|populated, lots, dwellS, height, loops, outfits, spawn}` | Game task. Jumps the camera (no pan) to one lot after another and holds it still `dwellS` wall-clock seconds at street zoom. Lot activation needs a slow camera (docs/28 §5.2), so it waits while holding. `far` = farthest-next order, so every jump crosses the town. `populated` = lots with the most Sims, re-ranked every loop. Per jump, `outfits` Sims on the lot switch outfit (athletic or everyday, by loop parity), and `spawn` new Sims stand within 6 m of the lot centre. Each loop first removes the Sims the previous loop spawned, through `remove_sims`. Shares `camera_pan`'s generation, so either one stops the other. | `jumps`, `loops`, `outfitChanges`, `spawned` |
| `vfx_burst {names, count, radius, seconds, restartS}` | Game task. Every `restartS` it creates `count` effects on a ring around the camera target, starts them, then stops and disposes them and creates them again. Default names come from the game's own scripts: fire (`fireSystemFx`, `fireSystemMidFx`), Supernatural spells and fairies, lightning and sparkles. These are effects only, with no `Fire` object: nothing burns, spreads, kills a Sim or saves. A real fire is left out on purpose (firefighters, deaths, spread). | `rounds`, `started`, `missing` (unknown names) |

Only the in-game camera moves. The game window is never moved or focused.

### Repros (`tools/harness/repros.json`) and jobs (`tools/harness/queues/repro-check-main.json`)

| Job | Repro | Loop | Expected events [inferred] | Pass rule (`profile.frameLead`) |
|---|---|---|---|---|
| `bp-main-cas` | `main-cas-builds` | `camera_jumps populated`, 8 lots, 6 s dwell, spawn 3 and outfits 6 per jump | ~45 jumps, ~135 new Sims built + up to ~270 outfit builds | CAS/SimService leads >= 20 frames > 50 ms |
| `bp-main-lots` | `main-lot-stream` | `camera_jumps far`, 12 lots, 8 s dwell | ~35 jumps, each streaming the lots around it in and the previous ones out | World/Service leads >= 20 frames > 50 ms, and `lotAdds` >= 20 |
| `bp-main-swarm` | `main-swarm-fx` | `test_env` heavy rain (thunderstorm), camera held on the busiest lot, `vfx_burst` with 24 effects re-created every 3 s (`profile.noEnv`) | ~93 rounds, ~2,200 effects | SwarmSystem leads >= 10 frames > 50 ms |

All three jobs run 5 min on Bridgeport `Baseline-BP-Spring` with the measurement-tool settings of `tool-check.json`: `asi.0330`, frames.csv with the services split (docs/167 §7), no samplers and seed 12345. They also turn on `[LotStream] Enabled=1`, which adds lot adds per second to the seconds csv. Each job takes ~8 min, ~25 min for the queue. They are correctness checks, not timing runs (noisy-machine rule). The N values are first guesses and should be set from the first run.

### Counting the events

- **Lot loads:** the `[LotStream]` counters (docs/28 §5.5, counters v19) are already in every build. With `Enabled=1`, `stutter-profile.js` writes `lotAdds`, `lotAddMaxMs`, `lotSetActive` and related columns per second. This is the cheap native counter, and `frame-lead.ts` sums `lotAdds` after the first minute.
- **Sim builds:** there is no cheap counter. `SimService_Update 0x5F0E50` swaps a request list, and `[Verify]` counts only that list's lock (docs/42). The repro counts the builds it asks for (`spawned`, `outfitChanges` in the status step). The services table of `freeze-report.ts` shows the cost: "Services by service" lists CAS/SimService's lead count in frames > 50/100/300 ms and its ms share. Note that `freeze-report.ts` drops frames in repro step windows (+10 s). Here the whole window is one long step, so read `frame-lead.ts` instead.
- **Effects:** `vfx_burst` status gives `started` and `missing`. There is no native swarm counter.

### Pass rule: `tools/harness/frame-lead.ts`

`node tools/harness/frame-lead.ts <tag> '{"service":"World/Service","ms":50,"min":20,"lotAdds":20}'` counts presented frames longer than `ms` whose longest service (`svc1` in frames.csv) is the target. Only the first minute and the profiler edge are dropped (`worst-hitches.ts baseWins`). Repro windows count, because the repro is the cause being measured. `profile-world.ts --frame-lead` (queue `profile.frameLead`) runs it once the window ends and prints `PASS: frame lead ...` or `FAIL: frame lead ...` as the job verdict. If the services split was refused (`na`), the rule fails with that reason. Self-check: `node tools/harness/frame-lead.ts --self-check`.

### Open

- First run: `node tools/harness/queue.ts tools/harness/queues/repro-check-main.json`, then `freeze-report.ts <tag>` per job for the stage and service tables.
- I-169-1..4 (ledger §268): whether a camera jump makes lots activate within 8 s of dwell, whether spawned Sims and forced outfit changes cause SimService work led on the main thread, whether the swarm effects cost > 50 ms frames at all, and whether every default effect name exists (`missing` = 0).
