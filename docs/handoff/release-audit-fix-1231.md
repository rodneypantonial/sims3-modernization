# Handoff: release audit fix 12-31

Branch `bugfix/release-audit-fix-1231`. Not pushed. No game run.

## Done
- Items 1-3: re-cloud waits copy `clouded-catchup-generic-all-sv`; rhcloud timeoutMin 202.
- Item 4: six damaged-page / lot-repair repros read "begun" and wait for out or FAIL; job timeoutMin raised.
- Item 5: trip-wait `filled` reads `lot=0x0908001` only (France lots are 0xB128...).
- Item 6: `refused-end` narrowed, new `recloud-unread` (n 117) in `tools/harness/audit/lint-wait.ts`; lint-wait self-check ok.

## Open
- Item 6: confirm `node tools/harness/test-audit.ts --self-check` rc 0 after the rule change.
- Item 7: run test-audit over `tools/harness/queues/release-*.json`; fix few `recloud-unread` / `refused-end` hits by the item 4 pattern, else list.
- Judge the `pending-once` J line and `require-stricter` (`clouding-off-l1-1231-ea`, job `l1-generic-families`).
- Report only: do `lot-repair-older-ea169` / `page-copy-save-ea169` in `release-3-lotrepair-ea` duplicate the 1228 ea169 queues (same pins, same arms)?
- Note: `clouding-gap-b-rerun4-1220` `gapb-farwake` timeoutMin 75 was already below its allowed waits (now 98); left.
- final-repin self-check is `node tools/harness/final-repin-1231.js . --self-check`.
