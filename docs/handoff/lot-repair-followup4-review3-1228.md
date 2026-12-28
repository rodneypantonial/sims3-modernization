# Lot repair: third review fixes (branch bugfix/lot-repair-followup4-1228, from ea301ec69)

State: native compiles and `selftest.exe --clouded` passes. Managed code NOT compiled or tested. No proof yet that any test
fails without its fix. Not pushed.

Done
- Findings 1, 4, 5, 6 edited (see the WIP commit 4036d0d0b). Compile fixes: g_clOlderIn/g_clOlderOk declared before
  clouded-carry.inl; a lost line in TestClPend restored; the `.keep` assert now names the damaged page (generation 3).
- Finding 3: a whole behind load is not judged by the newest census; a short (-21) behind load now goes the older-page way
  (warn, full copy, never refused). It used to be a plain short entry, which the newest census could never match and which the
  refuse switch could refuse. SaveGuardTest expectation changed with it (not run).
- Native built for Steam 1.67 and EA 1.69 (probe-out/lot-repair-followup4-1228-st.cmd / -ea.cmd, rc 0). Not registered.

Design left open (finding 3): the only judge of an older page is native's count against that page's own count.
A (recommended): keep it. B: compare object ids with the page's `.ids` list; catches a same-count swap, but a re-drawn id on
collision would read as a loss [inferred, I-1074-4].

Left
- Managed compile 1.67 and EA 1.69; then on one commit, no edits meanwhile: saveguard, saveaudit, cloudinggates,
  `page-files.ts --self-test`, full native selftest (only --clouded ran).
- Show each test fails without its fix (none done).
- Finding 2: build + register ts3fixes 1.67 and EA 1.69 (TS3_REF_DIR=game-copy/assemblies-ea169, absolute TS3_BUILD_DIR),
  rebuild and register both ASIs (lotrepairstale1228 rows are stale). Version bump.
- PLAN.md line; docs/1074 note for items 1, 4, 6.
