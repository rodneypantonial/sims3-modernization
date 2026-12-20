# Handoff: gapb2 rerun3 triage (2026-12-20), branch bugfix/gapb2-rerun4-1220

Agent 1 stopped at the context cap after triage of gapb2-homeskeep (no code, no build, no queue yet). Worktree C:\ts3wt\gapb2-rerun4-1220 = dev/bugfix/gapb2-rerun3-1220 @22c36192a; no game-copy junction yet.
Logs: C:\ts3wt\gapb2-rerun3-1220\probe-out\queue\clouding-gap-b2-rerun3-1220-2026-12-20-gapb2-*.

## 1. gapb2-homeskeep FAIL `hollow: 0 NPC(s) held at the save`: hollow repro (timing), plus one far-Sim T4 lead
- Hold never formed. All 3 `recloud-npc` tries refused (job log 00:32:47-53): `recloud refused lot=0x6C11001CBF267060: a Sim a running situation names routes to the lot: sim=Bessie Clavell route=near (retry)`.
  Native log l.4697-4816, each try: `clouded-desim: fade sim=Jamie Jolina` -> `recloud refused ... a household lives here (desim kept: desim in flight 1)` -> `frozen cancel step=pre-write` -> seconds later `desimreturn: made sim=Jamie Jolina`. The lot never clouds, so desimreturn rightly makes him back at once; at the paused save he has a Sim -> 0 held. Not a fix result.
- Repro fix to do (tools/harness/repros.json clouded-desim-return-homeskeep-sv): retry recloud-npc until `recloud out` (more tries / longer until, e.g. 6 x 5 s) or pick an NPC home with no near-route Sim; and pause right after a `recloud out` answer, before the `returns min:1` and `save` steps. Do not touch the refusal rules (they protect household/near Sims).
- "gone=1" is NOT a desim loss: gone = open claims (DesimReturn.cs:187-191). The one open claim is Simis Bachelor from FarSimT4.cs:178 (r==2): native l.4360 `farsimt4: Simis Bachelor was built by another path; our placeholder removed (P4)`, then l.4542 `farsimt4: Simis Bachelor has no Sim after the rebuild before due alarm (conflict, must be 0)`, then l.4562 `desimreturn: removed=1 back=0 other=0 gone=1 waiting=0 failed=0`. waiting=0 + failed=0 + still gone at 00:32:55 = the reinstate (UdReinstateLater -> DrTick/DrOne) dropped or never made him. OUR BUG candidate (T4 conflict counter must be 0; FarSimT4Core.Wake rebuild failed after a P4 re-hold). Next: read DrOne/UD.RetClaim drop reasons for a DsClaim with DrFar false, check native.json counters 5540-5559 (conflict) and whether Simis has a Sim in npc_records; fix behind the farsimt4 switch.

## 2. lot-limit `load lot=0x6C11001BA7277F80 ms=15029 limit-ms=15000 end=finished` (native l.3300): NOT decided yet
- Preceded by `sliced-pagein: activated lot=0x6C11001BA7277F80 ticks=65 max-tick-ms=35.3 ... total-ms=14675 path=limit`. Machine for this job: noise high (triage pack). Compare with gapb liveness ms=15256 and the job's -machine.jsonl other-CPU before deciding; no loosening without that evidence.

## 3. gapb2-generic-decay HOLLOW: not triaged yet
- `recloud: frozen cancel lot=0x0908001D21C2C960 step=drop ms=1489.2 max-slice-ms=6.1 why=guard-E3`; machine `other CPU mean 19.0% max 27.1%`. To do: grep guard-E3 in mods/ts3fixes/src, decide guard vs our bug, else pick a lot that completes.

## 4. Not started: queue clouding-gap-b2-rerun4-1220.json, build, fix-ledger, docs, selftest-all, gate-check, push, chain, autoshare, PR #3.
