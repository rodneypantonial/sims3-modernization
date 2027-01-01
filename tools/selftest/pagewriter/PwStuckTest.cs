// Behaviour test of a lot whose booking keeps throwing: stuck.ts pastes the real methods in
using System;
using System.Collections.Generic;
using Ts3Fixes;

//TYPES
static class P
{
    public static long Now = 50000000; public static bool Throws; public static Dictionary<ulong, bool> Booked = new Dictionary<ulong, bool>();
    static long CbNowUs() { return Now; }
    static bool RcIsOut(ulong id) { return Booked.ContainsKey(id); }
    static void RcDropThrew(RcSlice s, Exception x) { if (Throws) throw new OutOfMemoryException(); Booked[s.Id] = true; }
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
        //CASES
        if (bad == 0) Console.WriteLine("stuck lot ok");
        return bad == 0 ? 0 : 1;
    }
}
