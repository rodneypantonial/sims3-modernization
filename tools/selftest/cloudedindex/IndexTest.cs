using System;
using System.Collections.Generic;

// Offline equivalence check of docs/389 N1 (CloudedBorn.cs CbIndex, CloudedCreate.cs CdClouded). run.ts pastes the two
// methods from the sources into Ts3Fixes.Host below; the fake native answers as clouded.cpp does (IndexOf = ClFind: the
// first row with that id; Gen changes at every row add / removal / reorder / reset; Version 6 = no IndexOf / Gen).
namespace Ts3Fixes
{
    static class Fixes { public static bool Live; public static bool CbLive() { return Live; } }
    static class Nat
    {
        public static List<ulong> Rows = new List<ulong>();
        public static uint G;
        public static int Ver = 8, Calls;
        public static void Add(ulong id) { Rows.Add(id); G++; }
        public static void Remove(ulong id) { int k = Rows.IndexOf(id); if (k < 0) return; Rows[k] = Rows[Rows.Count - 1]; Rows.RemoveAt(Rows.Count - 1); G++; }   // ClDoneImpl: swap with the last row
        public static void Reset() { Rows.Clear(); G++; }
    }
    static class CloudedIc
    {
        public static bool IcV8() { return Fixes.CbLive() && Nat.Ver >= 8; }
        public static int IndexOf(uint lo, uint hi) { Nat.Calls++; return Nat.Rows.IndexOf(lo | (ulong)hi << 32); }
        public static uint Gen() { if (!IcV8()) return 0; Nat.Calls++; return Nat.G; }
        public static int Count() { if (!Fixes.CbLive()) return 0; Nat.Calls++; return Nat.Rows.Count; }
        public static ulong Id(int i) { if (!Fixes.CbLive()) return 0; Nat.Calls++; return i >= 0 && i < Nat.Rows.Count ? Nat.Rows[i] : 0; }
    }
    static partial class Host
    {
        static bool CbLive() { return Fixes.CbLive(); }
        static uint Lo(ulong v) { return (uint)v; }
        static uint Hi(ulong v) { return (uint)(v >> 32); }
        static int CbCount() { try { return CbLive() ? CloudedIc.Count() : -1; } catch (Exception) { return -1; } }
        static readonly Dictionary<ulong, bool> sCdBorn = new Dictionary<ulong, bool>();
        static int sCdBornN = -1;

        static int OldIndex(ulong id) { int n = CloudedIc.Count(); for (int i = 0; i < n; i++) if (CloudedIc.Id(i) == id) return i; return -1; }

        static int fails;
        static void Eq(object want, object got, string what) { if (!Equals(want, got)) { fails++; Console.WriteLine("FAIL " + what + ": want " + want + " got " + got); } }

        static void CheckAll(string step)
        {
            ulong[] probe = { 0, 0x0908001D21C2C960ul, 0x0908001D2809F2B0ul, 0x51, 0x99, 0xFFFFFFFF00000001ul, 7 };
            foreach (ulong id in probe)
            {
                int c0 = Nat.Calls;
                int got = CbIndex(id);
                int calls = Nat.Calls - c0;
                Eq(OldIndex(id), got, step + ": CbIndex(" + id.ToString("X") + ") = the Count + Id loop");
                if (Fixes.Live && Nat.Ver >= 8) Eq(1, calls, step + ": one icall per CbIndex");
                Eq(Fixes.Live && Nat.Rows.Contains(id) && id != 0, CdClouded(id), step + ": CdClouded(" + id.ToString("X") + ") = in the set");
            }
        }

        static int Main()
        {
            foreach (int ver in new[] { 8, 6 })
            {
                Nat.Ver = ver; Nat.Reset(); sCdBornN = -1; sCdBorn.Clear();
                string v = "v" + ver;
                Fixes.Live = false;
                int c0 = Nat.Calls;
                Eq(-1, CbIndex(0x51), v + " clouding off: -1");
                Eq(0, Nat.Calls - c0, v + " clouding off: no icall");
                Fixes.Live = true;
                CheckAll(v + " empty");
                Nat.Add(0x0908001D21C2C960ul); Nat.Add(0x51); Nat.Add(0x99); CheckAll(v + " three rows");
                Nat.Add(0x51); CheckAll(v + " duplicate row: first wins");
                Nat.Remove(0x0908001D21C2C960ul); CheckAll(v + " page-in (swap-remove)");
                // page-in of one lot and re-cloud of another between two looks: the count stays, the rows change
                CdClouded(0x99);
                Nat.Remove(0x99); Nat.Add(0x0908001D2809F2B0ul);
                if (ver >= 8) CheckAll(v + " page-in + re-cloud, same count");
                Nat.Reset(); CheckAll(v + " quit reset");
                Nat.Add(7); CheckAll(v + " reload take");
            }
            Console.WriteLine(fails == 0 ? "cloudedindex: PASS" : "cloudedindex: " + fails + " FAIL");
            return fails == 0 ? 0 : 1;
        }
    }
}
