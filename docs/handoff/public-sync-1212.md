# Public sync 2026-12-12: blocked on Linux CI

State: public PR https://github.com/rodneypantonial/sims3-modernization/pull/1060 (branch sync/20261212-*, from bugfix/public-strip-repro-gif-1212 head) is OPEN and BLOCKED. publish-public.ts stopped at `gh pr checks` ("a check failed"). Do NOT merge with --admin. Failed run: https://github.com/rodneypantonial/sims3-modernization/actions/runs/48945228474 (job `node`, "Compile and self-check every script"). native, native-ea169, native-retail167 passed.

Branch bugfix/public-strip-repro-gif-1212 adds two public-strip.json edit rules (docs/1006 `repro-gif` entry, selftest-pure.txt `repro-gif.ts TIMING` line). Dry runs passed. The master merge is still gated: its full `selftest-all.ts --timing` run (second attempt, `.selftest2.log` in the worktree) dies in the restart; the first run had 3 transient compile FAILs (cc-gen-script, cc-gen, cc-lot-gen) that pass when rerun alone, and a similar transient hit tools/harness/*.ts compile in the stripped clone once. Needs a fresh full run, then gate-check --base master, merge, agent-merge.cjs finish.

## Four Linux-only self-check failures (CI `node` job, ubuntu runner)
1. tools/harness/gate-check.ts --self-check: `a timed-out dry-run takes its grandchild along (pid N alive)`.
2. tools/harness/queue-wiring-selftest.ts --self-check: `FAIL pin: agentPackage game-copy/ts3agent.package.clouded-cost-1208z not reachable`, and `queue: regexCases /[/]Users[/][^<]/ does not match: path C:/Users/<user>/x`.
3. tools/harness/reap-watchers.ts --self-check: `norm msys`.
4. tools/proctree.ts --self-check: `timeout: grandchild must be gone after killTree of the child`.

Fix idea: make each test platform-aware (skip the Windows process-tree and msys-path cases on non-Windows, or fix the POSIX kill-tree) without weakening Windows runs. Then rerun the sync (`node tools/publish-public.ts sync --ref <ref> --message-file <f> --yes`, GH_TOKEN=$PERSONAL_GITHUB_TOKEN); it makes a new PR, close #1060 when the new one merges.

## CI log excerpt (no secrets)
```
2026-12-12T07:08:06.6000014Z   PASS    tools/tuned-gate-check.ts --self-check (1.4 s)
2026-12-12T07:08:25.7191999Z   FAIL    tools/harness/gate-check.ts --self-check (6.4 s)
2026-12-12T07:08:25.7204527Z       self-check FAILED: a timed-out dry-run takes its grandchild along (pid 10094 alive)
2026-12-12T07:08:27.7315647Z   FAIL    tools/harness/queue-wiring-selftest.ts --self-check (1.4 s)
2026-12-12T07:08:27.7348751Z           '    FAIL pin: agentPackage game-copy/ts3agent.package.clouded-cost-1208z not reachable from /home/runner/work/sims3-modernization/sims3-modernization\n' +
2026-12-12T07:08:27.7354866Z           '    for (const l of c.match            ) if (!r.test(l)) throw new Error(`${at}: regexCases /${re}/ does not match: ${l}`);\n' +
2026-12-12T07:08:27.7357944Z           'Error: queue: regexCases /[/]Users[/][^<]/ does not match: path C:/Users/<user>/x\n' +
2026-12-12T07:08:29.4910209Z   FAIL    tools/harness/reap-watchers.ts --self-check (0.2 s)
2026-12-12T07:08:29.4911237Z       runs self-check FAILED: norm msys
2026-12-12T07:09:21.7315752Z   FAIL    tools/proctree.ts --self-check (8.3 s)
2026-12-12T07:09:21.7317612Z       self-check FAILED: timeout: grandchild must be gone after killTree of the child
2026-12-12T07:09:29.8482052Z   NOT PASS FAIL tools/harness/gate-check.ts
2026-12-12T07:09:29.8482799Z   NOT PASS FAIL tools/harness/queue-wiring-selftest.ts
2026-12-12T07:09:29.8483538Z   NOT PASS FAIL tools/harness/reap-watchers.ts
2026-12-12T07:09:29.8484174Z   NOT PASS FAIL tools/proctree.ts
```
