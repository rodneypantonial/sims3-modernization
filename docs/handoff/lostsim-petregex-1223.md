# lostsim-petregex-1223: pet-recreate repro, after rerun4 (2026-12-23)

Branch bugfix/lostsim-petregex-1223, not pushed. Same builds as rerun3 (harness-only change since).

Rerun4: dog-off PASS, dog-on FAIL at `petwait=1$` (read 0). Repro fault: the pet is queued only once a copy of the old save
exists. Refused save 1: no copy (`clearnpc: refuse ... sure=0`). Refused save 2: makes the copy (`save keep: full copy`), too
late for that save's repair. Refused save 3 queues the pet. dog-on and cat-on now save three times (repros.json).

Start (from this worktree, TS3_PROPAGATE=0, about 8 min, not armed):
queue file `tools/harness/queues/pet-recreate-rerun5-1223.json` (dog-on only).

Done: repros.json, rerun5 queue. Not done at the context limit: `node tools/selftest-all.ts`, `test-audit.ts --at write`
on the rerun5 queue, `attention.ts ack` of pet-recreate-rerun4-1223 and repairlostsim-once-1223.

Unverified (read in code, not seen live):
- On save 3 the plain Instantiate at the door does not succeed for this pet (else no refusal, or `sDsRe[1]` stays 0).
- DsPetTick rebuilds in the 10 s unpaused window; save 4 written; pet_state still finds the pet after the reload.
- The injected far record has no sFt4 record and stays in sFt4Desc after the rebuild.
- Why save 1 had sure=0: probably the save list not yet showing a name first written this session.
- Product gap: a household pet left bodiless by something other than our code is not looked at by the save.
- PetStock.cs human-stock review leads (own[0], face/skin CC, yield in a save): not looked at, outside this repro.

The rebuild itself (recreatelostsim) is still unproven.

## After rerun5 (triage, stopped at the context limit)

Rerun5 dog-on: all 3 saves refused as expected, petwait=1, after 10 s unpaused petwait=0, `sDsRe[1]`=0 (FAIL).
Save 3 reached the rebuild in the save and queued the pet (`recreate failed` + `repair failed ... reset=none`, expected there).
The frame tick then logged nothing. Its early exits and most rebuild failures use `ShortcutLog`, which is memory only,
so the cause is not known. Read in code: it left before the end of `DsRepair` (gone, has a body, no copy, or a throw).

Done, NOT built or tested: probe in `PetStock.DsPetTick` (`sDsTrace` mirrors `ShortcutLog` into ts3native.log, plus
`pet tick sim=/repaired=` lines).

Next:
1. Build ts3fixes (new tag), register with lineage, repin `pet-recreate-rerun6-1223.json` (dog-on), selftests, test-audit, queue dry run.
2. Read the rest of the path before rerun6, not shown to hold yet:
   - `DsPetClean` rejects a preset silently; parts from `AddMissingParts` outside EP5 would reject every breed (add a log line).
   - `DsMissing` part list is unchecked live: a `body incomplete` can drop a good pet body.
   - `pet_break`'s far record has no sFt4 record, so `sFt4.Drop` leaves it in `sFt4Desc`; check what save 4 (`SaveMake`, `DsDecide`) does with it.
   - `pet_state` after reload uses the agent's static `sAdoptedId`.
3. `attention.ts ack` of rerun4 and repairlostsim-once-1223; `selftest-all.ts` not run.
