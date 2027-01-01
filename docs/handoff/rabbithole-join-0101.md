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
