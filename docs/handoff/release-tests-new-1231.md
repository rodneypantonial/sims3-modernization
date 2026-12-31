# Game test queues for untested clouding features (2026-12-31)

Branch `test/release-tests-new-1231` from `merge/clouding-final-1231` @ 69f7842983. Nothing run. Plan source: clouding-off-testplan-1230 (local log folder). Stopped early at the agent context cap.

## Done
- L3: `tools/harness/queues/homewake-matrix-1231-ea.json`, jobs `homewake-matrix-smoke-ea` (est 16 min) and `homewake-matrix-trip-ea` (est 40 min). Save matrix with kUnloadDesimHomeWake on; hollow without a `far-wake-home` line. Run after `homewake-force-1231-ea169`. test-audit: only `unregistered-pin` for the OPEN pins; the other checks exit 0.

## Left to do
### L2 homes at load (no queue yet)
- Fix to test: d1adeb1dee (travel homes are never born; China base camp, docs/405 sec. 14). It is in this branch.
- Repro state: `homes-at-load-china` DOES set the switch (`reflect_set Ts3Fixes.Instantiator.kCloudedHomesAtLoad`, steps 2-3). `-france`, `-su`, `-sv` do not: add the same two steps after `dialog_expect`.
- `-france` expects `markworld world=China`: change to `world=France`.
- Add `dialog_expect` (900 s) before every `load_world`.
- Move-in job: `homes-at-load-sv` (npcpick, NPC move-in).
- repros.json is not plain `JSON.stringify` output (indent 1 or 2): edit as text in place.
- Queue base: `archive/ea-homes-at-load-1211` (logRequire, regexCases) and job `gapb2-homesatload-r2` of `archive/clouding-gap-b2-rerun2-1219`. Drop the old `Clouded.*` ini keys unless still needed.
- Proof the feature acted (SV, France, SU): `homes-at-load arrival why=... candidates=[0-9]+ born=[1-9][0-9]* left=0`.
- Fix case (China): `candidates=0 born=0 left=0`, forbid `marked-venue lot=.* sub=kEP1_BaseCamp`. Zero counts alone also pass with the feature off, so require the settings read-back and add a born-home proof; needs a count-zero waive.

### L6 far wake, S4, token prune (no queue yet)
- Writable now: far wake, repro `clouded-gapb-farwake-bp` (patches unloaddesimfarblock and unloaddesimfarwake on; base job `gapb-farwake` of `clouding-gap-b-rerun4-1220`). `patches` also accepts `cloudedtokenprune`.
- Blocked: S4 comparison (`archive/world-liveness-s4-1211`) until `world-liveness-abba-1211` PASSes (no result found). Then remove farobj, farobjlot, farobjapply, farobjfire from both arms and repin.
- Blocked: token prune, counter slots missing per the plan (not rechecked; reserve with tools/registry.ts, needs a build).

### L5 carry save (plan only, no queue until A5 on the Alienware and a full backup)
- Jobs: `clouded-carrysave-a` to `-e-1211` (9 jobs, never run). Run e first (live proof of the post-pick abort), then a (writes the save), then b2, b3, c, d; b1 dropped. Then one save matrix with CarrySaveArmed=1.
- Checks: ini `[Clouded] CarrySaveArmed=1` with its own ini, read back (`SKIP clouded: carry-save ... CarrySaveArmed=0` must be absent); a deferred lot really out at the save (carried>0, else HOLLOW); lot census equal after reload; household untouched (`CarryExempt`); `scriptErrorsMax` 0.
- Conditions: A5 PASS, `node tools/harness/backup-docs.ts --full` first, own queue behind a smoke job that stops the queue, EA L5 about 55 min.
