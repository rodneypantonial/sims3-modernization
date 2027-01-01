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

Not done: game run, gate, selftest-all.
