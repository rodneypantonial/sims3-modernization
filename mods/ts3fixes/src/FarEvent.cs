using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // Far events (docs/1064): the game side of the shared core. F0b part 1: records, claims, lot holds, household test,
    // scan and due end. Not built: view staging, hold / resume, taking, moodlets (docs/handoff/far-events-core-1227.md):
    // nothing parks EA's stage yet, so every event runs as EA runs it.
    // Lanes edit only their own FarEvent<Lane>.cs (and the shared entry their docs/1064 ยง5.2 row names).
    // Slots (ten each; F0 has 20, F9 included): F0 9463, F1 9483, F2 9493, F3 9503, F4 9766, F5 9776, F6 9786, F7 9796, F8 9420,
    // F10 9430, F11 9440, F12 9450, F13b 6320, F13c 6330, F13d 6393, F13e 6403-6407.
    public static partial class Fixes
    {
        // One per FevKind, or per (FevKind, Sub) where one kind covers events with their own rules.
        abstract class FevAdapter
        {
            public abstract FevKind Kind { get; }
            public virtual int Sub { get { return -1; } }                   // -1 = every Sub of Kind
            public abstract void Hooks();                                   // Patch(...) calls, once, at load
            // after load and at the daily check. Leave Key and Seed 0: the core sets them on add.
            public abstract void Scan(List<FevRec> into);
            public abstract object EaObject(FevRec r);                      // EA's object now, or null
            // false = EA has ended it. Override where EA has no object (festival, a Planned brawl).
            public virtual bool Alive(FevRec r) { return EaObject(r) != null; }
            // more reasons to stay live only (a household Sim on the way, competing); adds to FevHh, never removes
            public virtual bool HhInvolved(FevRec r) { return false; }
            public virtual void Reset() { }                                 // world quit: drop every EA and Sim reference
            public virtual void Rebind(FevRec r, Sim s) { }                 // s has a new body after a re-cloud: put it in EA's lists
            // r.Lot is paged in and not yet visible: replay what End could not place (burnt tiles, rocks, event layout).
            // F0b keeps an Ended record until this call.
            public virtual void PagedIn(FevRec r) { }
            public abstract FevTable Table(FevRec r);
            public abstract bool Hold(FevRec r);                            // park EA's stage; false = stay live
            public abstract bool Resume(FevRec r, FevState s);              // host is built, EA continues
            public abstract void Pose(FevRec r, Sim s, FevGuest g);         // push one interaction
            public abstract bool End(FevRec r);                             // EA's outcome once; no yield
        }

        static readonly List<FevAdapter> sFevAdapters = new List<FevAdapter>();

        static FevAdapter FevFor(FevRec r)
        {
            foreach (FevAdapter a in sFevAdapters)
                if (a.Kind == r.Kind && (a.Sub < 0 || a.Sub == r.Sub)) return a;
            return null;
        }

        // mutant: ["alien switch", "case FevKind.Alien: return \"farevnight\";", ""]
        // mutant: ["hold lanes ungated", "if (ShortcutOn(\"farevhold\"))", "if (true)"]
        static string FevSwitch(FevKind k)
        {
            switch (k)
            {
                case FevKind.Festival: return "farevfestival";
                case FevKind.NpcParty: return "farevnpcparty";
                case FevKind.PlayerParty: return "farevplayerparty";
                case FevKind.Wedding: return "farevwedding";
                case FevKind.NpcShow: case FevKind.SimFest: return "farevshow";
                case FevKind.Dj: case FevKind.Gig: return "farevcrowd";
                case FevKind.Prom: case FevKind.Graduation: return "farevschool";
                case FevKind.Brawl: case FevKind.Invasion: return "farevtrouble";
                case FevKind.Orientation: case FevKind.Science: case FevKind.Jam: return "farevgather";
                case FevKind.Visit: return "farevguests";
                case FevKind.Alien: return "farevnight";
                default: return "farevmisc";
            }
        }

        static bool FevOn(FevKind k) { return ShortcutOn("farevents") && ShortcutOn(FevSwitch(k)); }

        // Hooks go in only for switches on at load.
        static void ApplyFarEvents()
        {
            if (!ShortcutOn("farevents")) return;
            List<FevAdapter> all = new List<FevAdapter>();
            FevWeddingRegister(all);
            FevFestivalRegister(all);
            FevNpcPartyRegister(all);
            FevPlayerPartyRegister(all);
            FevShowRegister(all);
            FevCrowdRegister(all);
            FevSchoolRegister(all);
            FevMiscRegister(all);
            FevTroubleRegister(all);
            FevGatherRegister(all);
            FevGuestsRegister(all);
            FevNightRegister(all);
            World.OnWorldQuitEventHandler -= FevWorldQuit;
            World.OnWorldQuitEventHandler += FevWorldQuit;
            World.OnWorldLoadFinishedEventHandler -= FevWorldLoaded;
            World.OnWorldLoadFinishedEventHandler += FevWorldLoaded;
            foreach (FevAdapter a in all)
            {
                if (FevOn(a.Kind)) FevRegister(a);
            }
            // lanes without a FevKind: hooks only, gated here by their own switch
            if (ShortcutOn("farevfuture"))
            {
                try { ApplyFevFuture(); }
                catch (Exception e) { FevFail("future hooks", e); }
            }
            if (ShortcutOn("farevhold"))
            {
                try { ApplyFevHolds(); }
                catch (Exception e) { FevFail("hold hooks", e); }
                try { ApplyFevResort(); }
                catch (Exception e) { FevFail("resort hooks", e); }
            }
            if (ShortcutOn("farevrecloud"))
            {
                try { ApplyFevRecloud(); }
                catch (Exception e) { FevFail("recloud hooks", e); }
            }
        }

        // A refused or failed adapter is not registered, so its events stay EA's. MISSING fails a queue job.
        static void FevRegister(FevAdapter a)
        {
            foreach (FevAdapter b in sFevAdapters)
                if (b.Kind == a.Kind && FevCore.Clash(a.Sub, b.Sub))
                {
                    AppliedLog().Add("tuned: farevents: duplicate adapter " + a.Kind + "/" + a.Sub + " " + a.GetType().Name + " refused, " + b.GetType().Name + " kept MISSING");
                    return;
                }
            try { a.Hooks(); sFevAdapters.Add(a); }
            catch (Exception e) { FevFail(a.GetType().Name + " hooks", e); }
        }

        static void FevFail(string what, Exception e) { AppliedLog().Add("tuned: farevents: " + what + " threw " + e.GetType().Name + " MISSING"); }

        static void FevWorldQuit(object sender, EventArgs e)
        {
            foreach (FevAdapter a in sFevAdapters)
            {
                try { a.Reset(); }
                catch (Exception x) { FevFail(a.GetType().Name + " reset", x); }
            }
            FevClear();
        }

        // Called by F9 (and F0b) when a taken Sim has a body again.
        static void FevRebind(FevRec r, Sim s)
        {
            FevAdapter a = FevFor(r);
            if (a == null) return;
            try { a.Rebind(r, s); }
            catch (Exception e) { FevFail(a.GetType().Name + " rebind", e); }
        }

        static readonly FevBook sFevBook = new FevBook();
        static AlarmHandle sFevDue = AlarmHandle.kInvalidHandle, sFevDaily = AlarmHandle.kInvalidHandle;
        static int sFevEnded, sFevLiveOnly;

        static void FevClear()                                  // world quit: drop every record
        {
            sFevBook.Clear();
            sFevEnded = sFevLiveOnly = 0;
            FevRemoveAlarm(ref sFevDue);
            FevRemoveAlarm(ref sFevDaily);
        }

        static void FevRemoveAlarm(ref AlarmHandle h)
        {
            if (h != AlarmHandle.kInvalidHandle) AlarmManager.Global.RemoveAlarm(h);
            h = AlarmHandle.kInvalidHandle;
        }

        // Alarms only (never saved, never fire while paused): no per-tick work.
        static void FevWorldLoaded(object sender, EventArgs e)
        {
            try
            {
                FevRemoveAlarm(ref sFevDaily);
                sFevDaily = AlarmManager.Global.AddAlarmRepeating(24f, TimeUnit.Hours, FevScanAll, 24f, TimeUnit.Hours,
                    "Ts3Fixes far events scan", AlarmType.NeverPersisted, null);
                FevScanAll();
            }
            catch (Exception x) { FevFail("world load", x); }
        }

        static void FevScanAll()
        {
            List<FevRec> found = new List<FevRec>();
            foreach (FevAdapter a in sFevAdapters)
            {
                try { a.Scan(found); }
                catch (Exception e) { FevFail(a.GetType().Name + " scan", e); }
            }
            foreach (FevRec r in found) FevAdd(r);
            // EA ended it itself. Ended records stay (PagedIn, and no second outcome after a rescan).
            foreach (FevRec r in sFevBook.All())
                if (r.Phase != FevPhase.Ended && !FevAlive(r)) sFevBook.Drop(r.Key);
            FevArm();
        }

        static bool FevAlive(FevRec r)
        {
            FevAdapter a = FevFor(r);
            if (a == null) return false;
            try { return a.Alive(r); }
            catch (Exception e) { FevFail(a.GetType().Name + " alive", e); return true; }
        }

        // One alarm for the earliest end of a held event.
        static void FevArm()
        {
            FevRemoveAlarm(ref sFevDue);
            long next = sFevBook.NextEnd();
            if (next == long.MaxValue) return;
            float h = Math.Max(0.02f, SimClock.ConvertFromTicks(next - SimClock.CurrentTicks, TimeUnit.Hours));
            sFevDue = AlarmManager.Global.AddAlarm(h, TimeUnit.Hours, FevDueNow, "Ts3Fixes far events end", AlarmType.NeverPersisted, null);
        }

        // docs/1064 ง1.6: no yield between the checks and End, so a save cannot fall between them.
        static void FevDueNow()
        {
            sFevDue = AlarmHandle.kInvalidHandle;
            foreach (FevRec r in sFevBook.Due(SimClock.CurrentTicks))
            {
                if (!FevAlive(r)) { sFevBook.Drop(r.Key); continue; }
                bool done = false;
                if (!FevHh(r))
                {
                    FevAdapter a = FevFor(r);
                    try { done = a.End(r); }
                    catch (Exception e) { FevFail(a.GetType().Name + " end", e); }
                }
                r.Phase = done ? FevPhase.Ended : FevPhase.Live;    // rule 3: a household event never ends clouded
                if (done) sFevEnded++; else sFevLiveOnly++;
            }
            FevArm();
        }

        static void FevAdd(FevRec r)                            // idempotent on Key; sets a 0 Seed and a 0 Key
        {
            if (!sFevBook.Add(r, FevCore.World(World.GetWorldFileName()))) return;
            if (FevHh(r)) r.Flags |= FevFlags.Hh;
            FevArm();
        }

        static void FevDrop(ulong key) { sFevBook.Drop(key); FevArm(); }
        static bool FevHolds(ulong lot) { return sFevBook.Holds(lot, SimClock.CurrentTicks); }  // asked by re-cloud and EcTick
        static bool FevOnView(ulong lot) { return false; }      // true = staging, delay the reveal (not built)

        // docs/1064 ง4 rule 2, asked fresh each time. Live only when a household, selected or unknown-scope Sim hosts it or is
        // on its lot, or the adapter says so (on the way, competing). An invited Sim elsewhere does not count, so End must
        // still test each Sim it writes (HouseholdExempt / IsPlayerDesc).
        static bool FevHh(FevRec r)
        {
            try
            {
                if (r.Host != 0 && IsPlayerDesc(SimDescription.Find(r.Host))) return true;
                Household h = Household.ActiveHousehold;
                if (h == null) return true;
                foreach (Sim s in h.Sims)
                    if (s == null || s.LotCurrent == null || s.LotCurrent.LotId == r.Lot) return true;
                Sim sel = PlumbBob.SelectedActor;
                if (sel != null && (sel.LotCurrent == null || sel.LotCurrent.LotId == r.Lot)) return true;
                FevAdapter a = FevFor(r);
                return a != null && a.HhInvolved(r);
            }
            catch (Exception) { return true; }                  // unknown counts as household
        }

        static bool FevTaking(ulong simId) { return false; }
        static bool FevMoodlet(ulong simId, BuffNames b, Origin o, long at) { return false; }  // false = Sim is live or household
        static bool FevMoodletClear(ulong simId, BuffNames b) { return false; }  // take it off the far record (sunrise, new moon)
        // For events with nothing to cloud: keep a Sim out of far takes, or a lot loaded, until a sim time.
        static void FevClaim(ulong simId, long until) { sFevBook.Claim(simId, until); }
        static void FevRelease(ulong simId) { sFevBook.Claim(simId, 0); }
        static bool FevClaimed(ulong simId) { return sFevBook.Claimed(simId, SimClock.CurrentTicks); }
        static void FevHoldLot(ulong lot, long until) { sFevBook.HoldLot(lot, until); }  // FevHolds answers for it; until 0 = release

        static string FevStatus()                               // op farevents-status
        {
            return "records=" + sFevBook.Count + " claims=" + sFevBook.Claims + " lotholds=" + sFevBook.LotHolds
                + " ended=" + sFevEnded + " live-only=" + sFevLiveOnly + " adapters=" + sFevAdapters.Count;
        }
    }
}
