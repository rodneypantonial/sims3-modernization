# Handoff clouding-1216-main (2026-12-16, part 1) - merge IN PROGRESS, nothing committed

Worktree `.claude/worktrees/merge-clouding-1216-main`, branch `integration/clouding-1216-main` from `dev/merge/redemptor-all-1216` 7f7f71150.
`git merge --no-commit dev/merge/clouding-1216` (87e6d7786, newest clouding tip; contains integration/clouding-1215-steam ef198c807) is
in progress with merge.conflictStyle=diff3. Not yet merged: `dev/bugfix/clouded-yield-lotsim-1216` (032f43bc0, docs only, on top of clouding-1216).
Keep-both resolver used: scratchpad kb.cjs (per-hunk modes o/t/b); rewrite if gone (20 lines).

## Resolved (not yet `git add`ed: run `git add` per file after a last marker check)
- agent-merge.cjs: PLAN.md (check 0 markers, then add), docs/51, docs/registry.md, PatchHandlers.cs.
- Keep both: docs/ai-usage.md, change-ledger 2026-12.jsonl, gameplay-preconditions.csv, swap-stack-audit.csv (regenerate if a selftest says so), docs/index.md (check doc-number clashes, docs/900 line may be doubled).
- registry-reservations.json: union by entry (38 from clouding) + new `fixes-9552` (9552-9576).
- Counter slot clashes moved (clouding side, not public): FarSimWho kFwho 9266 -> 9552 (9552-9574, clashed with buffgridtick/reuse 9283-9289);
  FarSimSearch FqNeedsPage 9289 -> 9575 (offset 319); CloudedRecloud kRcFxReslotFailed 6036 -> 9576 (6036 = readyowndone). selftest farsimsearch text
  updated. TODO: registry.md rows 6029-6040 (L1) and 9256-9299 (far-search) text to say so; kCounterSlots = 10000 (theirs) kept, note added.
- proven-fixes.txt: household twins from base (ours), clouding new off-list lines added.
- Fixes.cs: both Apply lists; one kCounterSlots line (10000).
- CareerLogic.cs: live PushHook = clouding (GwPush/WorkPush), frozen PushHook_v034 kept, GwSkip restored for it. gotoworkstale selftest = theirs.
- CloudedBorn.cs: clouding SbRun save hooks + SaveNamesLog("save") inside; frozen _v034 bodies kept; WalkHandSave + CiTreeWatchLog both.
- CloudedVenues.cs: VnInst restored to the v0.3.4 landing body (docs/1016); clouding run gate moved to new class VnRunGate, installed in ApplyVnInst on
  RunInteractionWithoutCleanup instead of the VnRun/VnImmediate pair (gate must refuse runs). Yielding frame again: TELL RODNEY.
- CheckLiveMap.cs: both; swapinvokediag = clouding's index 0.
- ts3native.cpp: version `0.36.368-cm1216` (367 taken by playwait1214). ts3addr-ea169.h / -retail167.h: union, count = rows (1868 / 1866), sorted, no dup.

## Left (in order)
1. Instantiator.cs: 20 hunks. Hunks 1-19 = household twins: take ours (base). Hunk 11: ours + kRhExitShareClear already present once (line 1054), so ours only.
   Hunk 20 (OnWorldQuit/OnWorldLoadFinished delegates): union of the try-calls of both lines.
2. tools/*: check-live-map.ts (both Patch lines + clouding `// live-swaps:` comments), harness fix-repro-check, idle-watchdog, player-baseline, preflight,
   queue, reach-check, repro-loop, repro, repros.json (24; merge-driver refused keyed merge), public-strip(.json, -preview.json), publish-public.ts,
   release-defaults-check.ts, selftest-all.ts, selftest cloudedcensus/savecomplete, setup/build-fixes.ts. Mostly keep-both; read each.
3. git add all, `node tools/agent-merge.cjs` once more, commit merge; then merge 032f43bc0; then `agent-merge.cjs finish` for both.
4. Builds (native Steam/retail167/ea169, ts3fixes + ts3agent both editions), register set clouding-1216-main, selftest-all (split new vs known on base),
   mutants, reference check, queue repins (version read-back 0.36.368-cm1216 + regexCases), LAN share copy, PLAN.md, push branch to dev.

## Part 2 (2026-12-16, continued)
- Instantiator.cs: hunks 1-19 ours, hunk 20 = ours + `SpeakerReloadWorldLoad` (theirs). The handoff's "kRhExitShareClear already
  present" was wrong: it was missing (Fixes.cs reads it); theirs' line re-added after kRhExitShareHh.
- repros.json: keyed 3-way merge by id (no row changed on both sides; 1784 rows), written as JSON.stringify(rows, null, 2).
- docs/index.md: the clouding line's index was already doubled (3 "# Docs index" headers); merged file deduped (exact lines,
  base lines changed on one side dropped, one header, newer "Doc numbers" paragraph). docs/900 line once.
  Doc-number clashes left as they were before this merge: 1006 (process-leaks / selftest-speed, both lines), 409
  (idle-watchdog / player-options-live-census, clouding line).
- registry.md rows 6029-6040 and 9256-9299 now name the moved slots (9576, 9575, 9552-9574).
- **Open question for Rodney (kept as built, do not change without his answer):** CloudedVenues.cs VnRunGate is installed on
  `RunInteractionWithoutCleanup` instead of the VnRun/VnImmediate pair, so a gated run yields a frame again. It was moved
  there because the gate must be able to refuse runs and VnInst went back to the v0.3.4 landing body (docs/1016).

## State at stop (part 2, context cap)
- Committed: merge 401741db5 (clouding-1216) + merge of bugfix/clouded-yield-lotsim-1216 (ledger §994, no clash).
- Fixed after the handoff: retail C4505 (SwKeep guarded `#ifndef TS3A_RETAIL`), sSmSave name clash (clouding's -> sSmSaveNo),
  v0.3.4-signature wrappers ScPageInAll()/CbSaveFlush(bool) for the frozen save hooks, Fixes.GwPush qualification (live map).
- Built in the worktree, NOT registered (rebuild from the committed tree before registering): ts3native Steam (out/, selftest:
  1st run saveslim-test.h:208 assert, rerun ok = flake), retail167 (out-retail/), ea169 (out-ea169/, cl /DTS3A_TABLE, script
  scratchpad build-ea169.cmd: same line as build-retail.cmd without /DTS3A_RETAIL, -> out-ea169\ts3native-ea169.asi);
  ts3fixes EA and Steam compile (TS3_REF_DIR absolute: game-copy/assemblies-ea169, game-copy/incoming-steam167/x/assemblies-steam167).
- Known: hookbodies selftest FAILs 117 hooks vs dev/release/v035-final-3 (clouding hook changes without kept _v034 bodies or
  allow.txt lines); check on 87e6d7786 whether it fails the same (expected) and decide allow.txt vs kept bodies.
- queue.ts --self-check passes only with TS3_LAUNCH unset (machine env).
- Game-copy junction exists in this worktree: remove it before any worktree removal.

## Next
1. `node tools/agent-merge.cjs finish merge/clouding-1216` and `... finish bugfix/clouded-yield-lotsim-1216` (main checkout).
2. Rebuild native x3 + ts3fixes/ts3agent x2 from HEAD, park under game-copy/*.clouding-1216-main, `builds.ts add` + check.
3. selftest-all (split new vs known on 7f7f71150 / 87e6d7786), mutants for changed files, repin queues naming clouding
   1215/1216 sets (0.36.368-cm1216 read-back + regexCases, dry-run each), LAN share copy with README + SHA-256, PLAN.md, push.
