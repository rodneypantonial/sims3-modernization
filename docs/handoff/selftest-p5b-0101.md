# TestP5b 600 s hang and played-test.h:459 (2027-01-01)

- P5b: test-only race. A destroy (or a held-out acquire) chosen before the lent window opens waits for the job or the window, while
  the worker waits for the destroy. eip 774a8a0c = ntdll NtWaitForMultipleObjects (WaitAsyncDone) on this boot. Fixed in
  p5b-test.h; job 40 forces the order (without the fix: `selftest.exe --p5b` hangs; with it: p5b ok).
- rows put assert (played-test.h): cause open, inferred share-0 CreateFileW meeting another handle on the file. Only GetLastError
  is printed now.
- Not run: EA 1.69 build, full selftest, gate, a loop under load.
