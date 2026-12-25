using System;
using System.Collections.Generic;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Careers;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Services;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI;
using UD = Ts3Fixes.UnloadDesimCore;
using FC = Ts3Fixes.FarCareerCore;

namespace Ts3Fixes
{
    // docs/handoff/desimsave-1211.md: a save must not depend on this mod, so every NPC WE made Sim-less (far takes, stub and other
    // UdFade fades, fades still in flight) has a Sim again when EA writes. Called from SbRun (CloudedSaveBarrier.cs), EA's two static
    // save forwarders, before the settle. The Sim stands on the footpath beside its home, so the home does not page in. After a
    // game save the far take resumes (DsResumeTick). Household, selected, unknown scope: never (IsPlayerDesc).
    public static partial class Fixes
    {
        sealed class DsRec { public SimDescription D; public Sim Old; public bool Far; public bool HasAt; public Vector3 At; public bool Lost; public int Fails; public long NextUs; }   // Fails, NextUs: switched-to makes that left no Sim. Lost: our rebuild failed (Ft4Ops.Lost), At = its last spot
        static readonly Dictionary<ulong, DsRec> sDs = new Dictionary<ulong, DsRec>();         // NPCs we removed (or are fading) this world
        static readonly Dictionary<ulong, DsRec> sDsResume = new Dictionary<ulong, DsRec>();   // made for the save in progress

        static readonly List<ulong> sDsEver = new List<ulong>();   // every NPC removed in this process, kept over loads (load census)

        // at each removal by us, before EA's fade destroys the Sim
        static void DsNote(Sim s)
        {
            try
            {
                if (s == null || s.SimDescription == null || UdPlayer(s)) return;
                DsClaim(s.SimDescription, s);
                FnrRaceNote(s.SimDescription);   // harness only (FarReproChecks.cs, return table F9); returns at once unless a repro armed it
                if (!sDsEver.Contains(s.SimDescription.SimDescriptionId)) sDsEver.Add(s.SimDescription.SimDescriptionId);
            }
            catch (Exception) { }
        }
        // this NPC has no Sim because of us. old = its Sim if that one still fades, else null
        static void DsClaim(SimDescription d, Sim old)
        {
            DsRec r = new DsRec(); r.D = d; r.Old = old;
            if (!sDs.ContainsKey(d.SimDescriptionId)) DrNote(d);
            sDs[d.SimDescriptionId] = r;
        }
        static int sDsMaking;   // Instantiate calls running (PosHook): OnCreation comes before OnStartup can destroy the new Sim
        // any creation of the Sim ends our claim: if EA removes it later, that is EA's
        static void DsBuilt(SimDescription d)
        {
            DsRec r;
            if (d != null && sDvHold.Contains(d)) sDvBuilt++;
            if (d != null && sDsMaking == 0 && !DsFades(d)) sCn.Good(d.SimDescriptionId);   // inside an Instantiate the hook tells it, once the Sim stayed
            if (d == null || !sDs.TryGetValue(d.SimDescriptionId, out r)) return;
            if (r.Old != null && d.CreatedSim == r.Old) return;   // EA's Instantiate gave back the Sim still fading: the fade alarm will take it, so the claim stays
            sDs.Remove(d.SimDescriptionId);
            DrBuilt(d);
            sHeldBack[d.SimDescriptionId] = d;   // relinked by HeldBackTick: OnCreation's hook comes here before the Sim is complete
            ClwElder(d);
        }
        // EA's creation hooks end the claim before OnStartup can destroy the new Sim (bad outfit): still no Sim = still ours
        static DsRec DsRecOf(ulong id) { DsRec r; return sDs.TryGetValue(id, out r) ? r : null; }
        static void DsKeep(SimDescription d, DsRec had)
        {
            if (had == null || DsHasSim(d) || sDs.ContainsKey(d.SimDescriptionId)) return;
            sDs[d.SimDescriptionId] = had;
            if (DrReturnable(d)) DrAdd(kDrRemoved);   // DrBuilt counted it back
        }
        // destroyed, but EA's Dispose (it clears CreatedSim) only runs in the next script tick's drain (docs/51 V-631-10): not a Sim for a save
        static bool DsDoomed(SimDescription d) { Sim s = d.CreatedSim; return s != null && !Sims3.SimIFace.Objects.IsValid(s.ObjectId); }
        static bool DsHasSim(SimDescription d) { return d.CreatedSim != null && !DsDoomed(d); }
        // PosHook's claim, held by number: its frame can sleep and must not hold our record (waitinglocals). The number is not reset,
        // so a frame from before a load finds nothing or another Sim's id.
        static readonly Dictionary<int, KeyValuePair<ulong, DsRec>> sDsHeld = new Dictionary<int, KeyValuePair<ulong, DsRec>>();
        static int sDsHeldLast;
        static int DsHold(ulong id)
        {
            DsRec r = DsRecOf(id);
            if (r == null) return 0;
            sDsHeld[++sDsHeldLast] = new KeyValuePair<ulong, DsRec>(id, r);
            return sDsHeldLast;
        }
        static void DsRelease(SimDescription d, int key)
        {
            KeyValuePair<ulong, DsRec> had;
            if (!sDsHeld.TryGetValue(key, out had) || had.Key != d.SimDescriptionId) return;
            sDsHeld.Remove(key);
            DsKeep(d, had.Value);
        }
        static void DsReset() { sDsHeld.Clear(); sDsNoActive = 0; sDs.Clear(); sDsResume.Clear(); sDsBuilds.Late = false; sDsWatch.Clear(); sDsHhUs = 0; sDsMaking = 0; sDsHhLines = 0; sCn.Reset(GameStates.IsTravelling); DvReset(); HeldReset(); }

        // every Sim build of a save goes through DsBuild (UD.SaveBuilds): the late Dispose of a failed body must not unlink the good one
        static readonly UD.SaveBuilds sDsBuilds = new UD.SaveBuilds();
        sealed class DsWatched { public Sim S; public int Left; }
        static readonly Dictionary<SimDescription, DsWatched> sDsWatch = new Dictionary<SimDescription, DsWatched>();   // good bodies a late Dispose can still unlink
        const int kDsWatch = 60;   // DsWatchTick calls outside a save (one a frame); the Dispose comes with the game's next tick
        // lets EA's queued Disposes run. In a nested native-to-managed call a sleep aborts the game, so there it does nothing (docs/18)
        static void DsWait() { try { if (CanYield()) using (SaveRun.Yield()) Simulator.Sleep(0); } catch (Exception x) { ShortcutLog("desimsave: wait threw " + x.GetType().Name); } }
        static bool DsRelink(SimDescription d, Sim s)
        {
            if (d.CreatedSim != null || s == null || s.HasBeenDestroyed || !Sims3.SimIFace.Objects.IsValid(s.ObjectId)) return false;
            d.CreatedSim = s;
            ShortcutLog("desimsave: linked again after a late cleanup sim=" + DsName(d));
            return true;
        }
        static bool DsBuild(SimDescription d, string what, UD.SaveBuilds.Act build)
        {
            Sim made = null;
            DsRec had = DsRecOf(d.SimDescriptionId);
            bool ok = sDsBuilds.Build(delegate
            {
                sNoYield++;
                try { using (SaveRun.Yield()) build(); }   // EA's instantiate can sleep (outfit wait)
                catch (Exception x) { ShortcutLog("desimsave: make threw " + x.GetType().Name + " sim=" + DsName(d) + " " + what); }
                finally { sNoYield--; }
                if (!DsHasSim(d)) return false;
                made = d.CreatedSim;
                return true;
            }, DsWait, delegate { return DsHasSim(d); }, delegate { return DsRelink(d, made); }, delegate { sDsWatch[d] = new DsWatched { S = made, Left = kDsWatch }; });
            DsKeep(d, had);
            return ok;
        }
        // once a frame, before DsResumeTick reads the links, and right before the write. The frames of a save do not count
        static void DsWatchTick(bool count)
        {
            if (sDsWatch.Count == 0) return;
            foreach (KeyValuePair<SimDescription, DsWatched> e in new List<KeyValuePair<SimDescription, DsWatched>>(sDsWatch))
                try { DsRelink(e.Key, e.Value.S); if (count && --e.Value.Left <= 0) sDsWatch.Remove(e.Key); }
                catch (Exception x) { sDsWatch.Remove(e.Key); ShortcutLog("desimsave: watch threw " + x.GetType().Name); }
        }

        // EA's write, every path (CloudedSaveBarrier.cs): the steps before it may yield, so a late Dispose can come after the last
        // tick there. Nothing here throws into the save
        static uint DsWriteLinked(SaveBarrierCore.Write write)
        {
            try { DsWatchTick(false); } catch (Exception x) { ShortcutLog("desimsave: watch threw " + x.GetType().Name); }
            uint r = write();
            try { foreach (SimDescription d in sDsWatch.Keys) if (d.CreatedSim == null) ShortcutLog("desimsave: no link after the write sim=" + DsName(d)); }
            catch (Exception x) { ShortcutLog("desimsave: link check threw " + x.GetType().Name); }
            return r;
        }

        static Lot DsHome(SimDescription d) { return d.LotHome ?? (d.Household == null ? null : d.Household.LotHome); }

        // F9 (docs/handoff/far-household-1212.md): once a frame (UdTick), in every game state: the switch happens in Edit Town. A claim
        // whose description the player plays now: its fading Sim is ended as DsBeforeSave ends one (destroy, EA's alarm cleanup), and
        // once EA's Dispose has run the member is made at the home's entry point and reset, as EA's own
        // Household.PrepareToBecomeActiveHousehold makes a missing member [verified, EA 1.69 and Steam 1.67 IL]; EA makes it itself
        // when its pass comes after the disposal. The stash and the reserved car come back in the Instantiate hook. One act a frame,
        // one make a second. NPCs are not touched here; with no active household (unknown scope) nothing is.
        static long sDsHhUs;
        static int sDsHhLines;
        static void DsHouseholdTick()
        {
            if (sDs.Count == 0 || sSaveBarrier || SaveInProgress() || GameStates.IsGameShuttingDown || GameStates.IsWorldShuttingDown) return;
            Household act = Household.ActiveHousehold;
            if (act == null) return;
            DsRec hit = null;
            int a = UD.kHhNone;
            long now = CbNowUs();
            foreach (DsRec r in sDs.Values)
                try
                {
                    SimDescription d = r.D;
                    Sim c = d.CreatedSim;
                    bool active = d.Household == act || (c != null && c == PlumbBob.SelectedActor);
                    if (!active) continue;
                    Lot home = DsHome(d);
                    bool held = !GameStates.IsLiveState || GameStates.IsTravelling || GameStates.IsCasState || GameStates.IsBuildBuyLikeState || GameStates.IsEditTownState
                        || GameStates.IsPlayFlowState || CbNowUs() < sDsHhUs;
                    int w = UD.HouseholdClaim(active, c != null && c == r.Old, DsDoomed(d), c != null,
                        DsHhSkip(d, home, false), held);
                    if (w == UD.kHhEnd) { hit = r; a = w; break; }
                    // a claim whose make failed waits longer each time, behind the others; the save tries every claim anyway
                    if (w == UD.kHhMake && UD.HhNext(r.NextUs, now, hit == null ? long.MaxValue : hit.NextUs)) { hit = r; a = w; }
                }
                catch (Exception) { }
            if (hit == null) return;
            string l;
            if (a == UD.kHhEnd)
            {
                Sim s = hit.Old;
                try { s.Destroy(); AlarmManager.Global.OnDispose(s); } catch (Exception) { }   // as DsBeforeSave: the fade alarm goes with it
                l = "desimsave: switched-to sim=" + DsName(hit.D) + " fade ended";
            }
            else
            {
                sDsHhUs = CbNowUs() + 1000000;
                Sim s = null;
                sNoYield++;
                try { s = hit.D.Instantiate(DsHome(hit.D).EntryPoint()); if (s != null) s.SetObjectToReset(); }
                catch (Exception x) { ShortcutLog("desimsave: switched-to make threw " + x.GetType().Name + " sim=" + DsName(hit.D)); }
                finally { sNoYield--; }
                bool made = s != null && DsHasSim(hit.D);
                if (made) { hit.Fails = 0; hit.NextUs = 0; }
                else hit.NextUs = CbNowUs() + UD.HhRetryUs(++hit.Fails);
                l = "desimsave: switched-to sim=" + DsName(hit.D) + (made ? " made at home" : " make FAILED, again in " + UD.HhRetryUs(hit.Fails) / 1000000 + " s");
            }
            if (sDsHhLines++ < 60) { ShortcutLog(l); DiagLine(l); }
        }

        static bool DsHhSkip(SimDescription d, Lot home, bool hb) { return UD.HhSkip(hb, home == null, delegate { return !d.IsValidDescription || (d.IsDead && !d.IsPlayableGhost) || UdAway(d, home); }); }

        // F-D (docs/handoff/cand-review-1213.md): a save between the switch and the tick's make (Edit Town, buy mode, one make a second)
        // wrote a household member with no Sim; the save leaves household scope alone and nothing makes the member after the load.
        // The save does the tick's own two steps for every claim of the active household, nothing held: make false ends the fades
        // (before the drain), make true makes the members (after it). Only our claims; with no active household nothing is done.
        // Returns the members the file would miss, joined into names: the save refuses for them as for an NPC. A switched-to member is
        // made only by Household.PrepareToBecomeActiveHousehold, so after a load it would stay without a Sim.
        static List<ulong> DsHouseholdSave(bool make, ref string names)
        {
            Household act = Household.ActiveHousehold;
            bool hb = HhbOn();   // with it the pass runs with no active household too, but DsPlayer then takes only a Sim without a household: SaveMake tries the others
            if (act == null && !hb) return new List<ulong>();
            Dictionary<ulong, DsRec> recs = new Dictionary<ulong, DsRec>(sDs);   // a copy: the make ends the claim
            if (hb)
                foreach (KeyValuePair<ulong, SimDescription> e in sFt4Desc)   // far records the flush did not rebuild
                    if (e.Value != null && !recs.ContainsKey(e.Key)) { DsRec r = new DsRec(); r.D = e.Value; r.Far = true; recs[e.Key] = r; }
            if (!make)
            {
                foreach (DsRec r in recs.Values)
                    try { if (DsHhClaim(r, act) == UD.kHhEnd) { r.Old.Destroy(); AlarmManager.Global.OnDispose(r.Old); } }
                    catch (Exception x) { ShortcutLog("desimsave: switched-to save step threw " + x.GetType().Name); }   // the make pass asks again
                return new List<ulong>();
            }
            if (hb) return HhbSave(act, recs, ref names);
            List<ulong> lost = UD.HouseholdMake(recs.Keys, delegate (ulong id) { return DsHhClaim(recs[id], act); }, delegate (ulong id)
            {
                SimDescription d = recs[id].D;
                if (!DsBuild(d, "switched-to", delegate { Sim s = d.Instantiate(DsHome(d).EntryPoint()); if (s != null) s.SetObjectToReset(); })) return;
                string l = "desimsave: switched-to sim=" + DsName(d) + " made at home for the save";
                ShortcutLog(l); DiagLine(l);
            });
            if (ShortcutOn("repairlostsim")) lost.RemoveAll(delegate (ulong id)
            {
                try
                {
                    DsRec r = recs[id];
                    if (DsHhClaim(r, act) != UD.kHhMake) return false;
                    Vector3 at; bool haveAt;
                    return (DsMake(r.D, 2, out at, out haveAt) || DsRepair(r.D, at, haveAt)) && DsHhClaim(r, act) == UD.kHhNone;
                }
                catch (Exception x) { ShortcutLog("desimsave: switched-to repair threw " + x.GetType().Name); return false; }
            });
            foreach (ulong id in lost)
            {
                DsAddName(ref names, recs[id].D);
                string l = "desimsave: ERROR household member has no Sim in this save sim=" + DsName(recs[id].D);
                ShortcutLog(l); DiagLine(l);
            }
            return lost;
        }
        static int DsHhClaim(DsRec r, Household act)
        {
            SimDescription d = r.D;
            Sim c = d.CreatedSim;
            bool hb = HhbOn(), ours = hb ? DsPlayer(d) : d.Household == act;
            // before the reads that can throw: a throw means lost, and an NPC would get the household's refusal. SaveMake handles it
            if (hb && !ours && (c == null || c != PlumbBob.SelectedActor)) return UD.kHhNone;
            Lot home = DsHome(d);
            // with hhbodiless a member with no home lot is not skipped: it is repaired or the save says so
            bool skip = DsHhSkip(d, home, hb);
            return UD.HouseholdClaim(ours || (c != null && c == PlumbBob.SelectedActor), c != null && c == r.Old, DsDoomed(d), c != null, skip, false);
        }

        static bool HhbOn() { return ShortcutOn("hhbodiless"); }
        static string sHhbNames { get { return SaveRun.Cur.sHhbNames; } set { SaveRun.Cur.sHhbNames = value; } }   // household members the last DsBeforeSave could not put back
        static bool sHhbCopy { get { return SaveRun.Cur.sHhbCopy; } set { SaveRun.Cur.sHhbCopy = value; } }   // every one of them waits only for the copy of the old save
        static bool sHhbGame { get { return SaveRun.Cur.sHhbGame; } set { SaveRun.Cur.sHhbGame = value; } }   // this save is the player's own, so a copy of the old save counts
        static List<ulong> sRpWait { get { return SaveRun.Cur.sRpWait; } set { SaveRun.Cur.sRpWait = value; } }   // repairlostsim: Sims whose repair waits for that copy
        static string sRpNames { get { return SaveRun.Cur.sRpNames; } set { SaveRun.Cur.sRpNames = value; } }

        // hhbodiless: repair, then reset after the old save is copied, else lost (DsRefuse refuses, or warns where EA ignores a refusal)
        static List<ulong> HhbSave(Household act, Dictionary<ulong, DsRec> recs, ref string names)
        {
            List<ulong> lost = new List<ulong>();
            List<int> all = new List<int>();
            foreach (ulong one in recs.Keys)
            {
                ulong id = one;
                UD.SaveAsk copied = delegate { return sHhbGame && (sCn.CoveredStill(id, CloudedIc.Carry) || CnSureNow() && sCn.CopyIs(sCnName) && sCn.Recheck(ClearNpcCore.kClear, CloudedIc.Carry) == ClearNpcCore.kClear); };
                DsRec r = recs[id];
                SimDescription d = r.D;
                Lot home = null;
                try { home = DsHome(d); } catch (Exception) { }
                UD.SaveAct reset = null;
                if (home != null) reset = delegate (ulong x) { DsBuild(d, "reset", delegate { Sim s = d.Instantiate(home.EntryPoint()); if (s != null) s.SetObjectToReset(); }); };
                int o = UD.HouseholdFix(id, delegate (ulong x) { return DsHhClaim(r, act); }, delegate (ulong x) { Vector3 at; bool haveAt; if (!DsMake(d, 1) && !DsMake(d, 2, out at, out haveAt)) DsRepair(d, at, haveAt); }, reset, copied);
                all.Add(o);
                if (o == UD.kHbFine) continue;
                string name = DsName(d), l;
                if (o == UD.kHbRepaired || o == UD.kHbReset)
                {
                    try { if (sFt4Desc.ContainsKey(id)) { sFt4.Drop(id, sFt4Ops); DsCareer(id, d); } }
                    catch (Exception x) { ShortcutLog("hhbodiless: far record threw " + x.GetType().Name + " sim=" + name); }
                    l = "hhbodiless: " + (o == UD.kHbReset ? "reset" : "repaired") + " sim=" + name;
                    if (o == UD.kHbReset) SgNotice(name + " lost their body and was reset at home.");
                }
                else
                {
                    lost.Add(id);
                    DsAddName(ref names, d);
                    DsAddName(ref SaveRun.Cur.sHhbNames, d);
                    l = "hhbodiless: lost sim=" + name + " why=" + (o == UD.kHbNeedCopy ? "no copy of the old save yet" : home == null ? "no home lot" : "repair and reset failed");
                }
                ShortcutLog(l); DiagLine(l);
            }
            sHhbCopy = UD.HbCopy(all);
            return lost;
        }
        // never empty and never throws: a refusal must not get lost over a name
        static string DsName(SimDescription d) { try { string s = d.FullName; return string.IsNullOrEmpty(s) ? "?" : s; } catch (Exception) { return "?"; } }
        static void DsAddName(ref string names, SimDescription d) { names += (names.Length > 0 ? ", " : "") + DsName(d); }

        // G2: the save's scope answer (UD.SaveScope). Only for the ids of sDs / sFt4Desc, NPCs when we took them; every other site keeps IsPlayerDesc
        static int sDsNoActive;   // NPCs made in saves with no active household (counter kDsNoActive)
        const int kDsNoActive = 9363;
        static bool DsPlayer(SimDescription d)
        {
            try { return DsScope(d); }
            catch (Exception) { return true; }   // unreadable = unknown scope = household
        }
        static bool DsScope(SimDescription d) { return UD.SaveScope(Household.ActiveHousehold == null, d == null, d != null && d.Household == null, PlayerDescRead(d)); }   // throws when unreadable
        // our fade still runs: its destroy alarm would go into the file and take the Sim after the load
        static bool DsFades(SimDescription d) { DsRec r; return d != null && sDs.TryGetValue(d.SimDescriptionId, out r) && r.Old != null && d.CreatedSim == r.Old && !DsDoomed(d); }

        // UdRsDecide's rules without the clouded-home one; no home = EA's service / townie pool
        static int DsDecide(SimDescription d) { int why; return DsDecide(d, out why); }
        // why: when the save has no Sim for it, what stopped it (ClearNpcCore)
        static int DsDecide(SimDescription d, out int why)
        {
            why = ClearNpcCore.kScopeUnreadable;
            try
            {
                bool player = DsScope(d);
                why = ClearNpcCore.kReadThrew;
                Lot home = d == null ? null : DsHome(d);
                why = ClearNpcCore.kFadeStuck;
                if (!player && DsFades(d)) return UD.kRsUnsure;   // DsBeforeSave could not end it
                why = ClearNpcCore.kReadThrew;
                DsRec c;
                bool lost = d != null && sDs.TryGetValue(d.SimDescriptionId, out c) && c.Lost;
                return UD.SaveDecide(d == null || DsHasSim(d), player, home != null && UdAway(d, home), d != null && (!d.IsValidDescription || (d.IsDead && !d.IsPlayableGhost)),
                    FarSimT4Core.OddAtSave(lost, d != null && (home == null || d.AssignedRole != null || d.IsGenie || d.IsImaginaryFriend)));
            }
            catch (Exception) { return UD.kRsUnsure; }   // unreadable: not touched, and the save refuses (it may be an NPC we removed)
        }

        // try 1: footpath beside the home; later tries: the home's entry point (the Instantiate hook pages a clouded home in)
        static bool DsMake(SimDescription d, int attempt) { Vector3 spot; bool have; return DsMake(d, attempt, out spot, out have); }
        // have = a spot was found, spot = that one (DsRepair)
        static bool DsMake(SimDescription d, int attempt, out Vector3 spot, out bool have)
        {
            bool real = false;   // EA's Instantiate was reached with its lot in the world (ClearNpcCore.Tried)
            bool noSpot = false, haveAt = false;
            Vector3 at = Vector3.Zero;
            sNoYield++;
            try
            {
                Lot home = DsHome(d);
                if (home == null)
                {   // only a lost rebuild comes here (DsDecide): its last spot, never on a lot that is out
                    DsRec c;
                    if (!sDs.TryGetValue(d.SimDescriptionId, out c) || !c.HasAt) noSpot = true;
                    else
                    {
                        bool lotOut = CbOut(LotManager.GetLotAtPoint(c.At));
                        if (!FrbAt(d, c.At, !lotOut, "save", out at)) { if (lotOut) noSpot = true; else at = c.At; }
                    }
                }
                else if (attempt != 1) at = home.EntryPoint();   // the last try stays as it was: a save never fails over the view
                else if (!FrbAt(d, Vector3.Zero, false, "save", out at)) at = Service.GetPositionInRandomLot(home);
                haveAt = !noSpot;
            }
            catch (Exception x) { ShortcutLog("desimsave: make threw " + x.GetType().Name + " sim=" + DsName(d) + " try=" + attempt); }
            finally { sNoYield--; }
            spot = at; have = haveAt;
            if (noSpot) return false;   // no spot: not a try (ClearNpcCore.Tried)
            if (haveAt ? DsBuild(d, "try=" + attempt, delegate { real = CnReal(d, at); if (!DsTestFails(d)) d.Instantiate(at); }) : DsHasSim(d)) return true;
            sCn.Tried(d.SimDescriptionId, ClearNpcCore.kMakeFailed, real);
            return false;
        }

        // test only (queue repairlostsim-smoke-1223): the normal tries of one never-played NPC skip EA's Instantiate, so only DsRepair can build it.
        // Inert until reflect_call arms it; never a household, selected or unknown-scope Sim
        static bool sRpTest;
        static ulong sRpTestId;
        static int sRpTestSkips;
        static bool sRpNoRepair, sRpNoCopy;   // test faults: DsRepair fails for the picked NPC; the native copy is never armed
        static ClearNpcCore.Carry CnCarry()
        {
            if (!sRpNoCopy) return CloudedIc.Carry;
            return delegate(int op, uint lo, uint hi) { return op == 12 ? 0 : CloudedIc.Carry(op, lo, hi); };
        }
        static bool DsTestFails(SimDescription d)
        {
            if (!sRpTest) return false;
            if (ClearNpcCore.NeedsCopy(delegate(ulong i) { return CnScope(d); }, d.SimDescriptionId, delegate { return CnPast(d); })) return false;
            if (sRpTestId == 0) sRpTestId = d.SimDescriptionId;
            if (d.SimDescriptionId != sRpTestId) return false;
            sRpTestSkips++;
            return true;
        }

        public static string RepairLostSimTest(string op)
        {
            if (op == "arm" || op == "arm-off" || op == "arm-norepair" || op == "arm-nocopy" || op == "arm-nolist" || op == "arm-nonative")
            {
                sLsTest = op == "arm-nolist" ? 1 : op == "arm-nonative" ? 2 : 0;
                if (op == "arm-off") Instantiator.kRepairLostSim = false;   // control arm
                sRpTest = true; sRpTestId = 0; sRpTestSkips = 0;
                sRpNoRepair = op == "arm-norepair" || op == "arm-nocopy" || sLsTest != 0; sRpNoCopy = op == "arm-nocopy";
                return "repairtest: armed on=" + ShortcutOn("repairlostsim");
            }
            sRpTest = sRpNoRepair = sRpNoCopy = false; sLsTest = 0;   // any other op ends the fault: later saves and loads build normally
            SimDescription d = sRpTestId == 0 ? null : SimDescription.Find(sRpTestId);
            string l = "repairtest: skipped=" + sRpTestSkips + " picked=" + (sRpTestId != 0 ? 1 : 0) + " exists=" + (d != null && d.IsValidDescription && !d.IsDead && d.Household != null ? 1 : 0)
                + " body=" + (d != null && DsHasSim(d) ? 1 : 0) + " sim=" + (d == null ? "?" : DsName(d));
            ShortcutLog(l); DiagLine(l);
            return l;
        }

        // every valid outfit but the default one, Everyday first; no Supernatural
        static List<ResourceKey> DsOtherOutfits(SimDescription d)
        {
            List<ResourceKey> keys = new List<ResourceKey>();
            foreach (OutfitCategories cat in new OutfitCategories[] { OutfitCategories.Everyday, OutfitCategories.Formalwear, OutfitCategories.Athletic, OutfitCategories.Sleepwear, OutfitCategories.Swimwear, OutfitCategories.Outerwear })
                try
                {
                    for (int i = cat == OutfitCategories.Everyday ? 1 : 0; i < d.GetOutfitCount(cat); i++)
                    {
                        SimOutfit o = d.GetOutfit(cat, i);
                        if (o != null && o.IsValid) keys.Add(o.Key);
                    }
                }
                catch (Exception x) { ShortcutLog("desimsave: outfits threw " + x.GetType().Name + " sim=" + DsName(d)); }
            return keys;
        }

        // the Sim could not be rebuilt: repair what stops it (switch repairlostsim). Nothing is removed and no saved data is changed
        static bool DsRepair(SimDescription d, Vector3 at, bool haveAt)
        {
            if (!ShortcutOn("repairlostsim")) return false;
            if (sRpNoRepair && d.SimDescriptionId == sRpTestId) { string rl = "repairtest: repair failed on purpose sim=" + DsName(d); ShortcutLog(rl); DiagLine(rl); return false; }
            ClearNpcCore.ThrewFn threw = delegate(string step, Exception x) { ShortcutLog("desimsave: " + step + " threw " + x.GetType().Name + " sim=" + DsName(d)); };
            if (ClearNpcCore.NeedsCopy(delegate(ulong i) { return CnScope(d); }, d.SimDescriptionId, delegate { return CnPast(d); })
                && !(sHhbGame && (sCn.CoveredStill(d.SimDescriptionId, CloudedIc.Carry) || CnSureNow() && sCn.CopyThere(sCnName, CloudedIc.Carry))))
            {
                // waits for the copy only where one can come: the player's own save, and not one already known to have no old file
                bool wait = sHhbGame && !(sCn.CopyIs(sCnName) && !sCn.HasCopy);
                if (wait && !sRpWait.Contains(d.SimDescriptionId)) { sRpWait.Add(d.SimDescriptionId); DsAddName(ref SaveRun.Cur.sRpNames, d); }
                ShortcutLog("desimsave: no repair for sim=" + DsName(d) + " why=" + (wait ? "no copy of the old save yet" : sHhbGame ? "no old save to copy" : "travel or move save"));
                return false;
            }
            string what = "";
            // a leftover link to a destroyed body: EA's Instantiate hands that one back instead of building
            if (DsDoomed(d)) DsWait();
            if (!ClearNpcCore.NoBody(delegate { return DsHasSim(d); }, threw)) return false;
            Sim before = d.CreatedSim;
            bool stale = DsDoomed(d), cut = false;
            bool ok = ClearNpcCore.Repair(delegate
            {
                sNoYield++;
                try
                {
                    if (!haveAt)
                    {   // no spawn spot: by the lot corners of its home, else of the active home; never on a clouded lot
                        Lot lot = DsHome(d);
                        if (lot == null || CbOut(lot)) lot = Household.ActiveHousehold == null ? null : Household.ActiveHousehold.LotHome;
                        if (lot == null || CbOut(lot)) return false;
                        at = Service.GetPositionNearLotCorners(lot);
                        what += " spot";
                    }
                    if (CbOut(LotManager.GetLotAtPoint(at))) { what += " (lot is out)"; return false; }   // a try's own spot too
                    if (stale)
                    {   // its cleanup runs now, while the link is still its own (it unlinks whatever the description points at)
                        what += " link";
                        cut = true;
                        // through the proxy: it always drops the old Sim, so the engine's own later Dispose does nothing to the new link
                        try { if (before.Proxy != null) before.Proxy.Dispose(); else before.Dispose(); }
                        catch (Exception x) { ShortcutLog("desimsave: old body cleanup threw " + x.GetType().Name + " sim=" + DsName(d)); }
                        d.CreatedSim = null;
                    }
                    if (DsBuild(d, "repair", delegate { d.Instantiate(at); })) return true;
                    // EA destroys the new Sim when the visible outfit is invalid: build in another valid one. The description is not changed
                    foreach (ResourceKey key in DsOtherOutfits(d))
                    {
                        ResourceKey k = key;
                        if (!DsBuild(d, "repair outfit", delegate { d.Instantiate(at, k); })) continue;
                        what += " outfit";
                        return true;
                    }
                    return false;
                }
                finally { sNoYield--; }
            }, delegate
            {
                Sim s = d.CreatedSim;
                try { if (s != null && s != before) s.Destroy(); }   // a half-built one
                finally { d.CreatedSim = cut ? null : before; }   // never back to a disposed body, also when the destroy threw: the next save builds again
            }, threw);
            if (ok) try { d.CreatedSim.SetObjectToReset(); } catch (Exception x) { ShortcutLog("desimsave: reset threw " + x.GetType().Name + " sim=" + DsName(d)); }   // nothing running; the far record and claims end in the caller's success path
            string l = "desimsave: " + (ok ? "repaired" : "repair failed for") + " sim=" + DsName(d) + " reset=" + (what.Length > 0 ? what : "none");
            ShortcutLog(l); DiagLine(l);
            return ok;
        }

        // the far career's pay and level apply now: the normal hand-back pass waits out a save, so the write would miss them
        static void DsCareer(ulong id, SimDescription d)
        {
            FC.Rec r;
            if (!sFc.TryGetValue(id, out r) || !FcReflect()) return;
            Career c = d.Occupation as Career;
            int a = FC.ReattachRule(d.IsValidDescription, c != null && c == sFcJob[id] && c.CurLevel != null, FcPlayer(d), d.CreatedSim != null, FcHeld(id), FcOn(), r.Handed);
            if (a == FC.AHanded) r.Late = !FcSimReady(d);
            if (a != FC.AStay) FcReattach(id, a, FcNowH());
        }

        // a save step that threw: with no Sim removed or armed by us there is nothing to lose, so the save goes on; else SbRunOnce refuses
        static bool DsStepGoesOn(string step, Exception x)
        {
            if (!UD.SaveStepGoesOn(sDs.Count, sFt4Desc.Count, sUhTakes.Count, sDv.Ids.Count)) return false;
            ShortcutLog("desimsave: " + step + " threw " + x.GetType().Name + ", no claims: saving");
            return true;
        }

        // our own check threw. True = this save is refused; after one warning it is written
        static bool DsCheckThrew(string what, Exception x, bool household)
        {
            bool refuse = sLsFault.Threw(sCn.Broken != null, household);
            string l = "desimsave: " + what + " threw " + x.GetType().Name + (refuse ? "" : ", warned before: save goes on")
                + ": " + x.Message + " at " + (x.StackTrace ?? "?").Replace("\r", "").Replace("\n", " |");
            ShortcutLog(l); DiagLine(l);
            return refuse;
        }

        // the throw skipped these: without them the file can point at a dead body. What stays skipped only makes bodies (a missed Sim)
        static void DsThrowCleanup()
        {
            try { DhTick(true); } catch (Exception x) { ShortcutLog("desimrefs: save pass threw " + x.GetType().Name); }
            if (sUdStash.Loose > 0) try { sUdStash.Settle(sUdStashOps, true); } catch (Exception x) { ShortcutLog("desimsave: stash threw " + x.GetType().Name); }
            try { HeldSaveScan(); HeldSaveEnd(); } catch (Exception x) { ShortcutLog("heldrefs: cleanup threw " + x.GetType().Name); }
        }

        // returns the names still without a Sim (null = all made)
        static string DsBeforeSave(bool travel, string kind)
        {
            sDsResume.Clear();
            sDsBuilds.Late = false;
            sCnCopy = sCnAsk = sCnOver = false;
            sHhbNames = ""; sHhbCopy = sCnSureAsked = false;
            sRpNames = ""; sRpWait.Clear();
            sCnGo = false; sCnGoRes = 0; sCnWarn = null;
            sHhbGame = !travel && kind == CloudedSaveGuardCore.kGame && !sCarryRedo;
            sCn.Begin();
            sLsRefused = null; sLsWarn = null; sLsGo = false;   // LostSim.cs: no old list text on the returns before LsRecord
            sLsFault.Begin();
            if (sCn.Broken != null && !(travel || sSgMove || kind == CloudedSaveGuardCore.kHold)) return "?";   // a clear stopped halfway: EA ignores a refusal of the other kinds
            long t0 = CbNowUs();
            sDvFading.Clear();
            int placeholders = 0;
            // FS-16 placeholders (no clouding take): EA's own Rematerialize. EA's travel paths reach this with no other flush
            try { if (sFt4.Count > 0) { Ft4DropHomeLost(); placeholders = sFt4.Flush(sFt4Ops, true, sUhNoPh); } } catch (Exception) { sFt4.Errors++; sDsBuilds.Late = true; }   // G3 first: no body for an evicted household
            if (placeholders > 0) sDsBuilds.Late = true;   // the flush can leave a failed build
            // a fade still in flight: its destroy alarm is in the write (EA: AlwaysPersisted) and would remove the Sim after the load
            foreach (KeyValuePair<ulong, DsRec> e in new Dictionary<ulong, DsRec>(sDs))
                try
                {
                    Sim s = e.Value.Old;
                    if (s == null || e.Value.D.CreatedSim != s || DsPlayer(e.Value.D)) continue;   // G2: s is this description's Sim, so DsPlayer covers UdPlayer(s)
                    sDvFading.Add(e.Key);
                    if (!DsDoomed(e.Value.D)) s.Destroy();
                    AlarmManager.Global.OnDispose(s);   // EA's own cleanup, run again by its Dispose: the fade alarm is never in the file
                }
                catch (Exception) { }
            string names = "";
            List<ulong> hhLost = new List<ulong>();
            try { DsHouseholdSave(false, ref names); } catch (Exception) { }   // F-D: a switched-to member that still fades ends with them
            // sFt4Desc: a far take made just before this save (ScnSaveFlush) must not use up try 1 of a travel save, which cannot be refused
            // Instantiate returns a CreatedSim that is not disposed yet, so the remake needs the drain. Still doomed after this = refused, never silent
            for (int k = 0; k < 3 && (new List<DsRec>(sDs.Values).Exists(r => DsDoomed(r.D)) || new List<SimDescription>(sFt4Desc.Values).Exists(DsDoomed)); k++)
                try { if (!CanYield()) break; using (SaveRun.Yield()) Simulator.Sleep(0); } catch (Exception) { break; }
            try { DhTick(true); } catch (Exception x) { ShortcutLog("desimrefs: save pass threw " + x.GetType().Name); }   // S1: the bodies just ended let go of their dead references before the write (budget: DH.SaveStep); before SaveMake, and it reads the old Sim object only
            try { UhTick(); }   // a far take whose Sim just went becomes a far record (its car with it)
            catch (Exception x) { if (!DsStepGoesOn("UhTick", x)) throw; }
            bool hhThrew = false;   // then who is lost is not known: refused once for that (DsCheckThrew), then as if nobody of the household was
            try { hhLost = DsHouseholdSave(true, ref names); }   // F-D: after the drain
            catch (Exception x) { if (DsCheckThrew("switched-to save pass", x, true)) { names = "?"; hhThrew = true; } }
            if (sUdStash.Loose > 0) try { sUdStash.Settle(sUdStashOps, true); } catch (Exception) { }   // no item outside an inventory in the file
            try { HeldSaveScan(); }   // before DvBeforeSave: a giver or father needs its body in the file
            catch (Exception x) { if (!DsStepGoesOn("HeldSaveScan", x)) throw; }
            Dictionary<ulong, SimDescription> desc = new Dictionary<ulong, SimDescription>();
            foreach (KeyValuePair<ulong, SimDescription> e in sFt4Desc) desc[e.Key] = e.Value;
            List<ulong> far = new List<ulong>(desc.Keys), gone = new List<ulong>(sDs.Keys);
            foreach (KeyValuePair<ulong, DsRec> e in sDs) desc[e.Key] = e.Value.D;
            List<ulong> all = new List<ulong>(desc.Keys);
            bool direct = DvOn(travel);
            try { DvBeforeSave(travel, all, desc); }   // kDirectSimSave: an armed NPC needs no Sim in the file
            catch (Exception x) { if (!DsStepGoesOn("DvBeforeSave", x)) throw; }
            // a save that arms nothing makes every Sim, also one a save underneath armed (DvRecheck then drops that alarm)
            if (direct) far.RemoveAll(delegate(ulong id) { return sDv.Ids.Contains(id); });
            if (direct) gone.RemoveAll(delegate(ulong id) { return sDv.Ids.Contains(id); });
            Dictionary<ulong, int> why = new Dictionary<ulong, int>();
            UD.SaveRule rule = delegate (ulong id) { int w, r = DsDecide(desc[id], out w); why[id] = r == UD.kRsYes ? ClearNpcCore.kMakeFailed : w; return r; };
            UD.SaveTry make = delegate (ulong id, int attempt)
            {
                SimDescription d = desc[id];
                DsRec r = new DsRec(); r.D = d; r.Far = sFt4Desc.ContainsKey(id); r.HasAt = sFt4Pos.TryGetValue(id, out r.At);
                Vector3 at; bool haveAt;
                if (!DsMake(d, attempt, out at, out haveAt) && !(CnPageIn(d) && DsMake(d, attempt, out at, out haveAt))   // a try with its lot out is made again with the lot in
                    && !(attempt == 2 && DsRepair(d, at, haveAt))) return false;   // only after the normal tries
                sFt4.Drop(id, sFt4Ops);   // the record ends, its car goes to the new Sim
                try { DsCareer(id, d); } catch (Exception x) { ShortcutLog("desimsave: career threw " + x.GetType().Name + " sim=" + DsName(d)); }
                r.Old = d.CreatedSim; sDsResume[id] = r;
                return true;
            };
            UD.SaveCount n = UD.SaveMake(far, gone, rule, make);
            // EA ignores a refusal of these: a trip is never blocked. UdReinstate at the home world's load is the last repair
            if (travel || sSgMove || kind == CloudedSaveGuardCore.kHold)
            {
                List<ulong> again = new List<ulong>(hhLost);
                foreach (ulong id in n.Lost) if (!again.Contains(id) && rule(id) == UD.kRsYes) again.Add(id);
                again.RemoveAll(delegate (ulong id) { return !desc.ContainsKey(id); });
                List<ulong> built = UD.SaveRounds(again, delegate
                {
                    try { if (!CanYield()) return false; using (SaveRun.Yield()) Simulator.Sleep(0); return true; }
                    catch (Exception) { return false; }
                }, make);
                if (built.Count > 0)
                {
                    n.Lost.RemoveAll(built.Contains); n.Left = n.Lost.Count;
                    if (hhLost.RemoveAll(built.Contains) > 0)
                    {
                        bool hbn = sHhbNames.Length > 0;
                        names = sHhbNames = "";
                        foreach (ulong id in hhLost) { SimDescription d; if (!desc.TryGetValue(id, out d)) continue; DsAddName(ref names, d); if (hbn) DsAddName(ref sHhbNames, d); }
                    }
                    string more = "desimsave: built in a later round n=" + built.Count + " kind=" + kind;
                    ShortcutLog(more); DiagLine(more);
                }
            }
            bool hh = names.Length > 0 || hhLost.Count > 0;
            sCnNamed = hhLost.Count + n.Lost.FindAll(delegate(ulong id) { return !hhLost.Contains(id); }).Count;   // a save that clears some shows no number
            if (!travel && kind == CloudedSaveGuardCore.kGame && !sCarryRedo && CnOn()) sCnCopy = CnPlan(hh, n.Lost, why, desc);   // a cleared NPC leaves n.Lost
            if (sHhbCopy && sHhbGame && CnSureNow()) sCnCopy = true;   // hhbodiless: the old save is copied now, the next save resets
            if (sRpWait.Count > 0 && CnSureNow()) sCnCopy = true;   // repairlostsim: the next save repairs
            // repairlostsim, Rodney 2026-12-23: any lost Sim, household too: refused once with a copy of the old save, later saves go on. One copy per lost Sim
            if (!travel && kind == CloudedSaveGuardCore.kGame && ShortcutOn("repairlostsim"))
            {
                List<ulong> lost = new List<ulong>(n.Lost);
                foreach (ulong id in hhLost) if (!lost.Contains(id)) lost.Add(id);
                sCn.Keep(lost);
                if (!hhThrew && sCn.Broken == null && lost.Count > 0 && (sCn.AllCovered(lost) || CnSureNow()))
                {
                    if (sCn.AllWarned(lost)) { sCnGo = true; sCnCopy = false; sCnLostNow = lost; }
                    else if (sHhbGame) { sCnWarn = lost; sCnCopy = true; }
                }
            }
            foreach (ulong id in n.Lost) if (!hhLost.Contains(id)) DsAddName(ref names, desc[id]);
            // LostSim.cs. A refusal for the list beats "warned before, go on"; a throw is a list not written
            bool canRefuse = !travel && !sSgMove && kind != CloudedSaveGuardCore.kHold;
            string listRisk = null;
            try { sLsFault.NoteHousehold(LsRecordThrown); }
            catch (Exception x) { ShortcutLog("lostsim: household record threw " + x.GetType().Name); }
            try { listRisk = LsRecord(hhLost, n.Lost, desc, canRefuse); }
            catch (Exception x)
            {
                ShortcutLog("lostsim: record threw " + x.GetType().Name);
                // household, earlier listed or unknown scope; an NPC that cannot be read counts
                List<ulong> risk = new List<ulong>(hhLost);
                risk.AddRange(sLsNames.Keys);
                risk.AddRange(n.Lost.FindAll(delegate (ulong id) { try { return !desc.ContainsKey(id) || LsHousehold(id, desc[id]); } catch (Exception) { return true; } }));
                if (canRefuse && risk.Count > 0)
                {   // no native: once here too, never for ever
                    bool noNative = sLsTest == 2 || !CbLive();
                    if (noNative && LostSimCore.GoesOn(sLsWarned, risk)) sLsGo = true;
                    else
                    {
                        if (noNative) sLsWarn = risk;
                        listRisk = sLsRefused = LostSimCore.Names(risk, delegate (ulong id)
                        {   // everyone marked warned is named
                            SimDescription d; string s;
                            return desc.TryGetValue(id, out d) ? DsName(d) : sLsNames.TryGetValue(id, out s) ? s : id.ToString();
                        });
                    }
                }
            }
            if (listRisk != null) { sCnGo = false; sCnWarn = null; if (names.Length == 0) names = listRisk; }
            if (sLsWarn != null) sCnCopy = false;   // no native: the copy path would refuse without ever counting as told
            if (sLsGo && !hhThrew) { names = ""; sCnCopy = sCnGo = false; sCnWarn = null; }   // warned before: written
            // Rodney 2026-12-22: an unreadable NPC never blocks saves. Clearing it needs the native's safety copy, so without it the save is written.
            // With the ASI absent this cannot fire: the played store is never ready, so LsHousehold is true for every Sim
            if (listRisk == null && LostSimCore.NpcGoesOn(sLsTest == 2 || !CbLive(), canRefuse, hh || hhThrew, n.Lost, delegate (ulong id) { return LsHousehold(id, desc[id]); }))
            {
                names = ""; sCnCopy = sCnGo = false; sCnWarn = null;
                LsLog("clearnpc: no native, cannot clear, saved with NPCs without a body n=" + n.Lost.Count);
            }
            if (sLsFault.Fault) { sCnCopy = sCnGo = false; sCnWarn = null; }   // the fault warning first; the other warnings stay unsaid and come next save
            if (names.Length == 0 || travel || sCnGo) HeldSaveEnd();   // a refused save writes nothing: nothing to clean
            if (far.Count + gone.Count > 0) Ft4Counters();
            bool noActive = false;
            try { noActive = Household.ActiveHousehold == null; } catch (Exception) { }
            if (noActive) { sDsNoActive += n.Made; PatchCounters()[kDsNoActive] = sDsNoActive; }
            string l = "desimsave: held " + n.Held + " made " + n.Made + " refused " + n.Refused + " simless-by-us " + n.Left + " kind=" + kind + " placeholders-left=" + placeholders
                + " not-ours scope=" + n.Skip[UD.kRsScope] + " away=" + n.Skip[UD.kRsAway] + " dead=" + n.Skip[UD.kRsDead] + " odd=" + n.Skip[UD.kRsOdd] + " ms=" + ((CbNowUs() - t0) / 1000.0).ToString("F1") + (noActive ? " no-active-household=1" : "")
                + (hhLost.Count + n.Skip[UD.kRsUnsure] > 0 ? " household-lost=" + hhLost.Count + " unsure=" + n.Skip[UD.kRsUnsure] : "");   // appended: older regexes still match
            ShortcutLog(l); DiagLine(l);
            if (direct)
            {
                l = "directsave: held " + sDv.Held + " direct " + sDv.Ids.Count + " fallback " + n.Held + " refused " + n.Left + " ms " + ((CbNowUs() - t0) / 1000.0).ToString("F1");
                ShortcutLog(l); DiagLine(l);
                l = "directsave: why";
                for (int w = 1; w < DirectSaveCore.kWhy; w++) l += " " + DirectSaveCore.kWhyName[w] + "=" + sDv.Why[w];
                ShortcutLog(l); DiagLine(l);
            }
            return names.Length == 0 ? null : names;
        }

        static bool sCnGo { get { return SaveRun.Cur.sCnGo; } set { SaveRun.Cur.sCnGo = value; } }   // this save is written although an NPC is lost (warned before)
        static int sCnGoRes { get { return SaveRun.Cur.sCnGoRes; } set { SaveRun.Cur.sCnGoRes = value; } }   // GoRun's answer; 0 = it did not run
        static List<ulong> sCnWarn { get { return SaveRun.Cur.sCnWarn; } set { SaveRun.Cur.sCnWarn = value; } }   // refused once now: warned after the player was told
        static List<ulong> sCnLostNow { get { return SaveRun.Cur.sCnLostNow; } set { SaveRun.Cur.sCnLostNow = value; } }   // who the go-on save is written without

        // ask: the text may say that the next save removes the NPCs
        static string DsRefuseText(string names, bool ask)
        {
            if (sLsFault.Fault) return LostSimCore.kCheckFailed;
            if (sLsRefused != null) return sLsWarn != null ? LostSimCore.WarnText(sLsRefused) : LostSimCore.RefuseText(sLsRefused);
            if (sCn.Broken != null) return ClearNpcCore.BrokenText();
            if (sCnWarn != null || sCnGo) return ClearNpcCore.OnceText(names, sCnAsk, sCn.HasCopy, CnFileThere());
            // before the household text: a member with no home counts as lost there
            if (sRpWait.Count > 0) return ClearNpcCore.RepairText(sRpNames, sCnAsk && sCn.HasCopy, sRpWait.Count == sCnNamed, CnFileThere());
            if (sHhbNames.Length > 0) return sCnAsk ? UD.HbAskText(sHhbNames, sCn.HasCopy) : UD.HbRefuseText(sHhbNames, CnFileThere());
            return sCn.RefuseText(sCnOver, sCnNamed, names, ask, CnOn());
        }

        // refused save: EA's travel ignores the result and leaves the world, so only a game save can be refused
        static bool DsRefuse(bool travel, string names)
        {
            string l = "desimsave: " + (travel ? "TRAVEL save written with" : "save REFUSED,") + " no Sim for " + names;
            ShortcutLog(l); DiagLine(l);
            if (!UD.SaveRefuses(travel, names != null))
            {
                string w = sLsFault.WrittenNotice();
                if (w != null) SgNotice(w);
                if (CloudedSaveGuardCore.TargetGone && sSgMove && names != null) SgNotice(CloudedSaveGuardCore.GoneSims(names));
                else if (sHhbNames.Length > 0) SgNotice(UD.HbWarnText(sHhbNames));
                return false;
            }
            bool ask = !sLsFault.Fault && sLsRefused == null && sCn.Broken == null && sHhbNames.Length == 0 && sCnAsk && !ShortcutOn("repairlostsim");
            bool shown = false;
            int saves = SaveRun.Saves;
            try
            {
                if (ModalDialog.EnableModalDialogs)   // EA's Show does nothing without it
                {
                    using (SaveRun.Yield()) SimpleMessageDialog.Show("Save not written", DsRefuseText(names, ask), ModalDialog.PauseMode.PauseSimulator);   // waits: another save can run
                    shown = true;
                }
            }
            catch (Exception x) { ShortcutLog("desimsave: refusal dialog threw " + x.GetType().Name); }
            if (shown) { if (ask && saves == SaveRun.Saves) sCn.Tell(); }   // only now may the next save clear them; a save under the dialog may have added Sims not shown
            else SgNotice(DsRefuseText(names, false));   // a notice does not count as told, so it must not say that the next save removes them
            if (sLsFault.Fault) { sLsFault.Told(); return true; }   // dialog or notice: the player was told
            if (sLsWarn != null) foreach (ulong id in sLsWarn) sLsWarned[id] = true;   // dialog or notice: the player was told
            if (sCnWarn != null && sCnAsk) sCn.Warn(sCnWarn);   // nothing is removed, so a notice is enough (dialogs can be off)
            return true;
        }

        // once a frame (UdTick), after a game save: the NPCs made for it go far again if unseen; the home stays out
        static void DsResumeTick()
        {
            DsWatchTick(!sSaveBarrier && !SaveInProgress() && GameStates.IsLiveState);   // before the queue below compares the links
            if (sDsResume.Count == 0 || sSaveBarrier || SaveInProgress() || !GameStates.IsLiveState) return;
            List<KeyValuePair<ulong, DsRec>> l = new List<KeyValuePair<ulong, DsRec>>(sDsResume);
            sDsResume.Clear();
            int n = 0;
            foreach (KeyValuePair<ulong, DsRec> e in l)
                try
                {
                    DsRec r = e.Value;
                    Sim s = r.D.CreatedSim;
                    Lot home = DsHome(r.D);
                    bool ours = s != null && s == r.Old && !s.HasBeenDestroyed && home != null;
                    if (!UD.SaveResume(ours, UdPlayer(s), ours && !TownieUnseen(s, null), r.Far, ours && CbIndex(home.LotId) >= 0)) continue;
                    UdHandOff(s, home, "recloud"); n++;
                    if (r.HasAt) foreach (UhTake t in sUhTakes) if (t.S == s) t.At = r.At;   // its old spot, not the footpath
                }
                catch (Exception) { }
            UdLog("desimsave: resumed " + n + " of " + l.Count);
        }
    }
}
