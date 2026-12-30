# Clouding release build, fold part two, first half

Branch `merge/clouding-final-1231`, from 0f736d15a0. Not pushed, not gated, no set built.

- Merged: f8c77fb845, ae3dc9805f, dd4c3f8d56 (repros.json: kept both sides).
- Fixed: neutral names in the 1229 hhcleanup results doc, DestroyRecord comment, dialog_expect 900 s in three repros, census=differs forbidden in the on-proof queue, two cloudedini rows.
- Not added: the route check log line. `Patch` already logs `Sim.IsPointInLotSafelyRoutable: ok`.
- Open: native selftest assertion at gcmark-test.h:512 on the first run, rerun passed (exit 0). repro-order-check prints 2 hits (directsim-items-held-bp, directsim-items-present-bp), 0 not known.
- Not merged yet: epvenue repro follow-up, home wake, on-proof lines, rabbit hole, catch-up.

# Fold part two, second half

- Merged: 7866b1a791, 11b1f3d95d, 8edcc6d1a4, 1af070fbb9, 609cdbb461; cherry-picked 436343a0a8 (39a1a40b90).
- Conflict: repros.json on 7866b1a791 only. Rows spliced by id onto our text: far-homewake-on-sv, far-homewake-off-sv added, none changed on both sides. 2314 rows, no duplicate id.
- ts3fixes and ts3agent compile; no native file changed.
- Not merged: feature/proof-lines-1231, test/release-matrix-1231, rabbit hole, catch-up.
- Checks: unloaddesim, visitorcount, householdexempt, farrepro, reprostep, recloud, savebarrier, contribfix1210, player-baseline self-check, repro-order-check exit 0.
- Dry-runs: recloud-commit-savematrix-rerun1-1230-ea and stereo-keep-savematrix-rerun3-1230-ea exit 0; homewake-force-1231-ea169 exit 2 (OPEN pins only).
- Open: save-join-rerun3-1230 dry-run exit 2, three `V dialog-window` lines (save-join-overwrite-sv, save-join-saveas3-sv, save-join-travel-sv: dialog_expect 1800 s, the agent caps at 900 s). Same values in repros.json at 28d6f8eea1.
