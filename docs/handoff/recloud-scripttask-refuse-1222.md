# Handoff: refuse page-out of lots with script-task objects (2026-12-22)

Status: site B built 2026-12-22 (`RcTaskRefusal` in CloudedRecloud.cs, `RecloudCore.TaskRefusal`), NOT RUN; site A not done here.

Static review: the raw native vector is read (kept objects included); no yield between the second test and OutBegin / OutWrite; the reason has no "(retry)"; Sims are skipped (other refusals hold a lot with a Sim); a dock lot is tested only at the write, without its omitted hull.

Pre-mortem: many ordinary objects may be Threaded and keep most lots loaded (watch counter 9618 against outs); the repro's BirdCage may not land on the lot; a Threaded object created between the test and the save cannot happen in one sim step.

## Bug
Saving a lot's objects for page-out ends their running script tasks (0xD803B0, via 0xC6F520, 0x94F280,
0x94EEA0, 0x7693B0 when script context +0x42 = 0) [verified, static]. A page-out refused or failed after the
save leaves the lot loaded without its tasks. Likely: frozen small pets, bird cages, marine life until reload [inferred].

## Test
`GameObject.GetScriptExecuteType()` (public virtual, default None) == `ScriptExecuteType.Threaded`
(SimIFace enum: InitFailed, None, OneShot, Threaded, Task). A throw = refuse. Applies to every lot, household included.

## Object coverage
The lot save (vtable +0x28) writes the whole native lot vector (site B: minus the hull/gangway omit list).
So kept objects (rkKept, RkTrim'd rabbit holes) are saved too: check the raw native vector, not `vector`/`rkDrop`.
Slotted and inventory objects outside the vector: whether the save writes them is unproven; check them anyway
(page-set kinds paged, kept inventory, kept slotted, riding). `RcObjectsRefusal(lot, rkDrop)` alone is NOT enough.

## Site B (this branch, from bugfix/recloud-slice-savecomplete-1222 H1; do not edit that branch)
- mods/ts3fixes/src/RecloudCore.cs: pure helper `TaskRefusal(ids, Converter<ulong,bool> threaded)`, null = ok,
  throw = refuse (.NET 2, C# 5).
- mods/ts3fixes/src/CloudedRecloud.cs: native ids via CloudedIc.LotCount/LotObject.
  Call 1 right after the census/RkBegin (vector only), before pre-decide, freeze reset and ClearArea, so a refused
  lot gets no side effects.
  Call 2 with `kinds` keys added: `if (why == null) why = ...` after `OhRefusal(lot, rkDrop, kept, ohSeen)` and
  before `RhRecloudGate` / `CiOutGate` (they have side effects). Same sim step as OutBegin/OutWrite.
- Own counter beside kRcRefused (line 88): reserve with `node tools/registry.ts reserve fixes 1 --by recloud-scripttask --what ...`.
- "(lot untouched)" texts after `CloudedIc.OutWrite` (rc != 0 line) are wrong too: the save has run.
- Tests: tools/selftest/recloud/RecloudTest.cs + MUTATIONS in run.ts: threaded present; threaded only in the
  contained set; none; probe throws.

## Site A (not started): repo ba-street-clouding-1222 (fd78a39, feature/street-pages-1222)
- New branch bugfix/atlas-scripttask-refuse-1222, own worktree. `origin` there is PUBLIC: push only to the private
  dev remote as atlas/bugfix/atlas-scripttask-refuse-1222.
- mods/atlas/src/PagedLots.cs `Out()` (~line 1153): refuse after `PageSet` and before `Native.OutBegin`, over
  `Census` vector ids (raw native vector, includes all) plus kinds paged/kept/riding. The page set already
  covers slotted and inventory children (PageSetCore.cs). Put the pure helper in PageSetCore.cs; tests in
  tools/selftest/pageset (PageSetTest.cs, run.ts).
- Also check `Drop()` needs nothing: the save has already run by then.
- Wrong "lot untouched" texts after OutWrite: PagedLots.cs ~1188, ~1189, and every REFUSED line in `Drop()`
  (~1195-1225: "page stays on disk, lot untouched" etc). native/atlas/pagedlots.cpp OutWrite failures (-20..-23)
  come after the save; OutBegin refusals are before it and are correct.
- "count": follow the file's REFUSED result-line pattern.

## Task restart after a cancel
Not investigated. No cheap proven way known; build the refusal.

## Still to do
docs/index.md line, fix-ledger row, queue file for a bird cage lot (write, do not arm), docs/51 entry
for the two inferences above. Only suites `recloud` and Atlas `pageset`: the clouding fold gate is running, so no
selftest-all, no TIMING, no game run, no chain start.

## Review minors (2026-12-22, WIP: NOT rebuilt, NOT repinned, NOT run)
- Refusal has no switch of its own on purpose: it runs only inside the switched re-cloud path.
- This branch contains H1 (13416aba24).
- Read counter 9618 against successful outs: many ordinary objects may be Threaded and keep lots loaded.
- Walk timing 9619-9621 (count, max us, total us), appended to `recloud-status`. No walk sliced or dropped.
- Repro: control re-cloud of the same lot before the cage, page-in, cage (`in_lot`, id kept), refusal must name `(id {{cage}})`.

### Left to do
1. Build ts3fixes under a new name (`recloudtask-1222c`), register in builds.json, repin `fixesPackage` in the queue, verify the pin by sha256.
2. `tools/selftest/recloud/run.ts` with mutants, savecomplete tests, repro/queue harness selftests, check-docs-code, queue dry run (`{{cage}}` in regexCases untested).
3. Gate, fix-ledger row if wanted. The pinned `-1222b` package lacks the "(id N)" message: the job FAILs on it.
