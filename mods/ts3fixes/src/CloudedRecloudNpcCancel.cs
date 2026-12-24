using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Situations;
using DH = Ts3Fixes.DesimRefsCore;

namespace Ts3Fixes
{
    // cloudedrecloudnpccancel (docs/handoff/recloud-cancel-npc-1224.md): an unseen NPC whose route or action holds a lot gets EA's
    // CancelAllInteractions; the lot is refused "(retry)" until the Sim no longer holds it. No fade, no teleport, the Sim stays.
    public static partial class Fixes
    {
        sealed class RtNc { public Sim S; public long At; public bool Sent, TimedOut, Blocked; public int Reason; public ulong Lot; }
        static readonly Dictionary<Sim, RtNc> sRtNc = new Dictionary<Sim, RtNc>();   // bounded at 256, cleared on world reset
        static readonly int[] sRtNcN = new int[12];   // reason (route, use, tied, situation) x (blocked, cancelled, timed out)
        static bool RtNcOn() { return RtOn() && ShortcutOn("cloudedrecloudnpccancel"); }
        static void RtNcGone(Sim s, ulong lot) { RtNc c; if (sRtNc.TryGetValue(s, out c) && c.Lot == lot) sRtNc.Remove(s); }

        // null = may not be cancelled: the caller keeps its refusal
        static RtNc RtNcAsk(Sim s, string hold, ulong lot)
        {
            RtNc c;
            if (!sRtNc.TryGetValue(s, out c))
            {
                if (sRtNc.Count >= 256) sRtNc.Clear();
                sRtNc[s] = c = new RtNc { S = s };
            }
            c.Lot = lot;
            bool tied = false, situation = false;
            string block;
            try
            {
                SimDescription d = s.SimDescription;
                Sims3.Gameplay.CAS.Household hh = Sims3.Gameplay.CAS.Household.ActiveHousehold;
                bool unknown = UdPlayer(s) || hh == null || s.SimRoutingComponent == null || s.InteractionQueue == null;
                if (unknown) block = RecloudCore.NpcCancelBlock(true, false, false, false, false, false, false);
                else
                {
                    bool guest = TieGuest(s, d, hh) || TiePhone(hh);
                    tied = d.IsPregnant || guest || TieRomance(d);
                    bool with = false, act = false, other = false;
                    foreach (InteractionInstance i in s.InteractionQueue.InteractionList)
                    {
                        if (i == null) continue;
                        Sim t = i.Target as Sim;
                        if (t != null && t != s && UdPlayer(t)) with = true;
                        if (RecloudCore.NpcProtectedAct(i.GetType().FullName)) act = true;
                    }
                    List<Sim> players = new List<Sim>(hh.AllActors);
                    foreach (Sim p in players)
                        if (p.InteractionQueue != null)
                            foreach (InteractionInstance i in p.InteractionQueue.InteractionList)
                                if (i != null && i.Target == s) with = true;
                    RtNcSituations(s, players, ref situation, ref with, ref other);
                    bool role = d.AssignedRole != null || d.IsGenie || d.IsImaginaryFriend || d.CreatedByService != null || s.Parent != null;
                    block = RecloudCore.NpcCancelBlock(false, !TownieUnseen(s, null), role, d.IsPregnant || guest, with, act, other);
                }
            }
            catch (Exception) { block = "unreadable"; }
            c.Reason = RecloudCore.NpcCancelReason(tied, situation, hold);
            if (block == null) return c;
            if (!c.Blocked) { c.Blocked = true; RtNcCount(c, 0, "blocked (" + block + ")"); }
            return null;
        }

        static void RtNcSituations(Sim s, List<Sim> players, ref bool named, ref bool with, ref bool other)
        {
            DH.Decide hit = delegate (object o) { return DhNames(o, s) ? DH.kClear : DH.kLeave; };
            DH.Decide hhHit = delegate (object o) { foreach (Sim p in players) if (DhNames(o, p)) return DH.kClear; return DH.kLeave; };
            int scanned = 0;
            foreach (Situation root in new List<Situation>(Situation.sAllSituations))
            {
                if (root == null || root.SituationExited) continue;
                if (scanned++ >= 256) { other = true; return; }   // too many to read: unknown
                int n = 0, h = 0, none = 0;
                Situation c = root;
                for (int i = 0; i < 16 && c != null && n == 0; i++) { DH.Scrub(c, hit, false, ref n, ref none, null); c = c.Child; }
                if (n == 0) continue;
                c = root;
                for (int i = 0; i < 16 && c != null && h == 0; i++) { DH.Scrub(c, hhHit, false, ref h, ref none, null); c = c.Child; }
                if (h > 0) with = true;
                if (root is GroupInteractionSituation) continue;   // a chat: only who is in it counts
                named = true;
                if (!RecloudCore.NpcSituationOk(root.GetType().Name, root.GetType().Assembly == typeof(Situation).Assembly)) other = true;
            }
        }

        // every holder of the lot is a cancellable NPC: send EA's cancel once, then wait up to kNcCeilingUs across tries
        static string RtNcCancel(ulong lot, List<RtNc> list)
        {
            int sent = 0, wait = 0, late = 0;
            long now = CbNowUs();
            foreach (RtNc c in list)
            {
                int step = RecloudCore.NpcCancelStep(c.Sent, now - c.At);
                if (step == RecloudCore.kNcWait) { wait++; continue; }
                if (step == RecloudCore.kNcTimedOut) { late++; if (!c.TimedOut) { c.TimedOut = true; RtNcCount(c, 2, "timed out"); } continue; }
                try { c.S.InteractionQueue.CancelAllInteractions(); }
                catch (Exception) { late++; continue; }
                c.At = now; c.Sent = true; c.TimedOut = false; sent++;
                RtNcCount(c, 1, "cancelled");
            }
            return "npc cancel lot=0x" + lot.ToString("X16") + " sent=" + sent + " waiting=" + wait + " timedout=" + late + (sent + wait > 0 ? " (retry)" : "");
        }

        static readonly string[] kRtNcNames = { "route", "use", "tied", "situation" };
        static int sRtNcLines;
        static void RtNcCount(RtNc c, int outcome, string what)
        {
            sRtNcN[c.Reason * 3 + outcome]++;
            if (sRtNcLines >= 200) return;
            sRtNcLines++;
            string t = "";
            for (int r = 0; r < 4; r++) t += " " + kRtNcNames[r] + "=" + sRtNcN[r * 3] + "/" + sRtNcN[r * 3 + 1] + "/" + sRtNcN[r * 3 + 2];
            DiagLine("recloud npc-cancel " + what + " reason=" + kRtNcNames[c.Reason] + " lot=0x" + c.Lot.ToString("X16") + " sim=" + RcSimName(c.S) + " blocked/cancelled/timedout" + t);
        }
    }
}
