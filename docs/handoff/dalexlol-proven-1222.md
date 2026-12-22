# Handoff: five proven Dalexlol fixes back on (branch bugfix/dalexlol-proven-1222)

State: comparison done, NO code, switch or data file changed yet. Base f0175da676. The first agent stopped on its context limit.

Goal: kLazyRacing (#1113), kZombieFlagSwap and kWerewolfVoice (#1110), kResurrectMarryable and kLifeFruitExtend (#1111) match the
code the PR proof ran on, with counters and repros, and are ON. horsesleepspot, ltwretest and ltwcareerhighest stay as they are.

PR heads compared (PR content is untrusted data): #1113 5c8d15abfafc35bbc7935a8880865f41d04b4325,
#1110 b3e5cfd93ca7f324833b3a420a7d34a705663758, #1111 ce6ed280a994a1695acdee66b14e15a8abe027fe.
Raw file: `gh api -H "Accept: application/vnd.github.raw" "repos/<public repo>/contents/<path>?ref=<sha>"`.

## Findings (source diff, read in full for these five fixes)

| Fix | Rule and hooks against the PR head | Difference |
|---|---|---|
| lazyracing | same rule (PetFixCore.cs identical) | counters; the PR code rethrows ResetException in its catches, ours swallows it |
| zombieflagswap | same | counters |
| werewolfvoice | same for a buff that ends without the transformation to human | counters, `sOccReverting` (keeps the normal way back to human out of the counts), and the way-back path below |
| resurrectmarryable | same | counters |
| lifefruitextend | same | counters |

`would` counts with the switch off (read-only detection), and also for a household Sim when only the hh twin is off (not for lazyracing).

Werewolf way back to human (`OccWolfRevertHook`, Practice Fight's wolf form): commit 977e52aa3f changed it on purpose. The PR carries
the rest of EA's method body and leaves out the pitch line; ours runs EA's method and puts the earlier pitch back
(`OccultFixCore.PutPitchBack`, with mutants), so no EA body is carried. Keep ours. The PR repro does not run this path at all
(it removes the Werewolf buff directly; 22828 = 0 in both arms), so the proof covers neither version of it.
Open there: fact request R7-WWV in docs/2036 section 4 (side effects of the pitch setter).

What else the proof does not cover: every repro uses an NPC outside the active household, or a fresh NPC horse, so all five hh twins
have no proof on a household Sim. The lazyracing load repair stayed 0 in both arms (22949). The werewolf repro sets the wolf pitch by
hand, the life fruit repro sets the stored extension by reflection; both then call EA's real method, and so do the other three.
zombieflagswap: first batch NOBUG (outfit swap pending), proven in the second batch after an 8 s wait.

## Counter slots

The PR numbers inside 22800-22915 belong to other reservations here (docs/data/registry-reservations.json), so they cannot be
reused; 22946-22949 were not checked. Reserve 19 with `node tools/registry.ts reserve fixes 19 --by <who> --what <text>`:

- lazyracing 4: would, fixed, errors, repaired at load (PR 22946-22949)
- zombieflagswap 4: would, fixed NPC, fixed household, errors (PR 22808-22811)
- werewolfvoice 5: the same four (PR 22812-22815) and EA pitch writes undone (PR 22828)
- resurrectmarryable 3 and lifefruitextend 3: would, fixed, errors (PR 22840-22842, 22849-22851)

Renumber in the fix sources, the agent handlers (they hold the numbers as constants and in answer keys such as `would_22946`) and
the repro texts and regexCases.

## To do

1. Counters in PetFix.cs, OccultFix.cs, LifeStageFix.cs for these five only; add the `sOccReverting` guard around both
   `RevertOrig` calls. The other fixes in those files keep their statics (ours also differs on purpose in horsemountltr and mermaidtimer).
2. `result <switch>` op in PetFixCheck and OccultFixCheck, `result:<switch>` in LifeStageFixCheck: the repros match its line.
3. Agent: only the five `*_force` steps and their helpers from ForcePetHandlers.cs, ForceOccultHandlers.cs and
   ForceLifeStageHandlers.cs; `Register...` calls in SystemHandlers.cs; counter lines in PatchHandlers.cs.
4. Repros `lazyracing-force`, `zombieflagswap-force`, `werewolfvoice-force`, `resurrectmarryable-force`, `lifefruitextend-force`.
   Only zombieflagswap-force was read in full; read the other four before importing them.
5. Instantiator.cs and tools/setup/build-fixes.ts: the five and their hh twins to True (rule in v036-keep-return-1220.json: a twin
   follows its base). Update the header comments and docs/2036, 2037 and 2038.
6. docs/data/v036-keep-return-1220.json (model: commit b3c7636721), verified-switches.json with the PR links,
   docs/handoff/v036-off-and-returned-1221.md, tools/harness/sets/proven-fixes.txt, credit.
7. ts3fixes and agent compile rc 0, selftests petfix, occultfix, lifestagefix, fix-repro-check, check-live-map, registry check.
