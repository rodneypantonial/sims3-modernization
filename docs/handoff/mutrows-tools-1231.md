# Handoff: mutrows-tools-1231 (stopped at the context cap)

Base 0b0fabfad7. Done, rows + tests committed, anchors each found once, self-checks pass:
listed-dialogs.ts (6 rows), live-read.ts (7), recloud-frames.ts (11).

No mutant has been run: the selftest-scope-guard hook allows mutant runs only to ts3-merger on
fold/*, merge/*, master or release/*. Kills are unverified; the merger runs them.

Left, no rows yet:
- tools/harness/save-hash.ts: name+content in the hash, "missing" never "same", .bad checks, keep-copy
  pattern, path traversal, forbid/present direction, empty class table, route_save never reuses an
  existing save name (untested: add a case).
- tools/harness/triage-pack.ts: each readback problem (fixesTuning untested), needsAgent / hollow-pre,
  pending tip in build, 8 KB cap, jsonlsFrom since date, `--out x.md` with two jobs must not overwrite
  (untested), exit codes.
- tools/jit-cloudwarm.ts: each warmVerdict refusal, shipOf LazyRetVt preconditions, keyOf, refreshRows
  keep reasons (the "bad signature" reason looks untested).
- tools/spawnclear-order-selftest.ts: a selftest file, no exemption in gate-check.ts (isCore covers it),
  and mutating it against good sources cannot fail. Smallest way: make the checks a function judge(rc, sg),
  first assert it fails on broken copies of the two sources (extra SgClear before the write, early
  sSgDue[id] =, unguarded clear, sSgDue.Remove, no Clear()), then put the rows on judge.
