# rabbithole-join-0101 (2027-01-01)

Branch `merge/rabbithole-join-0101`, worktree `C:/ts3wt/rabbithole-join-0101`, from a3ae9e825edf plus the tip 30d3dbd8ce.

## Finding
The rabbit hole product code was never missing. 7819a0a2f5 (public PR #2301 import, squashed) put all nine mods files of
test/rabbithole-cloud-1230 into the release line, and 15b135437e / 713f0e3a31 built on it. d90f9e16dc took the queue off
on a wrong reason (ancestry only showed the branch as unmerged). The merge commit a490838089 records the branch, no file changes.

## Done
- Queue `rabbithole-cloud-1231-ea` restored with all four jobs on OPEN-ea169 pins; chain 11 and 12 lines back; back in
  `final-repin-1231.js` (`--self-check` ok, 88 jobs).
- `test-audit.ts --at write`: no J lines, four V `unregistered-pin` (the OPEN pins, expected).

## Open
- Not run: compile (1.69, 1.67), selftests and mutants, queue dry-run, gate, game. No product or test code changed.
- Before a run: repin; set each `^ts3native OPEN ` line to the set's version. `gateBranch` still names test/rabbithole-cloud-1230.
- `rabbithole-resort-1231-ea` still pins the old 1231d set.
- Queue coverage: NPCs inside are checked by id (once each, not lost). Nothing checks that their interaction or shift goes on
  after the page-in. A household Sim inside (lot must stay) has no job here; rhcloud selftest and one 12-13 game job cover it.
  Missing: a job that reads each kept NPC's running interaction before the take-out and after the page-in (needs a test op).
- `RabbitHoleCloud=0` as shipped (PLAN.md "Clouding switched off"): stays off until a live PASS.
- Rule question: `RkBegin` refuses City Hall while its award jig exists (EA object makes a lot wait, up to about 180 sim
  minutes, docs/1003 sec. 14), against "EA objects neither refuse a lot nor make it wait".
- Step time (200 ms, target 50) of the rabbit hole take-out was not measured.

## 2027-01-01 second session (stopped at the context cap)
- Done: the City Hall award jig is kept live, not a refusal (docs/1003 sec. 14). rhcloud 30/30 shape, 51/51 rules, 43/43 mutants.
- NOT done: compile of ts3fixes / ts3agent (1.69, 1.67); the test agent op reading interactions of Sims inside; its use in
  `rhcloud-inside-day` and `rhcloud-inside-eject` (FAIL on lost or restarted interaction, HOLLOW if nobody inside); the job with a
  household Sim inside (lot stays loaded, interaction unchanged); test-audit; queue dry run. No game run.
- Where to add the op: harness ops in `CloudedRabbitHoleLive.cs` `RhHarness` (`recloud-rhids` lists the kept NPCs).
- Visible NPC at the door: the hold is `door > 0` in `RkBegin` (a Sim on the users list but not at the hide position), so it is the
  Sim, not an object. Read only, not changed; the "allowed for lots in view" half was not traced.

## 2027-01-01 third session (stopped at the context cap, no code changed)
- Risk A (jig created while the lot is out), by reading, not run [inferred]: no half-loaded lot and no extra wait from the jig
  alone. The first native page-in answers -7 (`clouded.cpp:2717-2719`); `CloudedBorn.cs:1979` sends it to `CbClearEnsure` in the
  same call. The jig is no ensure object, pond or kept id, so `CbSpawns` lists it and `KeepBeside` matches on the first try; Mark 5
  sets the hint and the second native page-in (`:1570`) loads. `CbKeptNote` keeps it as a spawn; `CbFinish` may move it if the
  loaded layer overlaps it. So no fix was written. A test pinning this is still to add.
- Seen on the way, not traced [inferred]: `CbSpawns` skips Sims while the native count may include them, so a visible Sim on the
  lot would fail the first-try equality (`CloudedBorn.cs:1526-1529`) and wait on the lag retries. Check `NativeLessSims` / the
  lot vector before judging.
- `door > 0` (`CloudedRabbitHoleLive.cs`, `RkBegin`) has no seen / unseen test, so an unseen lot is held too [verified by
  reading]. Not changed.
- Not done: compile 1.69 / 1.67; risk B (walking honoree or guest, household Sim on the way); rhcloud `--mutate`; recloud suite.
