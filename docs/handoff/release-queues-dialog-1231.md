# Release queues dialog window (12-31)

Branch `bugfix/release-queues-dialog-1231`, from 86f7a59df5. Test files only, not pushed.

Done: dialog window 900 s and armed again (12f3b0eeba), family switch save names (fded24d68b), shipped CallSites value and `iniDiffOk` reasons (ba31208da5).

Open: release queues 2, 3, 4, 4b, 5 and resortstaff still refuse on `Clouded.StaleRestore` and `Clouded.OlderPage` until the final ini is pinned. `release-1-matrix-ea.json` not touched.

Possible silent PASS to look at: `save-own-a` (`save-own-make-q-1230`) does not check the lot is still out at its save step.

## Camera (12-31, analysis only; no repro or harness change yet)

Camera within 456 m loads a clouded lot again (docs/1007). Stopped at the context cap before the edit.

| repro | tested lot / step that needs it out | state now | to do |
|---|---|---|---|
| save-own-make-q-1230, -c | work lot; none | see below | no `clouded=1` check: it would contradict `lot-out=0` |
| clouded-lot-repair-older-sv | 0x6C11001CBF267060; steps 19, 30 | 18, 26 assert out; nothing between 26 and 30 | camera away before 17 and 25; `RcIsOut` true with `hollow` right before 30 |
| clouded-lot-repair-save-mid-sv | same; steps 19, 32 | 18, 26, 36 assert out | camera away before 17 and 25; assert out right before 32 |
| clouded-damaged-page-copy-sv | same; step 19 | 16 asserts out | camera away before 15; assert out right before 19 |
| recloud-marker-last-sv | 0x7D6F001A00D62480; steps 10, 12 | log counts require 2 outs and 2 ins | camera away before 10 and 12 |
| family switch picker-yes-save, et-yes | B = the new home; save | keepout refuses page-in; `RcIsOut` asserts 19, 27 / 19 | camera cannot be far from B after the switch (not guaranteed, keepout holds it); move before `recloud:{{b}}` (17); add `hollow` to picker step 27 |

`save-own` finding (read in code, not run): `RhHhStandIn` (CloudedRabbitHoleHousehold.cs) demands the work lot's page-in at the Work click, so the lot is meant to be in by the save, at any camera distance. docs/1070: `lot-out=0` ("the lot binds before the save, else job a FAILs"). The queue's `out=[1-9]\d* lot-out=0` already needs our wait swapped, so no silent PASS was found. With the lot out the run takes the other path (`lot-out=1`, trip left out). Decide which path job a is for before changing it.

Next step: add a harness step `camera_away {lot}` in `tools/harness/repro.ts` (next to `keep_save`): `lot_objects {lot, samples:0}` gives `.lot.centre` without a jump; take `farPoses` / `clearOfLot` from `C:\ts3wt\savematrix-camera-1231` `tools/harness/save-matrix.ts` (8b3ef29555), judge the camera's read-back `pos`/`target`, and answer `ok:false, error:"hollow repro: ..."` if no pose is kept. Then insert it per the table (repros.json), add self-check, run repro-wiring, repro-order-check, fixes-require, test-audit `--at write` (queues 2, 3, 4, 4b, 5, resortstaff), dry-run `--no-preflight`.
