# Forced repros (feature/forced-repros-1229, 2026-12-29)

Base 20f51184e. Merge after merge/clouding-final-1229. Repros sit in one block above `sweep-ep1`.

## Walk stale after a save
- `recloud-walk-stale-forced-{control,fix}-sv`: `walk-hold` holds the after-save walk of a lot far from the selected Sim (60 s cap), `go_at` starts a far route, `walk-status` must read `route=far`, `walk-release`. Control (cloudedrecloudfarroute off): `stale=` 1 or more, else void. Fix: `stale=0 out=1`.
- The route ends far from the lot, not across it: that is the input the fix changes. A route across the lot is refused by the NPC hold in both arms.

## Save and family switch during a fade
- `fade-save-switch-forced-sv`: `desim_save fade=3` + save (`"mid":` 1 or more), 3 more fades with the game paused, `fading` 1 or more right before the Goth `picker_play`.

## Test ops (no new agent command)
`CloudedBornCheck` `walk-hold`, `walk-status`, `walk-release`, `fading`. Off unless a repro calls them. One test: `WalkHeld` in the recloudtrigger selftest.

## Static review and pre-mortem
- Product path change: one `if (sWsHold ...)` in the sliced walk and a stored route end. Nothing runs differently unless armed.
- Void risks: no far lot in the save-complete queue; mailbox route too short or not found; the pause does not keep a fade alive into the play flow; `fading` not callable in the play flow.

## Not checked
No game run, no repro or queue dry run, no selftest-all or gate. Compile (build-fixes, low priority) and the recloudtrigger selftest only. Queue drafts in tools/harness/queues/drafts need pins.
