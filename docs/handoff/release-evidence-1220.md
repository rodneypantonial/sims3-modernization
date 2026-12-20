# Handoff: release evidence gate (2026-12-20)

Stopped at the context limit. Only the switch lister works. There is no evidence check, no notes writer and no release gate yet.

## Done
- `tools/release/evidence.ts --list v0.3.5 c3b4b3e957` and `--self-test`. Not registered in `tools/selftest-all.ts` beyond its automatic `--self-test` discovery (check `tools/selftest-inputs.json`).
- `docs/data/release-evidence/v0.3.6-contributor-raw.json`: unreviewed parse of the PR texts (forced off/on probes, natural-play counters).

## Findings
- Default diff v0.3.5 to c3b4b3e957: 263 new tunables (37 off), 64 flipped on, 1 new ini key (`[Cleanup] RetiredModules`).
- The diff misses PR #1178 (`kBuffGridTick`, `kBuffGridReuse`: code changed, default did not). Add switches named in the CHANGELOG section.
- Our verdicts (`verdict.ts <queue> --json`, read in the main checkout): rc4b release queue 6 PASS, 1 FAIL (smoke), 1 HOLLOW (npcstall venue); its rerun queue reads as 2 VOID there, so the notes' "both PASS on a rerun" is not confirmed. Save matrix: SV and IP PASS, BP FAIL. `v036-fireclip-rounds-1220`: 2 PASS. `v036-riskfixes-1220`: HOLLOW. EA queues: VOID (no row on this machine).
- Contributor forced probes mostly use `path=helper`: they call the fix's decision step, not the whole situation. Say so in the notes.
- Contributor reports with an N/A probe: couchpotatojog, evilfirelaugh, vampcuretrait, studybuffbonus. Of these evilfirelaugh and studybuffbonus ship on.
- #1106 (lifetime wishes): a soak with all counters at 0, so not shown acting.
- Contributor evidence is on "my all-fixes test build"; no commit was found, so it is "build unknown".
- The probes name the base switch. Household twins (`...Hh`) need their own status.

## Next
1. Hand check PRs #1003, #1021, #1048, #1086, #1115-#1128, #1174, #1178 and #1085-#1090: the parser reads only the two fixed formats; other in-game claims in the text are missed. A missing row does not mean "no evidence".
2. Reviewed data file per switch; ours from `verdict.ts --json` plus the queue's pinned builds and `docs/data/builds.json`. Never read queue rows directly (log guard).
3. Staleness: `git diff <tested commit> <release>` on source files that name `Instantiator.<kX>`; unknown commit = "build unknown".
4. `--check`, `--write-notes`, the `publish-public.ts` release refusal, RELEASE.md, skill and agent file.
5. Branch from c3b4b3e957 with the corrected Tested text; keep fire save fix, privacyshoo and savematrix open.
