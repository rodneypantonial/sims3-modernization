# PLAN.md gained whole copies of itself in merges

## Cause
- [verified] PLAN.md blobs differ in line endings between commits (CRLF in some, LF in others). A 3-way merge of an LF side
  against a CRLF base sees every line changed, so the whole file is one conflict.
- [verified] The merge results equal that conflict with only the marker lines removed. `233d4d8da7` is exactly ours + theirs
  (`git merge-file`, byte for byte). `e4c84250d8` and `86f1318d0a` are ours + base + theirs (diff3 style, equal apart from
  line endings).
- [inferred] A hand or agent resolution removed the markers. `tools/agent-merge.cjs` compares lines without CR, so it did not
  make these copies. Where the first CRLF blob came from is not determined.

## Fix
- `.gitattributes`: `PLAN.md text eol=lf merge=keyed-json`; `tools/merge-driver.ts` strips CR from all three sides of PLAN.md,
  then runs the normal text merge. On the real parents: `e4c84250d8` merges with no conflict (3.4 MB), `233d4d8da7` with 11
  small ones (1.6 MB).
- `tools/agent-merge.cjs finish` refuses a PLAN.md with more than one `# Plan`, or a merge result over 1.5 times its larger
  parent. Master has 3 such headings, so every `finish` refuses until the dedupe below is applied.
- `tools/plan-dedupe.ts` joins the copies. It does not lose a non-blank line. Entries edited in one copy stay as two lines.

| Input | Before | After |
|---|---|---|
| master `a71324fbe3` | 3.37 MB, 6087 lines | 1.80 MB, 3268 lines |
| `67906e6a75` | 17.06 MB, 31441 lines | 1.87 MB, 3530 lines |

Both: the set of distinct non-blank lines is the same before and after; a second run changes nothing.

By size and repeated lines, no other file of the attribute set (index, registry, ledger, builds, repros, selftest list) is affected.

## Apply (merger, and the Lenovo on `merge/clouding-join-1231`)
The merge that first brings this fix in does not use it yet. So: cherry-pick the fix commits, run
`node tools/harness/cleanup.ts gate` (sets the driver), `node tools/plan-dedupe.ts PLAN.md --write`, commit, then merge.
Run the dedupe again after merging any branch that still carries the copies.

## Static review
Driver change is limited to paths ending in `PLAN.md`; keyed JSON files take the old path. The guard only reads git objects.

## Pre-mortem
- A clone without the driver set, or a branch without this `.gitattributes`, still gets the whole-file conflict; the guard catches the result.
- The guard runs at `finish` only: a merge that is never finished is not checked.
- Two `## ` sections with the same title are joined by the dedupe.
