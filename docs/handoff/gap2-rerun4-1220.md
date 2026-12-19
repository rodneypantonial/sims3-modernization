# gap2 rerun4 (2026-12-20): handoff (agent 1 stopped at context cap)

Lane `bugfix/gap2-rerun4-1220`, worktree `C:\ts3wt\gap2-rerun4-1220` (game-copy junction made), from dev
`bugfix/gapb-liveness-farwake4-1220` @10d6fbf34; merged dev gap2-rerun3-1219 (already in) and gap2-faraway2-1219 (docs/405
conflict resolved: faraway section renumbered 22). Nothing built, nothing pushed, no queue, no chain, no PR #3 post yet.
Input logs: `C:\ts3wt\gap2-rerun3-1219\probe-out\queue` (queue clouding-gap2-rerun3-1219, build 834bfa153) and
`C:\ts3wt\gap2-faraway2-1219\probe-out\queue` (clouding-gap2-faraway-rerun2-1219, build f0b8c6969); triage-pack-*.md there.

## Triage so far
- **gap2-destroy-gate: hollow repro.** Agent choose skipped pregnant Justine but took Marty Keaton (same household):
  job log 33 `npc_home_recloud ... {"homeId":"0x6C11001B8B52BB30","chosen":"Marty Keaton"}`, ts3native 3695
  `farrebuild: tied lot=0x6C11001B8B52BB30 sim=Justine Keaton why=pregnant`, 3697 `recloud refused ...: a household lives here
  (desim kept: keep Justine Keaton; )`. Guard correct. Fix to write (ask the mod, no guessing): ts3fixes read-only harness op
  `recloud-would:<hex>` in RcHarness (CloudedRecloud.cs ~2681, next to recloud-instate) answering ok / refuse+why from the SAME pair
  RcRankNpc uses (CloudedRecloud.cs:3017-3019: `RcWouldRefuse(lot)` then `UdOn() && UdKeepers(lot, out kr)`); agent
  ReproHandlers.cs NpcHomeRecloud choose (line ~800) calls it per candidate home and skips refusals (unknown op = old mod: keep
  current behaviour; none ok: first candidate + "would" reason in the reply so the recloud step names it). repro
  clouded-destroy-gate-run-sv step 11 pick_sims count 8 -> 16. Needs ts3fixes + agent EA builds.
- **gap2-festival: hollow repro.** Case 1 now works (job log 37 `recloud out lot=0x7D6F001A00D62480`, preload off step OK).
  Case 2 (step 23): winter kick ran at 4:00 (log 44: `season=5 ... venue=ConstructionFestival hour=4.93`), clock to 0:00, route
  blockers cleared, then `festival notice pending (markers=1 sub=kEP8_Festival)` (CloudedFestivalCore.Hold, guard correct).
  Fix to write: after step 22 add the same second 0:00 jump + festival-state wait as steps 13/14 (EA's re-armed FestivalTNS notice
  passes), likely also before step 28. Repro only.
- **gap2-claims-tied: FAIL "step failed", NOT classified yet (ours until proven).** Step npc_ledger check far-claims-tied:
  `1 difference(s): Gobias Koffi (held): record but no Sim, home 6C11001A7D98EA10`. Grep ts3native (claims-tied-2202) for Gobias
  Koffi / 6C11001A7D98EA10 (desim/farrebuild/desimreturn) to see whether our desim dropped a held record (our bug) or the ledger
  check is wrong.
- **gap2-far-away: not looked at.** Job log FAIL: `fewer than 3 NPCs are away with a home that is out`; grep the -2215
  ts3native.log for `recloud refused|recloud in-why|desim kept|native begin` to list the refusal reasons per home.

## Then
Queue `tools/harness/queues/clouding-gap2-rerun4-1220.json` (4 jobs, gateBranch this lane, copy pins from rerun3 + faraway-rerun2,
new ts3fixes/agent tags if built), builds.json, fix-ledger, docs/405 section 23, regexCases, dry run; selftest-all, gate-check,
push, chain after the real tail (`worldquit-reset-1220` at 06:25), autoshare (also say why gap2-rerun3's autoshare never posted:
check C:/ts3wt/_selftest-logs/chain-autoshare-gap2rerun3.ts and its log), rc4-ea-handoff.md top line, PR #3 note.
