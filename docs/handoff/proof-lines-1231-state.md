# proof-lines-1231: state at the context cap

Table of lines: proof-lines-1231.md. Nothing run in game.

Commits: 939f2efe21 (part two B lines), 6283a4905e (far NPCs not counted in route cross; `CbRulesLine` moved below the originals in CloudedSpecial.cs).

Left to do for 6283a4905e:
- Read the result of the last test run (cloudedcensusflags, keepkinds, cloudedcensus, epcensus, namedwarphold, visitorcount): `C:\Users\RPantonial\AppData\Local\Temp\claude\07c19c0e4c936e25\a471dbe4-6668-418f-b998-639bdc1355eb\tasks\b9es71n2f.output`. Not read.
- Rerun recloud, recloudtrigger, rhcloud if the run at `...\scratchpad\pl-final.log` is incomplete or failed.
- Rebuild: `TS3_REF_DIR=<main checkout>/game-copy/assemblies node tools/setup/build-fixes.ts`. The last build had the `!far` fix but not the method move.

Known failures: cloudedini and rhquery fail on base 60c113beb5 too. cloudedcensusflags passes on base and failed on 3319d80fcf (two surviving mutants, "special: warp" and "special: tomb lot"); the method move is the intended fix.
