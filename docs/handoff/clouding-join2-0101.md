# Handoff: clouding join2 (2027-01-01)

Branch `merge/clouding-join2-0101` = JOIN (bcf08f2f40) + NPC lanes 2e726f486f + clouding scans 8375494be3 + JOIN test fixes fdf7b3c62c. Pushed to `dev` only.

Passed: ts3fixes and ts3agent build against assemblies and assemblies-ea169; queue-wiring and repro-wiring (`--self-check`), householdexempt, saveguard, savebarrier, recloudtrigger, petsettle, visitorclear, visitorcount, scanshare, cloudedmasterpush, cloudedcensus, resortstaff, saveaudit. All but the last four ran before the fdf7b3c62c merge (tests and docs only).

Open:
- Edit 5 of clouding-scans-1231.md: `OsActOn` is not on this branch.
- `monojit-cloudwarm.h`: hashes refreshed with the main checkout's native selftest.exe as `--norm-tool` (native not built here); exact rows `CbWbdKeepPaged`, `RkScanBegin`, `CiWalk.Hash` kept, not refreshed (census log).
- NPC-lane review fixes (`merge/npc-lanes-1231` @ fd35ff44a1) are merged. Its "Left" list stays open. With `cloudedrecloudtiedcancel` off, tied NPCs keep the lot loaded (decided).
- Not run: full selftest, mutants, native selftest, registered builds, gate, game.

## Old save no longer renamed before the write (2027-01-01)
`SbCopyOld` (Sim keeps its name, or known lost): when the full copy fails, native is armed (op 12, strict off) and renames the old
save only after the new package is written (`savewrite.cpp`, `SaveBackupHook`). A failed write leaves the old save under its name, so
nothing has to be renamed back. A failed rename writes nothing and says "not saved". `SbAsideResult` reads what happened (op 13).
Limits, not changed:
- A native part that cannot be armed renames before the write, as before.
- A failure after the rename (EA's copy of the new save into place) leaves the old save under its `.keep-` name; the notice names it.
- The other rename-first paths in `CloudedSaveGuard.cs` (grave urn rule, `SbSafeOld`) are unchanged.
- A damaged lot plus a kept name plus a failed rename can say "not saved" twice.

Checks after this (2027-01-01, `join2npc-*` logs): ts3fixes and ts3agent compile for both games; savebarrier, directsave, saveguard, householdexempt, saveaudit, clearnpc, recloudtrigger, unloaddesim --mutate, fix-repro-check, queue-wiring, repro-wiring, repro-order-check rc 0.
Red: `recloud` check `lotids` ("ids differ, too many calls, or a reader asks per object"). Its two sources and the test are unchanged from e8eddb4713, so not from this work. The rest of the suite passes with that line skipped.

## Three-branch merge (2027-01-01): stopped at the second
- Merged: `feature/recloud-stampwalk-1231` @ f3deba3c2c (de1508e495).
- Not merged: `bugfix/floor-owner-ea169-0101` @ 70662bf819. It sits on 173 commits join2 does not have (save matrix, frozen requeue,
  semroutable stack gate and more, under 8c63ad9e08); 41 files conflict. One needs a behavior decision: b39996553d starts the 8 ms Sim
  check budget after the Sim scan, join2's `RtCheckWhole` / `RtCommitUs` counts it from before the scan
  (`CloudedRecloudTrigger.cs`, `CloudedRecloudNpcCancel.cs`, `CloudedVisitorClear.cs`).
- The floor branch's own 20 commits (8c63ad9e08..70662bf819) still conflict in 8 files (PLAN, docs/51, docs/index, builds.json,
  crashfx.cpp, both addr headers, ts3native.ini).
- Not done: the two `ea169-overrides.csv` rows (go with the floor merge), `feature/pagein-native-1231` (a dry merge conflicts only in
  `tools/harness/queue.ts`).
