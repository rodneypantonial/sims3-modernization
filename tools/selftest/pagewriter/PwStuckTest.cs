// Behaviour test of a lot whose booking keeps throwing: stuck.ts pastes the real methods in
using System;
using System.Collections.Generic;
using Ts3Fixes;

class Lot { public bool Port; public bool IsPortLot() { return Port; } }
static class LotManager { public static Lot GetLot(ulong id) { Lot l = new Lot(); l.Port = id == 1; return id == 9 ? null : l; } }
static class CloudedIc { public static ulong[] Ids = { 2, 1, 3 }; public static int Count() { return Ids.Length; } public static ulong Id(int i) { return Ids[i]; } }
//TYPES
static class P
{
    public static long Now = 50000000; public static bool Throws; public static Dictionary<ulong, bool> Booked = new Dictionary<ulong, bool>();
    static long CbNowUs() { return Now; }
    static bool RcIsOut(ulong id) { return Booked.ContainsKey(id); }
    static void RcDropThrew(RcSlice s, Exception x) { if (Throws) throw new OutOfMemoryException(); Booked[s.Id] = true; }
    static bool sHbPaging; static RecloudCore.AfterFlush sCbAfterFlush = new RecloudCore.AfterFlush(); static List<ulong> Paged = new List<ulong>(); static ulong Settling;
    static int HbUnitBorn(ulong id) { return 1; } static void HbLog(string s) { } static bool CbPageIn(ulong id, string why) { Paged.Add(id); return true; }
    static long RcSinceFlushUs(ulong id) { return id == Settling || sPwPort.Blocks(id) ? 0 : long.MaxValue; }
    // pages the unit of 2, 1 (port), 3 in by asking for one: the lots in order, then the deferred ones
    static string Unit(ulong ask, ulong stuck, ulong settling)
    {
        sPwPort = new PwPort(); Booked.Clear(); Paged.Clear(); sCbAfterFlush.Clear(); Settling = settling;
        if (stuck != 0) { Swap(stuck); Throws = true; Book(stuck); Now += 5000000; }
        bool r = HbPageUnit(ask, 1, "t"); string s = (r ? "in" : "no") + ":";
        foreach (ulong x in Paged) s += x; s += ":";
        foreach (ulong x in new ulong[] { 1, 2, 3, 9 }) if (sCbAfterFlush.Has(x)) s += x;
        return s;
    }
    //STUBS
    class RcSlice { public ulong Id; /*SLICE*/ }
    class PwPort
    {
        public long Live = 7;
        public readonly Dictionary<ulong, RcSlice> mOut = new Dictionary<ulong, RcSlice>();
        bool LotOut(ulong lot) { return true; }
        //PORT
    }
    static PwPort sPwPort;
    static bool PwStuck(ulong lot) { return sPwPort.Stuck(lot); }
    //GAME

    static int bad;
    static void Chk(bool ok, string what) { if (!ok) { Console.WriteLine("FAIL stuck: " + what); bad++; } }
    static void Book(ulong lot) { try { sPwPort.HalfOut(lot); } catch (OutOfMemoryException) { } }
    static void Swap(ulong lot) { RcSlice s = new RcSlice(); s.Id = lot; sPwPort.mOut[lot] = s; }
    static int Main()
    {
        sPwPort = new PwPort(); Swap(7); Throws = true; Book(7);
        Chk(sPwPort.Blocks(7) && !sPwPort.Stuck(7), "a booking that threw: the page-in waits, not stuck yet");
        Now += 3000000; Book(7); Chk(!sPwPort.Stuck(7), "3 s: not stuck");
        Now += 2000000; Chk(sPwPort.Stuck(7) && sPwPort.Blocks(7), "Live fixed, wall clock +5 s from the first throw: stuck, its own page-in still waits");
        Throws = false; Book(7); Chk(!sPwPort.Stuck(7) && !sPwPort.Blocks(7) && Booked.ContainsKey(7), "booked at last: nothing waits");
        Chk(Unit(2, 0, 0) == "in:123:", "unit: whole, port lot first");
        Chk(Unit(2, 3, 0) == "in:12:3", "unit: a stuck member is left out and asked again, the others page in");
        Chk(Unit(3, 3, 0) == "no:12:3", "unit: the stuck lot itself is not reported as in");
        Chk(Unit(2, 1, 0) == "no::1", "unit: a stuck port lot holds the unit");
        Chk(Unit(2, 0, 3) == "no::3", "unit: a member that only settles holds the unit");
        Chk(Unit(2, 3, 1) == "no::1" && Unit(2, 2, 1) == "no::12", "unit: a settling member holds the unit, before or after a stuck one");
        Chk(Unit(9, 9, 0) == "no::9", "unit: a stuck lot that is not known holds the unit");
        //CASES
        if (bad == 0) Console.WriteLine("stuck lot ok");
        return bad == 0 ? 0 : 1;
    }
}
