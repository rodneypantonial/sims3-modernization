using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // Far events (docs/1064): the game side of the shared core. F0a = interface and stubs; the bodies are F0b.
    // Every stub answers "nothing held, not staged, household": with any switch on the game behaves as before.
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

        // F0b bodies.
        static void FevClear() { }                              // world quit: drop every record
        static void FevAdd(FevRec r) { }                        // idempotent on Key; sets a 0 Seed (FevCore.Seed) and a 0 Key
        static void FevDrop(ulong key) { }
        static bool FevHolds(ulong lot) { return false; }       // asked by re-cloud and EcTick
        static bool FevOnView(ulong lot) { return false; }      // true = staging, delay the reveal
        static bool FevHh(FevRec r) { return true; }            // unknown counts as household
        static bool FevTaking(ulong simId) { return false; }
        static bool FevMoodlet(ulong simId, BuffNames b, Origin o, long at) { return false; }  // false = Sim is live or household
        static bool FevMoodletClear(ulong simId, BuffNames b) { return false; }  // take it off the far record (sunrise, new moon)
        // For events with nothing to cloud: keep a Sim out of far takes, or a lot loaded, until a sim time.
        static void FevClaim(ulong simId, long until) { }
        static void FevRelease(ulong simId) { }
        static void FevHoldLot(ulong lot, long until) { }       // FevHolds answers for it; until 0 = release
        static string FevStatus() { return ""; }                // op farevents-status
    }
}
