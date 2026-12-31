# Other-Sims port: selftests of the 11 untested cores (2027-01-01)

- Added tools/selftest/othersims-core (nine cores) and tools/selftest/simrows (SimRowsCore, ItemIdCore). Both pass.
- Open: no marker lines added to the core files and none run (the scope guard allows these runs only to the merger). Add them before the fold.
- Open: selftest-pure.txt has no entry for the two new runs; gate-check and selftest-all not run here.
- Finding [inferred]: SimRowsCore.Keys (mods/ts3fixes/src/SimRowsCore.cs) takes a false op-6 answer 0 as the end of the list, so a channel
  that stops after a send gives a partial or empty list instead of null; unlike Get it does not ask again after reading the bits.
