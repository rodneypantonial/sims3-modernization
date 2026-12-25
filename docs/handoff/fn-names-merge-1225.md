# Function names merge (2026-12-25)

Branch `feature/fn-names-merge-1225`: one squash of the finished naming lanes on master 0a2614b4f0. On the private dev repo only; master untouched.

## Left
- Master merge: full selftest and gate-check run on `merge/fn-names-1226` before landing.
- Lanes 19-22 (partial lanes) added as a follow-up: proven rows only, 29 + 19 + 20 + 20 = 88; 0x63DBDC and 0x66A380 left out. Their remaining rows are unnamed.
- Comment fixes in `native/ts3native/fglprof-core.h`, `fglprof.cpp`, `treedrop.cpp` and one line in `.claude/agents/ts3-static-re.md` (merge/fn-names-lanes-1224) left out.

## Name conflicts to decide
- Address with two names: 0xAABB80, 0xAABBC0 (chain-lots vs outward-2), 0xAABC50, 0xAABCA0 (chain-lots vs lane11), 0xAACC40 (chain-lots vs lane13), 0xA934F0 (chain-lots vs lane4), 0xAAEFA0 (regrade-lots "confirmed" vs lane21), 0xF59AF0 (library vs mechanical).
- Name on two addresses: MemoryDB_Close 0x72B480/0x72AE10; RoofManager_IsPointUnderRoof 0xB97F80/0xB96380/0xBE87A0; Stream_ReadUInt16Array 0x4DD580/0xAA8300; Vector8_AllocateAndCopy 0x4AB140/0xB7B880; Variant_CtorArray 0xD71610/0x4F5FE0.
