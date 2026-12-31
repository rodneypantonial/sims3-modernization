# Handoff: visitor lane merge (2026-12-31, branch merge/visitor-clear-1231, NOT gated, NOT run in game)

Merged: dev/bugfix/cvl-setup-homewake-1231 @ 2ac0c1c403 into af42db54e1. EA 1.69 ts3fixes and ts3agent compile; native asi compiles.

Update (second agent): whole-check budget merged (one RtCheckWhole, per-lot time), householdexempt, hookbodies,
recloudtrigger and cloudedsliced pass; two switch names added to the agent's list.
Left:
- fix-repro-check FAIL: repros.json regexCases that no step mustMatches (far-*, visited-lots-*, clouded-hbdock-live; first lines
  `/done=False/`, `/done=True/`, `/^true$/`). Not checked against af42db54e1 or the release line. Then rerun it.
- Not run: repro-wiring-selftest.ts, registry.ts check, queue.ts and save-matrix.ts self-checks, recloudtrigger --mutate,
  clearnpc, unloaddesim, keepkinds, visitorclear, visitorcount, othersims, cloudscope, desimrefs, EA 1.69 compile of
  ts3fixes and ts3agent, native selftest (native/ts3native/selftest-only.cmd or build.cmd).
