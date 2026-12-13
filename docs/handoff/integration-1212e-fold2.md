# Handoff: second fold into merge/integration-1212e (2026-12-13)

Worktree `.claude/worktrees/merge-1212e`, on top of 401ae1a9d. Not run in the game.

## In
| Branch | Commit | How |
|---|---|---|
| bugfix/held-sim-leak-sweeps-1213 | 9400a840c | merge |
| bugfix/grave-lookup-clouded-1213 | 276155aea | merge |
| bugfix/household-wish-load-1213 | 6a6f3c6f9 | merge |
| bugfix/recloud-route-refusal-1213 | ed376eda9 | merge, `kCloudedRecloudRouteCross` stays off |
| bugfix/gotoworkstale-school-1213 | 86c588d27, 462e63243 | cherry-pick: the branch stands on release/v035 and a merge would bring the release work in. Its CHANGELOG lines stay with the release |

Conflicts: rows of PLAN.md, docs/index.md, docs/51 and `queue.ts` `NEVER_LOG` kept from both sides. Ledger ids I-1213-30 to 32 of the held-Sim branch were taken by section 848, they are now I-1213-40 to 42. `CareerLogic.cs`: `GwPush` and the hook of household-wish-load, with `GwOwners(c)` as the owner answer. `tools/selftest/gotoworkstale` now reads that joined code.

## Test packages of 1212e
Variant list as in docs/handoff/integration-1212d.md ("Next, in this order"), so `kCloudedDesimTied=True` is in every variant except the standard package. Decided 2026-12-13: test packages only, the code default and the release list stay off. The rule keeps the body and the lot of an NPC that is pregnant, romantic with the household, its guest or invited, or maybe on the phone with it. It does not know fatherhood: the father of a household pregnancy can still lose his body (docs/519 section 5 links him again). Clouding numbers change with it, because more bodies and lots stay in.

## Open gaps taken over
- household-wish-load: no detection line for a lost wish or opportunity; carried lots skip the `CslStage` check.
- grave lookup, held Sims, route refusal: no game run.
- EA 1.69 compile of the fold.
