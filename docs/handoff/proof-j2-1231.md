# proof-j2-1231: J2 far-Sim switch proofs (queue written, NOT RUN)

Queue `tools/harness/queues/proof-j2-1231-ea.json`: 8 jobs (8 game starts), from existing far-Sim jobs, plus per-switch `logRequire` lines. New repro `far-j2-save-sv` (far-take-teen-elder-sv, then save, reload, state read-back). The queue note maps switches to jobs. A missing switch line means that switch is not proven; the job does not PASS (verdict shows FAIL with the regex, not a HOLLOW row).

Proof lines (all from code read, none seen in a new run): see each job's `logRequire`.
- Far take: `farsim: hour .*takes=`, `liveness .* wake(T4|T3)` (floor), `vWakes` (visit T4), `liveaway: brought` (away), `clouded-desim: far state .* save-keep=True kept=[1-9]`, `npc-homes=True listed=[1-9]`, `desimreturn: state on=1 .*removed= back=`.
- `clouded-desim: state .* tied-lots=.*:[1-9]`, `farsceneyard: cast`, `farschoolbus: start`, `farwalk: made`, `farsceneact: shown row=ln-`.

## Open
- test-audit `--at write`: `regex-cases` violations remain for regexes inherited from the source jobs that no queue has cases for (about 40). Write cases before the first run.
- Not covered: kFarSimBuffs (FarBuff.cs logs nothing: needs a line like `farsimbuffs: .*applied=[1-9]`), kFarSimSearch (no step forces a search; line `farsimsearch: .* made live`), kFarSimNraas (needs NRaas installed).
- Pins: clfinal1231d-ea169 stands in; repin every job to the final set.
- Not checked: that repros written for older builds pass with switches ON by default; that `kept=` is reached (needs takes held at save time); the `tied-lots` line in the claims-tied job; `selftest-all` not run.
- proof-lines-1231 / proof-lines-far-1231 had no far-count lines when read.
- Queue dry run FAILS preflight: j2-scene-lease-group, require `farview: view settled=1 close=1` matches no format in clfinal1231d ts3native.log (1 fail, 1 warn; seen for that job only). The dry-run output ends with a Node.js version line, so it may have stopped early: rerun `queue.ts <queue> --dry-run` and read all jobs. 59 regex-cases violations open (this count replaces the 40 above).

## Update: one-job replacement (WIP, written, checks NOT passed yet)
Queue is now one job `j2-all` (timeoutMin 70), repro `far-j2-all-sv` (116 steps, about 45 min, estimate). Old 8 jobs and `far-j2-save-sv` removed. REQ 6 lines, 42 logReport lines. farsceneact step 29 accepts packs=1. Story arm is `story-arm` (needs force-arm 4 and parked first). Script statics: FsReset empties the far tables on world quit (FarSimShadow.cs), so patches, secondpass, driver start and dialog_expect are re-issued after the reload.
FarSimBuffs and FarSimSearch are left out: they log nothing yet (another lane).
farscenelease/group and packs (ln-) lines have no forcing step: expect `not proven`.

Next (generator: probe-out/proof-j2-1231-build.cjs; it reads the old 8-job queue from HEAD~1):
1. Run queue.ts --dry-run (timed out at 100 s, rerun with a longer timeout), test-audit --at write, queue.ts/fixes-require/verdict self-checks, repro-wiring, repro-order-check.
2. Add missing regexCases for step and job patterns (farstate, preload off, desimreturn, away gate, live_tour, several settings-on lines, routewait, wake-home, dance-end).
3. Add verdict self-check case for present and missing logReport line if absent. PLAN.md line.

## Not provable now (point 3)
- kFarSimBuffs: smallest line `farsimbuffs: applied=N` from FarBuff.cs when a buff is applied to a parked Sim; trigger: any far take, then one sim-hour.
- kFarSimSearch: smallest line `farsimsearch: <sim> made live` at the go-live in the search path; trigger: a test op that runs the Sim search for one parked Sim.

## Next step: FarSimBuffs and FarSimSearch block (not added)
Branch feature/proof-lines-buffs-1231 (01b1507d29) gives both switches log lines (do not merge it here). Add both as one block after the reload, steps copied by script from repros `far-buffs-bp` (`buff-arm`, `buff-held`, `buff-wake-arm`, about 20 sim minutes away) and `farsim-search` (`Ts3Fixes.Fixes.FarSimSearchCheck` with `find`). logReport with regexCases:
- `^ts3fixes: farsimbuffs: applied=[1-9][0-9]*$` (kFarSimBuffs)
- `^ts3fixes: farsimsearch: 0x[0-9A-F]{16} made live$` (kFarSimSearch)
The lines exist only from the fold with 01b1507d29 on: a preflight against an older build may say the format is unknown. This replaces "Not provable now" below.
