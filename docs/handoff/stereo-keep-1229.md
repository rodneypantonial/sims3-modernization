# Handoff: stereo keep port to the clouding release line (stereo-keep-1229)

Base: `merge/clouding-final-1229` @09f280733. No code ported yet, nothing compiled or tested. Stopped on the context limit.

## Why it is not on the release line
Neither lane was ever merged into master or the release line (`git merge-base --is-ancestor` = no for all commits below). No Rodney decision and no open failure that excludes it was found (not searched: chat history, GitHub issues).

## The three commits are two separate fixes of the same code (`CbReplayEpB`, StereoCommunity loop)
- A: season lane, `2dd330177`, `CloudedStereo.cs`, `kCloudedStereoKeep` default ON. Runs EA's hours check only if the on/off hour passed while out; restarts silent music at the same station with gain; re-lists the music broadcaster. Follow-ups outside the brief: `2c3d05bd0` (per-stereo catch, stale broadcaster removed), `c5b89e91a` (mutants, `tools/selftest/cloudedstereo`), `f18d2adc1` (header). Tip `bugfix/season-rerun13-1227`. Built, no game result found.
- B: gap2 lane, `8b5aeaf10` + `8fb56b44c`, no `CloudedStereo.cs`, no switch. Keeps the page-out state unless an alarm came due or the hours changed; tolerates the three refs nulled by `TurnOff`. Follow-up `ff5cbd87c` is needed (without it another lot's replay wipes the marks: false `refs-lost` FAIL). Tip `bugfix/gap2-festival-fix8-1227`; docs/405 §33 heading says due case PASS rerun30, kept case PASS rerun27 (result files not opened).
- A and B do not contain each other. Picking all three commits conflicts.

## Proposed port (needs a yes, it differs from "three commits only")
B as the hours/state rule (game-run), plus `ff5cbd87c`; on top only A's `SrKeep` / `SrListBc` (silent-sound restart, broadcaster) behind `kCloudedStereoKeep`, with the `2c3d05bd0` catch and cleanup. Note docs/405 §33: `Sound.PersistPostLoad` restarts the sound by itself [IL verified; on a re-clouded lot inferred], so the restart may never fire.

## Coverage, both fixes
- `StereoCommunity` only. Home stereos, cars and other radios: not covered [code]. No household path: those lots are never community stereos' lots.
- A: a stereo that was off is left to EA's hours check (on only if an on hour passed).
- Unmodded game [docs/405 §33, IL]: a community stereo is switched only by its daily on/off alarms, world load and build mode exit.

## Still to do
Port, selftests (recloud, recloudtrigger, saveguard, householdexempt, cloudedstereo), compile Steam + EA, EA game job (not written). Base job: repros `recloud-stereo-kept-ip` / `recloud-stereo-due-ip` on the gap2 branch; a home stereo and a reacting Sim are not in them.
