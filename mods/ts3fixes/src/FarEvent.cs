using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using GameStates = Sims3.Gameplay.GameStates;

namespace Ts3Fixes
{
    // Far events (docs/1064): the game side of the shared core: records, claims, lot holds, household test, scan, due end,
    // hold / resume and view staging. No lane adapter exists yet, so every event still runs as EA runs it.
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
            // park EA's stage; false = stay live. Idempotent. The parked state is saved by EA, so EA must be able to run on
            // from it after a load with no call from us (a save can happen while held or staging).
            public abstract bool Hold(FevRec r);
            // EA continues. Usually the host is built; on a fallback view or a live-only end there may be no body at all.
            public abstract bool Resume(FevRec r, FevState s);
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
            sFevStages.Clear(); sFevShownLots.Clear(); sFevMood.Clear();
            sFevEnded = sFevLiveOnly = sFevHeld = sFevStaged = sFevAborted = sFevErrors = 0;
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
            foreach (FevRec r in sFevBook.All())
            {
                if (r.Phase == FevPhase.Planned) FevPark(r);
                // a household Sim got involved, or a view we did not see: EA goes on
                else if (r.Phase == FevPhase.Held && (CbIndex(r.Lot) < 0 || FevHh(r))) FevGo(r);
            }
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
                if (done) { r.Phase = FevPhase.Ended; sFevEnded++; }
                else { sFevLiveOnly++; FevGo(r); }                  // rule 3: a household event never ends clouded
            }
            FevArm();
        }

        static void FevAdd(FevRec r)                            // idempotent on Key; sets a 0 Seed and a 0 Key
        {
            if (!sFevBook.Add(r, FevCore.World(World.GetWorldFileName()))) return;
            if (FevHh(r)) r.Flags |= FevFlags.Hh;
            FevPark(r);
            FevArm();
        }

        static void FevDrop(ulong key) { sFevBook.Drop(key); FevArm(); }
        // asked by re-cloud (SpiRecloudRefusal) and eventcrowd (EcScan)
        static bool FevHolds(ulong lot)
        {
            return (sFevBook.Count != 0 || sFevBook.LotHolds != 0) && sFevBook.Holds(lot, SimClock.CurrentTicks, FevLead());
        }

        static long FevLead() { return SimClock.ConvertToTicks(1f, TimeUnit.Hours); }

        // ---- hold / resume ----

        // Park EA's stage, only for a lot nobody sees and no household, selected or unknown-scope Sim in it.
        // mutant: ["a shown lot is parked", "|| CbIndex(r.Lot) < 0", ""]
        // mutant: ["a household event is parked", "|| FevHh(r)", ""]
        static void FevPark(FevRec r)
        {
            FevAdapter a = FevFor(r);
            long now = SimClock.CurrentTicks;
            if (a == null || r.Phase != FevPhase.Planned || now >= r.End || !FevOn(r.Kind) || CbIndex(r.Lot) < 0 || FevHh(r)) return;
            try { if (!a.Hold(r)) return; }
            catch (Exception e) { FevFail(a.GetType().Name + " hold", e); return; }
            r.Phase = FevPhase.Held;
            sFevHeld++;
            if (r.Host != 0) FevClaim(r.Host, r.End);
            if (r.Guests != null) foreach (ulong id in r.Guests) FevClaim(id, r.End);
        }

        static void FevGo(FevRec r)                             // EA runs on from its parked stage
        {
            FevAdapter a = FevFor(r);
            r.Phase = FevPhase.Live;
            try { if (!a.Resume(r, FevCore.StateAt(r, a.Table(r), SimClock.CurrentTicks))) AppliedLog().Add("tuned: farevents: " + a.GetType().Name + " resume refused MISSING"); }
            catch (Exception e) { FevFail(a.GetType().Name + " resume", e); }
        }

        // ---- view staging: the sliced page-in keeps the lot hidden while the guests are built, one a frame ----

        class FevStage
        {
            public FevRec R;
            public List<ulong> Want;
            public int Next;
            public long LastUs, SpentUs;
            public bool Done;
            public readonly List<ObjectGuid> Ids = new List<ObjectGuid>();
            public readonly List<uint> Flags = new List<uint>();
        }

        static readonly Dictionary<ulong, FevStage> sFevStages = new Dictionary<ulong, FevStage>();   // by lot
        static readonly List<ulong> sFevShownLots = new List<ulong>();
        static int sFevHeld, sFevStaged, sFevAborted, sFevErrors;

        // SpiFreeze: the lot is hidden now. true = staging, SpiPark keeps it so until FevStaging says otherwise.
        // A live-only event is not staged: EA builds its own guests once the lot shows.
        static bool FevOnView(ulong lot)
        {
            if (sFevBook.Count == 0 || sFevStages.ContainsKey(lot)) return false;
            try
            {
                long now = SimClock.CurrentTicks;
                foreach (FevRec r in sFevBook.At(lot))
                {
                    if (r.Phase != FevPhase.Held || now >= r.End || !FevOn(r.Kind) || FevHh(r)) continue;
                    FevStage st = new FevStage();
                    st.R = r;
                    st.Want = FevCore.StageList(r, FevCore.StateAt(r, FevFor(r).Table(r), now), sFevBook.Room(now));
                    st.LastUs = CbNowUs();
                    r.Phase = FevPhase.Staging;
                    r.Built = 0;
                    sFevStages[lot] = st;
                    return true;                                // one event a lot; the others resume when it shows
                }
            }
            catch (Exception e) { FevFail("view", e); }
            return false;
        }

        static bool FevStaging(ulong lot) { FevStage st; return sFevStages.TryGetValue(lot, out st) && !st.Done; }

        // CbStep, every frame: nothing while paused, saving, travelling or outside live mode.
        static void FevStageStep()
        {
            if (sFevStages.Count == 0 && sFevShownLots.Count == 0) return;
            if (SpiPaused() || sSaveBarrier || SaveInProgress() || !GameStates.IsLiveState || GameStates.IsTravelling) return;
            try
            {
                if (sFevShownLots.Count != 0)
                {
                    List<ulong> shown = new List<ulong>(sFevShownLots);
                    sFevShownLots.Clear();
                    foreach (ulong id in shown) FevFinishShown(id);
                }
                long now = CbNowUs();
                foreach (KeyValuePair<ulong, FevStage> p in sFevStages)
                {
                    FevStage st = p.Value;
                    if (st.Done) continue;
                    st.SpentUs += Math.Min(now - st.LastUs, 100000);   // a pause or a save does not use up the cap
                    st.LastUs = now;
                    if (st.Next >= st.Want.Count || st.SpentUs >= FevCore.kStageCapUs) { st.Done = true; continue; }
                    FevBuild(p.Key, st, st.Want[st.Next++]);
                    return;                                      // one Sim a frame
                }
            }
            catch (Exception e) { sFevErrors++; FevFail("stage step", e); }
        }

        // One guest's body, hidden until the reveal. Household, selected and unknown-scope Sims are not built or moved,
        // and a body that already stands elsewhere is not teleported.
        // mutant: ["household guest built", "|| IsPlayerDesc(d)", ""]
        // mutant: ["built body shown at once", "was | (uint)HiddenFlags.Model", "was"]
        static void FevBuild(ulong lotId, FevStage st, ulong id)
        {
            try
            {
                SimDescription d = SimDescription.Find(id);
                Lot lot = LotManager.GetLot(lotId);
                if (d == null || lot == null || IsPlayerDesc(d)) return;
                Sim s = d.CreatedSim;
                if (s != null) { if (s.LotCurrent == lot) st.R.Built++; return; }
                s = EcMake(d, true, lot.GetCenterPosition());
                if (s == null || s.HasBeenDestroyed) { sFevErrors++; return; }
                uint was = World.ObjectGetHiddenFlags(s.ObjectId);
                World.ObjectSetHiddenFlags(s.ObjectId, was | (uint)HiddenFlags.Model);
                st.Ids.Add(s.ObjectId); st.Flags.Add(was);
                st.R.Built++;
                sFevStaged++;
                FevMoodBack(d);
            }
            catch (Exception e) { sFevErrors++; FevFail("build", e); }
        }

        // SpiActivate, the lot becomes visible: our bodies too, in the same tick. Before the staging ended this is a forced
        // load (save, travel, edge wait, mode change): nothing is delayed, what is built stays as ordinary NPCs, EA's object
        // is still parked in its own stage, and Resume waits for the next live unpaused frame after the save.
        static void FevReveal(ulong lotId)
        {
            FevStage st;
            if (sFevStages.TryGetValue(lotId, out st))
            {
                sFevStages.Remove(lotId);
                if (!st.Done) sFevAborted++;
                else if (st.R.Host != 0 && st.Want.Contains(st.R.Host))
                {
                    SimDescription h = SimDescription.Find(st.R.Host);
                    if (h == null || h.CreatedSim == null) AppliedLog().Add("tuned: farevents: EMPTY lot=0x" + lotId.ToString("X16") + " host not built");
                }
                for (int i = 0; i < st.Ids.Count; i++)
                {
                    try
                    {
                        if (!Sims3.SimIFace.Objects.IsValid(st.Ids[i])) continue;
                        uint m = (uint)HiddenFlags.Model;
                        World.ObjectSetHiddenFlags(st.Ids[i], (World.ObjectGetHiddenFlags(st.Ids[i]) & ~m) | (st.Flags[i] & m));
                    }
                    catch (Exception e) { sFevErrors++; FevFail("reveal", e); }
                }
            }
            FevShown(lotId);
        }

        // A page-in of the lot ended, by any path. The work runs in FevStageStep, never inside a save.
        static void FevShown(ulong lotId)
        {
            if (sFevBook.Count != 0 && !sFevShownLots.Contains(lotId)) sFevShownLots.Add(lotId);
        }

        static void FevFinishShown(ulong lotId)
        {
            if (CbIndex(lotId) >= 0 || sFevStages.ContainsKey(lotId)) return;   // still not in
            foreach (FevRec r in sFevBook.At(lotId))
            {
                if (r.Phase == FevPhase.Ended)
                {
                    FevAdapter e = FevFor(r);
                    try { if (e != null) e.PagedIn(r); }
                    catch (Exception x) { FevFail(e.GetType().Name + " pagedin", x); }
                    sFevBook.Drop(r.Key);
                    continue;
                }
                if (r.Phase != FevPhase.Held && r.Phase != FevPhase.Staging) continue;
                if (!FevAlive(r)) { sFevBook.Drop(r.Key); continue; }
                r.Flags |= FevFlags.Viewed;
                FevGo(r);
                FevAdapter a = FevFor(r);
                Lot lot = LotManager.GetLot(lotId);
                foreach (FevGuest g in FevCore.StateAt(r, a.Table(r), SimClock.CurrentTicks).Guests)
                {
                    try
                    {
                        SimDescription d = SimDescription.Find(g.Id);
                        if (!g.Here || d == null || IsPlayerDesc(d) || d.CreatedSim == null || d.CreatedSim.LotCurrent != lot) continue;
                        a.Pose(r, d.CreatedSim, g);
                    }
                    catch (Exception x) { FevFail(a.GetType().Name + " pose", x); }
                }
            }
            FevArm();
        }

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

        // For the OnParticipantDeleted hook (lane F9): true = this body loss must not end the event.
        static bool FevTaking(ulong simId) { return sFevBook.Participant(simId); }

        // ---- moodlets for Sims without a body. Memory only, like the far moodlets (FarBuff.cs): a load loses them ----

        struct FevMood { public BuffNames B; public Origin O; public long At; }
        static readonly Dictionary<ulong, List<FevMood>> sFevMood = new Dictionary<ulong, List<FevMood>>();
        const float kFevMoodHours = 24f;                          // older than this at the return: dropped

        // false = not stored: the Sim is live (the caller writes it), household, selected or unknown.
        // mutant: ["household moodlet stored", "|| IsPlayerDesc(d)", ""]
        static bool FevMoodlet(ulong simId, BuffNames b, Origin o, long at)
        {
            try
            {
                SimDescription d = SimDescription.Find(simId);
                if (d == null || d.CreatedSim != null || IsPlayerDesc(d)) return false;
                FevMoodletClear(simId, b);
                List<FevMood> l;
                if (!sFevMood.TryGetValue(simId, out l)) sFevMood[simId] = l = new List<FevMood>();
                FevMood m = new FevMood(); m.B = b; m.O = o; m.At = at;
                l.Add(m);
                return true;
            }
            catch (Exception) { return false; }
        }

        static bool FevMoodletClear(ulong simId, BuffNames b)     // take it off the far record (sunrise, new moon)
        {
            List<FevMood> l;
            bool any = sFevMood.TryGetValue(simId, out l) && l.RemoveAll(delegate(FevMood m) { return m.B == b; }) > 0;
            List<FbRec> f;
            if (sFbHeld.TryGetValue(simId, out f)) any |= f.RemoveAll(delegate(FbRec r) { return r.B != null && r.B.Guid == b; }) > 0;
            if (l != null && l.Count == 0) sFevMood.Remove(simId);
            return any;
        }

        static void FevMoodBack(SimDescription d)                 // the Sim has a body again
        {
            List<FevMood> l;
            if (d == null || sFevMood.Count == 0 || !sFevMood.TryGetValue(d.SimDescriptionId, out l)) return;
            Sim s = d.CreatedSim;
            if (s == null || s.HasBeenDestroyed || s.BuffManager == null) return;
            sFevMood.Remove(d.SimDescriptionId);
            long old = SimClock.CurrentTicks - SimClock.ConvertToTicks(kFevMoodHours, TimeUnit.Hours);
            foreach (FevMood m in l)
            {
                try { if (m.At >= old && !IsPlayerDesc(d)) s.BuffManager.AddElement(m.B, m.O); }
                catch (Exception e) { FevFail("moodlet", e); }
            }
        }

        // For events with nothing to cloud: keep a Sim out of far takes, or a lot loaded, until a sim time.
        static void FevClaim(ulong simId, long until) { sFevBook.Claim(simId, until); }
        static void FevRelease(ulong simId) { sFevBook.Claim(simId, 0); }
        static bool FevClaimed(ulong simId) { return sFevBook.Claimed(simId, SimClock.CurrentTicks); }
        static void FevHoldLot(ulong lot, long until) { sFevBook.HoldLot(lot, until); }  // FevHolds answers for it; until 0 = release

        static string FevStatus()                               // op farevents-status
        {
            return "records=" + sFevBook.Count + " claims=" + sFevBook.Claims + " lotholds=" + sFevBook.LotHolds
                + " ended=" + sFevEnded + " live-only=" + sFevLiveOnly + " adapters=" + sFevAdapters.Count
                + " held=" + sFevHeld + " staging=" + sFevStages.Count + " built=" + sFevStaged + " aborted=" + sFevAborted
                + " moods=" + sFevMood.Count + " errors=" + sFevErrors;
        }
    }
}
