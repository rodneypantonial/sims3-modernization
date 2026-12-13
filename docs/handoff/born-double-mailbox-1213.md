# Handoff: born-double-mailbox-1213 (branch `bugfix/born-double-mailbox-1213`, base 2807baf09)

Task: lots that come back with a second Mailbox / TrashcanOutside pair and then count as failed page-ins
(job sv-int1212e-matrix, build 1212e eed9f922e, dev PR #3 comments 7673545563, 7673182061, 7673551952).
The job's log is on the other machine; only the quoted lines were available here.

## Findings (step 1, static)

1. **The doubling step** [verified, source]. `CbFinish` (CloudedBorn.cs) called `lot.EnsureLotObjects()` on every finished
   check. `CloudedCore.CheckReady` answers true at `kCheckMaxPasses` (60) whatever the lot's state, and the save paths
   (`CbSaveFlush`, `RcSaveFinish`) end a check without asking at all. EA's `EnsureLotObjects` counts with the lot query, which
   lists only objects whose script has started, so it makes a new pair next to a mailbox it cannot see.
2. **passes=61 is not the special part in 1212e** [verified, git]. eed9f922e does not hold be953b006 (`CbStarted`, docs/370
   sec. 231): its ready test compared the lot query with the full native list, so any lot with a script-less object ran to the
   cap (sec. 231: 1174 of 2185 born page-ins did). The special part is the empty census after 61 passes.
3. **Why the census stays empty** [inferred, same signature as docs/370 sec. 189 (1209f): `objects=4/2`, saved Mailbox and
   trash can present as native objects with no script, twins with fresh ids]. The 7 lots are save-load deferred rows (mark
   census e0d1208f, 2 objects, "mark classes not in this session" = no mark in a loaded save). Their scripts never started
   because they were never bound, not because the clock was paused: `CbTask` runs on the same script tick that starts scripts,
   and the smoke settled at passes=4 on the same build.
   - [verified, source] `EndLoadHook`: `DeferLoadNow` failed for all 10 lots; a row that fails keeps `CL_SLDEF`
     (`ClRowEnds`), then EA's `EndLoadObjects` post-loads and disposes the reader. Nothing stops a later `CbPageIn` of such a
     row: `CslRestore` is a no-op without a held reader, the native bind (host +0xEC) finds no reader, and the objects load
     without a script.
   - Not known without the log: the rc of the 10 load-now failures and whether the line ended "(hold refused)" or "(list for
     another game or clock, or switch off)". Lines needed: `clouded: in lot=`, `clouded: saveload in lot=... bound`,
     `cloudedsaveload: load-now`, `clouded: saveload defer`.
4. **rc=-22 first** [verified, source]: -22 is managed, = native -21 with the row still in the set, i.e. the load gave 0
   objects. Why 0 objects on the first try and 2 on the retry: not known without the log.
5. **Age**: the unconditional `EnsureLotObjects` at the cap exists since the check was introduced (docs/370 sec. 14,
   2026-12-04); the deferred-row path without a reader since save-load deferral (sec. 10.2). Not new in 1212e.

## Plan

- `EnsureLotObjects` behind a three-state gate (ready / scripts pending / script-less objects); held lots stay loaded, are
  judged again each step and before a save, and refuse a re-cloud.
- Detection lines for a deferred row paged in without its reader and for a load-now that leaves rows.
- Model-world selftest `tools/selftest/bornensure` with mutants; queue draft for this laptop.

## Done / left

- [x] findings written
- [ ] gate + selftest
- [ ] compile EA 1.69 + Steam 1.67
- [ ] docs/370 section, PLAN.md, docs/51, queue draft
