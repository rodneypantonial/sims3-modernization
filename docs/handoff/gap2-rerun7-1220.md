# Handoff: gap2 rerun6 triage (2026-12-20), branch bugfix/gap2-rerun7-1220 off 7e25b4215

Source run: clouding-gap2-rerun6-1220 (EA 1.69, chain gap2-rerun6-1220b, build 7e25b4215). verdict.ts: 0 PASS, 2 HOLLOW, 2 FAIL.
Logs: C:\ts3wt\gap2-rerun6-1220\probe-out\queue\clouding-gap2-rerun6-1220-2026-12-20-<job>*.
Agent stopped at the context cap before any fix; no code changed, no build, no rerun queue yet. A game job was running (v036-hh-privacyshoo-ea): static work only.

## gap2-destroy-gate: HOLLOW (trigger designed away), needs a forced repro
- Teleport to the far lot worked: `sim_where ... "lot":"Stoney Falls"` (step 19).
- Step 16 recloud_free already clouded the home; step 20 then got `recloud: REFUSED lot 0x6C11001CBF267060 is clouded already` (the agent reports "begun": the op is async). Harmless.
- Step 21 recloud-here: ClearArea faded the visitor before the drop: `clouded-desim: far-fallback sim=Jamie Jolina why=age-career (stub)`, `clouded-desim: fade sim=Jamie Jolina`, `recloud refused lot=0x0908001FDB5CDC40: a household lives here (desim kept: desim in flight 1)`, then `recloud out lot=0x0908001FDB5CDC40 ... destroyed=12` with no Sim left. No `src=ourdestroy` line.
- Cause [verified by source]: since docs/370 §42 (D10) every re-cloud runs ClearArea (CloudedRecloud.cs ~1553) and refuses while any non-kept Sim is on the lot (`desim in flight (retry)`); with unloaddesim off the Sim-on rule refuses instead. So a Sim is never destroyed inside RcSliceTick's drop loop; docs/405 §9.2 already predicted this ("EA's fade de-sims visitors outside our loop: the queue can be HOLLOW"). Six reruns cannot hit it through the visitor path.
- Next: forced repro per docs/TESTING.md ("events not fired: passes if a forced repro shows the counter"). Proposal: test-only harness op in CloudedBornCheck, e.g. `destroygate-probe:0x<clouded lot>`, that does `CloudedReentryCore.DestroyEnter(on, sCbNativeEv)`, asks the clouded home's page-in (same call EA's Sim.Destroy path reaches), then `DestroyLeave` in a finally; expect `native-defer kind=pagein ... src=ourdestroy` and 6271 +1, page-in done at the next CbStep. NPC home only (refuse household / unknown scope). Needs a ts3fixes build. Alternative: mark the job record-only with Rodney's OK.

## gap2-festival: HOLLOW, not finished
- After step 34 (`hour 3`), festival-state showed `season=2 target=5 kick=1 venue=SummerFestival window=0`; step 40 re-cloud out; step 41 `out=1 markers=0 season=5 target=5 kick=0 venue=ConstructionFestival`; step 43 `test_env season winter` then step 44 still `season=5 target=5 kick=0`. The case-2 wait `out=0 markers=1 season=[1-5] target=[1-5] kick=1` was never met in 180 s (`festival-due ... kick` 0 lines, `festival-kick ... kicked=1` 0 lines).
- Open question for the next agent: does `test_env season winter` move the festival target while the lot is out (target stayed 5)? Read steps 45+ of the log and the repro's expected season sequence before changing anything.

## gap2-claims-tied: FAIL (step failed), not finished
- `step reflect_call ... FarReproCheck ["tied-where"]: ERROR InvalidOperationException: far repro check: where: Jared Frio on lot True lot=Ocean Vista Cottage - 2br, 2ba routing False interaction none (tied-where)`: the rerun6 tied-clear-arm put the NPC on its own home lot, and tied-where refuses that. Check which lot tied-where expects (FarReproChecks.cs) vs where tied-clear-arm SetPositions it.
- Never-log: `lot-limit: (?!needed-load )\S+ lot=0x\w+` 1 line: read it; maybe the same correct refusal as festival (neverLogAllow is only on the festival job).

## gap2-far-away: HOLLOW, not finished
- `no visit bring: EA's visit gate refused every candidate, or no hidden footpath spot near the household home`; `liveaway: brought ... for=(venue|visit|host)` 1 line (want >= 3). Read the step log around 11:52-12:03 for the visit-gate refusal names.

## Gate paperwork still owed with the fix
docs/405 §26 (pre-mortem + static review), PLAN.md line, fix-ledger line, rerun queue clouding-gap2-rerun7-1220.json dry run 0, detached waiter (selftest-all, gate-check --base 7e25b4215), PR #3 triage line.
