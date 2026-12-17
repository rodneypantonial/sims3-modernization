# 1024. Household exemptions narrowed: rule change and site audit (2026-12-17)

Branch `bugfix/household-exemption-audit-1217`. Static audit and code change; NOT RUN in game. Ledger: docs/51 §854.
ADR: docs/adr/0011 (supersedes 0006).

## 1. Rule

Rodney, 2026-12-17: the rule "Household Sims stay untouched" is dropped. Household and selected Sims, and Sims of
unknown scope (they count as household), are exempt **only** from:

- teleports (any position change that skips the walk, unseen-fallback jumps, snap to destination),
- faked results (a value, motive, outcome or state the Sim did not earn by running EA's code),
- paths that change save data (what the save writes, page-out without page-in, de-sim, born-paged descriptions).

Throttles, caps, deadlines, skips, relaxed or unseen routing, cached or worker-computed answers, go-live paths and EA
bug fixes apply to all Sims. The old rule came from the first routing fixes, when confidence was low.

Gone-Sim and born-urn ownership rules still decide who counts as household where an exemption remains.

`[Experimental] HouseholdToo` (docs/271) lifted the exemption only on realistic sites (cached or worker answers, the
exact go-live path) and never on teleports, fakes, cuts or save changes. Those realistic sites lose their exemption
here, so the switch no longer changes anything; the shared predicates (`HhExempt` native, `Fixes.HouseholdExempt`
managed) stay in the code, and the switch's code is removed in a later change.
