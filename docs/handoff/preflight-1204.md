# Handoff: build-aware queue preflight (2026-12-04)

Branch `bugfix/preflight-1204`, worktree `.claude/worktrees/preflight-1204`. Design and rules: docs/283 §10.

## Done
- `tools/harness/regex-intersect.ts`: regex -> NFA, product search (`intersects`), `minWildLetters` (0-1 BFS: rule letters a line
  must take from `%s` / `{n}` values), printf and C# format -> line regex, `ruleWords` / `ruleAnchor` / `ruleLetters`. Self-check.
- `tools/harness/preflight.ts`: log rules, pins, asi/package commit agreement, `atlasRequires`; reads `log-formats.json` next to the
  asi when present (the other agent's manifest: `{ commit, built, formats: [{ id, file, line, kind, prefix, format, regex, partial? }] }`).
  Self-check fixtures: stale `$` regex, moved string, removed line, wrong sha, missing commit, forbid with no match, managed concat.
- `queue.ts`: preflight after reading the queue (also `--dry-run`), FAIL exits 4 (`--no-preflight`); job keys `atlasRequires`,
  `preflightGone`. `chain.ts`: refuses to arm on FAIL (`--no-preflight`), checks each queue with its own copy before running it,
  logs `FAIL-preflight`, follows `--stop-on-fail`. Self-tests pass (queue.ts, chain.ts, both new scripts).

## Open (in order)
1. **False FAILs on managed concatenation** (`p1: RESULT PASS drop N`, `Fog tile x,z: stage general`, the save bracket line):
   `matchRule` only allows the `(fragment | value)*` model when `ruleAnchor` (longest 2+ word literal run) sits inside one managed
   string; values between words (PASS, general) break that. Prefer the manifest's `partial` formats; else relax the gate. Until fixed
   the wiring would refuse good queues: do not merge.
2. **Atlas commit stamp** (not started): `native/atlas/build.cmd` passes `/DATLAS_COMMIT="<short sha>[-dirty]"` (node/git, like the
   page-core hash); `atlas.cpp` version line appends `", commit " ATLAS_COMMIT` after `link stamp 0x%08X`; `tools/build-mod.ts` writes
   `BuildId.Commit` and `PagedLots.cs` appends `" commit " + BuildId.Commit` to the `atlas:script pkg=` line. Update Atlas docs/tests
   anchoring `link stamp 0x[0-9A-F]{8}$`. s3 queues anchoring that `$` FAIL in preflight on new builds by design (repin them).
   Do not duplicate the manifest agent's work (it owns log-formats.json; we own the version-line stamp).
3. Rerun preflight on the queue list below after 1, fix FAIL rules only in queues no agent is editing and whose chain has not
   started (check `probe-out/queue/chain-night1204-<name>.log`); knowncases rerun2 and oneway are being repinned by another agent.
4. Merge via `tools/agent-merge.cjs` between game runs only (harness change).

## First run (2026-12-04, before fix 1; FAIL counts include false FAILs)
clouded-p2 0F/0W, clouded-census 0F/0W, knowncases-rerun2 15F/20W, lazyslide-pond-rerun1 4F/7W (one real: `Rd registry census`
still required in one job), oneway-binade 3F/6W, p1destroy-rerun5 7F/2W (all `p1: RESULT ...` concat lines, likely false),
rebase rr4 / routeaware / slide-bounds / splitrender rerun3 / stream rr4: see the run log in the report.

## Update: Atlas manifest landed (boundless-atlas PR #70, main 8c5f151)
- Handoff: boundless-atlas `docs/handoff/log-formats-manifest-1204.md`; staged builds carry `game-copy/<build>/log-formats.json`
  (example `game-copy/atlas-manifest-1204/`). Its `tools/log-formats.ts` exports `ruleMatches` and `classifyRules`: next step is
  to import/reuse them in `preflight.ts` for manifest builds (keep the binary-string path for older builds), not re-implement.
- `partial` formats (lines built at run time, e.g. `RESULT PASS slide ...`) cannot be checked: rules matching only partial
  formats should be WARN, never FAIL. That also removes open item 1's false FAILs on manifest builds.
- Neither path catches changed values (`5/5` vs `%d/%d`).
- Must keep: a required rule whose literal text exists nowhere in source FAILs (slide-bounds `Rd registry census ... root types
  with positions` is dead; preflight already FAILs it, and the same rule in lazyslide-pond-rerun1).

## Update 2 (2026-12-04, later): open items 1-3 done
- **1 fixed.** `requireLevel` (preflight.ts): no whole-format match = WARN when the line is built at run time (manifest `partial`
  format via the Atlas `ruleMatches`/`segsOf`, or managed pieces with `pieceCover` >= 0.5), else FAIL; a lower-case word no build
  string holds stays FAIL. Self-check fixtures for p1 RESULT, Fog tile, save bracket, dead census (binary and manifest path);
  7 mutants killed. Concatenation coverage no longer counts the module tag.
- **2 done.** Atlas PR #74 merged (main 593c30f): `commit <sha7>[+dirty]` on both version lines; preflight reads `+dirty`.
- **3.** Queue fixes: lazyslide-pond-rerun1 dead census rule -> `Rd registry: type index` line (branch
  `bugfix/atlas-lazyslide-queue-1204`). The routeaware2 mod-set had lost its atlas.package (restored from
  `game-copy/atlas-routeaware2-1204/`, same sha256 6f76dfea): that was the cause of the routeaware / stream-rr4 FAILs.
- **4 open:** merge via agent-merge.cjs between game runs.
