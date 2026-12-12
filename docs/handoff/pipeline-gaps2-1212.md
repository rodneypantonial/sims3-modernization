# Handoff pipeline-gaps2-1212 (docs/1015 gaps 10, 9, N12; harness tooling only, no game run)

Stopped at the context limit. Base: master 0b536f7ba.

- **Gap 10, built:** `audit/input-exists.ts` (rule 86, write + start; P until `PROMOTE_AT`, then V). Looks in Saves and
  `game-copy/harness-saves`. `chain.ts` passes `?--only` / `--from` to `test-audit.ts` (`AuditQueue.skip`), so a left-out job never
  blocks; rule 34 skips those jobs too. `queue.ts` dry-run reach check also accepts a save in the harness store.
  `cleanup.ts gate` keeps `game-copy/baseline-saves.json` (names only, no sha) and WARNs when one is gone; it never refuses.
- **Gap 9, message only:** a rule 34 line at `--at start` between 20:00 and 06:00 PHT without `--cutoff` names the flag. docs/1015
  says refuse every such start; that would stop the backlog scripts, which pass no `--cutoff`. Open: scripts over 240 min still
  get refused at night once rule 34 is a violation. Add `--cutoff` to those scripts.
- **N12, NOT built, confirmed by reading:** `repin.ts fixesTarget` falls back to the plain `<set>` without a word when the new set
  has no matching variant (its self-check asserts this: `old1-arrive` -> `new2`). Plan: in `unitPairs`, find the old variant's plain
  package (longest `<set>` prefix of its tag with tuning), take the switches where the two differ, and if the target does not
  carry the same values make `repinText` return `skip` (that queue stays on its old set) with "build the variant, builds.ts add,
  register again"; `builds.ts register` lists such variants of the previous set. Overlap: `repin.ts` is also changed by
  `bugfix/compile-timeout-repin-only-1212` (other functions: queueDryRun, candidates, autoRepin). Build it after that merges.

Not done: full selftest, real queue.ts dry-run with `--only`, PLAN.md line, docs/1015 section.
