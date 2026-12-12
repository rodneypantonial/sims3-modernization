# Save writes a lot empty while it is only our page (2026-12-12)

Status: cause read in the source and in the log of one run; fix NOT built. This branch (`bugfix/save-paged-empty-1212`, from `merge/integration-1212d` a51a05941) holds this handoff and the harness rule only.

## Sequence (job sv-core-saveload, ts3native 0.36.348-int1212c, 2026-12-12 22:45-23:00 PHT; ts3native.log line numbers)

1. Vacant home 0x6C11001CBF267060 (82 objects) is in the drop step of a sliced re-cloud when the player saves.
2. Pass 1 of the barrier: `SbPass` calls `RcSliceFlushAny`, which finishes the drop (4424 `flushed-by=save`). The lot now exists only as our page.
3. `RecloudSavePageIn` calls `CbPageIn`, which refuses: `RecloudCore.kFlushSettleUs` = 1 s after a flush (wait added in 69b170f33, 2026-12-07). Lines 4432 `pagein-after-flush ... why=save deferred`, 4434 `recloud save page-in ... objects=0 ... rc-fail`.
4. Pass 2, still inside that second: refused again (4450). `RecloudSavePageIn` returns `n - sRcLots.Count` = 0, so `SbPass` reports no work and the barrier counts as settled (4522 `save-barrier: passes=2 ms=328.9 ... r=0`).
5. `CslSaveRefuse` asks only `CslDeferCount()` (save-load deferred lots, `CL_SLDEF`). A `CL_PAGED` lot is not in that count, so EA writes the file.
6. Native `ClManifestWrite` only logs it (4511 `clouded: save kept paged lot=0x6C11001CBF267060 gen=1 (page-in before save did not run)`). The triage found the lot empty in the `.nhd`.

The reload in the same job filled the lot from our page (5611, `census=equal`, 82 of 82). So the objects are lost when the page is missing or our mod is off, which a save must never depend on.

## Proof

Local only, git-ignored, never commit: `game-copy/evidence-save-empty-lot-1212/` (save, logs, and in `page-f87501f63f20c7d0/` the page, its `.hdr` and the born manifest, sha256 equal to the originals). The page header names the lot, gen 1, 82 objects, census fe044d97, the same census as the log. `cleanup.ts` does not delete in that folder.

## Fix idea (not built, not proven)

- `CslPageInDeferred`: the retry loop (50 ms steps, `kSaveRetryMs` 10 s) also covers lots with a `CL_PAGED` row, except carried lots. It returns early when `CslDeferCount()` is 0, so that check has to change too.
- `CslSaveRefuse`: count those lots too; a normal save is refused (11, EA keeps the old file) while one is out.
- `SbPass`: not settled while such a lot is out.
- `EndLoadHook`: no `DeferLoadNow` when a hold already exists.
- Last guard in the wrapped write delegate of `SbRunOnce`: for each paged lot compare `CloudedIc.LotCount` with the page census; lower = refuse.
- A travel save cannot be refused and has no retry today: it must write the lot from its page.
- Check `CL_SAME` lots: `ClSaveRow` turns them into plain born rows at the manifest write, so they log no line; decide whether they belong to this rule.
- docs/370 (the "keeps its page" and §86 "objects beside" parts) still describes saving a lot as its page as accepted. That conflicts with this rule; update it with the fix.

Class: any refused page-in of a paged lot, not only the 1 s wait: a throw (`RcSavePageInLot` only logs it), native -7, and the native-event deferral (`NevDeferPageIn`).

## Harness rule (on this branch)

There was no global list of forbidden lines, only `logForbid` per job. New: `NEVER_LOG` in `tools/harness/queue.ts`, checked at the end of every job next to `logForbid`; `clouded: save kept paged` fails the job. The self-check covers a hit, neighbour lines, an empty log, that `clouded.cpp` still logs the text, and that the job end calls the rule. Jobs that save with "objects beside" (§86) will now fail too; that is intended until the fix decides otherwise.

## Published builds (real assets downloaded and read, 2026-12-12)

| Build | Read from the files | Result |
|---|---|---|
| v0.3.4 Steam and EA 1.69 | package `kCloudedBorn=False`, `kCloudedRecloud=False`, every other `kClouded*` False; ini `[Clouded] Born=0`; code present, `pagein-after-flush` text not in the DLL | not affected as shipped |
| v0.3.0 to v0.3.3, Steam and EA | no clouding tunable, DLL code or ini section | not affected |
| 12 experimental builds, v0.3.2-exp.20261121 to v0.3.3-exp.20261203 | same | not affected |
| draft handover kits of 2026-11-20 | same | not affected |
| EA 1.69 1208z test asi + ini (private dev repo, 2026-12-11) | ini `Born=1`; no package in the release | not a player build; package switches not checkable from it. The local Steam 1208z package has Born and Recloud True and the wait |
| v0.3.5 candidate | no tag, release, branch or registered build found | not checkable |

Public `main` (565f378b1) has the clouding switches off in source. Not checked: v0.2.12 and older and the two test pre-releases of 2026-11-18 (all older than the clouding code of 2026-12-04), CI artifacts, and kits sent outside GitHub.
