# Handoff: bugfix/same-clock-list-keep-0101

Base 01f997d385. Hole 1 fixed; hole 2 taken out (code kept on lane/same-clock-mark-wip-0101, 6288d5f584).

## Hole 1
ClKeepPrev returns bool: copy the earlier list to .prev, else rename it, else the callers (ClManifestWrite, late write,
ClPendTake) do not replace it. In that last case save B's own list stays born.<clock>.pending. The load of B takes it (B's .nhd
is not older than it) and reads it from there if it still cannot be renamed [verified, case g3 "save as, still held"].
A second fault on that .pending (a later same-clock save writes over it, a failed save drops it) is not handled.
Also a kept .prev alone now counts as "a list exists" (no test: needs a third failure).

## The five red checks (l, n, g, g save as, h save as)
Caused by the WIP, base passes (0 failed). Cases l and n put a folder at the .txt path to fail the rename; ClKeepPrev renamed
that folder to .prev, and the test's clear() does not remove folders, so later cases found an unreadable .prev. Fixed: a folder
is never renamed aside. No old check changed.

## Hole 2, not built: load choice by save file
Problem: two same-clock saves whose file times a copy or restore tool changed load the wrong list.
Dropped form: .mark sidecar with a hash of the whole .nhd at each list write and each load; about 70 product lines, cost not
measured, clouding steps have a 200 ms limit.
Design: same sidecar born.<clock>.<list crc>.<key>.mark, key = CRC32 of (file size, first 64 KB, last 64 KB). First check on
two real same-clock .nhd files that the key differs (a DBPF index sits at the end [inferred]); else use a value the save carries.
Lines: about 40. Cost: two 64 KB reads, about 1 ms [inferred]. Test: cases g4, g5 from the side branch, plus two saves that
differ only in the middle (must fall back to time order), plus time the key on the largest .nhd at hand.

## Line 446 assert
