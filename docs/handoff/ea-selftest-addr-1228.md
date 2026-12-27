# EA selftest: Steam address literals in tests (2026-12-28)

Branch `bugfix/ea-selftest-addr-1228`. Test code only, no shipped code changed, nothing run in game, not merged.

The EA build of the native selftest (`/DTS3A_TABLE`) compared or corrupted literal Steam addresses while the code uses
`TS3A(...)`. Wrapped in `TS3A`: `arenatail-test.h` (pad patch and header writer sites; offsets written as row plus or
minus n), `memdiag-test.h` (manager and cache vtables), `selftest.cpp` (the same vtables, RG site 15, owner slots, probe keys).

Result (selftest exe only, each build compiled by hand, not `build.cmd`):
- Steam: `selftest ok`. The first run failed the timing assert at `p5b-test.h:432`; the rerun passed.
- EA 1.69 (the exe holds "EA app 1.69.47"): still FAILS, at `selftest.cpp:6671` (`TestXformGuard`). Stopped there after the
  five fix rounds allowed.

Next: `selftest.cpp:6656` sets `parent[0]` to the literal `0x01042CA8`; `crashfx.cpp:141` compares `TS3A(0x01042CA8)`
(EA 0x0108DCD0). Wrap it (and any `0x0107396C` there), rebuild EA, continue. Test literal, not shipped code [verified by reading].
The rest of the EA run is unknown.
