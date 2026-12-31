# Clouding join: second joins, tests running

Branch `merge/clouding-join-1231`, not pushed, not gated, no game run.

## Joined
othersims-import, release-audit-fix, rctrigger-mutants, recloud-measure, clouding-warm (no conflicts); warm list
refreshed (`--refresh`, 2933 rows); cherry-picks of e19a2a5729 and b16f605d0a.
The full census (not needed for the refresh) failed in `selftest.exe --jitnorm` on Ts3Agent.dll with the main
checkout's selftest.exe. It counted 2936 warm rows before failing. `CiWalk.Hash` keeps a stale row.

## oldframes
allow.txt lines for `Fixes.RcHarness` (v0.3.5-v0.3.7, old): the old body is unchanged as `RcGame`, so the frame
resolves to the same code. v0.3.5-v0.3.7 enter it only through `CloudedBornCheck`. Run not yet seen.

## Compile
ts3fixes + ts3agent, Steam 1.67 and EA 1.69: rc 0 (before the two cherry-picks, which are test-only).

## Running
`bash out-join/tests.sh` (native build + selftest, --monojit, selftests, recloud last; own TEMP `out-join/tmp`).
Results: `<name> rc=N` lines in its task output, logs in `out-join/t-<name>.log`, `native.log`; ends `ALLDONE`.
`waitinglocals` red is expected (fix comes from the Alienware). If `savekept` fails with CS0103 `MuDue`, add the
stub from b16f605d0a in its own commit.
