# Handoff: save fixes from the 12-22 design audit (bugfix/save-audit-fixes-1222)

Base: merge/clouding-fold-1221 @c12459cb1b. Audit files (untracked, main checkout): .claude/audit-1222-SUMMARY.md section 2, -G1/-G2/-G3.md.

## Done
- A3 (37a4fcf013): re-checked at the code, real. CloudedRecloud.cs: RcDetach checks all containers, unparents; RcEmpty runs last;
  drop record built before the first step that can throw; catch calls RcDropThrew (hull step too).
  Selftest tools/selftest/saveaudit (lib.ts: method(), behaviour(), wiring() for the next fixes); cloudedmasterpush wiring rule updated.

## Not yet run for A3
- C# compile: tools/setup/build-fixes.ts needs game-copy/assemblies, absent in this worktree (junction it, or point the build at the main copy).
- Full incremental tools/selftest-all.ts (only saveaudit and cloudedmasterpush ran, both PASS).
- No build registered, no docs/index.md line, no fix ledger row, no doc number reserved.

## Left, in order
1. G2-2 (real by reading; latent, CarrySaveArmed=0). Plan:
   - savewrite.cpp: answer 1 = [SaveWrite] hooks installed (ts3native_counters.saveReady) and g_st.spanEnd < 0 (backup, copy, final
     never entered); else 0/2. Forward-declare it for clouded.cpp (included at ts3native.cpp:7121, savewrite.cpp at :6820, so
     savewrite comes first) and return it from ClIcPageInCost(101) (clouded.cpp:3120). Old native returns 0 there.
   - CloudedCarryCore.Redo gets `bool untouched`; CloudedSaveBarrier.SbRunTwice passes
     CloudedIc.Version() >= 3 && PageInCost(101) == 1 (throw = false). Also update the cloudedcarry selftest, the comment at
     CloudedSaveBarrier.cs:176 and docs/1001:81-83 (old save does NOT survive a failed copy step).
   - Do not turn CarrySaveArmed on.
2. F1+F6, G1-1 (SbAlive in the CloudedBorn.cs:1875 check drain).
3. G1 (CbSaveFlush walks a changing list). 4. F2, F3, F4. 5. G2-5, G2-4, G2-3. 6. F5 (small or design only).
Line numbers above are from the audit; re-check each at the code.

## Game runs (queue not written yet)
- A3: harness throw after the n-th kept item (one in a container, one on a slot), save, reload; save copy only.

Stray file: .claude/_a3.mjs in this worktree (patch script, untracked; a delete hook refused removal).

## Added by the coordinator: one commit after item 5 (not started, not re-checked)
World-quit clears from .claude/audit-1222-J3.md (main checkout): J3-1 sSmPend (clear at world quit and world load; can apply an
old lot-type cleanup to the next save), J3-2 sCiOut, J3-4 sRhHhTrips, J3-3 sRcDamaged (reset for the next world, keep it after a
native fault). Re-check each at the code first. One selftest that quits a world and checks all four. Skip J3-5 and sRcKeptCancel.
Note for J3-3: the A3 catch also sets sRcDamaged.
