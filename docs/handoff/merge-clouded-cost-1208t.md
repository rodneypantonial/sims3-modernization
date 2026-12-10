# Handoff: merge/clouded-cost-1208t (2026-12-10)

Worktree `.claude/worktrees/merge-clouded-cost-1208t` (game-copy junction), base dev `merge/clouded-cost-1208s` 8c8a90297.
- Merged `bugfix/clouded-tb-rims-1210` @a1703cdeb: FirefighterPole.OnStartup rim tagging (CbPoleHook, StartupChildOut), pkglock forbid `^SKIP pkglock`, TB cost-fill `started=\d+`, swap-stack-audit row. docs/370 rims section renumbered 197 -> 198 (1208s station owns 197; code comments, selftest names and ledger note follow); docs/51 section 769 added for the [inferred] vanilla-rims claim (ledger-769 reserved, written). The only other queue with the old `^OK   pkglock: ` regexCases key was clouded-worlds-sweeps-1208s (no forbid left there): key flipped like the others.
- Merged `feature/harness-precheck-1210` @276d2b99b (docs/400): `needs` carried onto the 1208s-named sweeps queue (cloudableLots, 5 jobs); the other 8 queues with `needs` merged clean. Houseboats selftest reads sources line-ending agnostic.
- kUnseenHouseboatView (docs/202 3.10): a feature (a houseboat townie is judged seen where its boat shows; only calls more Sims seen), so ON in source default and ts3fixes main tuning. Never run in game: the chain is its first run; flip off in Instantiator + build-fixes TUNING_XML if a houseboat job fails on it.
- Set `clouded-cost-1208t`: asi 0.36.333-cc1208t (only the version string changed; native selftest ok), ini = 1208s ini, agent, ts3fixes main + 11 variants (arrive, pc, tpq, rhqoff arms as in 1208s; desimfar/s2/sliced/carry/carryall/hb/fest = main).
- Queues repinned to 1208t (33), sweeps queue renamed clouded-worlds-sweeps-1208t.
- Chain: `probe-out/queue/chain-clouded-worlds-1208t.sh` (main checkout), waits for clouded-worlds-1208s, not started.
