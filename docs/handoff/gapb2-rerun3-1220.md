# Handoff: gapb2 rerun1 triage (2026-12-20), branch bugfix/gapb2-rerun3-1220

## 2026-12-20 night, agent 2 (stopped at the context cap)
- DONE item 1 (homeskeep), committed, NOT built: agent npc_records sends `sim_placeholder` (an EA Sim.Placeholder for this exact SimDescriptionId on its home lot; mods/ts3agent/src/plugin/Handlers/NpcRecordsHandlers.cs). npc-ledger check `placeholder: true` accepts only that row flag (noted), never a blanket pass; self-check cases on the real line `Leighton Sekemoto (npc): record but no Sim, home 6C11001B58EF05C0` + 2 mutants; `node tools/harness/npc-ledger.ts --self-check` PASS. Repro clouded-desim-return-homeskeep-sv: step 32 `placeholder: true`; new step 48 = paused save_game (Ft4Flush rebuilds T4 holds, game stays paused) before the no-allowance check (now step 49).
- Agent package changed: an EA ts3agent build is needed (TS3_REF_DIR absolute, builds.ts add, refs-resolve-check) before the rerun; an old agent sends no sim_placeholder, so step 32 FAILs (not a hollow pass).
- Inferred, not verified: Queries.GetObjects<Sim.Placeholder>() finds T4 placeholders (Sim.Placeholder is a GameObject: Ft4 reads p.LotCurrent). The build proves it compiles; only the rerun proves the query sees them.
- TODO: item 2 generic-decay step 18 (`place item=chocolatespoil ... tried=0`) untriaged; item 3 (build, queue clouding-gap-b2-rerun3-1220.json, fix-ledger, docs, selftest-all, gate-check, push, chain, autoshare, PR #3 note) not started.

Stopped at the context cap. Worktree C:\ts3wt\gapb2-rerun3-1220 = dev/bugfix/gapa2-timestatue-1220 @432e3fe13 + merge of bugfix/gapb2-homeskeep-decay-1219. No game-copy junction yet, no build, no queue yet.

Logs: C:\ts3wt\gapb2-homeskeep-decay-1219\probe-out\queue\clouding-gap-b2-rerun1-1219-2026-12-19-gapb2-*.

## 1. gapb2-homeskeep FAIL: ledger artifact (far-Sim T4 hold), not a desim loss [inferred, strong]
- Check 20:52:09: `Leighton Sekemoto (npc): record but no Sim ...; Gus Hart ...; Molly French ...`.
- All three were back after the desim part: `desimreturn: made sim=Leighton Sekemoto` (ts3native l.3444); step 52 (20:51:07) `removed=8 back=7 other=1 gone=0 waiting=0`, live 64 of 68.
- They lost their Sim afterwards through the far-Sim T4 hold, not desim: ts3native l.5974 `desimrefs: scrub sim=Molly French at=fade` + `farcareer: detach sim=Molly French`, l.6000 `farcareer: detach sim=Gus Hart`, l.6158 `farcareer: detach sim=Leighton Sekemoto`; no new `clouded-desim: fade` / desimreturn removed count stays 8. Ft4Demote (mods/ts3fixes/src/FarSimT4.cs:310-348) makes an EA Sim.Placeholder, DhScrub, then s.Destroy(); golive rebuilds them (same log: `farsimt4: golive sim=Susan Wainwright ... held=50min`, `farcareer: reattach ... why=handback`).
- Ledger: tools/harness/npc-ledger.ts:113-115 accepts only EA's ChildPlaceholder for a missing body; a T4-held NPC counts as "record but no Sim".
- Still to do: (a) confirm with a `farsimt4` held read-back per name (Ft4 sFt4 holds the 3 ids) - add a `t4_placeholder` flag to npc_records in mods/ts3agent (or skip far T4 in this repro: patch the far-Sim T4 switch off for the check window, cleaner: the repro tests desimreturn, not far Sims); (b) then treat a T4 placeholder like child_placeholder at npc-ledger.ts:114 with a selftest case; (c) rerun queue clouding-gap-b2-rerun3-1220.json.
- Not a v0.3.6 blocker on this evidence; no PR #3 BLOCKER post made. Unproven: that each of the 3 comes back at golive / after save+load (no reload in this run after the hold).

## 2. gapb2-generic-decay FAIL (step 18, `place item=chocolatespoil ... created=none tried=0`): NOT triaged yet.
