# Belongings queue: state (2026-12-13, branch bugfix/far-belongings-1213, WIP)

Done, not run in the game:
- `tools/harness/npc-ledger.ts`: actions belong-seed, belong-base, belong-away, belong-check, opp-start, opp-cloud, opp-check (header lists them), with self-check cases and mutant lines. The self-check passes; the mutants were NOT run.
- `mods/ts3agent/src/plugin/Handlers/BelongingsHandlers.cs`: belong_items and belong_opp_state (read only), belong_seed and belong_opp (test only). NOT COMPILED. The ingredient keys "Tomato" and "Apple" are inferred.
- `switch_household @previous` finds the household by id, so it works after a load. NOT COMPILED.

Next, in this order:
1. Compile ts3agent (`tools/harness/build-agent.ts`, TS3_REF_DIR = game-copy/assemblies-ea169 of the main checkout) and fix what the compiler says.
2. Ledger: one more action `belong-out` (key): ask `CloudedBornCheck recloud:<home>` for the base's home, poll `recloud-poll` until `recloud (out|refused) lot=`, want `out`. Check the id format in RecloudCore.ParseCandidates. `opp-cloud` uses the same call, must poll too, and must want a refusal that names the keeper (UdKeepers / UdAction, UnloadDesim.cs:71-90), not the 250 m household rule: otherwise the job is hollow.
3. Two repros in repros.json, template `clouded-desim-return-sv` (Sunset Valley, shipping path: a re-cloud of the home makes the stub remove the Sims, no far stack). Two households: picker_play A, autonomy off, belong-seed, belong-base A, switch_household @other, belong-seed, belong-base B, belong-out A, belong-away A, save_game Repro-Belongings1213, main_menu, load_save, belong-away A (the NPCs may be back: then skip), belong-check B, switch_household @previous, belong-check A with waitS. Opportunity: opp-start, belong-seed and belong-base with household "opp", opp-cloud, opp-check, save, load, opp-check, belong-check with homeIn.
   The other household must live 250 m or more away, else the re-cloud is refused.
4. Queue json, template `desim-return-1212-far-sim-1213-ea169.json` (ini, log rules, regexCases), pinned to new package names; then repro-order-check, and the dry run of queue.ts.
5. F8, F6, F5 of `far-belongings-review-1213.md`: not started. F5 also where DesimSave.cs ends a fade early.
6. `unloaddesim --mutate`, the ledger mutants, then ts3fixes and ts3agent for EA 1.69 and Steam 1.67 through capped.ps1, one at a time.
