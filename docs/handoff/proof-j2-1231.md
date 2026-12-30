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
