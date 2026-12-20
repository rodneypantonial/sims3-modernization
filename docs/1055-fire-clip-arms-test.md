# 1055: fire-clip in-game proof (repro fire-clip-arms), v0.3.6 rc4 risk fixes

Status: test only, no mod change. Queue tools/harness/queues/v036-riskfixes-1220.json (job v036-fireclip-arms-steam, pins v036rc4b-steam167). Handoff: docs/handoff/riskfixes-1220.md.

Repro `fire-clip-arms` (tools/harness/repros.json): one load, 10 rounds alternating the fireclip + firecliphh runtime patch toggle off/on, in the smallest indoor room (2..10 tiles, hollow if larger or not full). Fire first lit with call:false, the room_full until-step waits for a full room, then start_room_fire doors:true call:true sends the fire department. Household stands by the mailbox. Proof: FireClipCheck counters (cases >= 1 and a handled case, errors 0), put-out status, list_sims deaths, sim_where stuck checks.

## Pre-mortem
- Room still hollow on the test save (no small room): the job reports hollow, not a pass.
- The 08:30 run read 7/8 tiles burning because the fire department was called with the first ignition; fixed by splitting the call.
- Burn sample covers the active Sim only; there is no burn event counter without a mod change.

## Static review
Only repros.json and the queue changed; no game code, no switch turned off. Selftest-all incremental 180 PASS, 0 FAIL on the clean tree.
