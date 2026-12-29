# Two saves at one game clock (branch bugfix/same-clock-1229)

Fault [verified, red test]: paused game, save, view the clouded lot, Save As. Both saves use born.<clock>.txt, the later
list replaced the earlier one, and the prune then deleted the lot's page. Loading the first save lost the lot.

Fix (clouded.cpp): ClKeepPrev copies the list to born.<clock>.<its write time>.prev before it is replaced. ClOpenImpl
ranks these beside the .txt by the loaded save's write time (newest list not after the save). The prune counts them.
A failed copy is logged and the save goes on.

Test: selftest.exe --clouded, lost-lots case g (red 2 checks before, green after). TMP/TEMP private.

Known issues, not handled:
- The earlier list is held at the load (-3), then a save: its .owed mark names the clock only, so that save follows the .txt.
- The copy fails (file held) but the replace succeeds: the earlier list is lost, as before.
- An older build does not read .prev and its prune can delete pages only a .prev names.
- A save with no list of its own clock that falls back to this clock's list reads the .txt, the later one [inferred].
- ClOlderCarry and ClStaleCarry changes to lists were not checked against .prev [inferred].

Left: registry, PLAN.md, fix ledger, builds.json, full build.cmd and EA build, mutants (two lines added), game test.
