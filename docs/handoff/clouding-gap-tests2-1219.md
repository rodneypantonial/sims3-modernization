# Handoff: clouding gap tests 2 (2026-12-19)

Branch `bugfix/clouding-gap-tests2-1219`, base `merge/rc1219d-prep-1219` @bc42f52eb7. Nothing was run in the game or pushed.

Done: `tools/harness/queues/clouding-gap-tests2-1219.json`, 11 Steam jobs on rc1219d steam167. Two repros were appended to `repros.json` (`clouded-destroy-gate-run-sv`, `clouded-epvenue-recloud-run-sv`): copies without the `expectLog` keys that this queue shape ignores.

Open, in this order:
1. Dry-run the queue again. The last result read was exit 2, for the `expectLog` key in the EP venue repro; the fix came after it and its dry-run result was not read.
2. Split it in two (Rodney's request). Planned halves by job `timeoutMin` (limits, not measured times), 315 min each:
   - Steam: desim-return, desim-refs, hbsail-live, masterpush (these save and reload), far-buffs (needs the Baseline-BP save).
   - Lenovo EA 1.69, `clouding-gap-lenovo-1219-ea.json`: destroy-gate, claims-tied, far-away, owned-hold, epvenue, festival. All start a new Sunset Valley game. Take the pins and version read-back from `rc1219d-smoke-ea-1219.json`. Whether each works on EA 1.69 is not checked.
3. Write `docs/handoff/clouding-gap-lenovo-1219.md`: per job what it proves, HOLLOW rule, time, prerequisites, start command.
4. Read `clouding-evidence-others-1219.md` (session scratchpad, did not exist when last checked) and drop a job only for a result that checks the switch's own effect on unchanged code.
5. Incremental selftest and gate-check with `--base merge/rc1219d-prep-1219`. A selftest was started in the background; its result was not read.
6. Read docs/403 and judge the three generic catch-up switches.

Not covered by any job: kCloudedGraveLookup, kDesimSitKeep (the desim-refs repro turns it off), kCloudedArrivalDefer (the tele repro bypasses it), kFarSimFloor, kFarSimVisitT4, kCloudedRecloudRouteCross, kUnloadDesimFarWake, kCloudedModPlaced, kCloudedTimeStatue, kCloudedHolidayLights, kCloudedProtestPage, kCloudedRhqLength, kCloudedVenueRouteHook, kCloudedModGuardLog (log only), and the three generic switches.
