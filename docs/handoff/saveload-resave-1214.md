# Saves after a save-load deferral: two failed jobs (2026-12-14)

Branch `bugfix/saveload-resave-1214` from d36df9111. State: code written, NOTHING compiled or tested yet.

## sv-mbx-guid (cause proven by code and log)
1. `clouded.cpp` `ClLoadNowImpl`: `ClLoadNowRc(g_clLoadNowOne(id), objects, g_clBoundB, g_clBoundN)`. The order of arguments is free in C++; the binds were read before the call that sets them. The first lot was judged by 0 of 0 (rc -24, its own line says 2 of 2), the other ten by the lot before. Its scripts were bound at that moment.
2. The row stayed deferred, the save barrier loaded the lot a second time: `bound 0 of 0`, `noscript=2`. From here on the live lot has no scripts.
3. The guard did not refuse that save: `CbWorldLoaded` -> `ScReset` -> `SbReset` -> `SgShortReset` cleared `sSgNoScript` after load-now had filled it (log lines 3577, then 3728, page-in 3939, save end r=0).

Fix: the call on its own line; `SgShortReset` only at `CbWorldQuit`. Selftest case and mutant for 1 added. **Still needed for 2/3:** a managed case "the list survives CbWorldLoaded, not CbWorldQuit" with a mutant (saveguard suite; check its stubs of `SbReset` / `SgShortReset`).

Queue rule: the job swaps the guid on purpose, so `defer-match NO` is the condition under test and its forbid entry is wrong for this job only (require it there instead). Every other rule stays.

## sv-workday-resave-on (cause found, no fix written)
Third object = one object that `CbRandomObj` takes out of the count (`objects=2 native=3 random=1 late=1`); it is already there at the stage, before the save, and not a placeholder. `CslStage` writes `st.Count` (2) to the row, native `ClPageInEnd` compares its raw count (3) with it: -21. All 3 of 3 scripts bound, managed check census=equal. Its class is not logged. This is the count half of review comment 7687101052 finding 1.
Do not change the row count (the managed check and SgPageShort compare with it) and do not drop the queue rule. Candidate, not verified: for a deferred row native compares with its own saved id list (`g_clDefCnt`, `ClDeferRowOn`) instead.

## Saves
Kept saves: `game-copy/harness-saves/Repro-MbxA-*`, `Repro-Workday[BC]-*`. MbxA-1 and MbxA-2: the lot has Mailbox and TrashcanOutside with a script class in both. Totals differ without an explanation yet: 14224 -> 14265 objects, 1327 -> 1358 without a script class. The script contents of the two objects are not compared. The workday saves are NOT compared: `tools/save-lot-records.ts` stops with "object 285: 0 script parts". So "no save damaged" is not shown.

## Next
1. Explain the +41 / +31 per lot, make the reader cope with the workday record, compare B with C.
2. Fix the -21 count, managed case, mutants.
3. Build both editions, suites (clouded native, cloudedcensus, cloudinggates, saveguard, recloud), register the EA set.
4. Queue: sv-mbx-guid, sv-workday-resave-on, then smoke and twogames.

Assisted with AI
