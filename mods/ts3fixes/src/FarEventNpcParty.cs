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
    // EA's party is only alarms and a lot-change listener until BringNpcGuests, so Hold writes nothing: what EA saves runs on
    // by itself after a load. A viewed party that has started gets EA's own BringNpcGuests (EA only calls it for a selectable
    // Sim on the lot). Unseen to the end: EA had no guests, so there is no outcome, only Exit.
    public static partial class Fixes
    {
        const int kFevNpcPartySlot = 9503;                       // +0 added at creation, +1 guests brought, +2 ended, +3 refused (household), +4 left out (room), +5 errors, +6 host or partner fetched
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
                sFnStarting = typeof(NpcParty).GetNestedType("PartyStartingSoon", kF);
                sFnWait = typeof(NpcParty).GetNestedType("WaitForSelectableGuestToArrive", kF);
                if (sFnParty == null || sFnGuests == null || sFnPending == null || sFnBring == null || inv == null || sFnStarting == null || sFnWait == null)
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
                FevNpcFetch(r);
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

            public override bool Hold(FevRec r) { return EaObject(r) != null; }

            public override bool Resume(FevRec r, FevState s)
            {
                NpcParty p = r.Ea as NpcParty;
                if (p == null || EaObject(r) == null) return false;
                if ((r.Flags & FevFlags.Viewed) == 0) return true;    // no view (household involved, scan): EA goes on
                long wait = r.Start - SimClock.CurrentTicks;
                if (wait <= 0) FevNpcBring(r);
                // viewed before the start: the lot stays held, and EA may never leave PartyStartingSoon with nobody invited
                else AlarmManager.Global.AddAlarm(SimClock.ConvertFromTicks(wait, TimeUnit.Hours) + 0.05f, TimeUnit.Hours,
                    delegate { FevNpcBring(r); }, "Ts3Fixes far events npc party", AlarmType.NeverPersisted, null);
                return true;
            }

            // a started party on an already loaded lot: no page-in, so EA's own bring makes the guests. Repeats do nothing
            // once EA is in Happening.
            public override void View(FevRec r) { FevNpcBring(r); }

            // EA's Happening gives the party motives that drive the guests; there is no activity of ours to push
            public override void Pose(FevRec r, Sim s, FevGuest g) { }

            public override bool End(FevRec r)
            {
                NpcParty p = r.Ea as NpcParty;
                if (p == null || EaObject(r) == null) return false;
                p.Exit();
                PatchCounters()[kFevNpcPartySlot + 2]++;
                return true;
            }
        }

        static FieldInfo sFnParty, sFnGuests, sFnPending;
        static MethodInfo sFnBring;
        static Type sFnStarting, sFnWait;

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

        // The core withdraws an event whose host or partner has a body elsewhere (at work, out in town). EA itself puts an NPC
        // host home for its party (DisplayInvitation.EnsureHostAtHome). The core has no adapter call for this; it asks
        // HhInvolved each staging frame before it builds, so the fetch runs there: the body is hidden and listed with the
        // stage's own, and the reveal places and shows it. Household, selected and unknown-scope Sims are never moved.
        // mutant: ["household lead moved", "s.LotCurrent == lot || IsPlayerDesc(d)", "s.LotCurrent == lot"]
        static void FevNpcFetch(FevRec r)
        {
            FevStage st;
            if (r.Phase != FevPhase.Staging || !sFevStages.TryGetValue(r.Lot, out st) || st.R != r || st.Done) return;
            Lot lot = LotManager.GetLot(r.Lot);
            if (lot == null || !HlCamNear(lot)) return;
            foreach (ulong id in new ulong[] { r.Host, st.Partner })
            {
                if (id == 0) continue;
                SimDescription d = SimDescription.Find(id);
                Sim s = d == null ? null : d.CreatedSim;
                if (s == null || s.HasBeenDestroyed || s.LotCurrent == lot || IsPlayerDesc(d)) continue;
                s.SetObjectToReset();
                uint was = World.ObjectGetHiddenFlags(s.ObjectId);
                World.ObjectSetHiddenFlags(s.ObjectId, was | (uint)HiddenFlags.Model);
                st.Ids.Add(s.ObjectId); st.Flags.Add(was);
                s.SetPosition(lot.GetCenterPosition());
                PatchCounters()[kFevNpcPartySlot + 6]++;
            }
        }

        static bool sFevNpcPlacing;

        // EA's own BringNpcGuests, for a viewed, started party whose guests EA has not brought. Called directly, so the
        // guests are in the party in the same frame: ForcePlaceSim is the only sleep in it and our hook skips that.
        // It instantiates and teleports every guest description it finds, so for the call the list holds only: guests
        // (r.Guests, with the core's fillers) already on the lot, plus others up to the D6 room. A household, selected or
        // unknown-scope guest that is not selectable is never in it.
        // mutant: ["household guest teleported", "if (IsPlayerDesc(d) && (d.CreatedSim == null || !d.CreatedSim.IsSelectable))", "if (false)"]
        // mutant: ["brought over the cap", "if (extra >= room)", "if (false)"]
        // mutant: ["brought on an ended party", "|| sFnParty.GetValue(null) != (object)p", ""]
        // mutant: ["guests a sim step late", "sFnBring.Invoke(p, null);", "Simulator.AddObject(new OneShotFunction((Function)Bind(typeof(Function), p, sFnBring)));"]
        static void FevNpcBring(FevRec r)
        {
            try
            {
                NpcParty p = r.Ea as NpcParty;
                if (p == null || sFnParty.GetValue(null) != (object)p || SimClock.CurrentTicks >= r.End || !FevOn(r.Kind)) return;
                object child = p.Child;
                if (child == null || (child.GetType() != sFnWait && child.GetType() != sFnStarting) || sFnPending.GetValue(p) != null) return;
                if (p.Host == null || p.Host.LotHome == null) return;    // callers are a view (Viewed) only; the lot may still be hidden
                List<SimDescription> all = FevNpcGuests(p), bring = new List<SimDescription>(), added = new List<SimDescription>();
                int room = sFevBook.Room(SimClock.CurrentTicks), extra = 0;
                if (r.Guests != null) foreach (ulong id in r.Guests)
                {
                    SimDescription d = SimDescription.Find(id);
                    if (d == null) continue;
                    if (IsPlayerDesc(d) && (d.CreatedSim == null || !d.CreatedSim.IsSelectable)) { PatchCounters()[kFevNpcPartySlot + 3]++; continue; }
                    if (d.CreatedSim == null || d.CreatedSim.LotCurrent != p.Host.LotHome)
                    {
                        if (extra >= room) { PatchCounters()[kFevNpcPartySlot + 4]++; continue; }
                        extra++;
                    }
                    bring.Add(d);
                    if (!all.Contains(d)) added.Add(d);                  // a filler is invited, not a gatecrasher
                }
                r.Built += extra;
                try
                {
                    sFevNpcPlacing = true;
                    sFnGuests.SetValue(p, bring);
                    sFnBring.Invoke(p, null);
                }
                finally
                {
                    sFevNpcPlacing = false;
                    all.AddRange(added);
                    sFnGuests.SetValue(p, all);
                }
                PatchCounters()[kFevNpcPartySlot + 1]++;
            }
            catch (Exception e) { PatchCounters()[kFevNpcPartySlot + 5]++; FevFail("npc party bring", e); }
        }

        public class FevNpcHook
        {
            public void InitHook(NpcParty parent)
            {
                InitOrig(parent);
                try
                {
                    FevRec r = FevNpcRec(parent);
                    if (r != null && FevOn(FevKind.NpcParty)) { PatchCounters()[kFevNpcPartySlot]++; FevAdd(r); }
                }
                catch (Exception e) { PatchCounters()[kFevNpcPartySlot + 5]++; FevFail("npc party add", e); }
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
