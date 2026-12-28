# Keep the old save (bugfix/save-keep-old-1228, 2026-12-28)

From 40cdd1f92. No new switch (under [SaveWrite]).

- World file `.nhd` missing in an existing save folder: full `.keep-<UTC>` copy before EA replaces the folder. A failed copy warns (log, notice); the save goes on.
- Save returns 0x10 after the backup step worked: `.backup` is renamed to `.keep-<UTC>`. If the rename fails, a marker `ts3native-protect-<name>.sims3` goes in the user folder (beside Saves). The next backup step retries; while it cannot, it copies the current target to `.keep` and skips EA's backup, so `.backup` stays.
- Notice: `ClIcCarry` op 26 (read once), shown by `SgReplaced`.
- Selftest: `selftest.exe --savekeep 1..4`. On the old code 1, 2 and 4 fail; 3 (backup step fails, nothing renamed) passes, as a negative check.
- Cleanup: nothing in our code deletes or rotates `.keep-*` folders.
- Travel saves: they write the working copy only and have no backup step, so neither case applies [inferred for "replaces no player save"].
- `build.cmd out` (one asi for Steam 1.67 and EA 1.69) and its selftest pass; saveaudit and saveguard selftests exit 0.
- Not done: managed build, mutant lines, game run, builds.json.
