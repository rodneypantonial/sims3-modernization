# Handoff: notice-shown-1229 (lost-save note deleted although Show returned null)

Branch bugfix/notice-shown-1229 from merge/clouding-final-1229 @ d1439b045. Worktree C:\ts3wt\notice-shown-1229 (game-copy is a junction).

## Done
- [verified, IL of UI.dll] 5-arg StyledNotification.Show returns null when TutorialModel.IsTutorialRunning is true or the NotificationManager instance is null.
- SgShow is true only for a non-null notification. SgNotice queues unshown text; SbOweStep asks again every 5 s. The note file is kept until every line is shown.
- ts3fixes compiles for Steam and EA 1.69 (csc, 0 errors) at 9cee2c44d.
- Queued words are dropped at world quit or load (not travel, not compaction's reload) in SbOweDrop; kSbLaterLost stays (names no save). The note file is not touched; it is per machine and is told in the next world.
- Queue code moved below SbNoteUnmark: saveguard's note region had picked up a second SgNotice and did not compile.
- At 9cee2c44d: desimrefs 35/35, savebarrier 8/8, 36/36, 89/89. Against d1439b045 code (with a SgNotice shim) the 4 new notice rows fail.
- After the queue clear: saveguard 555/555, savebarrier 8/8, 36/36, 90/90.
