# Public main sync, 2026-12-19 (prepared, not pushed)

- Branch `bugfix/public-sync-1219` = master 26385768b8 plus one strip-list change: the path guard in `tools/public-strip.json` now allows `.claude/hooks/selftest-scope-guard.ts`. Public `AGENTS.md`, `.claude/settings.json` and `tools/selftest-all.ts` refer to that hook.
- Control: master 277e041fef (last sync), stripped and scrubbed, equals public main 6ba5c018b9 exactly, so no direct public commit is missing from it.
- Do not push before Rodney's go on the content. `publish-public.ts` runs `selftest-all.ts --ci` before a push, also in a dry run.
- The clouding candidate 1990709c5c does not pass the strip yet: at least one stale rule (`tools/selftest-pure.txt`, repro-gif line).
