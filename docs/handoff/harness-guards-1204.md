# Harness guards 2026-12-04 (branch `bugfix/harness-guards-1204`)

Asked by Rodney after the 12-04 queue mistakes. Guard 1 is done and committed; guards 2-5 are open (context stop).

## Done: guard 1, preflight switch gates + read-back numbers (`tools/harness/preflight.ts`)
- boundless-atlas PRs #83 and #84 (merged): `tools/log-formats.ts` records per native format `gate` (enclosing if/while conjuncts, earlier `if (!X || ...) return`) and `fn`, and per manifest `switches` (globals read with GetPrivateProfileIntW) with `selfCalls` (functions a non-quiet self-check calls after forcing the switch on).
- preflight: a required atlas.log rule whose every matching manifest format is gated off by the job's `extraAsi.ini` (absent key = code default) = FAIL; one-way-only formats (`oneWay` conjunct) in a job whose repro/run steps only run `rebase dx dz` round trips = FAIL. Self-check reachable or unknown conditions = WARN, never FAIL. Manifests without gates (builds before #83) get gates from the newest Atlas log-formats.ts run over the build commit (`git fetch` the Atlas repo first; cached in tmpdir per commit + tool hash). ts3native.log: no manifest, one WARN per job.
- Read-back numbers: a required rule with a literal `native version N` is compared with `#define RB_VERSION` in `native/atlas/rebase.cpp` at the build commit (manifest / asi / package stamp) = FAIL on mismatch (the R0 smoke: rule 26, build 28).
- Bug fixed on the way: manifest formats' `regex` is the whole line, but preflight prefixed it with `prefix` again, so no rule ever matched a manifest format and every rule fell back to "joins at run time" WARN. Now they match: expect fewer WARNs and possibly new, real FAILs on current queues.
- Finding: on the UH-5/6/7 case (atlas-main-1204r, commit 6942e8a) the result is WARN, not FAIL: the Atlas self-checks (not g_quiet) set g_uhScene/g_uhFx/g_uhRoute = 1 and call Slice / UhFxApply / UhGate, which log those lines, so a boot self-check line could satisfy the rule (a hollow pass). Same for `task locals: shifted` (TlCommit). If boot self-check lines are known not to reach atlas.log, tighten in preflight `gateState` (selfCalls -> off).
- Self-check: fixtures + mutation (gateLevel disabled -> "switch off in the job ini" assertion; version check forced OK -> "stale read-back number"), regex cases for COND_RE, ONEWAY_RE, VERSION_RE.

## Open: guards 2-5 (next agent, same branch)
2. `chain.ts start`: refuse an existing state file (ended/stopped too) unless `--replace`; `--replace` stops a still-WAITING chain of that name (no queue `run`: refuse otherwise) by its pid tree (`killPid` = taskkill /T). `chain.ts stop <name>`: kill every live `node ... chain.ts run <name>` (track.ts `realProcs()` + the `nodeChains` regex in `classify`), not only the state pid. Self-test with a fake process list; mutation.
3. `queue.ts`: `mkdirSync(dirname(dest), { recursive: true })` before every copyFileSync into the queue root (the `build\ts3agent.package` ENOENT); `preflightProblems` (queue.ts ~1637) also checks every copy source exists (agentPackage, fixesPackage, modSet files...). Self-test + mutation.
4. `chain.ts start`: print `preflight <queue> ...` / `ok (<s> s)` per queue while arming; doc in AGENTS.md / CONTRIBUTING.md / .claude/skills/ts3-night-run: arming takes minutes (about 1 min per queue), never wrap it in `timeout 60`.
5. `track.ts status --chains-verbose`: every live `chain.ts run` process with name, pid, `--after` and state file (from probe-out/queue/chain-<name>.json), flag DUPLICATE (two pids, one name) and STRAY (pid not the state file's pid). Self-check with fake procs.
Then `node tools/selftest-all.ts` 0 FAIL, PLAN.md, merge with tools/agent-merge.cjs only in a gap (track.ts status: no job, no game).

## Update (second agent): guards 2-5 + publish done, merge pending
- 2 chain.ts armCheck/runProcs/stopTargets (+ --replace); 3 queue.ts copyInto + modSet preflight, preflight.ts copySources FAIL; 4 armPreflight progress, docs; 5 track.ts chainProcLines + publish line; 6 tools/harness/publish-bg.ts (detached, lock + pending, publish-last.json).
- Guard 1 corrections: bare d+/s+/w+ required rule = FAIL (BARE_CLASS_RE); self-check-only reachability now = off (only a `self-check` format keeps WARN). Not done: FAIL for a rule matching no regexCase.
- Open: merge via tools/agent-merge.cjs in a gap (track.ts status: no job/game).
