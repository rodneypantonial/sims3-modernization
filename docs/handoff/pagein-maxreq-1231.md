# pagein-maxreq-1231 handoff (01-01)

- Smoke FAIL 12-31: recloud_all op 1 hit the born pass ("REFUSED busy with recloud:0x7D6F001A00D62480"). Fixed in recloud-all.ts (waits out busy, goes on past lot refusals); smoke takes 3 lots. Not run in game.
- selftest-all NOT complete (stopped at 317 PASS to restart the run). Open: tools/selftest/cloudeds2 FAIL "shape: fill: backoff test equals CbBackedOff" (not from this diff, cause not looked at); visitorclear timed out once, then OK.
- recloud-all self-check ok, queue dry run ok, test-audit exit 0.
- Next: read the chain verdict (chain-pagein-maxreq-1231).
