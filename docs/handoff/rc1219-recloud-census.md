# Handoff: rc1219-recloud-census (RC lane A2, clouding RC 2026-12-19)

Branch `bugfix/rc1219-recloud-census`, worktree `.claude/worktrees/rc1219-recloud-census`, base `dev/integration/clouding-1216-main` (a13e7c886f).
Stopped at the context cap after the root-cause read for OL. No code change yet, no reservations, no build, no queues.

## Task (from the orchestrator)
Census differs after a recloud (possible data loss): france 976/1067 (first differing `Ingredient`, 91 missing), ol 502/527,
ip 6 lots FAIL `unresolved=280|448 first 1:3A7A0055411FA3A0` (houseboat ids). Root cause each, exact fixes behind the existing
clouding switches (default ON), selftests + mutants, builds.json entry, docs + PLAN line, repro queues rc1219-A-france, rc1219-A-ol,
rc1219-A-iphb (short, version read-back regex + regexCases, est. minutes line, `gateBranch`). Push to dev, no merge, no game runs.
A lot that comes back with objects missing is a FAIL, never retried.

## Evidence (OL, job clouding-1215-steam ol-clouded-sweep-1215 03:36, build ef198c8075, lot 0x37020055B4226450 Loel's Lounge)
How to read without raw logs: `node tools/harness/triage-diff.ts clouding-1215-steam --lots` (main checkout; prints the decoded
identity objdiff per lot) and `node tools/harness/log-lines.ts --dir .claude/worktrees/clouding-1215-steam/probe-out/queue --job ol-clouded-sweep-1215-0336-ts3native --match <re>` (30 calls/h).
1. Recloud #1: out 533, frozen drop; 6x `recloud: guard act=tombstone entry=E5 by=ea phase=D` with `guard target ... class=Ingredient caller=?`
   (ids F87500F65409F930/F960/F980/F9E0/FA40/FA80). In: `census=equal objects=533/533`, then `guard tombstone ids=6 destroyed=6`.
2. Recloud #2: out 527 (`census-gone=6`), in `census=differs objects=502/527`. Missing 25 = 6 SoilAutoPlant{Watermelon x2, Lime x2,
   Lettuce x2} (static 0x29BC... ids) + their 6 plants (HarvestPlantFrostable / PlantLargeTree, ids F940/F970/F990/F9F0/FA50/..) + 13 fruit Ingredients.
3. Each tombstoned id is allocated right before one plant id: they are the plants' SEED Ingredients (out of world, held in `Plant.Seed`).

## Root cause (OL) [verified in code, inferred for the run]
- [verified, decompiled Plant.cs `Dispose`] `Plant.Dispose()` destroys its soil (`soil.Destroy()`) and its `Seed` (`Seed.Destroy()`).
- [verified, SoilAutoPlant.cs] auto-plant soils create the seed Ingredient (`CreateSeed`, `RemoveFromWorld`) and the plant from it.
- [verified, ModGuard.cs:201-219 `MgDestroy`] a destroy on a frozen lot in phase D is tombstoned (E5), and `MgTombPageIn` (ModGuard.cs:230)
  destroys the same id again after the page-in ("stable ids").
- [inferred] our own frozen drop destroys the plant; its Dispose cascades into `Seed.Destroy()`; E5 sees it as an EA destroy (`by=ea`, `caller=?`
  = no non-Ts3Fixes frame, ModGuardCore.Caller) and tombstones it. After recloud #1 in, MgTombPageIn destroys the live plant's seed. The
  live plant now holds a destroyed `Seed`; at recloud #2 the plant (and with it soil + fruit, Plant.Dispose cascade or a failed restore)
  does not come back. Exact step of the #2 loss (restore throws vs a Dispose cascade) not yet read: check CloudedRecloud.cs in-path for
  a destroyed-ref drop, or grep the job for `Destroy threw|threw` on that lot.
- Fix direction (exact, behind the existing frozen/recloud switch): E5 must not tombstone a destroy that is a cascade of our own drop.
  `caller=?` (ModGuardCore.Caller returns "?" when every frame is Ts3Fixes.* / *.Destroy / *.Dispose) is the marker; better: set a
  "dropping" flag around the frozen drop's Destroy calls (find the drop loop in CloudedFrozenPageOut.cs) and return kVanilla from
  MgDestroy while it is set (no tombstone, no sMgTombIds). Pure helper in ModGuardCore + selftest + mutant (flag ignored -> tombstone).
  Also consider the seed re-link: the paged-in copy keeps its seed since the stored copy predates the drop.

## Not started
- france 976/1067: no local log found yet (grep `ls -t probe-out/queue .claude/worktrees/*/probe-out/queue | grep -i france`; likely the
  same seed/tombstone pattern since the first differing class is Ingredient; confirm with triage-diff on that queue).
- ip `unresolved=280|448 first 1:3A7A0055411FA3A0`: triage-diff clouding-1215-steam lines 30-45 (lots 0x08F300536B484C00/4DF0/4E10,
  0x3A7A005540D45EE0/5EF0/5F20); census=equal, so a ref-resolution FAIL to the houseboat id 3A7A0055411FA3A0, not object loss. Grep
  `unresolved=` emitter in CloudedRecloud.cs / RecloudCore.cs and how houseboat units (refused: "ext word not carried") are referenced.
- Reservations (ts3-agent-merge), build, builds.json `<kind>.rc1219-recloud-census-1217`, queues, docs (docs/402 G2 note), PLAN line,
  docs/51 entry for the [inferred] cascade claim, selftest-all, gate-check.
</content>
</invoke>
