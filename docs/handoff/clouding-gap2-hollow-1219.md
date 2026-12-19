# Clouding gap2: festival, claims-tied, far-away (2026-12-19)

Branch `bugfix/clouding-gap2-hollow-1219` from `2b1feb34cb`. Logs: queue `clouding-gap-combined-1219`, 09:47 to 10:10 UTC. No game run and no build on this branch.

**One shared cause [verified: log + `RcRouteClear`, CloudedRecloud.cs:830]:** the re-cloud answered `a tied Sim routes to the lot: sim=X route=near (retry)`. This is the `clouddesimtied` guard: a pregnant NPC, or one tied to the household, keeps its interaction and body. `recloud_free` did not know this text, so it neither cleared nor retried it. `claims-tied-0957` logs Justine Keaton as `why=pregnant`. Why Skip Javeed is tied is not logged.

| job | verdict | what happened |
|---|---|---|
| gap2-festival | hollow, harness | One ask, then hollow at once. The Sim was Justine Keaton and the answer was not the party one, so a weekday without a party would not have helped. |
| gap2-claims-tied | hollow, harness | The tied check passed (`romance:1`, body True). In the control the tied Sim was taken as expected, but the lot stayed in because Skip Javeed routed near it. The step accepted that refusal, so the check printed WRONG. |
| gap2-far-away | hollow, harness | Five of six asks were refused for Justine Keaton or Skip Javeed. The one lot that went out (`0x6C11001AE960E9F0`) was paged in again by `guard-E3` before the count, so away was 0. |

**Fix:** `recloud_free` cancels the tied NPC's queue with the existing agent command `cancel_interactions`, then asks again until `maxS`. It reads `household_where` first: a household name, or an unknown household, ends hollow without a cancel. `far-away-sv` uses `recloud_free` for its six re-clouds. No fix code changed.

**Rerun:** `tools/harness/queues/clouding-gap2-hollow-rerun1-1219.json` (four jobs, with the vanilla arm). Same kit and agent as the combined run; no rebuild.

**Open**
- far-away: what made `guard-E3` page the lot in is not known. If it happens again the job is still hollow; read the `guard-E3` lines first.
- far-away: the six lot ids were not checked against the world file. The log only shows that the game accepted them.
- A cancelled NPC can start a new route before the next ask; the step cancels again, and ends hollow at `maxS`.
- A party Sim can still block the festival lot; that path is unchanged.
- selftest-all was not run.
