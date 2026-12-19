# gapb-farwake / gapb-occult triage (clouding-gap-b-1219, build 75a37317a), handoff 2026-12-19

Branch bugfix/gapb-farwake-occult-1219, based on dev/bugfix/gapb-sitkeep-liveness-1219 @9cb96c492. Stopped at the context cap: diagnosis only, no fix, no rerun queue yet. The game was busy (gapb2-homeskeep job, 4 chains), so static work only.

## gapb-farwake: HOLLOW (repro), not fixed by recloud_free
- Log: `recloud: recloud refused lot=0xF5900033F11ED680: a household lives here` (step 15/16), after `farnpc lot=0xF5900033F11ED680 sim=Johnny Jones placed=on-lot visitor=Lenny Shutter home=0xF590003595C3CD30`.
- Native: refusal comes after `walk-house-end complete=True` and `pageset`; switches `unloaddesim=1`, `clouddesimkeep=0`, `cloudedrecloudhomes=0`.
- It is a static refusal, not a route one: recloud_free (sitkeep's fix) would only ask again and get the same answer.
- Code: `RcFactsBody` (CloudedRecloud.cs ~473) sets `DesimClear = kNo` when the household reference walk reaches the lot (`w.House` contains it). Then `RecloudDecide` refuses on kOccupied ("a household lives here"), which comes before kSimRefers in the rule order (CloudedCore.cs 575). So the household walk most likely reaches Johnny Jones' home. This is inferred: no `recloud refers` line is written for kOccupied.
- Likely pick path: `RcRankNpc` falls back to `any` (the first NPC home) when no home passes `RcPickOk`, so farnpc can prepare a home that is already refused.
- Next:
  1. Harness only (test op, no switch). `UhPlaceNpc` should take only a home that passes `RcPickOk`, never the `any` fallback; otherwise it answers `farnpc none accepted` (HOLLOW with a reason).
  2. Diag: on a kOccupied refusal with `DesimClear=kNo`, write `RcRefersLine(id)` (as for kSimRefers) so the via object is named.
  Both are mod code, so they need a new ts3fixes build. Then add regexCases for the farnpc step's new `none accepted` answer.

## gapb-occult: FAIL. Cause not proven; leaning hollow precondition (forced Sims never reached a park point)
- `armed: forced go-far of Vladimir Schlick (Vampire)` (13:29:24), then `force-arm 4`: `forced go-far of 4 of 4 (Hyacinth Atkins, Katelyn Missoni, Kirby Wise, Stella Striker)` (13:30:54). After 90 s plus 240 s: `farsim correct check: WRONG: nothing parked (parks 0, would park 0, park-point waits 0, aborted 0) (parked expect fixed)`.
- Native: every `farsim: hour far=0 held=0 goFar=0 demotes=0 takes=0 stood=0` is all zero across the run. Repeated `faroccult check: armed: no far-eligible occult NPC (... home 172 m, T4 needs over 250 m ...; no live record (GoFarPending) ...)`.
- Suspects, to check next:
  - (a) Shadow started with `R_far 450 m`, then `set FarRadiusM 200` (R_live 150, R_far 200). Forced go-far Sims stay GoFarPending and never park. Is the game speed normal during steps 7-11? This repro's `set_speed normal` is step 12, after the park check. If the game is paused or slow here, nothing walks to a park point. Check `speed` in the 13:25-13:32 game_state answers.
  - (b) farsim hour lines `goFar=0` even after a forced go-far: the forced path may not count, or the go-far did not start. Grep native for `force-arm` / `GoFarPending` lines after 13:30.
- Not ours / EA: no evidence either way yet. No Ts3Fixes stack beyond the check's own throw (`FarSimCorrectCheck`), which is the test assert.
- docs/2020 is Dalexlol's area: test-only changes.

## Remaining steps (for the next agent)
1. Fix both repros (above); build the ts3fixes package if mod code changes (new tag), else keep gapb-rerun-1219-ea169.
2. Rerun queue `tools/harness/queues/clouding-gap-b-rerun2-1219.json` (copy rerun1, jobs gapb-farwake + gapb-occult), `node tools/harness/queue.ts <file> --dry-run` exit 0; regexCases.
3. fix-ledger + builds.json rows (note names the branch lane), docs pre-mortem entry (docs/403 §5 or the gapb section).
4. `node tools/selftest-all.ts --base 75a37317a`, gate same base, chain `--after` the last chain, autoshare.

## Status 2026-12-19 night (fix agent, stopped at the context cap)
- Done, committed (e84dc3449): farnpc takes only a home `UD.PlaceHomeOk` accepts (NPC home, not the player's, scope known, `RcPickOk` accepts); else `farnpc <lot> none accepted (<why>)`; farnpc-visit asks again after the visitor (`none accepted after visitor=...`). Test only, no switch. unloaddesim selftest + 3 mutants killed; repro regexCases (noMatch) for both new answers. The kOccupied `RcRefersLine` diag (Next 2) is NOT done.
- Done, committed (e271d3961): the live `LoopIdleHook.IdleHook` calls `FpIdle(me)` again (merge 401741db5 dropped it; the released v0.3.5 body lacks it too, so far parking never ran: likely gapb-occult's `goFar=0` cause). Released v0.3.5 body frozen as `IdleHook_v035` (hookbodies PASS); source pin + mutant in tools/selftest/unloaddesim/run.ts.
- NOT done: ts3fixes build `gapb-rerun2-1219-ea169` (EA 1.69 refs; build the same way as gapb-rerun-1219-ea169, see docs/handoff/gapb-sitkeep-liveness-1219.md; this worktree has no game-copy junction), builds.json row (note: branch bugfix/gapb-farwake-occult-1219, lane gapb-farwake-occult-1219), two fix-ledger rows (farnpc pick, FpIdle), queue `clouding-gap-b-rerun2-1219.json` (copy rerun1; jobs gapb-farwake + gapb-occult from clouding-gap-b-1219.json, both on the new package, other pins as clouding-gap-b-1219), dry run exit 0, gate prep. No selftest-all.
- Decision for Rodney: v0.3.5 shipped without the far park point (FpIdle missing from the live IdleHook).
