# Handoff: recloud-trigger-1211 (context cap, 2nd agent)
Main's decisions (12-11): (1) stutter: pre-check cheap refusals before queuing, slice the costly part, under 2 ms per step, max-ms counter;
(2) harness defaults `cloudedrecloudauto` OFF for every job except trigger jobs, shared setup + self-test; (3) keep 30 s tight idle,
[inferred] in docs/416, counter.
Done in WIP commit (NOT compiled yet):
- RcReach -> resumable `RcReacher` (CloudedRecloud.cs; RcReach drives it to the end, same answers).
- Trigger round sliced (CloudedRecloudTrigger.cs): scan -> household walk + household routing walks -> facts -> one `RtPreRefusal`
  per step (RcOutIter gates + RcFacts minus objects + RecloudDecide + HeldGate). `RecloudTriggerCore.Rank`, `TightEarly`, `kSliceUs`=1000.
- Switch `cloudedrecloudauto` (SwDefault = kCloudedRecloudAuto); RtOn uses ShortcutOn. CbStep times RcStep while pending (RtJobCost).
- Counters 6279-6283 reserved (fixes-6279): max us/step, job max us/step, pre-refused, tight-early, tight-scans; status op prints them.
Left:
1. Build (`node tools/setup/build-fixes.ts --tag recloud-trigger-1211`), fix compile errors.
2. Selftest tools/selftest/recloudtrigger: replace Pick tests/mutants with Rank (order + ties) and TightEarly; update shape regexes
   (RtOn now `ShortcutOn("cloudedrecloudauto") && !sRtHarnessOff && RecloudOn()`, `if (anchors == null) return;` kept, ended-job regex
   now followed by `if (!RtOn()) { sRtRound = null; return; }`, `sRcJob = "recloud:0x" + id...`); add shape checks for slicing/RtJobCost.
3. queue.ts shared setup: after the c0 counter gate and after `reloadGame` in reloadJob, `agent('patches', { cloudedrecloudauto: on })`
   with on = `j.recloudAuto === true` or the job's repro steps contain `recloud-auto:` (skip VANILLA / noOurs); pure helper + self-test;
   parseQueue must accept `recloudAuto`. Say "harness change" in the report.
4. docs/416: §5 stutter design, 30 s tight idle [inferred] + counters 6282/6283, pre-mortem (job's own RcFacts walk still one step
   ~0.7 s on success -> counter 6280 measures it; decision for Rodney), static review; docs/51 §813 line; registry rows; PLAN.
5. Then the old list: register build in builds.json (Start-Process + BelowNormal, `builds.ts check`), 3 correctness queues + stutter
   queue (hitch p99 trigger ON vs OFF), dry-run, `gate-check --record-mutation`, selftest-all --changed, full run in background. No chain.
