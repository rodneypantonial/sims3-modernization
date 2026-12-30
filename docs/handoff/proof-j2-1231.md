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

## Update: one-job replacement (NOT written yet)
Done: job key `logReport: {"<regex>": "<switch>"}` (queue.ts, fixes-require.ts, verdict.ts); verdict appends `proven X` / `not proven X`, never changes the kind. Job-level `regexCases` must cover these keys too. queue.ts self-check OK.
Open: drop all 8 `j2-*` jobs, add one repro (e.g. `far-j2-all-sv`) and one job (timeoutMin 70, ini of `j2-scene-lease-group` for Far.Surface and KeepScriptState). Scene/yard/bus/walk switches are ON by default: skip every `expect broken` step.
Base: `far-j2-save-sv` steps 0-26 (= fte-sv take, save, reload). After the reload, re-issue step 3 (patches), 9, 10 (not checked whether statics survive the reload). `dialog_expect` max 900 s: arm again after the reload.
Then, by source repro and step index (`soft: "ok"` on the REP-only steps, hard on REQ and household checks):
- `far-gapb-liveness-sv` 12, 15, 17, 18, 19 (floor-force, visit-force; 13 = clock Sunday 11).
- `far-away-sv` 31, 34, 43, 44, 45 (away-visit; needs far takes held).
- `far-claims-tied-sv` 16-21 (romance), 31-33, 36 (rebuild). Keep `household held 0` in 20 and 36.
- `farsceneact-rows-sv` 22 (park-2 tour), camera `{"lot":"home"}`, 22 again, then 29. No farview step.
- `farsceneyard-homes-sv` 11 (hour 10), 16, 17, 20; `farschoolbus-sv` 11, 16, 17, 18, 20; `farwalk-street-sv` 16, 17, 18.
- Story: `reflect_call Ts3Fixes.Fixes.FarSimCorrectCheck ["story arm"]`, wait, `["story expect fixed"]` (FarSimCorrect.cs 186-250; arm wording not checked against the sibling repros). REP `story wakes [1-9]`.
- After each block: hard `farstate` with `must0=0 errors=0`.
REQ: `far census .* fte takes=` (existing), `far state .*save-keep=True kept=[1-9]`, `liveness .* wake(T4|T3) [1-9]`, `vDraws [1-9]`, `liveaway: brought sim=`, `farscene: shown ms=`. All others in the task go in `logReport`.

## Not provable now (point 3)
- kFarSimBuffs: smallest line `farsimbuffs: applied=N` from FarBuff.cs when a buff is applied to a parked Sim; trigger: any far take, then one sim-hour.
- kFarSimSearch: smallest line `farsimsearch: <sim> made live` at the go-live in the search path; trigger: a test op that runs the Sim search for one parked Sim.
