# 409: Chain backlog, idle watchdog and night ask guard

2026-12-11, branch `feature/idle-watchdog-1211`, harness tooling only, no game run.

## Why

The game machine idled overnight twice (12-08, 12-10): a chain ended and the next one was either a script written "don't start" or waited on a decision, and the main session asked a question (AskUserQuestion) that blocked until morning. A memory rule did not stop it. Two guards replace the rule.

## 1. Chain backlog + idle watchdog (`tools/harness/idle-watchdog.ts`)

Named `idle-watchdog.ts`: `tools/harness/watchdog.ts` is the older in-session game watchdog (docs/172, docs/TESTING.md).

- **Backlog:** `probe-out/queue/backlog/<NN>-<name>.sh`, NN = priority (lowest starts first). Optional sidecar `<NN>-<name>.json`: `{ "after": "<chain name or END line>", "needs": ["<path under the main checkout>"] }`.
  - `after` as a name (`[\w.-]+`): met when `<name>.out` or `chain-<name>.out/.json/.log` exists in `probe-out/queue` (the chain ran; a running chain makes the tick busy anyway). Otherwise, or for a line: met when a `probe-out/queue` `*.out`/`*.markers`/`*.log` changed in the last 3 days contains it. Prefer the END line (or a `track.ts marker` text) when an older run of the same name may exist.
  - `needs`: every path exists (a build output, a save).
- **`tick`** (scheduled every 10 min): busy = a chain script or `chain.ts run`, a `queue.ts`, the game, a live `job-running` pid, a live `chain-run.lock` pid, `main.lock` younger than 30 min, or a watchdog start less than 3 min ago. Busy: nothing. Idle: the first ready item moves to `backlog/started/<UTC stamp>-<file>` (sidecar too) and starts detached like `track.ts switch` (out `probe-out/queue/<name>.out`, `TS3_CHAIN=<name>`). `track.ts` counts `backlog/started/*.sh` as chains (status, stop, switch see them).
  - A running build (`cl`, `link`, `csc`, `msbuild`, `dotnet build|msbuild|publish`) defers the start; after 30 min it starts anyway and logs it.
  - Idle over 20 min with nothing started (empty backlog or nothing ready): writes `probe-out/queue/IDLE-ALERT.md` and prints `IDLE-ALERT`. The main session reads and deletes it at session start.
  - One tick at a time: lock dir `probe-out/queue/watchdog.lock` (stale after 10 min or a dead pid). Refused inside a chain (`TS3_CHAIN` set): a tick there would not see its own ancestor chain.
  - Log `probe-out/watchdog/<date>.log`; state (last 20 ticks) `probe-out/watchdog/state.json`.
- **`status`**: backlog with ready / why not, last 5 ticks, alert present.
- **`install` / `uninstall`**: Windows scheduled task `TS3 Idle Watchdog` via `schtasks` (every 10 min, `conhost --headless` so no window pops up, always the main checkout's script). Linux/macOS: run `tick` from cron.
- Self-check: idle + ready backlog starts the head; busy (chain, game, queue.ts, job) starts nothing; unmet `after` (name and line) and missing `needs` start nothing; NN order; bad sidecar reported; a build defers until 30 min; empty backlog > 20 min raises the alert; a held lock and a just-started chain block a second start.

## 2. Night ask guard (`.claude/hooks/night-ask-guard.ts`)

PreToolUse hook on `AskUserQuestion`, registered in `.claude/settings.json` next to `orchestrator-guard.ts` and resolved the same way (the MAIN checkout's copy via `git rev-parse --git-common-dir`, so it goes live only once merged to master). Between 21:00 and 08:00 PHT (UTC+8 computed from UTC, not the system TZ) with no chain, queue.ts, game or job running (`idle-watchdog.ts busyReasons`; a build lock alone counts as idle), it denies with: "Night/idle: don't ask. Pick the recommended option, put the next chain in probe-out/queue/backlog/, and log the decision to probe-out/queue/morning-decisions.md." Day, or a busy machine: allowed. A hook error allows; a failed process listing counts as idle. Self-check: both edges (20:59/21:00, 07:59/08:00 PHT), the TZ math, busy allow, other tools untouched, no process scan by day.

## Install (after the merge, at a chain gap)

```
node tools/harness/idle-watchdog.ts install
node tools/harness/idle-watchdog.ts status
```

Risk [inferred]: Task Scheduler leaves a detached child running after the task's own process exits normally; check the first started chain survives the tick (its `.out` grows after the tick ends).
