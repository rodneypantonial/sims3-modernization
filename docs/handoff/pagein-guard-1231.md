# pagein-guard-1231: a lot replayed before it was ready is marked

Branch `bugfix/pagein-hold-ledger-1231`. Built and tested offline (package sha256 3247fe39cc7f81ed), NOT RUN in game, build not registered, not pushed. Details: docs/51 §887.

## Guard
- `SgReplayUnbound` (CloudedSaveGuard.cs), first line of `CbDropArchTwins`: ensure state not ready at a replay: bad mark, `CbCheck.Unbound`, log line.
- Cleared: whole verdict at the judge; whole at a later save (`SgRefuseShort`); scripts arrived after a short verdict (`SgCeilingLate`, from `CbEnsureLate`).
- Never marked: a lot judged by count that already has its count and class census at the replay (`SgReplayWhole`).
- Kept: short, script-less, or born with another count or census (also gets one full copy per save name, soft notice, never refused; also when its entry goes at a save). A failed copy is retried at the next save or trip until a write of that name succeeded (join step below).
- Cost: one walk of the lot's ids per replay (the hold already does it every look), one bad.txt write per marked lot and one per clear. No native change.

## Open
- Refill and older-page rows are still not judged, so a ceiling mark on one stays until the game quits or later (mark is in bad.txt): the lot does not re-cloud. To judge them: a refill row needs a count taken at the refill (the row's is stale); an older page has its own count in native (`rc -21`), so `SgJudge` could clear the ceiling mark on `rc == 0`, but native never lets an older page prove a mark (`g_clOlderIn`).
- A lot already in with objects missing is not paged in again (its row ended): the mark only keeps its pages and copies the save first. No automatic repair.
- A born lot that lost one object and gained one of the same class is still not seen.
- A healthy born lot not whole at the replay, or with layer architecture twins still on it, whose start-ups make extra objects, stays marked.
- OPEN: no automatic repair of a lot already in and short.

## Tests
saveguard (8 new or changed mutants killed by hand), bornensure 42/42, cloudedsliced, cloudedlotjournal, cloudedcensus, savewiring, cloudedidentity: exit 0. saveaudit: the `g1-run` wiring row is updated to the line changed in 80d634932d.

## Log rows for a game run
- `save-guard: replay before ready lot=... unbound=N steps=M state=...` (expected: none, or each followed by a clear).
- `clouded: bad-lot mark lot=` then `clouded: bad-lot cleared lot=` for the same lot.
- `save-guard: replay check ... threw`, `save-guard: late judge ... threw`: none.

## Design only: avoid a short lot (not built)
Idea: when the hold ceiling ends with unbound objects, nothing is replayed yet and the page is still good. So page out without capture (drop the half-bound objects, keep the old page) and page in again, lot still hidden.
- A. Hold longer while hidden: raise the ceiling for unbound lots only (for example 60 to 600 steps) and keep `SpiFreeze` on. About 10 lines in `CheckHoldUnbound` plus its mutants. Helps late start-ups only; a start-up that never queues stays short.
- B. Put back out, page in again, once per lot: needs a native "abandon this page-in, keep the row and page" op that destroys the created objects without EA's save-side effects, id reuse for the second load, and a player-on-lot gate. About 150-300 lines, native and managed, plus a run.
- C. Repair a lot already in: find the missing ids in the page and create only those. Risk of objects twice, Sims standing on the spot, player edits undone. Largest, about 400 lines.
Recommendation: A first (smallest, no new data path), with a log of steps at bind to size the ceiling; B only if runs show lots that never bind.
Pre-mortem (A): player enters or saves while the lot is held (a save already forces the replay, so that path is unchanged); a longer hold keeps a lot invisible up to minutes; page-in queue starves behind held checks (see bugfix/pagein-starve-1231); unbound never ends and the old ceiling behaviour returns, only later; dead Sims and graves stay released longer.

## Join step (pagein-join-1231, 12-31)
- Review fixes (CloudedSaveGuard.cs `SgUnsureCopy` / `SgUnsureWritten`): a failed copy is marked for a name (`?name?`) only once EA's write returned 0 (called in CloudedSaveBarrier.cs); `?name?` is not a copy for the loaded-save fallback or `res == 2`; told flag is now `*` (a `!` in a save name was stripped). 2 new tests, 3 hand breaks fail them.
- Merged bugfix/pagein-hold-1231 262f71423c. Its `CbWbdStays` adds a fourth `CbScopeHousehold` site: saveguard shape count 3 to 4.
- Offline: saveguard, bornensure, cloudedsliced, cloudedlotjournal, savewiring, cloudedidentity, householdexempt exit 0. ts3fixes package (ref dir from the main checkout) sha256 ecf8959e6afbe9e1. NOT RUN in game.
- NOT RUN here: cloudedcensus on the joined head, hhaudit, saveaudit (check the last commit / rerun), ini and registry checks.

## Step 3 NOT BUILT (context cap): next agent
- Ini `[Clouded] UnboundHoldSteps=60` in native/ts3native/ts3native.ini, clamp 60..600; read in compaction.cpp next to `PreloadCap`, log it, answer it through UserDiag op 7 at lo `0x20200|bit` (bits 0-11 value, bit 12 answered), add the case in `CpOp` before the mode gate; managed reads it once like `PlCap()` (CloudedPreload.cs), default 60.
- `CloudedCore.CheckHoldUnbound` gets a `ceiling` argument (mutant strings above it name `kCheckMaxPasses`); household home lot and unknown household keep 60 (predicate as at CloudedBorn.cs `hhLot =`).
- After the hold, clamp `k.Passes` to `kCheckMaxPasses` so the wbd / after-replay waits (60 and 600 passes) stay as today.
- At CloudedBorn.cs hold line (`CheckHoldUnbound` call): keep last `ns` and the age at which it last dropped in `CbCheck`; log from `CbDropArchTwins` (every replay) for lots that had unbound objects: `clouded: hold end lot=0x<id> age=<n> lastbound=<n|-1> unbound=<n> ceiling=<n> keys=<up to 5 CbKeyOf>`.
- Class names are not available: a script-less object has no proxy. Log product keys (`CbKeyOf`).
