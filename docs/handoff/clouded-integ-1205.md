# Handoff: clouded integration branch (2026-12-05)

Branch `gaps/clouded-integ-1205` (worktree `.claude/worktrees/clouded-integ-1205`, game-copy junction made), base
`gaps/e-classifier-1205` (c19749078). Goal: all clouded-load branches in one build and one collect-all queue. Not merged to
master. Merges 1-9 and integration steps 10-17 done (see below); next agent continues at step 8 (Reconcile) of "Next".

## Merged so far (each merge commit compiles: `node tools/setup/build-fixes.ts` rc 0; native built from merge 6 on)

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
6. `gaps/holders-epB-1205` (a177e7f19): PIN list = union of the EP-A and EP-B moves to RP; BuffetTable.OnLoadFixup runs once
   (inside `CbReplayEpB`), HorseJump link kept; `kApiVersion` 16 (ApartmentUnit); live scan keeps HbLive and adds the
   apartment-unit UdLive lift; docs/370 §48 kept (no clash).
7. `gaps/holders-veh-1205` (e15d1db97): Vehicle/BikeRack/Crib leave PIN for veh's RP (lifted only with `kCloudedOwnables`);
   hook cache ctx gains the ownables bit; replay order HorseJump, `CbReplayEpB`, `CbOwnablesReplay`; docs/370 §50 kept;
   holders matrix csv/md taken from veh (regenerate in step 10).
8. `gaps/reader-proxy-1205` (cf9175601): adapted to §55: window shifts 9/16, record in bits 6-22, native `CL_PROXY_REC` dropped,
   managed `kFlagProxy` aliases `CloudedCore.kFlagProxy`, duplicate `kFlagKeeps` removed; §55 selftests cover the proxy masks
   (native mark keeps all proxy bits, managed kPx* == `kFlagProxyKinds`, EncodeWindow inside WStart/WEnd).
   `ClassifyHooks(…, aptUnit, community)` takes both 6th arguments; `kApiVersion` 18. This branch already carried all of
   `gaps/rh-roleskip-1205` (community-only role givers AND the per-object keep, `kCloudedKeepObjects` + native
   `[Clouded] KeepObjects`, default off); its docs/370 §46 clashed with lever 3b §46 and is now **§56** (headings and its
   refs in code, queues, repros, handoffs, PLAN, docs/68). Decide whether the keep stays (step 6 said not to take it).
   Fixed on the way: `clouded-world-scan.ts` used an undefined `extraPins` in the hook path since step 2.
9. `gaps/savesafe-1205` (b719f7bfb): never prune manifests (this line had no `ClPrune`; `CL_KEEP` removed). The reason ids
   `kSelectedNear`..`kPendingRoutes` (20-23) are from the re-cloud line, not savesafe, so `kUntaggedVenue` stays 20 and
   `kReasonCount` 21 here; renumber to 24/25 when re-cloud merges. §53 placed between §52 and §55; `sCbFreezeChecks` gate kept.

10. `gaps/elapsed-catchup-1205` (45a1ffb20): catch-up §54 kept (no clash), placed between §53 and §55; ledger V07..V11 no clash;
    `kCloudedCatchUp` off.
11. `gaps/create-detector-1205` (6358ab6ca, fix 3d9d73c22): `kApiVersion` 19 (both bumped); its `ClPrune` dropped (§53 S2), its
    `ClLedger` on `ClFileLine` + `ClSeenLine` taken; CbStep keeps freeze gate / RhTick / UdTick / sCbSaving and adds sCdOwn + CdStep;
    §49 placed between §48 and §50; its V-660-27, I-660-37/38 -> V-660-31, I-660-42/43. 3d9d73c22: census test brace lost in the merge.
12. `gaps/skip-nocreate-1205` (c168f3fc2): no reader-proxy bits used in its code (nothing to shift); §51 kept (between §50 and §52),
    its record-skip §52 -> **§57**, its §46 (keep) refs -> §56; ids V-660-25..34 -> 32..41, I-660-36..41 -> 44..49; `kCloudedRecordSkip`
    and `[Clouded] RecordSkip` off.
13. `gaps/holders-matrix-1205`, `gaps/scan-decode-1205`: already ancestors of this branch (merged earlier), nothing to merge.
14. 5af29ac67, d713223a5: cherry-picks (-x) of 5d6c7a4c3, 35711136b (rewind-smoke flakes, `bugfix/rewind-smoke-flake-1205`).
15. c333661a2: born-line part of e34add8a0 by hand (first-try page-in lag settles uncounted, `SettleWait` cap 60); its §43 -> **§58**,
    I-666-7 -> I-660-50; no re-cloud / desim parts.
16. 3859e5612: cherry-pick (-x) of 176524c81 (gaps/e-classifier: this save's manifest takes stair-only lots back, Sims out of the
    lot count); its §57 -> **§59**. 7b813a052 not taken.

Steps 10-16: after each commit `build-fixes` rc 0, native `build.cmd <scratch>` rc 0 with `clouded: PASS`, cloudedcensus (48/48
mutants), unloaddesim, cloudedhouseboats, cloudedworldtypes PASS. ts3agent (PatchHandlers names gained cloudedcreatedetect) not rebuilt.
Not merged (by instruction): `gaps/savesafe-a-1205`, `gaps/rh-live-1205`, `gaps/f2-recloud-desim-1205`.

Merges 6-9: after each commit `build-fixes` rc 0, native `build.cmd <scratch>` rc 0 with `clouded: PASS`, cloudedcensus
PASS (all mutants killed), unloaddesim, cloudedhouseboats, cloudedworldtypes PASS, world-scan self-check ok.

`agent-merge.cjs finish` does not apply (it needs the branch merged into master); run it per branch after the master merge.

## Next (in order)

6. **Done** (merges 10-16 above). Was: merge (epB, veh, reader-proxy, savesafe done above) `gaps/elapsed-catchup-1205`, `gaps/create-detector-1205`, `gaps/skip-nocreate-1205`, `gaps/holders-matrix-1205`,
   `gaps/scan-decode-1205`. Cherry-pick (not merge: that branch is 77 behind) 5d6c7a4c3 and 35711136b from
   `bugfix/rewind-smoke-flake-1205`, and only the born-line part of e34add8a0 (`gaps/f2-recloud-desim-1205`). From
   `gaps/rh-roleskip-1205`: nothing left to take (reader-proxy brought all of it, keep included; see merge 8).
   Helpers used (scratchpad, recreate if gone): a per-hunk resolver (ours/theirs/both/custom text), a repros.json union
   (ours order, theirs-only ids inserted before the `sweep-*` block), a builds.json dedupe by name, a ledger hunk resolver
   that renumbers clashing theirs ids and applies the map to theirs-side text.
7. **Skip-list row flag layout: done** (commit "♻️ clouded: second row word ext, one flag layout (docs/370 §55)", the commit
   that changed this line: `git log -1 --format=%h -- docs/handoff/clouded-integ-1205.md`). Layout, docs/370 §55:
   - flags word: 0-3 native (FOREIGN 1, VACANT 2, REFILL 4, WBDATA 8; `CL_NATIVE_ONLY` unchanged), 4 KEEPS, 5 PROXY, 6-22 proxy
     record (reserved masks `CL_PROXY_KINDS` 6-8, `CL_PROXY_WSTART` 9-15, `CL_PROXY_WEND` 16-22), 23 spare, 24-31 venue type
     (`CL_VTYPE` / `kFlagVenueMask` 0xFF000000, `kFlagVenueShift` 24).
   - ext word (`ClLot.ext`, 6th column, header `born-skip 2`, `born-skip 1` / 5 columns read ext = 0): 0-3 houseboat unit
     (`kMaxUnits` 15, a 16th port stays loaded), 4-31 lever 3c as built (`kRowCwt` 0x10, `kRowPick` 0x20, `kRowNotEmpty` 0x40,
     `kRowCeSpawner` 0x80, cost 8-31).
   - `CloudedNative.MarkExt(lo, hi, ext)`; `Expect(lo, hi, 5)` / `ListRow(lo, hi, 5)` return ext (selector 4 stays the defer
     bits). `CloudedCore.kApiVersion` 15 (CloudedCensusTest checks 15).
   - At the reader-proxy merge: its `kStartShift 10` / `kEndShift 17` -> 9 / 16 and `CL_PROXY_REC` (bits 6-31) -> bits 6-22,
     `CL_KEEPS` / `CL_PROXY` already defined here (drop its own definitions).
   Checks: native build.cmd rc 0 with selftest `clouded: PASS`; build-fixes rc 0; cloudedcensus, cloudedhouseboats,
   cloudedworldtypes selftests pass.
8. Reconcile: (`kApiVersion` 15 and its CloudedCensusTest check agree since step 7)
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
