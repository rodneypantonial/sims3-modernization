# Queue archive 2026-12-19 (bugfix/clouding-gap-tests2-1219)

Same rule as docs/data/queue-archive-1212.md: moved to `tools/harness/queues/archive/`.

| queue | why the gate picked it | why it is archived |
|---|---|---|
| clouded-festival-1209 | shares repros clouded-festival-sv and clouded-festival-vanilla-sv, changed on this branch; no rewind key, pinned build lacks ledger fixes | never run; fix arm replaced by gap2-festival (clouding-gap-lenovo-1219: same repro, all festival lines plus the docs/398 kick forbids); vanilla arm is kept in clouded-festival-followups-1209, repinned to rc1219d-fold-1219-steam167 |
| clouded-masterpush-sv-1209 | shares repro clouded-masterpush-sv, changed on this branch; no rewind key, pinned build lacks ledger fixes | never run; replaced by gap2-masterpush (clouding-gap-steam-1219: same repro, all save-load and masterpush lines; the config read-backs of the old pin are dropped) |

Not archived: clouded-festival-followups-1209. Its vanilla arm (`Clouded.Born=0`) is the only reference for the festival-state sequence on a loaded lot.
