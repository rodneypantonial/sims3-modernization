# pagein-maxreq-1231 handoff (01-01)

- Smoke FAIL 12-31: recloud_all op 1 hit the born pass ("REFUSED busy with recloud:0x7D6F001A00D62480"). Fixed in recloud-all.ts (waits out busy, goes on past lot refusals); smoke takes 3 lots. Not run in game.
- selftest-all NOT complete (stopped at 317 PASS to restart the run). Open: tools/selftest/cloudeds2 FAIL "shape: fill: backoff test equals CbBackedOff" (not from this diff, cause not looked at); visitorclear timed out once, then OK.
- recloud-all self-check ok, queue dry run ok, test-audit exit 0.
- Next: read the chain verdict (chain-pagein-maxreq-1231).

## 01-01, after the second smoke FAIL

- Cause (harness and repro, not the mod's page-in): `recloud_all: op 1 not begun: recloud: REFUSED busy with recloud:0x6C11001BA64BDBA0 (out 0)`. The born second pass had 64 lots queued, about 7.6 s each, and hands the slot straight on. recloud_all gave up after 300 s in total, at lot 39. All 39 lots were refused (household Sim near, planned route, Sim check out of time), so re-clouding by hand would probably have failed too.
- No page-in, no `max-req=` line: no numbers yet.
- recloud-all.ts: the 300 s limit now counts per lot that holds the slot. Self-check replays the 01-01 error.
- Repros smoke and tour: no re-cloud any more. New game 1 writes the mark list, new game 2 has born-clouded lots (26 in runs of 12-30 and 12-31), three fixed lots are paged in with `recloud-in:<lot>`: 0x6C11001CCF084CC0 (134 objects), 0x0908002170D57180 (106), 0x6C11001D27D24720 (219). Not run in game in this form.
- Selftest incremental: 315 PASS, 3 FAIL (cloudeds2, cloudedtimestatue, interaction-sweep-report: known on this branch), 6 TIMEOUT also when run alone (cloudedsliced, farevents, keepkinds, lostsim, simrows, visitorclear: no verdict, their code is not in this diff).
- Queue audit agent: START OK. Stale text left: the tour camera notes and offOnPurpose still speak of re-clouded lots.
- Next: read the verdict of the chain, if it was started (chain-pagein-maxreq-1231-r2).
