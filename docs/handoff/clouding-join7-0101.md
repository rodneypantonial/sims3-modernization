# clouding join2: join7 (2027-01-01)

Branch `merge/clouding-join2-0101`. Merged d8ca99b44b (other-Sims review follow-up) and 30a082f9f2 (tied-resume, switch off), then added step timers
`os-step`, `os-act`, `os-pass`, `os-walk`, `os-theft`, `os-goods`. No game run, no gate, no native build. Logs `C:\ts3wt\_selftest-logs\join7-*`.

Open:
- `desimrefs` 34/35, left red: `keep K2` expects the route refusal right after `UdTied`; the code now cancels a tied Sim's route first
  (`RxCancel "tied-route"`). Decide whether a tied Sim that a running situation names may be cancelled, then fix the code or the check.
- `othersims-opportunity --mutate`: 2 mutants survive (`target not asked`, `source and custom target not asked`).
- `othersims-pregnant --mutate`: 75 of 82 killed, 7 `mutation text not there once` (stale anchors).
- `recloudtrigger` red: `route-legs.ts` does not compile, its stubs lack `Sim.InteractionQueue` and `Route.RouteHandle` used by `OsRouteSign` (from
  d8ca99b44b). Fix the stubs, then run the suite and `--mutate`.

Join9: review fixes (os-pass round kept on unreadable anchors, route sign by identity, pins); othersims, othersims-slice, othersimsbehave, recloudtrigger (plain and --mutate), householdexempt, costlines green; fx 167/169 built.
