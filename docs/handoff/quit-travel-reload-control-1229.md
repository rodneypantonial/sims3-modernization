# quit-travel-reload-control-1229 (2026-12-29)
- travel rerun1: the in-session reload after France-and-back loaded France.world (ts3native.log world load #4; run 1 too). The census compared home marks with France. Cause of the France load: not known (EA, agent load_save reload, or ours).
- Next: run `tools/harness/queues/quit-sim-reset-ea-safety-rerun2-1229.json` (off control + on, about 30 min). Both load France: not the switch; look at EA ReloadWorldState / agent load_save, and load the save from a fresh process. Only on loads France: product fault, stop.
- savequit: the agent's forced reset runs after teardown (0 Sims in the world-quit callback), so its two log rules cannot pass. On arm did log one natural state=6 reset, skipped=1. Off arm had no reset call. A working force needs new agent work.
- selftest-all and the gate were not run on this branch. Not pushed.
