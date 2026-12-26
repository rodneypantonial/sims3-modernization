using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Careers;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.ChildAndTeenUpdates;
using Sims3.Gameplay.EventSystem;
using Sims3.SimIFace;
using System;

namespace Ts3Fixes
{
    // boardgradevent (docs/12536), ON, read per call. No tuning value changes; the memory it leads to is the game's own.
    // [verified, decompiled]
    // Who graduates from the town school gets a GraduationEvent, which makes the graduation memory. BoardingSchool.RemoveCommon
    // gives a young adult graduate the diploma (always grade A) and the moodlets, but never sends the event, so no memory.
    // It makes the graduate's body itself, first thing, so the event can go out right after it.
    public static partial class Fixes
    {
        const int kBge = 120476;  // would (both arms) / fixed / errors

        static void ApplyBoardGrad()
        {
            Patch(typeof(BoardingSchool), "RemoveCommon", new Type[] { typeof(SimDescription), typeof(BoardingSchool.RemovalReasons), typeof(BoardingSchool.BoardingSchoolData) }, typeof(BgeHook), "GradHook", "GradOrig");
        }

        public class BgeHook
        {
            public static void GradHook(SimDescription student, BoardingSchool.RemovalReasons why, BoardingSchool.BoardingSchoolData bsd)
            {
                GradOrig(student, why, bsd);  // if EA throws there is no diploma, and no event either
                try
                {
                    if (why != BoardingSchool.RemovalReasons.Graduated || student == null || !student.YoungAdult) return;  // no diploma
                    Sim s = student.CreatedSim;
                    if (s == null || s.HasBeenDestroyed) return;
                    PatchCounters()[kBge]++;
                    if (!ShortcutOn("boardgradevent")) return;
                    EventTracker.SendEvent(new GraduationEvent(s, School.Grade.A, false));  // the diploma's grade, not valedictorian
                    PatchCounters()[kBge + 1]++;
                }
                catch (ResetException) { throw; }
                catch (Exception) { PatchCounters()[kBge + 2]++; }
            }
            public static void GradOrig(SimDescription student, BoardingSchool.RemovalReasons why, BoardingSchool.BoardingSchoolData bsd) { } // receives BoardingSchool.RemoveCommon's original body
        }

        // reflect_call Ts3Fixes.Fixes.BoardGradCheck: "run" = the hook is in, the switch name = its counters.
        public static object BoardGradCheck(string what)
        {
            if (what == "boardgradevent")
            {
                int[] c = PatchCounters();
                string line = what + " result (switch " + (ShortcutOn(what) ? "on" : "off") + "): would " + kBge + "=" + c[kBge] + ", fixed " + (kBge + 1) + "=" + c[kBge + 1] + ", errors " + (kBge + 2) + "=" + c[kBge + 2];
                DiagLine(line);
                return line;
            }
            if (what != "run") return "boardgrad <run|boardgradevent>";
            int hooks = EpSwapCount(typeof(BgeHook));
            return "boardgrad check: hooks " + hooks + " of 1; verdict: " + (hooks == 1 ? "OK" : "UNEXPECTED");
        }
    }
}
