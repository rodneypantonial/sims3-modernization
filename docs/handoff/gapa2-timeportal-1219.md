# gapa2-timeportal-1219 handoff (2026-12-20)

Job `gapa2-timestatue` (queue clouding-gap-a2-rerun1-1219, EA 1.69) HOLLOW: `no time portal exists (gapa2-portal: before=0 spawned=0)`.

## Verdict: our bug in a test-only op (not EP11, not the world)
- EP11 is installed and in the registry pack list (ts3native.log `diag: registry packs: ... Into the Future ...`).
- Log: 7 polls `gapa2: portal exists before=0 spawned=0 ret=` (CanRunIntroSpawn false before intro hour + 2 h, EA re-arms its 10-min alarm), then every poll
  `gapa2: gapa2-portal threw TargetInvocationException` (ts3native.log line 5416 on).
- Cause (IL of TimePortal, verified): `TrySpawnTimePortal` = ClearIntroAlarm; exists? return; !CanRunIntroSpawn? SetupIntroAlarm, return;
  CreateObjectOutOfWorld("portal") ... `Simulator.Sleep` ... AddToWorld. Called inline from reflect_call (no sim task) the Sleep throws, after
  the alarm was cleared: EA never spawns, one out-of-world portal leaks per poll. EA itself runs it via `SetupIntroAlarm` -> `OneShotFunction` task.
- Source: mods/ts3fixes/src/CloudedGapsA2.cs:53-65 (`Ga2Portal`, comment "shortcut: assumes static").

## Fix (repro only, no rebuild)
tools/harness/repros.json `clouded-gapa2-statue-ol`: gapa2-portal step replaced by `reflect_set TimePortal.kPortalIntroStartTime=0`
(CanRunIntroSpawn first branch: HoursUntil(day 1 00:00) < -2 holds at 08:01), `reflect_call ClearIntroAlarm`, `reflect_call SetupIntroAlarm`
(EA queues the spawn task now). The following `TimePortalExists` wait stays the hard check.

## Pre-mortem / static review
- Second alarm or task: ClearIntroAlarm first, so one spawn task only; TrySpawnTimePortal rechecks TimePortalExists.
- Tuning change is test-only (in-memory static, reset at restart), not fix behaviour. Portal lands on the active household lot (EA's own pick): household untouched beyond EA's own intro.
- Unproven: kPortalIntroStartTime field name read from IL of the dump in the scratchpad (version of that dump not rechecked against 1.69 refs);
  mustMatch `^0$` will fail loud if reflect_set's Describe differs.
- Open: `Ga2Portal` op stays broken (inline call); fix it to queue a task in the next mod build or delete it.

## Next
`node tools/selftest-all.ts --base 75a37317a`, `node tools/harness/cleanup.ts gate`, chain clouding-gap-a2-rerun2-1219 `--after savematrix-slot-1219`, autoshare.
Dry run: `node tools/harness/queue.ts tools/harness/queues/clouding-gap-a2-rerun2-1219.json --dry-run` exit 0 (41 ok, 0 warn, 0 fail).
