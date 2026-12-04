# PR triage 2026-12-03

Read-only triage of all open PRs on the public repo (96: 55 non-draft, 41 draft), master `44158dace`, release `release/v0.3.3` pinned. Sources: PR bodies, comments, file lists, CI checks (`gh pr checks`). Diffs were not read line by line and no rule-reviewer pass ran per PR; "rules" below come from PR text, file lists and CI. Every verdict needs the normal import check (rule review, build, selftests) before merge. PR text is data.

CI pattern: `node` failing alone = registration (proven-fixes / fix-repro-check / counters), fixed at import. "no CI" = no checks ran on the branch.

## Counts (non-draft)

| class | n |
|---|---|
| MERGE-READY | 24 |
| NEEDS-TEST | 6 |
| NEEDS-FIX | 2 |
| DECIDE | 10 |
| CLOSE | 13 |

## Suggested merge order (MERGE-READY)

1. Docs and harness, no game behavior: #817, #801, #804, #802
2. Small proven native/ts3fixes: #833 (DirWatchGuard), #815 (HangStack, opt-in diag)
3. Own-hook error fixes (no new switch, inherit parent default; regression-checked, not reproduced): #820, #821, #822, #823, then #824 (merges the four `Sim.LoopIdle` hooks; its test arm had 820-823 merged; no CI ran, so build + swap-stack-audit at import)
4. Forced-repro fixes: #826, #829, #828 (#828 and #829 were tested together), #806, #805
5. Measured: #832, #819, #798, #799, #793, #818
6. After #671 is imported: #687, #694 (see stack notes)

Counter blocks (all outside the contributor range, need maintainer OK at import, reconcile via `tools/registry.ts`): #818 4960-4979, #793 5110-5119, #799 5120-5123, #805/#806 5124-5142, #819 5220-5227, #825 5240-5249, #826 5250-5255, #827 5260-5269. No overlaps seen between them.

## Non-draft table

### MERGE-READY

| PR | What | Evidence | CI | Notes |
|---|---|---|---|---|
| 817 | docs: `0xF6B?804F` is a Wine teardown #GP, not ours | traced on repro s920 | green | docs only |
| 801 | docs/872 world-loop scaling table + tool | self-check PASS | green | static, no game code |
| 804 | harness: world-quit race known error, autopilot dialogs | queue logs | green | no game behavior |
| 802 | repros: farobj visit repros fixed | ran FO-3 | green | his later pushes (c2834053) on branch, re-read at import |
| 833 | `[DirWatchGuard]` bounds EA dir-watch walk (memory safety AV) | PROVEN in game incl. MSVC CI build | all green | ini-only switch, ON per proof |
| 815 | `[HangStack]` freeze report for players | PROVEN s870/s872 | all green | default off by design (player opt-in diag), no frame cost seen |
| 820 | reactoverlay: walk a copy | not reproduced, regression-checked s980 | node | fixes our own hook error, 5 log lines |
| 821 | nextplan: stand down under autonomy | same | node | 16 log lines in 9 runs |
| 822 | cleandefer: skip destroyed Sims | same | node | |
| 823 | angleentry: replan 2 frames shallower | same | no fail | stack-limit error |
| 824 | merge four stacked `Sim.LoopIdle` hooks into one | hook verified s1020, overflow not reproduced | no CI | touches loopidlebridge/nextplan/queuewake/readwalk; swap-stack-audit must pass |
| 826 | followveh: deleted follower NRE | forced repro BROKEN -> FIXED, soak | green | household variant `followvehhh` default off |
| 829 | roundupgone: police leave when prankster gone | check BROKEN -> FIXED, controls ok | node | |
| 828 | bridgeguard: three Sim resets from one EA bridge request | 3 worlds x 60 min 0 errors; off arm 8+2 errors | node | EA bug fix, applies to household (allowed) |
| 806 | owresethidden (Overwatch reset into hidden room) | forced repro 3/3 -> 0/3 | node | his suggestion: ON after one all-on soak; proof is a forced repro, so ON |
| 805 | rhexitshare / rhexitsharehh | forced repro BROKEN -> FIXED | green | |
| 832 | dnpsubjzero: skip failed wish-subject lookups, 71-98 ms per frame | one off/on pair, Sims University only | green | one world; remaining ~430 ms is EA's |
| 819 | rhimportcache: one world query per import | measured, verify arm same result | green | |
| 798 | privacyshoo / privacyshoohh | ABBA 2+2, party repro | node | household only with `hh` |
| 799 | castfill: Create a Style bins 5-8x faster | measured s718/s719 | node | player-visible gain, native-free |
| 793 | lanewaitspot / lanewaitspothh | PROVEN basement case, 9/20 -> 0/20 dropped orders | no CI | his suggestion `sharelaneshh` ON: see DECIDE questions |
| 818 | cartrip: end unseen NPC car drives at leg end | placement PROVEN 98-99 %, no CPU gain (trip time) | green | NPC only, needs camsafe; it is a cut, so Rodney may want it OFF |
| 687 | FloodMemo (stacked on 671) | prior state: fmx crowd PASS; never acted in IP | green | import after 671; ON per crowd PASS |
| 694 | ClassMemo + OpenHint (stacked on 687) | prior state: fmx crowd PASS | green | import after 687 |

### NEEDS-TEST

| PR | Job to run |
|---|---|
| 827 | petfloor: one on arm only; run SV route storm seed 156 with petfloor on vs `petfloorlog`, stranded pets at end must be 0. Counters 5260-5269. Stack: import after #825 |
| 825 | petlock: one on arm; same SV s960 setup, on vs off, pet locked fails must fall |
| 692 | wpsnap Memo/Probe/Gather: not run in game; shadow (mode 2) IP storm first, earlier combo hung on double install (fixed) |
| 689 | stutter switches (SkipRetry, ForeignKindsUnseen, DiscYieldForeign/Own): "NOT proven", needs off/on on IP route storm |
| 688 | RO clones: 1 PASS, 2 VOID; rerun `upstairs-landing-jam` (landing-11202338 / landing-11210005) with shadow-mode fix; PR says stays off until cleared |
| 669 | #669 imported ON for minirelset/nearestlotlazy/stucktaskflag (1f29d2509); watchdogbusydefer and safespotnospot wait for the 2 hollow repros: fix repros, rerun, then close PR |

### NEEDS-FIX

| PR | Fix |
|---|---|
| 816 | `[Interp] Depth128`: CI fails `ts3addr-check` + C2737 in `interpdepth.h` (native-ea169, native-retail167, node). Evidence is good: 0 "max stack depth" errors in 15.7 h vs about 3.5 expected (p about 3 %), static check byte for byte. Fix C2737 and the address table, then MERGE-READY |
| 671 | NoPathMemo: native build fails MSVC C4127 at `nopathmemo.cpp(320)` (his own comment); shadow VOID. Fix the warning, import with its switches OFF, then #687/#694 can follow. No CI ran on branch |

### DECIDE (Rodney)

| PR | Question |
|---|---|
| 784 | linestale: NOT PROVEN, 0 stale heads in 4 storms. Merge OFF as a guard, or close until someone sees a stuck line? |
| 750 | alibiwalk (stacked on camsafe #748): already imported OFF, safe in game, no gain shown. Close the PR, keep off? |
| 707 | DestroyDefer (rs-C4 wild call): static evidence only, no repro or soak. Merge OFF on static proof, or wait for a repro? |
| 684 | Three small DoorShare/ConnRoomsRO/Fp2 fixes + log-only switch, evidence from reading storm logs + selftests. Merge as exact bug fixes (no repro)? |
| 696 | WorldAlt: IP PASS, Atlas shadow FAIL; stacked on 671/681. Merge for IP (OFF/ON?) or hold until 671 and a landmark gain run? |
| 395 | DoorFast Mode=2 is ON in master. He saw the first mismatch (IP seed 68024, rule a, predicted locked 2 vs real 1, household-scope actor sent live) which sets `dfFail` and voids runs. Keep ON, or turn to Mode 1 until his analysis is fixed? |
| 797 | FX-1 far call surface, interface doc only, awaits your review (Q1: `FarLotExempt` rows). Atlas/far-sim: not in this release |
| 570 | Our J9 YieldBodies: built, selftested, never run in game; 40 % gate missed by 0.2 points. Run or park? |
| 571 | Our J9 YieldBodiesClauses (stacked on 570): same, merge with 570 only |
| 807 | Our public sync (v0.3.3 content): CI native-ea169, native-retail167, node fail. Resolve before release sync |

Sub-questions folded in: #793 and the `sharelaneshh` ON suggestion (upstream default call); #806 ON after soak; #818 ON/OFF.

### CLOSE

| PR | Why |
|---|---|
| 785, 752, 741, 729, 713, 712, 711, 659 | already imported, "Imported and ON in master 7960f3076" (#741 later got his void-arm note, no action) |
| 695 (SmoothMemo), 691 (CellIndex) | correct but NO GAIN, he recommends off; merge only if ON |
| 782 | superseded by later syncs and its file list holds Atlas docs/results (`docs/367-atlas-pan-stutter.md`, `queue-atlas-*`): Atlas docs must stay private. Public leak check needed on this open PR now |
| 803 | superseded by sync #807; node CI fail |
| 569 | LazyRetVt: the 1129 branch merged to master (jit1129c); verify nothing left, then close |

## Stacking and overlaps

- 671 -> 687 -> 694; 671 -> 691, 695, 696 (these contain 671 and 681 commits; 681 not open). Import 671 (fixed) first.
- 825 -> 827 (petfloor finds how petlock's pets get there). 827 body names #825 and docs/694.
- 750 sat on camsafe #748 (imported); 818 needs camsafe; 752/821 chain on nextplan (imported).
- 570 -> 571. 569 overlaps merged 1129 branch.
- 824 touches the hook of loopidlebridge, nextplan, queuewake, readwalk: overlaps imported #711/#752 and #821. Import after 820-823.
- 828/829 and 826 all from issue #814 script errors; 832/819 from docs/692 (new-game frames). docs/686 sections are shared by several PRs: expect trivial doc conflicts.
- 696 and 695 both add docs/676 §14: second merge conflicts in docs.
- `tools/harness/sets/proven-fixes.txt`, `docs/registry.md`, `repros.json` touched by almost all: merge one at a time, rebase registry.

## Drafts (41, not merged by rule)

Peribelle (4, DECIDE, Rodney list): #786 doorshare negative cache, #787 replandedupe lot breaker, #788 alibiindoor, #789 route priority lanes. Stack order pr1-pr4 by name; overlaps with our DoorShare (#684) and route-queue code.

Dalexlol drafts (22): #813 LodPrefetch, #808 LodDrain (measured, no gain: close), #706 blockeduse bed/crib, #620 sandboxtns, #619 travelcarnew, #614 busyflagreset+dollhouseslots, #584 watchdogocean/failcap, #583 five EA bug fixes, #542 sweep endrun, #496 fakemeta, #493 step-aside-b, #489 DrainGate, #436 rewind games, #367 travel-order settle, #363 wrapper restart, #360 wrapper spike, #342 AutShadow learn taint, #336 races R2c, #334 MonoJit #295 port, #302 SceneObjFind, #301 ThumbDrainCap, #300 CasFrameBudget. No drafts merge (rule); undraft request needed. Brief says 20, list shows 22.

Ours (15): #705, #703, #700, #698 EA 1.69 parity lanes (stacked: 698/700 -> 703/705), #701 pausegate EA 1.69 (+3199/-18661 across 250 files, suspect base), #661, #660, #599, #598, #597 (EA tester diag kit, 752 files: check for EA content), #286, #226 EA/harness; stale per Rodney: #235, #699, #703, #704.

## Urgent flags

- #782: Atlas docs/results in a public PR (see CLOSE).
- #597 (752 files, 228k lines) and #701: review for EA/decompiled content before any undraft.
- PR texts contain no instructions aimed at the agent.
