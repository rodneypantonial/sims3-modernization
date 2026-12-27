using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Abstracts;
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
    // Lanes edit only their own FarEvent<Lane>.cs (and the shared entry their docs/1064 §5.2 row names).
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
            // Contract (docs/1064 §4): true only when EA can no longer run the event by itself (no EA alarm, situation or
            // party tick starts, advances or ends it), also in a save made now and loaded again, until Resume or End.
            // false = EA was not stopped and nothing was written. Idempotent: called again after every load. The parked state
            // is saved by EA, so Resume must work from it.
            public abstract bool Hold(FevRec r);
            // EA continues. Usually the host is built; on a fallback view or a live-only end there may be no body at all.
            public abstract bool Resume(FevRec r, FevState s);
            public abstract void Pose(FevRec r, Sim s, FevGuest g);         // push one interaction
            public abstract bool End(FevRec r);                             // EA's outcome once; no yield
            // every 2 s while the camera is at a started event whose lot is loaded (no page-in to react to). Idempotent.
            public virtual void View(FevRec r) { }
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
            sFevStages.Clear(); sFevShownLots.Clear(); sFevMood.Clear(); sFevBack.Clear();
            sFevNotHeld = sFevGivenBack = sFevKept = 0;
            sFevEnded = sFevLiveOnly = sFevHeld = sFevStaged = sFevAborted = sFevErrors = 0;
            sFevRetried = sFevFilled = sFevWithdrawn = sFevAway = sFevEndedMid = sFevOffLot = 0;
            sFevSweepUs = 0;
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
                sFevAtLoad = true;                              // nothing has ticked yet: hold before EA's stage can run
                FevScanAll();
            }
            catch (Exception x) { FevFail("world load", x); }
            finally { sFevAtLoad = false; }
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
                // a household Sim got involved, or a view we did not see: EA goes on (never a withdrawn event, unless household)
                else if (r.Phase == FevPhase.Held)
                {
                    bool hh = FevHh(r);
                    if ((CbIndex(r.Lot) < 0 || hh) && FevCore.MayResume(r, SimClock.CurrentTicks, hh)) FevGo(r);
                }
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

        // docs/1064 §1.6: no yield between the checks and End, so a save cannot fall between them.
        static void FevDueNow()
        {
            sFevDue = AlarmHandle.kInvalidHandle;
            foreach (FevRec r in sFevBook.Due(SimClock.CurrentTicks)) FevEnd(r);
            FevArm();
        }

        // The end of a held event. A withdrawn one is never handed to EA: when End refuses it is dropped as ended.
        // mutant: ["withdrawn event run live by EA", "else if (r.Far && !hh)", "else if (false)"]
        static void FevEnd(FevRec r)
        {
            if (!FevAlive(r)) { sFevBook.Drop(r.Key); return; }
            bool done = false, hh = FevHh(r);
            if (!hh)
            {
                FevAdapter a = FevFor(r);
                try { done = a.End(r); }
                catch (Exception e) { FevFail(a.GetType().Name + " end", e); }
            }
            if (done) { r.Phase = FevPhase.Ended; sFevEnded++; }
            else if (r.Far && !hh) { r.Phase = FevPhase.Ended; FevLog("farevents: end refused for a withdrawn event lot=0x" + r.Lot.ToString("X16") + " MISSING"); }
            else { sFevLiveOnly++; FevGo(r); }                      // rule 3: a household event never ends clouded
        }

        static void FevLog(string l) { ShortcutLog(l); DiagLine(l); }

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

        // Park EA's stage, only for a lot nobody sees and no household, selected or unknown-scope Sim in it. Right after a load
        // that includes a loaded lot away from the camera (it may hold the Sims of a build the save cut off): held, unseen.
        // mutant: ["a shown lot is parked", "|| (shown && !cut))", ")"]
        // mutant: ["a household event is parked", "FevHh(r) || (shown", "(shown"]
        static void FevPark(FevRec r)
        {
            FevAdapter a = FevFor(r);
            long now = SimClock.CurrentTicks;
            if (a == null || r.Phase != FevPhase.Planned || now >= r.End || !FevOn(r.Kind)) return;
            bool shown = CbIndex(r.Lot) < 0;
            Lot lot = shown && sFevAtLoad && now >= r.Start ? LotManager.GetLot(r.Lot) : null;
            bool cut = lot != null && !HlCamNear(lot), held = false;
            if (FevHh(r) || (shown && !cut)) return;
            try { held = a.Hold(r); }
            catch (Exception e) { FevFail(a.GetType().Name + " hold", e); }
            if (!held)
            {
                if ((r.Flags & FevFlags.NotHeld) != 0) return;      // the sweep asks again: counted once
                r.Flags |= FevFlags.NotHeld;
                sFevNotHeld++;
                FevLog("farevents: HOLD-FAILED EA still runs it lot=0x" + r.Lot.ToString("X16") + " kind=" + r.Kind);
                return;
            }
            r.Phase = FevPhase.Held;
            r.Far = cut;                                            // loaded lot: never handed to EA live
            sFevHeld++;
            if (r.Host != 0) FevClaim(r.Host, r.End, r.Key);
            if (r.Guests != null) foreach (ulong id in r.Guests) FevClaim(id, r.End, r.Key);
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
            public ulong Partner;                   // second lead (the couple), 0 = none
            public int Next, Tries;
            public long LastUs, SpentUs;
            public bool Done, Away;
            public List<EventCrowdCore.Cand> Fill;  // the eventcrowd picker's list, read at the first failed place
            public int FillAt;
            public readonly List<ObjectGuid> Ids = new List<ObjectGuid>();
            public readonly List<uint> Flags = new List<uint>();
            public readonly List<ulong> Sims = new List<ulong>();   // Ids, Flags, Sims: only bodies this build created
            public void Own(ObjectGuid g, uint was, ulong sim) { Ids.Add(g); Flags.Add(was); Sims.Add(sim); }
        }

        // Bodies of a build that was cut off (forced load, mode change, save, withdrawn): given back to far-Sim later.
        class FevBack { public ObjectGuid G; public ulong Lot; public int Tries; public long NextUs; public bool Place; }
        static readonly Dictionary<ulong, FevBack> sFevBack = new Dictionary<ulong, FevBack>();   // by Sim
        static int sFevNotHeld, sFevGivenBack, sFevKept;
        static bool sFevAtLoad;
        const long kFevBackUs = 5000000;

        static readonly Dictionary<ulong, FevStage> sFevStages = new Dictionary<ulong, FevStage>();   // by lot
        static readonly List<ulong> sFevShownLots = new List<ulong>();
        static int sFevHeld, sFevStaged, sFevAborted, sFevErrors, sFevRetried, sFevFilled, sFevWithdrawn, sFevAway, sFevEndedMid, sFevOffLot;
        static long sFevSweepUs;
        const long kFevSweepUs = 2000000;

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
                    SimDescription h = r.Host == 0 ? null : SimDescription.Find(r.Host);
                    if (h != null && h.Partner != null && r.Guests != null && Array.IndexOf(r.Guests, h.Partner.SimDescriptionId) >= 0)
                        st.Partner = h.Partner.SimDescriptionId;
                    r.Far = false;                              // a new view tries a withdrawn event again
                    st.Want = FevCore.StageList(r, FevCore.StateAt(r, FevFor(r).Table(r), now), sFevBook.Room(now), st.Partner);
                    st.LastUs = CbNowUs();
                    r.Phase = FevPhase.Staging;
                    r.Built = 0;
                    sFevStages[lot] = st;
                    FevClaimAll(r, r.End);
                    if ((r.Host != 0 && !st.Want.Contains(r.Host)) || (st.Partner != 0 && !st.Want.Contains(st.Partner)))
                        FevWithdraw(st, "no-room", r.Host);     // D6: no room for a lead
                    return true;                                // one event a lot; the others resume when it shows
                }
            }
            catch (Exception e) { FevFail("view", e); }
            return false;
        }

        static void FevClaimAll(FevRec r, long until)
        {
            if (r.Host != 0) sFevBook.Claim(r.Host, until, r.Key);
            if (r.Guests != null) foreach (ulong id in r.Guests) sFevBook.Claim(id, until, r.Key);
        }

        // Not shown this view: the far record stays (EA's stage stays parked), its Sims are free again. It ends far at due.
        static void FevWithdraw(FevStage st, string why, ulong sim)
        {
            st.Done = true;
            st.R.Far = true;
            st.R.Phase = FevPhase.Held;
            st.R.Built = 0;
            FevClaimAll(st.R, 0);
            sFevWithdrawn++;
            FevLog("farevents: WITHDRAWN lot=0x" + st.R.Lot.ToString("X16") + " kind=" + st.R.Kind + " why=" + why + " sim=" + sim);
            FevArm();
        }

        static bool FevStaging(ulong lot) { FevStage st; return sFevStages.TryGetValue(lot, out st) && !st.Done; }

        // CbStep, every frame: nothing while paused, saving, travelling or outside live mode.
        static void FevStageStep()
        {
            if (sFevBook.Count == 0 && sFevStages.Count == 0 && sFevShownLots.Count == 0 && sFevBack.Count == 0) return;
            if (SpiPaused() || sSaveBarrier || SaveInProgress() || !GameStates.IsLiveState || GameStates.IsTravelling) return;
            try
            {
                foreach (FevStage h in sFevStages.Values) FevRehide(h);
                FevShownStep();
                FevBackStep();
                long now = CbNowUs();
                // after a load, a view that ended, a household Sim that left: park what can be parked now
                if (now - sFevSweepUs >= kFevSweepUs)
                {
                    sFevSweepUs = now;
                    foreach (FevRec r in sFevBook.All())
                    {
                        if (r.Phase == FevPhase.Planned) FevPark(r);
                        FevView(r);
                    }
                }
                if (sFevStages.Count == 0) return;
                foreach (KeyValuePair<ulong, FevStage> p in new List<KeyValuePair<ulong, FevStage>>(sFevStages))
                {
                    FevStage st = p.Value;
                    if (st.Done) continue;
                    long step = Math.Min(now - st.LastUs, 100000);      // a pause or a save does not use up the ceiling
                    st.LastUs = now;
                    if (SimClock.CurrentTicks >= st.R.End) { FevEndMidBuild(st); continue; }
                    if (FevHh(st.R)) { st.Done = true; continue; }      // a household Sim got involved: EA's event, live
                    if (!HlCamNear(LotManager.GetLot(p.Key))) { FevLookAway(st); continue; }
                    if (st.Away) { st.Away = false; st.Next = st.Tries = 0; FevClaimAll(st.R, st.R.End); }
                    st.SpentUs += step;
                    if (st.Next >= st.Want.Count) { st.Done = true; continue; }
                    if (st.SpentUs >= FevCore.kStageCapUs) { FevWithdraw(st, "ceiling", st.Want[st.Next]); continue; }
                    FevBuild(p.Key, st);
                    return;                                             // one Sim a frame
                }
            }
            catch (Exception e) { sFevErrors++; FevFail("stage step", e); }
        }

        // A reset, a fade-in or AddToWorld clears our hidden bit: set it again every frame.
        // mutant: ["hidden bit not set again", "World.ObjectSetHiddenFlags(g, now | (uint)HiddenFlags.Model);", ";"]
        static void FevRehide(FevStage st)
        {
            foreach (ObjectGuid g in st.Ids)
            {
                if (!Sims3.SimIFace.Objects.IsValid(g)) continue;
                uint now = World.ObjectGetHiddenFlags(g);
                if ((now & (uint)HiddenFlags.Model) == 0) World.ObjectSetHiddenFlags(g, now | (uint)HiddenFlags.Model);
            }
        }

        static void FevView(FevRec r)
        {
            long now = SimClock.CurrentTicks;
            if ((r.Phase != FevPhase.Planned && r.Phase != FevPhase.Live) || now < r.Start || now >= r.End || !FevOn(r.Kind)
                || CbIndex(r.Lot) >= 0 || sFevStages.ContainsKey(r.Lot)) return;
            Lot lot = LotManager.GetLot(r.Lot);
            FevAdapter a = FevFor(r);
            if (a == null || lot == null || !HlCamNear(lot) || FevHh(r)) return;
            r.Flags |= FevFlags.Viewed;
            try { a.View(r); }
            catch (Exception e) { FevFail(a.GetType().Name + " view", e); }
        }

        // Also called by CbStep right after the checks, so Resume runs in the frame of the reveal, not one later.
        static void FevShownStep()
        {
            if (sFevShownLots.Count == 0 || SpiPaused() || sSaveBarrier || SaveInProgress() || !GameStates.IsLiveState || GameStates.IsTravelling) return;
            List<ulong> shown = new List<ulong>(sFevShownLots);
            sFevShownLots.Clear();
            try { foreach (ulong id in shown) FevFinishShown(id); }
            catch (Exception e) { sFevErrors++; FevFail("shown step", e); }
        }

        // Guests are made at the lot centre (no footprints while staging); EA's safe spot once the lot is whole. That call
        // sends a Sim home when it finds none: back to the centre, counted.
        // mutant: ["guest left off the lot", "if (s.LotCurrent != lot) { s.SetPosition(lot.GetCenterPosition()); sFevOffLot++;", "if (false) {"]
        static void FevPlace(ulong lotId, ObjectGuid g)
        {
            Lot lot = LotManager.GetLot(lotId);
            Sim s = GameObject.GetObject<Sim>(g);
            if (lot == null || s == null || s.HasBeenDestroyed || IsPlayerSim(s)) return;
            sNoYield++;
            try
            {
                if (s.LotCurrent != lot) s.SetPosition(lot.GetCenterPosition());
                s.AttemptToPutInSafeLocation(false);
                if (s.LotCurrent != lot) { s.SetPosition(lot.GetCenterPosition()); sFevOffLot++; FevLog("farevents: guest off the lot after placement lot=0x" + lotId.ToString("X16") + " sim=" + s.SimDescription.SimDescriptionId); }
            }
            finally { sNoYield--; }
        }

        // Nobody looks: the claims go, so far-Sim may take the bodies back after its own dwell. The lot stays clouded and
        // the bodies hidden; a new look builds from the start and keeps whoever still has a body.
        static void FevLookAway(FevStage st)
        {
            if (st.Away) return;
            st.Away = true;
            st.R.Built = 0;
            FevClaimAll(st.R, 0);
            sFevAway++;
        }

        // The event ended during the build: its outcome once, the Sims free, the lot shows without it.
        static void FevEndMidBuild(FevStage st)
        {
            st.Done = true;
            st.R.Far = true;                                            // not finished: EA never runs it live
            st.R.Phase = FevPhase.Held;
            st.R.Built = 0;
            FevClaimAll(st.R, 0);
            sFevEndedMid++;
            FevEnd(st.R);
            FevArm();
        }

        // One place, hidden until the reveal. Household, selected and unknown-scope Sims are not built or moved, and a
        // body that already stands elsewhere is not teleported: that place counts as failed.
        // mutant: ["household guest built", "if (IsPlayerDesc(d)) { st.Next++; return; }", ""]
        // mutant: ["built body shown at once", "was | (uint)HiddenFlags.Model", "was"]
        static void FevBuild(ulong lotId, FevStage st)
        {
            ulong id = st.Want[st.Next];
            string why = "no-sim";
            try
            {
                SimDescription d = SimDescription.Find(id);
                Lot lot = LotManager.GetLot(lotId);
                if (d != null && lot != null)
                {
                    if (IsPlayerDesc(d)) { st.Next++; return; }
                    if (d.ToddlerOrBelow && d.LotHome != lot) { st.Next++; return; }   // EA's safe spot sends them home
                    Sim s = d.CreatedSim;
                    if (s != null && s.LotCurrent == lot)
                    {
                        FevBack b;                          // ours from a cut-off build, not given back yet: ours again
                        if (sFevBack.TryGetValue(id, out b) && b.G == s.ObjectId) { sFevBack.Remove(id); st.Own(b.G, FevHide(b.G), id); }
                        st.R.Built++; st.Next++; st.Tries = 0; return;
                    }
                    why = "elsewhere";
                    if (s == null)
                    {
                        why = "not-built";
                        ulong asPlaced = sFt4AsPlaced;
                        sFt4AsPlaced = id;                  // a far-held guest comes to our spot, not its home footpath (FrbAt)
                        try { s = EcMake(d, true, lot.GetCenterPosition()); }
                        finally { sFt4AsPlaced = asPlaced; }
                        if (s != null && !s.HasBeenDestroyed)
                        {
                            sFevBack.Remove(id);
                            st.Own(s.ObjectId, FevHide(s.ObjectId), id);
                            st.R.Built++; st.Next++; st.Tries = 0;
                            sFevStaged++;
                            FevMoodBack(d);
                            return;
                        }
                    }
                }
            }
            catch (Exception e) { sFevErrors++; why = "threw"; FevFail("build", e); }
            FevPlaceFailed(st, id, why);
        }

        static uint FevHide(ObjectGuid g)                        // returns the flags before
        {
            uint was = World.ObjectGetHiddenFlags(g);
            World.ObjectSetHiddenFlags(g, was | (uint)HiddenFlags.Model);
            return was;
        }

        // Live, unpaused frames only (FevStageStep), at most one far take a frame. Waits while the camera is at the lot or an
        // event claims the Sim; after kBackTries refusals, or with far takes off, the Sim stays an ordinary Sim.
        // mutant: ["household body given back", " && !IsPlayerSim(s);", ";"]
        static void FevBackStep()
        {
            if (sFevBack.Count == 0) return;
            long now = CbNowUs();
            foreach (KeyValuePair<ulong, FevBack> p in new List<KeyValuePair<ulong, FevBack>>(sFevBack))
            {
                FevBack b = p.Value;
                if (now < b.NextUs) continue;
                b.NextUs = now + kFevBackUs;
                try
                {
                    Sim s = Sims3.SimIFace.Objects.IsValid(b.G) ? GameObject.GetObject<Sim>(b.G) : null;
                    bool mine = s != null && !s.HasBeenDestroyed && !IsPlayerSim(s);
                    if (mine && b.Place) { b.Place = false; FevPlace(b.Lot, b.G); }
                    Lot lot = LotManager.GetLot(b.Lot);
                    int act = FevCore.OnBack(mine, mine && FevClaimed(p.Key), lot != null && HlCamNear(lot));
                    if (act == FevCore.kBackWait) continue;
                    if (act == FevCore.kBackDrop) { sFevBack.Remove(p.Key); continue; }
                    int refuse;
                    FarTake t = FxTakeForUnload(s, 0, 0, out refuse);    // lot 0: no lot waits for it
                    if (t == FarTake.Refused && ++b.Tries < FevCore.kBackTries) return;
                    sFevBack.Remove(p.Key);
                    if (t == FarTake.Pending || t == FarTake.Taken) sFevGivenBack++;
                    else { sFevKept++; FevLog("farevents: guest kept as an ordinary Sim sim=" + p.Key + " take=" + t + " why=" + refuse); }
                    return;
                }
                catch (Exception e) { sFevErrors++; sFevBack.Remove(p.Key); FevFail("give back", e); }
            }
        }

        // Retry; then a lead withdraws the event, anyone else gives the place to a Sim of the eventcrowd picker.
        static void FevPlaceFailed(FevStage st, ulong id, string why)
        {
            bool lead = id == st.R.Host || id == st.Partner;
            int act = FevCore.OnFail(++st.Tries, lead);
            if (act == FevCore.kRetry) { sFevRetried++; return; }
            ulong other = act == FevCore.kFill ? FevPick(st) : 0;
            if (other == 0) { FevWithdraw(st, (lead ? "lead-" : "no-filler-") + why, id); return; }
            st.Want[st.Next] = other;
            st.Tries = 0;
            int i = st.R.Guests == null ? -1 : Array.IndexOf(st.R.Guests, id);
            if (i >= 0) st.R.Guests[i] = other;
            sFevBook.Claim(id, 0);
            sFevBook.Claim(other, st.R.End, st.R.Key);
            sFevFilled++;
            FevLog("farevents: place filled lot=0x" + st.R.Lot.ToString("X16") + " failed=" + id + " why=" + why + " with=" + other);
        }

        // The next idle Sim without a body from eventcrowd's picker (EcMay: never household, selected, unknown or claimed);
        // parked Sims come back on their own task, so they are not used here. 0 = nobody left.
        // mutant: ["household filler", "|| IsPlayerDesc(d)) continue;", ") continue;"]
        static ulong FevPick(FevStage st)
        {
            try
            {
                if (st.Fill == null)
                {
                    Lot lot = LotManager.GetLot(st.R.Lot);
                    if (lot == null) return 0;
                    st.Fill = EcCands(lot.GetCenterPosition());
                }
                while (st.FillAt < st.Fill.Count)
                {
                    EventCrowdCore.Cand c = st.Fill[st.FillAt++];
                    if (c.Src == EventCrowdCore.SParked || st.Want.Contains(c.Id) || FevClaimed(c.Id)) continue;
                    SimDescription d = SimDescription.Find(c.Id);
                    if (d == null || d.CreatedSim != null || IsPlayerDesc(d)) continue;
                    return c.Id;
                }
            }
            catch (Exception e) { sFevErrors++; FevFail("pick", e); }
            return 0;
        }

        // SpiActivate, the lot becomes visible: our bodies too, in the same tick. With places still open this is a forced
        // load (save, travel, edge wait, mode change): nothing waits, the event is withdrawn (unseen and held), EA's object
        // stays parked in its own stage. The bodies we made are unhidden (valid ordinary Sims in a save) and queued for
        // FevBackStep; inside a save nothing else is done to them.
        // mutant: ["half-built event resumed", "if (st.Next < st.Want.Count) { sFevAborted++; FevWithdraw(st, \"forced-load\", st.Want[st.Next]); }", ""]
        static void FevReveal(ulong lotId)
        {
            FevStage st;
            if (sFevStages.TryGetValue(lotId, out st))
            {
                sFevStages.Remove(lotId);
                if (!st.Done)
                {
                    if (st.Away) st.Next = 0;
                    if (st.Next < st.Want.Count) { sFevAborted++; FevWithdraw(st, "forced-load", st.Want[st.Next]); }
                }
                // mutant: ["cut-off bodies not given back", "bool back = st.R.Far && !FevHh(st.R);", "bool back = false;"]
                bool back = st.R.Far && !FevHh(st.R);
                // mutant: ["body moved inside a save", "if (!(back && save)) FevPlace", "FevPlace"]
                bool save = sSaveBarrier || SaveInProgress();
                for (int i = 0; i < st.Ids.Count; i++)
                {
                    try
                    {
                        if (!Sims3.SimIFace.Objects.IsValid(st.Ids[i])) continue;
                        if (!(back && save)) FevPlace(lotId, st.Ids[i]);         // footprints are back (SpiRestore ran); may clear the bit, restored next
                        uint m = (uint)HiddenFlags.Model;
                        World.ObjectSetHiddenFlags(st.Ids[i], (World.ObjectGetHiddenFlags(st.Ids[i]) & ~m) | (st.Flags[i] & m));
                        if (back)
                        {
                            FevBack b = new FevBack(); b.G = st.Ids[i]; b.Lot = lotId; b.Place = save;
                            sFevBack[st.Sims[i]] = b;
                        }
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
                if (!FevCore.MayResume(r, SimClock.CurrentTicks, FevHh(r))) continue;   // withdrawn or over: ends far at due
                if (HlCamNear(LotManager.GetLot(lotId))) r.Flags |= FevFlags.Viewed;   // a save or mode load is no view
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

        // docs/1064 §4 rule 2, asked fresh each time. Live only when a household, selected or unknown-scope Sim hosts it or is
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
        static void FevClaim(ulong simId, long until, ulong ev = 0) { sFevBook.Claim(simId, until, ev); }  // ev = FevRec.Key: a shorter renewal does not cut
        static void FevRelease(ulong simId) { sFevBook.Claim(simId, 0); }
        static bool FevClaimed(ulong simId) { return sFevBook.Claimed(simId, SimClock.CurrentTicks); }
        static void FevHoldLot(ulong lot, long until, ulong ev = 0) { sFevBook.HoldLot(lot, until, ev); }  // FevHolds answers for it; until 0 = release

        static string FevStatus()                               // op farevents-status
        {
            return "records=" + sFevBook.Count + " claims=" + sFevBook.Claims + " lotholds=" + sFevBook.LotHolds
                + " ended=" + sFevEnded + " live-only=" + sFevLiveOnly + " adapters=" + sFevAdapters.Count
                + " held=" + sFevHeld + " staging=" + sFevStages.Count + " built=" + sFevStaged + " aborted=" + sFevAborted
                + " retried=" + sFevRetried + " filled=" + sFevFilled + " withdrawn=" + sFevWithdrawn + " away=" + sFevAway
                + " ended-mid=" + sFevEndedMid + " off-lot=" + sFevOffLot + " moods=" + sFevMood.Count + " not-held=" + sFevNotHeld + " back=" + sFevBack.Count + " given-back=" + sFevGivenBack + " kept=" + sFevKept + " errors=" + sFevErrors;
        }
    }
}
