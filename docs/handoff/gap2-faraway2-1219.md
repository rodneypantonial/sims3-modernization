# gap2-faraway2-1219 handoff (WIP, context cap)

Lane: branch `bugfix/gap2-faraway2-1219`, worktree `C:\ts3wt\gap2-faraway2-1219`, from dev `bugfix/gap2-rerun3-1219` @5709de38e.
No game-copy junction made yet. Nothing built, nothing pushed, no queue, no chain.

## Triage of clouding-gap2-faraway-rerun1-1219 gap2-far-away (build c61fd8150, EA 1.69)
Verdict: hollow repro. The refusals are not the main cause: every home that goes out pages back in within seconds,
so `away takes=` falls 1 -> 0 (ts3native.log lines 6790, 6815).

Per forced re-cloud (job log lines 30-38, ts3native.log 6540-6830):
- 0x6C11001C82372890: tied Sim / running situation route (Skip Javeed, River McIrish); situation_clear refused "lot: unknown scope (no household)"; skipped (correct, household rule).
- 0x6C11001AE960E9F0: out, then `recloud: guard act=flush entry=E3 by=ea phase=D`, `pagein-after-flush ... why=guard-E3`, back in. `desimreturn: made sim=Lisa Bunch lot=0x6C11001AE960E9F0`.
- 0x6C11001B93EA37D0: out, then `frozen cancel ... why=pagein preload`, `sliced-pagein: preload lot=0x6C11001B93EA37D0 dist=0`, back in. Preload ring.
- 0x6C11001C941BF980: `recloud refused ...: a household lives here` (plain rule 14, residents at home; second pass got the same answer at line 4560).
- 0x6C11001B58EF05C0, 0x6C11001CBF267060: `native begin -7 (lot untouched)` after `desim kept: desim in flight 1` refusals; desimreturn then made their residents again (Sam Sekemoto).
- Second-pass re-clouds earlier also paged back in: `pagein must-load: residential (story progression needs it)`, `a Sim refers to the lot`.

## Done here (uncommitted -> WIP commit)
- repros.json far-away-sv: `CloudedPreloadCheck off` step before the first recloud_free (existing harness op, as in other repros). Covers the B93EA37D0 cause only.

## Open (next agent)
1. Why a home that is out pages back in with `must-load: residential` / `a Sim refers to the lot` / guard-E3, and whether `clouddesimreturn=true` in step 3 brings the residents back (desimreturn back=18..19 during the window). Check the far-eventcrowd-sv prefix and docs/handoff/far-liveness-f2-1213.md for how homes were meant to stay out; candidate: clouddesimreturn off for the forced window, or an `away-arm` ask right after each out. Never weaken household or unknown-scope rules.
2. "native begin -7": grep ts3native for the code meaning (likely slot/lot state); confirm before rotating past it.
3. Then: queue `tools/harness/queues/clouding-gap2-faraway-rerun2-1219.json` (gateBranch this lane, package gapa2-protest-lights3-1219-ea169, agent gap2-rerun3-1219-ea169), builds.json note, fix-ledger, docs/405, regexCases, dry run, selftest-all --base 75a37317a (only when no selftest/gate-check/run-mutants node runs), gate-check, push dev, chain after the real tail, autoshare from C:/ts3wt/_selftest-logs/chain-autoshare-gap2rerun3.ts, PR #3 note.
