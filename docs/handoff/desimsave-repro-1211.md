# Handoff: desimsave-repro-1211 (2026-12-11)

Live tests for the release blocker in `desimsave-1211.md`. Nothing ran in the game yet.

- Queue `desimsave-baseline-1211` (1208z, no fix): `bp-desim-base-make` holds NPCs far (>= 2 or hollow) and saves Repro-Desim1211; `bp-desim-base-check` is a fresh start and load. **PASS of base-check = the bug shows** (a held NPC has a record and no Sim). Then every missing Sim's home pages in, 60 s of play, and a `report:` line that is not judged: read it. Armed as backlog 25-desimsave-baseline.sh.
- Queue `desimsave-fix-1211`: the same with `ts3fixes.package.desimsave-1211`, plus clouding off, travel, and the kept test save (Wayne Bumble, Culinary L2). Backlog 25b-desimsave-fix.sh.hold: release once the package is in game-copy and builds.json of this branch, bugfix/desimsave-1211 has its gate, and the dry-run is green (it was green with the 1208z package in its place).
- `recloud-in:<lot>` does page in a home still clouded after a load [verified: CloudedRecloud.cs takes a save-load deferred row out of the sliced path and calls CbPageIn; CbPageIn binds it against the held reader].
- npc_ledger: hard = existence, household, home, job, age, relationships, resident count; needs are reported only. The travel check skips age_days (game days pass).
- load_save: an agent that answers from outside a world for 60 s in a row, or a dialog up for 60 s, fails the wait. [inferred] that the agent never answers for 60 s in a row during a healthy load (save-reload.ts relies on the same).
- 26 npc-ledger and 4 repro-loop mutants killed.
