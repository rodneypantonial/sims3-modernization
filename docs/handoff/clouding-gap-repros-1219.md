# Repros festival and claims-tied with situation_clear (2026-12-19)

Branch `test/clouding-gap-repros-1219`, from `6cab01acf`. Causes and the command: `clouding-gap-forced-1219.md`. No game run, no build.

**Built**
- Harness step `recloud_free` (`tools/harness/recloud-free.ts`, wired in `repro.ts`). It asks for the re-cloud. When the answer names a situation blocker, it ends the NPC visit with `situation_clear`, reads back `refused`, `errors`, `still_listed` 0 and `exited` = `found`, then asks again. Any blocker left, any refused clear, or an NPC party at the timeout = `FAIL: hollow repro: ...`. It never ends a party.
- `clouded-festival-sv`: the three re-clouds use it (120 s each). Accepted only: `recloud out` with a census. Its later steps are unchanged.
- `far-claims-tied-sv`: the tied and the control re-cloud use it (60 s). The tie checks (`romance:[1-9]`, then the same Sim taken) are unchanged.
- Queue `clouding-gap-lenovo-rerun2-1219.json`: festival, festival-vanilla (control arm, Clouded.Born=0), claims-tied.

**Corrects the earlier handoff:** no step key is needed for the lot id. The refusal line names the lot, and `keep` / `{{name}}` exists in `repro.ts`.

**Before the run**
- Repin `agentPackage` to the combined EA build. Today's pin `situationclear-1219-ea169` is not in the main `game-copy`, so preflight refuses. With the old agent pinned in a scratch copy, the dry run passes. `reach-check` does not look inside `recloud_free`, so it does not notice an agent without `situation_clear`; the step then ends hollow.
- `gateBranch` names this branch; repoint it after the merge. selftest-all was not run.

**Not proven**
- [inferred] A visit caused the claims-tied refusal. A role or service request gives the same text and ends hollow.
- The festival blocker of the last run was an NpcParty. The command cannot end it; the step only waits 120 s (about 2 game hours). It can be HOLLOW again if a party is running.
- A cleared guest still on the lot can get a new visit before the next ask; the step then clears again.
- The tied Sim could leave the lot during retries; that would read as FAIL, not HOLLOW.
- `desimrefs: kept` is logged once per Sim, so its situation and lot can be old.
- The vanilla arm's `festival-state` lines are compared by hand.
