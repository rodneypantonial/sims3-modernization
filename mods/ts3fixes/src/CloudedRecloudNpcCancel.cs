using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Situations;
using DH = Ts3Fixes.DesimRefsCore;

namespace Ts3Fixes
{
    // cloudedrecloudnpccancel (docs/handoff/recloud-cancel-npc-1224.md): an unseen NPC whose route or action holds a lot gets EA's
    // CancelAllInteractions; the lot is refused "(retry)" until the Sim no longer holds it. No fade, no teleport, the Sim stays.
    public static partial class Fixes
    {
        sealed class RtNc
        {
            public ulong Id; public long At; public bool Sent, TimedOut, Blocked, HeldOver; public int Reason; public ulong Lot, HeldLot; public long HeldAt, HeldSeen;
            // looked up, not stored: a static must not keep a destroyed Sim
            public Sim S { get { SimDescription d = SimDescription.Find(Id); return d == null ? null : d.CreatedSim; } }
        }
        static ulong SimKey(Sim s) { return s.SimDescription == null ? 0 : s.SimDescription.SimDescriptionId; }
        static readonly Dictionary<ulong, RtNc> sRtNc = new Dictionary<ulong, RtNc>();   // by SimDescriptionId; bounded at 256, cleared on world reset
        static readonly int[] sRtNcN = new int[12];   // reason (route, use, tied, situation) x (blocked, cancelled, timed out)
        static bool RtNcOn() { return RtOn() && ShortcutOn("cloudedrecloudnpccancel"); }
        // the Sim let go of the lot: the entry stays (10 min cooldown); TimedOut only stops a "timed out" count for a Sim that complied
        static void RtNcFree(Sim s, ulong lot) { RtNc c; if (sRtNc.TryGetValue(SimKey(s), out c) && c.Lot == lot && c.Sent) c.TimedOut = true; }

        // full table: drop entries with no running cooldown; still full = false, the caller keeps its refusal
        static long sRtNcFullAt;   // the last purge that left the table full: at most one such purge a second, not one per new NPC
        static bool RtNcRoom()
        {
            if (sRtNc.Count < 256) return true;
            long now = CbNowUs();
            if (now - sRtNcFullAt < 1000000L) return false;
            List<ulong> old = new List<ulong>();
            foreach (KeyValuePair<ulong, RtNc> e in sRtNc)
                if (RecloudCore.NpcCancelStep(e.Value.Sent, now - e.Value.At) == RecloudCore.kNcSend) old.Add(e.Key);   // no S here: a lookup per entry is too slow; a gone Sim's entry ends with its cooldown
            foreach (ulong id in old) sRtNc.Remove(id);
            if (sRtNc.Count < 256) return true;
            sRtNcFullAt = now;
            return false;
        }

        // null = may not be cancelled: the caller keeps its refusal
        static RtNc RtNcAsk(Sim s, string hold, ulong lot)
        {
            RtNc c;
            ulong id = SimKey(s);
            if (id == 0) return null;
            if (!sRtNc.TryGetValue(id, out c))
            {
                if (!RtNcRoom()) return null;
                sRtNc[id] = c = new RtNc { Id = id };
            }
            if (c.S != s) return null;   // the id does not find this Sim: the cancel would skip it, yet it holds the lot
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
                    bool visiting = TieVisiting(s, hh), guest = TieGuest(s, d, hh), phone = TiePhone(hh), opp = OppFixOn() && FqOppTie(hh, s), pregnant = OsPregHolds(d);
                    tied = pregnant || guest || phone || opp || TieRomance(d);
                    bool free = ShortcutOn("cloudedrecloudtiedcancel");
                    bool with = false, act = false, other = false;
                    List<Sim> players = new List<Sim>(hh.AllActors);
                    VcActs(s, players, ref with, ref act);
                    RtNcSituations(s, players, ref situation, ref with, ref other);
                    if (RtNcShares(s, players)) with = true;
                    bool role = d.AssignedRole != null || d.IsGenie || d.IsImaginaryFriend || d.CreatedByService != null || s.Parent != null;
                    block = RecloudCore.NpcCancelBlock(false, !TownieUnseen(s, null), role, RecloudCore.NpcTieHolds(free, visiting, pregnant, guest, phone, opp), with, act, other);
                    if (!free && block == "visiting the household") block = "pregnant or household guest / phone tie";
                }
            }
            catch (Exception) { block = "unreadable"; }
            // the guard is TownieUnseen (it needs Standing, which protects carriers and riders); only the logged reason is split
            if (block == "seen" && s.Posture != s.Standing) block = "not standing";
            c.Reason = RecloudCore.NpcCancelReason(tied, situation, hold);
            if (block == null) return c;
            if (!c.Blocked) { c.Blocked = true; RtNcCount(c, s, 0, "blocked (" + block + ")"); }
            return null;
        }

        // s acts with a household Sim or a household Sim with s; act = a protected interaction (also CloudedVisitorClear.cs)
        static void VcActs(Sim s, List<Sim> players, ref bool with, ref bool act)
        {
            foreach (InteractionInstance i in s.InteractionQueue.InteractionList)
            {
                if (i == null) continue;
                Sim t = i.Target as Sim;
                if (t != null && t != s && UdPlayer(t)) with = true;
                if (HhLinkedNpc(s, i)) with = true;   // linked interaction of a household Sim; unreadable = linked
                System.Reflection.Assembly a = i.GetType().Assembly;
                bool ea = a == typeof(Situation).Assembly || a == typeof(Sims3.Gameplay.Objects.Electronics.Computer).Assembly;
                if (RecloudCore.NpcProtectedAct(i.GetType().FullName, ea)) act = true;
            }
            foreach (Sim p in players)
                if (p.InteractionQueue != null)
                    foreach (InteractionInstance i in p.InteractionQueue.InteractionList)
                        if (i != null && i.Target == s) with = true;
        }

        // a household Sim queues on or sits in the same object (chess, TV, hot tub); a household Sim without a queue is unknown
        static bool RtNcShares(Sim s, List<Sim> players)
        {
            List<object> mine = RtNcObjects(s);
            foreach (Sim p in players)
            {
                if (p.InteractionQueue == null) return true;
                foreach (object o in RtNcObjects(p)) if (mine.Contains(o)) return true;
            }
            return false;
        }
        // the ground and the lot are everybody's target, so they do not count
        static List<object> RtNcObjects(Sim s)
        {
            List<object> l = new List<object>();
            object on = s.Posture == null ? null : s.Posture.Container;
            if (on != null && !(on is Sim)) l.Add(on);
            foreach (InteractionInstance i in s.InteractionQueue.InteractionList)
            {
                object t = i == null ? null : i.Target;
                if (t != null && !(t is Sim) && !(t is Sims3.Gameplay.Core.Terrain) && !(t is Sims3.Gameplay.Core.Lot)) l.Add(t);
            }
            return l;
        }

        static void RtNcSituations(Sim s, List<Sim> players, ref bool named, ref bool with, ref bool other)
        {
            DH.Decide hit = delegate (object o) { return DhNames(o, s) ? DH.kClear : DH.kLeave; };
            DH.Decide hhHit = delegate (object o) { foreach (Sim p in players) if (DhNames(o, p)) return DH.kClear; return DH.kLeave; };
            // the Sim's own list, as TieGuest reads it (the field scan below is shallow)
            foreach (Situation x in s.Autonomy.SituationComponent.Situations)
            {
                if (x == null || x.SituationExited) continue;
                foreach (Sim p in players) if (p.Autonomy.SituationComponent.Situations.Contains(x)) with = true;
                if (x is GroupInteractionSituation) continue;
                named = true;
                if (!RecloudCore.NpcSituationOk(x.GetType().Name, x.GetType().Assembly == typeof(Situation).Assembly)) other = true;
            }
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

        // The pre-check passed every other gate. Scan and guards run again, whole and in this step (the first pass may be slices old),
        // then the cancel. null = nobody holds the lot any more.
        static string RtNcCancelNow(Sims3.Gameplay.Core.Lot lot, RtRound p)
        {
            long t0 = CbNowUs();
            RtMovers m;
            try { m = RtScan(Sims3.Gameplay.Queries.GetObjects<Sim>()); }
            catch (Exception x) { return "Sim check threw " + x.GetType().Name + " (unknown scope)"; }
            m.Cancel = true;
            string why = RtCheckWhole("npc-cancel", lot, m, t0);
            if (why != null || m.Nc.Count == 0) return why;
            return RtNcCancel(lot.LotId, m.Nc, p);
        }

        // send EA's cancel once, then wait up to kNcCeilingUs across tries. Every entry is checked before the first send: one that
        // keeps the lot held (timed out, household) means nobody is cancelled. A send that throws ends the sending.
        static string RtNcCancel(ulong lot, List<RtNc> list, RtRound p)
        {
            int sent = 0, wait = 0, late = 0, held = 0;
            long now = CbNowUs();
            List<RtNc> send = new List<RtNc>();
            Dictionary<RtNc, Sim> who = new Dictionary<RtNc, Sim>();   // S is a world search: read once per entry
            foreach (RtNc c in list)
            {
                Sim s = c.S;
                if (s == null) continue;   // gone: holds nothing
                if (UdPlayer(s)) { DiagLine("recloud npc-cancel household-touched sim=" + RcSimName(s) + " (refused)"); late++; continue; }
                int step = RecloudCore.NpcCancelStep(c.Sent, now - c.At);
                if (step == RecloudCore.kNcWait) wait++;
                else if (step == RecloudCore.kNcTimedOut) { late++; if (!c.TimedOut) { c.TimedOut = true; RtNcCount(c, s, 2, "timed out"); } }
                else
                {
                    // a cancel that cannot be given back is not sent (as RxCancel): the lot waits
                    who[c] = s;
                    string lost;
                    try { lost = TrLost(s); }
                    catch (Sims3.SimIFace.ResetException) { throw; }
                    catch (Exception x) { lost = "unreadable:" + x.GetType().Name; }
                    if (lost == null) { c.HeldAt = 0; send.Add(c); continue; }
                    if (c.HeldLot != lot) { c.HeldLot = lot; TrCounted(kTrNHeld, "held lot=0x" + lot.ToString("X16") + " sim=" + s.SimDescription.SimDescriptionId + " " + RcSimName(s) + " reason=npc-cancel interaction=" + lost); }
                    long since = RecloudCore.NpcHeldSince(c.HeldAt, c.HeldSeen, now);   // per Sim: a change of lot keeps the clock
                    c.HeldSeen = now;
                    if (since != c.HeldAt) { c.HeldAt = since; c.HeldOver = false; }
                    if (!RecloudCore.NpcHeldOver(since, now)) { held++; continue; }
                    late++;   // past the ceiling: as timed out, nobody is cancelled and the lot is not asked again at once
                    if (!c.HeldOver) { c.HeldOver = true; RtNcCount(c, s, 2, "held over ceiling"); }
                }
            }
            if (late == 0 && held == 0)
                foreach (RtNc c in send)
                {
                    Sim s = who[c];
                    if (!TrCapture(s, lot)) { held++; continue; }
                    p.Cancelled = true;   // one lot per round: the job queue takes at most one, and may still refuse it
                    try { s.InteractionQueue.CancelAllInteractions(); }
                    catch (Exception) { TrForget(s); c.At = now - RecloudCore.kNcCeilingUs; c.Sent = c.TimedOut = true; late++; break; }   // timed out from now: blocks the next tries too
                    c.At = now; c.Sent = true; c.TimedOut = false; sent++;
                    RtNcCount(c, s, 1, "cancelled");
                }
            return "npc cancel lot=0x" + lot.ToString("X16") + " sent=" + sent + " waiting=" + wait + " timedout=" + late + " held=" + held + (sent + wait + held > 0 ? " (retry)" : "");
        }

        // The trip back (RecloudCore.TripStep). Mirrored in the row store beside the save, nothing in the save. Old = what the cancel was sent to.
        sealed class Trip : RecloudCore.TripRec { public List<InteractionInstance> Old; public string Said = "", Last; }   // Said: the refusals logged, Last: the newest
        static readonly Dictionary<ulong, Trip> sTr = new Dictionary<ulong, Trip>();   // by SimDescriptionId; each ends by expiry
        static readonly RecloudCore.TripRows sTrRows = new RecloudCore.TripRows(TrRowPut, TrRowDel);
        // Home worlds only: the store's 200 rows span all worlds, and rows of a travel world never visited again would stay for good
        static bool TrRowPut(ulong id, ulong[] v) { return !(Sims3.SimIFace.GameUtils.IsOnVacation() || Sims3.SimIFace.GameUtils.IsUniversityWorld() || Sims3.SimIFace.GameUtils.IsFutureWorld()) && RowPut("trip", id, v); }
        static bool TrRowDel(ulong id) { return RowRemove("trip", id); }
        static void TrDrop(ulong id) { sTr.Remove(id); sTrRows.End(id); }
        // when each Sim's visit was given back (by SimDescriptionId). shortcut: not saved, persist it if a reload ping-pong shows
        static readonly Dictionary<ulong, long> sTrBack = new Dictionary<ulong, long>();
        static bool sTrRead;   // this world's rows are restored
        static long sTrReadTried;
        static int sTrReadN, sTrReadWait, sTrReadBad;
        // world quit / reset: memory only, the rows belong to the save
        static void TrWorldReset() { sTr.Clear(); sTrBack.Clear(); sTrHeldSaid.Clear(); sTrThrew.Clear(); sTrRows.Clear(); sTrRead = false; sTrReadTried = 0; sTrReadN = sTrReadWait = sTrReadBad = 0; }
        static int sTrLines, sTrNav;
        static void TrLine(string s) { if (sTrLines++ < 400) DiagLine("recloud tied-resume " + s); }
        static string TrWho(ulong id, ulong lot) { return " sim=" + id + " lot=0x" + lot.ToString("X16"); }
        // world totals for a game test, on every counted line (they count past the line cap)
        const int kTrNKept = 0, kTrNResumed = 1, kTrNRefused = 2, kTrNDropped = 3, kTrNHeld = 4;
        static readonly int[] sTrN = new int[5];
        static void TrCounted(int k, string s)
        {
            sTrN[k]++;
            TrLine(s + " totals=kept:" + sTrN[0] + ",resumed:" + sTrN[1] + ",refused:" + sTrN[2] + ",dropped:" + sTrN[3] + ",held:" + sTrN[4]);
        }

        // what a cancel of s would lose that TrStep cannot push again (null = nothing): a GoHereWith walk, another way to a lot,
        // a second visit, or a pushed / higher action. RxCancel and RtNcCancel then do not cancel.
        static string TrLost(Sim s)
        {
            if (!ShortcutOn("cloudedrecloudtripresume")) return null;   // nothing is given back, so nothing is held for it
            // no ping-pong: a visit just given back is not cancelled again for 10 min; the lot goes out later
            long back;
            if (sTrBack.TryGetValue(s.SimDescription.SimDescriptionId, out back) && RecloudCore.CancelKept(CbNowUs() - back)) return "just-resumed";
            if (s.Autonomy.SituationComponent.InSituationOfType(typeof(Sims3.Gameplay.Objects.Vehicles.GoHereWithSituation))) return "GoHereWithSituation";
            List<InteractionInstance> q = new List<InteractionInstance>();
            foreach (InteractionInstance i in s.InteractionQueue.InteractionList) if (i != null) q.Add(i);
            bool[] visit = new bool[q.Count], auto = new bool[q.Count], above = new bool[q.Count];
            object[] to = new object[q.Count];
            for (int n = 0; n < q.Count; n++)
            {
                to[n] = q[n].Target as Sims3.Gameplay.Core.Lot;
                visit[n] = to[n] != null && (q[n] is VisitLot || q[n] is VisitCommunityLot);
                auto[n] = q[n].Autonomous; above[n] = q[n].GetPriority().Level > InteractionPriorityLevel.Autonomous;
            }
            int lost = RecloudCore.TripLostAt(visit, to, auto, above);
            return lost < 0 ? null : q[lost].GetType().Name;
        }

        // the re-cloud route cancels: same hold as RtNcCancel and RxCancel (true = do not cancel, the lot waits)
        static readonly Dictionary<ulong, ulong> sTrHeldSaid = new Dictionary<ulong, ulong>();   // by SimDescriptionId
        static bool TrHeld(Sim s, ulong lot)
        {
            string lost;
            try { lost = TrLost(s); }
            catch (Sims3.SimIFace.ResetException) { throw; }
            catch (Exception x) { lost = "unreadable:" + x.GetType().Name; }
            if (lost == null) return false;
            ulong said;
            ulong key = SimKey(s);
            if (!sTrHeldSaid.TryGetValue(key, out said) || said != lot) { sTrHeldSaid[key] = lot; TrCounted(kTrNHeld, "held lot=0x" + lot.ToString("X16") + " sim=" + RcSimName(s) + " reason=route-cancel interaction=" + lost); }
            return true;
        }

        static readonly Dictionary<ulong, long[]> sTrThrew = new Dictionary<ulong, long[]>();   // captures that threw in a row (RecloudCore.TrThrew), by SimDescriptionId
        // just before a cancel: keep the Sim's visit; a queue without one is only logged by class
        static bool TrCapture(Sim s, ulong lot)
        {
            try
            {
                ulong id = s.SimDescription.SimDescriptionId;
                Trip t = null;
                List<InteractionInstance> old = new List<InteractionInstance>();
                string acts = "";
                foreach (InteractionInstance i in s.InteractionQueue.InteractionList)
                {
                    if (i == null) continue;
                    old.Add(i);
                    acts += (acts.Length == 0 ? "" : ",") + i.GetType().FullName;
                    Sims3.Gameplay.Core.Lot to = i.Target as Sims3.Gameplay.Core.Lot;
                    if (t == null && to != null && (i is VisitLot || i is VisitCommunityLot))
                        t = new Trip { Dest = to.LotId, Lot = lot, At = CbNowUs(), Stamp = s.LastAutonomousVisitDate.Ticks };
                }
                if (t != null)
                {
                    t.Old = old; sTr[id] = t;
                    sTrRows.Put(id, RecloudCore.TripPack(t, t.At));
                    Sims3.Gameplay.Core.Lot dest = LotManager.GetLot(t.Dest);
                    TrCounted(kTrNKept, "kept" + TrWho(id, lot) + " dest=0x" + t.Dest.ToString("X16") + " kind=" + (dest != null && dest.IsCommunityLot ? "community" : "residential"));
                }
                // a kept trip whose cancelled visit is gone already is not an errand of its own
                else if (old.Count > 0 && !sTr.ContainsKey(id) && sTrNav++ < 50) TrLine("not-a-visit" + TrWho(id, lot) + " interaction=" + acts);
            }
            catch (Sims3.SimIFace.ResetException) { throw; }
            catch (Exception x)
            {
                ulong key = SimKey(s);
                int n = RecloudCore.TrThrew(sTrThrew, key, lot, CbNowUs());
                if (!RecloudCore.TrCaptureGiveUp(n)) { TrLine("capture threw " + x.GetType().Name); return false; }   // no capture, no cancel: the lot waits
                // it keeps throwing: cancel without a trip, else the lot waits for good
                TrForget(s);
                if (n == RecloudCore.kTrCaptureTries) DiagLine("recloud tied-resume capture gave up sim=" + RcSimName(s) + " lot=0x" + lot.ToString("X16") + " threw=" + x.GetType().Name + " (cancel without a trip)");
                return true;
            }
            sTrThrew.Remove(SimKey(s));
            return true;
        }
        // the cancel threw: the Sim may still be on its way, so nothing is pushed
        static void TrForget(Sim s) { try { TrDrop(s.SimDescription.SimDescriptionId); } catch (Exception) { } }

        static long sTrHeld, sTrLast;   // since when TrStep is held (pause, build/buy, save): given back to the trips' clocks

        // CbStep: give a kept trip back, or drop it
        static void TrStep()
        {
            if (sTr.Count == 0) { sTrHeld = 0; if (sTrRead || !RowsReady()) return; }
            if (!Sims3.Gameplay.GameStates.IsLiveState || Sims3.Gameplay.GameStates.IsBuildBuyLikeState || RcPaused() || sSaveBarrier || SaveInProgress()) { if (sTrHeld == 0) sTrHeld = CbNowUs(); return; }
            if (sTrHeld != 0)
            {
                long now = CbNowUs();
                foreach (Trip t in sTr.Values) RecloudCore.TripUnhold(t, sTrHeld, now);
                sTrHeld = 0;
            }
            if (!sTrRead && RowsReady()) TrRestore();
            long step = CbNowUs();
            if (step - sTrLast < 1000000L) return;   // once a second; the hold above is seen every step
            sTrLast = step;
            foreach (ulong id in new List<ulong>(sTr.Keys))
            {
                try { TrOne(id, sTr[id]); }
                catch (Sims3.SimIFace.ResetException) { throw; }
                catch (Exception x) { TrCounted(kTrNDropped, "dropped" + TrWho(id, sTr.ContainsKey(id) ? sTr[id].Lot : 0) + " reason=threw " + x.GetType().Name); TrDrop(id); }
            }
        }

        // once per world, live and not saving (TrStep's hold): rows of the loaded save back into sTr. TrOne checks them.
        static void TrRestore()
        {
            long now = CbNowUs();
            if (sTrReadTried != 0 && now - sTrReadTried < 1000000L) return;
            sTrReadTried = now;
            try
            {
                List<ulong> ids = RowKeys("trip");
                if (ids == null) return;   // not read: again in a second
                foreach (ulong id in ids)
                {
                    if (sTr.ContainsKey(id)) continue;   // a live trip is newer than its row
                    ulong[] v;
                    RowState st = RowGet("trip", id, out v);
                    if (st == RowState.NotReady) return;
                    Trip t = new Trip { Old = new List<InteractionInstance>() };
                    if (st != RowState.Ok || !RecloudCore.TripUnpack(v, now, t) || !sTrRows.Take(id)) { sTrRows.End(id); sTrReadBad++; continue; }
                    sTr[id] = t; sTrReadN++;
                    SimDescription d = SimDescription.Find(id);
                    if (d != null && d.CreatedSim == null) sTrReadWait++;
                }
                sTrRead = true;
            }
            catch (Sims3.SimIFace.ResetException) { throw; }
            catch (Exception x) { sTrRead = true; TrLine("restore threw " + x.GetType().Name); }
            if (sTrReadN + sTrReadBad > 0) DiagLine("recloud tied-resume restored n=" + sTrReadN + " waiting n=" + sTrReadWait + " dropped n=" + sTrReadBad);
        }

        static void TrOne(ulong id, Trip t)
        {
            SimDescription d = SimDescription.Find(id);
            Sim s = d == null ? null : d.CreatedSim;
            Sims3.Gameplay.Core.Lot dest = LotManager.GetLot(t.Dest);
            if (t.LoadedAt != 0)
            {
                long at = CbNowUs();
                int w = RecloudCore.TripRestored(d != null, s != null && s.InteractionQueue != null, at - t.At, at - t.LoadedAt);
                if (w == RecloudCore.kTrWait) { sTrRows.Put(id, RecloudCore.TripPack(t, at)); return; }
                if (w == RecloudCore.kTrResume) t.LoadedAt = 0;
            }
            bool gone = s == null || s.HasBeenDestroyed || s.InteractionQueue == null || Fp.Parked(id) || dest == null;
            bool cancelling = false; string other = null;
            if (!gone)
                foreach (InteractionInstance i in s.InteractionQueue.InteractionList)
                {
                    if (i == null) continue;
                    if (t.Old.Contains(i)) cancelling = true;
                    else if (RecloudCore.TripOtherWork(i.Autonomous, i.GetPriority().Level > InteractionPriorityLevel.Autonomous, i is VisitLot || i is VisitCommunityLot)) other = i.GetType().FullName;
                }
            long now = CbNowUs();
            if (RecloudCore.TripThere(gone, cancelling, !gone && s.LotCurrent == dest)) { TrDrop(id); TrCounted(kTrNDropped, "dropped" + TrWho(id, t.Lot) + " dest=0x" + t.Dest.ToString("X16") + " reason=already-there"); return; }
            bool destOut = !gone && HpClouded(t.Dest);
            RecloudCore.TripOut(t, destOut, now);
            int a = RecloudCore.TripStep(t, gone, !gone && IsPlayerSim(s), cancelling, other != null, sRcLots.ContainsKey(t.Lot), sRcJob != null || sRcSlice != null, now);
            if (a == RecloudCore.kTrWait) { sTrRows.Put(id, RecloudCore.TripPack(t, now)); return; }
            string who = TrWho(id, t.Lot) + " dest=0x" + t.Dest.ToString("X16") + " after-s=" + (now - t.At) / 1000000L + " lot-was-out=" + (t.WasOut ? 1 : 0);
            if (a == RecloudCore.kTrResume && !ShortcutOn("cloudedrecloudtripresume")) { TrDrop(id); TrCounted(kTrNDropped, "dropped" + who + " reason=switch-off"); return; }
            if (a == RecloudCore.kTrResume)
            {
                string no;
                int p = RecloudCore.TripPush(t, destOut, now, delegate(out string n, out bool f) { return FsvPush(s, dest, t, out n, out f); }, delegate { return TrQueued(s, dest); }, out no);
                if (p == RecloudCore.kTrWait) sTrRows.Put(id, RecloudCore.TripPack(t, now)); else TrDrop(id);
                if (p == RecloudCore.kTrResume) { sTrBack[id] = now; TrCounted(kTrNResumed, "resumed" + who); return; }
                t.Last = no;
                if (t.Said.Contains("|" + no + "|")) return;
                t.Said += "|" + no + "|";
                TrCounted(kTrNRefused, "refused" + who + " dest-out=" + (destOut ? 1 : 0) + " retry=" + (p == RecloudCore.kTrWait ? 1 : 0) + " reason=" + no);
                return;
            }
            TrDrop(id);
            TrCounted(kTrNDropped, "dropped" + who + " reason=" + (a == RecloudCore.kTrGone ? "sim-or-lot-gone" : a == RecloudCore.kTrPlayer ? "household-or-selected"
                : a == RecloudCore.kTrExpired ? "expired" + (t.Last != null ? " last-refusal=" + t.Last : "") : "other-work interaction=" + other));
        }

        static bool TrQueued(Sim s, Sims3.Gameplay.Core.Lot dest)
        {
            foreach (InteractionInstance i in s.InteractionQueue.InteractionList) if (i != null && i.Target == dest && (i is VisitLot || i is VisitCommunityLot)) return true;
            return false;
        }

        static readonly string[] kRtNcNames = { "route", "use", "tied", "situation" };
        static readonly int[] sRtNcLines = new int[3];   // per outcome: "blocked" lines must not use up the "cancelled" ones

        // the trigger took out a lot it had cancelled Sims on: they let go of it (the pre-check passed) and it paged out
        static void RtNcLotOut(ulong lot)
        {
            int n = 0; long now = CbNowUs();
            foreach (RtNc c in sRtNc.Values) if (c.Sent && c.Lot == lot && RecloudCore.CancelKept(now - c.At)) n++;
            if (n > 0) DiagLine("recloud npc-cancel lot-out lot=0x" + lot.ToString("X16") + " sims=" + n + " tracked=" + sRtNc.Count);
        }
        static void RtNcCount(RtNc c, Sim s, int outcome, string what)
        {
            sRtNcN[c.Reason * 3 + outcome]++;
            if (sRtNcLines[outcome] >= 200) return;
            sRtNcLines[outcome]++;
            string t = "";
            for (int r = 0; r < 4; r++) t += " " + kRtNcNames[r] + "=" + sRtNcN[r * 3] + "/" + sRtNcN[r * 3 + 1] + "/" + sRtNcN[r * 3 + 2];
            DiagLine("recloud npc-cancel " + what + " reason=" + kRtNcNames[c.Reason] + " lot=0x" + c.Lot.ToString("X16") + " sim=" + RcSimName(s) + " tracked=" + sRtNc.Count + " blocked/cancelled/timedout" + t);
        }
    }
}
