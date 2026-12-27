using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;

namespace Ts3Fixes
{
    // Far events (docs/1064): the game side of the shared core. F0a = interface and stubs; the bodies are F0b.
    // Every stub answers "nothing held, not staged, household": with any switch on the game behaves as before.
    // Lanes edit only their own FarEvent<Lane>.cs (and the shared entry their docs/1064 §5.2 row names).
    // Slots: F0 9420-9439 (F9 included), F1-F8 ten each from 9440.
    public static partial class Fixes
    {
        // One per FevKind a lane handles.
        abstract class FevAdapter
        {
            public abstract FevKind Kind { get; }
            public abstract void Hooks();                                   // Patch(...) calls, once, at load
            public abstract void Scan(List<FevRec> into);                   // after load and at the daily check
            public abstract object EaObject(FevRec r);                      // null = EA has ended it
            public abstract FevTable Table(FevRec r);
            public abstract bool Hold(FevRec r);                            // park EA's stage; false = stay live
            public abstract bool Resume(FevRec r, FevState s);              // host is built, EA continues
            public abstract void Pose(FevRec r, Sim s, FevGuest g);         // push one interaction
            public abstract bool End(FevRec r);                             // EA's outcome once; no yield
        }

        static readonly Dictionary<FevKind, FevAdapter> sFevAdapters = new Dictionary<FevKind, FevAdapter>();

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
            foreach (FevAdapter a in all)
            {
                if (!FevOn(a.Kind)) continue;
                sFevAdapters[a.Kind] = a;
                a.Hooks();
            }
            if (ShortcutOn("farevrecloud")) ApplyFevRecloud();
        }

        // F0b bodies.
        static void FevAdd(FevRec r) { }                        // idempotent on Key
        static void FevDrop(ulong key) { }
        static bool FevHolds(ulong lot) { return false; }       // asked by re-cloud and EcTick
        static bool FevOnView(ulong lot) { return false; }      // true = staging, delay the reveal
        static bool FevHh(FevRec r) { return true; }            // unknown counts as household
        static bool FevTaking(ulong simId) { return false; }
        static bool FevMoodlet(ulong simId, BuffNames b, Origin o, long at) { return false; }  // false = Sim is live or household
        static string FevStatus() { return ""; }                // op farevents-status
    }
}
