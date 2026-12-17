# Handoff: feature/ci-multi-host-1217 (CI builder + test requests on any laptop)

Base ci/r7-poller-fixes-1216 @ aadcf49ab1. Worktree ../s3-ci-multi-host-1217.

## Done (self-checks pass: ci-common, claims, test-request, mod-poller, rea-runner, preflight, sandbox-run, native-result, sandbox-launcher)
- ci-common.ts: config keys host, prefixes, requestTimeoutHours (default 24), claimAuthors; hostOf, prefixOk, configWarnings; listComments; buildComment/REA header carry the host.
- claims.ts (new): claim/release markers, owner() replay (earliest trusted claim wins), claim(), release(), trustedOf(); self-check + mutants.
- test-request.ts: queue-level `host` ("any" or name), claim before staging, 'retry' on API failure, expirePending, release on reject and failed approve, host in notes.
- mod-poller.ts: heads filtered by prefixes, reqRetry state, expiry + retry each tick, host in comments, claim/release wired in realEnv, config warnings in poller.log.
- rea-runner.ts: prefix filter + host in header.

## Open
1. Run mutants: `node tools/harness/run-mutants.ts` on claims.ts, test-request.ts, ci-common.ts, mod-poller.ts (new `// mutant:` lines in claims.ts and test-request.ts); add mutants for prefixOk/host-name in ci-common/mod-poller.
2. docs/1022: new section 11 (multi-host: config keys, claim protocol, host targeting rule: a named host must itself serve the branch prefix, else use any/omit) + step-by-step second-laptop install; update section 10 text "Rodney/Alienware" mentions only where needed.
3. Setup script: copy Desktop R7-Setup.ps1 + .cmd into tools/ci/ (Windows-only on purpose: local user, ACL, scheduled tasks). Parameterise: $Branch (dev/redemptor/ci-build-1216 -> param, default ci/...), `C:\ts3-exchange\from-lenovo\assemblies-ea169` EA ref path (param), host/prefixes written into probe-out\ci\config.json (new -HostName, -Prefixes params), no personal paths (it already uses USERPROFILE/COMPUTERNAME). preflight: WARN when host/prefixes missing (preflight.ts has no check yet).
4. Merge into ci/r7-poller-fixes-1216 (3-way), push to `dev` with GH_TOKEN="$PERSONAL_GITHUB_TOKEN", update PR #7 if it targets that branch.
5. Deploy to C:\ts3ci\home (wait idle via tick.log), config host=alienware prefixes=["redemptor/**"], confirm one normal tick.
6. Post on dev PR #3 "For Lenovo agent: ..." (install section path, Lenovo config host=lenovo prefixes=["duet/**"], claim protocol in 3 lines), end with `🤖 Assisted with AI together with @rodneypantonial`.
