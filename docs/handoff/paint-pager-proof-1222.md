# Paint pager proof (Atlas docs/044 section 8.8), prepared 2026-12-22, not run

Done:
- Queue `tools/harness/queues/atlas-paint-proof-1222.json`: the two TP-6 paint jobs (off, then on), pins unchanged
  (atlas-main20e-1127). No new Atlas build: `paintpager.cpp` and `native/atlas-oop` unchanged since 5a7dfb2 on Atlas main.
- On arm now requires fills > 0, fill p99 <= 2000 us, 0 rollbacks, 0 sentinel faults.
- Repro `atlas-tp-strip-8192`: screenshots `pp-loaded` / `pp-live`, `sameMaxS` guards.
- Dry run: preflight ok. selftest-all: 29 PASS, 0 FAIL.

Start (from this worktree, no game job or chain running, after the clouding fold's gate):

    cd <main checkout>/.claude/worktrees/paint-pager-proof-1222 && TS3_PROPAGATE=0 node tools/harness/chain.ts start paint-proof-1222 <this worktree>/tools/harness/queues/atlas-paint-proof-1222.json

About 30 minutes (2 x 15, inferred from job estimates).

PASS: both jobs PASS (that covers no crash, 0 script errors, paint paged out, filled back, p99, no rollback or fault), and by hand:
- `big=` at `tp-loaded` and `tp-live` about 130 MB higher in the on arm (docs/044 8.8, inferred);
- screenshots `pp-loaded` / `pp-live`: ground the same in both arms.
- P4 count and hash of the first `atlas:paint hash` line equal across arms (P1-P3 unequal counts: inconclusive).

FAIL: any job FAIL, unequal P4 hash at equal count, black / wrong ground in the on arm. `big=` not higher: memory
gain not shown.

Bin: queue.ts sets state `apex-oop-atlas` (apex plus `atlas-oop.dll`) and `Bin/atlas.asi`, and restores after (inferred
from the harness design; check with `node tools/turbo-compat.ts` status after the run).

Not checked: that the current Apex restart host still loads `atlas-oop.dll` (last such jobs: 2026-11-28); the 11-27
ts3native / agent pins against current Apex; that `AtlasStrip_8192.world` gets staged from `game-copy/harness-worlds`
(it is not in InstalledWorlds now).
