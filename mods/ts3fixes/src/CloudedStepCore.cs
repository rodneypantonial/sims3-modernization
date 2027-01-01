namespace Ts3Fixes
{
    // Freeze limit for clouding and far-Sim steps (2026-12-31): a step in play blocks the main thread at most 200 ms, target 50 ms.
    // Pure part (tools/selftest/costlines): nesting, the longest inner part, totals and the texts. No allocation at or under kLogUs.
    // One step = the outermost open scope. A scope that yielded (a new root frame began meanwhile) is no single step: dropped, counted.
    public static class CloudedStepCore
    {
        public const long kLogUs = 50000;
        public const int kFrame = 1, kChecks = 2, kFinish = 3, kRestore = 4, kRecloud = 5, kPageAll = 6, kFirst = 7, kSlice = 8, kChooseLot = 9, kFarFrame = 10, kSimCheck = 11, kRepro = 12, kFarT4 = 13, kFarScan = 14, kPageIn = 15, kFlush = 16, kFarTake = 17, kFarReturn = 18, kSavePages = 19, kEvent = 20, kOsStep = 21, kOsAct = 22, kOsPass = 23, kOsWalk = 24, kOsTheft = 25, kOsGoods = 26;
        public static readonly string[] Names = { "-", "cb-step", "run-checks", "pagein-finish", "restore", "recloud", "page-all", "page-first", "pagein-slice", "choose-lot", "far-frame", "sim-check", "repro", "far-t4", "far-scan", "pagein", "flush", "far-take", "far-return", "save-pages", "event", "os-step", "os-act", "os-pass", "os-walk", "os-theft", "os-goods" };

        const int kDeep = 8;
        static readonly long[] sT0 = new long[kDeep], sInUs = new long[kDeep], sInChain = new long[kDeep];
        static readonly ulong[] sInLot = new ulong[kDeep];
        static readonly int[] sInObj = new int[kDeep];
        static int sDepth, sGen;
        public static readonly long[] MaxUs = new long[Names.Length];   // longest per path, nested ones too
        public static readonly bool[] Ran = new bool[Names.Length];     // false = the path never reported: "-" in the summary
        public static int Over, Yielded;   // outermost steps over kLogUs; scopes dropped because they yielded
        public static long Us, Chain, InUs; public static ulong Lot; public static int Obj;   // the step End just answered true for

        public static void Reset() { sDepth = 0; sGen++; Over = 0; Yielded = 0; for (int i = 0; i < MaxUs.Length; i++) { MaxUs[i] = 0; Ran[i] = false; } }

        // root = the frame pump itself, never nested: it clears what a scope that never ended left open
        // mutant: ["a root keeps leaked scopes", "if (root) { sDepth = 0; sGen++; }", ""]
        public static int Begin(long now, bool root)
        {
            if (root) { sDepth = 0; sGen++; }
            if (sDepth >= kDeep) return -1;
            sT0[sDepth] = now; sInUs[sDepth] = 0; sInChain[sDepth] = 0; sInLot[sDepth] = 0; sInObj[sDepth] = 0;
            return (sGen & 0xFFFFFF) << 4 | sDepth++;
        }

        // true = the outermost scope closed over the limit: log it (Us, Chain, InUs, Lot, Obj)
        // mutant: ["yielded scope counted", "if (token >> 4 != (sGen & 0xFFFFFF) || (token & 15) >= sDepth) { Yielded++; return false; }", ""]
        // mutant: ["limit ignored", "us <= kLogUs", "us < 0"]
        // mutant: ["nested step logged too", "if (d > 0)", "if (d > 99)"]
        // mutant: ["the last inner part wins", "if (us > sInUs[d - 1])", "if (us >= 0)"]
        // mutant: ["inner lot lost", "if (lot == 0) { lot = sInLot[d]; obj = sInObj[d]; }", ""]
        public static bool End(int token, int path, ulong lot, int obj, long now)
        {
            if (token < 0) return false;
            if (token >> 4 != (sGen & 0xFFFFFF) || (token & 15) >= sDepth) { Yielded++; return false; }
            int d = token & 15; sDepth = d;
            long us = now - sT0[d];
            Ran[path] = true;
            if (us > MaxUs[path]) MaxUs[path] = us;
            if (lot == 0) { lot = sInLot[d]; obj = sInObj[d]; }
            if (d > 0)
            {
                if (us > sInUs[d - 1]) { sInUs[d - 1] = us; sInChain[d - 1] = sInChain[d] << 8 | (uint)path; sInLot[d - 1] = lot; sInObj[d - 1] = obj; }
                return false;
            }
            if (us <= kLogUs) return false;
            Over++; Us = us; Chain = sInChain[0]; InUs = sInUs[0]; Lot = lot; Obj = obj;
            return true;
        }

        // Only a positive sign names a screen. A freeze flag, a trip or an unstarted world without a screen may be play: unknown (= play for the verdict)
        // mutant: ["save barrier in play hidden", "if (barrier || travelling || !started) return \"unknown\";", "if (barrier) return \"save\";"]
        // mutant: ["load screen reads as play", "if (screen || quitting) return \"load\";", ""]
        // mutant: ["save screen reads as play", "if (saving) return \"save\";", ""]
        public static string State(bool saving, bool screen, bool quitting, bool barrier, bool travelling, bool started, bool paused, bool interactive)
        {
            if (saving) return "save";
            if (screen || quitting) return "load";
            if (barrier || travelling || !started) return "unknown";
            if (paused) return "pause";
            return interactive ? "play" : "unknown";
        }

        // mutant: ["a path that never ran reads 0.0", "(Ran[i] ? Ms(MaxUs[i]) : \"-\")", "Ms(MaxUs[i])"]
        static string Ms(long us) { return (us / 1000.0).ToString("F1", System.Globalization.CultureInfo.InvariantCulture); }
        // inner= the longest inner part, outer to inner ("run-checks>pagein-finish"); "-" when nothing inside was timed
        public static string Line(int path, string state)
        {
            string c = "";
            for (long x = Chain; x != 0; x >>= 8) c += (c.Length == 0 ? "" : ">") + Names[(int)(x & 255)];
            return "clouding-step: ms=" + Ms(Us) + " path=" + Names[path] + " lot=0x" + Lot.ToString("X16") + " objects=" + Obj + " state=" + state
                + " inner=" + (c.Length == 0 ? "-" : c) + " inner-ms=" + Ms(InUs);
        }
        public static string Summary(string at)
        {
            string s = "clouding-step summary: at=" + at + " over50=" + Over + " yielded=" + Yielded;
            for (int i = 1; i < Names.Length; i++) s += " " + Names[i] + "=" + (Ran[i] ? Ms(MaxUs[i]) : "-");
            return s;
        }
    }
}
