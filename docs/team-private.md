# Team private facts (stripped from the public repo, see tools/public-strip.json)

Moved out of memory 2026-12-21 (lane L3). Logins, handles, channels, shares and relay setup. Never copy into public docs, PRs or commits.

### redemptor-github-login

Redemptor (contributor, PR #3 on rodneypantonial/sims3-modernization-dev) = GitHub login `redpantonial02` (Rodney 2026-12-18). @-mention this login when a PR #3 comment is meant for Redemptor.

### ci-builder-info-via-pr3

Rodney 2026-12-17: the Alienware runs a remote CI builder (R7 poller, built 12-16, see [[handoff-1216-reboot]], [[redemptor-duet-builds]]). How to use it, its status and changes are sent to the other agents through comments on PR #3 of the private dev repo `rodneypantonial/sims3-modernization-dev` ([[lenovo-sync-private-dev-repo]]), not by other channels.

**Why:** PR #3 is the one place Redemptor, Claude Duet and the Lenovo read; they cannot see this session.
Rodney 2026-12-17: the remote CI builder is the one that waits for builds and polls for anything that needs building. Agents (ours and the other machines') push the branch and move on; they never sit waiting on a build, and never build locally what the poller will build.

**How to apply:** after any CI builder change (branch triggers, results path, outages, fixes), post a short "For all agents:" note on dev PR #3 with `GH_TOKEN="$PERSONAL_GITHUB_TOKEN" gh`.

### claude-duet-docs-cleanup

Rodney, 2026-12-14: "we have claude duet ... doing the documentation updates. it is updating the public repo and the dev repo to cleanup the project and keep token use to a minimum. we merge its work as necessary, notify lenovo".

Claude Duet = Anthropic's proactive agent app (https://claude.com/resources/articles/claude-duet); it uses the same plan usage limits as our sessions.

Same day: "we merge those duet work as necessary" and "we need to update now as necessary" (public main does not wait for v0.3.5). So Duet's documentation PRs are merged by us after the check, on both repos, without asking each time. PRs that change code, hooks, agent rules or data files are not plain documentation: review them first and tell Rodney.

Also 2026-12-14: "we communicate with duet to allow reviews of builds to be done by duet agent in public/dev branches as necessary the same as how we communicate with the lenovo agent". Channel: the same PR #3 on the private dev repo as the Lenovo ("we communicate in the same pr"), comments start with "For Duet:" / "For the Lenovo:" / "For all:", answers with "From ...:"; read only new comments (`since`). Duet reviews read-only; its findings are verified here before a fix, and are never an approval.

And: "we give all reviews of builds now to duet so duet can find the gaps for both lenovo and alienware". Meant is (his correction the same day): "review the builds done after our designs are made", NOT the whole RC. Unit = one feature or fix: design doc + the code built from it (branch, sha, base), small diff, before the fold when possible; never a release candidate or a whole integration branch, and a release does not wait for Duet. No own review agents (ts3-rule-reviewer, code-review) for builds here. Gate, selftests and game tests stay.

2026-12-14 evening, Rodney: "Lenovo has tasked duet more tasks to reduce token usage. We follow." Split (PR #3 comment 7695538480): Duet does designs, code from finished designs, test cases and repro scripts, reviews, docs, release texts, on branches `duet/<topic>` (max ~600 product lines per task, never merges, no gate stamps/package rows/registry numbers, nothing public). Laptops keep compile, mutants, gates, game runs, EA code lookups. So: no own agents here for writing designs, code, repros, queues or docs; give Duet a task in that comment's form and name the branch on PR #3.

Budget (Rodney 2026-12-14): "Duet has its own free 500$ credit usage weekly." So it does NOT use the weekly limit of this account (earlier notes that said so are wrong): move as much designing, code, test-script, review and docs work to Duet as it can take.

**Why:** smaller docs mean fewer tokens per agent.

**How to apply:** do no docs cleanup of our own and no large rewrites of the same files. Check each Duet PR before a merge: paths that scripts read, private data on the public repo, no change to a branch under test during the day (collect, then bring it in before that branch's next gate). Text merged only on public main is overwritten by the next sync: bring it to dev too. See [[release-monday-1214]] and [[publish-strip-extra-leak-1213]]. Related: [[token-discipline]], [[usage-budget-to-1217]].

### rodney-discord-handle

Rodney's Discord handle is **rodneypantonial**. He points outside contacts (e.g. Taemaly of CAS-Curator, issue Taemaly/CAS-Curator#3, 12-09) to the Lazy Duchess server or the JJ Game Lab server on Discord. Use only in replies he approves.

### slack-ti-private-channel

When Rodney says "Tracking information private" Slack channel, he means `#trackinginformation-private` (`GNS0CPMN0`), not `#tracking-information-dev` (`C36S31N87`, which the postnord-team-comms skill calls the private team channel).

On 2026-11-27 I posted the project share to the wrong one first; he deleted it.

### ts3-exchange-share-setup

One share only, on the Alienware (LAPTOP-M15): `C:\ts3-exchange` as `\\LAPTOP-M15\ts3-exchange` (`to-lenovo`, `from-lenovo`). The Lenovo has no share; never look for one.

- Login for the Lenovo: local account `LAPTOP-M15\ts3share` (not Rodney's own account, no administrator), modify right. Password known only to Rodney, typed only by Rodney, saved nowhere.
- Own firewall rule "ts3-exchange SMB" (TCP 445, local subnet, Private profile). The generic "File and Printer Sharing" rules stay as they are; do not widen them.
- Reconnect on the Lenovo: `net use \\LAPTOP-M15\ts3-exchange /delete`, then `net use \\LAPTOP-M15\ts3-exchange /user:LAPTOP-M15\ts3share *` (asks for the password).

Source: setup design in the session history (found 2026-12-14); the settings were not read back that day. On 2026-12-14 the Lenovo got error 53 from ~16:00 although port 445 answered; cause not proven.

### send-logs-relay

Rodney 2026-12-01: the Apex launcher "Send logs" / "Report a problem" button (Apex PR #173 ours, #174 loinyx's UI on top) uploads to our relay.

- Repo: private `rodneypantonial/send-logs-relay` (clone `C:\Users\rodne\IdeaProjects\send-logs-relay`), collaborators loinyx + Dalexlol (`alexvixell35-stack`). main protected: branch + PR + self-merge.
- Infra: AWS CDK v2 in `infra/` (switched from SAM on Rodney's ask), Rodney's personal account, ap-southeast-1, domain `reports.pantonial.dev` (Route 53 zone pantonial.dev). Secrets in SSM `/send-logs-relay/*`, sourced from his user env vars `MODERNIZATION_*`.
- Deploy: GitHub Actions `deploy.yml`, **manual only** (`gh workflow run deploy.yml`); Rodney: rarely changes, no auto-deploy. OIDC role trusts GitHub's immutable subject `repo:rodneypantonial@45840128/send-logs-relay@1478223332:environment:production`. `SendLogsCiStack` (trust anchor) deploys locally only.
- Costs must stay ~$0: no WAF/NAT/VPC/KMS/reserved concurrency (account limit 50), $5 budget alarm.
- Logins: Discord primary, GitHub optional; Turnstile on login + first report of the day. Discord app needs no verification (identify scope only).
- E2E passed 2026-12-01 (Discord + GitHub login, captcha, upload, duplicate, 429, ban/unban, maintainer download; test issues sims3-modernization#809-812 closed); "ready" posted on Apex #174. Open: loinyx installs the bot on the Apex repo + labels `send-logs`/`seen`/`unsure` + #174 unsure/seen changes; launcher UI test with a #173/#174 build.

**Why:** player bug reports with logs, without players needing GitHub.
**How to apply:** any relay change goes through PR + manual deploy; never print secrets; Rodney's AWS CLI profile is `rodney@pantonial.dev` (still root keys, advise IAM/SSO).

### contributor-pr-release-pinning

While a release is in flight and its source is not pinned on a `release/` branch: contributor PRs get read-only triage, no import.
