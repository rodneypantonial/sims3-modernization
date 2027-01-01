namespace Ts3Agent
{
    // Game-independent decisions of rh_door (tools/selftest/rhdoor checks it).
    public static class RhDoorCore
    {
        public const int kTries = 6, kPolls = 60;

        // after the cancel: listed = still on the hole's use list; hidden = the product's inside test; flagged = any hidden flag
        public static string Waiting(bool listed, bool hidden, bool flagged, int polls)
        {
            if (!listed) return "next";
            if (!hidden && !flagged) return "send";
            return polls < kPolls ? "wait" : "next";
        }

        // recloud-poll answer after the request
        public static string Answer(string a, string lotHex)
        {
            if (a == null || a.IndexOf("lot=" + lotHex) < 0) return a != null && a.IndexOf("REFUSED") >= 0 ? "next" : "wait";
            if (a.IndexOf(" recloud out lot=") >= 0) return "out";
            if (a.IndexOf("at the door") >= 0) return "held";
            return a.IndexOf(" refused lot=") >= 0 ? "next" : "wait";
        }

        public static bool MayTry(int tries) { return tries < kTries; }

        public static string Who(int desc, int live) { return desc == 1 && live <= 1 ? "once" : "bad"; }
    }
}
