# rc1219d FpIdle restore (2026-12-19)

Fault: merge 401741db5 left the live `LoopIdleHook.IdleHook` without `FpIdle(me)` and put the call into the frozen `IdleHook_v034`
(auto-merge matched the identical tail). Far parking never ran on the rc1219d line (and preview/clouding-1219 @228ebdae0f).
[verified] source at 52f2eff161 and 228ebdae0f; IL of `ts3fixes.package.rc1219d-fold-1219-steam167` (live IdleHook ends at QwIdleAfter, IdleHook_v034 calls FpIdle).

Fix on this branch (base 52f2eff161, same mods/native source as the build commit 849ea55a79):
- live IdleHook calls FpIdle after QwIdleAfter; IdleHook_v034 back to the v0.3.4 body; frozen IdleHook_v035 added (released body, hookbodies PASS).
- tools/selftest/unloaddesim/run.ts: source pins (live calls FpIdle, v034 does not) with mutants. Same pin lines as Lenovo's e271d3961, so the fold converges.
- Lenovo's own fix: bugfix/gapb-farwake-occult-1219 e271d3961 + 0919b52f3 (package gapb-rerun2-1219-ea169, ea169 only, base is master).

Open: build ts3fixes under a new name (recipe of the rc1219d-fold package: tuning --on list not recorded in builds.json), register, gate, swap queue pins.
Not done: selftest-all incremental, gate-check, build, swap. Tonight stays on rc1219d-fold-1219.
