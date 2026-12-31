# Clouding features lost before the clouding release (12-31)

Status: first part ported on `merge/clouding-lost-1231` (worktree C:/ts3wt/othersims-import-1231), not run in game, not pushed.
Ported: 27d007dce9 (S1), 8270ba50e9, c990104fa2 (without its ClRoot part), 577e836881 (#1096), 339480d4ee (#1097), the order fix of
7d8850eb3e, and the seven far-object commits. New selftests: arraylistkeys (from the lane), cloudedmodevents (10 mutants).
Left: 6f94bcd3c5 (#1166, with the ClRoot log part of c990104fa2), 0fa36f2805 (#1095), #1094, #1171, the #1084 lot count, the
#1935 hooks-in guards, #1099. Queues cev-1213a and cmb-1213a still pin old builds: audit and repin before a run.
Decisions: RcSaveFinish keeps the base's world-start replay and MuDue; order after every finish is MpQueue, CmbQueue, LeQueue.
The tables below are the state BEFORE this port.
Base: merge/clouding-join-1231 @ 9fb9bab60b. PR heads fetched to `origin/pr/<n>` (public repo), lane branches to `dev/...`.
Method: net code lines each PR adds to mods/ and native/, looked up in the base tree (`cmp.cjs`, `miss.tsv` beside this file), then the
missing lines read against the base source. Read in source only; nothing compiled or run. "n/m" = added code lines found in the base.
Paths are under mods/ts3fixes/src unless stated.

## Point 1: the three named items
| Item | In base? | Evidence |
|---|---|---|
| #1096 cloudedlotevents | MISSING | no LotPagedIn / LotPagedOut / CloudedLots in the base; CloudedLotEvents.cs absent |
| #1097 cloudedmodbought | MISSING, half covered | CloudedModPlaced.cs:15-28 (kCloudedModPlaced = true, Instantiator.cs:1429; queued CloudedBorn.cs:2303) serves only World.OnObjectPlacedInLot subscribers; mods that listen only for kBoughtObject get nothing |
| far-object park, 603071fbea and its branch | MISSING, all code commits | no FarEndParkForPageOut / RcEntryRefusal; FarApply.cs:184 still removes the timer before the callback; CloudedTeleportGate.cs:363 still asks FsExcl + Ft4CareerOk; CloudedBorn.cs has no FarSaveFlush (only DisposeSpread.cs:468) |

603071fbea needs 26d99e803a first (it moves the call that commit adds). Take the branch in order.

## Point 2: v037-candidate-1224.md, "Class a-cloud: clouding or far-Sim", all 19 rows
| PR | Verdict | What and evidence |
|---|---|---|
| #977 far stack | IN, evolved | 5304/5678; the 374 other lines were sampled, not judged one by one |
| #1011 rewind snapshots | no game code | nothing in mods/ or native/; harness tools, not compared with the base |
| #1012 paired A/B over rewind | test tool, not in | 0/7: household pick helper in the agent's StartPathHandlers.cs |
| #1084 tester results | HALF: one fix MISSING | two-hour handler in (FarCareerL1.cs:156); lot count missing: Liveness.cs:487-488 uses GetValue on a getter VenueMemo.cs:56 hooks, so it falls back to counting live Sims [inferred: that it throws in game] |
| #1091 occult far Sims | IN | 208/217, FarOccultCheck.cs, docs/2020; the rest is the shared fixes S1 and #1084 |
| #1092 load-now | IN | native part in; the rest is S1 and #1084 |
| #1094 stray gnome keeps itself | MISSING | the base pins on it (CloudedCore.cs:1753, 1813 "H6 stray gnome"); no keep kind (CloudedBorn.cs:267-283, CloudedCore.cs:1007, 1015). Effect on the lot inferred from the pin rule |
| #1095 untagged venue type in the save list | MISSING | native clouded.cpp:1869 drops CL_VTYPE; CloudedSaveVenue.cs absent. Changes what the save-source mark stores: needs a save run |
| #1096 | MISSING | point 1 |
| #1097 | MISSING, half covered | point 1 |
| #1098 cloudedownedhold | IN, newer form | CloudedOwnedHold.cs:26, CloudedBorn.cs:925-945, docs/2016 |
| #1099 control test | test tool MISSING | CloudedControl.cs absent, 16/49 |
| #1166 user folder under Common Documents | MISSING | ClRoot part 1/19; no "Common Documents" in native .cpp/.h. Wine/Proton |
| #1705 Bind, not Invoke | IN but one | tomb CloudedTomb.cs:83, 99, 100; catch-up CloudedCatchUp.cs:256 (reads mData); MISSING: ping-pong EmptyPick2.cs:54, 98 (noted there as a known limit) |
| #1901 | same as #1705 | same three places |
| #1917 missing dictionary entry | clouding part IN | CloudedIdentityUrn.cs:163 (Contains first); its check, CasExitSweep and LeakCensus parts are not clouding, not judged |
| #1935 switches that did nothing | IN, other form | applied from ApplyTuned: Fixes.cs:898, 902, CloudedMapTag.cs:67-69, Fixes.cs:697. MISSING, small: CiOn / MtOn do not ask whether their hooks went in (CloudedIdentity.cs:27, CloudedMapTag.cs:36) |
| #1978 yield mark | IN | CloudedCatchUp.cs:256; only its check is absent |
| #1985 tomb lot stops loading | IN, other form | CbInvoke0 binds (CloudedEpCensus.cs:105-109): CloudedTomb.cs:83, CloudedSpecial.cs:305 |

Shared fix S1 (in #1091, #1092, #1094 to #1099; followup-fold 27d007dce9), MISSING and a real bug: CloudedRhGate.cs:174 still does
`new ArrayList(m.Keys)`. The commit says this throws in the game's mscorlib, so parked careers are not lent to boss / coworker.

Rows elsewhere in that document that touch clouding: #1171 (Common Documents for all native readers) MISSING, 4/59, apex.cpp:39;
#1999 (naps count as asleep) MISSING, about 300 lines, writes in the save hooks; #1444 (work-trip lead) MISSING, about 210 lines.
The last two are not clouding features.

## Port order (cherry-pick, in this order)
1. followup-fold: 27d007dce9 (S1), 6f94bcd3c5 (#1166), 8270ba50e9 (ping-pong), 577e836881 (#1096), 339480d4ee (#1097), 0fa36f2805 (#1095).
   c990104fa2 and 7d8850eb3e fix up the ones before: 7d8850eb3e keeps MpQueue right after CbFinish.
2. farobj-park: 26d99e803a, b779802ab4, 603071fbea, 6e8fe2d4c2, acab4b222d, 7a8657e7ea, 9256616829.
3. By hand from the PRs: #1084 lot count (2 lines), #1094 stray gnome (about 10 lines), #1935 hooks-in guards (about 6 lines).
Larger or separate: #1171 (about 55 lines, native), #1099 (test tool), #1999, #1444.

## Watch at the port
- CloudedRecloud.cs is touched by 577e836881, 339480d4ee, 603071fbea (another lane works there): only the port's lines.
- Listeners (#1096, #1097) run after CbFinish on a later clouded tick, with one try/catch per call and a log line [read in the lane
  source]. Check at the merge that the base's page-in still reaches CbFinish only on a full lot (slices, CloudedReadSlice.cs).
- The lanes set cloudedlotevents, cloudedmodbought and cloudedsavevenue on by default: confirm at the port, keep the switch as in its lane.
- Queues in the lanes: cev-1213a.json, cmb-1213a.json; the far-object branch has selftests farobj and tpgate and no queue.
- Doc numbers 2014, 2015, 2019 are free in the base's docs folder.
