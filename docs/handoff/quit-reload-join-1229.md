# Handoff: quit-reload-join-1229 (2026-12-30)

Done: save guard (docs/12389) plus one log line per quitsimreset hook ("installed" / "NOT installed: <reason>"). Packages from a4300144bc, rows in builds.json:
- `ts3fixes.package.quit-reload-join-1229c-ea169` (076883109c1a)
- `ts3fixes.package.quit-reload-join-1229c-steam167` (0fad27762672)

EA queue `tools/harness/queues/quit-reload-join-1229-saveguard-ea.json` (save and quit, then load that save): dry run and write audit passed, no slot or chain start.

Open:
- Gate: selftest-all incremental is not green on this head. The earlier run had one FAIL, tools/swap-stack-audit.ts (missing rows for the two save hooks), fixed and its self-check run alone. The full rerun was stopped on request; the gate slot runs its own.
- `builds.ts register` refused to repin a Steam queue (its pins are not reachable from this worktree); the Alienware pins 1229c-steam167 itself.
- No harness step forces a Sim reset in quit state 5 (`quit_game reset_sim` is state 6 only).
- That the placement before a save does not yield is [inferred] (delegate, not in the call graph).
- Merge into `merge/clouding-final-1229` is still to do by the merger.
