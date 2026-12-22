# Re-cloud fades: role Sims, genies and imaginary friends keep their body

2026-12-22, branch `bugfix/fold-fade-odd-1222` off `feature/fold-clear-npc-1222` (74f372aa5d). Built, not run in the game.

## Fault [read in our code, not seen in the game]
`UdOdd` keeps role Sims, genies and imaginary friends out of the clear of a lot. Two callers of `UdFade` did not ask that rule:
the route fade (`RcRouteClear`, CloudedRecloud.cs) and the object-user fade (`FpoResetScan`, CloudedFrozenPageOut.cs).
`UdRsDecide`, `DrReturnable` and `DsDecide` all refuse to make such a Sim's body again, so the fade lost it.

Role Sims reach both: the router list and the object-user list take every Sim. No comment or doc says that was on purpose.

## Fix
`UdNoReturn(Sim)` holds the role / genie / friend test (unreadable = keeps its body). `UdOdd` uses it, and both callers ask it at
the fade step. EA's cancel still comes first (docs/1039), so a Sim that stops within 2 s does not hold the lot.

- Route: "a role Sim, genie or imaginary friend routes to the lot: ... (retry)". A Sim only near the lot never holds it.
- Object user: "a role Sim, genie or imaginary friend uses X: ... (retry)". An unseen user is still reset off the object, body kept.

Both are the refusal path tied Sims use: the lot stays loaded. The text has no " in flight", so the job ends and does not rerun by itself.

The other four `UdFade` calls are unchanged. The clear, the car drop and the walk-off come through `UdOdd`.
An urn ghost can be faded without it (`CiGhostOut` from the urn census); its urn makes the ghost again, so that is left alone [inferred].
Homeless townies are unchanged: EA destroys their bodies itself (docs/324).

## Static review
The refusal returns before the page row is written, like the tied and situation refusals next to it. No new switch, no save data,
no household path: household, selected and unknown-scope Sims are refused earlier, as before.

## Pre-mortem
- A role Sim that keeps routing to a lot, or stays seen on an object, holds that lot in until a later ask.
- Each new ask cancels its interactions once more, as before this fix.
- A Sim that gets a role between the walk-off's start and its end can still be faded by `UdTick`; not covered.

## A game test must show
1. A genie or imaginary friend (not household) routing to a far lot during a forced re-cloud: `recloud route-cancel`, then either the lot clouds or the refusal line; never `recloud route-fade` for it; body alive.
2. The same with the Sim seen on an object of the lot (frozen page-out): never `recloud frozen user-fade` for it.
3. An ordinary NPC in both spots is still faded and comes back; `scriptErrorsMax: 0`.

## Tests
Green: `build-fixes.ts` compile, selftests unloaddesim, desimrefs, recloud, frozenpageout, householdexempt. The new pin in unloaddesim fails with
either caller put back. Not run: `selftest-all.ts` (it stops first: `tools/selftest/clearnpc/run.ts` of the parent branch is not listed in
`tools/selftest-pure.txt`), gate-check, game.
