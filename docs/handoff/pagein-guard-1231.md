# pagein-guard-1231: a lot replayed before it was ready is marked

Branch `bugfix/pagein-hold-ledger-1231`. Built and tested offline (package sha256 3faf4dd670848d35), NOT RUN in game, build not registered, not pushed. Details: docs/51 §887.

## Guard
- `SgReplayUnbound` (CloudedSaveGuard.cs), first line of `CbDropArchTwins`: ensure state not ready at a replay: bad mark, `CbCheck.Unbound`, log line.
- Cleared: whole verdict at the judge; whole at a later save (`SgRefuseShort`); scripts arrived after a short verdict (`SgCeilingLate`, from `CbEnsureLate`).
- Kept: short, script-less, or born with another count or census (also gets one full copy per save name, soft notice, never refused).
- Cost: one walk of the lot's ids per replay (the hold already does it every look), one bad.txt write per marked lot and one per clear. No native change.

## Open
- Refill and older-page rows are still not judged, so a ceiling mark on one stays until the game quits or later (mark is in bad.txt): the lot does not re-cloud. To judge them: a refill row needs a count taken at the refill (the row's is stale); an older page has its own count in native (`rc -21`), so `SgJudge` could clear the ceiling mark on `rc == 0`, but native never lets an older page prove a mark (`g_clOlderIn`).
- A lot already in with objects missing is not paged in again (its row ended): the mark only keeps its pages and copies the save first. No automatic repair.
- A born lot that lost one object and gained one of the same class is still not seen.
- A healthy born lot whose start-ups made extra objects after a ceiling replay stays marked (census differs).

## Tests
saveguard (8 new or changed mutants killed by hand), bornensure 42/42, cloudedsliced, cloudedlotjournal, cloudedcensus, savewiring, cloudedidentity: exit 0. saveaudit: exit 1, one row `g1-run: wiring`, the same condition is false at f7c0857a02 (not caused here, not fixed).

## Log rows for a game run
- `save-guard: replay before ready lot=... unbound=N steps=M state=...` (expected: none, or each followed by a clear).
- `clouded: bad-lot mark lot=` then `clouded: bad-lot cleared lot=` for the same lot.
- `save-guard: replay check ... threw`, `save-guard: late judge ... threw`: none.
