# rabbithole-cloud-1230

Branch `test/rabbithole-cloud-1230` from bb1c255654, worktree C:/ts3wt/rabbithole-cloud-1230 (game-copy is a junction). Stopped at the context limit. **No run-ready queue yet**: the 12-30 fix below needs a new ts3fixes package first.

## Facts
- Rerun `clouded-rabbithole-1211-rerun2-1213(-ea)`: archived in `tools/harness/queues/archive/`, pins int1212e, no result file and no result in PLAN.md or the docs. A time-limited log search gave no hit. Treat as never run [inferred].
- Worker fix c640e8e18c and deeds fix bc18123592 are in bb1c255654 [verified].
- Third fault, docs/1003 §8 [verified in the source]: `RcStale` always refused a rabbit-hole lot in the in-play trigger. Fixed in `CloudedRecloud.cs`, not compiled.
- Pins in use now: `clouding-final-prep2-1230-ea169` (native 0.36.379-rcm1230, commit 0d349b5f79). mods and native do not differ between that commit and bb1c255654, so its asi and agent can stay; ts3fixes must be rebuilt with the fix.

## Next
1. Read what docs/1003 §8 lists as unread: `ClKeptOn` against `RkKept` in `RcDropEnd` (left counted twice?), `RcTaskPre` on a rabbit hole, the rest of `RcFinish` (compare by id), pair number check, the save path of a CL_KEEPS lot.
2. Build ts3fixes for EA 1.69, register it (branch, commit, lineage clouding-release).
3. Test ini: copy `game-copy/ts3native.ini.release-queues-1230-ea169` to a new name with `RabbitHoleCloud=1`.
4. Queue: base on the archived EA rerun2 (`sv-rh-auto`, `sv-rh-on`; `sv-rh-off` as baseline) with the header, pins and save rules of `spawnclear-proof-merged1-1230-ea.json`. Remove the int1212e version regex; use 0.36.379-rcm1230.
5. Still missing in the repros: a save to a NEW name with the lot out plus a clean reload; proof that the rabbit hole is usable (a Sim enters while the lot is out); HOLLOW with a reason when no lot went out or nobody was inside. `recloud-auto-rabbithole-sv` steps 9-12 are the base. Look at 3521030bf5 and 6198e613e9 (branch bugfix/until-verdict-1228, not contained here): they change the until rules of `recloud-rabbithole-sv`.
6. preflight, test-audit.ts, queue dry-run, then the lane gate.

## Added job: a resort with a rabbit hole (Rodney 2026-12-30, not started)
- World: Isla Paradiso, a resort that is not changed (or Sparkling Sands), its rabbit hole intact, `RabbitHoleCloud=1`.
- PASS: the resort goes out in part (`recloud rh-keep` and `recloud out` for that lot); rabbit hole and door jigs stay live; staff keep their hire records and roster; resort-owned objects come back by id; guests or tourists keep their room; a save under a new name reloads clean.
- HOLLOW with a reason when the resort never went out. Log the rule that refused it (`recloud refused lot=...` or the `recloud-auto` summary line).
- Read first as a base: repros `clouded-resort-ip`, `clouded-resort-own-ip`, `resortstaff-keep-ip` (tools/harness/repros.json) and `CloudedResortStaff.cs`. First check that the chosen resort really holds a `RabbitHole` object.
- Another read-only agent traces the resort code path; its findings go to the main agent and must be read before the build.
