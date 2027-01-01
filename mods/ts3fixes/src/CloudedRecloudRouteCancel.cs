using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interactions;

namespace Ts3Fixes
{
    // cloudedrecloudroutecancel (docs/handoff/recloud-route-cancel-1231.md): an NPC whose route alone would refuse a lot (planned route
    // across it, tied or game-op route to it) gets EA's CancelAllInteractions; the lot waits "(retry)" until the Sim is free.
    public static partial class Fixes
    {
        sealed class RxTry { public int N; public long At; public bool Said, Held; }
        static readonly Dictionary<string, RxTry> sRx = new Dictionary<string, RxTry>();   // per Sim and lot; cleared at 512

        // true = the lot waits for this Sim's cancel; false = the caller keeps its refusal
        static bool RxCancel(Sim s, Lot lot, string reason)
        {
            if (!ShortcutOn("cloudedrecloudroutecancel")) return false;
            long t0 = CbNowUs();
            try
            {
                if (UdPlayer(s) || s.SimDescription == null || FevClaimed(s.SimDescription.SimDescriptionId)) return false;
                // the NPC cancel guards: household / unknown scope, on screen, role / service, household tie, protected action, situation
                if (RtNcAsk(s, "route", lot.LotId) == null) return false;
                string key = s.SimDescription.SimDescriptionId.ToString("X") + ":" + lot.LotId.ToString("X16");
                RxTry e;
                if (!sRx.TryGetValue(key, out e)) { if (sRx.Count >= 512) sRx.Clear(); sRx[key] = e = new RxTry(); }
                int step = RecloudCore.RouteCancelStep(e.N, t0 - e.At);
                if (step == RecloudCore.kRxWait) return true;
                string who = " lot=0x" + lot.LotId.ToString("X16") + " sim=" + s.SimDescription.SimDescriptionId + " " + RcSimName(s) + " reason=" + reason;
                if (step == RecloudCore.kRxHeld)
                {
                    if (!e.Said) { e.Said = true; DiagLine("recloud route-cancel-limit" + who + " cancels=" + e.N + " wait=10min"); }
                    return false;
                }
                string lost = TrLost(s);
                if (lost != null)
                {
                    if (!e.Held) { e.Held = true; TrCounted(kTrNHeld, "held" + who + " interaction=" + lost); }
                    return false;
                }
                if (e.N >= RecloudCore.kRxMax) { e.N = 0; e.Said = false; }
                string act = "none";
                bool ok = false;
                try
                {
                    InteractionInstance i = s.InteractionQueue.GetCurrentInteraction();
                    if (i != null) act = i.GetType().Name;
                    if (!TrCapture(s, lot.LotId)) return false;
                    s.InteractionQueue.CancelAllInteractions();
                    ok = true;
                }
                catch (Sims3.SimIFace.ResetException) { throw; }
                catch (Exception) { TrForget(s); }
                e.N++; e.At = t0;   // a failed cancel counts too: it is tried again at a later scan, not for ever
                DiagLine("recloud route-cancel-npc" + who + " interaction=" + act + " try=" + e.N + " cancel=" + (ok ? "ea" : "failed") + " ms=" + (CbNowUs() - t0) / 1000.0);
                return true;
            }
            catch (Sims3.SimIFace.ResetException) { throw; }
            catch (Exception) { return false; }   // unreadable: counts as household
        }
    }
}
