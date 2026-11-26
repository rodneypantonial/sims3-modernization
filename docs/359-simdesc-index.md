# 359. simdescindex: `SimDescription.Find` from a description index (2026-11-26)

Status: built, selftests pass, queues written and dry-run, **nothing run in game**. Default OFF.
Candidate "Description index" of docs/356 §6. Rodney 2026-11-26: build now, skip the call-rate measurement; the
counters below give the rate in the first run. Steam 1.67 decompiled scripts read; EA 1.69 not checked.
Ledger: docs/51 §628. Handoff: `docs/handoff/simdesc-index-1126.md`. Branch `feature/simdesc-index-1126`.
Code: `mods/ts3fixes/src/SimDescIndexCore.cs` (game-independent), `SimDescIndex.cs` (hooks), `DescWriterScan.cs`
(call targets). Selftest: `node tools/selftest/simdescindex/run.ts`.

## 1. What it does

`SimDescription.Find(id)` walks every household in list order and every description in it, and on a miss asks the
world for every `Urnstone` (docs/356 §4.3) [verified, V-625-4]. 633 call sites.

With `simdescindex` on, the hook on `Find`:

- **hit:** returns the description from a table id -> first description in walk order, after checking that it still
  sits at the same household slot and member slot and still has the id;
- **miss:** if no walked household holds the id and no urnstone the world may list holds it, returns what the game's
  tail returns (the tutorial list must be null, then `GameStates.GetEarlyDepatureSim`), with no world-wide query;
- **anything else:** runs the game's `Find`.

The answer is always the object the game's walk returns. It is a pure lookup: no Sim, household or save is changed.

## 2. Exact by construction

The table is a snapshot of the game's own walk. It is never patched in place.

| Event | How the snapshot stays exact |
|---|---|
| a writer that can add a description, add a filled household or change an id | a hook opens a window; lookups inside it are the game's; the end of the window marks the snapshot dirty |
| dirty snapshot | the first lookup after the last write is the game's, the second rebuilds (a burst of writes with lookups between costs one rebuild) |
| a removal, from any code | no hook needed: a hit is returned only if household slot, member slot and id still match; a removal cannot make an absent id present |
| household list changed | the household count is compared on every lookup |
| previous-traveler household changed | a hit's household must not be the skipped one; the skipped household seen at the build must still be skipped |
| `GameStates.IsStartingVacation` | every lookup is the game's (the traveler household is walked then) |
| a null household or description in a list | the game's walk would throw there: every lookup is the game's until the next rebuild |
| world load, travel, quit | nothing is answered from load start to load finish and after quit; the snapshot and the urn set are cleared at all three |
| lookup on a worker thread | the game's |

Duplicate ids: the build keeps the first in walk order, as the walk does.

## 3. Writers [verified decompiled, grep over all four script assemblies]

| Writer | Kind | Guard |
|---|---|---|
| `Household.Members.Add` (reached by `Household.Add`, `AddSilent`, `AddTemporary`, `Members.ImportContent`) | add | **hook, window** (required) |
| `Members.PostLoadFixup` | add | **hook, window** (required) |
| `SimDescription.MakeUniqueId` | id | **hook, window** (required; dirty only if the id changed) |
| `SimDescription.ImportContent` | id | **hook, window** (required; dirty only if the id changed) |
| `Bin.PlaceHousehold` (adds a household that already has members; clears another member list) | add | hook, window; also the count check |
| `Members.RemoveAt` (`Members.Remove` calls it), `Members.DisposeEachMember`, `Members.ImportContent` (clear) | removal | hook marks dirty; exact without it (slot check) |
| `Household.ClearSilent`, `Household.Cleanup` (clears through an alias) | removal | hook marks dirty; exact without it |
| `Household.Startup`, `Shutdown`, `DestroyPetHousehold`, `DestroyAlienHousehold`, `DestroyMermaidHousehold`, `DestroyServobotHousehold` | household list removal | hook marks dirty; exact without it (count check) |
| `Household.CreatePreviousTravelerHousehold`, `Shutdown` (the skipped household) | skip | hook marks dirty; exact without it (skip checks) |
| `Household(bool)` constructor | household list add | not hookable (constructor); the household is empty, members arrive through `Members.Add`; count check |
| `Household.Dispose(bool)` | household list removal | not hooked (runs on the finalizer thread); count check + slot check |
| id setter `SimDescription.SimDescriptionId` | id | not hookable: the game inlines it (docs/293). Its 3 EA callers (`MiniSimDescription.UnpackSim`, `Passport.DownloadSimCallback`, `WishingWell`) set it on a description created in the same method, added later through `Members.Add` [verified] |
| the save's lists (deserialised, no call) | all | load hold (§2) |

The lookup is swapped only if the four required hooks went in (`ready` bit 1). The other hooks are logged if refused.
12 EA sites keep a member list in a local; one of them writes through it (`Household.Cleanup`, hooked). No EA site
passes a member list to a method that writes it. `TownieMaker` keeps one in a field and hands it to its Sim picker, which only reads it. `TournamentManagement.FindSuitableOpponent` reads the household list.

## 4. Urnstones (the miss path)

A set of the urnstones the world may list, kept as a superset of the world's list:
seeded from the game's own `GetObjects<Urnstone>()` at the first miss after a load, added to by the `GameObject.Init`
hook (the existing `DrInitHook`; every object, also after a load), dropped by the `GameObject.Destroy` hook once the
world no longer resolves the id [inferred, I-628-3]. A destroyed urn seen in the set re-seeds it after 64 more misses.

A miss reads each held urn's description as the game does. If none holds the id, the game's urn loop finds none. If
one does, the game's `Find` runs (the world's order decides between two urns; counter `urn_candidates`). Without the
`Init` hook (`ready` bit 2 clear) every miss is the game's.

## 5. Mods

A mod can write the lists directly (both are public). One scan per process (`DescWriterScan`, as docs/336 §11, with
new call targets) reads the IL of every loaded non-EA assembly that references the gameplay assembly for:

- a store of `sHouseholdList`, `mMembers`, `mAllSimDescriptions` or `mSimDescriptionId`, or their address;
- a member list (`get_AllSimDescriptions`, `get_AllSimDescriptionList`, the fields) or the household list used for
  anything but a read or a removal (a local that holds it is followed; returning it or passing it on counts);
- the id setter on anything but a local that only holds an object created in that method, with no `Household` call
  between the creation and the setter;
- the field names as strings next to reflection calls.

Any hit: `untrusted` > 0, every lookup stays the game's for the session, ts3native.log names up to 12 writers.
Allowed by hand [verified]: `Ts3Agent.Handlers::ListSims` (its local also holds a list it fills itself),
`Ts3Fixes.Fixes::.cctor` (its `"mMembers"` string is `Conversation`'s).

NRaas source read (local copy): its direct writes are 2 `sHouseholdList.Remove`, 1 `AllSimDescriptions.Clear`
(removals: exact by the slot and count checks) and 1 id setter on a new description (passes the scan). **But the
scan is stricter than that:** offline (`DWS_SIMDESC=1 node tools/static/desc-writer-scan.ts`) it flags every NRaas
mod of the full set, because shared helpers return a member list (`Households.All`), pass it two calls deep
(`NumSimsIncludingPregnancy`) or pass it to an EA method (`MiniSims.CreateBabyBeforePacking`). All are reads.
So with NRaas installed the switch does nothing today. Next step: §8 item 1.

Our own assemblies scan clean offline (one method reported unreadable by .NET's loader only [inferred, I-628-6]).

## 6. Counters (slots 1899-1922, agent names `simdescindex_*`)

| Slot | Name | Meaning |
|---|---|---|
| 1899 | `calls` | lookups with the switch on |
| 1900 | `hits` | answered from the table |
| 1901 | `misses` | misses answered without the walk and the urn query |
| 1902 | `game` | left to the game's `Find` (dirty, window, load, vacation, untrusted, urn candidate, null entry) |
| 1903 | `urn_candidates` | of `game`: an urn holds the id |
| 1904 | `rebuilds` | snapshot rebuilds |
| 1905-1907 | `entries`, `high_entries`, `urns` | sizes (leak check: entries <= residents, urns <= urnstones) |
| 1908 | `writer_notes` | writes seen by hooks |
| 1909 | `moved` | snapshots dropped by the slot / count / skip check (a writer no hook saw) |
| 1910 | `walk_saved_k` | descriptions the game's walk would have read, in thousands |
| 1911 | `urn_queries_saved` | world-wide urn queries not made |
| 1912 | `shadow` | shadow compares |
| 1913 | `find_mismatch` | shadow answers that differ (**must be 0**) |
| 1914, 1915 | `shadow_hit_us`, `shadow_hit_walked` | the game's walk time and length in shadow hits |
| 1916, 1917 | `shadow_miss_us`, `shadow_misses` | the game's `Find` time in shadow misses, and their count |
| 1918 | `untrusted` | mod writer methods found (0 = trusted) |
| 1919 | `errors` | exceptions in our path (the game's `Find` ran) |
| 1920 | `ready` | bits: 1 writer hooks + lookup in, 2 urn hook in, 4 scan done (7 = all) |
| 1921 | `urn_seeds` | urn set seeds |
| 1922 | - | spare |

Per second: counter delta / seconds of the run. Shadow: with the switch on every 64th answered lookup also runs the
game's `Find`, times it and compares the object; the game's answer is returned. `simdescindexverify` (default off)
compares every answered lookup.

Time saved, estimated: `walk_saved_k * 1000 * shadow_hit_us / shadow_hit_walked` (us, hits and the walk part of
misses) + `misses * (shadow_miss_us / shadow_misses - total_walk_us)` for the urn query. The timing queue measures it.

## 7. Rules

- **Household Sims:** results equal vanilla for every Sim: a proven-exact lookup (the game's own object or the
  game's own code). It applies to all Sims, household and selected included; no exemption is needed and none exists.
- **Pause / CAS / build mode:** no gate. A lookup cache does no sim work; the writers that run in CAS and Edit Town
  are the same hooked methods.
- **Leaks:** the snapshot holds descriptions and households, the urn set holds urnstones. Both are cleared at load
  start, load finish and world quit; a rebuild replaces the snapshot; an urn is dropped on destroy. Sizes: 1905-1907.
- **Switches:** `simdescindex` (OFF), `simdescindexverify` (OFF). No tuning entry yet: add one when it goes ON.
- No save data. No native change.

## 8. Open

1. **NRaas stand-down (§5).** Teach the scan three read shapes (a list passed where the parameter is
   `IEnumerable<T>`, a list returned as `ICollection<T>` from a helper whose callers only read, a list passed to an
   EA method that only reads), or pin the ~10 helper methods by IL hash as docs/336 §12 does. ~1 h, no game run.
2. Hooks in at run time: `ready` must read 7 in the smoke job. A target already compiled at apply time is refused
   by `Fixes.Patch` [not checked, I-628-4].
3. The call rate was not measured before the build (Rodney's call). If `calls` per second is low the gain is small
   today; the cost that grows with the town is still removed (docs/333 rule).
4. The mod scan runs once per process, at the first lookup with the switch on or under the load screen. Its in-game
   time is not known (offline: 1 s for our two assemblies, 6.6 s for the NRaas full set).
5. EA 1.69 not read.
6. `SimDescription.ImportContent` and `Bin.PlaceHousehold` can yield (docs/data/swap-stack-audit.csv). A window
   stays open across the yield (lookups are the game's meanwhile: exact). A task destroyed inside one leaves the
   window open until the next load: the switch then does nothing, seen as `game` rising with `calls`. No fix built.

## 9. Queues (written, dry-run, not run)

- `tools/harness/queues/simdesc-index-correct-1126.json`: smoke, BP / IP / SV 10 min with verify, BP on the real
  path, six writer repros (save + reload, travel, Edit Town, moving, death, birth). ~2 h 50 min.
- `tools/harness/queues/simdesc-index-time-1126.json`: BP / IP / SV in-load ABBA, per-arm ms/s. Needs a quiet
  machine. ~1 h 40 min. Run after the correctness queue passes.
