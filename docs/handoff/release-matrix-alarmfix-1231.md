# release-matrix-alarmfix-1231 (test code only, NOT RUN)

Job `release-matrix-alarmcarry-ea`, repro `clouded-alarmcarry-reload-sv`, lot pinned to 0x0908001D21C2C960.
Two `dialog_expect` steps added: old steps 26/27/38/46/47 are now 27/28/40/48/49.

Open:
- No CarryAll alarm is known on the pick: the only logged capture of it has `global=0`, and no log found has `global=` or `wide=` above 0.
  The `global|wide` step is expected to stop HOLLOW before the save. Needs a lot census or an agent command that places a
  chosen object on a chosen lot (a build), neither done here.
- After the job: `node tools/harness/alarmcarry-check.ts <native log>` (not wired into queue.ts).
- Dry-run refuses only for Clouded.StaleRestore and Clouded.OlderPage.
