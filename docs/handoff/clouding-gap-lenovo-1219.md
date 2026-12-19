# Clouding gap tests, EA 1.69 half (2026-12-19)

For the Lenovo agent. Release name: 0.4.0-experimental (may go out 12-20).

Branch `bugfix/clouding-gap-tests2-1219`, base `merge/rc1219d-prep-1219` @bc42f52eb7. Head: see `git log -1` of the branch (the final report names it).
Build set `rc1219d-fold-1219-ea169` (registered, lineage integration-ea): agent package 0d3dd597e5da, ts3fixes package 382a51f56654, asi cca7e04dbe08 (prefixes of sha256; the dry-run prints the full build check). Native version line `ts3native 0.36.370-rc1219n`.

## Queue and start

Queue: `tools/harness/queues/clouding-gap-lenovo-1219.json` (6 jobs, EA 1.69, `rewind: auto`, `independentJobs: true`: a FAIL does not stop the rest).

    node tools/harness/queue.ts tools/harness/queues/clouding-gap-lenovo-1219.json --dry-run
    TS3_PROPAGATE=0 node tools/harness/chain.ts start clouding-gap-lenovo-1219 tools/harness/queues/clouding-gap-lenovo-1219.json

Run `chain.ts start` from inside the worktree. Check `node tools/harness/track.ts status` first: no other chain or job may run.

## Jobs, highest player risk first

All jobs start a new Sunset Valley game (save `menu`) and carry the full clouding FORBID list (native fault, born/mark/roundtrip failures, household touched, script errors 0). Each also requires its own switch lines, so a job where the switch does nothing cannot pass.

| job | switch(es) | proves | limit |
|---|---|---|---|
| gap2-destroy-gate | kCloudedDestroyGate, kCloudedNativeEventDefer | page-in requested from our own destroy is deferred: `native-defer kind=pagein ... depth>=1 src=ourdestroy` | 75 |
| gap2-epvenue | kCloudedEpVenueRecloud | an EP venue lot is queued for re-cloud and goes out: `ep-venue recloud queued>=1`, `lot=0x7D6F001A00D62480 out` | 75 |
| gap2-festival | kCloudedFestivalLots | festival lot out, due/kick/window states, back in with census=equal | 60 |
| gap2-claims-tied | kCloudedDesimTied, kCloudedDesimWake, kFarRebuildUnseen | three `far repro check: as expected` lines (tied, tied-control, claim woken) | 23 |
| gap2-owned-hold | kCloudedOwnedHold | owned-object refusal and restored=ok (repro step answers) | 60 |
| gap2-far-away | kFarSimAway | `liveaway: brought sim=... for=venue/visit/host` x3 and the away expect line | 22 |

## How to read the verdict

`node tools/harness/verdict.ts` per job. PASS = every require line seen, no FORBID line. HOLLOW (a required own line never appears, or a repro step N/A) = the condition never happened: not a pass, not a fix result, hand to a triage agent. Any FAIL: `ts3-fail-triage`. Do not weaken a regex to get a pass.

## Unchecked on EA 1.69 (first things to look at)

- The queue is the Steam queue with `steam167` replaced by `ea169`; pins, save `menu` start and repro keys were not run on EA. EP venue lot id 0x7D6F001A00D62480 is from a Steam world: if the EP is not installed on EA the job goes HOLLOW (own line missing), not FAIL.
- Rewind: recent EA/Steam chains logged `rewind off (Bin state is not apex-rewind)`. With auto, a refused rewind is a fresh start. Every job here reloads (game 1, menu, born game 2), so a snapshot is held only after the last reload (docs/270 sec 61); jobs that would reload after the cut leave the group.
- The Steam half runs on the other machine: `clouding-gap-steam-1219.json`.
