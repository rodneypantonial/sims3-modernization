# join2 fixes, 2027-01-01 (branch `merge/clouding-join2-fixes-0101`, from 40b970d5d2)

Not run in game.

## Done
- db933f8995: every edit of the red-suite triage. The late `selftest-lock.ts` failure was missing SCANS entries (5 files); the `selftest-all.ts` one was not: `cloudedmodevents/run.ts` was missing in LOCAL_ONLY.
- 673395c2d9: `OsOfficerStays` holds on a household caller and while `police` is in kCloudedOtherSimsHeldKinds.
- 0873956084: merge of feature/npc-trip-resume-0101 (25429e5ae5). No conflict. The two sides changed different source files; only docs/index.md, householdexempt/sites.json and recloudtrigger/run.ts were changed by both, and no line was doubled or lost.
- After the merge: the two new holds now stop only the acts that end the police call (both burglar settles), not the cancel of a stuck fight. Reason, from the 1.67 IL: `PoliceSituation.FightBurglar` has a failure callback and no timer, `WaitToBeFought.DoLotCheck` and the burglar's Leave do nothing while `IsBurglarBeingFought` is true. So a fight whose interaction never ends has no end of EA's own, and it would keep the lot loaded. The cancel does not end the call: EA goes on with it.
- The officer's own household and in-sight tests still stop the cancel, as before.
- ts3fixes and ts3agent compile for 167 and 169; ts3fixes has 0 unresolved refs.

## Left
1. Fast-forward merge/clouding-join2-0101.
2. Game run.
