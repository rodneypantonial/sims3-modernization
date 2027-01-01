# join2 fixes, 2027-01-01 (branch `merge/clouding-join2-fixes-0101`, from 40b970d5d2)

Not run in game.

## Done
- db933f8995: every edit of the red-suite triage. The late `selftest-lock.ts` failure was missing SCANS entries (5 files); the `selftest-all.ts` one was not: `cloudedmodevents/run.ts` was missing in LOCAL_ONLY.
- 673395c2d9: `OsOfficerStays` holds on a household caller and while `police` is in kCloudedOtherSimsHeldKinds.
- 0873956084: merge of feature/npc-trip-resume-0101 (25429e5ae5). No conflict. The two sides changed different source files; only docs/index.md, householdexempt/sites.json and recloudtrigger/run.ts were changed by both, and no line was doubled or lost.
- After the merge: the two new holds now stop only the acts that end the police call (both burglar settles), not the cancel of a stuck fight. Reason, from the 1.67 IL: `PoliceSituation.FightBurglar` has a failure callback and no timer, `WaitToBeFought.DoLotCheck` and the burglar's Leave do nothing while `IsBurglarBeingFought` is true. So a fight whose interaction never ends has no end of EA's own, and it would keep the lot loaded. The cancel does not end the call: EA goes on with it.
- The officer's own household and in-sight tests still stop the cancel, as before.
- ts3fixes and ts3agent compile for 167 and 169; ts3fixes has 0 unresolved refs.

- savekept: duplicate `MuDue` stub removed. `tools/selftest-pure.txt`: pagein-share, cloudedmodevents and othersims-core listed PURE (no clock read; they read repo files and write only their own build/selftest output). cloudedheldkinds: stale `Leave` mutant replaced, 70 killed.
- Suite results: `C:/ts3wt/_selftest-logs/join2-finish/res.txt` (its rc=1 for cloudedheldkinds --mutate is from before the mutant fix).

- Found by the suites after the merge: `os_visitor` and `service_order` (ts3agent) had no row in gameplay-preconditions.csv; `scanshare/run.ts` was missing in LOCAL_ONLY. Both added. queue-wiring and `selftest-all.ts --self-check` run again after this: see wiring.log and all2.log in the same log folder.

## Left
1. Fast-forward merge/clouding-join2-0101.
2. Game run.
