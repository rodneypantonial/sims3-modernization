using System;
using System.Collections.Generic;

namespace Ts3Fixes
{
    // cloudedrecloudcagedpets: what a re-cloud page-out does to one pet or cage before the lot goes out. Pure, offline test
    // tools/selftest/petsettle.
    public static class RecloudPetCore
    {
        public const int kCancel = 0, kLand = 1, kUnflag = 2, kFinish = 3, kPlace = 4, kStop = 5;
        public struct Pet { public bool Users, PlayerUser, Flying, LandingZone, Dead, Caged, Mourned, Limbo, Loose; }

        // does an object's use keep the lot before the settle step? Not when that step cancels it (a pet or cage, other Sims only).
        public static bool UseHolds(bool settles, int users, bool playerUser)
        {
            return !settles || users == 0 || playerUser;
        }

        // order: other Sims' actions are cancelled first, then the object is reset
        public static List<int> Plan(Pet p)
        {
            List<int> a = new List<int>();
            if (p.PlayerUser) return a;   // nothing of a household, selected or unknown Sim is touched
            if (p.Users) a.Add(kCancel);
            if (p.Flying) a.Add(kLand);
            if (p.LandingZone) a.Add(kUnflag);
            if (p.Dead && p.Caged && !p.Mourned) a.Add(kFinish);   // the cage's mourn broadcaster = EA's steps ran: never twice
            if (p.Limbo) a.Add(kPlace);
            else if (p.Loose && !p.Dead) a.Add(kStop);
            return a;
        }

        // null = resting
        public static string Unrested(Pet p)
        {
            if (p.PlayerUser) return "in use by a household or unknown Sim";
            if (p.Users) return "still in use";
            if (p.Flying) return "still flying";
            if (p.LandingZone) return "still a landing zone";
            if (p.Dead && p.Caged && !p.Mourned) return "death not finished";
            if (p.Limbo) return "not placed";
            return null;
        }

        public delegate long Clock();   // us

        public const string kStepWait = "wait a step";

        // items next..n-1 until the budget is used (at least one a call); more = call again with the same next. A non-null
        // answer of an item ends the walk and is returned.
        public static string Slice(int n, ref int next, Converter<int, string> one, Clock now, long budgetUs, out bool more)
        {
            more = false;
            long t0 = now();
            while (next < n)
            {
                string why = one(next);
                if (why == kStepWait) { more = true; return null; }
                if (why != null) return why;
                next++;
                if (next < n && now() - t0 >= budgetUs) { more = true; break; }
            }
            return null;
        }

        // cancel/reset, then read again; a reason here is an error path (the lot stays loaded, next scan tries again)
        public static string Settle(Converter<int, Pet> read, Action<int> act)
        {
            foreach (int a in Plan(read(0))) act(a);
            return Unrested(read(1));
        }
    }
}
