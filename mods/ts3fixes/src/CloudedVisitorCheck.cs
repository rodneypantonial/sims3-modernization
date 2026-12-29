// docs/12387, test only (queues): "visitorclear mark | check | census" and the candidate test of "visitorclear put". Read only, but for
// the two moodlets "mark" adds to the NPC that "put" moved. Marks are memory only: never in a save or a file.
using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Objects.Beds;
using Sims3.Gameplay.Socializing;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Core = Ts3Fixes.CloudedVisitorClearCore;
using VK = Ts3Fixes.CloudedVisitorCheckCore;

namespace Ts3Fixes
{
    public static partial class Fixes
    {
        // the last answer per lot, for the census only: no rule reads it. Cleared at world load and world quit, at most VK.kMaxLots lots
        sealed class VcLotWhy { public string Scan, Answer; public int Vc = -1; }
        static readonly Dictionary<ulong, VcLotWhy> sVcWhy = new Dictionary<ulong, VcLotWhy>();
        static int sVcScanWhy = -1;   // why the last VcOnlyLeavers found a Sim that may not leave
        static VcLotWhy VcWhyOf(ulong id)
        {
            VcLotWhy w;
            bool known = sVcWhy.TryGetValue(id, out w);
            if (!VK.MayAdd(known, sVcWhy.Count)) return null;
            if (!known) sVcWhy[id] = w = new VcLotWhy();
            return w;
        }
        static void VcWhyScan(ulong id, string cause) { VcLotWhy w = VcWhyOf(id); if (w != null) { w.Scan = cause ?? ""; w.Vc = cause == "occupied" ? sVcScanWhy : -1; } }
        static void VcWhyAnswer(ulong id, string answer) { VcLotWhy w = VcWhyOf(id); if (w != null) w.Answer = answer == null ? null : RecloudTriggerCore.Reason(answer); }

        sealed class VcMark
        {
            public bool Pet; public SimDescription D; public Sim Body; public ulong Id, Hh, Home; public int Loads; public float At;
            public List<KeyValuePair<ObjectGuid, int>> Beds; public Dictionary<ulong, float> Rels; public Dictionary<BuffNames, float> Moods = new Dictionary<BuffNames, float>();
        }
        static readonly Dictionary<ulong, VcMark> sVcMarks = new Dictionary<ulong, VcMark>();
        static ulong sVcPutSim;   // the Sim the last "put" moved
        static int sVcLoads;      // worlds loaded in this process

        static List<KeyValuePair<ObjectGuid, int>> VcBedsOf(Sim s)
        {
            List<KeyValuePair<ObjectGuid, int>> l = new List<KeyValuePair<ObjectGuid, int>>();
            if (s.LotHome != null)
                foreach (Bed b in s.LotHome.GetObjects<Bed>())
                    foreach (BedData p in b.PartComp.PartDataList.Values) if (p.Owner == s) l.Add(new KeyValuePair<ObjectGuid, int>(b.ObjectId, (int)p.Area));
            return l;
        }
        static Dictionary<ulong, float> VcRelsOf(SimDescription d)
        {
            Dictionary<ulong, float> r = new Dictionary<ulong, float>();
            foreach (Relationship x in Relationship.GetRelationships(d))
            {
                SimDescription o = x == null ? null : x.GetOtherSimDescription(d);
                if (o != null && x.LTR != null) r[o.SimDescriptionId] = x.LTR.Liking;
            }
            return r;
        }
        static bool VcLotOutNow(ulong id) { return CbIndex(id) >= 0 || RcIsOut(id); }

        static ulong VcHhId(SimDescription d) { return d.Household == null ? 0 : d.Household.HouseholdId; }
        static string VcPutSkip(Sim s, Lot target)
        {
            foreach (ScnRec r in sScnL) if (r.S == s) return "never-taken:far-scene-cast";   // a scene cast moved off its scene is clouded again by FarScene before visitor clear
            int why = VcWhyNow(s, target);   // first: the lines below give the Sim a bed and a relationship
            if (why != Core.kMay && why != Core.kSeen) return "never-taken:" + Core.Name(why);
            Lot home = s.LotHome;
            bool gone = home != null && VcLotOutNow(home.LotId);
            if (!gone && home != null && home != target && s.SimDescription.IsHuman && VcBedsOf(s).Count == 0) VcClaimBed(s, home);
            if (!gone && home != target && s.SimDescription.IsHuman && VcBedsOf(s).Count > 0 && VcRelsOf(s.SimDescription).Count == 0) VcMeet(s);
            return VK.PutSkip(home == target, gone, gone ? 0 : VcBedsOf(s).Count, VcRelsOf(s.SimDescription).Count, !s.SimDescription.IsHuman);
        }

        // setup, test only: a freshly loaded NPC owns no bed until it first sleeps; give it a free part so there is a bed to compare.
        // Plain Owner write as in DesimSave (EA ClaimOwnership releases the partner's beds too). NPC only: VcPut drops player Sims first.
        static void VcClaimBed(Sim s, Lot home)
        {
            foreach (Bed b in home.GetObjects<Bed>())
                foreach (BedData p in b.PartComp.PartDataList.Values)
                    if (p.Owner == null) { p.Owner = s; DiagLine("visitorclear put: claimed a bed sim=" + RcSimName(s)); return; }
        }

        // setup, test only: a freshly loaded NPC may know nobody; make one relationship with another NPC so there is one to compare.
        // NPC only on both ends: no household, selectable or unknown-scope Sim.
        static void VcMeet(Sim s)
        {
            foreach (Sim o in Sims3.Gameplay.Queries.GetObjects<Sim>())
            {
                if (o == null || o == s || o.HasBeenDestroyed || o.SimDescription == null || !o.SimDescription.IsHuman) continue;
                if (VcPlayer(o) || !Core.BedKeep(DsPlayer(o.SimDescription))) continue;
                Relationship r = Relationship.Get(s.SimDescription, o.SimDescription, true);
                if (r == null || r.LTR == null) continue;
                r.LTR.UpdateLiking(30f);
                DiagLine("visitorclear put: made a relationship sim=" + RcSimName(s) + " other=" + RcSimName(o));
                return;
            }
        }

        static string VcSay(string s) { DiagLine(s); return s; }

        // What the last world load read from the save for the put Sim. EA drops a household-less living description at world load
        // (SimDescription.OnWorldLoadFinished), and only its load list holds one without a body; that runs after this event.
        static SimDescription sVcSeen;
        static string sVcLoaded = "none";   // none = no load since put, unread = the list could not be read
        static void VcWatchLoad()
        {
            sVcSeen = null; sVcLoaded = "none";
            World.OnWorldLoadFinishedEventHandler -= VcLoadSeen;
            World.OnWorldLoadFinishedEventHandler += VcLoadSeen;
        }
        static void VcLoadSeen(object sender, EventArgs args)
        {
            sVcSeen = null; sVcLoaded = "unread";
            try
            {
                List<SimDescription> l = typeof(SimDescription).GetField("sLoadedSimDescriptions", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null) as List<SimDescription>;
                if (l == null) return;
                foreach (SimDescription d in l) if (d != null && d.SimDescriptionId == sVcPutSim) sVcSeen = d;
                sVcLoaded = (sVcSeen != null).ToString();
            }
            catch (Exception) { }
        }

        // the put Sim by id, bed or not, read only. described = SimDescription.Find (households and urns), bodies = Sim objects with the id,
        // alive = its body's description, or the loaded one, is not disposed and has no household
        static string VcIdNow()
        {
            try
            {
                if (sVcPutSim == 0) return VcSay("visitorclear id: REFUSED no put Sim (run put first)");
                int bodies = 0;
                SimDescription d = sVcSeen;
                foreach (Sim o in Sims3.Gameplay.Queries.GetObjects<Sim>()) if (o != null && !o.HasBeenDestroyed && o.SimDescription != null && o.SimDescription.SimDescriptionId == sVcPutSim) { bodies++; d = o.SimDescription; }
                return VcSay("visitorclear id: id=" + sVcPutSim + " described=" + (SimDescription.Find(sVcPutSim) != null) + " bodies=" + bodies + " alive=" + (d != null && d.IsValidDescription && d.Household == null) + " loaded=" + sVcLoaded);
            }
            catch (Exception x) { return VcSay("visitorclear id: REFUSED threw " + x.GetType().Name); }
        }

        static string VcMarkNow()
        {
            try
            {
                SimDescription d = sVcPutSim == 0 ? null : SimDescription.Find(sVcPutSim);
                Sim s = d == null ? null : d.CreatedSim;
                if (s == null || s.HasBeenDestroyed || s.BuffManager == null) return VcSay("visitorclear mark: REFUSED no put Sim with a body (run put first)");
                if (VcPlayer(s)) return VcSay("visitorclear mark: REFUSED the put Sim is household scope now");
                BuffNames timed;
                if (FnrFindBuff(FarBuffCore.kCarry, out timed) && FnrBuff(s, timed) == null) s.BuffManager.AddElement(timed, 2880f, Origin.None);
                foreach (BuffNames b in new BuffNames[] { BuffNames.WishHappiness, BuffNames.CleanSheets }) if (FnrBuff(s, b) == null && s.BuffManager.AddElement(b, -1f, Origin.None)) break;
                VcMark m = new VcMark();
                m.D = d; m.Body = s; m.Id = sVcPutSim; m.Hh = VcHhId(d); m.Pet = !d.IsHuman; m.Home = s.LotHome == null ? 0 : s.LotHome.LotId;
                m.Loads = sVcLoads; m.At = SimClock.ElapsedTime(TimeUnit.Minutes); m.Beds = VcBedsOf(s); m.Rels = VcRelsOf(d);
                List<FbRec> carried = FbRead(s, true);
                if (carried != null) foreach (FbRec r in carried) m.Moods[r.B.Guid] = r.Left;
                if (VK.Hollow(m.Pet, m.Beds.Count, m.Rels.Count, m.Moods.Count)) return VcSay("visitorclear mark: REFUSED nothing to compare sim=" + RcSimName(s) + " beds=" + m.Beds.Count + " relationships=" + m.Rels.Count + " moodlets=" + m.Moods.Count);
                sVcMarks[m.Id] = m;
                return VcSay("visitorclear mark: sim=" + RcSimName(s) + " id=" + m.Id + " beds=" + m.Beds.Count + " relationships=" + m.Rels.Count + " moodlets=" + m.Moods.Count + " (memory only)");
            }
            catch (Exception x) { return VcSay("visitorclear mark: REFUSED threw " + x.GetType().Name); }
        }

        // ---- "visitorclear hold": the marked put Sim stays idle on its lot until visitor clear takes it. "visitorclear held": taken | LOST | on-lot.
        // It only empties the Sim's queue and puts the Sim back on the lot. No product rule reads any of this: the take is the product's own.
        static ulong sVcHoldLot;
        static int sVcHoldMoves, sVcHoldLoads;
        static string sVcHoldEnd;   // set once: taken or LOST

        static string VcHoldStart()
        {
            VcMark m;
            if (!sVcMarks.TryGetValue(sVcPutSim, out m) || VcPlayer(m.Body)) return VcSay("visitorclear hold: REFUSED no marked put Sim, or household scope");
            if (m.Body.HasBeenDestroyed || m.Body.LotCurrent == null || !sVcPut.ContainsKey(m.Body.LotCurrent.LotId)) return VcSay("visitorclear hold: REFUSED the put Sim is not on its lot");
            if (sVcCleared.ContainsKey(m.Id)) return VcSay("visitorclear hold: REFUSED visitor clear took this Sim before");   // an old entry would read as this take
            int why = VcWhyNow(m.Body, m.Body.LotCurrent);
            if (why == Core.kFarRule) return VcSay("visitorclear hold: REFUSED visitor clear can never take the marked Sim why=" + Core.Name(why));   // a moodlet of "mark"
            sVcHoldLot = m.Body.LotCurrent.LotId; sVcHoldMoves = 0; sVcHoldEnd = null; sVcHoldLoads = sVcLoads;
            VcClearVisitors(m.Body.LotCurrent, m.Body);
            Simulator.AddObject(new VcHoldTask());
            return VcSay("visitorclear hold: sim=" + RcSimName(m.Body) + " lot=0x" + sVcHoldLot.ToString("X16") + " why=" + Core.Name(why));
        }

        // visitor clear's own answer for this Sim on this lot, now (put, hold, held)
        static int VcWhyNow(Sim s, Lot lot) { int why; VcAsk(s, lot, VcCarriers(Sims3.Gameplay.Queries.GetObjects<Sim>()), out why); return why; }

        sealed class VcHoldTask : Task
        {
            public override void Simulate()
            {
                int loads = sVcHoldLoads;
                while (sVcHoldEnd == null && loads == sVcLoads && !GameStates.IsWorldShuttingDown)
                {
                    try { VcHoldStep(); }
                    catch (Exception x) { VcHoldStop("LOST threw " + x.GetType().Name); }
                    Simulator.Sleep(0);
                }
            }
        }

        static void VcHoldStop(string end) { sVcHoldEnd = end; DiagLine("visitorclear hold: " + end + " moves=" + sVcHoldMoves); }

        static void VcHoldStep()
        {
            VcMark m = sVcMarks[sVcPutSim]; Sim s = m.Body;
            if (sVcCleared.ContainsKey(m.Id)) { VcHoldStop("taken"); return; }   // written by VcClearNow only
            if (VcLotOutNow(sVcHoldLot)) { VcHoldStop("LOST the lot went out without a take"); return; }
            if (s.HasBeenDestroyed || m.D.CreatedSim != s || sUdFading.ContainsKey(s)) { VcHoldStop("LOST another path removed the body"); return; }
            if (VcPlayer(s)) { VcHoldStop("LOST household scope now"); return; }
            if (s.InteractionQueue.Count > 0) s.InteractionQueue.CancelAllInteractions();
            if (s.LotCurrent != null && s.LotCurrent.LotId == sVcHoldLot) { VcClearVisitors(s.LotCurrent, s); return; }
            if (++sVcHoldMoves > 20) { VcHoldStop("LOST the Sim keeps leaving"); return; }
            s.SetPosition(LotManager.GetLot(sVcHoldLot).EntryPoint());
        }

        // setup, test only: NPCs visiting the put lot go home, or the lot stays occupied. Never the tested Sim, never a household,
        // selected or unknown-scope Sim, never onto a clouded lot. A visitor with no loaded home stays (visitor clear's own case).
        static void VcClearVisitors(Lot lot, Sim keep)
        {
            foreach (Sim o in new List<Sim>(lot.GetSims()))
            {
                if (o == null || o == keep || o.HasBeenDestroyed || o.SimDescription == null || o.Parent != null) continue;
                if (VcPlayer(o) || !Core.BedKeep(DsPlayer(o.SimDescription))) continue;
                Lot home = DsHome(o.SimDescription);
                if (home == null || home == lot || home == LotManager.ActiveLot || HpClouded(home.LotId)) continue;
                if (o.InteractionQueue != null) o.InteractionQueue.CancelAllInteractions();
                o.SetPosition(home.EntryPoint());
                DiagLine("visitorclear visitor: sent home sim=" + RcSimName(o));
            }
        }

        // why = visitor clear's own answer now, so a Sim it can never take shows its reason
        static string VcHeld()
        {
            if (sVcHoldEnd != null) return "visitorclear held: " + sVcHoldEnd;
            if (sVcHoldLot == 0) return "visitorclear held: LOST no hold";
            if (sVcHoldLoads != sVcLoads) return "visitorclear held: LOST the world was loaded again";
            Sim body = sVcMarks[sVcPutSim].Body;
            int why = VcWhyNow(body, LotManager.GetLot(sVcHoldLot));
            return "visitorclear held: on-lot why=" + Core.Name(why) + (why == Core.kSeen ? " seen-by=" + VcSeenBy(body) : "") + " moves=" + sVcHoldMoves;
        }

        // which line of TownieUnseenBody (Fixes.cs) said seen, in its order; test only, keep in step with it
        static string VcSeenBy(Sim s)
        {
            try
            {
                if (s.Posture != s.Standing) return "posture:" + (s.Posture == null ? "none" : s.Posture.GetType().Name);
                if (s.IsInRidingPosture || s.IsInBeingRiddenPosture) return "riding";
                if (Sims3.Gameplay.Controllers.TombRoomManager.IsObjectInATombOrHiddenRoom(s, true)) return "hidden-room";
                if (ShortcutOn("unseenhouseboatview")) { int hv = UfHbvTownie(s); if (hv >= 0) return hv == 1 ? "none" : "houseboat"; }
                return CsTownieCamera(s, UtbBits(s)) ? "none" : "camera";
            }
            catch (Exception x) { return "unread " + x.GetType().Name; }
        }

        static int VcItem(string what, string verdict, string detail)
        {
            DiagLine("visitorclear check: " + what + " " + verdict + " " + detail);
            return verdict == VK.kMatch || verdict == VK.kExpired ? 0 : 1;
        }

        static string VcCheckNow()
        {
            if (sVcMarks.Count == 0) return VcSay("visitorclear check: FAIL no marks (memory only: none made, or lost with the process)");
            int ids = 0, beds = 0, rels = 0, moods = 0, bad = 0, loads = 0, hollow = 0, humans = 0;
            try
            {
                Sim[] all = Sims3.Gameplay.Queries.GetObjects<Sim>();
                foreach (VcMark m in sVcMarks.Values)
                {
                    int since = sVcLoads - m.Loads;
                    loads = Math.Max(loads, since);
                    SimDescription d = SimDescription.Find(m.Id);
                    ids++;
                    if (!m.Pet) humans++;
                    int beds0 = beds, rels0 = rels, moods0 = moods;
                    bad += VcItem("identity", VK.Same(d != null, d != null && (since > 0 || d == m.D) && VcHhId(d) == m.Hh), "id=" + m.Id);
                    if (d == null) continue;
                    int bodies = 0;
                    foreach (Sim o in all) if (o != null && !o.HasBeenDestroyed && o.SimDescription != null && o.SimDescription.SimDescriptionId == m.Id) bodies++;
                    Sim s = d.CreatedSim;
                    bool live = s != null && !s.HasBeenDestroyed;
                    // after a reload every body is new: that alone does not prove the Sim left
                    bad += VcItem("body", VK.Same(live, bodies == 1 && (since > 0 || s != m.Body)), "body=" + (!live ? "none" : since > 0 ? "reloaded" : s == m.Body ? "same" : "new") + " bodies=" + bodies);
                    if (!live) DiagLine("visitorclear check: holder id=" + m.Id + " " + VcHolder(d));
                    if (!live) continue;
                    bool homeOut = m.Home != 0 && VcLotOutNow(m.Home);
                    List<KeyValuePair<ObjectGuid, int>> nowBeds = homeOut ? new List<KeyValuePair<ObjectGuid, int>>() : VcBedsOf(s);
                    foreach (KeyValuePair<ObjectGuid, int> b in m.Beds)
                    {
                        beds++;
                        bad += VcItem("bed", VK.Same(nowBeds.Contains(b), true), "bed=0x" + b.Key.Value.ToString("X16") + " part=" + b.Value + (homeOut ? " (home lot is out: page it in first)" : ""));
                    }
                    Dictionary<ulong, float> nowRels = VcRelsOf(d);
                    foreach (KeyValuePair<ulong, float> r in m.Rels)
                    {
                        float liking; bool there = nowRels.TryGetValue(r.Key, out liking);
                        rels++;
                        bad += VcItem("relationship", VK.Same(there, VK.Near(liking, r.Value, VK.kLikingTol)), "other=" + r.Key + " was=" + r.Value + " now=" + (there ? liking.ToString() : "-"));
                    }
                    float away = SimClock.ElapsedTime(TimeUnit.Minutes) - m.At;
                    foreach (KeyValuePair<BuffNames, float> b in m.Moods)
                    {
                        BuffInstance now = FnrBuff(s, b.Key);
                        string v = VK.Moodlet(now != null, b.Value, now == null ? 0f : now.TimeoutCount, away);
                        if (v != VK.kExpired) moods++;
                        bad += VcItem("moodlet", v, "name=" + b.Key + " was=" + b.Value + " now=" + (now == null ? "-" : now.TimeoutCount.ToString()) + " away-min=" + away);
                    }
                    if (VK.Hollow(m.Pet, beds - beds0, rels - rels0, moods - moods0)) hollow++;
                    DiagLine("visitorclear check: compared id=" + m.Id + " " + VK.Compared(m.Pet, beds - beds0, rels - rels0, moods - moods0));
                }
            }
            catch (Exception x) { bad++; DiagLine("visitorclear check: threw " + x.GetType().Name); }
            return VcSay("visitorclear check: " + (VK.Ok(sVcMarks.Count, ids, hollow, bad) ? "OK" : "FAIL") + " marks=" + sVcMarks.Count + " loads-since-mark=" + loads
                + " identities=" + ids + " beds=" + (humans == 0 && ids > 0 && beds == 0 ? "n/a (pet)" : beds.ToString()) + " relationships=" + rels + " moodlets=" + moods + " bad=" + bad);
        }

        // ---- diagnostic, test only: both run only for a Sim "mark" recorded, so nothing in play. Read only.
        static string VcHolder(SimDescription d)
        {
            try
            {
                ulong id = d.SimDescriptionId;
                bool fading = false, scene = false;
                foreach (Sim o in sUdFading.Keys) if (o.SimDescription == d) fading = true;
                foreach (ScnRec r in sScnL) if (r.D == d) scene = true;
                return "holder=" + VK.Holder(sDs.ContainsKey(id), sDvHold.Contains(d) || sFt4.Has(id) || sFt4Desc.ContainsKey(id), scene, fading, sUdRsLater.Exists(e => e.Key == d))
                    + " created=" + (d.CreatedSim == null ? "null" : "destroyed") + " household=" + (d.Household == null ? "none" : d.Household.Name);
            }
            catch (Exception x) { return "holder=unread " + x.GetType().Name; }
        }

        const long kVcWatchUs = 600000000L;   // the check's own wait

        // desim-return just made this Sim
        static bool sVcHarness;
        static int sVcWatches;   // per load
        static void VcWatch(SimDescription d)
        {
            if (sVcMarks.ContainsKey(d.SimDescriptionId) || (sVcHarness && sVcWatches++ < 24)) Simulator.AddObject(new VcWatchTask { D = d, Loads = sVcLoads });
        }

        sealed class VcWatchTask : Task
        {
            public SimDescription D;
            public int Loads;
            public override void Simulate()
            {
                // the made Sim: 2 min is past the return window, and short enough that no later re-cloud takes him
                long end = CbNowUs() + (D.SimDescriptionId == sVcMade ? 120000000L : kVcWatchUs), next = 0;
                Sim first = D.CreatedSim;
                DiagLine("visitorclear watch: start sim=" + D.FullName + " id=" + D.SimDescriptionId + " marked=" + sVcMarks.ContainsKey(D.SimDescriptionId));
                string seen = "never-seen";
                while (Loads == sVcLoads && !GameStates.IsWorldShuttingDown && CbNowUs() < end)
                {
                    if (CbNowUs() >= next)
                    {
                        next = CbNowUs() + 1000000;
                        try
                        {
                            Sim s = D.CreatedSim;
                            if (s == null || s.HasBeenDestroyed || s != first)
                            {
                                DiagLine("visitorclear watch: body " + (s == null || s.HasBeenDestroyed ? "gone" : "replaced") + " id=" + D.SimDescriptionId + " at=" + SimClock.CurrentTime() + " last " + seen + " " + VcHolder(D));
                                if (D.SimDescriptionId == sVcMade) sVcBody = s == null || s.HasBeenDestroyed ? "gone" : "replaced";
                                return;
                            }
                            InteractionInstance ia = s.InteractionQueue == null ? null : s.InteractionQueue.GetCurrentInteraction();
                            seen = "at=" + SimClock.CurrentTime() + " lot=0x" + (s.LotCurrent == null ? 0UL : s.LotCurrent.LotId).ToString("X16") + " doing=" + (ia == null ? "-" : ia.GetType().FullName);
                        }
                        catch (Exception x) { DiagLine("visitorclear watch: threw " + x.GetType().Name); return; }
                    }
                    Simulator.Sleep(0);
                }
                if (D.SimDescriptionId == sVcMade && Loads == sVcLoads) sVcBody = "same";
                DiagLine("visitorclear watch: end id=" + D.SimDescriptionId + " last " + seen);
            }
        }

        static string VcCensus()
        {
            int lots = 0, born = 0, kept = 0, none = 0;
            try
            {
                foreach (Lot lot in LotManager.AllLots)
                {
                    if (lot == null || lot.IsWorldLot) continue;
                    lots++;
                    string head = "visitor-census: lot=0x" + lot.LotId.ToString("X16") + " name=\"" + lot.Name + "\" state=";
                    if (VcLotOutNow(lot.LotId)) { if (CbIndex(lot.LotId) >= 0) born++; DiagLine(head + "clouded"); continue; }
                    kept++;
                    VcLotWhy w;
                    string why = sVcWhy.TryGetValue(lot.LotId, out w) ? VK.Reason(w.Scan, w.Vc < 0 ? null : CloudedVisitorClearCore.Name(w.Vc), w.Answer) : VK.Reason(null, null, null);
                    if (why == "none") none++;
                    DiagLine(head + "kept reason=" + why);
                }
            }
            catch (Exception x) { none++; DiagLine("visitor-census: threw " + x.GetType().Name); }
            return VcSay("visitor-census: " + (VK.CensusOk(lots, kept, none) ? "OK" : "FAIL") + " lots=" + lots + " clouded=" + (lots - kept) + " born=" + born + " kept=" + kept + " no-reason=" + none);
        }
    }
}
