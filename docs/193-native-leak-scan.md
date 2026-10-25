# 193. Native cache and leak scan (docs/191 step 2)

Status: static only (2026-10-25), no game run. Data: `docs/data/native-leak-candidates.csv` (10 rows). Inputs: docs/190 inventory (37 sites), docs/191 prior art, docs/39, docs/40, docs/47, docs/54, `docs/data/apex-hooks.csv`.

## 0. Summary

- **The catalogue claim (Nexus 242) has a concrete mechanism, and it is a real pin, not only slow GC** [verified managed source, native release path verified, one native link inferred]. Every catalogue cell has a `CustomContentIcon` child (window id 35), a custom control that loads its own hidden badge sub-layout (three icon sizes, one child per EP/SP/store content type, all hidden but one). The first time script code wraps it (`GetChildByID(35)`), `UIManager.WrapperFromHandle` adds the wrapper to the static `UIManager.mCustomControlInstanceDict`. Entries leave that dictionary only when the control itself is detached with `DisposeOnDetach` set, or at `UIManager.Shutdown`. Catalogue grids detach the cell root, not the icon, and never dispose the icon. **Only `BuyController.Dispose` disposes its icons; 30 other classes (Build mode, CAS, Edit Town, Blueprints, collections) wrap `CustomContentIcon` and never dispose it.** Build mode creates fresh cells on every catalogue populate, so each category or filter click adds one pinned icon tree per product, for the whole session (L1).
- **The cell layouts themselves are collectable but uncollected** (L2): Build mode and CAS create one `UI/LayoutInstance` (0xC0 B, refcount `+0xA4`) plus a window tree per product cell and drop the managed `Layout` at once; `ItemGrid.Clear()` detaches cells without `DisposeOnDetach`. The native memory comes back only after a Boehm collection runs the `Layout` and `WindowBase` finalizers. This is the TS3VASManager mechanism (docs/191 prior art) for the UI.
- **Buy mode is bounded** (L4): it recycles cells through two lists (high-water = the largest Buy catalogue shown) and disposes their icons when Buy mode closes. That matches the claim that catalogues, not the Buy grid, grow.
- **No native container leak found in the docs/190 caches** that the scan could close: the CAS part cache (L5) is a one-time build (one function touches its global), ResourceCache (L6) evicts (Apex's area), Preloader (L7) and string tables (L8) are fixed cost. Audio cache (L9) and UTFWin pools (L10) need RE before a verdict.
- **Tooling:** Ghidra headless was not needed. A capstone 5 index of TS3W.exe (per function: direct calls, IAT calls, vtable-slot calls, absolute data reads/writes, code/data immediates) plus a data-pointer scan answered the caller and reference questions in seconds, without the CPU load of a Ghidra run during the timing queue. REA was open on TS3W.exe but timed out on its first caller query (149 s), so it was not used.

## 1. Method

1. docs/190 rows with a container or cache owner were taken first: for each, the global or vtable was looked up in the index, insert and erase/evict/clear sites listed (direct callers, data pointers for virtual methods), and the trigger named.
2. The catalogue claim was traced from the script side down: decompiled `UI.dll` (`BuyController`, `BuildController`, `ItemGrid`, `Grid`, `Layout`, `WindowBase`, `UIManager`, `CustomContentIcon`) for create, clear, dispose and registry calls, then the native ICs they reach (`LoadLayout 0x782BC0`, `DestroyLayout 0x77A570`, `DestroyWindow`/`DestroyUIImage 0x779430`, `GridGeneric 0x77C030`, `GetThumbnailImage 0x782D00`) by instruction reads.
3. Apex overlap from `docs/data/apex-hooks.csv` by address and by range.

Limits: indirect calls are not resolved (vtable slots are recorded by displacement only); the AddRef/Release error-path scan (docs/191 step 2 bullet 2) was done only for the UI ICs above, not engine-wide (§5).

## 2. Ranked candidates

| Rank | Id | What | Kind | Evidence | Owner |
|---|---|---|---|---|---|
| 1 | L1 | `CustomContentIcon` wrappers pinned in `UIManager.mCustomControlInstanceDict` | pin (true session leak) | §3.1 | script (ours to fix in ts3fixes); report to Apex as memory context |
| 2 | L2 | Per-cell `UI/LayoutInstance` + window trees freed only by finalizers | collectable but uncollected | §3.2 | script / GC (ours) |
| 3 | L3 | Per-cell thumbnail `UIImage` never disposed | collectable; native thumbnail cache unknown | §3.3 | script (ours); thumbnail cache Apex (textures) |
| 4 | L9 | Audio binary resource cache `0x8C0720` | cache, cap unknown | caller only | us (docs/190 M12) |
| 5 | L10 | UTFWin display-list pools `0xFBA244` / `0xFBA474` | free-list high-water | references only | us |
| - | L4-L8 | Buy cell recycle lists, CAS part cache, ResourceCache, Preloader, STBL | bounded cache or fixed cost | CSV | various |

## 3. Evidence

### 3.1 L1: custom controls pinned by a static dictionary

- Add: `UIManager.WrapperFromHandle` looks up `mCustomControlInstanceDict` (static `Dictionary<uint, WindowBase>`); a miss constructs the registered control and adds it [verified managed].
- Remove: two places only. `UIManager.OnCustomDetach` removes and disposes when the control is detached, `DisposeOnDetach` is set and the global disable flag is off; `UIManager.ClearEventRegistry` clears the whole dictionary, called only from `UIManager.Shutdown`, which no managed code calls (native shutdown) [verified managed]. `UIWindowShutdownCallback` (native window shutdown) removes only the event registry entry, not this dictionary [verified managed].
- Catalogue cells: `BuyController` sets `DisposeOnDetach = false` on the icon in all four cell builders and disposes every cached and current icon in `BuyController.Dispose`. `BuildController` wraps the icon in three cell builders and its `Dispose` does not touch icons [verified managed]. 31 classes cast to `CustomContentIcon`; only `BuyController` calls `Dispose` on one [verified by search].
- Grid clear: `ItemGrid.Clear()` = `Clear(false)`: clears tooltips and tags of each cell, then `Grid.ClearAllCells` (native `GridGeneric 0x77C030`, op `kGridClearAllCells`). Every Build, Buy and CAS catalogue call site uses the parameterless form [verified managed].
- Native hold: a wrapper keeps the native window alive through its script handle: `DestroyWindow`/`DestroyUIImage 0x779430` resolves the handle (`0x7692B0` returns the script host `[0x11D4BBC]`, vtable `+0xD8` lookup, handle type `0x30xxxxxx`) and calls the window's vtable `+4` (Release) [verified instructions]. While the wrapper sits in the static dictionary it is never finalized, so that reference is never dropped [inferred from the two facts above].
- Open link [inferred]: whether detaching the cell root (`ClearAllCells`) also sends a detach (message `0x11`, docs/47) to descendants. If it does and the icon's `DisposeOnDetach` defaults to set, Build-mode icons would be freed and only CAS/Edit Town paths would leak. `BuyController` forcing the flag off and then disposing by hand suggests the default is on and that EA hit this problem in Buy mode only. Check: native detach path from `0x77C030` op `kGridClearAllCells` (REA or Ghidra, ~15 min), or the live count in §4.
- Size: per icon one window + a sub-layout with 3 size holders x (EP/SP/store children); Nexus 242 reports ~80 hidden windows per catalogue item [community]. Not measured.

### 3.2 L2: layouts freed only by finalizers

- `LoadLayout 0x782BC0` allocates a 0xC0-byte object with tag `UI/LayoutInstance` (`EA_AllocTagged 0x4E3F90`), increments `+0xA4`, loads the layout and registers a script handle (type `0x30`) [verified instructions]. `DestroyLayout 0x77A570` resolves the handle and decrements `+0xA4`, deleting through vtable slot 0 at zero [verified instructions].
- Managed: `Layout.Dispose` or `~Layout` is the only path to `DestroyLayout`. Catalogue builders call `LoadLayout(itemKey).GetWindowByExportID(1)` and drop the `Layout` (BuildController 3 sites, BuyController when its cache is empty, CAS grids, `CustomContentIcon.PreInit` for its badge sub-layout) [verified managed].
- So per product cell, a layout object and its window tree stay until the next Boehm collection plus finalizer pass. Not a leak if GC runs; a large transient if catalogues are clicked through quickly (docs/191 step 6 GC probe measures this directly).

### 3.3 L3: thumbnails

- Each cell sets its image drawable to `UIManager.GetThumbnailImage(product, Medium)`; the old image is never disposed, so its handle is released by the `UIImage` finalizer through the same Release body `0x779430` [verified managed + shared IC].
- `GetThumbnailImage 0x782D00` reads the ThumbnailManager `[0x11EDC30]` (52 functions reference it) and builds the image via `0x778F50` and `0xD4C2A0` [verified calls]. ThumbnailManager has invalidate ICs for household, Sim and lot thumbnails only (`0x777730`-`0x777810`); no catalogue thumbnail eviction was traced [inferred]. Needs RE of `0xD4C2A0` for a cache map and its eviction.

### 3.4 docs/190 caches closed by the scan

- **CAS part cache** (#21): `[0x11CE404]` is read and written by `CASCache_GetCachedPart 0x5A44A0` alone (lazy build), no other reference in the exe [verified static]: fixed cost, built once, never freed.
- **ResourceCache** (#8-#10): `Find`/`Add`/`Touch` are virtual (data pointers `0xFFDDAC`/`0xFFDDB0`/`0xFFDDBC` in vtable `0xFFDD94`); trim `0x732E90` is called from shrink-both `0x733E70` (data pointer `0xFFE340`) and `0x737560` [verified]. Cache with eviction; Apex MemoryGuard hooks both. Not a leak.
- **Preloader** (#11): `0x731AE0` has one caller `0x731CA0` [verified]; held by design.
- **String tables** (#17): `LocStrSvc_RebuildTableList 0x59BDE0` has one caller `0x59C430` [verified]; fixed after load.
- **EA allocator trim** `0x4E4F90`: one caller `0x4E51B0` (free path, 8 callers) [verified]: consistent with Apex's note that core tops return on free.

## 4. What the docs/191 memory tool should read

| Id | Read | How to count | Cost |
|---|---|---|---|
| L1 | `Sims3.UI.UIManager.mCustomControlInstanceDict` (private static) from ts3fixes by reflection on the sim thread | `Count`; values grouped by type name (`CustomContentIcon` share); values with `WinHandle == 0` (disposed but still keyed: managed-only residue) | ~0.1-1 ms per sample at a few thousand entries [inferred]; every 10 min and at catalogue markers |
| L1 | `UIManager.mControlInstanceCache` | `Count` (capacity 100: a check that the cache is not the holder) | R |
| L2 | managed `Sims3.UI.Layout` instance count | Mono class census (docs/191 step 6) or a finalizer counter; native: count live `UI/LayoutInstance` objects through the script host handle table (type `0x30`), table layout behind `[0x11D4BBC]` needs RE (~1 h) | census: soak only |
| L3 | managed `Sims3.UI.UIImage` instance count | class census | soak only |
| all | `diag: mem` private, Boehm heap/free (`[0x12225A0]`/`[0x12225B4]`) before and after a test-agent `GC.Collect()` + `WaitForPendingFinalizers()` | drop = L2/L3 share; L1 does not drop | probe job |

## 5. Repro per candidate

All in live mode on the active household's lot (realistic preconditions, docs/TESTING), with the test agent driving the UI and `diag: mem` + the L1 count logged at each marker.

- **L1 / L2 (Build catalogue loop):** enter Build mode, open the wall-paint catalogue, click through 10 categories, repeat 5 rounds, leave Build mode. Markers: before, after each round, after leaving, after a forced `GC.Collect` + finalizers. Expect L1 count +cells per click and no drop after GC; private bytes partly drop after GC (L2) and keep the L1 part. Same loop in CAS (hair, then clothing rows) and Buy mode as the bounded control arm (L4 should plateau).
- **L3:** same loop; compare the UIImage census with and without the forced GC.
- **L9:** play 10 min with music + TV, log the audio heap core walk (docs/190 M12) every minute; growth past a plateau = no eviction.
- **L10:** open and close the large catalogue 20 times; pool high-water is bounded if the pool size plateaus.

Repro entries go into `tools/harness/repros.json` when the memory tool's catalogue markers are built (docs/191 goal: repro-driven); none were added here (static task).

## 6. Fix directions (not built)

- **L1 (ours, ts3fixes, opt-in switch):** when a catalogue grid is cleared or the Build/CAS controller disposes, dispose every `CustomContentIcon` in its cells, the way `BuyController.Dispose` does; or periodically drop dictionary entries whose window is detached from the tree. Behaviour-only change in UI script; no save data.
- **L2/L3:** call `Layout.Dispose` on cell layouts when the cell is replaced, or let the docs/191 step 6 GC probe show whether a timed full collection after leaving Build mode/CAS is enough.

## 7. Report draft for Apex Radiance (not sent)

> UI catalogue memory, static finding (Sims 3 modernization, docs/193). Build mode, CAS, Edit Town and Blueprint catalogue cells each wrap a `CustomContentIcon` (window id 35, a custom control that loads a hidden EP/SP badge sub-layout). The wrapper is stored in the static `UIManager.mCustomControlInstanceDict` and leaves it only when the icon itself is detached with `DisposeOnDetach` set, or at `UIManager.Shutdown`. Only `BuyController.Dispose` disposes its icons; the other 30 classes never do, so every Build/CAS catalogue populate pins one icon tree per product for the session (the native window is held through the script handle; `DestroyWindow` IC `0x779430` is its only release). Cell layouts (`LoadLayout` IC `0x782BC0`, `UI/LayoutInstance`) are dropped by script and freed only by finalizers. No Apex hook touches this path (only `UiServiceGetter 0x50AB70` in the UTFWin range). We plan an opt-in ts3fixes fix on the script side and will share the measured numbers; tell us if MemoryGuard or your snapshot tool already sees UI window growth after catalogue use.

## 8. Open items

1. Native detach propagation from `kGridClearAllCells` (`0x77C030`) to child windows: closes the inferred link in L1 (REA/Ghidra, ~15 min, CPU-light).
2. Thumbnail cache map and eviction behind `0xD4C2A0` (L3), ~30-60 min.
3. Audio `ResourceCacheMap 0x8C0720` cap reader (L9), with docs/190 §7 Q6.
4. Engine-wide AddRef/Release error-path scan: needs per-function vtable `+4`/`+8` call pairing with branch-aware paths; the capstone index records slot displacements but not paths. Ghidra `DecompStores`/`CallerTree` in a safe window, or a capstone CFG pass (~2-4 h). Not done.
5. Script handle table layout behind `[0x11D4BBC]` for a native live-layout/window count (L2), ~1 h.
