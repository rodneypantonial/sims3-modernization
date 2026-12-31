using System;
using Sims3.Gameplay;

namespace Ts3Fixes
{
    // Game side of CloudedStepCore: the clock, the state and the log. Always on, log only. The summary is written on the first frame of
    // the world, once a minute and at world quit (a killed game writes no quit line): the last one holds the totals.
    public static partial class Fixes
    {
        static long sCsNextUs;   // 0 = the next root frame writes the summary

        static int CsBegin() { return CloudedStepCore.Begin(CbNowUs(), false); }
        static int CsRoot()
        {
            long now = CbNowUs();
            if (now >= sCsNextUs) { bool first = sCsNextUs == 0; sCsNextUs = now + 60000000; CsSummary(first ? "start" : "minute"); }
            return CloudedStepCore.Begin(CbNowUs(), true);
        }
        static void CsEnd(int token, int path, ulong lot, int objects)
        {
            if (CloudedStepCore.End(token, path, lot, objects, CbNowUs()))
                try { DiagLine(CloudedStepCore.Line(path, CsState())); } catch (Exception) { }
        }
        static void CsSummary(string at) { try { DiagLine(CloudedStepCore.Summary(at)); } catch (Exception) { } }
        static void CsWorldQuit() { CsSummary("quit"); CloudedStepCore.Reset(); sCsNextUs = 0; }

        // read when the step ends: a step does not yield, so no screen comes or goes inside it
        static string CsState()
        {
            try
            {
                return CloudedStepCore.State(SaveInProgress(), Sims3.UI.LoadingScreenController.IsLayoutLoaded(), GameStates.IsWorldShuttingDown || GameStates.IsGameShuttingDown,
                    sSaveBarrier, GameStates.IsTravelling, sCbWorldStarted, RcPaused(), GameStates.IsLiveState || GameStates.IsEditTownState);
            }
            catch (Exception) { return "unknown"; }
        }
    }
}
