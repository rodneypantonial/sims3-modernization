# Handoff: clouded integration branch (2026-12-05)

Branch `gaps/clouded-integ-1205` (worktree `.claude/worktrees/clouded-integ-1205`, game-copy junction made), base
`gaps/e-classifier-1205` (c19749078). Goal: all clouded-load branches in one build and one collect-all queue. Not merged to
master. Stopped at the agent context limit after 5 of 15 merge steps.

## Merged so far (each merge commit compiles: `node tools/setup/build-fixes.ts` rc 0; native NOT built yet)

1. `gaps/f-desim-stub-1205` (bc8d42a55)
2. `gaps/lever1-venues-1205` (559a67848): world scan joins the hook classifier (gap E) and the venue columns; `CbVenueReplay`
   supersedes the old untagged recount; ledger rows I-660-V01..V06 kept.
3. `gaps/lever2-houseboat-1205` (92da36b5b): mark = `Decide(f, vacantOn, VnOn())` then `HbMember`; live scan = HbLive for a unit
   member, else UdLive; `HbMember` now passes `VnOn()`.
4. `gaps/lever3-worldtypes-1205` (178000b4b): its docs/51 ids clashed with gape3/desim ids and were renumbered
   (V-660-22..25 -> V-660-27..30, I-660-29..33 -> I-660-37..41) in docs/51, its docs/370 §45-§47 text, handoffs and PLAN.
5. `gaps/holders-epA-1205` (14077eada): BuffetTable/HorseJump moved from PIN to RP next to gape3's Potion/SculptingStation/
   SlidingBookcase; CbFinish runs `CbVenueRecount(lot, k.Flags)` (untagged) then `CbVenueReplay`; tomb B2 step after
   `CbReadKeyed`; CheckLiveMap keeps CbLotHook 2.

`agent-merge.cjs finish` does not apply (it needs the branch merged into master); run it per branch after the master merge.

## Next (in order)

6. Merge `gaps/holders-epB-1205`, `gaps/holders-veh-1205`, `gaps/reader-proxy-1205`, `gaps/savesafe-1205`,
   `gaps/elapsed-catchup-1205`, `gaps/create-detector-1205`, `gaps/skip-nocreate-1205`, `gaps/holders-matrix-1205`,
   `gaps/scan-decode-1205`. Cherry-pick (not merge: that branch is 77 behind) 5d6c7a4c3 and 35711136b from
   `bugfix/rewind-smoke-flake-1205`, and only the born-line part of e34add8a0 (`gaps/f2-recloud-desim-1205`). From
   `gaps/rh-roleskip-1205` take only the role-giver community-only rule if no other branch has it (not its keep).
   Helpers used (scratchpad, recreate if gone): a per-hunk resolver (ours/theirs/both/custom text), a repros.json union
   (ours order, theirs-only ids inserted before the `sweep-*` block), a builds.json dedupe by name, a ledger hunk resolver
   that renumbers clashing theirs ids and applies the map to theirs-side text.
7. **Skip-list row flag layout (must fix before the native build).** Today's bits overlap:
   - native/common: FOREIGN 1, VACANT 2, REFILL 4, WBDATA 8; `CL_NATIVE_ONLY` = FOREIGN|REFILL, every other bit stored as given
     (lever 3 change, kept).
   - lever 2 `CL_UNIT` 0x00FF0000 (unit number) and epA `CL_VTYPE` / `kFlagVenueMask` 0xFF0000 (stored venue type): same bits.
   - lever 3c `CloudedWorldTypesCore.kRowCwt` 0x10, `kRowPick` 0x20, `kRowNotEmpty` 0x40, `kRowCeSpawner` 0x80, cost bits 8..31.
   - reader-proxy / skip-nocreate: `CL_KEEPS` 16, `CL_PROXY` 32, proxy record bits 6..31 (kinds 64/128/256 + 7-bit window
     start/end).
   Needed: about 67 bits, one 32-bit word cannot hold them. Proposal: add a second row word `ext` (ClLot field, a 6th column in
   the skip-list text file, an older 5-column file reads ext = 0, header `born-skip 2`, `Expect(lo, hi, 4)` returns it, a
   `CloudedNative.MarkExt(lo, hi, ext)` export or a Mark overload). Flags word: 0-3 native, 4 KEEPS, 5 PROXY, 6-22 proxy
   record, 24-31 venue type. Ext word: lever 3c as built (bits 4-31) with the houseboat unit in a new third field, or move
   the unit to ext bits 0-3 with a cap of 15 units per world (IP needs 12; a unit past the cap stays loaded). Add the
   non-overlap selftest in `native/ts3native/clouded-test.h` and a managed check (all masks pairwise disjoint).
   Current code still sets `CL_UNIT` and `venueType << kFlagVenueShift` into the same bits: a port lot with a stored venue
   type gets a wrong unit. Do not build or test before this is fixed.
8. Reconcile: CloudedCore `kApiVersion` is 14 now, `tools/selftest/cloudedcensus/CloudedCensusTest.cs` still checks 12;
   docs/370 has two `## 47.` (lever 3c and EP-A holders) and more duplicates to come up to §54: renumber into one order and fix
   references (docs, code comments, queues, PLAN, index); docs/51 letter ids (`I-660-L2a/b`, `I-660-V01..V06`, `I-660-A03`
   and whatever epB/proxy add) to plain numbers; 13 `U+FFFD` characters in `mods/ts3fixes/src/*.cs` comments should be `§`;
   regenerate `docs/data/clouded-world-scan-1205.csv`; swap-stack table recompute, and fix the savesafe save-hook row (it
   yields on a normal save); docs/68 hook list, proven-fixes and switch lists; builds.json one row per build.
9. Build `native.clouded-integ-1205` + `ts3fixes.clouded-integ-1205` with `--on kCloudedBorn,kCloudedVacant,kCloudedVenues,
   kCloudedHouseboats,kCloudedWorldTypes,kCloudedDesimStub,kCloudedOwnables,kCloudedReaderProxy,kCloudedRabbitHoleHold,
   kCloudedCatchUp,kCloudedCreateDetect` (RecordSkip off), read back, register, `builds.ts check`.
10. Native selftest only when `node tools/harness/track.ts status` shows no job (poll, max 30 min); `node tools/selftest-all.ts`
    0 FAIL; `tools/clouded-holders-matrix.ts` with every lever flag (per-world born count, holder families with lots held).
11. Queue `tools/harness/queues/clouded-integ-1205.json`: collect-all, one job per world (SV, BP, IP, Moonlight Falls,
    Twinbrook, Appaloosa Plains, Starlight Shores, Sims U, Oasis Landing via `travel_future`): new game, mark, fill, round
    trip, save mid-fill + reload; reuse the soft steps of the gape3 / lever / epA / epB / proxy repros; dry-run + chain.ts
    preflight; not armed.
