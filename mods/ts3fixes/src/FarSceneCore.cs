using System;

namespace Ts3Fixes
{
    // Game-independent rules of farscene (F2 of the far-Sim liveness design, 2026-12-18; game side FarScene.cs). No game types:
    // offline selftest tools/selftest/farview. Real time in microseconds, distances in cm.
    // Limits: 4 scene Sims at once, one new scene per 5 real s (the docs/325 build budget is LivenessCore's, shared with the floor).
    // A hidden scene Sim waits at most 10 real s for its fade test, then goes back to far (held at most 30 more real s while a
    // household-scope Sim or a viewer is near: Hold, F4's hold); a fade lasts 1 s. Script has no opacity
    // getter (PR #3 Read 2): the scene keeps its own flag, the phase (PHidden = opacity 0 asked by us, PFading = fade asked).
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
        // lost (destroyed or rebuilt by another path), errors, in view while hidden (go-live rule 2 reason scene), held outfits
        // re-set (fact 2), EA's low-detail hide flag cleared on a hidden Sim (fact 2), given up because the map view opened,
        // give-ups held near a household Sim or a viewer (Hold, F4's hold)
        public const int Triggers = 0, Budget = 1, NoCand = 2, NoSpot = 3, Built = 4, Moved = 5, NoPlace = 6, Shown = 7,
            GaveUp = 8, Taken = 9, TakeNo = 10, ShownEarly = 11, Player = 12, SaveShown = 13, SaveTaken = 14, Lost = 15,
            Errors = 16, InViewHidden = 17, OutfitSet = 18, LowLod = 19, MapView = 20, Held = 21, kK = 22;
        public static readonly string[] kName = { "triggers", "budget", "nocand", "nospot", "built", "moved", "noplace", "shown",
            "gaveup", "taken", "takeno", "sceneShownEarly", "player", "saveShown", "saveTaken", "lost", "errors", "inViewHidden",
            "outfitSet", "lowLod", "mapView", "held" };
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

        // design F2 step 6, the fade test (fact 1, PR #3 Read 1 as corrected in round 3): outfit loaded, the current interaction on its
        // target (OnTarget), not a walk [guess: Terrain.GoHere, or a target that is the terrain or the Sim itself], its target on this lot
        // mutant: ["fade on a walk", "&& !walk", ""]
        // mutant: ["fade before the outfit", "outfitLoaded && ", ""]
        // mutant: ["fade before the target", "&& onTarget", ""]
        public static bool LooksRight(bool outfitLoaded, bool onTarget, bool walk, bool targetOnLot)
        {
            return outfitLoaded && onTarget && !walk && targetOnLot;
        }

        // fact 1, PR #3 Read 1, Read 1+2 follow-up and round 3: "the interaction has started on its target". Idle (empty queue, no
        // current interaction: EA idles outside the queue) is not, nor a posture transition or a route. Then, in this order:
        //   1. a social's approach route is done (the A side's flag; for the B side its linked A; read by reflection, unreadable =
        //      not yet): yes;
        //   2. StandardEntry was called: yes until StandardExit (the 33 socials and the object interactions that call it);
        //   3. neither signal: the generic fallback (current, no transition, not routing; the 56 socials and the interactions that
        //      never call StandardEntry), once it has held for kFallbackUs on the same interaction [our rule, guess: a route inside
        //      Run starts well within that; it keeps a fade off the moment Run is entered] [awaiting test: summary live check 4].
        public const long kFallbackUs = 2000000;
        // mutant: ["idle fades", "if (!current || transition || routing) return false;", "if (transition || routing) return false;"]
        // mutant: ["fade in a transition", "!current || transition || routing", "!current || routing"]
        // mutant: ["fade while routing", "!current || transition || routing", "!current || transition"]
        // mutant: ["approach flag ignored", "if (approachDone) return true;", ""]
        // mutant: ["entered and exited still on target", "if (entered) return !exited;", "if (entered) return true;"]
        // mutant: ["fallback at once", "settledUs >= kFallbackUs", "settledUs >= 0"]
        // mutant: ["no fallback", "return settledUs >= kFallbackUs;", "return false;"]
        public static bool OnTarget(bool current, bool transition, bool routing, bool approachDone, bool entered, bool exited, long settledUs)
        {
            if (!current || transition || routing) return false;
            if (approachDone) return true;
            if (entered) return !exited;
            return settledUs >= kFallbackUs;
        }

        // fact 2 and Read 1 §2 (rounds 2 and 3): the outfit is loaded when no delayed (spin) swap is open, no instant set is held by
        // unseenoutfitdefer, and a held set we re-ran has landed (the native read-back answers the key we re-set). Opacity 0 does not
        // stall a spin change (Read 1b).
        // mutant: ["spin swap open", "!pending && ", ""]
        // mutant: ["held set ignored", "&& !held", ""]
        // mutant: ["re-set not landed", "&& landed", ""]
        public static bool OutfitLoaded(bool pending, bool held, bool landed) { return !pending && !held && landed; }

        // one frame of a hidden scene Sim: fade when the test passed, give up after 10 real s, else wait
        // mutant: ["never gives up", "ageUs >= kWaitUs ? GiveUp", "false ? GiveUp"]
        public static int Step(long ageUs, bool looksRight) { return looksRight ? Fade : ageUs >= kWaitUs ? GiveUp : Wait; }

        // F4's hold, shared (Rodney 2026-12-18, PR #3 question 6: "use the same hold"): a take far while a household-scope Sim is
        // within 80 m, or while a viewer is inside FS-16's wake distance (the caller passes 0 then: UhHoldStays false, a take there
        // is rebuilt on the next near wake), is held. farscenelease's lease clock (FarLeaseCore.Step) and F2's own give-up read it.
        public const int kHhNearCm = 8000;
        public const long kHoldMaxUs = 30000000;
        public const int HoldNo = 0, HoldWait = 1, HoldOver = 2;
        // mutant: ["a household Sim near does not hold", "holdCm < kHhNearCm", "false"]
        public static bool HoldNear(int holdCm) { return holdCm < kHhNearCm; }

        // F2's give-up under the hold: not near = give up now; near = wait, at most 30 real s (heldUs: since the hold began), then
        // the give-up runs as before (the take far)
        // mutant: ["the hold has no maximum", "heldUs >= kHoldMaxUs ? HoldOver", "false ? HoldOver"]
        // mutant: ["the hold is ignored", "if (!HoldNear(holdCm)) return HoldNo;", "return HoldNo;"]
        public static int Hold(int holdCm, long heldUs)
        {
            if (!HoldNear(holdCm)) return HoldNo;
            return heldUs >= kHoldMaxUs ? HoldOver : HoldWait;
        }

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
