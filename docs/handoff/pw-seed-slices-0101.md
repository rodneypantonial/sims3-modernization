# Page writer: seed in slices (bugfix/pw-seed-slices-0101, WIP)

State: WIP. Compiles (EA 1.69 and Steam 1.67 reference sets, build-fixes.ts). No suite run.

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

## Destroyed after its name (added, compiled, untested)
A token record of a destroyed object could reach the page. Now RwsSeed.Steps hands every named object to `gone` in the last
part; a destroyed one gets token kind kTokGone (9, reads as null, not counted unresolved) and leaves the by-ref map.
(d) moved on or off the lot: not the seed's rule; RcOwnRecheck (same call as the swap) refuses when the lot's object list or
page set differs from the one read (from code reading, not tested).
Not covered: an object destroyed after the seed, during the sliced record write (same as before this branch).

## To do, in order
1. tools/selftest/recloudwriteslice: GameTest.cs fake is now `RcSeedSteps` and has `SlicedSeed()`, which is not yet called in
   Main (call it next to ShadowSeed()). Line 71 expects Calls "tkp 7,seed": the new `pw-own seed` DiagLine may add one.
   run.ts gameMutants `'RcSeed(Kinds, new long[3]);'` is stale (re-anchor on `more = seeding.MoveNext();`), and check
   `'TkpSeedLot(Lot);'` / `'else TkpSeedLot(Lot);'` still match (source is now `if (!Shadow) TkpSeedLot(Lot);`).
   Add mutants: drop myObj save, drop `if (more) return PwRecordWrite.kSeedMore;`.
2. New cases for RwsSeed.Steps (signature now before, world, name, gone, rest, us, budget): create, destroy, create and
   destroy, household added, compared with budget long.MaxValue; mutants: drop the second world() read, drop
   `!seen.ContainsKey`, drop `cut = true`, drop the gone() loop. PwRecordWrite.SeedOn cases.
3. (d): a mutant on RcOwnRecheck exists in pagewriter/adapter.ts (anchors not run).
4. Suites with mutants: recloudwriteslice, pagewriter, recloud.
5. Log line `pw-own seed` has slices, longest, total in ms, no separate final part: add final= and use us.
   Last part cost: one GetObjects call, one dictionary lookup per object, naming of new ones, HasBeenDestroyed per named
   object, then every household, description and static.

## Still one call
- `GetObjects<GameObject>()` (twice), the last part (households, descriptions, statics adds, the recheck walk).
- RcStaticsSteps tail (PlantDefinition dictionary). Whether the last part is under 50 ms is not measured.
- Open: CloudedPwAdapterCore.cs Open(), not touched.
- Detach: CloudedPwAdapter.cs about 170-184, not touched.

## Not done, possible later
Naming only what the lot reaches (lazy tokens at record write) would drop the world walk, but needs new marshaling and
check code in the writer.
