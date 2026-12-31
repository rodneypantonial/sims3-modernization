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

## Third agent (2026-12-31, stopped at context cap)
- EA 1.69 compile of ts3fixes, ts3agent (refs game-copy/assemblies-ea169) and ts3native (/DTS3A_TABLE) at a42664c0c1: all rc 0. portalplan-test skipped (test only, no MonoPatcher unpacked).
- Native `build.cmd visitor-merge-1231-out` (Steam asi + selftest): result not read yet; log build/visitor-merge-1231/native.log.
- fix-repro-check: 20 regexCases deleted, none a lost step [verified in history]: far-* and clouded-hbdock `done=False` were added by a0d36634cd to entries that never had the wait step; townie/child wait replaced on purpose by `visitorclear make` (f1c98f6ee5); nohh `^true$` became `^false$` in 1b8af0c933 (`^false$` case added). No repro id lost or doubled against af42db54e1 and 2ac0c1c403.
- Open: fix-repro-check still exits 1, `cloudedwholecheck: no repro turns it on and no exemption` (needs a repro or an exemption).
- Open: items 4 (registry.ts check), 5 (hookbodies yield check for VipRefreshHook, BEp4WhHook.FindHook, ScGateHook.StrayHook) and 6 (selftests, self-checks).
