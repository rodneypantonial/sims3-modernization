# Handoff: lot-source-keep-1227 (keep a clouded lot's last good source)

Step 2 of the "never refuse a save" design. Branch bugfix/lot-source-keep-1227 on top of no-empty-lot-1227. [verified] = read or tested here.

Done:
1. Bad-lot mark: `<guid dir>\bad.txt` (one 16-hex id per line). Set by native on a failed page-in (not -2/-7/-8, not -21 with objects) and by ts3fixes (Carry op 20) for short or no-scripts lots; cleared (op 21) when SgJudge finds the lot whole and it has no scripts entry.
2. `ClPruneRun` deletes no page of a marked lot; unreadable mark file, or a mark that could not be written, deletes nothing.
3. `ClOutBegin` refuses a marked lot (-7); no wait, no message.
4. `SgCopyDeferred` (op 19 `SwKeepNow`) before `SgKeepWrite` writes; failure returns -1 and is logged, the existing arm path then behaves as before. `SwKeepCopy` compares a same-second copy byte for byte, else makes `-2`..`-9`.

Left before a gate row:
- Full `node tools/selftest-all.ts`, build the managed and native pair, register in builds.json, PLAN.md / docs index line / fix ledger, static review, pre-mortem, repro queue (failed page-in, then save, reload, re-cloud, check pages).
- Design step 4 (refusals to warnings) is not in here; `SgKeepWrite` still refuses on a failed copy.
- Check the re-cloud picker does not keep picking a marked lot first (one refusal per pick).

Remaining ways to lose a last good source: see design (.keep has no repair path; EA .backup after two bad saves; never-saved game has no copy). A marked lot that stays loaded and is saved keeps the loss in the save; only the older page and .keep copies hold the rest. A lot short while no judge runs (guard off) is not marked. A prune already on the worker when the mark is written can still delete.
