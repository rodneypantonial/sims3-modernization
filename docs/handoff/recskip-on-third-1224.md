# RecordSkip on the third fold, ON (2026-12-24, branch merge/recskip-on-third-1224)

Merge of bugfix/recskip-copyfail-refuse-1220 @04ded22e17 onto 56d6214f23. Not built, not tested, not pushed.

## Conflicts
- CloudedSaveGuard.cs, CloudedSaveGuardCore.cs, savewrite.cpp, clouded-carry.inl, clouded-test.h, SaveGuardTest.cs: third fold.
  It already refuses every save whose full copy fails (not only with RecordSkip on), never trips, and has copy-only mode,
  travel-source copy, urn lists and ops 15-18. Branch's unused RsOn test stub removed.
- docs/registry.md: third fold (9581/9582 rows already there). PLAN.md, docs/51: both sides kept.

## Switches
kCloudedRecordSkip true (Instantiator.cs, build-fixes.ts XML), [Clouded] RecordSkip=1 (ts3native.ini).

## Open
- Nothing writes the pick list outside the harness op "pick" (CloudedRecSkip.cs RsOp). So for a player, ON only indexes
  records and skips nothing [inferred from callers; not run]. A player-facing picker is needed for any load gain.
- Native on + managed off (old package, XML False): native still pages back in before a save, but a failed page-in is
  then written with no guard refusal. Only possible with a pick list present.
- Keep arm throws or is unavailable: written with a warning, not refused (deliberate, third fold).
- Managed exception between arm and the native save leaves the native arm set for the next save [inferred].
- save-trip-hold @e1363bcee7: adds ClCarryImpl op 18 (SwKeepNow); the third fold already uses op 18 (g_clCarryBroken).
  Renumber it (next free op) in native and managed. Also touches savewrite.cpp, CloudedSaveGuard.cs, registry.md.
- kCloudedSaveRefuseShort left as is.

## Build and test
1. ts3native ASI + ini, ts3fixes package; register builds. 2. Native selftest, selftest-all (cloudedini pairs, saveguard).
3. Forced copy failure: queue clouding-recskip-copyfail-1220 (DRAFT, not armed; arm it with the new builds, use
   tools/harness/save-lock.ts). Expect "save keep: REFUSED", old save byte-identical, 9581 up, next save writes.
4. clouding-recskip-reconcile2 rerun (incl. playdel). 5. Travel save with a failed copy: written, warned, 9582.
