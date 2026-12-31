# Handoff: clouding join2 (2027-01-01)

Branch `merge/clouding-join2-0101` = JOIN (bcf08f2f40) + NPC lanes 2e726f486f + clouding scans 8375494be3 + JOIN test fixes fdf7b3c62c. Pushed to `dev` only.

Passed: ts3fixes and ts3agent build against assemblies and assemblies-ea169; queue-wiring and repro-wiring (`--self-check`), householdexempt, saveguard, savebarrier, recloudtrigger, petsettle, visitorclear, visitorcount, scanshare, cloudedmasterpush, cloudedcensus, resortstaff, saveaudit. All but the last four ran before the fdf7b3c62c merge (tests and docs only).

Open:
- Edit 5 of clouding-scans-1231.md: `OsActOn` is not on this branch.
- `monojit-cloudwarm.h`: hashes refreshed with the main checkout's native selftest.exe as `--norm-tool` (native not built here); exact rows `CbWbdKeepPaged`, `RkScanBegin`, `CiWalk.Hash` kept, not refreshed (census log).
- NPC-lane fixes from a Duet review follow on `merge/npc-lanes-1231`; merge them here.
- Not run: full selftest, mutants, native selftest, registered builds, gate, game.
