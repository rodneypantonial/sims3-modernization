namespace Ts3Fixes
{
    // docs/208: game-free compare rule of AutOffload.cs, so tools/selftest/autoffload can run it offline.
    public static class AutOffloadCore
    {
        // Broadcaster candidate lists (Mode R): 0 = same ids, order and distance flags; 1 = same (id, flag) pairs in another
        // order; 2 = anything else. Ids are compared by reference (the Sims themselves).
        public static int SeqClass(object[] w, bool[] wn, int nw, object[] r, bool[] rn, int nr)
        {
            if (nw != nr) return 2;
            bool same = true;
            for (int i = 0; i < nw; i++) same &= w[i] == r[i] && wn[i] == rn[i];
            if (same) return 0;
            for (int i = 0; i < nw; i++)
            {
                int at = -1;
                for (int j = 0; j < nr && at < 0; j++) if (r[j] == w[i]) at = j;
                if (at < 0 || rn[at] != wn[i]) return 2;
            }
            return 1;
        }
    }
}
