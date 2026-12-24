# Handoff: dead script references after a page-in retry (2026-12-24)

Branch `bugfix/lot-retry-refs-1224` from `bugfix/short-lot-repair-1224` @6058cd6243. No code yet. Nothing built, run, queued or pushed.
Design: `game-copy/short-lot-recovery-design-1224.md` ("Post-load check", "Sibling references").

## Step 1 answers
- **RcDangling** (`CloudedRecloud.cs` RcDangling, called from RcFinish): reports GameObjects reachable from the lot's objects within 6 hops with `HasBeenDestroyed` or `Proxy == null`. So it should count a live object's or a new object's reference to a dead copy as `Dangling=` in the `recloud in` line [verified code; not seen in a run]. It is a report only: it repairs nothing, misses references held outside lot objects, and does not stop the lot counting as in.
- **Is the first load's copy of A usable?** Yes for the known short cause (bind refused for a held handle) [inferred from the chain below]:
  - The only caller of `DisposeLoadedObject` found (host vtable slot +0xF4 = `0xD74490`) is `0x950418`, in the script component's stream reader: at deserialise time, when `0x94EDF0` answers false [verified, capstone on `game-copy/bin/TS3W.exe`; searched `mov reg,[reg+0xF4]` and `call [reg+0xF4]` in 0x93-0x96, 0xC6-0xC8, 0xD7-0xD9 only]. Not from the drain, not from the loader tail's destroy.
  - In the drain `0x94EF80` a refused bind only sets the destroy bit (`0x94F0CB`); BindLoadedObject is not reached [verified]. So A1 is never bound and never disposed: a plain unbound object, post-loaded once.
  - `SgHalve` (test op) destroys BOUND objects, so its A1 is destroyed. That test cannot prove the A1 half.
- **Released v0.3.6:** no. `BesideSkip`, `SgHold`, `kRcShort`, save-guard are absent from its mods/ and native/, and `kCloudedRecloud` = false in its `Instantiator.cs` [verified by git grep on the tag; release build `--on` flags not checked].

## Fix to build (simpler than the design; managed only, no native change)
Key fact: at the first load B was bound, so B1 in that reader IS the live script, and A1 and B1 already point at each other [verified by the single reader]. Keep the whole first-load table and give it back to the retry:
1. Capture: in `RsLsmHook.EndHook` (`CloudedReadSlice.cs`), before `EndOrig`, clone `mObjectGroupReader.mObjectTables` (Dispose clears the arrays) into a one-slot "last" for the lot being loaded.
2. After `SgLoaded`: verdict short (`kRcShort`) = move to `sRrKept[lot]`; else drop. Drop also on row end, give-up and world quit. Log the count (leak rule).
3. Retry: in `RsReaderHook.ReadObjectsHook`, if the lot has a kept table and `mObjectCount` matches: copy entries in, set their offsets to -1, skip `ReadObjectsOrig`.
   - Never seed `TaskStateCollection` or what only it reaches: `BeginLoadObjects` takes it by `GetObjectByType` and `EndLoadObjects` disposed the first one. Simplest: leave every `TaskStateCollection` entry unseeded and read it with `LoadObject(i, Create)`. CHECK: its SavedTaskContext refs resolve to seeded objects, which is right.
4. Retry's `EndHook`: do NOT run `ExecutePostLoads` (every seeded entry ran it already). Dispose sTaskStates and the reader as EA does, without calling `EndOrig`'s post-load pass.
Consequences: no second copies exist, so no second effect, sound or Inventory entry and no cleanup step; B's post-load cannot run twice. A1's own effects ran while A was missing and may be lost (cosmetic) [inferred].
Lot id for the hooks: set a static in the wrappers `CloudedIc.PageIn` / `PageInSlice` (`CloudedBorn.cs:110`, `:158`), clear when rc <= 0.

## Not usable = fail the repair
Any of: no kept table (session lost it), count mismatch, seeding throws, A entry null (disposed), A entry `Proxy == null && HasBeenDestroyed` after a bound destroy (CHECK what HasBeenDestroyed says on a never-bound object; docs/51 ~9814 says true, so do not use it alone). Then add the lot to the never-retry set (`sSgNoScript` path via `SgHold`): refused once, then safety copy. Do not edit `CloudedSaveGuard.cs` / `CloudedSaveBarrier.cs` (another agent): `SgHold` lives in the guard, so coordinate the one-line hook.

## Left to do
- Check first: `ApplyReadSlice` runs under `ShortcutOn("cloudedborn")` (`Fixes.cs:669`), and `CslHooks.EndLoadHook` patches the same `EndLoadObjects` (order of the two patches).
- Code 1-4, switch (ON for Steam; name proposal `kCloudedRetryRefs`), selftests from the brief, compile, `saveguard-half:<lot>` queue (not armed; it exercises the B half and doubles only, see SgHalve above), PLAN / ledger / docs/51, build registration, selftest-all, gate-check.
- Interim safety (brief step 4) not built: today's retry is unchanged.
- Likely merge conflicts: `CloudedReadSlice.cs`, `CloudedBorn.cs`, `CloudedSaveGuard.cs`.
