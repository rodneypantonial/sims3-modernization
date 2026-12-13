# Handoff: errortrap-cloud-compat-1213

Second review done, fixes on this branch, not run in game, NOT ready to fold. Design, limits and review result: docs/370 sec. 229.

Open, in this order:
1. Steam compile of the review fixes (only the game-independent core was compiled, by tools/selftest/errortrapcloud) and the mutants.
2. Merge the tip of dev merge/integration-1212e, full selftest at low priority, lane gate without a waiver.
3. Decide: leftovers are never cleaned in a world where a lot is always out (no catch-up).
4. Overwatch CleanseTheDead (docs/51 I-1213-25): possible loss of dead Sims, not guarded.
5. EA compile (assemblies not on this machine); build not registered.
