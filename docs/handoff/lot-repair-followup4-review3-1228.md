# Lot repair: third review fixes (branch bugfix/lot-repair-followup4-1228, from ea301ec69)

State: WIP commit, context limit. NOT compiled, NOT tested.

Edited, one per review finding:
1. `.retry` holds {list time, save time}, honoured only for the same save (clouded-stale.inl).
3. A whole `behind` page load sets k.Older (CloudedSaveGuard.cs SgRepairEnd, native carry op 31). The "asked-for older load is
   never judged" half is unchanged: only native's -21 judges it. Read the finding again.
4. A damaged generation's `.keep` is not released; "another game build / world" is not damaged.
5. Prune deletes `.older` and `.retry` with their page.
6. `.older` holds the row stamp plus the clocks (g_clTicks, not file save time: a resave's file time is unknown at commit) of the
   saves holding that row; each commit adds its own. Carry 30 answers 4 without a duplicate filter; the notice adds kRepairTwice.

Tests added (never run): clouded-test.h TestClPend, saveguard/SaveGuardTest.cs. None proven to fail without its fix.

Left:
- `selftest.exe --clouded` (scripts probe-out/lot-repair-followup4-1228-*.cmd), saveguard selftest, undo-check per test.
- Finding 2: build + register ts3fixes 1.67 and EA 1.69 (TS3_REF_DIR=game-copy/assemblies-ea169, TS3_BUILD_DIR), and rebuild
  both ASIs (lotrepairstale1228 rows are now stale). Version bump.
- PLAN.md line; docs/1074 note for items 1, 4, 6; split commits not done.
