# fold-bindcheck-1222: native review findings of the clouding fold

Branch `bugfix/fold-bindcheck-1222` from `merge/clouding-fold-1221` @452f90531f. All five items are done in the code; nothing was run in the game.

| # | Status | What changed |
|---|---|---|
| 1 | done | `ClBindRows` returns a separate count `*want` (`g_clBoundW`) of the rows that had to bind. `ClLoadNowRc` compares the bound rows with it, never with the capped `g_clBound` list. The log line "bound N of M" now has M = `*want`. |
| 2 | done | `ClSnapApply` ignores a copy job whose source, size or time is not the one of this load. |
| 3 | done, no own test | The defer branch calls `ClLqPub`. |
| 4 | done | `g_clOmitN` is cleared in `ClQuitImpl`. |
| 5 | done | `ClCarryFileRes` reads only through `ClSnapHeld` (snapshot of this load, size and time as pinned). `ClSnapTake` deletes a leftover file first. |

## Item 1: which rows count
- [verified, disassembly 1.67] Bind `0xD7EC50` returns 0 when the id still has a script handle (maps host +0x1658 and +0x1678, tests `0xD7EC97` and `0xD7ECC3`), when managed `BindLoadedObject` throws or returns false, and when the post-load call throws or returns null.
- [verified, decompiled script] `BindLoadedObject` returns false when the saved script is null, for example when the class belongs to a removed mod.
- Counted, so one failure gives -24: a refused row whose id had a handle before the bind. The saved script exists and would be lost.
- Not counted, as EA leaves them unbound too: object gone, no component, component +0x20, saved script null, bind or post-load that throws.
- A lot with objects but 0 counted rows still gives -24, as before. A lot whose only script rows are all null is therefore still refused.
- [inferred] The two map offsets are the same on EA 1.69; other native code already uses +0x1658 there without a build test.

## The caller on -24 (read in code, no change needed)
- `ClRowEnds(-24)` is false: `ClDoneImpl` keeps the row, its defer mark and its reserved ids. The save's .nhd is only read, never rewritten or dropped.
- `CslLoadNowLeft` finds saved objects on the lot and calls `SgNoScript`: the lot is not loaded a second time, the next save is refused once, and later saves go on after a full copy.

## Checks
Native selftest-only build with all five items: ok. `hook-sites --check`: exit 0. The commits were split afterwards, so the states between them were not built. Not run: full selftest, gate, mutants, managed selftests (no managed code changed), game. No counter used, no build registered.

## Left
- `ClLoadNowRc` is used only by load-now. A deferred page-in later in play (`ClPageInEnd`) and `ClExportPageIn` do not compare bound with wanted rows; whether the managed class check catches that was not traced. `ClExportPageIn` belongs to bugfix/fold-manifest-1222.
- `g_clBound` holds 8192 indexes. Of a larger lot the rest gets no `PersistPostLoad` from ts3fixes (`CslAfterPageIn`).
- PLAN.md, docs/51 and the fix ledger are not updated; the fold has to do that.

## Pre-mortem
- A bind that throws for our own reason (a wrong index) counts as "EA leaves it" and only the later managed checks can see it.
- A stale snapshot job leaves its file on disk until the next snapshot; nothing reads it.
