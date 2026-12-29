# Handoff: stereo keep port to the clouding release line (stereo-keep-1229)

Port done (`kCloudedStereoState`, default ON, docs/405 section 36). Compiles for Steam and EA. recloud (239 mutants), recloudtrigger, saveguard, householdexempt pass (run before the last one-line `TimeUnit` name fix). `CloudedStereo.cs` is not ported (main agent's decision).

Game results of docs/405 section 33: due case PASS in rerun30; kept case PASS in rerun28 (rerun27 was hollow for both).

## Still to do: the EA game queue (not written, context limit)
1. Port the harness ops and repros from `bugfix/gap2-festival-fix8-1227`: `2297bc8e9` (ops `recloud-stereo:on|out|state`, `StereoReproHours`, sites.json entry, selftest), `7b6c2974f`, then the later `recloud-stereo` changes in `58d5bc057` and `e919bf7c9` (wait guards, repros run at 1:00). Repro names `recloud-stereo-kept-ip` / `recloud-stereo-due-ip`.
2. New job: a playing community stereo and a playing home stereo (pick a home without the player's household), cloud, bring back; read before and after: on, station, sound handle, `Sound.IsPlaying()`, broadcaster, one nearby Sim that reacts to music. Sound null or stopped after the return proves a restart is needed. New save names, absent from the harness store too.
3. Length from history: kept 7.6 min, due 8.7 to 17.5 min (rerun28 / rerun30 logs); about 35 to 45 min with the new job (estimate).
