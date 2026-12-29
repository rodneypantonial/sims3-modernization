# hhcleanup-review-1229: fixes after the review of decad3ab7

Branch `bugfix/hhcleanup-review-1229` (from decad3ab7). `hhcleanupdup` stays default ON. Not run in game.

## Changed
- A missing played sidecar answers "ready", so a played set counts as recorded only when it names a household of this town. Unknown: a shared Sim stays listed in both households, nobody is moved, one line logged.
- No Sim is taken out of or moved out of a played (active or recorded) household; two played households both keep a shared Sim.
- Disposal lines are never capped (repairs 40, errors 40).
- The missing Proxy is made before the other repairs.
- The tourist household never keeps a shared Sim, and is kept while any household threw.
- A failed move-in of the heir restores the old owner.
- One line at cleanup: `hhcleanup: at cleanup saveId=yes|no played=known|unknown n=<count>` (only with the switch on).

## Limits
- A partly recorded set (mod added to an old save) still counts as known: a household played before the mod and not recorded can lose a shared Sim to another household [inferred].

## Checked
- `node tools/selftest/hhcleanup/run.ts` ok; against decad3ab7's Core (plus a stub `HandOver`) 13 checks fail.
- The adapter in `Batch588Logic.cs` (sidecar read, lot hand-over wiring) has no offline test.
