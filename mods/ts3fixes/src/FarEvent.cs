using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Situations;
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
            // true = EA's object is already in the parked state Hold writes (it was saved). Asked when the core will not hold
            // the record after a load, so that Resume can still run.
            public virtual bool Parked(FevRec r) { return false; }
            // null = holdable: Hold below. true / false = EA runs the event, never held (no Hold, Resume or End call);
            // true = build its guests behind the clouded lot on a view now, then View(r); false = nothing to build now.
            public virtual bool? StageLive(FevRec r) { return null; }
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
            // every 2 s while the camera is at a started event whose lot is loaded (no page-in to react to), and right after a
            // StageLive build shows. Idempotent. A household Sim may be involved by then: never touch one.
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
            // no save hook: nothing would unhide a staged body for the write, so no far events at all
            if (!sCbSaveHooked) { FevLog("farevents: save hook missing, off MISSING"); return; }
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
                    FevMissing("duplicate " + a.GetType().Name, "duplicate adapter " + a.Kind + "/" + a.Sub + " " + a.GetType().Name + " refused, " + b.GetType().Name + " kept");
                    return;
                }
            try { a.Hooks(); sFevAdapters.Add(a); }
            catch (Exception e) { FevFail(a.GetType().Name + " hooks", e); }
        }

        static void FevFail(string what, Exception e) { FevMissing(what, what + " threw " + e.GetType().Name); }

        // Queue logForbids read the DiagLine. Once per what: a sweep that throws every 2 s must not grow the log.
        static readonly Dictionary<string, bool> sFevMissed = new Dictionary<string, bool>();
        static void FevMissing(string what, string text)
        {
            if (sFevMissed.ContainsKey(what)) return;
            sFevMissed[what] = true;
            string line = "farevents: " + text + " MISSING";
            AppliedLog().Add("tuned: " + line); DiagLine(line);
        }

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
            sFevStages.Clear(); sFevShownLots.Clear(); sFevMood.Clear(); sFevBack.Clear(); sFevStuck.Clear(); sFevAliveThrew.Clear(); sFevHideLogged = false;
            sFevNotHeld = sFevGivenBack = sFevKept = 0;
            sFevLoadPending = sFevFrameLogged = sFevLiveThrew = false;
            sFevEnded = sFevLiveOnly = sFevHeld = sFevStaged = sFevAborted = sFevErrors = 0;
            sFevOwnSkips = sFevRetried = sFevFilled = sFevWithdrawn = sFevAway = sFevEndedMid = sFevOffLot = 0;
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
            int cs = CsBegin();   // freeze limit (CloudedStep.cs)
            try
            {
                FevRemoveAlarm(ref sFevDaily);
                sFevDaily = AlarmManager.Global.AddAlarmRepeating(24f, TimeUnit.Hours, FevScanAll, 24f, TimeUnit.Hours,
                    "Ts3Fixes far events scan", AlarmType.NeverPersisted, null);
                sFevAtLoad = true;                              // nothing has ticked yet: hold before EA's stage can run
                FevScanAll();
                FevOrder("load-scan");
            }
            catch (Exception x) { FevFail("world load", x); }
            finally { sFevAtLoad = false; CsEnd(cs, CloudedStepCore.kEvent, 0, 0); }
        }

        static void FevScanAll()
        {
            int cs = CsBegin();   // freeze limit (CloudedStep.cs)
            try { FevScanAllRun(); } finally { CsEnd(cs, CloudedStepCore.kEvent, 0, 0); }
        }
        static void FevScanAllRun()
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
                    bool hh = FevHh(r);   // the camera at a shown lot: the sweep stages it
                    if (Household.ActiveHousehold != null && (hh || (CbIndex(r.Lot) < 0 && !FevNear(r.Lot)))
                        && FevCore.MayResume(r, SimClock.CurrentTicks, hh)) FevGo(r);
                }
            }
            FevArm();
        }

        static readonly Dictionary<ulong, bool> sFevAliveThrew = new Dictionary<ulong, bool>();   // by record key: logged once

        // ifThrows: true keeps the record (a parked EA event is not dropped on an adapter bug); the page hold passes false
        static bool FevAlive(FevRec r, bool ifThrows = true)
        {
            FevAdapter a = FevFor(r);
            if (a == null) return false;
            try { return a.Alive(r); }
            catch (Exception e)
            {
                if (!sFevAliveThrew.ContainsKey(r.Key)) { sFevAliveThrew[r.Key] = true; FevFail(a.GetType().Name + " alive", e); }
                return ifThrows;
            }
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
            int cs = CsBegin();   // freeze limit (CloudedStep.cs)
            try
            {
                sFevDue = AlarmHandle.kInvalidHandle;
                foreach (FevRec r in sFevBook.Due(SimClock.CurrentTicks)) FevEnd(r);
                FevArm();
            }
            finally { CsEnd(cs, CloudedStepCore.kEvent, 0, 0); }
        }

        // The end of a held event. An unviewed one is never handed to EA: when End refuses it is dropped as ended.
        // mutant: ["unviewed event run live by EA", "else if (!hh)", "else if (false)"]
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
            else if (!hh) { r.Phase = FevPhase.Ended; FevLog("farevents: end refused for an unviewed event lot=0x" + r.Lot.ToString("X16") + " MISSING"); }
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

        // Events have priority over features that add Sims where the player looks (LgVenue, EcScan, ScnTry, YrdTry, FwkLotOk):
        // they skip this lot while it is staged, held or running. Sims already on it stay.
        static int sFevOwnSkips;
        static bool FevOwnsLot(ulong lot)
        {
            if (sFevBook.Count == 0 && sFevBook.LotHolds == 0 && sFevStages.Count == 0) return false;
            if (!sFevStages.ContainsKey(lot) && !FevHolds(lot) && !sFevBook.Running(lot, SimClock.CurrentTicks)) return false;
            sFevOwnSkips++;
            return true;
        }
        static void FevDrop(ulong key) { sFevBook.Drop(key); FevArm(); }
        // asked by re-cloud (SpiRecloudRefusal) and eventcrowd (EcScan)
        static bool FevHolds(ulong lot)
        {
            return (sFevBook.Count != 0 || sFevBook.LotHolds != 0) && sFevBook.Holds(lot, SimClock.CurrentTicks, FevLead());
        }

        static long FevLead() { return SimClock.ConvertToTicks(1f, TimeUnit.Hours); }

        // ---- hold / resume ----

        // Park EA's stage: no household, selected or unknown-scope Sim in it, and the lot clouded, or (right after a load) a
        // started event on a loaded lot: camera away = held unseen, camera there = held and built in slices.
        // mutant: ["a shown lot is parked", "|| (shown && !load))", ")"]
        // mutant: ["a household event is parked", "FevHh(r) || (shown", "(shown"]
        static void FevPark(FevRec r)
        {
            FevAdapter a = FevFor(r);
            long now = SimClock.CurrentTicks;
            if (a == null || r.Phase != FevPhase.Planned || !FevOn(r.Kind) || FevLiveOf(a, r) != null) return;
            // no active household yet: nothing is decided, the first live frame with one counts as the load
            if (Household.ActiveHousehold == null) { sFevLoadPending |= sFevAtLoad; return; }
            if (now >= r.End) { FevUnpark(a, r); return; }
            bool shown = CbIndex(r.Lot) < 0;
            Lot lot = shown && sFevAtLoad && now >= r.Start ? LotManager.GetLot(r.Lot) : null;
            bool load = lot != null, near = load && HlCamNear(lot), held = false;
            // without ts3native nothing steps a stage or unholds: EA's event is never parked
            // mutant: ["parked without the native", "if (!CbLive()) { FevUnpark(a, r); return; }", ""]
            if (!CbLive()) { FevUnpark(a, r); return; }
            if (FevHh(r) || (shown && !load)) { FevUnpark(a, r); return; }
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
            r.Flags &= ~FevFlags.Own;
            r.Far = load && !near;                                  // loaded lot: never handed to EA live
            sFevHeld++;
            FevClaimAll(r, r.End);
            if (near) FevStart(r, true);
        }

        // EA saved the parked state but the core will not hold this record: run it on (over: End at due).
        static void FevUnpark(FevAdapter a, FevRec r)
        {
            bool parked = false;
            try { parked = a.Parked(r); }
            catch (Exception e) { FevFail(a.GetType().Name + " parked", e); }
            if (!parked) return;
            r.Phase = FevPhase.Held;
            if (SimClock.CurrentTicks < r.End) FevGo(r); else FevArm();
        }

        // A throwing StageLive = EA runs it, nothing built. Logged once: the sweep asks every 2 s.
        static bool sFevLiveThrew;
        static bool? FevLiveOf(FevAdapter a, FevRec r)
        {
            try { return a.StageLive(r); }
            catch (Exception e) { sFevErrors++; if (!sFevLiveThrew) { sFevLiveThrew = true; FevFail(a.GetType().Name + " live", e); } return false; }
        }

        static bool FevNear(ulong lotId) { Lot l = LotManager.GetLot(lotId); return l != null && HlCamNear(l); }

        // StageLive builds: the camera's own page-in ring (wider than 250 m with raised lot detail), else the lot shows first
        static bool FevSeen(ulong lotId)
        {
            Lot l = LotManager.GetLot(lotId);
            if (l == null) return false;
            float ring = CldCamNearM();
            return CldDist(CameraController.GetTarget(), l) < ring || CldDist(CameraController.GetPosition(), l) < ring;
        }

        // A guest of a StageLive build, on its way or walked in, is not refused: it gets footprints (SpiFootprints). A built
        // one still is: its autonomy would page the lot in and end the staging.
        static bool FevArriving(Sim a, Lot lot)
        {
            FevStage st;
            if (a == null || a.SimDescription == null || lot == null || !sFevStages.TryGetValue(lot.LotId, out st) || !st.Live || st.Done) return false;
            ulong id = a.SimDescription.SimDescriptionId;
            return !st.Sims.Contains(id) && (id == st.R.Host || (st.R.Guests != null && Array.IndexOf(st.R.Guests, id) >= 0));
        }

        // CaArrive / CaStep, an NPC on a parked staging lot: footprints back so it walks at once, its model hidden until the
        // reveal. false = not such a lot, the caller pages it in as always.
        // mutant: ["a walker is not hidden", "st.Walk[g] = was; FevSetHidden(g);", ""]
        // mutant: ["a game hidden walker is taken over", "if ((was & (uint)HiddenFlags.Model) != 0) return true;", ""]
        static bool FevWalkIn(Sim s, Lot lot)
        {
            FevStage st;
            if (s == null || lot == null || !FevStaging(lot.LotId) || !SpiLoading(lot.LotId) || !sFevStages.TryGetValue(lot.LotId, out st)) return false;
            SpiFootprints(lot.LotId);
            try
            {
                ObjectGuid g = s.ObjectId;
                if (st.Ids.Contains(g) || st.Walk.ContainsKey(g)) return true;
                foreach (FevBack b in sFevBack.Values) if (b.G == g) return true;
                uint was;
                if (!sFevStuck.TryGetValue(g, out was))
                {
                    was = World.ObjectGetHiddenFlags(g);
                    if ((was & (uint)HiddenFlags.Model) != 0) return true;   // the game hid it: restoring would fight that
                }
                st.Walk[g] = was; FevSetHidden(g);
            }
            catch (Exception e) { sFevErrors++; FevFail("walk in", e); }
            return true;
        }

        // An adapter's Table() never throws into the core: no table = guests stay the whole time (StateAt).
        // mutant: ["a throwing table aborts the caller", "try { return a.Table(r); }", "return a.Table(r); try { }"]
        static FevTable FevTableOf(FevAdapter a, FevRec r)
        {
            try { return a.Table(r); }
            catch (Exception e) { sFevErrors++; FevFail(a.GetType().Name + " table", e); return null; }
        }

        static void FevGo(FevRec r)                             // EA runs on from its parked stage
        {
            FevAdapter a = FevFor(r);
            r.Phase = FevPhase.Live;
            try { if (!a.Resume(r, FevCore.StateAt(r, FevTableOf(a, r), SimClock.CurrentTicks))) FevMissing(a.GetType().Name + " resume refused", a.GetType().Name + " resume refused"); }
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
            public bool Done, Away, Shown;          // Shown = the lot is visible: no page-in ends this stage, we do
            public bool Live;                       // EA runs the event: deadline, no withdraw, show on any doubt
            public bool Hh;                         // live, household involved: the lot shows, the build goes on hidden
            public bool Left;                       // nobody looked for a while: a body may have walked off since
            public List<EventCrowdCore.Cand> Fill;  // the eventcrowd picker's list, read at the first failed place
            public int FillAt;
            public readonly List<ObjectGuid> Ids = new List<ObjectGuid>();
            public readonly List<uint> Flags = new List<uint>();
            public readonly List<ulong> Sims = new List<ulong>();   // Ids, Flags, Sims: only bodies this build created
            // NPCs that walked onto the parked lot: hidden until the reveal, never placed or given back. Flags before.
            public readonly Dictionary<ObjectGuid, uint> Walk = new Dictionary<ObjectGuid, uint>();
            // mutant: ["a guest built onto the lot stays hidden","{ was = w; Walk.Remove(g); }","{ }"]
            public void Own(ObjectGuid g, uint was, ulong sim)
            {
                uint w;                                 // EcMake put it on the lot: tracked as a walker, hidden, before we own it
                if (Walk.TryGetValue(g, out w)) { was = w; Walk.Remove(g); }
                Ids.Add(g); Flags.Add(was); Sims.Add(sim);
            }
        }

        // Bodies of a build that is not shown (withdrawn, ended): hidden until far-Sim has taken them. Until = sim-time
        // limit of a started take, 0 = none started.
        class FevBack { public ObjectGuid G; public uint Flags; public int Tries; public long NextUs, Until; }
        static readonly Dictionary<ulong, FevBack> sFevBack = new Dictionary<ulong, FevBack>();   // by Sim
        static int sFevNotHeld, sFevGivenBack, sFevKept;
        static bool sFevAtLoad, sFevLoadPending, sFevFrameLogged;
        const long kFevBackUs = 5000000;

        static readonly Dictionary<ulong, FevStage> sFevStages = new Dictionary<ulong, FevStage>();   // by lot
        static readonly List<ulong> sFevShownLots = new List<ulong>();
        static int sFevHeld, sFevEarly, sFevStaged, sFevAborted, sFevErrors, sFevRetried, sFevFilled, sFevWithdrawn, sFevAway, sFevEndedMid, sFevOffLot;
        static long sFevSweepUs;
        const long kFevSweepUs = 2000000;

        // SpiFreeze: the lot is hidden now. true = staging, SpiPark keeps it so until FevStaging says otherwise.
        // A live-only (household) event is not staged: EA builds its own guests once the lot shows. A StageLive event is
        // staged only with the camera there: its EA routes are refused while the lot is parked.
        static bool FevOnView(ulong lot)
        {
            if (sFevBook.Count == 0 || sFevStages.ContainsKey(lot)) return false;
            try
            {
                long now = SimClock.CurrentTicks;
                FevRec r = sFevBook.Stageable(lot, now, delegate(FevRec x)
                {
                    FevAdapter a = FevFor(x);
                    if (a == null || !FevOn(x.Kind) || FevHh(x) || !FevCore.Stages(x.Phase, FevLiveOf(a, x))) return false;
                    return x.Phase == FevPhase.Held || (FevSeen(lot) && !FevComing(x));
                });
                return r != null && FevStart(r, false);         // one event a lot; the others resume when it shows
            }
            catch (Exception e) { FevFail("view", e); }
            return false;
        }

        // One stage a lot: a second event stays Held and FevHeldSweep / FevFinishShown take it when the first stage ends.
        // mutant: ["second event takes the lot's stage", "if (sFevStages.ContainsKey(r.Lot)) return false;", ""]
        // mutant: ["waiting bodies not counted", "sFevBook.Room(now, waiting)", "sFevBook.Room(now)"]
        // false = no stage (the lot already has one, or a StageLive event has nobody to build). A Planned record is StageLive.
        static bool FevStart(FevRec r, bool shown)
        {
            if (sFevStages.ContainsKey(r.Lot)) return false;
            long now = SimClock.CurrentTicks;
            FevStage st = new FevStage();
            st.R = r;
            st.Live = r.Phase == FevPhase.Planned;
            st.Shown = shown;
            st.Hh = st.Live && FevComing(r);
            SimDescription h = r.Host == 0 ? null : SimDescription.Find(r.Host);
            if (h != null && h.Partner != null && r.Guests != null && Array.IndexOf(r.Guests, h.Partner.SimDescriptionId) >= 0)
                st.Partner = h.Partner.SimDescriptionId;
            r.Far = false;                                      // a new view tries a withdrawn event again
            r.Flags &= ~FevFlags.Withdrawn;
            if (shown) r.Flags |= FevFlags.Viewed;
            int waiting = 0;                                    // this record's own are taken over, not added
            foreach (ulong id in sFevBack.Keys)
                if (id != r.Host && (r.Guests == null || Array.IndexOf(r.Guests, id) < 0)) waiting++;
            st.Want = FevCore.StageList(r, FevCore.StateAt(r, FevTableOf(FevFor(r), r), now), sFevBook.Room(now, waiting), st.Partner);
            if (st.Live && st.Want.Count == 0) return false;    // nothing to wait for: the lot is not parked
            r.Flags = st.Live ? r.Flags | FevFlags.Own : r.Flags & ~FevFlags.Own;
            st.LastUs = CbNowUs();
            r.Phase = FevPhase.Staging;
            r.Built = st.Want.Count;                            // reserved until withdrawn, looked away or not
            sFevStages[r.Lot] = st;
            FevClaimAll(r, r.End);
            if (!st.Live && ((r.Host != 0 && !st.Want.Contains(r.Host)) || (st.Partner != 0 && !st.Want.Contains(st.Partner))))
                FevWithdraw(st, "no-room", r.Host);             // D6: no room for a lead
            return true;
        }

        static void FevClaimAll(FevRec r, long until)
        {
            long from = r.Phase == FevPhase.Staging ? 0 : r.Start;   // a future event's claim yields to a running one
            if (r.Host != 0) sFevBook.Claim(r.Host, until, r.Key, from);
            if (r.Guests != null) foreach (ulong id in r.Guests) sFevBook.Claim(id, until, r.Key, from);
        }

        // Not shown this view: the far record stays (EA's stage stays parked), its Sims are free again. It ends far at due.
        static void FevWithdraw(FevStage st, string why, ulong sim)
        {
            st.Done = true;
            st.R.Far = true;
            st.R.Phase = FevPhase.Held;
            st.R.Built = 0;
            st.R.Flags |= FevFlags.Withdrawn;                   // a shown lot: not again until the camera has left
            FevClaimAll(st.R, 0);
            sFevWithdrawn++;
            FevLog("farevents: WITHDRAWN lot=0x" + st.R.Lot.ToString("X16") + " kind=" + st.R.Kind + " why=" + why + " sim=" + sim);
            FevArm();
        }

        // A StageLive build stops: the lot shows with what is there, the guests reached stay counted and claimed. EA runs
        // the event either way, so nothing is withdrawn or ended.
        static void FevShowNow(FevStage st, string why)
        {
            st.Done = true;
            st.R.Built = st.Next;
            if (st.Want != null) for (int i = st.Next; i < st.Want.Count; i++) FevRelease(st.Want[i], st.R.Key);   // never built: free
            sFevEarly++;
            FevLog("farevents: shown early lot=0x" + st.R.Lot.ToString("X16") + " kind=" + st.R.Kind + " why=" + why + " built=" + st.Next + "/" + st.Want.Count);
        }

        // A household or selected Sim on the lot (FevHh) or with its current interaction there.
        static bool FevComing(FevRec r)
        {
            if (FevHh(r) || SpiWaitState(r.Lot) > 0) return true;   // a household Sim waits at the lot (Go Here has no lot target)
            try
            {
                foreach (Sim s in Household.ActiveHousehold.Sims) if (FevHeads(s, r.Lot)) return true;
                return FevHeads(PlumbBob.SelectedActor, r.Lot);
            }
            catch (Exception) { return true; }                  // unknown counts as household
        }

        // Keeps a lot out of the ring's and the fill's page sets (never out of a must-load, save or Edit Town page-in).
        static bool FevPageHold(ulong lot)
        {
            if (sFevBook.Count == 0 || sFevStages.ContainsKey(lot)) return false;
            try
            {
                long now = SimClock.CurrentTicks;
                return sFevBook.HasDue(lot, now) && FevPageHoldDue(lot, now);
            }
            catch (Exception e) { FevFail("page hold", e); }
            return false;                                       // unreadable: the lot pages in as before
        }

        // Apart from FevPageHold: the closure over lot is allocated at method entry, and that one runs per clouded row per tick.
        static bool FevPageHoldDue(ulong lot, long now)
        {
            return sFevBook.Stageable(lot, now, delegate(FevRec x)
            {
                FevAdapter a = FevFor(x);
                if (a == null || !FevOn(x.Kind) || x.Phase != FevPhase.Planned) return false;
                bool? live = FevLiveOf(a, x);
                return live == true && FevCore.HoldsPageIn(x.Phase, live, FevAlive(x, false), FevHh(x), FevSeen(lot), FevComing(x));
            }) != null;
        }

        static bool FevHeads(Sim s, ulong lot)
        {
            if (s == null) return false;
            SimRoutingComponent rc = s.SimRoutingComponent;     // Go Here on terrain: only the route's end names the lot
            if (rc != null && rc.IsRouting)
            {
                Route route = rc.GetCurrentRoute();
                uint n = route == null ? 0 : route.GetNumSegments();
                Vector3 end; Lot to = LotManager.GetLot(lot);
                if (n != 0 && to != null && route.GetSegmentEndPoint(n - 1, out end) && CldDist(end, to) <= 0f) return true;
            }
            if (s.InteractionQueue == null) return false;
            Sims3.Gameplay.Interactions.InteractionInstance i = s.InteractionQueue.GetCurrentInteraction() as Sims3.Gameplay.Interactions.InteractionInstance;
            if (i == null || i.Target == null) return false;
            Lot l = (object)i.Target as Lot;
            if (l == null) l = i.Target.LotCurrent;
            return l != null && l.LotId == lot;
        }

        // A household Sim waiting at the lot releases it: it shows now and the stage builds on behind it (player actions never wait).
        // mutant: ["a household Sim waits for a held stage", "SpiWaitState(lot) == 0 && ", ""]
        static bool FevStaging(ulong lot) { FevStage st; return SpiWaitState(lot) == 0 && sFevStages.TryGetValue(lot, out st) && !st.Done && !st.Hh; }

        // CbStep, every frame: nothing while paused, saving, travelling or outside live mode.
        static void FevStageStep()
        {
            if (!sFevFrameLogged) { sFevFrameLogged = true; FevOrder("first-frame"); }
            if (sFevBook.Count == 0 && sFevStages.Count == 0 && sFevShownLots.Count == 0 && sFevBack.Count == 0 && sFevStuck.Count == 0) return;
            if (sSaveBarrier || SaveInProgress() || GameStates.IsTravelling) return;
            try
            {
                // a flag, not sim state: also while paused or in another mode, so nothing shows after a save
                foreach (FevStage h in sFevStages.Values) FevRehide(h);
                foreach (FevBack b in sFevBack.Values) FevSetHidden(b.G);
                FevRetryUnhide();
                if (SpiPaused() || !GameStates.IsLiveState) return;
                if (sFevLoadPending && Household.ActiveHousehold != null)
                {
                    sFevLoadPending = false;
                    sFevAtLoad = true;
                    try { foreach (FevRec r in sFevBook.All()) FevPark(r); FevOrder("late-load"); }
                    finally { sFevAtLoad = false; }
                }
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
                        // staged lot too: a household Sim known only to the adapter (HhInvolved) must not wait for that stage
                        // mutant: ["a second event waits behind the stage", "else if (r.Phase == FevPhase.Held) FevHeldSweep(r);", "else if (r.Phase == FevPhase.Held && !sFevStages.ContainsKey(r.Lot)) FevHeldSweep(r);"]
                        else if (r.Phase == FevPhase.Held) FevHeldSweep(r);
                        if (r.Phase == FevPhase.Live && (r.Flags & FevFlags.Own) != 0) FevOwnSweep(r);
                        FevView(r);
                    }
                }
                if (sFevStages.Count == 0) return;
                foreach (KeyValuePair<ulong, FevStage> p in new List<KeyValuePair<ulong, FevStage>>(sFevStages))
                {
                    FevStage st = p.Value;
                    if (st.Done) { if (st.Shown) FevReveal(p.Key); continue; }
                    long step = Math.Min(now - st.LastUs, 100000);      // a pause or a save does not use up the ceiling
                    st.LastUs = now;
                    try
                    {
                        if (st.Live)
                        {
                            // over, switched off or nobody looks: shown, everything free again
                            // mutant: ["an unwatched live build stays clouded", "|| !FevSeen(p.Key))", ")"]
                            // mutant: ["a switched off build keeps its claims", "if (FevAlive(st.R)) sFevBook.Unstage(st.R); else", "if (!FevAlive(st.R))"]
                            if (!FevAlive(st.R) || !FevOn(st.R.Kind) || SimClock.CurrentTicks >= st.R.End || !FevSeen(p.Key))
                            {
                                FevShowNow(st, "gone");
                                if (FevAlive(st.R)) sFevBook.Unstage(st.R); else sFevBook.Drop(st.R.Key);   // a dead one is not staged again
                                continue;
                            }
                            // mutant: ["a household Sim waits for a live build", "if (!st.Hh && FevComing(st.R)) st.Hh = true;", ""]
                            if (!st.Hh && FevComing(st.R)) st.Hh = true;
                        }
                        else
                        {
                            if (SimClock.CurrentTicks >= st.R.End) { FevEndMidBuild(st); continue; }
                            if (FevHh(st.R)) { st.Done = true; continue; }      // a household Sim got involved: EA's event, live
                            // already shown (a household order released it, then cancelled): the hidden bodies are given back now
                            // mutant: ["hidden bodies stay on a shown lot", "if (st.Shown) FevWithdraw(st, \"away\", 0); else ", ""]
                            if (!HlCamNear(LotManager.GetLot(p.Key))) { if (st.Shown) FevWithdraw(st, "away", 0); else FevLookAway(st); continue; }
                            if (st.Away) { st.Away = false; st.Next = st.Tries = 0; FevClaimAll(st.R, st.R.End); }
                        }
                        st.SpentUs += step;
                        if (st.Next >= st.Want.Count) { st.Done = true; continue; }
                        if (FevCore.Over(st.SpentUs, st.Live))
                        {
                            if (st.Live) FevShowNow(st, "deadline"); else FevWithdraw(st, "ceiling", st.Want[st.Next]);
                            continue;
                        }
                        FevBuild(p.Key, st);
                        return;                                             // one Sim a frame
                    }
                    // mutant: ["an error keeps the lot clouded", "if (st.Live) FevShowNow(st, \"error\");", ";"]
                    catch (Exception e) { sFevErrors++; FevFail("stage step", e); if (st.Live) FevShowNow(st, "error"); }
                }
            }
            catch (Exception e) { sFevErrors++; FevFail("stage step", e); }
        }

        // A reset, a fade-in or AddToWorld clears our hidden bit: set it again every frame.
        // mutant: ["hidden bit not set again", "World.ObjectSetHiddenFlags(g, now | (uint)HiddenFlags.Model);", ";"]
        // mutant: ["a household companion stays hidden on the shown lot", "keep = !HhLinkedNpc(s, s.CurrentInteraction);", "keep = true;"]
        // mutant: ["a household walker stays hidden","LotId == st.R.Lot && !IsPlayerSim(s);","LotId == st.R.Lot;"]
        static void FevRehide(FevStage st)
        {
            foreach (ObjectGuid g in st.Ids) FevSetHidden(g);
            if (st.Walk.Count == 0) return;
            // a held stage that looks away has no time limit: a walker that left (or is household now) shows again
            foreach (KeyValuePair<ObjectGuid, uint> p in new List<KeyValuePair<ObjectGuid, uint>>(st.Walk))
            {
                bool keep = false;
                try
                {
                    Sim s = GameObject.GetObject<Sim>(p.Key);
                    // hh-allow: a household Sim's model is never held hidden; the next line extends this to its linked NPC companion (docs/1024)
                    keep = s != null && !s.HasBeenDestroyed && s.LotCurrent != null && s.LotCurrent.LotId == st.R.Lot && !IsPlayerSim(s);
                    if (keep && st.Hh) keep = !HhLinkedNpc(s, s.CurrentInteraction);   // the companion of the household Sim there
                }
                catch (Exception) { }                   // unknown counts as household
                if (keep) FevSetHidden(p.Key); else { st.Walk.Remove(p.Key); FevUnhide(p.Key, p.Value); }
            }
        }

        // Never throws: the body stays tracked by its stage or give-back entry and FevRehide tries again next frame.
        static void FevSetHidden(ObjectGuid g)
        {
            sFevStuck.Remove(g);                                // wanted hidden again
            try
            {
                if (!Sims3.SimIFace.Objects.IsValid(g)) return;
                uint now = World.ObjectGetHiddenFlags(g);
                if ((now & (uint)HiddenFlags.Model) == 0) World.ObjectSetHiddenFlags(g, now | (uint)HiddenFlags.Model);
            }
            catch (Exception e) { sFevErrors++; if (!sFevHideLogged) { sFevHideLogged = true; FevFail("hide", e); } }
        }

        // Bodies whose unhide threw: still ours until it works (every frame, and before a save). Memory only.
        static readonly Dictionary<ObjectGuid, uint> sFevStuck = new Dictionary<ObjectGuid, uint>();   // flags before
        static bool sFevHideLogged;

        static void FevRetryUnhide()
        {
            if (sFevStuck.Count == 0) return;
            foreach (KeyValuePair<ObjectGuid, uint> p in new List<KeyValuePair<ObjectGuid, uint>>(sFevStuck)) FevUnhide(p.Key, p.Value);
        }

        // Never throws: a failed unhide moves the body to sFevStuck, and one bad body does not keep the next hidden.
        // mutant: ["one failed unhide stops the rest", "catch (Exception e) { sFevErrors++; if (!sFevStuck.ContainsKey(g))", "finally { if (false)"]
        // mutant: ["a failed unhide is forgotten", "sFevStuck[g] = was;", ";"]
        static void FevUnhide(ObjectGuid g, uint was)
        {
            try
            {
                if (Sims3.SimIFace.Objects.IsValid(g))
                {
                    uint m = (uint)HiddenFlags.Model;
                    World.ObjectSetHiddenFlags(g, (World.ObjectGetHiddenFlags(g) & ~m) | (was & m));
                }
                sFevStuck.Remove(g);
            }
            catch (Exception e) { sFevErrors++; if (!sFevStuck.ContainsKey(g)) FevFail("unhide", e); sFevStuck[g] = was; }
        }

        // SbRunOnce, before EA writes: a save never holds our hidden bit (it would stay after a load). Hidden again after.
        // mutant: ["a save keeps a walker hidden","                    foreach (KeyValuePair<ObjectGuid, uint> p in st.Walk) FevUnhide(p.Key, p.Value);","                    ;"]
        static void FevBeforeSave()
        {
            try
            {
                foreach (FevStage st in sFevStages.Values)
                {
                    for (int i = 0; i < st.Ids.Count; i++) FevUnhide(st.Ids[i], st.Flags[i]);
                    foreach (KeyValuePair<ObjectGuid, uint> p in st.Walk) FevUnhide(p.Key, p.Value);
                }
                foreach (FevBack b in sFevBack.Values) FevUnhide(b.G, b.Flags);
                FevRetryUnhide();
            }
            catch (Exception e) { sFevErrors++; FevFail("before save", e); }
        }

        static void FevHeldSweep(FevRec r)
        {
            if (Household.ActiveHousehold == null) return;
            if (!FevAlive(r)) { sFevBook.Drop(r.Key); return; }
            if (FevHh(r)) { FevGo(r); return; }                  // a household Sim got involved: never frozen
            if (CbIndex(r.Lot) >= 0 || !FevNear(r.Lot)) { r.Flags &= ~FevFlags.Withdrawn; return; }
            if (FevViewable(r)) FevStart(r, true);
        }

        // A shown StageLive event: claims and places go when EA ended it, the lot was clouded again or the switch is off.
        // mutant: ["a clouded lot keeps the claims", "|| CbIndex(r.Lot) >= 0) sFevBook.Unstage(r);", ") sFevBook.Unstage(r);"]
        static void FevOwnSweep(FevRec r)
        {
            if (!FevAlive(r)) sFevBook.Drop(r.Key);
            else if (!FevOn(r.Kind) || CbIndex(r.Lot) >= 0) sFevBook.Unstage(r);
        }

        static bool FevViewable(FevRec r)
        {
            long now = SimClock.CurrentTicks;
            return now >= r.Start && now < r.End && FevOn(r.Kind) && (r.Flags & FevFlags.Withdrawn) == 0;
        }

        static void FevOrder(string what)                       // the smoke reads the order of these lines at a load
        {
            if (ShortcutOn("farevents")) FevLog("farevents: order " + what + " t=" + SimClock.CurrentTicks + " household="
                + (Household.ActiveHousehold != null) + " records=" + sFevBook.Count + " held=" + sFevHeld);
        }

        static void FevView(FevRec r)
        {
            long now = SimClock.CurrentTicks;
            if ((r.Phase != FevPhase.Planned && r.Phase != FevPhase.Live) || now < r.Start || now >= r.End || !FevOn(r.Kind)
                || CbIndex(r.Lot) >= 0 || sFevStages.ContainsKey(r.Lot)) return;
            Lot lot = LotManager.GetLot(r.Lot);
            FevAdapter a = FevFor(r);
            if (a == null || lot == null || !HlCamNear(lot)) return;
            // household on the lot: a live event still gets its guests (FevStage.Hh), nothing else is done for it
            bool hh = FevHh(r), live = r.Phase == FevPhase.Planned && FevLiveOf(a, r) == true;
            if (hh && !(live && Household.ActiveHousehold != null)) return;
            r.Flags |= FevFlags.Viewed;
            // shown without a page-in we could stage under: build on the shown lot first
            if (live && FevStart(r, true)) return;
            if (hh) return;
            try { a.View(r); }
            catch (Exception e) { FevFail(a.GetType().Name + " view", e); }
        }

        // Also called by CbStep right after the checks, so Resume runs in the frame of the reveal, not one later.
        static void FevShownStep()
        {
            if (sFevShownLots.Count == 0 || SpiPaused() || sSaveBarrier || SaveInProgress() || !GameStates.IsLiveState || GameStates.IsTravelling) return;
            List<ulong> shown = new List<ulong>(sFevShownLots);
            sFevShownLots.Clear();
            // mutant: ["one lot's failure stops the others", "try { FevFinishShown(id); }", "FevFinishShown(id); try { }"]
            // mutant: ["a failed record stays staging", "if (r.Phase == FevPhase.Staging && !sFevStages.ContainsKey(id))", "if (false)"]
            foreach (ulong id in shown)
            {
                try { FevFinishShown(id); }
                catch (Exception e)
                {
                    sFevErrors++; FevFail("shown step", e);
                    // the list is cleared: a record left Staging with no stage would never be looked at again
                    foreach (FevRec r in sFevBook.At(id))
                        if (r.Phase == FevPhase.Staging && !sFevStages.ContainsKey(id))
                        {
                            if ((r.Flags & FevFlags.Own) != 0) sFevBook.Unstage(r);
                            else { r.Phase = FevPhase.Held; r.Built = 0; }
                        }
                }
            }
        }

        // Guests are made at the lot centre (no footprints while staging); EA's safe spot once the lot is whole. That call
        // sends a Sim home when it finds none: back to the centre, counted.
        // stay = the camera was away from a shown lot: a Sim that walked off is left where it is, never pulled back.
        // mutant: ["guest left off the lot", "if (s.LotCurrent != lot) { s.SetPosition(lot.GetCenterPosition()); sFevOffLot++;", "if (false) {"]
        // mutant: ["a Sim that left is pulled back", "if (stay && s.LotCurrent != lot) return;", ""]
        static void FevPlace(ulong lotId, ObjectGuid g, bool stay)
        {
            Lot lot = LotManager.GetLot(lotId);
            Sim s = GameObject.GetObject<Sim>(g);
            if (lot == null || s == null || s.HasBeenDestroyed || IsPlayerSim(s)) return;
            if (stay && s.LotCurrent != lot) return;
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
            st.Away = st.Left = true;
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
        // mutant: ["built body shown at once", "FevSetHidden(g);                                     // owned even if the write fails", ""]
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
                        if (sFevBack.TryGetValue(id, out b) && b.G == s.ObjectId) { st.Own(b.G, b.Flags, id); sFevBack.Remove(id); FevSetHidden(b.G); }
                        st.Next++; st.Tries = 0; return;
                    }
                    // EA's live event: a guest with a body elsewhere is on its way or EA's to bring, not a failed place
                    // mutant: ["a coming guest counted as failed", "if (st.Live && s != null) { st.Next++; st.Tries = 0; return; }", ""]
                    if (st.Live && s != null) { st.Next++; st.Tries = 0; return; }
                    why = "elsewhere";
                    if (s == null && (why = FevNoBody(d, st.R)) == null)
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
                            st.Next++; st.Tries = 0;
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

        // EcMay's tests on a description EA would still build. null = may be built.
        static string FevNoBody(SimDescription d, FevRec r)
        {
            if (d.IsDead) return "dead";
            if (ParentsLeavingTownSituation.IsSimOnFreeVacation(d.SimDescriptionId)) return "vacation";
            if (d.IsAwayForPassport || d.IsTravelingForPassport) return "passport";
            if (d.IsEnrolledInBoardingSchool()) return "boarding-school";
            if (sFevBook.ClaimedByOther(d.SimDescriptionId, SimClock.CurrentTicks, r.Key)) return "claimed";
            return null;
        }

        static uint FevHide(ObjectGuid g)                        // returns the flags before
        {
            uint was = World.ObjectGetHiddenFlags(g);
            FevSetHidden(g);                                     // owned even if the write fails
            return was;
        }

        // Live, unpaused frames only (FevStageStep), at most one far take a frame. After kBackTries refusals, with far takes
        // off, or a take that did not finish, the Sim is unhidden and stays an ordinary Sim.
        // mutant: ["household body given back", "bool mine = s != null && !s.HasBeenDestroyed && !IsPlayerSim(s);", "bool mine = s != null && !s.HasBeenDestroyed;"]
        // mutant: ["failed give back left hidden", "FevUnhide(b.G, b.Flags); sFevBack.Remove(p.Key); FevFail", "sFevBack.Remove(p.Key); FevFail"]
        static void FevBackStep()
        {
            if (sFevBack.Count == 0) return;
            long now = CbNowUs();
            foreach (KeyValuePair<ulong, FevBack> p in new List<KeyValuePair<ulong, FevBack>>(sFevBack))
            {
                FevBack b = p.Value;
                try
                {
                    Sim s = Sims3.SimIFace.Objects.IsValid(b.G) ? GameObject.GetObject<Sim>(b.G) : null;
                    bool mine = s != null && !s.HasBeenDestroyed && !IsPlayerSim(s);
                    bool wanted = false;
                    foreach (FevStage st in sFevStages.Values) wanted |= !st.Done && st.Want.Contains(p.Key);
                    int back = FevCore.OnBack(mine, mine && FevClaimed(p.Key), wanted);
                    if (back == FevCore.kBackDrop) { FevUnhide(b.G, b.Flags); sFevBack.Remove(p.Key); continue; }
                    if (back == FevCore.kBackWait) continue;
                    if (b.Until != 0)
                    {
                        if (SimClock.CurrentTicks >= b.Until) FevKeep(p.Key, b, "take not finished");
                        continue;
                    }
                    if (now < b.NextUs) continue;
                    b.NextUs = now + kFevBackUs;
                    int refuse;
                    FarTake t = FxTakeForUnload(s, 0, 0, out refuse);    // lot 0: no lot waits for it
                    if (t == FarTake.Refused && ++b.Tries < FevCore.kBackTries) return;
                    if (t == FarTake.Pending || t == FarTake.Taken) { sFevGivenBack++; b.Until = SimClock.CurrentTicks + SimClock.ConvertToTicks(10f, TimeUnit.Minutes); }
                    else FevKeep(p.Key, b, "take=" + t + " why=" + refuse);
                    return;
                }
                catch (Exception e) { sFevErrors++; FevUnhide(b.G, b.Flags); sFevBack.Remove(p.Key); FevFail("give back", e); }
            }
        }

        static void FevKeep(ulong sim, FevBack b, string why)
        {
            FevUnhide(b.G, b.Flags);
            sFevBack.Remove(sim);
            Sim s = GameObject.GetObject<Sim>(b.G);
            if (s != null && !s.HasBeenDestroyed && !IsPlayerSim(s)) s.AttemptToPutInSafeLocation(false);   // where it is now
            sFevKept++;
            FevLog("farevents: guest kept as an ordinary Sim sim=" + sim + " " + why);
        }

        // Retry; then a lead withdraws the event, anyone else gives the place to a Sim of the eventcrowd picker.
        static void FevPlaceFailed(FevStage st, ulong id, string why)
        {
            bool lead = id == st.R.Host || id == st.Partner;
            int act = FevCore.OnFail(++st.Tries, lead);
            if (act == FevCore.kRetry) { sFevRetried++; return; }
            // EA's guest list: no filler, no withdraw; the others are built and the lot shows
            // mutant: ["a live event gets a filler", "if (st.Live) { st.Next++; st.Tries = 0;", "if (false) { st.Next++; st.Tries = 0;"]
            if (st.Live) { st.Next++; st.Tries = 0; FevRelease(id, st.R.Key); FevLog("farevents: guest not built lot=0x" + st.R.Lot.ToString("X16") + " sim=" + id + " why=" + why); return; }
            ulong other = act == FevCore.kFill ? FevPick(st) : 0;
            if (other == 0) { FevWithdraw(st, (lead ? "lead-" : "no-filler-") + why, id); return; }
            st.Want[st.Next] = other;
            st.Tries = 0;
            int i = st.R.Guests == null ? -1 : Array.IndexOf(st.R.Guests, id);
            if (i >= 0) st.R.Guests[i] = other;
            sFevBook.Claim(id, 0, st.R.Key);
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

        // SpiActivate, the lot becomes visible; FevStageStep calls it too, for a stage on a shown lot. With places still open
        // this is a forced load (save, travel, edge wait, mode change): nothing waits, the build goes on in slices with our
        // bodies hidden, and they show together when complete. A save gets them unhidden for its write (FevRehide after).
        // A stage that is not shown (withdrawn, ended) hands its bodies to FevBackStep, still hidden.
        // mutant: ["placement throw leaves the body hidden", "finally { FevUnhide(st.Ids[i], st.Flags[i]); }", "FevUnhide(st.Ids[i], st.Flags[i]);"]
        // mutant: ["half-built crowd shown", "if (st.Next < st.Want.Count && (st.Live || !FevHh(st.R)))", "if (false)"]
        // mutant: ["the reveal keeps a walker hidden","sFevStages.Remove(lotId);\n                foreach","sFevStages.Remove(lotId);\n                if (false) foreach"]
        static void FevReveal(ulong lotId)
        {
            FevStage st;
            if (sFevStages.TryGetValue(lotId, out st))
            {
                bool save = sSaveBarrier || SaveInProgress();
                if (!st.Done)
                {
                    if (st.Away) st.Next = 0;
                    if (st.Next < st.Want.Count && (st.Live || !FevHh(st.R)))
                    {
                        if (!st.Shown) { st.Shown = true; sFevAborted++; }   // counts builds a forced load interrupted
                        if (save) FevBeforeSave();
                        return;
                    }
                }
                sFevStages.Remove(lotId);
                foreach (KeyValuePair<ObjectGuid, uint> p in st.Walk) FevUnhide(p.Key, p.Value);
                // mutant: ["unshown bodies not given back", "bool back = st.R.Far && !FevHh(st.R);", "bool back = false;"]
                bool back = st.R.Far && !FevHh(st.R);
                for (int i = 0; i < st.Ids.Count; i++)
                {
                    try
                    {
                        if (!Sims3.SimIFace.Objects.IsValid(st.Ids[i])) continue;
                        if (back)
                        {
                            FevBack b = new FevBack(); b.G = st.Ids[i]; b.Flags = st.Flags[i];
                            sFevBack[st.Sims[i]] = b;
                            if (save) FevUnhide(b.G, b.Flags); else FevSetHidden(b.G);
                            continue;
                        }
                        // footprints are back (SpiRestore ran); the placement may clear the bit, restored next
                        try { FevPlace(lotId, st.Ids[i], st.Shown && st.Left); }
                        finally { FevUnhide(st.Ids[i], st.Flags[i]); }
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
                if ((r.Flags & FevFlags.Own) != 0 && r.Phase == FevPhase.Staging)    // EA runs it: no Resume
                {
                    r.Phase = FevPhase.Live;
                    // also with a household Sim involved: the built NPC guests still get their push (FevPoseAll skips household)
                    if (!FevViewable(r) || !HlCamNear(LotManager.GetLot(lotId))) continue;
                    FevAdapter o = FevFor(r);
                    try { o.View(r); }
                    catch (Exception x) { FevFail(o.GetType().Name + " view", x); }
                    FevPoseAll(o, r);
                    continue;
                }
                // not started: stays Held, FevHeldSweep stages it once Start passes
                // mutant: ["resumed before its start at a reveal", "if (r.Phase == FevPhase.Held && !FevHh(r) && SimClock.CurrentTicks < r.Start) continue;", ""]
                if (r.Phase == FevPhase.Held && !FevHh(r) && SimClock.CurrentTicks < r.Start) continue;
                // shown without a page-in we could stage under (floor, unit, sliced off): build on the shown lot, then Resume
                if (r.Phase == FevPhase.Held && FevViewable(r) && !FevHh(r) && FevNear(lotId)) { FevStart(r, true); continue; }   // go on: a Staging record still needs its Resume
                if (!FevCore.MayResume(r, SimClock.CurrentTicks, FevHh(r)))   // withdrawn or over: ends far at due
                {
                    if (r.Phase == FevPhase.Staging) { r.Phase = FevPhase.Held; r.Built = 0; }
                    continue;
                }
                if (HlCamNear(LotManager.GetLot(lotId))) r.Flags |= FevFlags.Viewed;   // a save or mode load is no view
                FevGo(r);
                FevPoseAll(FevFor(r), r);
            }
            FevArm();
        }

        static void FevPoseAll(FevAdapter a, FevRec r)
        {
            Lot lot = LotManager.GetLot(r.Lot);
            foreach (FevGuest g in FevCore.StateAt(r, FevTableOf(a, r), SimClock.CurrentTicks).Guests)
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
        // mutant: ["household moodlet stored", "d.CreatedSim != null || IsPlayerDesc(d)) return false;", "d.CreatedSim != null) return false;"]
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
        static void FevClaim(ulong simId, long until, ulong ev = 0, long from = 0) { sFevBook.Claim(simId, until, ev, from); }  // ev = FevRec.Key: a shorter renewal does not cut; from = r.Start for a future event
        static void FevRelease(ulong simId, ulong ev = 0) { sFevBook.Claim(simId, 0, ev); }   // same key as the claim
        static bool FevClaimed(ulong simId) { return sFevBook.Claimed(simId, SimClock.CurrentTicks); }
        static void FevHoldLot(ulong lot, long until, ulong ev = 0) { sFevBook.HoldLot(lot, until, ev); }  // FevHolds answers for it; until 0 = release

        static string FevStatus()                               // op farevents-status
        {
            return "records=" + sFevBook.Count + " claims=" + sFevBook.Claims + " lotholds=" + sFevBook.LotHolds
                + " ended=" + sFevEnded + " live-only=" + sFevLiveOnly + " adapters=" + sFevAdapters.Count
                + " held=" + sFevHeld + " early=" + sFevEarly + " staging=" + sFevStages.Count + " built=" + sFevStaged + " aborted=" + sFevAborted
                + " retried=" + sFevRetried + " filled=" + sFevFilled + " withdrawn=" + sFevWithdrawn + " away=" + sFevAway
                + " ended-mid=" + sFevEndedMid + " off-lot=" + sFevOffLot + " moods=" + sFevMood.Count + " not-held=" + sFevNotHeld + " back=" + sFevBack.Count + " stuck=" + sFevStuck.Count + " given-back=" + sFevGivenBack + " kept=" + sFevKept + " errors=" + sFevErrors + " ownskips=" + sFevOwnSkips;
        }
    }
}
