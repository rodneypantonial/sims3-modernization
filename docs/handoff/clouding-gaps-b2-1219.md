# Handoff: clouding gap tests B2 (2026-12-19)

Branch `test/clouding-gaps-b2-1219`. Queue `tools/harness/queues/clouding-gap-b2-1219.json`, 6 jobs, dry-run exit 2 = 2 not-checkable WARNs (native selftest lines of gapb2-recordskip, same as the 1205 job), `reach: 0 error(s)`. Nothing run in game.

Test package: `node tools/setup/build-fixes.ts --on kCloudedGenericProducers,kCloudedGenericDecay,kCloudedGenericProcesses,kCloudedRecordSkip,kCloudedHomesAtLoad --name gapb2-1219 --tag gapb2-1219`, copied to `game-copy/ts3fixes.package.gapb2-1219`, `builds.ts add` (lineage `clouding-gaps-b2-1219`). asi/ini/agent stay rc1219d. Rebuild + re-add if ts3fixes source changes.

| Switch | Job | Repro | Proving line | Unverified |
|---|---|---|---|---|
| HomesKeepOccupied | gapb2-homeskeep | clouded-desim-return-homeskeep-sv | `desimreturn: state on=1 keep=1` x2 | - |
| GenericProducers | gapb2-generic-producers | clouded-catchup-generic-producers-sv (sunflower, junkpile, tiberium; soft place steps) | `clouded-catchup: lot=.. mechanisms=(..,)?<callback>:[1-9]` | catalog item exists (SP/Store), takes the hand-armed alarm, carry keeps it |
| GenericDecay | gapb2-generic-decay | ...-decay-sv (terrariumdirt, chocolatespoil) | same | same |
| GenericProcesses | gapb2-generic-processes | ...-processes-sv (dishwasher, clothesline) | same | callback may throw on an object without state (shows as `threw`) |
| RecordSkip | gapb2-recordskip | clouded-recskip-sv | `recskip: census ... equal=3 differs=0` x4, `recskip: pick ... skips=[1-9]`, `index-written rows=[1-9]` | none new |
| HomesAtLoad | gapb2-homesatload | homes-at-load-sv | `settings on kCloudedHomesAtLoad` + `born-deferred-unknown-hh n=..` | WEAK: no own log line on SV (no travel arrival); the effect (smaller n than OFF, about 61) is not asserted. Real proof = travel worlds (homes-at-load-china/france/su, `homes-at-load arrival why=`), needs those worlds |

Test op: `catchupplace:<item>` (CloudedCatchUpCoop.cs `CpPlace`), reached only by a harness reflect_call, refuses a household lot, prints `clouded-catchup: place item=.. created=.. placed=.. armed=.. alarms=..`.
