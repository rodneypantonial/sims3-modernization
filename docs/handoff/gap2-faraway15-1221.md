# Handoff gap2-faraway15-1221 (2026-12-21, EA laptop)

Rerun14 causes are read from its logs. A is changed in the repro (not run in a game), B is a mod problem: WIP code, not compiled.
No selftest-all, mutants, gate, push, chain, propagate or PR #3 post yet.

## Cause A: repro (verified in the log)
`recloud refused lot=0x6C11001C82372890: a Sim a running situation names routes to the lot: sim=Buster Clavell route=near (retry) |
GroupingSituation {"errors":0,"lot":"28 Hour Wellness Gym",...,"found":0`
- Type GroupingSituation, not GoHereWithSituation (that was the earlier guess). `found` is 0 in every line shown (output capped at 40).
  The refusal text (no household on the lot) is from the first handoff; the 900/300 character cut hid it here.
- He blocked all six homes of the list, 13:40:12 to 13:40:54, so another home does not help. The repro must stop his route.
- recloud-free.ts: cancel his queue (never a household name), 2x per home, then rotate. The wait after a cancel is now 1 s, not 6 s:
  the situation runs on and may push a new route, and the 5 s keep memo is only read for a Sim that still routes.
- Not proven: that he stops routing long enough. If rerun15 still shows him, the repro has to end the GroupingSituation (agent handler,
  new agent build; refuse when a participant is household, selected or unknown scope).
- Open: one route "crosses" all six homes. RtCrossesOp also holds on an unreadable route (RtHeld), and its reason is not logged for
  this op. Cheap next step: add `held=` + sRtHeld to the DhKeeps refusal, CloudedRecloud.cs:839 (the trigger line already has it).

## Cause B: our mod (line and passes verified, mechanism inferred from code)
`lot-limit: queued-take-out lot=0x6C11001AF257C5D0 ms=67607 limit-ms=60000 end=refused`, next line `recloud retries=5 waited-ms=67607`
- Fed by born-second-pass. Each try is about 10 s (`stage=facts objects=175 ms=10311.2`, then `ms=10378.8`): the sliced walk, CloudedRecloud.cs:1456.
- Try 1 cancels Jovan Vargas, try 2 Cornelia Goth, each answers "route cancel in flight 1 (retry)". Later tries were past the 40-line cap.
- RcStep (CloudedRecloud.cs:2780) counts walk time as waiting, so 60 s is about 5 tries, and each try finds another passing NPC.
- The end is safe: the lot stays loaded. It costs repeated walks, cancelled NPC queues and a held slot. Not noise; allow rule unchanged.

### Fix design (not built)
1. CloudedRecloud.cs:1556: when RcRouteClear answers "route cancel in flight", do not end the try. Leave the try/catch block, then
   `yield return false` and call RcRouteClear again each step until it answers null or another refusal, at most kRtCeilingUs (2 s,
   RecloudCore.cs:918) plus one step. RouteStep then clears a near route or fades a reach route with no new walk.
2. After that wait run RcStale(id, vector, swGen) and the household check again. A changed lot or household scope refuses as now.
   Check first: sRcRouters is filled in RcFacts (CloudedRecloud.cs:455-468); a Sim that starts routing during the 2 s is not in it.
   Rebuild the routers without the full walk, or show that the later end checks catch it.
3. Only for the stepped (sliced) path; the one-call path keeps the retry. "desim in flight" keeps the 60 s retry.
4. Switch: new, default on, for example `cloudedrecloudroutewait`. Off = today's retry. Counters: waits, waits that cleared, waits that
   ended in a refusal (reserve slots in docs/registry.md first).
5. Tests: recloudtrigger shape check + mutants (no stale check after the wait, no 2 s bound), householdexempt site pin, docs/416 8c with
   static review and pre-mortem. Do not raise kRetryMs and do not allow the line in the queue.

## Cause B: WIP code (2026-12-21 evening, NOT compiled, NOT tested, NOT run)
Differs from the design above: `RcRouteClear` is not called again, so there is no Sim scan per frame and no fade on an old walk.
- Open check, answered from code [verified]: a Sim that starts routing during the wait is not in `sRcRouters`, and no rebuild is needed.
  The commit of every sliced op runs `RcStale`, then `RtNpcHold(lot)`: a fresh scan of all Sims (on the lot, uses it, route ends there,
  route crosses it). It refuses the lot. `RcGen` covers household-scope Sims (band, route end, target) and any Sim on the lot.
  That refusal has no "in flight", so the op ends there and the feed does not ask the lot again; it stays loaded.
- 60 s limit [verified in code]: `RcBegin` sets `sRcNpcT0` once and `RcStep` compares real time since then, walks included; only paused or
  save-held time is given back. 10.3 s per walk plus a gap of at most 1 s gives the five retries of the log.
- `CloudedRecloud.cs` `RcOutIter`, after the facts try block: only with a sliced walk, `yield return false` per step until the cancelled
  Sims stopped (`RcRoutersLeft`), at most 2 s (`RecloudCore.RouteWaitStep`). All stopped: `RcStale`, `RcObjectsRefusal`, go on.
  Past 2 s a near Sim passes unless its route crosses the lot; any other one left = today's retry with a fresh walk.
- No teleport, fake or save change is added. The trigger's own op never cancels, so it never waits. The 60 s limit and allow rule are unchanged.
- Switch `cloudedrecloudroutewait` / `kCloudedRecloudRouteWait`, default ON. Log line `recloud route-wait lot= sims= left= ms= end=go|retry`.
- MISSING: counters. No slots reserved, because `docs/registry.md.lock` of the main checkout was held (pid 32068, alive at 22:50).
  Needed: 3 `fixes` slots (waits, waits that cleared, waits that ended in a retry), bumped where the log line is written.
- Risk to check: the wait adds up to 2 s to the frozen time (`FrozenPageOutCore.TimedOut`, `kCapUs`, value not read); past it the op is cancelled.

## Next
1. Lane builder: reserve 3 counter slots and bump them; compile; PURE test of `RouteWaitStep` (0 left = go, below 2 s = wait, at 2 s = retry)
   with mutants; shape checks in tools/selftest/recloudtrigger (`RcStale` after the wait, 2 s bound); householdexempt sites; switch lists
   (tools/setup/far-on.json, ts3agent switch names); docs/416 8c with static review and pre-mortem; PLAN.md; fix ledger.
   Then build and register `gap2-faraway15-1221-ea169` and repin rerun15 (still pinned to gap2-faraway14-1221-ea169), dry run.
2. ts3-merger: selftest-all, mutants of recloud-free.ts, gate, push, chain, propagate.ts, PR #3 post.
Base 32be3f68f is gated; d5f6ff605 has no gate note. Logs: log-lines.ts needs `--dir .claude/worktrees/gap2-faraway14-1221/probe-out/queue`.
