# Handoff: release evidence gate (2026-12-20)

Built: `tools/release/evidence.ts` (--list, --check, --write-notes, --collect, --self-test), data in `docs/data/release-evidence/`, publish-public.ts release refusal (--yes), docs/RELEASE.md "Test evidence", ts3-release-wrapup skill.

## Open
- `v0.3.6-contributor.json` comes from branch docs/release-evidence-data-1220 (not on this branch yet; --check fails clearly without it).
- `v0.3.6-ours.json` is a collect of known queue names; the rc4b release queue name was not found (probe-out reads are blocked). Re-run `--collect` with the right names (`name=<tested build sha>` fills the stale check; without a sha the build is "unknown", shown not blocking).
- Verdict names are families ("fireclip"), switches are exact ids (kFireClipHh): map by hand in `<tag>-ours-map.json`; otherwise our PASS rows prove nothing for a switch.
- Unmapped-commit check is noisy (~2900 commits for v0.3.5..c3b4b3e957: code edited without naming a switch). Rodney decides how to bulk-ignore (`ignorePatterns`).
- Open proofs in `v0.3.6-open-proofs.json`: fire-save-half, privacyshoo-ea-rerun (rerun4 queue v036-ea-privacyshoo-rerun4-1220) stay open; savematrix-armwait-1220b recorded done from PR #3 comment 7884756750 (no build sha stated).
- `ranges.json` pins rel c3b4b3e957: move it when rc folds.
- acceptances.json is empty on purpose.
