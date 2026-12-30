# Release matrix: page-in proof on every trip save (2026-12-30)

- `tools/harness/save-matrix.ts`: with `--recloud-first` a lot is re-clouded before the identical `on`, `travel-start`,
  `travel-away` and `travel-home` saves (the first save already had one). That save must log its own
  `recloud save page-in lot=<that lot>` line; a lot coming home by itself fails. A refused re-cloud fails the job with
  the product's reasons. [verified: self-check, each new line mutated once and killed]
- Trip job in `release-1-matrix-ea.json` now counts 5 saves (control, identical on, start, away, home).
- Smoke first: `tools/harness/queues/release-0-trip-smoke-ea.json` (est 14 min), pinned to the EA set of `matrix-pagein-count-1230-ea` (game PASS 2026-12-30); the final release build gets its own pins later, as does release-1.
- Not run in the game. [inferred] the away world (France) has a lot the re-cloud accepts; if not, the smoke job FAILs
  naming every refusal. No world gate on re-cloud was found in `CloudedRecloud.cs`.
- Risk: the clock runs while a lot is put out, so the identical bracket sees a slightly moved world (it fails only when
  `on` differs from both `off` saves, so this can report `world-moved-while-off` more often).
