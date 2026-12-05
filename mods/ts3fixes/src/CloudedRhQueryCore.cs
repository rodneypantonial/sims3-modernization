using System;
using System.Collections.Generic;

namespace Ts3Fixes
{
    // docs/370 sec. 56 kCloudedRabbitHoleDeferredQuery (default off, needs kCloudedRabbitHoleLive): a rabbit-hole query pages in only
    // what its caller uses. Pure rules (offline self-test tools/selftest/rhquery). Game code: CloudedRhQuery.cs.
    public static class CloudedRhQueryCore
    {
        // what a reader site uses from a rabbit-hole query result (docs/370 sec. 56.1)
        public const int kUnknown = 0;   // not classified: page in every out row (rh-live behaviour, fail closed)
        public const int kCount = 1;     // count / exists only: answered from the records, or one lot when nothing loaded matches
        public const int kServe = 2;     // type / position / lot only: not built as a stand-in yet (fails closed like kUnknown)
        public const int kPick = 3;      // picks one, then uses it: the pick runs on loaded objects + records, only the winner pages in
        public const int kAll = 4;       // iterates all and touches each: every out row (exact needs it)

        // stable type key of a record (FNV-1a of the full type name; the record survives across sessions in the skip list)
        public static uint TypeHash(string fullName)
        {
            uint h = 2166136261u;
            if (fullName != null) foreach (char c in fullName) { h ^= c; h *= 16777619u; }
            return h == 0 ? 1u : h;   // 0 = no record
        }

        // closest pick (EA keeps the first strictly closer candidate): the out record to page in, or -1 when a loaded candidate is
        // strictly closer than every out one (or there is none). A tie pages in (the caller then sees both: as vanilla).
        public static int PickClosest(float loadedBestSq, float[] outSq)
        {
            int best = -1;
            float b = loadedBestSq;
            if (outSq == null) return -1;
            for (int i = 0; i < outSq.Length; i++)
                if (outSq[i] <= b && (best < 0 || outSq[i] < outSq[best])) { best = i; b = outSq[i]; }
            return best;
        }

        // uniform pick over loaded + out candidates (one draw, as EA's one RandomUtil call): index < loaded = a loaded one,
        // else out record (index - loaded) pages in
        public static int PickRandom(int loaded, int outCount, int draw)
        {
            int n = loaded + outCount;
            if (n <= 0) return -1;
            return draw < 0 ? 0 : draw >= n ? n - 1 : draw;
        }

        // exists: a loaded match answers it; else one out record pages in (0), else none (-1)
        public static int ExistsPick(int loadedMatches, int outMatches)
        {
            return loadedMatches > 0 || outMatches <= 0 ? -1 : 0;
        }

        // the records are complete for the out rows: every out rabbit-hole row has at least one record (old lists have none)
        public static bool Complete(int outRows, int outRowsWithRecords)
        {
            return outRows == outRowsWithRecords;
        }

        // site -> class: "<declaring type full name>.<method>"; anything else is kUnknown (fail closed)
        static readonly Dictionary<string, int> sSites = new Dictionary<string, int>();
        public static void Site(string key, int cls) { sSites[key] = cls; }
        public static int Classify(string key)
        {
            int c;
            return key != null && sSites.TryGetValue(key, out c) ? c : kUnknown;
        }

        public static uint FloatBits(float f) { return BitConverter.ToUInt32(BitConverter.GetBytes(f), 0); }
        public static float BitsFloat(uint u) { return BitConverter.ToSingle(BitConverter.GetBytes(u), 0); }
    }
}
