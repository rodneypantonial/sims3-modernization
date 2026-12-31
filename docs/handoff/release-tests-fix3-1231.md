# Release test fixes from the audit (release-tests-fix3, 2026-12-31)

Branch `bugfix/release-tests-fix3-1231` from `merge/clouding-final-1231` @ 69f7842983. Test files only. NOT RUN in game.

## Done
- visit-home off/on: trigger overrides removed, `recloudAuto`, on-arm 90 min. [inferred] the trigger can take the NPC homes before `recloud_free`; that reads HOLLOW, not PASS.
- clouding-off-l1 85 min. reload-world `\2` to `\1` with regex cases, compaction 50 min.
- grave-save, recloud-walk-stale forced: `recloudAuto`. [verified] `walk-hold` holds only the after-save walk (CloudedRecloud.cs about line 1738), so the control arm's trigger stays; no game run.
- lot-repair (ea169 and steam167): older keeps the second copy; trip has camera_away before both re-clouds, 900 s slot waits, 115 min.
- epvenue 110 min, note says why the trigger is off.
- resortguest and ctl: `releaseDefaults`, load waits 600 s, 85 and 75 min.

## Refuted or kept
- bp-reload-world-inworld already saves Repro-ReloadWorld1229-IW.
- page-copy-hdr-ea169 kept: it saves Repro-Damaged-Hdr-1, not the save of page-copy-save, and damages the header (other case). The delete in clouding-continue-1231.md rests on a wrong name.
- homewake-off and homewake-refuse: no change. Trigger off is right for a forced test, preconditions read HOLLOW, managed lines carry the prefix.
- resortguest: trigger off kept, the repro re-clouds by hand.

## Left
- Same `\2` bug in repro `trip-wait-stuck-1228` area (repros.json about line 441060, queues release-5-misc-ea and trip-short-wait-1228): fix2 agent's files.
- Fixed 12-31: limits raised over the worst-case sum (until.maxS + waitS + args.maxS), no wait shortened: reload-world, inworld, compaction 52 (+3 min save load, REPRO_LOAD_MIN); lot-repair older 138, trip 163; epvenue 124; page-copy save 103, hdr 91. EA and steam167 alike. queue.ts has no upper cap.
- Not counted: the per-call reply timeout `timeoutS` (load_world 900, travel 300). [inferred] those replies return early; a hung reply on top of a full until wait could still pass the job limit.
