# bugfix/named-warp-hold-1213 (off 9668fa0d1)
Done: fix (docs/370 sec. 234), self-test `namedwarphold` (30/30 mutants), `keepkinds` and `cloudedcarry` pass.
Left:
- Both editions compiled before one last small edit in `CbLinks` (an `else` clause removed): compile both again (`tools/setup/build-fixes.ts` with `TS3_REF_DIR`).
- `householdexempt` failed on one unlisted site; the site is now listed in `sites.json`, rerun it.
- Run the other self-tests that read the changed files (`cloudedcensus`, `cloudedcensusflags`, `recloud`, `recloudtrigger`, `saveguard`, `savebarrier`, ...), one heavy job at a time.
- Fold; on the dive branch the hold must yield to a record on re-cloud (`DwOut`).
Self-test batch: 32 pass, 5 fail. `householdexempt`: spacing in sites.json corrected, rerun. `recloudtrigger` (2 source shapes) and probably `rhcloud`: text anchors changed by this fix (`RcWorldLoaded`, end of `RtPreRefusal`), update them. `epcensus`, `frozenpageout`: cause not checked, compare with 9668fa0d1. Do not fold before these pass.
