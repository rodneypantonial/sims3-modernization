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
  parent. It reads blobs with a 512 MB buffer (the 1 MB default threw ENOBUFS, which was read as "no file" and passed);
  only a missing PLAN.md counts as empty, any other git error stops `finish`.
- Master has 3 such headings, so once the guard works every `finish` refuses until master's PLAN.md is deduped: the fix and
  the dedupe land together.
- `tools/plan-dedupe.ts` joins the copies by whole blocks (paragraph, list or `**` entry, table row, fenced code,
  sub-heading) as a common supersequence: both copies keep their order, repeats inside one copy stay, an edited entry keeps
  both versions next to each other. It loses no distinct non-blank line. A block of 60 characters or more that only moved is
  not added again.

| Input | Before | After |
|---|---|---|
| master `a71324fbe3` | 3.37 MB, 6087 lines | 1.80 MB, 3134 lines |
| `67906e6a75` | 17.06 MB, 31441 lines | 1.87 MB, 3403 lines |

Both: 2473 / 2683 distinct non-blank lines before and after, 4 fence lines, one `# Plan`, no line repeats less often than
inside one copy of the input; a second run changes nothing.

By size and repeated lines, no other file of the attribute set (index, registry, ledger, builds, repros, selftest list) is affected.

## Apply (merger, and the Lenovo on `merge/clouding-join-1231`)
The merge that first brings this fix in does not use it yet.

On the joined branch:
1. `git fetch dev`, then `git cherry-pick a71324fbe3..dev/bugfix/plan-merge-doubling-1231`. On joined head `4a7236af2c` it
   stops on a `docs/index.md` conflict: keep both lines, `git add docs/index.md`, `git cherry-pick --continue`.
2. `git config merge.keyed-json.driver "node tools/merge-driver.ts %O %A %B %P"`.
3. Run `node tools/plan-dedupe.ts PLAN.md --write` once. Check that there is one `# Plan` heading and that a second run
   changes nothing. Then `git add PLAN.md` and commit.

Way back: before the commit, `git checkout HEAD -- PLAN.md`; after it, `git revert <dedupe sha>`.

Master:
- Do not merge the fix branch to master on its own, and do not dedupe master separately. Master gets the fix and the deduped
  `PLAN.md` together when the joined branch, which carries both, is merged into it.
- Whoever does that merge checks that `finish` accepts it: not yet tried on the real repo. The branch
  `bugfix/plan-merge-doubling-1231` itself will count as "not merged" after the cherry-pick (inferred); do not run `finish`
  for it.

Limits:
- The 1.5 times size check runs only when HEAD is the merge commit. A later commit or a fast-forward skips it (the heading
  check still runs).
- `finish` has not yet been run on the real repo.
- Entries that differ slightly between copies keep both versions.
- `PLAN.md` gets its entry for this change with or after the dedupe.

Run the dedupe again after merging any branch that still carries the copies.
The joined branch's PLAN.md is CRLF: with `eol=lf` it may show as modified until it is deduped.

## Static review
Driver change is limited to paths ending in `PLAN.md`; keyed JSON files take the old path. The guard only reads git objects.

## Pre-mortem
- A clone without the driver set, or a branch without this `.gitattributes`, still gets the whole-file conflict; the guard catches the result.
- The guard runs at `finish` only: a merge that is never finished is not checked.
- The nth `## X` of one copy is joined with the nth `## X` of another: sections reordered under one title could pair wrongly
  (no line lost).
- A short block that moved between copies can appear twice; an edited multi-line entry repeats its unchanged lines.
