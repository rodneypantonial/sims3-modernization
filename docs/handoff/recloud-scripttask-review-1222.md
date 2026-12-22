# Handoff: review fixes on bugfix/recloud-scripttask-refuse-1222

Done: H1 head 13416aba24 merged. Findings 2 and 3: `RcTaskPre` (contents walked from the lot vector) in the trigger pre-check, job pre-check and both harness picks; last check still before `OutBegin`; `TaskRefusal` walks contents (tests, mutants, wiring pins); `recloud` suite run.

Open:
1. Repro `recloud-scripttask-sv` (tools/harness/repros.json): replace the `place_objects` "Fish" step with `buy_object` {"type":"BirdCage","free":true,"must_place":true,"near":"lot:7787005354166349920"} (that is 0x6C11001CBF267060, the lot `clouded-save-refused-sv` re-clouds); BirdCage is a class match, no catalogue name. Op `recloud:0x6C11001CBF267060`, poll `recloud-poll` until `^recloud: (?!running )`, mustMatch the refusal for that lot; update regexCases and the queue's logRequire / note (tools/harness/queues/recloud-scripttask-1222.json).
2. Drop the fish-tank claim: docs/51-inference-ledger.md:10644 (only BirdCage, MinorPet, MarineLifeBase, Sim, Lot are Threaded, V-617-7; FishTank / FishBowlBase are not), docs/handoff/recloud-scripttask-refuse-1222.md lines 7 and 54, the queue note; grep the branch for "fish".
3. Build and register the new managed build, repin and dry-run the queue, run the `savecomplete` suite, check-docs-code.ts, push `dev`.
No selftest-all, TIMING, game run or chain start (fold gate and game test on the machine). No session line in commits.
Unproven: cost of the contents walk in the trigger pre-check; nothing run in game.
