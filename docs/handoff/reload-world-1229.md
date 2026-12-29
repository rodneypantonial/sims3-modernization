# reload-world-1229 handoff

Branch bugfix/reload-world-1229 (from merge/clouding-final-1229 fedbcae0c). Finding: docs/204 §12.

Done
- Q1: Compaction is off by default (ts3native.ini `[Compaction] Enabled=0`, compaction.cpp default 0). Opt-in players
  could reach the holiday world after trip, return, save (v0.3.7 Compaction.cs:221).
- Compaction fix (de514cc7e). `node tools/selftest/compaction/run.ts` passes; its new checks fail on the old source.
- Q3: ReloadLastWorld has no IL caller.

- Harness: `menuReload` (repro-loop.ts), used by repro.ts and profile-world.ts; wiring selftest fails on the old code.
- Queue `tools/harness/queues/reload-world-1229-ea.json` written, dry-run OK, not run (about 12 min, estimate).

Not done
- Run the queue (also the only live proof of the menu route). Native selftest beyond build.cmd and selftest-all not run.
- Optional, from the earlier plan: in-world reload with `inWorld: true` to reproduce; menu load without ts3native and ts3fixes.
