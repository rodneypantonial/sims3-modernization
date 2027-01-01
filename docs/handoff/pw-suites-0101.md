# pw-suites-0101: red suites after the page writer join

Merged merge/pagewriter-join2-0101 at 54f6023d8d.

Green: saveaudit, saveguard, oldframes, pwnatbodies, check-docs-code, tuned-gate-check, fix-repro-check,
modguard, interaction-sweep-report and queue-wiring-selftest (both with --self-check), realism, cloudeds2,
cloudedtimestatue, cloudedmasterpush, farevents, cloudedcensus, icguard, swapinvoke, farobj, recloudwriteslice.
Earlier: cloudedspawngate, cloudedidentity, resortstaff, keepkinds, bornensure, waitinglocals, savekept,
hide-spawns, proven-fixes, selftest-lock.

Open:
- swap-stack-audit: `RecloudWriteSliceRecords.cs:63 instance delegate through Delegate.CreateDelegate: use Fixes.Bind`.
  Smallest fix: `getClassOn = (RwsGetClass)Fixes.Bind(typeof(RwsGetClass), db, getClass);` and compile
  DelegateBind.cs into tools/selftest/recloudwriteslice (and any other test that compiles the file).
  `// bind-ok` is honoured for ts3agent only.
- selftest-all self-check (LOCAL_ONLY): result in C:/ts3wt/_selftest-logs/pw-suites2-0101-selftest-all.log, not read.
- fx 167/169 not run, native EA build not run (icguard.inl never compiled).
- pw-own-sv (repros.json) not run in the game.

Notes:
- oldframes: RcHarness/RcGame split is 94de7226bb; the resume is allowed in allow.txt (f1e9048594).
- RecloudWriteSliceRecords swapped-ok / swapinvoke-ok reasons: swaps of get_Item/Add are on ReferenceHashtable,
  get_Position on MapTag; the reflected objects are EA's chunked lists, PersistedClass and our FastStreamWriter.
  The EA field types were not checked against the assemblies.
- repros.json: the sweep-* block must stay last.
