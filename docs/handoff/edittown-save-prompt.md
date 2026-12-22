# Handoff: bugfix/edittown-save-prompt-1222

- Done: c45f09b421 fixes the six Atlas Edit Town repros; rerun queue `tools/harness/queues/atlas-paint-proof-rerun2-1223.json` (dry-run exit 0).
- Unproven: live run; the reflection/yield cause is inferred. Six other `reflect_call_async TransitionToEditTown` steps in repros.json (no EditTownState wait) are unchanged and may never enter Edit Town.
- Next: start the chain when the game is free; then push and `propagate.ts add` (harness).
- Rerun3 cause: chain.ts ignores binState (no atlas-oop.dll in Bin, D3 stand-down). Run rerun4 with `node tools/harness/night-plan.ts --start <plan.json>` (plan: probe-out/queue/plan-paint-proof-rerun4-1223.json); queue.ts now refuses otherwise. Unproven: current ts3wrap loads atlas-oop.dll (last 11-28).
