using System;
using System.Collections.Generic;
using Ts3Fixes;

static class ScanTest
{
    static int sBad, sReads;
    static void Check(bool ok, string what) { if (!ok) { sBad++; Console.WriteLine("FAIL " + what); } }

    // a made-up world: Sim id to the lot it is on; a Sim that died or is hidden is not in the list
    static Dictionary<int, int> sWorld = new Dictionary<int, int>();
    static int[] Read() { sReads++; List<int> l = new List<int>(); foreach (KeyValuePair<int, int> e in sWorld) l.Add(e.Key * 100 + e.Value); return l.ToArray(); }
    static bool On(int[] sims, int lot) { foreach (int s in sims) if (s % 100 == lot) return true; return false; }

    static int Main()
    {
        ScanOnce<int[]> scan = new ScanOnce<int[]>();
        ScanMake<int[]> read = Read;
        scan.Get(read); scan.Get(read);
        Check(sReads == 2, "closed reads every time");

        // the same answers as a full read, slice after slice, with the world changed between slices
        Random r = new Random(1);
        for (int slice = 0; slice < 500; slice++)
        {
            for (int n = 0; n < 4; n++)
            {
                int id = r.Next(1, 9);
                if (r.Next(3) == 0) sWorld.Remove(id); else sWorld[id] = r.Next(1, 6);   // leaves, dies, hides / arrives, moves
            }
            sReads = 0;
            scan.Open();
            for (int lot = 1; lot < 6; lot++) Check(On(scan.Get(read), lot) == On(Read(), lot), "slice " + slice + " lot " + lot);
            scan.Close();
            Check(sReads == 6, "one shared read a slice, got " + (sReads - 5));
            if (sBad != 0) break;
        }

        // closed again after a slice: a Sim arriving now is seen at once
        sWorld.Clear(); scan.Open(); scan.Get(read); scan.Close(); sWorld[1] = 3;
        Check(On(scan.Get(read), 3), "read after Close is fresh");
        // Open with no Close before it (a slice cut short) starts over
        sWorld.Clear(); scan.Open(); scan.Get(read); sWorld[1] = 3; scan.Open();
        Check(On(scan.Get(read), 3), "Open drops the old value");
        scan.Close();

        scan.Open();
        try { scan.Get(delegate { throw new InvalidOperationException(); }); Check(false, "throw passes through"); } catch (InvalidOperationException) { }
        Check(scan.Get(delegate { return null; }) == null, "null passes through");
        sReads = 0; scan.Get(read);
        Check(sReads == 1, "throw and null store nothing");

        IdBuffer buf = new IdBuffer();
        buf.Give(buf.Take(false)); List<ulong> a = buf.Take(false); a.Add(7); List<ulong> nested = buf.Take(false);
        Check(!ReferenceEquals(a, nested), "a nested caller gets its own list");
        buf.Give(a);
        List<ulong> old = buf.Take(true);
        Check(!ReferenceEquals(a, old), "the old path makes a new list");
        List<ulong> again = buf.Take(false);
        Check(ReferenceEquals(a, again) && again.Count == 0, "the given list comes back empty");

        // farwakeslice: who is checked every frame, and how late anyone else can be
        int[] perFrame = new int[8];
        for (ulong id = 0xABCDEF0000000000UL; id < 0xABCDEF0000000040UL; id++)
        {
            int last = -1, worst = 0;
            for (int f = 0; f < 64; f++)
            {
                Check(WakeSlice.Due(true, true, 999999, 100, id, f), "household or unknown scope every frame");
                Check(WakeSlice.Due(false, false, 999999, 100, id, f), "unknown place every frame");
                Check(WakeSlice.Due(false, true, 200, 100, id, f), "twice the radius every frame");
                if (!WakeSlice.Due(false, true, 201, 100, id, f)) continue;
                worst = Math.Max(worst, f - last - 1); last = f; perFrame[f & 7]++;
            }
            Check(last >= 0 && Math.Max(worst, 63 - last) == 7, "a far Sim waits 7 frames at most, got " + worst);
            if (sBad != 0) break;
        }
        foreach (int n in perFrame) Check(n == 64, "far Sims are spread over the frames, got " + n);

        Console.WriteLine(sBad == 0 ? "scanshare rules ok" : "scanshare rules FAIL " + sBad);
        return sBad == 0 ? 0 : 1;
    }
}
