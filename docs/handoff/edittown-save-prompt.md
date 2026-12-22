# Handoff: bugfix/edittown-save-prompt-1222

- Done: c45f09b421 fixes the six Atlas Edit Town repros; rerun queue `tools/harness/queues/atlas-paint-proof-rerun2-1223.json` (dry-run exit 0).
- Unproven: live run; the reflection/yield cause is inferred. Six other `reflect_call_async TransitionToEditTown` steps in repros.json (no EditTownState wait) are unchanged and may never enter Edit Town.
- Next: start the chain when the game is free; then push and `propagate.ts add` (harness).
