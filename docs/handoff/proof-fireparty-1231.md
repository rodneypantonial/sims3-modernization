# proof-fireparty-1231: clouding on-proof for party and meteor

Queue `tools/harness/queues/proof-fireparty-1231-ea.json` (WRITTEN, NOT RUN, about 35 min, estimate). Package `ts3fixes.package.fireparty1231-ea169` (sha256 12a60adb13eb..., copied to game-copy; native and agent pins stay clfinal1231d).

| Switch | Trigger | Proof |
|---|---|---|
| kCloudedNpcParty | loaded NPC homes re-clouded, then EA's bonfire party | `npc party home ... paged=1` (CloudedSpawnerSweep.cs, SwPartyPage) + `party-state ok ... born-homes 0` (new test-only check); paged=0 or born home = FAIL, no party or unborn host = HOLLOW |
| kCloudedMeteorSkip | existing repro `clouded-spawner-ol` (meteor op) | `meteor draw loaded-only lot=0x...` (CloudedSpawnerSweep.cs, MeteorHook) + roundtrip differs 0. Rocks stay; not checked |

## kCloudedCatchUpFireDamp: open, no job built
- A born lot cannot start a fire: docs/370 §54.7 ("Starts need a Sim or a meteor"), and the random meteor draws loaded lots only (CloudedSpawnerSweep.cs MeteorHook).
- Re-cloud refuses a burning lot (CloudedRecloud.cs:1130).
- Possible player route, inferred and unverified: save while an NPC lot burns, load that save so it is marked, load it again so it is born. `LotFacts` (CloudedCore.cs:43) has no fire fact; whether a Fire object pins the lot was not checked. A job needs that save/load flow; `start_fire` on an already out lot would be a fake.

## Unverified
- Build refs came from game-copy/assemblies; edition match with EA 1.69 not confirmed (the build's ref check reported 0 missing).
- Party: EA picks the host at random, so HOLLOW is possible. Guests are not checked. A party that pages in through another path than SwPartyPage reads HOLLOW.
- Audit fix 12-31: party sends 10 recloud-npc pairs (poll ends on out or refusal, maxS 60, ignored on failure), waits 5 s, checks the paged=1 line last; meteor checks a lot is out while paused and reads missing cause-effect data as HOLLOW (extra log_match step). The party-start hollow text also covers a thrown exception; read the step answer on HOLLOW.
- Meteor: `clouded-spawner-ol` FAILs its meteor step if EA takes the household branch (no draw).
- No game run, gate, selftest-all or push.
