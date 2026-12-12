# Desim dead references: root-cause fix (handoff, 2026-12-13)

Branch `bugfix/desim-dead-refs-fix-1213` (worktree `.claude/worktrees/desim-dead-refs-fix-1213`), based on `bugfix/far-household-1212`
(merged up to 4acd546bf). Finding: `docs/handoff/desim-dead-refs-1212.md` on `bugfix/desim-dead-refs-1212`. Nothing here ran in the game.

## Confirmed cause

- [verified, IL of Steam 1.67 and EA 1.69] `Situation.sAllSituations` is not saved. The load constructor adds a root situation to it and
  registers `PostLoad`; `PostLoad` takes the situation off the list again when `mbSituationExited` is set. `Situation.Exit` sets the flag
  and clears no Sim field. `Sim.Dispose` tells only the situations on that list.
- [verified, save parser on a harness save of Sunset Valley] All 3 WelcomeWagonSituation and 4 HouseParty records have
  `mbSituationExited=1`. Only the script object group roster (the list `ScriptObjectGroupData.mObjects` saves) and their own child state
  name them. So they are exited situations that EA's world file ships and every save carries on: the inference of the finding holds, in the
  sharper form "exited, kept by the object group roster".
- [verified, IL + the same save] The wish timers: `AlarmManager.OnDispose` walks an index of alarms by owner, and an alarm is indexed only
  when it has an owner object. 40 of 158 ActiveTimerNode records have a Sim in `mOwner` and no alarm owner, so EA's dispose never finds them.
- [inferred] Situations that exit during a session also stay on the roster. How a situation gets onto the roster was not traced.

## What is built

| Part | Where | State |
| --- | --- | --- |
| Rules and the field walk (pure) | `mods/ts3fixes/src/DesimRefsCore.cs` | committed, selftest green |
| Scrub at the fade, pass after EA's dispose, clean once per load, keep rule, census op | `mods/ts3fixes/src/DesimRefs.cs` | committed |
| Call sites | `UnloadDesim.cs` (UdFade, UdOdd, UdTick, UdReset), `FarTake.cs`, `FarSimT4.cs`, `CloudedBorn.cs` (op `desimrefs`) | committed |
| Switches | `kDesimRefs` (`desimrefs`), `kDesimSitKeep` (`desimsitkeep`), both default off | committed |
| Counters | 9345-9354 (registry id `fixes-9345`): sims, fade, timer-ends, gone, load, household-left, kept-bodies, no-roster, errors, dead (gauge) | committed |
| Selftest | `tools/selftest/desimrefs/` (rule cases, walk cases, 20 source pins, 20 mutants, all killed) | committed |
| Repros and queue | `tools/harness/repros.json` (4 entries `clouded-desim-refs-*`), `tools/harness/queues/desim-dead-refs-fix-1213.json` | committed; dry-run: parse and regex cases pass, 16 preflight problems, all the missing integration-1212d pins |

How it works, with `desimrefs` on:
1. At the fade (every path of ours that removes an NPC body): the Sim is taken out of every stored situation (not on EA's list, or
   exited) and its ownerless wish timers are ended with EA's `RemoveAlarm`. Running situations are only read and remembered.
2. After EA's dispose of that body: the remembered running situations and the stored ones are walked again (EA exits a party whose host
   goes and leaves `Host` set).
3. Once per load, on the first live frame with an active household: destroyed NPC objects leave the stored situations and ownerless
   timers. This cleans saves that already carry the references (answer to point 3). Nothing is written into the save.
4. `desimsitkeep` (separate switch, off): an NPC that a running situation other than a conversation group names keeps its body.

Household rule: the scrub asks `UdPlayer` itself; household, selected and unknown-scope Sims are counted (`household-left`) and never
cleared. A destroyed object is judged by its description; unreadable counts as household. Eight sites are in
`tools/selftest/householdexempt/sites.json`.

## Who still holds the Sim

| Holder | EA's Dispose | This fix |
| --- | --- | --- |
| `WelcomeWagonSituation.Wagon`, running | cleared (NotifyParticipantDeleted) | not touched |
| `WelcomeWagonSituation.Wagon`, exited / off the list | not reached | cleared (fade, load) |
| `HouseParty.Host` (HostedSituation), running | situation exits, `Host` stays set | cleared after the dispose |
| `HouseParty.Host`, exited | not reached | cleared (fade, load) |
| `OtherHosts`, `Guests`, `SimsWhoLeftParty`, `SimsWhoLeftEarly` | running: through OnParticipantRemoved [inferred complete]; exited: not reached | cleared by the generic walk (lists) |
| `Situation.mForcedInteractions`, `mSimsWithInteractions`, `mInteractions` | exited: not reached | cleared by the walk (pair items, map keys, interactions whose actor or target is the Sim) |
| Sim fields of child states (`ChildSituation<T>`) | not reached | cleared: child chains are walked |
| `ActiveTimerNode.mOwner`, alarm with an owner | alarm removed (OnDispose) | not touched |
| `ActiveTimerNode.mOwner`, alarm without an owner | not reached | alarm ended |
| ActiveNode / wish objects not behind an alarm | not reached | OPEN: not walked |
| docs/205 §2.1 holders (relationships, household lists) | per that doc | OPEN here: the DeadRefs sweep covers the household side only |
| Any other saved holder | unknown | OPEN: the census sees situations and wish timers only; with NRaas, `etderefdiag` names the rest |

## Players without NRaas (point 4)

- With NRaas ErrorTrap: it reports the objects one sim minute after a load and clears most references [from our ErrorTrapDerefDiag notes
  and the finding; NRaas leaves `Host` and `mOwner`].
- Without NRaas [verified in IL, not game-tested]: an ownerless wish timer whose node has no instance ends itself at its first fire
  and never reads `mOwner` in that branch (`mNodeInstance` is not saved, and only the wish manager of a live Sim restores it). The exited
  situations are never run: nothing but the roster names them. `HouseParty.TimeToPrepare` has the host as alarm owner and goes with the
  dispose. No crash path was found.
- [inferred] So for such players the references are dead weight that every later save keeps (the destroyed Sim object and what hangs
  on it), not a crash. Not measured: how much each save grows.

## Check without NRaas

`reflect_call Ts3Fixes.Fixes.CloudedBornCheck ["desimrefs"]` returns and logs
`desimrefs: census dead=<n> household-left= stored-refs= running-refs= timers= situations= stored= roster=ok|no where=... | sims= fade= timer-ends= gone= load= kept-bodies= errors= pending= on= keep=`.
It is read-only and works with both switches off. It covers situations and wish timers only.

Queue `desim-dead-refs-fix-1213.json`, Sunset Valley, 4 jobs: fix arm, repro arm (inverted, stub on and `desimrefs` off), control (same save
and reload, `kCloudedDesimStub` off), load clean of the save the repro arm wrote. Pins are placeholders for integration-1212d.

## Checks run

- ts3fixes build on the merged head, Steam 1.67 and EA 1.69: both PASS, 6429587 bytes. Registered in `docs/data/builds.json`:
  `ts3fixes.package.desim-dead-refs-fix-1213` sha256 9d7c3039af83..., `ts3fixes.package.desim-dead-refs-fix-1213-ea169` sha256 c8a797ed3314...,
  tuning digest d30e71e2f660 for both.
- Queue dry-run: the queue parses, every regex has cases; preflight refuses it for the 16 missing placeholder pins only.
- `fix-repro-check.ts`: exits 1 with 14 lines, none about this lane (15 lines without the new repro entries: the base is already red).
- `fixes-require.ts --self-check`: fails on entries of other lanes (recloud-auto-homes-sv, far-smoke-cloud-bp); no line for `clouded-desim-refs-*`.
- Selftests after the merge: desimrefs OK (20/20 pins, 20/20 mutants killed), unloaddesim OK (108 checks), directsave OK (41/41),
  householdexempt OK (inventory 498), farsimt4 OK, farsimsearch OK, farcareer OK.
- Not run: `tools/selftest-all.ts`, the gate check, the native selftest (no native change).

## Left

1. Fold into integration-1212d and repin the queue (`node tools/harness/repin.ts`); the agent package must be built from the fold
   (`PatchHandlers.cs` names the two switches).
2. A static review by a second reader of `DesimRefs.cs` (the gone pass writes to running situations after EA's dispose).
3. `node tools/selftest-all.ts`, `node tools/harness/gate-check.ts --record-mutation mods/ts3fixes/src/DesimRefsCore.cs --killed 20`,
   then `node tools/harness/gate-check.ts --branch bugfix/desim-dead-refs-fix-1213 --base dev/bugfix/far-household-1212`.
4. docs/51 entries for the [inferred] lines above (reserve the numbers with `node tools/registry.ts`).
5. Game run of the queue after the fold into integration-1212d (about 55 min for the 4 jobs).

## Save-matrix cases this needs

The fix writes no data, but it changes what a save contains. Cases: (a) save and reload with the stub on and `desimrefs` on (job 1);
(b) a save written without the fix, loaded with it (job 4), then saved again and loaded with the mod removed; (c) a save written with the
fix, loaded without the mod; (d) save inside the fade minute (references stay until the next load clean); (e) travel and return with
removed NPCs; (f) a running NPC party whose host is removed (needs a forced party: not built, also the missing repro of `desimsitkeep`).

## Pre-mortem

- The roster is read through private ScriptCore fields by reflection. If that fails, `roster=no`, counter no-roster, and only situations
  reachable from EA's list and the Sims' own lists are walked: the fix is then partial, never wrong.
- The walk clears any field of a stored situation that names the Sim. An exited situation that some code still runs would see null. None found.
- The load clean waits for an active household; with none it cleans nothing.
- A dead body whose description now belongs to the household is left alone on purpose.
- The repro may be hollow: which NPCs are removed decides whether a leftover names them.
- `desimsitkeep` keeps bodies and so keeps lots loaded: a clouding trade, off, no repro.

## Static review

Diff read against this document: both switches default off and checked before any work; no save hook, no persistable field; none of the
save barrier or deferred page-in code is touched (CslPageInDeferred, CslSaveRefuse, SbPass, SbRunOnce, RecloudSavePageIn, EndLoadHook).

## Decisions for Rodney

1. `desimrefs` on in tonight's far smoke? Recommended only after the 4-job queue passed once; until then off.
2. `desimsitkeep`: liveness (NPC parties survive) against fewer clouded lots.
