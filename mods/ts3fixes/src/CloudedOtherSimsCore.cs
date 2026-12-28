// docs/12392 section 2: types, acts and the lot rule for the Sims the visitor clear leaves out (pure; game side in CloudedOtherSims.cs).
using System;

namespace Ts3Fixes
{
    public static class OtherSimsCore
    {
        // types (one rule, one log name, one hold-back name each)
        public const int kNotMine = 0, kStaff = 1, kTourist = 2, kPaparazzi = 3, kDeer = 4, kRaccoon = 5, kGenie = 6,
                         kService = 7, kUnicorn = 8, kVehicle = 9, kRider = 10, kCarrier = 11, kHomeless = 12, kTied = 13;
        public const int kTypes = 14;
        static readonly string[] sTypes = { "none", "staff", "tourist", "paparazzi", "deer", "raccoon", "genie", "service",
                                            "unicorn", "vehicle", "rider", "carrier", "homeless", "tied" };
        public static string TypeName(int type) { return type < 0 || type >= kTypes ? sTypes[kNotMine] : sTypes[type]; }

        // acts; kPass: not one of these types, the caller's own rule decides
        public const int kHold = 0, kLeave = 1, kPass = 2;
        public static string ActName(int act) { return act == kLeave ? "leave" : act == kPass ? "pass" : "hold"; }

        // first matching type wins
        public static int Type(bool tied, bool onDuty, bool genie, bool deer, bool raccoon, bool unicorn, bool paparazzi,
                               bool tourist, bool role, bool rides, bool carries, bool inVehicle, bool homeless)
        {
            if (tied) return kTied;
            if (onDuty) return kService;
            if (genie) return kGenie;
            if (deer) return kDeer;
            if (raccoon) return kRaccoon;
            if (unicorn) return kUnicorn;
            if (paparazzi) return kPaparazzi;
            if (tourist) return kTourist;
            if (role) return kStaff;
            if (rides) return kRider;
            if (carries) return kCarrier;
            if (inVehicle) return kVehicle;
            if (homeless) return kHomeless;
            return kNotMine;
        }

        // the lot level: every holder must leave or pass, else nobody is asked to leave
        public static bool LotMayClear(int holders, int hold, int household)
        {
            return holders > 0 && hold == 0 && household == 0;
        }

        // holdList: comma separated type names; whole names only
        public static bool HeldBack(int type, string holdList) { return HeldBy(type, null, holdList) != null; }

        // the entry that holds this Sim: its type ("service") or its type and kind ("service.butler"); null = not held
        public static string HeldBy(int type, string sub, string holdList)
        {
            if (string.IsNullOrEmpty(holdList)) return null;
            string name = TypeName(type);
            foreach (string part in holdList.Split(','))
            {
                string p = part.Trim();
                if (string.Equals(p, name, StringComparison.OrdinalIgnoreCase)) return p;
                if (!string.IsNullOrEmpty(sub) && string.Equals(p, name + "." + sub, StringComparison.OrdinalIgnoreCase)) return p;
            }
            return null;
        }

        // the round of the exit and the next one: the lot is not paged out (docs/12392 2.3 point 4)
        public static bool LeavingHolds(int exitRound, int nowRound) { return nowRound - exitRound <= 1; }

        // log fields stay on one line
        public static string OneLine(string s) { return s == null ? "?" : s.Replace('\r', ' ').Replace('\n', ' '); }

        // a started exit: the body is gone or off the lot; still there after limitMin sim-minutes; else wait
        public const int kExitWait = 0, kExitLeft = 1, kExitTimeout = 2;
        public static int Exit(bool gone, bool onLot, double sinceMin, double limitMin)
        {
            return gone || !onLot ? kExitLeft : sinceMin >= limitMin ? kExitTimeout : kExitWait;
        }
    }
}
