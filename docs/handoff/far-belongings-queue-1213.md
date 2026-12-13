# Belongings queue: state (2026-12-13, branch bugfix/far-belongings-1213, WIP)

Done, not run in the game:
- `tools/harness/npc-ledger.ts`: actions belong-seed, belong-base, belong-home, belong-out, belong-away, belong-check, opp-start, opp-cloud, opp-check (the header lists them). belong-out and opp-cloud wait for the re-cloud's answer. belong-out fails as hollow with the reason when the home is refused; opp-cloud fails as hollow unless the refusal says `keep <name of the NPC>;`. Self-check PASS. The mutants were NOT run (5 new marker lines).
- Agent: `belong_home` (Sims of a household stand outside on their home lot, autonomy off; a Sim in a bed refuses the re-cloud for another reason), `switch_household @far:<m>` (as @other, home at least that many m away), belong_opp takes only an NPC in the world whose home is 350 m or more from every household Sim.
- Ingredient keys "Tomato" and "Apple" [verified]: EA's `Ingredients` data (GameplayData.package, XML 0x918403294b7a0b63) has both as Ingredient_Key, and IngredientData.NameToDataMap is keyed by Ingredient_Key (EA 1.69 IL).

NOT COMPILED. The one compile for EA 1.69 gave one error (the namespace Sims3.Gameplay.InventoryStuff, removed since); belong_home, @far and the 350 m rule were written after it and never compiled.

Next, in this order:
1. Compile ts3agent: TS3_REF_DIR = game-copy/assemblies-ea169 of the main checkout, then game-copy/assemblies for Steam 1.67, TS3_BUILD_DIR apart for each, through capped.ps1, when no other heavy job runs. Show only the `error CS` lines: the failed command line is about 25 KB.
2. `node tools/harness/run-mutants.ts tools/harness/npc-ledger.ts`.
3. Two repros, appended as text before the last `]` of repros.json (a parse and stringify changes the file). Both start with the steps of `clouded-desim-return-sv` up to `clock_hour` Monday 6 and the 30 s at normal speed, without `livecensus`, with their own save and ledger name. Repeat dialog_expect before main_menu.
   - `clouded-belongings-switch-sv`: pause, belong-seed A, belong-base A, normal, switch_household @far:350, autonomy household off, belong-check A (EA's switch alone loses nothing), pause, belong-seed B, belong-base B, normal, belong-home B, belong-home A, belong-out A, belong-away A (min 1, waitS 60), belong-check B, pause, save_game, main_menu, load_save, normal 20 s, belong-away A with min 0 (only the sum: the NPCs may be back), belong-check B waitS 60, switch_household @previous, normal, belong-check A with homeIn and waitS 240.
   - `clouded-belongings-opp-sv`: opp-start, pause, belong-seed and belong-base O with household "opp", normal, belong-home with household "opp", opp-cloud, opp-check, pause, save_game, main_menu, load_save, normal 20 s, opp-check, belong-check O with homeIn and waitS 60.
   - The re-cloud waits while the game is paused: normal speed for belong-home, belong-out, opp-cloud and homeIn.
4. Queue `tools/harness/queues/far-belongings-1213-ea169.json`, two jobs, from job 0 of `desim-return-1212-far-sim-1213-ea169.json` (ini, logForbid, regexCases; every rule in use needs its case and no case may be left over). Drop the two livecensus rules and the `made sim=` rule. Job 1 also requires `^ts3fixes: recloud out lot=0x[0-9A-F]{16}`; job 2 requires `^ts3fixes: recloud refused lot=0x[0-9A-F]{16}: .*keep ` and drops the `desimreturn: removed=` rule. Check both prefixes against a real ts3native.log. Edition ea; check how newer EA queues say it.
   Packages: `ts3fixes.package.belongings-1213-ea169`, `ts3agent.package.belongings-1213-ea169`, `ts3native.asi.belongings-1213-ea169`, `ts3native.ini.belongings-1213-ea169`. The branch has native changes of integration-1212e, so the far-sim-1213 asi (int1212d) may not fit: read the version from ts3native.cpp for the version rule.
5. repro-order-check, then queue.ts --dry-run --no-preflight (waives the missing packages).
6. F8, F6, F5 of `far-belongings-review-1213.md`: not started. F5 also where DesimSave.cs ends a fade early.
7. `unloaddesim --mutate`, then ts3fixes for EA 1.69 and Steam 1.67 through capped.ps1, one at a time.

Open [inferred]: opp-cloud proves that the NPC is kept, not that the opportunity is the reason (another keep rule gives the same text). `@previous` after a load depends on the agent's static field surviving it.
