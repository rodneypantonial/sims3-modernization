# Lane pw-native-seal-0101: the native seal is resumable (2027-01-01)

Branch `bugfix/pw-native-seal-0101` from `bugfix/pw-slices-0101` (`b78c09c235`). Finding 6, native part. No new DLL version, no managed change.

- `PwNatSeal` (`native/ts3native/clouded-pw-native.inl`) runs parts until 50 ms (`PW_SEAL_US`) are used, then answers 1. Parts of step 1: `seal-sections`, `seal-handles`. Parts of step 2: `seal-table`, `seal-commit`, `seal-check`. A step end always answers 1, as before.
- Managed side [verified, read]: `PwAdapterCore` returns `PwEvent.More` on 1 and calls `NatSeal` again; records, statics and `NatHand` run once (`mSealed`, `mNamed`, `mHanded`).
- Still one call each: EA's section writer `0x937450` (all sections at once, and it ends the script session with all managed data), our handle table, EA's table save, EA's package commit, our check of the temp. EA has no call per section, so the log names the part, not a single EA section.
- Log for a part over 50 ms: `clouded: pwnat seal-sections lot=0x... us=...` (same form for the other parts).
- No stop while the script session is open: when EA's writer did not end it, the handle table and the session end run in the same call.
- Abort between parts (load, save, close: the old `PwNatAbort` calls): the package step stays counted until `seal-check` has passed, so its close deletes the temp. From another thread the take is only marked; the next call closes it.
- Object count rule unchanged.

Pre-mortem: one huge lot can still hold the thread in `seal-sections` or `seal-commit`; more calls per take mean more frames with the lot frozen, so a take can reach the frozen timeout sooner; each extra call repeats `ScriptHit` and `EaQueued`.

Tests (2027-01-01): `tools/selftest/pwnative` first ran 113 of 116 mutants killed. The three survivors were test faults: two mutants made the program loop until its 20 s limit (`rc=null`), one broke the heap before the failed check was printed. With the mutants and the test output fixed, a rerun of those three killed 3 of 3. `pwnatbodies` 71 of 71, after its `PwBegin` pattern was updated to the current condition. The two `pw-*-sv` entries in `repros.json` moved before the `sweep-*` block (order fault from the parent branch).

Not done: game run. Steam selftest: one run ended at "P5b FAIL: no end after 600 s" (routing check); see the lane report for the rerun.

Steam selftest, three runs of the same binary: 1 (mutants running beside it) "P5b FAIL: no end after 600 s"; 2 (alone) assertion at `played-test.h` line 459, a temp file could not be written; 3 (alone) `selftest ok`. Cause of the first two not found [inferred: flaky, this lane did not change that code].

Open: `selftest-all` has 362 PASS, 0 FAIL but still exits 1. Seven tools have no self-check and no `NO_SELF_CHECK` entry: `tools/pw-keeplist.ts`, `pw-page-compare.ts`, `pw-repack.ts`, `tools/selftest/pagewriter/adapter.ts` and `stuck.ts`, `tools/selftest/recloud/gap.ts` and `lotids.ts`.
