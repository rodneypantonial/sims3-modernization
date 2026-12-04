namespace Ts3Fixes
{
    // Clouded lever 3 (docs/370 §45): world-type rules of the cloudedborn mark, per hook instead of per world type.
    // Game-independent; self-check tools/selftest/cloudedworldtypes. Switch kCloudedWorldTypes (default off): off keeps the
    // P1 rules (rule 12 refuses every lot of a future world, ObjectSpawner pinned on vacation and future worlds).
    // hooked = the arrival-pass hook (CauseEffectService.PostFutureWorldLoadProcess) went in; without it the lever is off.
    public static class CloudedWorldTypes
    {
        public const string kWhyDescendant = "future world: descendant home pick reads lot cost and emptiness";
        public const string kPinCauseEffect = "cause-effect spawner (future arrival repopulates at random)";
        public const string kPinTimeStatue = "time statue (future arrival builds it from a Sim, buffs the Sim)";

        public static bool FutureOn(bool future, bool on, bool hooked) { return future && on && hooked; }

        // Rule 12 per lot. FutureDescendantService.BuildAvailableLotLists reads cost and World.LotIsEmpty of every plain
        // residential lot at arrival and moves descendant households in: a born lot reads empty and cheap, so the pick
        // differs. Only residential lots stay refused; commercial lots have no future-world lot pass that a page-in cannot
        // replay (CauseEffectService pass: Replay below).
        public static bool FutureRefuses(bool future, bool on, bool hooked, bool residential)
        {
            if (!future) return false;
            return !FutureOn(future, on, hooked) || residential;
        }

        // ObjectSpawner's world-start statics are no-ops: no vacation pre-spawn (a vacation world's born load is always its
        // first arrival, IsTravelling && IsNewGame, so the 2 random rolls per spawner run: pin kept), no spawner warnings.
        // A future world is quiet with the lever: only cause-effect spawners skip their alarm there, and Pin keeps them.
        public static bool SpawnerQuiet(bool future, bool vacation, bool warnings, bool on, bool hooked)
        {
            return !vacation && !warnings && (!future || FutureOn(future, on, hooked));
        }

        // the pin the lever adds for one object on a future world (null = none)
        public static string Pin(bool futureOn, bool ceSpawner, bool timeStatue)
        {
            if (!futureOn) return null;
            if (ceSpawner) return kPinCauseEffect;
            if (timeStatue) return kPinTimeStatue;
            return null;
        }

        // CauseEffectService's arrival pass, replayed on one born lot at page-in. pass: -1 not run yet, 0 ran without a
        // world-state change (no lot step), 1 ran dirty, non-dystopia (meteor/rock/fire dispose, then CleanUpForMoving),
        // 2 ran dirty, dystopia (CleanUpForMoving only). bornAtPass: the lot was still born when the pass ran; a lot paged
        // in before it was live for EA's own pass.
        public const int kReplayClean = 1, kReplayMeteor = 2;
        public static int Replay(int pass, bool bornAtPass)
        {
            if (!bornAtPass || pass < 1) return 0;
            return pass == 1 ? kReplayClean | kReplayMeteor : kReplayClean;
        }
    }
}
