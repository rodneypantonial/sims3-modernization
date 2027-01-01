namespace Ts3Agent
{
    // Game-independent verdict of rh_jig (tools/selftest/rhjig checks it).
    public static class RhJigCore
    {
        // noted = jig id remembered by "note" (0 = none yet); n = two-person jigs standing where City Hall's award jig stands.
        public static string Verdict(bool ceremony, ulong jig, ulong noted, int n)
        {
            if (!ceremony) return "closed";
            if (jig == 0) return "none";
            if (noted != 0 && jig != noted) return "other";
            if (n != 1) return "count";
            return "ok";
        }
    }
}
