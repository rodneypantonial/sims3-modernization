# docs/1022: builds and facts for Redemptor's branches (dev CI + Alienware Sandbox + REA facts), 2026-12-16

Question: Redemptor works without a Windows machine, without the game and without EA's assemblies. How do its `redemptor/*` branches get (A) a ts3native compile and `selftest.exe`, (B) a ts3fixes build for Steam and EA plus `selftest-all`, and (C) static facts from the analysis projects, without anything from a branch running on a laptop outside an isolated box, and without the game losing its machine? Status: tools coded with self-checks and mutation runs on Linux; nothing has run on Windows yet; the workflow is written but held (not pushed) until the maintainer agrees to the Actions minutes. Branch `redemptor/ci-build-1216`, base `release/v035-final-7` (de041d1da). Switch state: no game code, no ini or switch changes.

Labels: `[verified]` = read in the files or run here (Linux); `[inferred]` = reasoned, not run; `[not run on Windows]` = coded and self-checked on Linux with fakes only.

## 1. Threat model
A `redemptor/*` branch is written by an agent that reads PR comments, docs and logs; treat its content as untrusted.

What a bad branch could try, and what stops it:
- Run code on the laptop: the branch's tree is only exported with `git archive` from a bare mirror (never checked out, no hooks, no filters run) and runs only inside Windows Sandbox (`tools/ci/mod-poller.ts`, `treeCheck`: symlinks and submodules refused, 1 GB cap) `[verified]` (self-check). The poller, `sandbox-run.ts` and `Facts.java` come from the laptop's own pinned install (§6 step 3), not from the branch `[verified]` (mod-poller.ts stage copy from `selfDir`).
- Reach the network or steal the token: the Sandbox has `<Networking>Disable</Networking>`, no vGPU, clipboard, printer, audio or video, `ProtectedClient` on (`wsbXml`) `[verified]` (self-check). The token file must not be under any mapped folder (`mapsProblem`) `[verified]`. The token goes to git only through `GIT_CONFIG_*` environment variables (never a command line or a file in the mirror) `[verified]` (`gitAuthEnv`).
- Write to EA's reference assemblies or the tools: every map but `C:\ci\out` is read-only (`sandboxMaps`, `mapsProblem` refuses a writable one) `[verified]`.
- Lie in its result: it can. `result.json` is written inside the Sandbox by code that runs next to the branch's code. The poller parses it as untrusted (64 KB cap, exact keys, numbers in range, the sha must match, at most 20 failing lines of 400 characters, each passed through `safeLine`) `[verified]` (`parseResult`, self-check + 17/17 mutants killed). So a branch can make its own build look green; it cannot make another sha look green, break out of the comment's code fence, mention people (`@` becomes `(at)`), or carry long encoded blobs (runs of 40+ base64-like characters become `<blob>`).
- Leak EA material through the comment: residual risk about 8 KB per run (20 lines of 400 characters), shaped as text lines. A branch that prints EA strings into its failing lines could carry some out. Accepted for now; open question 6.
- Take the machine from the game: game first (§3 B rule 1).
- Ask for code through REA: requests are fixed query types with strict argument patterns; the answer is checked per column and a second filter withholds anything code-like (§5) `[verified]` (rea-runner self-check, 13/13 mutants killed).

## 2. How ts3fixes is built today (read, not run here)
`node tools/setup/build-fixes.ts` with `TS3_REF_DIR` (reference assemblies, default `game-copy/assemblies`), `TS3_BUILD_DIR` (default `build/`) and `TS3_CSC` (default the .NET Framework 4 `csc.exe`) `[verified]` (tools/setup/build-fixes.ts). It needs ten reference DLLs (mscorlib, System, System.Xml, ScriptCore, SimIFace, Sims3Metadata, Sims3GameplaySystems, Sims3GameplayObjects, Sims3StoreObjects, UI) and runs `tools/static/check-live-map.ts` and `refs-resolve-check.ts` first. The EA build is the same call with the EA 1.69 assemblies (`game-copy/assemblies-ea169`, docs/235). Output: `ts3fixes.package` `[verified]`. The mod does not build on this Linux host `[not compiled]`.

## 3. Designs

### A. ts3native on the dev repo's Actions (`.github/workflows/dev-native.yml`, held)
- Triggers: push to `redemptor/**` touching `native/**`, `tools/ea-ini.ts`, `tools/addr-codemod.ts`, `tools/ini-sections.json`, `tools/ci/native-result.ts` or the workflow itself; plus `workflow_dispatch`. `concurrency: dev-native-<ref>`, cancel in progress. `permissions: contents: read`. Each job runs only when the repository is private (`github.event.repository.private`), so a public copy never spends or runs it.
- Jobs: the three Windows jobs of `build.yml` (`native`, `native-retail167`, `native-ea169`) with the same build steps, the build log kept, and an `if: always()` step that runs `node tools/ci/native-result.ts --write` (one `::notice` annotation with a small fixed JSON: job, sha, PASS/FAIL, the `selftest ok` line or the first error line) and uploads the `.asi`, `.ini`, `.map` and `result.json` (7 days). `build.yml` is unchanged.
- Reading results without a browser: `node tools/ci/native-result.ts <sha>` (gh CLI or `GH_TOKEN`) lists the newest dev-native run for that sha, one line per job, from the annotation (parsed as untrusted: 1 KB cap, exact keys) `[verified]` live against `build.yml` run 49199032572 with `--workflow build.yml`.
- Cost `[inferred]`: recent `build.yml` jobs took native ~5:00, native-ea169 ~1:16, native-retail167 ~0:47 (runs 49199032572, 49189287644) `[verified]`. With setup-node and the upload added, about 9-10 runner minutes per run (each job rounded up to the minute), and Windows minutes count twice on a private repo, so about 18-20 billed minutes per push that touches the paths. A Free plan's 2,000 minutes a month is about 100 runs; Pro's 3,000 about 150.

### B. ts3fixes on the Alienware, in Windows Sandbox (`tools/ci/mod-poller.ts`, `sandbox-run.ts`, `ci-common.ts`, `preflight.ts`)
One scheduled tick every 5 minutes (`mod-poller.ts tick`):
1. Off switch: `probe-out/ci/off` present, stop. A tick lock (`probe-out/ci/tick.lock` with pid) keeps one tick at a time.
2. Game first: `busyNow` = the harness's own `busyReasons` (job-running, chain-run.lock, main.lock under 30 min, chains, queue.ts, TS3W.exe) plus hold, `night-chain.lock`, backlog items, the apex marker and its node process, TS3.exe and Sims3Launcher.exe, the selftest TIMING lock, any running Sandbox, and optional allowed UTC hours `[verified]` (self-check; the harness modules ran for real in the Linux dry run). Checked before the start and every 15 s during the run: game work that starts mid-run stops the Sandbox at once, with no comment, and the sha is retried later.
3. Rate: at most `runsPerHour` starts in any 60 minutes (proposed N = 2; config range 1-4). One Sandbox at a time; hard timeout `timeoutMin` (≤ 30); output cap 512 MB.
4. Heads: depth-1 fetch of `refs/heads/redemptor/*` into a bare mirror (`probe-out/ci/mirror.git`), newest first; a sha already done is skipped.
5. Export (tree check, `git archive`, `tar`) to `probe-out/ci/runs/<sha12>/src`; `stage/` gets the install's own `sandbox-run.ts` and a fixed `run.cmd`; `run.wsb` maps `src`, `stage`, tools (portable node 22.18 + git) and the Steam and EA reference folders read-only and only `out` writable.
6. Inside (`sandbox-run.ts`, standalone): copy the source to `C:\work\src`, junction `game-copy\assemblies` to the Steam refs (for LOCAL_ONLY self-checks), build Steam then EA with `TS3_REF_DIR` / `TS3_BUILD_DIR` (a missing EA ref folder = SKIP; exit 0 without a package = FAIL), `selftest-all --no-lock --defer-timing`, then logs, `result.json` and last `done.flag`; `shutdown`.
7. One comment on PR #3 per head sha, headed **From Alienware build**: Steam, EA and selftest verdicts, package sha256, the failing lines. PASS needs Steam PASS, EA not FAIL, selftest ran with 0 FAIL and 0 TIMEOUT. A run that never started (3 times) or a refused tree gets a FAIL comment; an aborted run (game started) gets none. A failed post is kept and retried.
8. Cleanup deletes only under `probe-out/ci/runs`.

Sandbox tool: classic `WindowsSandbox.exe <file.wsb>` (Windows 10/11 Pro, built in), because it is on every supported build and takes the whole configuration in one file; the newer `wsb` CLI (Windows 11 24H2) is the fallback if a scheduled task cannot start the classic one (open question 1). Per-run cost `[inferred]`: Sandbox boot ~1 min, copying ~250 MB of source, two builds of ~1-2 min each, selftest-all ~4-6 min (the CI node job takes 3:23-4:12 `[verified]`): about 10 minutes and up to the configured memory (8 GB default). At N = 2 that is at most ~20 minutes of each hour, and only while the machine is idle.

### C. REA facts (`tools/ci/rea-runner.ts`, `tools/ghidra/Facts.java`): §5.

## 4. Pre-mortem
1. The scheduled task cannot start Sandbox under a non-interactive low-rights user. The poller then reports `no-start` 3 times and a FAIL comment says so; fallback: run the task only when that user is logged on, or `wsb` CLI.
2. Sandbox process names differ by build, so the stop or the busy check misses one: `SANDBOX_PROC` covers WindowsSandbox, -Client, -RemoteSession, -Server and wsb `[inferred]`; preflight lists what it sees.
3. csc is missing inside the Sandbox. It uses the host's OS image, so the .NET Framework 4 csc should be there `[inferred]`; a missing one shows as a build FAIL line `build-fixes exit`.
4. A branch makes its own run look green. Expected (§1): the comment's numbers are what the run reported, and the run shares the Sandbox with that branch's code, so a green from a branch nobody reviewed proves nothing. Cross-check: the package sha256 can be rebuilt by any laptop agent.
5. Game work starts in the middle: the 15 s check stops the Sandbox; the sha is not marked done.
6. The mirror grows: depth-1 fetches only; prune is a manual step (open question 8).
7. A request makes Ghidra slow: one request per tick, 15 min timeout, the busy guard, and the Ghidra project opened `-readOnly`.
8. The REA post-filter lets code through: two layers (per-column patterns, then the code-like filter); a miss would be a short fact-shaped line.

## 5. REA facts
A request is a file on a redemptor branch, `tools/ci/rea-requests/<id>.json`, read from the mirror with `git cat-file` (never checked out). Files, not PR comments: tied to a sha, written only by people who can push, no comment parsing, and the poller's mirror already sees them. One comment per request id and content hash.

<!-- docs-code: ok -->
```json
{ "id": "callers-4e69d0", "queries": [
  { "type": "callers", "edition": "steam167", "args": ["0x004E69D0"] },
  { "type": "bytes-hash", "edition": "ea169", "args": ["0x004E69D0", "16"] },
  { "type": "il-callers", "edition": "steam167", "args": ["Sims3.Gameplay.Actors.Sim::get_IsSelectable"] } ] }
```

Query types (1-10 per request; editions steam167, ea169, retail167): `xrefs <addr|symbol>`, `callers <addr>`, `callees <addr>`, `function-bounds <addr>`, `string-refs <text>` (3-64 plain characters), `bytes-hash <addr> <len ≤ 4096>` (FNV-1a 32, as `tools/port-fingerprints.ts`), `il-members <type>`, `il-callers <method>`. Addresses `0x` + 1-8 hex digits in 0x00400000-0x03FFFFFF. Native types run `Facts.java` once per request and edition (`analyzeHeadless <project> <name> -process <program> -noanalysis -readOnly -postScript Facts.java <q> <o>`, 15 min timeout); request values go only into the query file, never the command line. `il-*` read the managed call-graph index of `tools/managed-callgraph.ts`. Answers: addresses, names, reference types, counts, signatures and hashes, at most 200 rows (50 shown); a row with an unexpected field is withheld and counted; a query whose rows look like code (braces, statements, assignments, casts, IL opcodes, x86 with operands, byte dumps) is answered `redacted: needs a laptop agent`. An edition with no project here: ea169 `needs Lenovo`, others `not available here`.

## 6. Install on the Alienware (maintainer steps; nothing here was run)
1. `node tools/ci/preflight.ts --config <CI_HOME>\config.json` must print no FAIL (edition Pro/Enterprise/Education, build ≥ 19041, Sandbox feature, virtualization, 15 GB free, portable node ≥ 22.18 and git in `<TOOLS_DIR>`, csc, tar, both reference folders, Ghidra and projects if REA is wanted, the queue folder, the token shape, the maps, not elevated).
2. A local standard user (no admin) for the task. It needs read on the reference folders, `<TOOLS_DIR>` and `<CI_HOME>`, write on `probe-out/ci` only, and read on the token file, which lives outside every mapped folder (for example `<CI_HOME>\secret\token`). Token: fine-grained, the dev repo only, Contents read and Pull requests / Issues write (to comment).
3. `<CI_HOME>`: a detached worktree of the dev repo at a reviewed sha (`git worktree add --detach <CI_HOME> <sha>`), updated only by the maintainer. The task runs the tools from there, so no branch content runs outside the Sandbox; its `probe-out/ci` resolves to the main checkout's.
4. `config.json` in `probe-out/ci`: `repo`, `pr` (3), `steamRefDir` (`<STEAM_REF_DIR>`), `eaRefDir` (`<EA_REF_DIR>`), `toolsDir`, `tokenFile`, `runsPerHour` 2, `timeoutMin` 30, optional `allowedUtcHours`, optional `rea {headless, editions{steam167: {project, name, program, managedIndex}}}`.
5. Scheduled task every 5 minutes as that user, "do not start a new instance": `<TOOLS_DIR>\node\node.exe <CI_HOME>\tools\ci\mod-poller.ts tick`, then `... rea-runner.ts tick`.
6. First run by hand: `mod-poller.ts --dry-run --config <file>` prints the wsb, run.cmd and a sample comment, and starts, posts and deletes nothing `[verified]` on Linux.

Off: create `probe-out/ci/off` (any content), or disable the scheduled task. `mod-poller.ts status` shows state.

## 6b. PR #3 watcher on any laptop
`tools/ci/pr3-watch.ts` polls PR #3 of the dev repo every 30 min and logs comments aimed at one laptop (its name and aliases, see `HOST_ALIASES`; the laptop's own claim/release and "From <name> build" posts are skipped) to `probe-out/ci/pr3-watch.log` and `pr3-inbox.jsonl`, with a toast. The session-start hook `.claude/hooks/pr3-news.ts` reads the inbox. Windows only for now (Task Scheduler); needs `PERSONAL_GITHUB_TOKEN` as a user env var (never printed).
- Install (idempotent; copies the script to `C:\ts3ci\pr3-watch`, task `ts3-pr3-watch`, one test run): `node tools/ci/pr3-watch.ts --install --host <name>` (for example `lenovo`, `alienware`). `--host` may be left out when `probe-out/ci/config.json` has `"host"`.
- Check: `node tools/ci/pr3-watch.ts --status` (task state, last run and result, last log line).
- Monitor (main agent; re-arm when it ends, Monitor caps at 30 min): `node tools/harness/watch.ts probe-out/ci/pr3-watch.log --match "PR3" --timeout 1790`
- Uninstall: `node tools/ci/pr3-watch.ts --uninstall` (state and log stay).
- Static review (PR #3 watcher, 2026-12-17): read-only polling of the dev repo comments, writes only its own output and state under `probe-out/ci/`; no game, save or ini touch; the scheduled task runs at user level; the main-session Monitor allowance in the orchestrator guard covers only that output. Pre-mortem: a stuck task or a rate limit shows as a stale last line in `--status`, never as a wrong verdict.

## 7. Open questions
1. Can Sandbox start from a scheduled task under a separate, non-interactive low-rights user? `[inferred]` maybe not; fallback `wsb` CLI or logged-on only.
2. Sandbox process names on the Alienware's build (preflight shows them).
3. Is csc usable inside the Sandbox? `[inferred]` yes.
4. Does Ghidra `-readOnly` work while the same project is open in the GUI on the Alienware?
5. Use REA's own CLI instead of Ghidra + the managed index? This uses the latter because both exist in the repo today.
6. Is ~8 KB of failing lines per run acceptable as residual EA exposure, or should failing lines be file:line only?
7. Should the public strip exclude `dev-native.yml` and `tools/ci/`?
8. N = 2 runs per hour and allowed hours: Rodney to confirm. Mirror prune schedule.
9. Token scope as in §6 step 2.
10. An ea169 Ghidra project for REA (today: "needs Lenovo").

## 8. Checks (Linux)
Self-checks of all six tools pass under `selftest-all --only 'tools/ci/*.ts'` (PURE-TRAP: the clock trap ran clean) `[verified]`. Mutation runs (`tools/harness/run-mutants.ts`): ci-common 17/17, mod-poller 13/13, rea-runner 13/13, sandbox-run 7/7, native-result 6/6, preflight 6/6 killed, 0 survived `[verified]`. `Facts.java` compiled against hand-written API stubs only, not against Ghidra `[not compiled]`.
