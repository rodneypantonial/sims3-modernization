using System;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Core;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // kCloudedReplayShare (default off until its game test passed, needs cloudedborn and ts3native [Clouded] LotJournal=1): the
    // replays of one CbRunChecks pass share their typed world queries (rules: ReplayShareCore). Off = a query per lot and type.
    // The save flush and the re-cloud of a waiting lot replay outside a pass and query as before. Changes no game state.
    // Cost line, only with kCloudedPageInCost, share on or off: `replay-cost lot= ms= queries= shared= drops= share=`.
    public static partial class Fixes
    {
        static readonly ReplayShareCore sCrs = new ReplayShareCore(CloudedIc.LotJournalId, CrsTarget, CrsId, CrsGone);

        static object CrsTarget(ulong id) { IScriptProxy p = Simulator.GetProxyPreInit(new ObjectGuid(id)); return p != null ? p.Target : null; }
        static ulong CrsId(object o) { GameObject g = o as GameObject; return g != null ? g.ObjectId.Value : 0; }   // every replay skips an object that is no GameObject
        static bool CrsGone(object o) { GameObject g = o as GameObject; return g != null && g.HasBeenDestroyed; }

        static int CrsHead() { return sCrs.Open ? CloudedIc.LotJournal(0, 0) : -1; }
        static int CrsCap() { return sCrs.Open ? CloudedIc.LotJournal(2, 0) : 0; }

        static void CrsBegin() { if (Instantiator.kCloudedReplayShare) sCrs.Begin(); }
        static void CrsEnd() { sCrs.End(); }

        static void CrsEnter(Lot lot)
        {
            sCrs.Queries = sCrs.Shared = sCrs.Drops = 0;
            if (sCrs.Any) sCrs.Enter(CrsHead(), CrsCap(), lot.GetObjects<GameObject>());
        }

        static T[] CrsObjects<T>() where T : class { return sCrs.Get<T>(CrsHead(), Sims3.Gameplay.Queries.GetObjects<T>); }

        static void CrsCost(ulong id, long t0)
        {
            if (PcOn()) DiagLine("replay-cost lot=0x" + id.ToString("X16") + " ms=" + ((CbNowUs() - t0) / 1000.0).ToString("F2") + " queries=" + sCrs.Queries
                + " shared=" + sCrs.Shared + " drops=" + sCrs.Drops + " share=" + (sCrs.Open ? 1 : 0));
        }
    }
}
