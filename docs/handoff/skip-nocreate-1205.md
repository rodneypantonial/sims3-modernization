# Handoff: skip without create (2026-12-05)

Branch `gaps/skip-nocreate-1205` (worktree `.claude/worktrees/skip-nocreate-1205`, from `gaps/rh-roleskip-1205`). Static only,
nothing built. Findings: docs/370 §51. Ledger V-660-25..28, I-660-36..38.

Result:
- Records have no length; EA's missing-content path also creates (placeholder). The only exact skips are (A) the whole-lot born
  skip that already exists (zero objects, terrain only) and (B) a per-record seek by an index of [start, len) measured by EA's own
  reader on the same bytes.
- With Rodney's 12-05 call (no per-object keep; rabbit holes, vehicles, shells unload, readers use proxies), lot-level
  "terrain only" is option A: keep `[Clouded] KeepObjects=0`. So `SkipNoCreate` builds, queue and census were not built.

Next (option B, the base for per-object streaming), ~2-4 h:
1. Close I-660-36 (the report-flag argument of `0x939B60`).
2. `[Clouded] SkipNoCreate` (default 0): the create gate logs `x <lot> <obj> <start> <len>` + block size and hash per world file on
   normal creates; on a later world-file load with a matching hash it seeks over skipped ids and returns 0 with the flag cleared.
   On any mismatch it does not seek.
3. Subset page-in with the gate inverted. Close I-660-38 first.
4. Save safety (§51.4): verbatim layer for fully skipped lots and a page-in before save for mixed lots. World-file loads only
   until script state has its own skip.
