# safespot save failure (from d55edaf54)

- Cause NOT verified. Added `savefail-detail:` line only (SaveStackHooks.cs, docs/1016 last section).
- Next run: build this branch, repeat far-rebuild-visible's savematrix 1953 job (or a save during `spot:visit` wait), read `savefail-detail:`.
- Candidate to check in `vals=`: `SpotCtx was` local of `Fixes.SafeSpot` (own struct with string + bool; tools/waiting-hook-locals.ts treats that as saveable, not proven).
- v0.3.5 / v0.3.6: `SafeSpotBody` holds `SpotVerdicts` + `RouteProfile` (own classes) across the sleep; fixed by b2125439b, which d55edaf54 and 0a2614b4f have.
- Interim if it is the async plan wait: ts3native.ini `[RouteAsync] WatchdogKind2=0` (untested; other kind-2 checks then plan on the sim thread too).
