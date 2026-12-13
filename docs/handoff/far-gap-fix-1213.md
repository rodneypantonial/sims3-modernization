# Far gap fix 1213 (G1 placeholder paged out, G2 save with no active household)

Branch `bugfix/far-gap-fix-1213` from dev `feature/far-sim-1212d` @bff4049bf. Findings: `docs/handoff/far-gap-hunt-1213.md`
(branch `docs/far-gap-hunt-1213`), section 1. Ledger: docs/51 §849. State: ts3fixes compiles against the EA 1.69 and the Steam
1.67 assemblies, self-tests green, game NOT RUN, no build registered in builds.json, not folded into any integration branch.

Both findings were checked again before any code (our source at bff4049bf, EA members as IL in EA 1.69) and both hold; see §849
for what is verified and what is inferred. No new switch: both fixes sit inside features that are off by default
(`farsimt4`, `unloaddesim`).

## G1: our EA placeholder pages out with its home
- `FarSimT4.cs` `Ft4UnloadLot`, called as the last question of `ClearArea` (`UnloadDesim.cs`): every record whose live placeholder
  stands on the lot becomes a clouding take (placeholder destroyed, `sUhNoPh` set, stored spot kept). A record of household,
  selected or unknown scope keeps the lot loaded instead (rule `UnloadDesimCore.PlaceholderOnUnload`). Log line
  `farsimt4: placeholder to take sim= lot=`, counter 5558.
- Belt `Ft4Orphans`: an exact-type `Sim.Placeholder` that no record of ours owns, that no `AgeUpNpcSituation` names, whose
  description has a Sim or a far record and is not household, selected or unknown scope, is destroyed (rule
  `UnloadDesimCore.PlaceholderOrphan`). Called at the end of both paths of `CbFinish` (`CloudedBorn.cs`, after every census and
  save-guard check of that page-in) and at the top of `UdReinstate` (once after a load). Log line
  `farsimt4: orphan placeholder destroyed sim= lot= why= record=`, counter 5559.
- Known limits, on purpose:
  - A placeholder whose description has no Sim and no record (a save that an unfixed test build already damaged) is left: it is
    then the only mark of that Sim. Those saves come only from builds 1212c / 1208z / far-sim-1213-ea169, which are flagged not save-safe.
  - An orphan on the lot of the active household is left (scope rule). It is an invisible object; decide whether to lift this.
  - If `ClearArea` answers yes and the page-out is then refused for another reason (route, object in use), the record stays a take
    on a loaded home. It is rebuilt by the same paths as every other take (wake radius, flush, save).

## G2: a save with no active household skipped every NPC we removed
- `UnloadDesimCore.SaveScope`: with no active household only a description with no household (or none at all) counts as unknown
  scope; with one, `IsPlayerDesc` as before. `DesimSave.cs` `DsPlayer` asks it in `DsDecide`, in the fade-in-flight loop and in
  the drain test of `DsBeforeSave` (the last two are the same fault for a Sim whose fade is still running: its destroy alarm
  would be written into the file). `IsPlayerDesc` itself and every other caller are unchanged.
- Detection: the `desimsave: held ...` line gets the tail ` no-active-household=1`; counter 9363 (`fixes-9363`) counts the NPCs
  made in such saves.

## Tests
- `node tools/selftest/unloaddesim/run.ts`: rules + 8 new source pins (120 checks). `--mutate`: 108 of 108 killed, 16 new.
- `node tools/selftest/householdexempt/run.ts`: the two new `IsPlayerDesc` sites are listed in `sites.json` (inventory 492).
- `node tools/selftest/farsimt4/run.ts`, `node tools/selftest/unloaddesim/covmut.ts` (10/11, the known equivalent mutant): green.
- Not run: `selftest-all`, `run-mutants.ts`, the native build, any game job (a game chain was running).

## Left
- `node tools/selftest-all.ts` once no chain runs, then the fold (not this agent's job).
- A far-on game job that shows 5558 above 0 and 5559 = 0, and the `no-active-household=1` line (I-849-3, I-849-7). Repro ideas
  are in the hunt doc, G1 and G2 "Repro idea". No repros.json entry was added (rule of 12-13: static review, offline tests and
  a detection line are the bar).
- Register a build set if a game job is wanted: `TS3_REF_DIR=<main>/game-copy/assemblies-ea169 node tools/setup/build-fixes.ts --tag <name>`.

## Next commands
- `node tools/selftest/unloaddesim/run.ts && node tools/selftest/unloaddesim/run.ts --mutate`
- `node tools/harness/gate-check.ts --branch bugfix/far-gap-fix-1213 --base dev/feature/far-sim-1212d`
