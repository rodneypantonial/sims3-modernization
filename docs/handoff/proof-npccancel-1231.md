# proof-npccancel-1231: NPC walk cancel and far route proof jobs (not run)

Queue `tools/harness/queues/proof-npccancel-1231-ea.json` (two jobs, about 25 min each, estimate only).

| job | repro | trigger | PASS |
|---|---|---|---|
| sv-proof-npccancel | proof-npccancel-recloud-sv | drain lots, off, camera away, `sim_go_home` Jamie from the library, `recloud-auto:on` + `now` | `recloud npc-cancel cancelled ... sim=Jamie Jolina`, home out, Jamie goes home again and pages it in |
| sv-proof-farroute | proof-farroute-recloud-sv | same drain, household Sim walks to the library, `on` + `now` | `recloud far-route end folded lot=0x6C11001CBF267060`, home out, walker arrives |

Jamie is shown non-household by a `look` step (not a member of the active household); the cancel line itself needs known scope.

## Far route: what the switch decides
- Lot stamp (CloudedRecloud.cs `RcGenSim`, called for household-scope Sims only): a far route end counts as none, so a household Sim starting or ending a far walk does not make the re-cloud stale. New DiagLine there (max 20, no behaviour change).
- `RtRouteTo` (CloudedRecloudTrigger.cs): for a household Sim's far route it also walks route and queue references; a hit holds the lot. No line of its own; not proven by this job.

## Checks (2026-12-31)
- test-audit --at write: exit 0 (P repro-sim-wait, pre-existing pending-ledger rows).
- queue dry run: exit 0, reach 0 errors, one WARN (cancel line format joins run-time pieces).
- ts3fixes package build (tools/setup/build-fixes.ts): ok, refs check clean.
- No selftest-all, no gate, no push, nothing run in game.

## Open
- RUN FIRST: repin. Only `ts3fixes.package.proof-npccancel-1231-ea169` holds the far-route line; asi/ini/agent stay clfinal1231d-ea169, and this branch has native changes newer than that asi, so a version mismatch can turn the mod off. Use a build set from one commit.
- Drain is a fixed 8 min wait (no "nothing left" signal found). Too short reads HOLLOW.
- A held lot without any `npc-cancel` line for Jamie also reads HOLLOW, not FAIL; read `recloud-auto:sum`.
- Jamie taking a car reads HOLLOW (blocked).
- Fix ledger / PLAN.md not updated. Scratch files `proof-npccancel-1231*` in the worktree root are untracked.
