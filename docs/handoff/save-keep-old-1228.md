# Keep the old save (bugfix/save-keep-old-1228, 2026-12-28)

From 40cdd1f92. No new switch (under [SaveWrite]).

- World file `.nhd` missing in an existing save folder: full `.keep-<UTC>` copy before EA replaces the folder. A failed copy warns (log, notice); the save goes on.
- Save returns 0x10 after the backup step worked: `.backup` is renamed to `.keep-<UTC>`. If the rename fails, a marker `ts3native-protect-<name>.sims3` goes in the user folder (beside Saves). The next backup step retries; while it cannot, it copies the current target to `.keep` and skips EA's backup, so `.backup` stays.
- Notice: `ClIcCarry` op 26 (read once), shown by `SgReplaced`.
- Selftest: `selftest.exe --savekeep 1..4`. On the old code 1, 2 and 4 fail; 3 (backup step fails, nothing renamed) passes, as a negative check.
- Cleanup: nothing in our code deletes or rotates `.keep-*` folders.
- Travel saves: they write the working copy only and have no backup step, so neither case applies [inferred for "replaces no player save"].
- `build.cmd out` (one asi for Steam 1.67 and EA 1.69) and its selftest pass; saveaudit and saveguard selftests exit 0.
- Not done at first handoff: managed build (done below), mutant lines, game run, builds.json.

## Follow-up (2026-12-28)

- Backup step result: a non-zero low byte means success [verified, disassembly]: EA 1.69 call at 0xAAFE8E, then `test al,al; je 0xAAFEB0` to error 0x10; Steam 1.67 has the same code at call 0xAB134E. `g_swBakOk = (r & 0xFF) != 0` is right.
- Managed build of ts3fixes (`build-fixes.ts`, Steam 1.67 and EA 1.69 reference assemblies): compiles without errors; `refs-resolve-check.ts --src mods/ts3fixes/src` exits 0 for both.
- `--savekeep 3` guards the backup-result check: without `&& g_swBakOk` in `savewrite.cpp` it fails (selftest.cpp line 2429).
- Still not done: mutant lines, game run, builds.json.
