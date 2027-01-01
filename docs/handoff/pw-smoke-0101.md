# Page writer shadow smoke (EA 1.69): runbook

Branch `bugfix/pw-smoke-0101`, from the release candidate `7bceeaf3b4` (`merge/release-candidate-0101`). NOT RUN in the game.
Set `pwsmoke0101-ea169`, compiled from `7bceeaf3b4`. Its asi has the same version text as `pwshadow0101-ea169`
(0.36.381-clfinal1231b): only the sha256 in builds.json tells them apart.

## The gate: a pass at 7bceeaf3b4 alone is not enough

`queue.ts` (4197-4205) calls `queueGate` (gate-stamp.ts). It takes the gate stamps of the queue's `gateBranch` and needs one PASS whose
sha has every pinned file, by sha256, in `docs/data/builds.json` AT that sha, built from a commit inside that sha.
The set is registered on this branch, after 7bceeaf3b4, so a stamp on 7bceeaf3b4 is refused ("is not in builds.json there").
The branch the queue file is on does not matter. Two ways:

- Merge this branch into `merge/release-candidate-0101` and gate that head (the queue stays as it is).
- Gate this branch and set the queue's `gateBranch` to `bugfix/pw-smoke-0101`.

## Start

Before: at least 25 GB free on the game drive (below that the native side makes no pairs), no other game job, and no old
`pwpairs` folder (move one away: the compare reads every pair in the folder).
The shell needs the EA mode variables (CONTRIBUTING.md "Harness EA mode"): `TS3_BIN`, `TS3_EXE`, `TS3_LAUNCH=ea`, `TS3_MACHINE`, and
`TS3_REF_DIR=<repo>/game-copy/assemblies-ea169`. From the root of the checkout that holds the queue and the build rows:

    node tools/harness/chain.ts start pw-smoke-0101 --stop-on-fail tools/harness/queues/pw-shadow-smoke-0101-ea.json

## After: compare

Pairs: `<Game\Bin>\pwpairs\pair.<lot>.<gen>.<session>.ea169.{ea,own}.pwpage`, beside ts3native.asi, at most 20 pairs.
From a checkout of `feature/pw-offline-0101`:

    node tools/selftest/pwbytes/page.ts --pairs "<Game\Bin>\pwpairs" --keep <checkout of 7bceeaf3b4>/mods/ts3fixes/src/CloudedPwKeepList.cs

Exit 0 only when at least one pair was compared and nothing is different or unknown. Delete the pairs afterwards (EA data, never in git).

No delete of the pairs was found in the code read: `cleanup.ts` has no rule that names `pwpairs`, and the new-file step of
`turbo-compat.ts` restore removes only `EXTRA_OK` names, which do not include it (it may report them as "new file left in place").
So the queue has no copy step. Not proven by a run.

No pairs exist yet, so the compare command was only run on an empty folder: it starts, takes both options and reports 0 found.

## Changed for this run

- The queue asks for 5 `pwnat script objects=` lines and fails on any N other than 1.
- `pw-shadow-sv` sets the pair limit (20) before it turns the shadow on.
- `pw-shadow-smoke-0101-steam.json` uses the same repro, so it gets the new step order; its pins and rules are unchanged.
