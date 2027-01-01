# Handoff: bugfix/same-clock-check-0101 (base 033e624f3c) - WIP, test-only

Cause [verified]: timed test holds. On a saturated machine (CPU 100%, selftest at below-normal priority) eight nominal 25 ms
HeldWait sleeps took 1125 ms and the 60 ms helper thread had still not run ("write ok=0 err=5 spent=8 ms=1125 thread=258"),
so "new1" (clouded-test.h TestClHeld) failed at either of its two asserts. Line 1121 (stale scan, 80 ms helper against the
scan's 250 ms) is the same shape [inferred: not reproduced here]. No product fault seen.

Done: flakediag.h releases a hold from the product's Nth Sleep (no helper thread); used for new1, line 1121, the locked
manifest load. "40 waits, not 160" (< 2500) and "hold" (< 600 / < 1500) now bound the ms the product asked to sleep, same
numbers. A block that is not a Sleep is no longer caught by these two.
A default-priority --clouded run at 033e624f3c passed (rc 0).

Not done:
- A/B counts base 01f997d385 vs head, >= 40 each (runner: C:\ts3wt\scc-run\loop.mjs <exe> <label> <runs> <parallel>).
- Full native selftest (build.cmd) and one clean --clouded after the last edit: see the commit / report.
- Same timed-helper shape left at clouded-test.h ~1310 (200 ms vs 2 s) and ~3625 (300 ms, SwRename 20 x 100 ms).
- Line 446: not looked into further. ".prev alone counts" cover: not done.
- TEMP test folders have fixed names (ts3n-clpend-test etc.): parallel runs need their own TEMP.
