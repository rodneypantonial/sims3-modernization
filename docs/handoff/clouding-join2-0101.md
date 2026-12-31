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

## Pagein-native and floor owner merged (2027-01-01, newest)
Done:
- Part 1: `feature/pagein-native-1231` @ bc01ca1696 (bee888d9c2). Job `pagein-stonefx-cycle` is expected to FAIL in game. queue self-check, fx167/169, native compile rc 0.
- Part 2: floor owner fix, two commits: the log-only `FloorDrawCheck` base (native parts of ba60ec3b64 + 5dfff4c066), then one squash of 8c63ad9e08..70662bf819 (20 commits). Two ea169 override rows added; ledger §886 of that branch is §1061 here. Native Steam and EA asi compile rc 0 (no selftest run).
- `bugfix/floor-owner-fixrun-0101` @ c4c5d0ac7c adds no native code over d342ea4626; nothing taken from it.
Left out (large dependency, decide): the `floor-owner-scrub*` and `buildmode-decl-crash*` queues. They need the `bm-loop` save-matrix case and agent changes from the 173 commits (save-matrix.ts +983 lines), so the fix has no repro queue on this branch. Also the fixrun builds.json row and save-matrix screenshot lines.
Open:
- Part 3: cherry-pick the behaviour of b39996553d (8 ms Sim check budget starts after the Sim scan) inside `RtCheckWhole` timing; the scan stays timed and logged (200 ms per step rule); add or adapt the selftest.
- `docs/51-inference-ledger.md` I-118-7: 0xEA82D0 is `mono_assembly_get_object`, not `mono_type_get_object`.
- `docs/2014-clouded-lot-events.md:40` fails `check-docs-code.ts`.
- All end checks (logs `C:\ts3wt\_selftest-logs\join4-*`; native build script `join4-native.cmd steam|ea|retail`): ts3fixes + ts3agent 1.67/1.69; native EA/Steam/retail with selftest; recloud recloudtrigger recloudstampwalk savebarrier saveguard cloudedcensus householdexempt resortstaff hookbodies costlines cloudinggates + changed suites; queue --self-check; fix-repro-check; check-docs-code. Warm-list hashes not refreshed.
