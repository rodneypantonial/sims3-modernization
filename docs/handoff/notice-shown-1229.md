# Handoff: notice-shown-1229 (lost-save note deleted although Show returned null)

Branch bugfix/notice-shown-1229 from merge/clouding-final-1229 @ d1439b045. Worktree C:\ts3wt\notice-shown-1229 (game-copy is a junction).

## Done
- [verified, IL of UI.dll] 5-arg StyledNotification.Show returns null when TutorialModel.IsTutorialRunning is true or the NotificationManager instance is null; the shorter overloads forward to it.
- SgShow returns true only for a non-null notification. SgNotice queues a text that was not shown (no duplicates); SbOweStep asks again every 5 s. The queue is not cleared at a world change, so a caller's "told" flag loses nothing.
- The save-lost note and `*Old` lines use SbNoteSay (not queued): the file is kept until every line is shown, and shown lines are not repeated. sSbLost goes through the same wait.
- tools/selftest/savebarrier/run.ts: pass, mutants 8/8, 36/36, 89/89; 200 quote marks checked.
- ResetException pin in desimrefs/run.ts (row "save S1: DsBeforeSave ...") requires `catch (Sims3.SimIFace.ResetException) { throw; }` [verified by reading the regex; suite not run].

## Left
1. Compile ts3fixes Steam and EA. SgShow is outside the test compile (#if !SAVEBARRIER_TEST), so it is NOT compiled yet.
2. Run saveguard and desimrefs.
3. Full Steam native build.cmd with selftest at d1439b045 or this head (the change touches no native code): Alienware fails at clouded-test.h:1096, ClPageInPrep(0x61, q) should be -8 (from fb6b3bfca7). If it passes here, read the test code for what about the machine could change it.
4. Old code was not run against the new rows.

## For the merge
SgNotice callers that bugfix/urn-save-through-1229 and bugfix/save-lock-retry-1229 add were not listed. They need no change: SgNotice keeps the text itself. Only a caller that deletes a file on the answer needs SbNoteSay.

## Risks
- A queued text from one save can be shown after another save is loaded (needs the tutorial or no notification manager).
- The queue lives in memory: quitting the game before it is shown loses it (the lost-save note file is kept).
