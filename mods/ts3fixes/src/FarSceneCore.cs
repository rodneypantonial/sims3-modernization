using System;

namespace Ts3Fixes
{
    // Game-independent rules of farscene (F2 of the far-Sim liveness design, 2026-12-18; game side FarScene.cs). No game types:
    // offline selftest tools/selftest/farview. Real time in microseconds, distances in cm.
    // Limits: 4 scene Sims at once, one new scene per 5 real s (the docs/325 build budget is LivenessCore's, shared with the floor).
    // A hidden scene Sim waits at most 10 real s for its fade test, then goes back to far; a fade lasts 1 s.
    public sealed class FarSceneCore
    {
        public const int kMaxLive = 4, kFewOnScreen = 2, kPlaceTries = 6;
        public const long kGapUs = 5000000, kWaitUs = 10000000, kFadeDoneUs = 1500000;
        public const int kObjMinCm = 200, kObjMaxCm = 600, kHhClearCm = 300;
        public const int PHidden = 0, PFading = 1;
        public const int Wait = 0, Fade = 1, GiveUp = 2;
        public const int AtSaveNone = 0, AtSaveShow = 1, AtSaveTake = 2;
        // K: triggers, refused by the build budget, no far candidate, no hidden build spot, built hidden, moved into the lot, no
        // place on the lot, shown (fade began after the test passed), given up (back to far), taken far, take refused, shown
        // before the test (sceneShownEarly, must be 0), household scope reached (must be 0), shown at a save, taken at a save,
        // lost (destroyed or rebuilt by another path), errors, in view while hidden (go-live rule 2 reason scene)
        public const int Triggers = 0, Budget = 1, NoCand = 2, NoSpot = 3, Built = 4, Moved = 5, NoPlace = 6, Shown = 7,
            GaveUp = 8, Taken = 9, TakeNo = 10, ShownEarly = 11, Player = 12, SaveShown = 13, SaveTaken = 14, Lost = 15,
            Errors = 16, InViewHidden = 17, kK = 18;
        public static readonly string[] kName = { "triggers", "budget", "nocand", "nospot", "built", "moved", "noplace", "shown",
            "gaveup", "taken", "takeno", "sceneShownEarly", "player", "saveShown", "saveTaken", "lost", "errors", "inViewHidden" };
        public readonly long[] K = new long[kK];
        long mLastUs = long.MinValue;

        // a new scene may start: limits only (the view's own rules are the caller's)
        // mutant: ["more than 4 scene Sims", "live < kMaxLive", "live <= kMaxLive"]
        // mutant: ["no gap between scenes", "us - mLastUs >= kGapUs", "true"]
        public bool MayCast(long us, int live) { return live < kMaxLive && (mLastUs == long.MinValue || us - mLastUs >= kGapUs); }
        public void Cast(long us) { mLastUs = us; }

        // design F2 step 1: a settled close view, not held (pause, save, travel, other modes), an open community lot in view
        // that is not the active household's home and has fewer than 2 NPC Sims on screen
        // mutant: ["a crowded lot triggers", "onScreen < kFewOnScreen", "true"]
        // mutant: ["the household's home lot triggers", "&& !homeLot", ""]
        public static bool Trigger(bool settled, bool close, bool held, bool open, bool homeLot, int onScreen)
        {
            return settled && close && !held && open && !homeLot && onScreen < kFewOnScreen;
        }

        // design F2 step 4: a spot on this lot, not on the active household's home lot, 2-6 m from the object, 3 m clear of every
        // household-scope Sim (nearest; int.MaxValue = none)
        // mutant: ["spot beside a household Sim", "hhCm >= kHhClearCm", "true"]
        // mutant: ["spot off the lot", "onLot && ", ""]
        public static bool SpotOk(bool onLot, bool homeLot, int objCm, int hhCm)
        {
            return onLot && !homeLot && objCm >= kObjMinCm && objCm <= kObjMaxCm && hhCm >= kHhClearCm;
        }

        // go-live rule 2 (docs/355 §4): a Sim is never made inside the camera view, except reason scene (docs/355 §4.1): a
        // scene Sim may be inside the view only while its opacity is 0
        // mutant: ["rule 2 lets a visible Sim into the view", "!inView || hidden", "true"]
        public static bool Rule2(bool inView, bool hidden) { return !inView || hidden; }

        // design F2 step 6, the fade test [awaiting fact 1: the exact test for "interaction running" and what shows at opacity 0]:
        // outfit loaded, a current interaction that is not a walk or an idle, its target on this lot
        // mutant: ["fade on a walk", "&& !walkOrIdle", ""]
        // mutant: ["fade before the outfit", "outfitLoaded && ", ""]
        public static bool LooksRight(bool outfitLoaded, bool hasInteraction, bool walkOrIdle, bool targetOnLot)
        {
            return outfitLoaded && hasInteraction && !walkOrIdle && targetOnLot;
        }

        // one frame of a hidden scene Sim: fade when the test passed, give up after 10 real s, else wait
        // mutant: ["never gives up", "ageUs >= kWaitUs ? GiveUp", "false ? GiveUp"]
        public static int Step(long ageUs, bool looksRight) { return looksRight ? Fade : ageUs >= kWaitUs ? GiveUp : Wait; }

        // design "Save safety": mid-fade = fully visible, still hidden = taken far before EA writes
        public static int AtSave(int phase) { return phase == PFading ? AtSaveShow : AtSaveTake; }

        public void Clear() { Array.Clear(K, 0, kK); mLastUs = long.MinValue; }

        // fixed names, read by the tour (tools/harness/queues/farsim-live-view-scene-1218.json)
        public string Line(string why, int live)
        {
            string l = "farscene: " + why + " live=" + live;
            for (int i = 0; i < kK; i++) l += " " + kName[i] + "=" + K[i];
            return l;
        }
    }
}
