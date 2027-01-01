using System;
using System.Collections.Generic;

namespace Ts3Fixes
{
    // stubs for what CloudedLotEvents.cs calls in the rest of Fixes
    public static partial class Fixes
    {
        static bool sOn = true;
        static readonly List<ulong> sOut = new List<ulong>();
        static string sLine;
        static bool ShortcutOn(string n) { return sOn; }
        static bool CbNotDone(ulong id) { return sOut.Contains(id); }
        static bool RcSlicing(ulong id) { return false; }
        static long CbNowUs() { return 0; }
        static void DiagLine(string l) { sLine = l; }

        static int sBad;
        static void Is(bool ok, string what) { if (!ok) { sBad++; Console.WriteLine("FAIL " + what); } }

        static void Main()
        {
            LeQueue(1, true); LeStep();
            Is(sLine == null, "no subscriber: no line");
            List<string> got = new List<string>();
            CloudedLots.LotPagedIn += delegate(ulong id) { throw new InvalidOperationException(); };
            CloudedLots.LotPagedIn += delegate(ulong id) { got.Add("in" + id); if (id == 5) LeQueue(6, true); };
            CloudedLots.LotPagedOut += delegate(ulong id) { got.Add("out" + id); };
            LeQueue(7, false); LeQueue(7, true);
            Is(got.Count == 0, "nothing raised before the tick");
            LeStep();
            Is(string.Join(",", got.ToArray()) == "out7,in7", "a throwing handler stops nobody, order kept");
            Is(sLine != null && sLine.Contains("paged-in lot=0x0000000000000007 handlers=2 throws=1") && sLine.Contains("InvalidOperationException"), "throw logged");
            got.Clear(); LeStep(); Is(got.Count == 0, "raised once");
            LeQueue(5, true); LeStep(); Is(got.Count == 1, "queued by a handler: next tick"); LeStep(); Is(got.Count == 2, "then raised");
            got.Clear(); LeQueue(8, true); LeReset(); LeStep(); Is(got.Count == 0, "world quit drops the queue");
            sOn = false; LeQueue(9, true); sOn = true; LeStep(); Is(got.Count == 0, "switch off queues nothing");
            sOut.Add(3); Is(CloudedLots.IsClouded(3) && !CloudedLots.IsClouded(4), "IsClouded");
            Environment.Exit(sBad == 0 ? 0 : 1);
        }
    }
}
