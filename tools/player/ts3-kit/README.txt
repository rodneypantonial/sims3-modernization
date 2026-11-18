TS3 kit: ts3native retail 1.67 TEST BUILD + diagnostic tool
===========================================================

What this is
- A TEST build of ts3native for the retail / disc (non-Steam, non-EA-app) TS3W.exe 1.67 only
  (PE timestamp 52D872DA, SizeOfImage 0xE5B000, file version 0.2.0.209). It is ts3native 0.36.276-retail1,
  the same files as the GitHub pre-release "retail167-test-1118". Not a release. Not run in game by us yet.
- A tool (TS3Kit.bat) that can diagnose your setup, start the game and capture what it writes, install the
  test build for you, and undo the install.

Start
1. Extract the whole zip to a folder (not inside Program Files).
2. Double-click TS3Kit.bat. Windows may ask "Windows protected your PC": More info > Run anyway.
   If the game is under Program Files, right-click TS3Kit.bat > Run as administrator for install / uninstall.

Menu
1. Diagnose (read-only)
   Changes nothing. Looks at Windows, graphics drivers, every Sims 3 install and user folder it can find,
   the settings files, mods list, logs (and which ts3native features stood down or loaded), crash files, Windows security settings (Controlled folder access,
   antivirus), OneDrive / moved Documents folders and more. Writes one file to your Desktop:
   TS3Diag-<date>-<random>.zip (report.txt, report.json and copies of settings and log files).
   Your Windows user name, home folder path and computer name are replaced by <user>, %USERPROFILE%, <pc>
   in everything inside the zip. Save files are only listed (name, size, date), never copied.
   Nothing is uploaded: you send us the zip yourself. Open report.txt first if you want to see what is in it.
2. Launch the game and capture (read-only)
   Notes every settings file, then starts the game THE WAY YOU NORMALLY DO: it lists your Desktop and Start Menu
   shortcuts of the game, Sims3Launcher.exe, Steam or the EA app, marks the one that looks like your usual one and
   asks you to pick (or you start the game yourself and the tool waits). Starting TS3W.exe directly is only the
   last choice: a direct start can make the game see another graphics device (for example without the Apex
   Radiance / RTX Remix bridge setup) and then the game resets ALL its options. The chosen way is in report.txt.
   It waits until you quit, then compares the settings files before and after and collects every log written
   meanwhile.
   Please: load a save, change one setting in the game options, save, quit normally.
   If the game hangs or crashed, press C in the tool's window to collect right away. A memory dump is only
   written if you answer Y; it stays next to the zip and is not put inside it.
3. Install the retail test build
   Checks that the exe is retail 1.67, shows what it will write, asks Y/N, makes a backup, then writes
     Game\Bin\ts3native.asi   (the test build)
     Game\Bin\ts3native.ini   (the test build's default settings; your old ini goes into the backup)
     Documents\Electronic Arts\The Sims 3\Mods\Packages\ts3fixes.package   (the script half of the fixes)
     Documents\Electronic Arts\The Sims 3\Mods\Resource.cfg   (only if you have none: the standard one, so the
                                                               game loads Mods\Packages; uninstall removes it again)
   If the kit has a payload\diag folder, it first asks: normal test build or diagnostic build (logs more for us).
   and, only if you say yes, merges the recommended Sims3SettingsSetter settings into
     Documents\Electronic Arts\The Sims 3\S3SS\S3SS.toml   (your other S3SS settings are kept).
   It checks each written file by sha256. TS3W.exe and Options.ini are never changed.
   Backup folder: Documents\Electronic Arts\The Sims 3\TS3Kit-Backup\<date-time>\
   You still need an ASI loader in Game\Bin, as for any .asi mod. The kit does not install one.
4. Uninstall
   Puts back the files from the newest backup; files the kit added are removed. Backups are kept.
   By hand: delete ts3native.asi and ts3native.ini from Game\Bin and Mods\Packages\ts3fixes.package (or copy
   your old ones back from the backup folder).

Please use a COPY of your game folder for testing, and back up Documents\Electronic Arts\The Sims 3\ first.
When the tool asks for the game folder, paste the path of that copy.

After a game start, Game\Bin\ts3native.log should contain:
  release: 0.36.276-retail1 retail
  host build: retail 1.67
and no "SKIP all" or "FAIL" lines. Steam and EA app players: this build is not for you.

Files
  TS3Kit.bat                         starts the tool
  tools\TS3Kit.ps1                   the tool (plain text, readable)
  payload\ts3native-retail167.asi    sha256 83df334a20ed4088e96d1bef47e0c00749feea2994653c11b43e8b93ec01ceb2
  payload\ts3native.ini              sha256 137d53ac9af7f549f8928bedb74ae65877d25aa0b614f094725a81448d29e52f
  payload\ts3fixes.package           the ts3fixes script mod that goes with the test build
  payload\S3SS-tunings.toml          the S3SS settings the installer can merge
  payload\diag\                      (only in some kits) diagnostic ts3fixes.package + ts3native.ini

Credits
- Sims3SettingsSetter (S3SS) is by sims3fiend: https://github.com/sims3fiend/Sims3SettingsSetter
- The S3SS settings in payload\S3SS-tunings.toml are the ones this project runs next to Apex Radiance
  (thanks to the Apex Radiance team for the shared test setup). S3SS and Apex Radiance are not included.
- ts3native: https://github.com/rodneypantonial/sims3-modernization (issue #555 for this retail test).
