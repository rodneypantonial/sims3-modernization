# Handoff: bugfix/same-clock-list-keep-0101 (WIP, selftest RED)

Base 01f997d385. Task: two holes left by docs/handoff/same-clock-1229.md. Stopped at the context cap.

Both holes confirmed by code read, not yet by a red test:
1. ClKeepPrev only logged a failed copy; the list was then replaced and the prune took its pages.
2. No born list names its save file; ClOpenImpl ranks by file time only.

Done in clouded.cpp (compiles, /W4 /WX):
- ClKeepPrev returns bool: copy, else rename, else false. Callers (ClManifestWrite, late write, ClPendTake) then do not replace the list.
- ClSavePost writes an empty born.<clock>.<list crc>.<save mark>.mark; ClOpenImpl prefers a list whose mark matches the loaded .nhd,
  else the old time order. A kept .prev alone now counts as "a list exists". Product diff about 70 lines (limit given for hole 2: 60).
- clouded-test.h: cases g2 to g5 added before case h.

Red: `native\ts3native\selftest-only.cmd out-sc`, then `out-sc\selftest.exe --clouded`: lost-lots fails
l and n (`save(0) == 0 && there(pend)`), g (`load() != -3`), g save as, h save as. Not analysed. No g2 to g5 failure printed.
One earlier run also asserted at clouded-test.h line 446 (load, .pending older than the .nhd); the next run passed it.
Suspects: l and n expect the old rename-over-held behaviour (ClKeepPrev now returns false on a held .txt); "save as" may be the
test's identical .nhd bytes for both saves, or a stale .mark: check first.

Left: fix red, show each new case fails without its fix, mutant lines for clouded.cpp are in (run at fold), build.cmd and
build-retail.cmd, docs/370 note, docs/index.md line, builds.json.
Cost note: ClFileMark hashes the whole .nhd at each save that writes a list, and at each load.
