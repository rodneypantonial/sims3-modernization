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
        // differs. pickServed = the pick hook went in (lever 3b, docs/370 §46): born lots then get the cost and emptiness the
        // mark recorded with EA's own UpdateCachedCost, and the picked lot pages in at MoveOut / MoveIn, so residential lots
        // are cloudable too. Without it only residential lots stay refused; commercial lots have no future-world lot pass
        // that a page-in cannot replay (CauseEffectService pass: Replay below).
        public static bool FutureRefuses(bool future, bool on, bool hooked, bool residential, bool pickServed)
        {
            if (!future) return false;
            return !FutureOn(future, on, hooked) || (residential && !pickServed);
        }

        // the descendant pick's two reads for one lot: a lot still born at the pick with a mark record is served from the
        // record, any other lot is read live (EA's own calls). Returns true = served.
        public static bool PickServed(bool bornNow, bool recorded) { return bornNow && recorded; }

        // EA's wealth bucket of BuildAvailableLotLists: 0 ultra poor, 1 poor, 2 middle, 3 rich
        public static int Bucket(int cost, int[] thr, int[] idx)
        {
            if (cost < thr[idx[1]]) return 0;
            if (cost < thr[idx[2]]) return 1;
            if (cost < thr[idx[3]]) return 2;
            return 3;
        }

        // ObjectSpawner's world-start statics are no-ops: no vacation pre-spawn (a vacation world's born load is always its
        // first arrival, IsTravelling && IsNewGame, so the 2 random rolls per spawner run: pin kept), no spawner warnings.
        // A future world is quiet with the lever: only cause-effect spawners skip their alarm there, and Pin keeps them.
        public static bool SpawnerQuiet(bool future, bool vacation, bool warnings, bool on, bool hooked)
        {
            return !vacation && !warnings && (!future || FutureOn(future, on, hooked));
        }

        // the pin the lever adds for one object on a future world (null = none). ceDirty: CauseEffectService's
        // WorldStateDirty read at the mark (null = unread). The arrival pass touches spawners only when dirty, and a dirty
        // state always differs from the previous one (SetCurrentCauseEffectWorldState returns on equal), so dirty = clear +
        // random repopulate (pin) and clean = no spawner step at all (no pin, exact). Unread pins.
        public static string Pin(bool futureOn, bool ceSpawner, bool timeStatue, bool? ceDirty)
        {
            if (!futureOn) return null;
            if (ceSpawner && ceDirty != false) return kPinCauseEffect;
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
