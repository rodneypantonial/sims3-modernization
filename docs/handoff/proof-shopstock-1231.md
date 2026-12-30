# Proof job: kCloudedShopStock + kCloudedSmallReplays (EA 1.69)

Branch test/proof-shopstock-1231 from 890fafe4. Nothing run in game.

- Repro `clouded-shopstock-proof-sv` (tools/harness/repros.json), queue `tools/harness/queues/proof-shopstock-1231-ea.json`.
- Stock: ObjectPedestal.OnCreation calls RequestNewProduct outside build mode [verified, EA 1.69 IL], so `place_objects` pedestals stock themselves. Keys are EP11 / EP03 / EP05 OBJD.
- Trigger: forced `recloud:0x6C11001AFEEEF710`, then `recloud-in` (not the in-play distance trigger).

## Switch effects
- ShopStock: stock is left out of the born census only (CloudedSpawnerSweep.cs:125, CloudedBorn.cs:988). Without it a born page-in can report a stocked lot as differing. Re-cloud census keeps stock (CloudedFingerprint.cs:35), so this job proves the line and unchanged objects, NOT the born-census exclusion.
- SmallReplays: page-in runs the tank PostLoadFixup, clothing pedestal OnLoadFixup and bird ResetFromFlying (CloudedReplay.cs:334); without it those classes keep the lot loaded (CloudedCore.cs:185).

## Open
1. Build the fixes package from this branch, register `fixes.proof-shopstock-1231`, store as game-copy/ts3fixes.package.proof-shopstock-1231-ea169. Queue pins it; not built.
2. asi and agent pins are clfinal1231d-ea169 (newest registered in this tree); check they suit the package. Queue dry run fails only on the missing fixes package. test-audit (before the pin swap) exit 2: unregistered pins only; rerun after registering. No selftests run. Dry run created the game-copy junction here: remove the worktree only with cleanup.ts.
3. Lot 0x6C11001AFEEEF710 must exist, take 6 objects and accept re-cloud.
4. Comparison is object count/classes/lost (counts-diff). Tank contents, outfits and bird pose are not read. A pedestal rotating its stock (EA alarm) could read as FAIL.
5. Born path for ShopStock needs a world lot with stock in the file; not searched.
