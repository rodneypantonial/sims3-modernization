# 1040 Moodlet grid stuck on v0.3.5: buffgridtick stale rebuild (2026-12-19)

Import of public PR #1178 (alexvixell35-stack, fix/buffgrid-stale-1218) onto release/0.3.6. Built, NOT RUN in game (contributor says the same).

## What
- Player report on v0.3.5: moodlet tooltip with only "+Mood: 10" and time left "-", a Sim reset refreshes it. Reading of EA code (contributor, decompiled, not repeated here): the cell shows a `BuffInstance` the selected Sim no longer has; the panel was not rebuilt after the buff changed.
- `buffgridtick` (BuffGridTick.cs, counters 9283-9285): `ChangedHook` folds a change onto the queued task only if that task was queued under `kBgtStaleUs` (250 ms, real time, `SrcNowUs`). An older live task is dropped, the grid is rebuilt at once, `kBgtFailed` counts it, `sBgtLastError` names the reason. `Run` reads the model as `IHudModel` (the path `SimInfo.OnBuffsChanged` uses).
- `kBuffGridTick` and `kBuffGridReuse` default OFF (Instantiator.cs, tuning XML in build-fixes.ts). `kBuffGridInPlace` stays ON. UI only: no save, teleport or fake, so no household exemption applies.

## Pre-mortem
- The stale-task bound may not be the player's trigger (no repro exists). Then the panel still sticks with the switch ON; shipping with both OFF removes the exposure, at the cost of the 4-7 ms per buff change that the UI A/B runs (#1078, #1079) measured.
- A 250 ms bound under a long frame drops a live task and rebuilds twice; harmless, only a counter.
- An old package with the XML default True keeps the switch on: the game reads the package tuning over the code default, so the XML edit in build-fixes.ts is the one that counts.

## Static review
- `Run` returns on `sInfo == null`, so a task dropped by `ChangedHook` does nothing when it runs later. `sRunning` still passes the inner call through.
- `SrcNowUs` wraps after about 71 min; `unchecked(now - queued) < 250000` is wrap-safe for the 250 ms window.
- No new counter slot, no new switch name; `buffgridtick` and `buffgridreuse` stay in proven-fixes.txt, listed as excluded (UI perf, not an EA gameplay fix).

## ON flip (last commit, rc4 merger takes it only on Rodney's word)
`kBuffGridTick` and `kBuffGridReuse` default true (Instantiator.cs, tuning XML in build-fixes.ts), `buffgridtick`/`buffgridreuse` active lines in proven-fixes.txt. Read-back: the repro `ui-buffgridtick-othersim` demands `switch True, ready True` in `BuffGridTickCheck grid`. Take only with a PASS of queue buffgrid-on-1219-steam; a real FAIL keeps both OFF and the follow-up fix below goes first.
