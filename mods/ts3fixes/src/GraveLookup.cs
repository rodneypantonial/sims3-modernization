using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Objects;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // One grave per dead Sim while its lot is out (kCloudedGraveLookup, on, acts only while clouding is live; docs/370 sec. 229.2).
    // EA's Urnstone.FindGhostsGrave and NRaas Common's own copy of it only see loaded graves, so NRaas MasterController "Find
    // Grave" and "Reconstitute The Dead" made a second grave for a Sim whose grave is out. A lookup now brings that lot in
    // (CbPageIn) and answers the real urn; when it cannot, no grave is answered and the create steps (EA Urnstone.CreateGrave,
    // NRaas PrivateCreateGrave) make none. Which Sim's grave is out: sCiHeld / sCiUrns (CloudedIdentityUrn.cs), filled at every
    // page-out. A save does not need them: lots re-clouded in a session load whole at the next load, a lot with urns is never
    // deferred, graves born out stay loaded (kCloudedKeepUrns), urns in an inventory (Sim, mausoleum) never go out.
    // Household: graves of the household's own dead and of Sims related to it never go out (CloudedIdentityCore.UrnDecide), so
    // their lookups end in EA's body; the answer here is the vanilla one for every caller, so no exemption is needed.
    public static partial class Fixes
    {
        static bool sGlBusy;
        static long sGlWinUs; static double sGlSpentMs;
        static readonly Dictionary<ulong, string> sGlSaid = new Dictionary<ulong, string>();   // Sim -> last refusal logged (one line until it changes)

        // true = this Sim's grave is out: urn = the real one, or null = refused (no new grave may be made)
        static bool GlReal(SimDescription s, out Urnstone urn)
        {
            urn = null;
            return s != null && sCiHeld.Count > 0 && sCiHeld.ContainsKey(s.SimDescriptionId) && GlReal(s.SimDescriptionId, out urn);
        }

        static bool GlReal(ulong sim, out Urnstone urn)
        {
            urn = null;
            ulong lot = 0, guid = 0; SimDescription desc = null;
            foreach (KeyValuePair<ulong, List<CiUrn>> l in sCiUrns) foreach (CiUrn e in l.Value) if (e.Desc.SimDescriptionId == sim) { lot = l.Key; guid = e.UrnId; desc = e.Desc; }
            long t0 = CbNowUs();
            if (GraveLookupCore.NewWindow(sGlWinUs == 0 ? -1 : (t0 - sGlWinUs) / 1000.0)) { sGlWinUs = t0; sGlSpentMs = 0; }
            bool known = lot != 0;
            string step = GraveLookupCore.Decide(CiOn() && Instantiator.kCloudedGraveLookup && CbLive(), sCiHeld.ContainsKey(sim), known, sGlBusy, sSaveBarrier || SaveInProgress(),
                Sims3.Gameplay.GameStates.IsTravelling, known && (CbIndex(lot) >= 0 || RcSlicing(lot)), sCbChecks.Exists(c => c.Id == lot),
                known && GameObject.GetObject<Urnstone>(new ObjectGuid(guid)) != null, known && CbBackedOff(lot), sGlSpentMs);
            if (step == null) return false;
            string why = step;
            if (!GraveLookupCore.Refused(step))
            {
                sGlBusy = true;
                try
                {
                    if (step == GraveLookupCore.kPageIn && !CbPageIn(lot, "grave lookup")) why = "page-in-failed";
                    else
                    {
                        if (step == GraveLookupCore.kPageIn) PatchCounters()[6007]++;
                        // its Sim, alarm and haunts back now; the lot's check (CiPageIn) then finds nothing left to do for this urn
                        CiUrnsReattach(lot);
                        Urnstone u = GameObject.GetObject<Urnstone>(new ObjectGuid(guid));
                        if (u != null && u.DeadSimsDescription == desc) urn = u; else why = "not-bound";
                    }
                }
                catch (Exception x) { why = "threw-" + x.GetType().Name; }
                finally { sGlBusy = false; sGlSpentMs += (CbNowUs() - t0) / 1000.0; }
            }
            string said;
            if (urn != null) sGlSaid.Remove(sim);
            else if (sGlSaid.TryGetValue(sim, out said) && said == why) return true;
            else sGlSaid[sim] = why;
            DiagLine(GraveLookupCore.Line(lot, sim, urn != null, why, (CbNowUs() - t0) / 1000.0));
            return true;
        }

        static Urnstone GlFind(SimDescription s, Urnstone loaded)
        {
            Urnstone u;
            return loaded == null && GlReal(s, out u) ? u : loaded;
        }

        static void ApplyGraveLookup()
        {
            if (!Instantiator.kCloudedGraveLookup) return;
            bool ok = Patch(typeof(Urnstone), "FindGhostsGrave", new Type[] { typeof(ulong) }, typeof(GlEaHook), "FindHook", "FindOrig");
            ok &= Patch(typeof(Urnstone), "CreateGrave", new Type[] { typeof(SimDescription), typeof(bool), typeof(bool), typeof(bool) }, typeof(GlEaHook), "CreateHook", "CreateOrig");
            TunedLog("kCloudedGraveLookup", ok, "Urnstone.FindGhostsGrave / CreateGrave");
        }

        // NRaas Common is compiled into each NRaas mod: one hook class per assembly (a stub holds one original body). World load.
        static readonly Dictionary<Assembly, bool> sGlSeen = new Dictionary<Assembly, bool>();
        static int sGlSlot;
        static void GlWorldLoaded()
        {
            sGlSaid.Clear(); sGlWinUs = 0;
            if (!CiOn() || !Instantiator.kCloudedGraveLookup) return;
            try
            {
                Type[] a = { typeof(SimDescription) };
                foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    string n = asm.GetName().Name;
                    if (!n.StartsWith("NRaas") || sGlSeen.ContainsKey(asm)) continue;
                    sGlSeen[asm] = true;
                    Type t = asm.GetType("NRaas.CommonSpace.Helpers.Urnstones", false);
                    if (t == null) continue;
                    Type hook = typeof(Fixes).GetNestedType("GlNr" + sGlSlot++);
                    // the create step first: alone it already stops a second grave, the lookup alone does not
                    bool made = hook != null && Patch(t, "PrivateCreateGrave", a, hook, "NewHook", "NewOrig"), find = made && Patch(t, "FindGhostsGrave", a, hook, "FindHook", "FindOrig");
                    DiagLine("gravelookup: " + n + " create=" + (made ? "hooked" : "no") + " find=" + (find ? "hooked" : "no"));
                }
            }
            catch (Exception x) { DiagLine("gravelookup: NRaas hooks threw " + x.GetType().Name); }
        }

        public static class GlEaHook
        {
            public static Urnstone FindHook(ulong id)
            {
                Urnstone u = FindOrig(id), real;
                return u == null && sCiHeld.Count > 0 && sCiHeld.ContainsKey(id) && GlReal(id, out real) ? real : u;
            }
            public static Urnstone FindOrig(ulong id) { return null; }

            public static Urnstone CreateHook(SimDescription corpse, bool createHeartBrokenBroadcaster, bool forcePlayerMoveable, bool forCASGhost)
            {
                Urnstone u;
                return GlReal(corpse, out u) ? u : CreateOrig(corpse, createHeartBrokenBroadcaster, forcePlayerMoveable, forCASGhost);
            }
            public static Urnstone CreateOrig(SimDescription corpse, bool createHeartBrokenBroadcaster, bool forcePlayerMoveable, bool forCASGhost) { return null; }
        }

        public class GlNr0 { public static Urnstone FindHook(SimDescription s) { return GlFind(s, FindOrig(s)); } public static Urnstone FindOrig(SimDescription s) { return null; } public static Urnstone NewHook(SimDescription s) { Urnstone u; return GlReal(s, out u) ? u : NewOrig(s); } public static Urnstone NewOrig(SimDescription s) { return null; } }
        public class GlNr1 { public static Urnstone FindHook(SimDescription s) { return GlFind(s, FindOrig(s)); } public static Urnstone FindOrig(SimDescription s) { return null; } public static Urnstone NewHook(SimDescription s) { Urnstone u; return GlReal(s, out u) ? u : NewOrig(s); } public static Urnstone NewOrig(SimDescription s) { return null; } }
        public class GlNr2 { public static Urnstone FindHook(SimDescription s) { return GlFind(s, FindOrig(s)); } public static Urnstone FindOrig(SimDescription s) { return null; } public static Urnstone NewHook(SimDescription s) { Urnstone u; return GlReal(s, out u) ? u : NewOrig(s); } public static Urnstone NewOrig(SimDescription s) { return null; } }
        public class GlNr3 { public static Urnstone FindHook(SimDescription s) { return GlFind(s, FindOrig(s)); } public static Urnstone FindOrig(SimDescription s) { return null; } public static Urnstone NewHook(SimDescription s) { Urnstone u; return GlReal(s, out u) ? u : NewOrig(s); } public static Urnstone NewOrig(SimDescription s) { return null; } }
        public class GlNr4 { public static Urnstone FindHook(SimDescription s) { return GlFind(s, FindOrig(s)); } public static Urnstone FindOrig(SimDescription s) { return null; } public static Urnstone NewHook(SimDescription s) { Urnstone u; return GlReal(s, out u) ? u : NewOrig(s); } public static Urnstone NewOrig(SimDescription s) { return null; } }
        public class GlNr5 { public static Urnstone FindHook(SimDescription s) { return GlFind(s, FindOrig(s)); } public static Urnstone FindOrig(SimDescription s) { return null; } public static Urnstone NewHook(SimDescription s) { Urnstone u; return GlReal(s, out u) ? u : NewOrig(s); } public static Urnstone NewOrig(SimDescription s) { return null; } }
        public class GlNr6 { public static Urnstone FindHook(SimDescription s) { return GlFind(s, FindOrig(s)); } public static Urnstone FindOrig(SimDescription s) { return null; } public static Urnstone NewHook(SimDescription s) { Urnstone u; return GlReal(s, out u) ? u : NewOrig(s); } public static Urnstone NewOrig(SimDescription s) { return null; } }
        public class GlNr7 { public static Urnstone FindHook(SimDescription s) { return GlFind(s, FindOrig(s)); } public static Urnstone FindOrig(SimDescription s) { return null; } public static Urnstone NewHook(SimDescription s) { Urnstone u; return GlReal(s, out u) ? u : NewOrig(s); } public static Urnstone NewOrig(SimDescription s) { return null; } }
        public class GlNr8 { public static Urnstone FindHook(SimDescription s) { return GlFind(s, FindOrig(s)); } public static Urnstone FindOrig(SimDescription s) { return null; } public static Urnstone NewHook(SimDescription s) { Urnstone u; return GlReal(s, out u) ? u : NewOrig(s); } public static Urnstone NewOrig(SimDescription s) { return null; } }
        public class GlNr9 { public static Urnstone FindHook(SimDescription s) { return GlFind(s, FindOrig(s)); } public static Urnstone FindOrig(SimDescription s) { return null; } public static Urnstone NewHook(SimDescription s) { Urnstone u; return GlReal(s, out u) ? u : NewOrig(s); } public static Urnstone NewOrig(SimDescription s) { return null; } }
        public class GlNr10 { public static Urnstone FindHook(SimDescription s) { return GlFind(s, FindOrig(s)); } public static Urnstone FindOrig(SimDescription s) { return null; } public static Urnstone NewHook(SimDescription s) { Urnstone u; return GlReal(s, out u) ? u : NewOrig(s); } public static Urnstone NewOrig(SimDescription s) { return null; } }
        public class GlNr11 { public static Urnstone FindHook(SimDescription s) { return GlFind(s, FindOrig(s)); } public static Urnstone FindOrig(SimDescription s) { return null; } public static Urnstone NewHook(SimDescription s) { Urnstone u; return GlReal(s, out u) ? u : NewOrig(s); } public static Urnstone NewOrig(SimDescription s) { return null; } }
        public class GlNr12 { public static Urnstone FindHook(SimDescription s) { return GlFind(s, FindOrig(s)); } public static Urnstone FindOrig(SimDescription s) { return null; } public static Urnstone NewHook(SimDescription s) { Urnstone u; return GlReal(s, out u) ? u : NewOrig(s); } public static Urnstone NewOrig(SimDescription s) { return null; } }
        public class GlNr13 { public static Urnstone FindHook(SimDescription s) { return GlFind(s, FindOrig(s)); } public static Urnstone FindOrig(SimDescription s) { return null; } public static Urnstone NewHook(SimDescription s) { Urnstone u; return GlReal(s, out u) ? u : NewOrig(s); } public static Urnstone NewOrig(SimDescription s) { return null; } }
        public class GlNr14 { public static Urnstone FindHook(SimDescription s) { return GlFind(s, FindOrig(s)); } public static Urnstone FindOrig(SimDescription s) { return null; } public static Urnstone NewHook(SimDescription s) { Urnstone u; return GlReal(s, out u) ? u : NewOrig(s); } public static Urnstone NewOrig(SimDescription s) { return null; } }
        public class GlNr15 { public static Urnstone FindHook(SimDescription s) { return GlFind(s, FindOrig(s)); } public static Urnstone FindOrig(SimDescription s) { return null; } public static Urnstone NewHook(SimDescription s) { Urnstone u; return GlReal(s, out u) ? u : NewOrig(s); } public static Urnstone NewOrig(SimDescription s) { return null; } }
        public class GlNr16 { public static Urnstone FindHook(SimDescription s) { return GlFind(s, FindOrig(s)); } public static Urnstone FindOrig(SimDescription s) { return null; } public static Urnstone NewHook(SimDescription s) { Urnstone u; return GlReal(s, out u) ? u : NewOrig(s); } public static Urnstone NewOrig(SimDescription s) { return null; } }
        public class GlNr17 { public static Urnstone FindHook(SimDescription s) { return GlFind(s, FindOrig(s)); } public static Urnstone FindOrig(SimDescription s) { return null; } public static Urnstone NewHook(SimDescription s) { Urnstone u; return GlReal(s, out u) ? u : NewOrig(s); } public static Urnstone NewOrig(SimDescription s) { return null; } }
        public class GlNr18 { public static Urnstone FindHook(SimDescription s) { return GlFind(s, FindOrig(s)); } public static Urnstone FindOrig(SimDescription s) { return null; } public static Urnstone NewHook(SimDescription s) { Urnstone u; return GlReal(s, out u) ? u : NewOrig(s); } public static Urnstone NewOrig(SimDescription s) { return null; } }
        public class GlNr19 { public static Urnstone FindHook(SimDescription s) { return GlFind(s, FindOrig(s)); } public static Urnstone FindOrig(SimDescription s) { return null; } public static Urnstone NewHook(SimDescription s) { Urnstone u; return GlReal(s, out u) ? u : NewOrig(s); } public static Urnstone NewOrig(SimDescription s) { return null; } }
    }
}
