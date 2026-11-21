TS3 kit 1121.k3: ts3native TEST BUILD for the retail game (disc / EA folder install, TS3W.exe 1.67) + diagnostic tool
=================================================================================================================

What is in this kit
- payload\            a TEST BUILD of ts3native for the retail 1.67 game, not the published release: asi 0.36.298-mkit2
                      (current code plus core-mod matching: script methods of core mods such as simler90's gameplay core
                      mod or NRaas ErrorTrap can now use the faster compiled path; plus a fix for a rare crash in that
                      compiled path), the v0.3.0 settings with that matching switched on ([MonoJit] CoreModMatch=1, a
                      larger method table and code region than kit k1, so more script methods with many mods
                      fit), the fix for the 0xD71EBD crash switched on ([HostMapIterFix]), and ts3fixes.package
                      from the same code plus a fix for Buy <-> Build mode switching leaving the game paused.
                      New in k3: a faster way to update autonomy's object lists when objects move (the long pauses
                      in your last log). In this kit it runs as a check only: the game still does its own update and
                      keeps that result; ts3fixes computes the faster answer next to it and writes a
                      "commodmapfast:" line to Game\Bin\ts3native.log when a move takes 50 ms or more, or when the
                      two answers ever differ. The pauses do not get shorter yet; the next kit switches it on once
                      these lines show it is exact.
- payload\diag\       the same asi and package, with read-only measurements switched on in its ini (PC check,
                      mod timing, task timing). See README-diag.txt.
- TS3Kit.bat          the tool: 1 diagnose (read-only report zip on your Desktop), 2 launch the game your usual
                      way and capture, 3 install (asks N = normal or D = diagnostic; backs up first),
                      4 uninstall (puts the backup back), 5 quit.

The installer only accepts the retail 1.67 exe (Game\Bin\TS3W.exe, PE timestamp 52D872DA, image size 0xE5B000).
It writes Game\Bin\ts3native.asi, Game\Bin\ts3native.ini and Documents\Electronic Arts\The Sims 3\Mods\Packages\
ts3fixes.package (it picks the user folder the game uses, also when Documents is in OneDrive), after a backup.
TS3W.exe and Options.ini are never changed. The diagnose option never changes anything; it masks your Windows user
name, computer name and home folder in the zip.

After an install, Game\Bin\ts3native.log says "host build: retail 1.67".

Next kit: the faster virtual-call path (VSlot) is not in this kit yet; it follows once its tests pass.

Source and issues: https://github.com/rodneypantonial/sims3-modernization
