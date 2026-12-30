# Clouding release build, fold part two, first half

Branch `merge/clouding-final-1231`, from 0f736d15a0. Not pushed, not gated, no set built.

- Merged: f8c77fb845, ae3dc9805f, dd4c3f8d56 (repros.json: kept both sides).
- Fixed: neutral names in the 1229 hhcleanup results doc, DestroyRecord comment, dialog_expect 900 s in three repros, census=differs forbidden in the on-proof queue, two cloudedini rows.
- Not added: the route check log line. `Patch` already logs `Sim.IsPointInLotSafelyRoutable: ok`.
- Open: native selftest assertion at gcmark-test.h:512 on the first run, rerun result in the agent report. repro-order-check prints 2 hits (directsim-items-held-bp, directsim-items-present-bp), 0 not known.
- Not merged yet: epvenue repro follow-up, home wake, on-proof lines, rabbit hole, catch-up.
