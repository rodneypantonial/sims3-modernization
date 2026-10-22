# 171. Story fuzzer: seeded parallel stories that find hitches players hit

Written 2026-10-23. **Contract for the build (§1-§5); the agents fill §6+.** Goal (Rodney): find hitches we have no repro for yet by
playing the game the way players do, many Sims at once, normal and ridiculous, across ages and generations, while the measurement
tool (docs/161, 162, 166, 167) records every real hitch with its cause. Scripted and seeded, no model in the loop: a run costs ~0 tokens
and any found hitch replays from its seed and turns into a forced repro (docs/169).

## 1. Pieces and owners

| Piece | Files (owner only) | What |
|---|---|---|
| A game commands | `mods/ts3agent/src/plugin/Handlers/StoryHandlers.cs` | the new agent commands of §3 |
| B engine | `tools/harness/story-fuzzer.ts`, `tools/harness/story-census.ts` | census (§4), scheduler, actor tracking, prepare actions, `story.jsonl` log (§5), profile-world `--story` hook |
| C content | `tools/harness/stories/*.json` | personas, category weights, templates (§2), per-world weight files |
| D replay and reports | `tools/harness/story-report.ts`, small hook in `freeze-report.ts` | hitch-to-story join, seed replay, repro draft |

## 2. Template schema (`tools/harness/stories/templates/*.json`, one array per file)

```
{ "id": "kitchen-fire", "category": "normal" | "lifestage" | "chaos" | "occult" | "world",
  "weight": 1.0, "actors": [{ "role": "cook", "age": ["YoungAdult","Adult"], "occult": null, "pick": "driven" | "townie" | "new" }],
  "needs": [{ "kind": <§4 kind>, "value": "...", "prepare": true }],
  "steps": [{ "cmd": <agent command>, "args": {...}, "actor": "cook", "target": { "find": <§4 kind>, "value": "..." },
              "waitS": 20, "waitUntil": {...}, "optional": true }],
  "cooldownMin": 30, "maxConcurrent": 1, "note": "..." }
```
`{"cmd": "interact", "actor": "x", "target": ..., "label": "Read"}` runs `do_interaction` with the pie-menu label; `{"cmd": "any_interaction",
"actor": "x", "target": ...}` picks a random enabled entry from `list_interactions` (seeded). Step args may use `$actor.<role>`, `$target`, `$lot`.

## 3. New agent commands (A)

| Command | Args | Does (game's own calls; document the call in the handler) |
|---|---|---|
| `make_occult` | `{sim, type: Vampire|Werewolf|Fairy|Witch|Genie|Mummy|Ghost|Zombie|Mermaid|PlantSim|ImaginaryFriend|Robot}` | the game's own transform path per occult; refuse cleanly when the EP is absent |
| `start_fire` | `{object | sim | x,z}` | the game's fire spawner on an object/spot (a real fire with firefighters) |
| `pregnancy_advance` | `{sim, to: "pregnant"|"labor"|"birth"}` | start a pregnancy with a partner, jump its timers |
| `set_aging` | `{enabled, lifespan: short|normal|long|epic, speed?}` | the game options for aging and story progression |
| `world_census` | `{}` | §4 census answer (lots by venue, rabbit holes, objects by kind, Sims by age/occult/household, world name, EPs, season, moon) |

## 4. Census and requirement kinds

`world_census` answer is cached in `tools/harness/stories/census/<save>.json`. Requirement kinds: `world` (name), `ep`, `venue`
(community lot venue type), `rabbithole` (bookstore, library, school, city hall, spa, stadium, grocery, consignment, ...), `shop`
(register / stall objects), `object` (type: stove, pool, pool ladder, book, skill book, instrument, easel, chess, gym, telescope,
garden plot, crystal ball, dive spot, houseboat dock ...), `skillclass`, `age`, `occult`, `season`, `moon`, `pet`. `prepare: true`
lets the engine create the need when cheap (buy_object + place_object on a driven lot, spawn/make_sim, test_env season/moon);
otherwise the story is skipped and listed in the run's coverage table.

## 5. Event log (`<tag>-story.jsonl`, one line per step)

`{ "t": epochMs, "seed": n, "story": id, "run": k, "step": i, "cmd": ..., "actor": name, "simId": ..., "target": ..., "lot": ...,
"ok": bool, "ms": n, "error"?: ..., "world": ..., "save": ... }` plus `{"kind": "census"|"prepare"|"skip", ...}` lines. D joins
hitches to the steps whose windows overlap them (real-hitch classifier: story steps are harness-triggered = scenario cost, reported
per story, not dropped).

Safety: every run uses a scratch copy of the save (never a Baseline save); deaths, births, fires and aging change it. Never focus
the game window. Driven Sims 8-12 at a time; world stays the real save population.

## 9. Reports and replay (D: `tools/harness/story-report.ts`, built 2026-10-23, self-check only, no game run)

`node tools/harness/story-report.ts <tag> [--baseline <tag>[,<tag>]] [--top 10]` reads `probe-out/profile/<tag>-story.jsonl` and the
profile files `freeze-report.ts load()` reads. All times are s since the story log's first line.

- **Join.** Every Simulate iteration and publish gap >= 300 ms. The real-hitch rule is `worst-hitches.ts exclusion()`: first minute, profiler edge,
  sampler and render-paced gaps are dropped. Probe-call and repro-triggered windows are dropped too, unless a story step
  overlaps them; story steps are scenario cost and are kept per story (§5). A step's window is `[t, t + ms + 10 s]` (epoch ms),
  the same post window as a repro step. **B must log `t` as the step's start.** An event inside the windows of parallel stories counts
  in each one's row. Events outside every step window are kept as natural play. QPC is mapped to epoch with the frames.csv
  offset. Runs without frames.csv get no join (shortcut).
- **Cause columns** come from the longest iteration in the event: `cause()` class / lead bucket, slowest task (docs/166), the lock holder (`holders`,
  docs/165 §8) and the longest route-job wait key. The sync plan logged in the event gives the reason (`route async: sync plan`),
  and the top phase of its docs/164 `route phases:` split line is added in brackets. The frame service is the longest service of the slowest presented
  frame inside (docs/167 §7).
- **Tables:** by story template, by template + step (`story | step | cmd`), NEW causes, worst N, and coverage. Coverage lists, per story,
  runs, steps ok / failed, skips with their missing needs (`missing`/`needs`/`need`/`reason` of the `skip` line) and prepares.
- **NEW causes:** a facet value the baseline never had. With `--baseline <tags>`, every facet (class, lead, task, holder, wait,
  sync reason, phase, service) is judged against those runs' events. Without it, the docs/161 §3 list is used: class, sync reasons
  NoStart / Foreign / M1Pending, and the 13 route-job wait keys. That list names no tasks, holders, phases or services, so those facets are
  not judged.
- `freeze-report.ts <tag>` adds the two by-story tables when `<tag>-story.jsonl` exists.
- `--replay <tag> --from <s> --to <s> [--lead 120]` prints the seed, save and the steps of `[from - lead, to]`, the command
  `story-fuzzer.ts --seed n --replay <tag> --from s --to s`, and a queue job (`run.profile.story = {seed, replay, from, to}`,
  `asi: tested`; set it to the build the run used). **Contract for B:** `--replay` runs the seeded scheduler from the start and
  executes only the steps logged in `[from, to]`. The lead brings the state that earlier steps set up.
- `--draft-repro <tag> <hitch s>` takes the event nearest `<hitch s>` (within 5 s). It prints a `repros.json` entry to stdout:
  the cause in `bug`, a 75 s lead-in, and a docs/169 loop with an arm step (`patches {TODO_switch: "$on"}`), the story steps of the 120 s before the event
  (same story runs; `interact` becomes `do_interaction`; failed steps and `any_interaction` picks are flagged), `arms` ABBA and `until.perArm: 10`.
  The draft is unverified. The shortcut step comes once the cause is known: replace the story steps with the direct trigger.
- Self-check: `node tools/harness/story-report.ts --self-check` (fixture story log, hitches, freezes, sync and phase lines, frames).
