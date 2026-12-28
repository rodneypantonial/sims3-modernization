using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay;
using Sims3.Gameplay.Situations;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // Far events lane F3 (docs/1064 3.3): NPC party. Switch farevnpcparty (default off, needs farevents).
    // Nothing of EA's is stopped (docs/1064 "Not-held live events"): StageLive is never null, so EA runs the party, also
    // while unseen, and ends it with its own result. While guests are owed (started, EA has not brought them) a view builds
    // them hidden behind the clouded lot, then View calls EA's own BringNpcGuests (EA only calls it for a selectable Sim
    // on the lot).
    public static partial class Fixes
    {
        const int kFevNpcPartySlot = 9503;                       // +0 added at creation, +1 guests brought, +3 refused (household), +4 left out (room), +5 errors (+2, +6, +7 unused)
        static void FevNpcPartyRegister(List<FevAdapter> into) { into.Add(new FevNpcParty()); }

        class FevNpcParty : FevAdapter
        {
            public override FevKind Kind { get { return FevKind.NpcParty; } }

            public override void Hooks()
            {
                const BindingFlags kF = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                sFnParty = typeof(NpcParty).GetField("sNpcParty", kF);
                sFnGuests = typeof(HostedSituation).GetField("GuestDescriptions", kF);
                sFnPending = typeof(NpcParty).GetField("mPlaceNpcGuestsFunction", kF);
                sFnBring = typeof(NpcParty).GetMethod("BringNpcGuests", kF, null, Type.EmptyTypes, null);
                Type inv = typeof(NpcParty).GetNestedType("DisplayInvitation", kF);
                sFnWait = typeof(NpcParty).GetNestedType("WaitForSelectableGuestToArrive", kF);
                if (sFnParty == null || sFnGuests == null || sFnPending == null || sFnBring == null || inv == null || sFnWait == null)
                    throw new MissingMemberException("NpcParty");
                // the daily scan alone would miss a party made at 4:00 and started the same day
                if (!Patch(typeof(NpcParty).GetNestedType("DisplayInvitation", kF), "Init", new Type[] { typeof(NpcParty) }, typeof(FevNpcHook), "InitHook", "InitOrig"))
                    throw new MissingMethodException("DisplayInvitation.Init");
                Type[] place = new Type[] { typeof(Sim), typeof(Vector3), typeof(Vector3), typeof(Lot) };
                MethodInfo m = typeof(NpcParty).GetMethod("ForcePlaceSim", kF | BindingFlags.FlattenHierarchy, null, place, null);
                if (m == null || !Patch(m.DeclaringType, "ForcePlaceSim", place, typeof(FevNpcHook), "PlaceHook", "PlaceOrig"))
                    throw new MissingMethodException("ForcePlaceSim");
            }

            public override void Scan(List<FevRec> into)
            {
                NpcParty p = sFnParty.GetValue(null) as NpcParty;
                FevRec r = FevNpcRec(p);
                if (r != null) into.Add(r);
            }

            public override object EaObject(FevRec r)
            {
                object p = sFnParty.GetValue(null);
                return p != null && p == r.Ea ? p : null;
            }

            // a household, selected or unknown-scope guest on the way to the party lot
            public override bool HhInvolved(FevRec r)
            {
                NpcParty p = r.Ea as NpcParty;
                if (p == null) return true;
                foreach (SimDescription d in FevNpcGuests(p))
                {
                    if (d == null || !IsPlayerDesc(d) || d.CreatedSim == null || d.CreatedSim.InteractionQueue == null) continue;
                    object i = d.CreatedSim.InteractionQueue.GetCurrentInteraction();
                    Sims3.Gameplay.Interactions.InteractionInstance ii = i as Sims3.Gameplay.Interactions.InteractionInstance;
                    if (ii != null && ii.Target == p.Lot) return true;
                }
                return false;
            }

            public override FevTable Table(FevRec r)             // EA brings all guests at once and they stay to the end
            {
                FevTable t = new FevTable();
                t.Minute = SimClock.ConvertToTicks(1f, TimeUnit.Minutes);
                t.Activity = new int[] { 0 };
                t.Weight = new int[] { 1 };
                return t;
            }

            // EA runs the party: never held, resumed or ended. true = a started party whose guests View would bring now.
            // mutant: ["party left holdable", "return FevNpcOwes(r);", "return null;"]
            // mutant: ["guests built before the start", "SimClock.CurrentTicks >= r.Start && ", ""]
            public override bool? StageLive(FevRec r) { return FevNpcOwes(r); }

            static bool FevNpcOwes(FevRec r) { return SimClock.CurrentTicks >= r.Start && FevNpcOwed(r) != null; }

            public override bool Hold(FevRec r) { return false; }   // never called: StageLive is not null

            public override bool Resume(FevRec r, FevState s) { return true; }

            // a started party on an already loaded lot: no page-in, so EA's own bring makes the guests. Repeats do nothing
            // once EA is in Happening.
            public override void View(FevRec r) { FevNpcBring(r); }

            // EA's Happening gives the party motives that drive the guests; there is no activity of ours to push
            public override void Pose(FevRec r, Sim s, FevGuest g) { }

            public override bool End(FevRec r) { return false; }  // only asked for held events: EA's own end
        }

        static FieldInfo sFnParty, sFnGuests, sFnPending;
        static MethodInfo sFnBring;
        static Type sFnWait;

        static List<SimDescription> FevNpcGuests(NpcParty p)
        {
            return sFnGuests.GetValue(p) as List<SimDescription> ?? new List<SimDescription>();
        }

        static FevRec FevNpcRec(NpcParty p)
        {
            if (p == null || p.Lot == null || p.Host == null || p.Host.SimDescription == null) return null;
            FevRec r = new FevRec();
            r.Kind = FevKind.NpcParty;
            r.Lot = p.Lot.LotId;
            r.Host = p.Host.SimDescription.SimDescriptionId;
            List<ulong> ids = new List<ulong>();
            foreach (SimDescription d in FevNpcGuests(p))
                if (d != null && d.SimDescriptionId != r.Host) ids.Add(d.SimDescriptionId);
            r.Guests = ids.ToArray();
            r.Start = p.StartTime.Ticks;
            r.End = p.EndTime.Ticks;
            r.Ea = p;
            return r;
        }

        // mutant: ["forced past a household guest", "if (FevNpcHhGuest(p)) return null;    // EA", "// EA"]
        // mutant: ["brought before EA's starting step", "child.GetType() != sFnWait", "child == null"]
        // mutant: ["second bring while EA places", "|| p.SomeGuestsHaveArrived", ""]
        // the party whose guests EA has still to bring, else null. Cheap, no side effects: StageLive is asked every 2 s.
        // mutant: ["a failed bring repeats", "|| r.Tried", ""]
        // mutant: ["brought on an ended party", "|| sFnParty.GetValue(null) != (object)p", ""]
        static NpcParty FevNpcOwed(FevRec r)
        {
            NpcParty p = r.Ea as NpcParty;
            if (p == null || sFnParty.GetValue(null) != (object)p || SimClock.CurrentTicks >= r.End || !FevOn(r.Kind) || r.Tried) return null;    // one try per party
            object child = p.Child;
            // never in PartyStartingSoon (would skip EA's own step); EA drops the pending call before it places, arrival is set first
            if (child == null || child.GetType() != sFnWait || p.SomeGuestsHaveArrived || sFnPending.GetValue(p) != null) return null;
            if (p.Host == null || p.Host.LotHome == null) return null;
            if (FevNpcHhGuest(p)) return null;    // EA schedules its own bring when that Sim arrives, else ends the party
            return p;
        }

        static bool sFevNpcPlacing;

        // D6 guest places for EA's bring, the host not in it: Room, less the hidden bodies of other events still waiting
        // for a take (as FevStart counts them), plus this record's own reservation, less the host's body.
        // mutant: ["host not counted", "- (r.Host != 0 ? 1 : 0)", "- 0"]
        // mutant: ["hidden bodies of another event not counted", "book.Room(now, waiting - own)", "book.Room(now, -own)"]
        // mutant: ["own hidden bodies counted twice", "&& (r.Guests == null || Array.IndexOf(r.Guests, id) < 0)", ""]
        // pure-begin (compiled by tools/selftest/farevents)
        internal static int FevNpcRoom(FevBook book, FevRec r, ICollection<ulong> back, long now)
        {
            int waiting = 0;
            foreach (ulong id in back)
                if (id != r.Host && (r.Guests == null || Array.IndexOf(r.Guests, id) < 0)) waiting++;
            int own = r.Phase == FevPhase.Planned ? 0 : r.Built;    // Room already took these off
            return Math.Max(0, book.Room(now, waiting - own) - (r.Host != 0 ? 1 : 0));    // inside Room: its clamp hides no deficit
        }
        // pure-end

        // EA's own BringNpcGuests, for a viewed, started party whose guests EA has not brought. Called directly, so the
        // guests are in the party in the same frame: ForcePlaceSim is the only sleep in it and our hook skips that.
        // It instantiates and teleports every guest description it finds, so for the call the list holds only: guests
        // of r.Guests that EA still lists: those already on the lot, plus others up to FevNpcRoom. A household, selected or
        // unknown-scope guest is never in it (no teleport).
        // mutant: ["household guest teleported", "if (IsPlayerDesc(d)) { PatchCounters", "if (false) { PatchCounters"]
        // mutant: ["brought over the cap", "if (pass == 1 && bring.Count >= room)", "if (false)"]
        // mutant: ["guests a sim step late", "sFnBring.Invoke(p, null);", "Simulator.AddObject(new OneShotFunction((Function)Bind(typeof(Function), p, sFnBring)));"]
        static void FevNpcBring(FevRec r)
        {
            try
            {
                NpcParty p = FevNpcOwed(r);    // callers are a view (Viewed) only; the lot may still be hidden
                if (p == null) return;
                List<SimDescription> all = FevNpcGuests(p), bring = new List<SimDescription>();
                int room = FevNpcRoom(sFevBook, r, sFevBack.Keys, SimClock.CurrentTicks);
                if (r.Guests != null) for (int pass = 0; pass < 2; pass++) foreach (ulong id in r.Guests)    // those on the lot first
                {
                    SimDescription d = SimDescription.Find(id);
                    if (d == null || !all.Contains(d)) continue;    // r.Guests is a snapshot: never invite a guest EA has dropped
                    if (IsPlayerDesc(d)) { PatchCounters()[kFevNpcPartySlot + 3] += 1 - pass; continue; }
                    if ((d.CreatedSim != null && d.CreatedSim.LotCurrent == p.Host.LotHome) != (pass == 0)) continue;
                    if (pass == 1 && bring.Count >= room) { PatchCounters()[kFevNpcPartySlot + 4]++; continue; }
                    bring.Add(d);
                }
                if (bring.Count == 0) return;    // an empty EA bring could still move the party on, without its guests
                r.Built = Math.Max(r.Built, bring.Count + (r.Host != 0 ? 1 : 0));    // the host is a body too
                try
                {
                    sFevNpcPlacing = true;
                    sFnGuests.SetValue(p, bring);
                    r.Tried = true;    // a throw or a party left waiting is not retried: EA does not either
                    sFnBring.Invoke(p, null);
                }
                finally
                {
                    sFevNpcPlacing = false;
                    sFnGuests.SetValue(p, all);
                }
                if (p.Child != null && p.Child.GetType() == sFnWait) { PatchCounters()[kFevNpcPartySlot + 5]++; return; }
                PatchCounters()[kFevNpcPartySlot + 1]++;
            }
            catch (Exception e) { PatchCounters()[kFevNpcPartySlot + 5]++; FevFail("npc party bring", e); }
        }

        static FevRec sFevNpcTest;
        static int sFevNpcFirst;     // guest count at "start": a save + load must not change it

        // Test op for the queue (reflect_call): "start <hours>" | "state" | "look" | "away". Only harness test saves. It never
        // ends or starts a party that has a household, selected or unknown-scope guest; "start" retries until EA picked an NPC
        // host on a clouded lot with no such guest.
        public static string FevNpcPartyTest(string op)
        {
            try
            {
                if (!FevOn(FevKind.NpcParty) || sFnParty == null) return "FAIL npcparty: switch or adapter off";
                string[] a = op.Split(' ');
                NpcParty p = sFnParty.GetValue(null) as NpcParty;
                if (a[0] == "start")
                {
                    float hours = a.Length > 1 ? float.Parse(a[1]) : 3f;
                    for (int tries = 1; tries <= 20; tries++)
                    {
                        if (p != null && p.Lot != null)
                        {
                            if (FevNpcHhGuest(p)) return "FAIL npcparty: a household party is on";
                            p.Exit();
                        }
                        if (!NpcParty.StartNpcParty(SimClock.Add(SimClock.CurrentTime(), TimeUnit.Hours, hours), Sims3.SimIFace.CAS.OutfitCategories.Everyday, Party.PartyType.NpcParty))
                            return "FAIL npcparty: EA found no host";
                        p = sFnParty.GetValue(null) as NpcParty;
                        if (p == null || p.Lot == null || FevNpcHhGuest(p) || CbIndex(p.Lot.LotId) < 0) continue;
                        FevScanAll();                       // drops the exited ones and adds this one
                        sFevNpcTest = null;
                        foreach (FevRec r in sFevBook.All()) if (r.Ea == (object)p) sFevNpcTest = r;
                        if (sFevNpcTest == null) return "FAIL npcparty: no record";
                        sFevNpcFirst = FevNpcGuests(p).Count;
                        return "npcparty start lot=0x" + p.Lot.LotId.ToString("X16") + " guests=" + sFevNpcTest.Guests.Length + " tries=" + tries;
                    }
                    return "FAIL npcparty: no party on a clouded lot in 20 tries";
                }
                // after a save + load the book holds a new record for the loaded party
                if (p != null) foreach (FevRec r in sFevBook.All()) if (r.Ea == (object)p) sFevNpcTest = r;
                if (sFevNpcTest == null) return "FAIL npcparty: not started";
                if (a[0] == "look" || a[0] == "away")
                {
                    Household h = Household.ActiveHousehold;
                    ulong lot = a[0] == "look" ? sFevNpcTest.Lot : h == null || h.LotHome == null ? 0 : h.LotHome.LotId;
                    if (lot == 0) return "FAIL npcparty: no home lot";
                    CameraController.FocusOnLot(lot, 20f, 45f, 0f);
                    return "npcparty " + a[0];
                }
                if (p != sFevNpcTest.Ea) p = null;          // exited: EA keeps or nulls the static
                int on = 0, all = 0, dup = 0, hhon = 0;
                List<ulong> seen = new List<ulong>();
                if (p != null) foreach (SimDescription d in FevNpcGuests(p))
                {
                    all++;
                    if (d != null && seen.Contains(d.SimDescriptionId)) dup++; else if (d != null) seen.Add(d.SimDescriptionId);
                    if (d != null && d.CreatedSim != null && d.CreatedSim.LotCurrent == p.Lot) on++;
                }
                // a household member on the party lot: the party is never theirs, so any is a teleport
                Household home = Household.ActiveHousehold;
                if (home != null) foreach (Sim m in home.Sims) if (m.LotCurrent != null && m.LotCurrent.LotId == sFevNpcTest.Lot) hhon++;
                int[] c = PatchCounters();
                string names = "added,brought,,refused,left,errors";
                string s = "npcparty state party=" + (p != null && p.Child != null ? "1" : "0") + " child=" + (p == null || p.Child == null ? "none" : p.Child.GetType().Name)
                    + " started=" + (SimClock.CurrentTicks >= sFevNpcTest.Start ? "1" : "0") + " phase=" + sFevNpcTest.Phase + " shown=" + (CbIndex(sFevNpcTest.Lot) < 0 ? "1" : "0") + " onlot=" + on + " guests=" + all + " dup=" + dup + " hhon=" + hhon + " first=" + sFevNpcFirst + " over=" + (SimClock.CurrentTicks >= sFevNpcTest.End ? "1" : "0");
                string[] n = names.Split(',');
                for (int i = 0; i < n.Length; i++) if (n[i] != "") s += " " + n[i] + "=" + c[kFevNpcPartySlot + i];
                return s + " | " + FevStatus();
            }
            catch (Exception e) { return "FAIL npcparty: " + e.GetType().Name + " " + e.Message; }
        }

        static bool FevNpcHhGuest(NpcParty p)
        {
            foreach (SimDescription d in FevNpcGuests(p)) if (d == null || IsPlayerDesc(d)) return true;
            return IsPlayerDesc(p.Host == null ? null : p.Host.SimDescription);
        }

        // never yields
        static void FevNpcAdd(NpcParty parent)
        {
            try
            {
                FevRec r = FevNpcRec(parent);
                if (r != null && FevOn(FevKind.NpcParty)) { PatchCounters()[kFevNpcPartySlot]++; FevAdd(r); }
            }
            catch (Exception e) { PatchCounters()[kFevNpcPartySlot + 5]++; FevFail("npc party add", e); }
        }

        public class FevNpcHook
        {
            public void InitHook(NpcParty parent)
            {
                InitOrig(parent);
                FevNpcAdd(parent);    // no local of our types here: this frame may wait and the save refuses it
            }
            public void InitOrig(NpcParty parent) { } // receives NpcParty+DisplayInvitation.Init

            public static void PlaceHook(Sim sim, Vector3 position, Vector3 forward, Lot greetSimOnLot)
            {
                if (!sFevNpcPlacing) { PlaceOrig(sim, position, forward, greetSimOnLot); return; }
                sim.SetObjectToReset();                  // EA's body without its Sleep(0)
                if (greetSimOnLot != null) sim.GreetSimOnLot(greetSimOnLot);
                sim.SetPosition(position);
                sim.SetForward(forward);
            }
            public static void PlaceOrig(Sim sim, Vector3 position, Vector3 forward, Lot greetSimOnLot) { } // receives ForcePlaceSim
        }
    }
}
