# refs-lost on fountain sound handles (bugfix/refs-lost-handles-1229, 2026-12-29)
- [verified, log] quit-freeze-on-ea page-in of 0xF5900033BA9E8C60 left Fountain.mSoundHandle and mVfxHandle null; a later page-out had the effect again, a later one did not.
- [verified, IL] Fountain.RefreshSoundAndEffects stops both and restarts only if not IsExtremeCold (below 32 F); OnStartup, OnFreeze, OnThaw call it. FountainJet does the same with its own mSoundHandle. Both implement IReactToExtremeCold.
- [inferred] It was freezing at that page-in: temperature is not logged. `recloud refs cold-off <id>:Type.field` now marks an excused handle; a refs-lost line for a fountain now means it was not cold.
- Fix: RecloudCore.ColdStopped (those two fields, only while cold). Selftest only, no gate, no game run, needs fold.
- Open: the fx census still reads differs for the cold fountain; Stereo.mSoundHandle/mSoundBroadcaster/mPlayingStationsData refs-lost in older runs not analysed.
