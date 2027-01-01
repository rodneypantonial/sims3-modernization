# Page writer: seed in slices (bugfix/pw-seed-slices-0101, WIP)

State: WIP. Not compiled, no suite run, no test or mutant added.

## What the seed is for
It names every object outside the paged lot (world GameObjects, households, Sim descriptions, statics) in the writer's
visited table, so a reference from a lot object is written as a token. An outside object with no name would be written
into the page as a copy (inferred from the writer's shape, not tested).

## Invariant
When the seed ends, every object in the world in that call has been handed to name(), as by a one-call seed.
Kept by `RwsSeed.Steps` (RecloudWriteSliceCore.cs): if any slice ended inside the object walk, the last part, with no
yield, reads the world again and names what is new, then names households, descriptions and statics there.
- Created between slices: named by the last part.
- Destroyed before its slice: skipped. Destroyed after: one extra token nothing refers to.
- Changed: a token is keyed by identity and ids, no recheck (inferred; a Sim that swaps its SimDescription mid-seed keeps
  the old id, resolved by the by-reference map).
- Statics changed between slices: the existing NamedStatics compare refuses the page.
- No restart exists (restarts=0). Any throw refuses and EA's writer takes the lot.

## Changed
CloudedRecloud.cs (RcSeed drives RcSeedSteps with no budget; new RcSeedStatics), RecloudWriteSliceCore.cs (RwsSeed),
CloudedPwRecords.cs (kSeedMore, SeedOn, PwRec.Open answers "more"), CloudedPwAdapterCore.cs (Seed answers More),
CloudedPwRecGame.cs (one part per call, shadow maps kept between parts, log `pw-own seed ... slices= longest= total=`).
No switch, icall or CL_IC_VERSION change. EA path: same order, no yield.

## To do, in order
1. Compile ts3fixes for EA 1.69 and Steam 1.67. The `name` delegate body in RcSeedSteps is over-indented (cosmetic).
2. tools/selftest/recloudwriteslice: GameTest.cs fakes `RcSeed`; it needs `RcSeedSteps`. run.ts gameMutants
   `'RcSeed(Kinds, new long[3]);'` is now a stale anchor; `'TkpSeedLot(Lot);'` and `'else TkpSeedLot(Lot);'` moved.
3. New cases for RwsSeed.Steps: create, destroy, change between slices, compared with budget long.MaxValue; mutants:
   drop the second world() read, drop `!seen.ContainsKey`, drop `cut = true`. Add PwRecordWrite.SeedOn cases.
4. Run suites pagewriter and recloudwriteslice with --mutate.

## Still one call
- `GetObjects<GameObject>()` (twice), the last part (households, descriptions, statics adds, the recheck walk).
- RcStaticsSteps tail (PlantDefinition dictionary). Whether the last part is under 50 ms is not measured.
- Open: CloudedPwAdapterCore.cs Open(), not touched.
- Detach: CloudedPwAdapter.cs about 170-184, not touched.

## Not done, possible later
Naming only what the lot reaches (lazy tokens at record write) would drop the world walk, but needs new marshaling and
check code in the writer.
