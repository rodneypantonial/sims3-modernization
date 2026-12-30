# Save matrix 2026-12-30

Tool: `tools/harness/save-matrix.ts` (docs/TESTING.md). Times UTC. Save ms = ts3native `save:` total per save.

## 2026-12-30T06:07 UTC NewDowntownWorld, start save null, build 9fdf3ce8ed+dirty

| time | case | result | saves | save ms | failed checks / notes |
|---|---|---|---|---|---|
| 06:07:52 | refuse-first | **FAIL** |  |  | case ran: FAIL: hollow repro: refuse-first: seed: no reply to 'reflect_call' (game paused, loading or blocked?) |

1 cases, 0 passed, 1 failed (refuse-first)

## 2026-12-30T06:42 UTC NewDowntownWorld, start save null, build 30a8483a25+dirty

| time | case | result | saves | save ms | failed checks / notes |
|---|---|---|---|---|---|
| 06:42:07 | refuse-first | **FAIL** |  |  | case ran: FAIL: hollow repro: refuse-first: seed: cloudedborn: spawngate check seed FAIL no community lot with a spawner that RecloudDecide accepts (found: class query 220, interface query +0, lot queries +0) |

1 cases, 0 passed, 1 failed (refuse-first)

## 2026-12-30T06:47 UTC NewDowntownWorld, start save null, build 30a8483a25+dirty

| time | case | result | saves | save ms | failed checks / notes |
|---|---|---|---|---|---|
| 06:50:06 | reload | pending | Matrix-NewDowntownWorld-reload-off-1, Matrix-NewDowntownWorld-reload-on-1 | 11356, 15212 | info routegate: N/A: no runtime switch, installed on both sides; its gates wait only while an async job runs (none with routeasync 0) |

0 cases, 0 passed, 0 failed, pending: reload

## 2026-12-30T06:53 NewDowntownWorld reload check of Matrix-NewDowntownWorld-reload-on-1 (ON), build 30a8483a25+dirty

| time | case | result | saves | save ms | failed checks / notes |
|---|---|---|---|---|---|
| 06:53:32 | reload | pending |  |  | info sims in world: 277 before save, 277 after load (NPCs come and go)<br>info Sims reset at load: household 0, others 0 (known limit, not a FAIL)<br>info lost other Sims: 0 of 104 not in the world after load (NPCs come and go)<br>info ScriptError files (ON): none since the save at 06:50:05 |

0 cases, 0 passed, 0 failed, pending: reload

## 2026-12-30T06:56 NewDowntownWorld reload check of Matrix-NewDowntownWorld-reload-off-1 (OFF), build 30a8483a25+dirty

| time | case | result | saves | save ms | failed checks / notes |
|---|---|---|---|---|---|
| 06:56:48 | reload | PASS |  |  | info sims in world: 276 before save, 276 after load (NPCs come and go)<br>info Sims reset at load: household 0, others 0 (known limit, not a FAIL)<br>info lost other Sims: 0 of 104 not in the world after load (NPCs come and go)<br>info ScriptError files (OFF): none since the save at 06:50:05<br>info ScriptError files per save: ON 0, OFF 0 |

1 cases, 1 passed, 0 failed

## 2026-12-30T07:29 UTC NewDowntownWorld, start save null, build b66deab530

| time | case | result | saves | save ms | failed checks / notes |
|---|---|---|---|---|---|
| 07:29:55 | refuse-first | **FAIL** |  |  | case ran: FAIL: hollow repro: refuse-first: refused before the old clear point, lot 0x6C1100342B1C14A0: recloud: recloud refused lot=0x6C1100342B1C14A0: objects not started (ensure held) |

1 cases, 0 passed, 1 failed (refuse-first)

## 2026-12-30T08:29 UTC NewDowntownWorld, start save Repro-spawnclear-born.sims3, build 07a80a23c1

| time | case | result | saves | save ms | failed checks / notes |
|---|---|---|---|---|---|
| 08:29:39 | refuse-first | **FAIL** |  |  | case ran: FAIL: hollow repro: refuse-first: refused before the old clear point, lot 0x6C1100342B1C14A0: recloud: recloud refused lot=0x6C1100342B1C14A0: object FFD200F6D140D920 (id 18433797284853504288) runs a script task the save would end |

1 cases, 0 passed, 1 failed (refuse-first)
