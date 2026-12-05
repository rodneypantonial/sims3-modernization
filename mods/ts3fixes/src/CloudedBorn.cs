using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.RealEstate;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.UI;

namespace Ts3Fixes
{
    // Internal calls of ts3native clouded.cpp ([Clouded] Born, docs/370 P2). u64 lot ids as (low, high). Call none of them
    // before viewer code 38 answers 1 (CloudedNative is registered then).
    public static class CloudedNative
    {
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int Version();
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int Count();
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern ulong Id(int i);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern uint Expect(uint lo, uint hi, int what);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int PageIn(uint lo, uint hi);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int Done(uint lo, uint hi, int rc, int censusOk);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int Mark(int op, uint lo, uint hi, uint count, uint census, uint worth, uint flags);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void Clock(uint gLo, uint gHi, uint tLo, uint tHi);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int Open(string world, uint gLo, uint gHi, uint tLo, uint tHi);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int Quit();
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int LotCount(uint lo, uint hi);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void Log(string line);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern uint ListRow(uint lo, uint hi, int what);   // skip-list row (0 count, 1 census, 2 worth, 3 flags); ~0 = none
        // re-cloud (docs/370 §36, CloudedRecloud.cs): page-out begin (0 ok, -1..-8 refused, <= -9 fail, -99 fault), write
        // (0 ok, -20 cycle not ended, -99 fault), abort, lot vector object by index, imposter byte (0 save, 1 restore),
        // row state (-1 no row, else flags: 8 page row, 16 same)
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int OutBegin(uint lo, uint hi);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int OutWrite(int objectCount, uint census, int same);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int OutAbort();
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern ulong LotObject(uint lo, uint hi, int index);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int Imposter(uint lo, uint hi, int op);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int PagedState(uint lo, uint hi);
    }

    // cloudedborn (docs/370 P2 managed half; tuning kCloudedBorn, vacant homes later only with kCloudedVacant; both off).
    // - Mark: after a first-visit load (a new game from a .world file) with no born set, the skip list of the world file:
    //   every lot CloudedCore.Decide finds cloudable on its lot facts (household, camera and active-lot facts are decided
    //   live at each load), with its vanilla object count, class census and worth. The next new game on that world file
    //   skips those lots at load (native), and this file pages them back in.
    // - Live: once a second every born lot is re-decided on live facts; a must-load lot (household home / property / near,
    //   active, a Sim on it or referring to it, a role / situation / service, camera near, unknown scope, no active
    //   household) pages in at once, one per frame. Unknown scope counts as household.
    // - Fill: the rest page in nearest the camera first, only in live mode, unpaused, and only from a light tick's slack
    //   (CloudedCore.SlackStep: 33 ms target, 8 ms cap per tick, nothing in heavy ticks).
    // - First (Rodney 2026-12-04: real estate, move-in and Edit Town force a lot to load first): Edit Town pages every born
    //   lot in, Play Flow every vacant one; pre-hooks page in before EA reads the lot: Lot.MoveIn (any move-in, player or
    //   NPC), LotManager.SelectRandomLotForNPCMoveIn (the NPC pick: its predicates read beds and worth), RealEstateManager
    //   .ChooseLot (purchase prices), MovingDialog.Show (the player's move dialog lists lots with prices).
    // - Every page-in: Done at once; once the objects finished script init (next simulate pass, docs/370 §14) EnsureLotObjects,
    //   Recompute as Atlas, and the census check (native object count, class census, worth vs the mark).
    // The born set lives in ts3native (skip list, save manifest sidecar; never inside the .sims3). With born lots present the
    // fill runs whatever the switch says: a lot is never left empty. Counters [1952] marks, [1953] page-ins ok, [1954]
    // page-ins failed, [1955] refills, [1956] forced-first loads (real estate, move-in, Edit Town, Play Flow), [1957]
    // manifests read, [1958] unknown-scope page-ins, [1959] census differs, [1960] situations created on a pending lot (docs/370 12.3),
    // [1961] EnsureLotObjects placeholders removed before a page-in (docs/370 §13).
    public static partial class Fixes
    {
        static bool sCbNative, sCbChecked;
        static int sCbTaskEp = -1;   // the world epoch the live clouded task serves (-1 none)
        static bool sCbHold;   // harness "hold": no background fill until the world ends (save mid-fill test); must-loads still run
        static int sCbEpoch;
        static double sCbBank;
        static readonly Dictionary<ulong, long> sCbBackoff = new Dictionary<ulong, long>();   // lot -> retry time (us)
        static readonly Dictionary<ulong, int> sCbFails = new Dictionary<ulong, int>();
        static readonly Dictionary<ulong, int[]> sCbSettle = new Dictionary<ulong, int[]>();   // lot -> {uncounted settle tries, first lag kind} (docs/370 §43)
        static readonly List<KeyValuePair<ulong, int>> sCbMust = new List<KeyValuePair<ulong, int>>();   // lot, must-load reason
        static long sCbNow, sCbNextScan;
        static bool sCbMarkPending;   // world loaded with no list: mark after EA's WorldBuilderData.StartupComplete (docs/370 §28)
        static uint sCbLastUs;

        static bool CbVacantOn() { return ShortcutOn("cloudedborn") && Instantiator.kCloudedVacant; }

        static void ApplyCloudedBorn()
        {
            World.OnWorldLoadFinishedEventHandler -= CbWorldLoaded;
            World.OnWorldLoadFinishedEventHandler += CbWorldLoaded;
            World.OnWorldQuitEventHandler -= CbWorldQuit;
            World.OnWorldQuitEventHandler += CbWorldQuit;
            Patch(typeof(Lot), "MoveIn", new Type[] { typeof(Household), typeof(bool) }, typeof(CbLotHook), "MoveInHook", "MoveInOrig");
            Patch(typeof(LotManager), "SelectRandomLotForNPCMoveIn", typeof(CbHooks), "NpcPickHook", "NpcPickOrig");
            Patch(typeof(RealEstateManager), "ChooseLot", typeof(CbHooks), "ChooseLotHook", "ChooseLotOrig");
            Patch(typeof(Sims3.Gameplay.UI.MovingDialog), "Show", typeof(CbHooks), "MovingShowHook", "MovingShowOrig");
            Patch(typeof(Sims3.Gameplay.WorldBuilderUtil.WorldBuilderData), "StartupComplete", typeof(CbHooks), "WbCompleteHook", "WbCompleteOrig");
        }

        // native first: CloudedNative is registered only when [Clouded] Born=1 went live
        static bool CbLive()
        {
            if (!sCbChecked) { sCbChecked = true; try { sCbNative = ViewerSend(38, 0) && CloudedNative.Version() >= 1; } catch (Exception) { sCbNative = false; } }
            return sCbNative;
        }

        static int CbCount() { try { return CbLive() ? CloudedNative.Count() : -1; } catch (Exception) { return -1; } }
        static uint Lo(ulong v) { return (uint)v; }
        static uint Hi(ulong v) { return (uint)(v >> 32); }

        static void CbClock()
        {
            ulong g = 0; long t = 0;
            try { g = LoadSaveManager.GetCurrentGameGuid(); t = SimClock.CurrentTicks; } catch (Exception) { }
            CloudedNative.Clock(Lo(g), Hi(g), Lo((ulong)t), Hi((ulong)t));
        }

        static void CbWorldLoaded(object sender, EventArgs e)
        {
            sCbChecked = false;
            RcWorldLoaded();   // re-cloud (CloudedRecloud.cs): this world's state starts empty
            if (!CbLive()) return;
            sCbEpoch++; sCbHold = false; sCbBank = 0; sCbBackoff.Clear(); sCbFails.Clear(); sCbSettle.Clear(); sCbMust.Clear(); sCbSeenSit.Clear(); sCbChecks.Clear(); sCbKept.Clear(); sCbHidden.Clear(); sCbArch.Clear(); sCbNextScan = 0; UdReset();
            int n = -1;
            try
            {
                ulong g = LoadSaveManager.GetCurrentGameGuid(); long t = SimClock.CurrentTicks;
                n = CloudedNative.Open(GameUtils.GetCurrentWorld().ToString(), Lo(g), Hi(g), Lo((ulong)t), Hi((ulong)t));
                if (n > 0 && !GameStates.IsNewGame) PatchCounters()[1957]++;
                // docs/370 §28: this event runs before InWorldState.Startup's PostWorldInitializers (EA's ToInWorldState queues the
                // state change from it), so HasData is not known yet; the mark runs at the end of WorldBuilderData.StartupComplete
                sCbMarkPending = n == 0 && ShortcutOn("cloudedborn");
            }
            catch (Exception x) { ShortcutLog("cloudedborn: world load threw " + x.GetType().Name + ": " + x.Message); }
            string wl = "cloudedborn: world " + GameUtils.GetCurrentWorld() + " born lots " + n + " switch " + ShortcutOn("cloudedborn") + " vacant " + CbVacantOn();
            ShortcutLog(wl);
            DiagLine(wl);  // ts3native.log (the ring keeps 40 lines)
            CbEnsureTask();
        }

        // one task per world epoch; also called when a harness re-cloud is queued (a task that ended must not strand it)
        static bool CbEnsureTask()
        {
            if (!RecloudCore.TaskNeeded(sCbTaskEp, sCbEpoch, CbLive())) return sCbTaskEp == sCbEpoch;
            sCbTaskEp = sCbEpoch;
            Simulator.AddObject(new CbTask(sCbEpoch));   // R3 (docs/370 §40): the epoch is fixed at creation
            return true;
        }

        static void CbWorldQuit(object sender, EventArgs e)
        {
            sCbEpoch++; sCbHold = false; sCbWbData = -1; sCbMarkPending = false; UdReset();
            RcWorldQuit();
            if (!CbLive()) return;
            try { CloudedNative.Quit(); } catch (Exception) { }
            sCbMust.Clear(); sCbSeenSit.Clear(); sCbChecks.Clear();
        }

        // the skip list of this world file (native refuses a save load: no world-file source)
        static void CbMark()
        {
            Lot first = null;
            foreach (Lot l in LotManager.AllLots) if (l != null && !l.IsWorldLot) { first = l; break; }
            if (first == null || CloudedNative.Mark(0, Lo(first.LotId), Hi(first.LotId), 0, 0, 0, 0) != 0) return;
            sCbMarkClasses.Clear();
            Lot active = LotManager.ActiveLot;
            Vector3 cam = CameraController.GetTarget();
            Sim[] sims = Sims3.Gameplay.Queries.GetObjects<Sim>();
            bool refsKnown, scriptKnown;
            Dictionary<ulong, bool> refs = CldSimRefs(sims, out refsKnown), scriptRefs = CldScriptRefs(out scriptKnown);
            bool future = GameUtils.IsFutureWorld(), vacantOn = CbVacantOn();
            // docs/370 §27 replays: world-builder data only when this load's StartupComplete was seen (its HasData goes into each
            // row, flag 8); ObjectSpawner only where its world-start statics are no-ops (no vacation pre-spawn, no warnings)
            bool wbKnown = sCbWbData >= 0 && !Sims3.SimIFace.Environment.HasEditInGameModeSwitch;
            bool spawnerQuiet = !future && !GameUtils.IsOnVacation() && !Sims3.Gameplay.Abstracts.ObjectSpawner.EnableSpawnerWarnings;
            uint wbFlag = wbKnown && sCbWbData == 1 ? CloudedCore.kFlagWbData : 0u;
            string rl = "cloudedborn: mark replays world-builder data " + (wbKnown ? (sCbWbData == 1 ? "yes" : "none in world") : "unknown (pin kept)") + ", spawner " + (spawnerQuiet ? "quiet" : "pin kept");
            ShortcutLog(rl);
            DiagLine(rl);  // ts3native.log: the queue read-back (rerun2 had it only in the 40-line ring)
            int added = 0, noCount = 0, ensureOnly = 0;
            int[] why = new int[CloudedCore.kReasonCount];
            Dictionary<string, int> pins = new Dictionary<string, int>();
            // every failing rule per refused lot (rerun4 named only the first): lots failing each rule, lots holding each pin
            // class, lots refused by one rule only (the next blocker to lift); per-lot lines capped, Verbose=0-safe
            int[] ruleLots = new int[CloudedCore.kReasonCount];
            Dictionary<string, int> pinLots = new Dictionary<string, int>(), sole = new Dictionary<string, int>();
            int lines = 0;
            foreach (Lot lot in LotManager.AllLots)
            {
                if (lot == null) continue;
                try
                {
                    CloudedCore.LotFacts f = new CloudedCore.LotFacts();
                    sCldAllPins = true;
                    sCldLiftWb = wbKnown ? 1 : 0; sCldLiftSpawner = spawnerQuiet ? 1 : 0;
                    try { CldFacts(f, lot, null, active, cam, sims, refs, refsKnown, future); } finally { sCldAllPins = false; sCldLiftWb = sCldLiftSpawner = -1; }
                    CloudedCore.MarkFacts(f);
                    CldScriptFact(f, lot, scriptRefs, scriptKnown);
                    // docs/370 §42: NPC homes mark too; their Sims are cleared live by UnloadDesim (household decided live, rules 3-5)
                    if (UdOn()) f.DesimClear = CloudedCore.kYes;
                    int r = CloudedCore.Decide(f, vacantOn);
                    if (r >= 0 && r < why.Length) why[r]++;
                    if (r != CloudedCore.kCloudable && r != CloudedCore.kWorldLot) CbRefusedLot(lot, f, vacantOn, ruleLots, pinLots, sole, ref lines);
                    if (r == CloudedCore.kPinned) { int k; pins.TryGetValue(f.PinnedObject, out k); pins[f.PinnedObject] = k + 1; }
                    if (r != CloudedCore.kCloudable) continue;
                    bool vacant = CloudedCore.Decide(f, false) != CloudedCore.kCloudable;
                    int count = CloudedNative.LotCount(Lo(lot.LotId), Hi(lot.LotId));
                    if (count <= 0) { noCount++; continue; }
                    // rerun5: 12 of 18 marked lots held only Mailbox + TrashcanOutside, which EnsureLotObjects recreates on the skipped lot
                    // ponds too (rerun8): EA makes LotPond from the lot's terrain, also on a skipped lot
                    if (CloudedCore.WorldContentOnly(count, CbEnsureObjects(lot).Count, CbPonds(lot).Count)) { ensureOnly++; continue; }
                    // recorded without the random fruit (docs/370 §16): the check compares what every vanilla load gives
                    CbLotState st = CbState(lot, lot.LotId);
                    if (CloudedNative.Mark(1, Lo(lot.LotId), Hi(lot.LotId), (uint)st.Count, st.Census, st.Worth, (vacant ? 2u : 0u) | wbFlag) > 0)
                    {
                        added++;
                        sCbMarkClasses[lot.LotId] = st.Classes;
                        if (added <= kCbRefusedLines) DiagLine("cloudedborn: marked lot=0x" + lot.LotId.ToString("X16") + " objects=" + st.Count + " random=" + st.Rand + " classes " + CloudedCore.ClassList(st.Classes));
                    }
                }
                catch (Exception x) { ShortcutLog("cloudedborn: mark lot 0x" + lot.LotId.ToString("X16") + " threw " + x.GetType().Name + " (stays loaded)"); }
            }
            if (CloudedNative.Mark(2, 0, 0, 0, 0, 0, 0) >= 0) PatchCounters()[1952]++;
            // why the other lots stay loaded (rerun3 marked 0 with no reason logged): Decide reasons, pins by class, no native count
            string mix = "";
            for (int i = 0; i < why.Length; i++) if (why[i] > 0 && i != CloudedCore.kCloudable) mix += (mix.Length > 0 ? ", " : "") + CloudedCore.Name(i) + " " + why[i];
            foreach (KeyValuePair<string, int> p in pins) mix += "; pin " + p.Key + " " + p.Value;
            string bl = "cloudedborn: mark blockers world " + GameUtils.GetCurrentWorld() + " (every failing rule, lots) ";
            for (int i = 1; i < ruleLots.Length; i++) if (ruleLots[i] > 0) bl += CloudedCore.Name(i) + " " + ruleLots[i] + ", ";
            bl += "| pin classes: " + CbTop(pinLots, 16) + "| sole blocker: " + CbTop(sole, 12);
            ShortcutLog(bl);
            foreach (string p in CloudedCore.DiagPieces(bl, CloudedCore.kDiagMax)) DiagLine(p);
            string ml = "cloudedborn: mark world " + GameUtils.GetCurrentWorld() + " lots " + added + " vacant-later " + vacantOn + " no-count " + noCount + " ensure-only " + ensureOnly + " refused: " + mix;
            ShortcutLog(ml);
            foreach (string p in CloudedCore.DiagPieces(ml, CloudedCore.kDiagMax)) DiagLine(p);
        }

        // docs/370 §37: every clouded diag line goes out whole, split in "+ " pieces of at most 470 (DiagLine keeps 470)
        static void CbDiag(string s) { foreach (string p in CloudedCore.DiagPieces(s, CloudedCore.kDiagMax)) DiagLine(p); }

        static string CbTop(Dictionary<string, int> d, int max)
        {
            List<KeyValuePair<string, int>> l = new List<KeyValuePair<string, int>>(d);
            l.Sort(delegate(KeyValuePair<string, int> a, KeyValuePair<string, int> b) { return b.Value != a.Value ? b.Value.CompareTo(a.Value) : string.CompareOrdinal(a.Key, b.Key); });
            string r = "";
            for (int i = 0; i < l.Count && i < max; i++) r += l[i].Key + " " + l[i].Value + ", ";
            return r;
        }

        // every lot of the biggest EA world (Isla Paradiso 120): one line per refused lot, once per first visit (docs/370 §23)
        const int kCbRefusedLines = 160;

        // one compact line per refused lot (capped), every failing rule and every pin class; feeds the per-rule counts
        static void CbRefusedLot(Lot lot, CloudedCore.LotFacts f, bool vacantOn, int[] ruleLots, Dictionary<string, int> pinLots, Dictionary<string, int> sole, ref int lines)
        {
            List<int> all = CloudedCore.AllReasons(f, vacantOn);
            string rs = "", ps = "";
            foreach (int x in all) { if (x >= 0 && x < ruleLots.Length) ruleLots[x]++; rs += (rs.Length > 0 ? "; " : "") + CloudedCore.Name(x); }
            if (f.Pins != null)
                foreach (string k in f.Pins) { int n; pinLots.TryGetValue(k, out n); pinLots[k] = n + 1; ps += (ps.Length > 0 ? "," : "") + k; }
            if (all.Count == 1)
            {
                string key = CloudedCore.Name(all[0]) + (all[0] == CloudedCore.kPinned ? " " + ps : "");
                int n; sole.TryGetValue(key, out n); sole[key] = n + 1;
            }
            if (lines < kCbRefusedLines)
            {
                lines++;
                string l = "cloudedborn: refused lot=0x" + lot.LotId.ToString("X16") + " objects=" + f.Objects + " rules: " + rs + (ps.Length > 0 ? " | pins: " + ps : "");
                ShortcutLog(l);
                DiagLine(l);
            }
        }

        // docs/370 §16: objects EA creates at random during a lot's load: what hangs on a plant (fruit). HarvestPlant grows a
        // Gaussian count between NumHarvestablesMin and Max with random quality, SoilAutoPlant starts its plant Mature or
        // Harvest by coin flip, so two vanilla loads differ (rerun8 -21 lots: one Ingredient fewer, worth 10 / 30 lower).
        static bool CbRandomObj(GameObject g) { return g.Parent is Sims3.Gameplay.Objects.Gardening.Plant; }

        // the lot as the check compares it: native count, class census and worth without the random objects (Rand of them)
        class CbLotState { public int Count, Rand; public uint Census, Worth; public List<string> Classes = new List<string>(); }
        static CbLotState CbState(Lot lot, ulong id)
        {
            CbLotState s = new CbLotState();
            int randValue = 0, keptValue = 0, kept = 0, visible = 0;
            List<ObjectGuid> keep;
            sCbKept.TryGetValue(id, out keep);
            if (lot != null)
                foreach (GameObject g in lot.GetObjects<GameObject>())
                {
                    if (g == null || g is Sim) continue;
                    visible++;
                    // script spawns kept beside the layer (docs/370 §17) are not lot content: out of count, census and worth
                    if (keep != null && keep.Contains(g.ObjectId)) { kept++; keptValue += g.Value; }
                    else if (CbRandomObj(g)) { s.Rand++; randValue += g.Value; }
                    else s.Classes.Add(g.GetType().FullName);
                }
            s.Census = CloudedCore.ClassCensus(s.Classes);
            int hidden;
            sCbHidden.TryGetValue(id, out hidden);   // native-only objects kept at the page-in (§22)
            int native = CloudedNative.LotCount(Lo(id), Hi(id));
            hidden = CloudedCore.HiddenNow(hidden, native, visible);   // as the lot holds them now, never more (§33)
            s.Count = native - s.Rand - kept - hidden;
            s.Worth = (uint)((int)CbWorth(id) - randValue - keptValue);
            return s;
        }

        // each marked lot's classes (diag only: names what a differing page-in or round trip lacks); bounded by one world's marked
        // lots, kept for the session (the round trip after a reload reads them, docs/370 §35), cleared at the next mark
        static readonly Dictionary<ulong, List<string>> sCbMarkClasses = new Dictionary<ulong, List<string>>();

        static List<string> CbClasses(Lot lot)
        {
            List<string> names = new List<string>();
            foreach (GameObject g in lot.GetObjects<GameObject>()) if (g != null && !(g is Sim)) names.Add(g.GetType().FullName);
            return names;
        }

        // script spawns kept on a born lot through its page-in (docs/370 §17), per lot for this world session (the check and the
        // round trip both leave them out, §22); bounded by the born lots, cleared at world load
        static readonly Dictionary<ulong, List<ObjectGuid>> sCbKept = new Dictionary<ulong, List<ObjectGuid>>();
        static readonly Dictionary<ulong, int> sCbHidden = new Dictionary<ulong, int>();
        // architecture objects (Stairs, Pool) the lot load's build managers made on a born lot before its page-in (docs/370 §31):
        // lot content, not spawns; the layer's copy at the same spot is dropped after the page-in. Bounded by the born lots.
        static readonly Dictionary<ulong, List<ObjectGuid>> sCbArch = new Dictionary<ulong, List<ObjectGuid>>();
        static bool CbArchObj(GameObject g) { return g is Stairs || g is Sims3.Gameplay.Pools.Pool; }

        // everything on the lot that is no EnsureLotObjects placeholder, pond or Sim: made by script after the load (WeatherStone)
        static List<GameObject> CbSpawns(Lot lot)
        {
            List<GameObject> l = new List<GameObject>(), e = CbEnsureObjects(lot), p = CbPonds(lot);
            foreach (GameObject g in lot.GetObjects<GameObject>())
                if (g != null && !(g is Sim) && !g.HasBeenDestroyed && !e.Contains(g) && !p.Contains(g)) l.Add(g);
            return l;
        }

        static List<GameObject> CbPonds(Lot lot)
        {
            List<GameObject> l = new List<GameObject>();
            foreach (GameObject g in lot.GetObjects<GameObject>()) if (g is Sims3.Gameplay.Pools.LotPond && !g.HasBeenDestroyed) l.Add(g);
            return l;
        }

        // the classes Lot.EnsureLotObjects creates when missing (docs/370 §13); the houseboat jig is left out (houseboat lots stay loaded)
        static List<GameObject> CbEnsureObjects(Lot lot)
        {
            List<GameObject> l = new List<GameObject>();
            foreach (GameObject g in lot.GetObjects<GameObject>())
                if (g is Sims3.Gameplay.Interfaces.IMailbox || g is Sims3.Gameplay.Interfaces.IResidentialTrashCan || g is Sims3.Gameplay.Interfaces.IResidentialHouseboatTrashCan
                    || g is Sims3.Gameplay.Interfaces.IHelm || g is Sims3.Gameplay.Interfaces.IPostBox || g is Sims3.Gameplay.Interfaces.IResortFrontDesk || g is Sims3.Gameplay.Objects.SeasonalLotMarker)
                    l.Add(g);
            return l;
        }

        // native -7 (objects already on the born lot): when they are only EnsureLotObjects' placeholders on a lot with no household
        // and nobody uses them, destroy them and page in (the world file brings its own; EnsureLotObjects runs after). Terrain
        // ponds (LotPond) are lot content made outside the object layer: kept, and native told to load next to them (Mark 5). A destroy
        // that has not left the lot's native list yet keeps -7: the next try finds the lot empty. `lag` (docs/370 §43): 1 = the first
        // try saw fewer or more objects than the native list (script init pending), 2 = the placeholders were destroyed and are still
        // listed; CbPageIn retries those on a later frame without counting a failure (CloudedCore.SettleWait). 0 = a real refusal.
        static int CbClearEnsure(ulong id, out int lag)
        {
            lag = 0;
            Lot lot = LotManager.GetLot(id);
            if (lot == null || lot.Household != null) return -7;   // household lots are never born; never touched here
            int n = CloudedNative.LotCount(Lo(id), Hi(id)), tries;
            sCbFails.TryGetValue(id, out tries);
            List<GameObject> e = CbEnsureObjects(lot), p = CbPonds(lot), sp = CbSpawns(lot);
            if (!CloudedCore.KeepBeside(n, e.Count, p.Count, sp.Count, tries > 0))
            {
                // the first try may see a native object before its script init: only a refused retry is a real foreign lot (§22)
                if (tries == 0) lag = CloudedCore.kLagView;
                if (tries == 1) DiagLine("cloudedborn: foreign lot=0x" + id.ToString("X16") + " objects=" + n + " classes " + CloudedCore.ClassList(CbClasses(lot)));
                return -7;
            }
            int hidden = n - e.Count - p.Count - sp.Count;   // native objects script does not see (retry only, §22): not layer content
            foreach (GameObject g in e) if (g.ActorsUsingMe != null && g.ActorsUsingMe.Count > 0) return -7;
            foreach (GameObject g in e) if (!g.HasBeenDestroyed) { g.Destroy(); PatchCounters()[1961]++; }
            if (CloudedNative.LotCount(Lo(id), Hi(id)) != n - e.Count) { lag = CloudedCore.kLagDestroy; return -7; }
            // the terrain ponds stay (their pond ids tie them to the terrain); native loads the object layer next to exactly them,
            // and the check (vanilla count includes them) catches a layer that brought a second copy. Script spawns stay too (§17):
            // the check leaves them out, CbFinish re-places one the layer now overlaps and reads a twin of a layer class as differs.
            if (n - e.Count > 0) CloudedNative.Mark(5, Lo(id), Hi(id), (uint)(n - e.Count), 0, 0, 0);
            List<ObjectGuid> keep = new List<ObjectGuid>(), arch = new List<ObjectGuid>();
            List<GameObject> spKept = new List<GameObject>(), spArch = new List<GameObject>();
            foreach (GameObject g in sp) if (CbArchObj(g)) { arch.Add(g.ObjectId); spArch.Add(g); } else { keep.Add(g.ObjectId); spKept.Add(g); }
            int rc = CloudedNative.PageIn(Lo(id), Hi(id));
            if ((rc == 0 || rc == -21) && keep.Count + hidden > 0)
            {
                sCbKept[id] = keep;
                sCbHidden[id] = hidden;
                DiagLine("cloudedborn: kept lot=0x" + id.ToString("X16") + " spawns=" + keep.Count + " hidden=" + hidden + " classes " + CloudedCore.ClassList(CbClassesOf(spKept)));
            }
            if ((rc == 0 || rc == -21) && arch.Count > 0)
            {
                sCbArch[id] = arch;
                DiagLine("cloudedborn: arch lot=0x" + id.ToString("X16") + " objects=" + arch.Count + " classes " + CloudedCore.ClassList(CbClassesOf(spArch)));
            }
            return rc;
        }

        static List<string> CbClassesOf(List<GameObject> objs)
        {
            List<string> names = new List<string>();
            foreach (GameObject g in objs) names.Add(g.GetType().FullName);
            return names;
        }

        // after a page-in: the kept spawns were placed on an empty lot, so one the layer now overlaps is moved to the nearest
        // spot EA's FindGoodLocation accepts (its SamePosition pass tests the current spot first, so a free one stays put); a
        // spawn in use, slotted, a vehicle or no longer in the world is left. Returns the twins (SpawnTwins against the lot's classes).
        static int CbSettleKept(Lot lot, ulong id, List<string> lotClasses)
        {
            List<ObjectGuid> keep;
            if (!sCbKept.TryGetValue(id, out keep)) return 0;   // the entry stays: the round trip leaves the spawns out too (§22)
            List<GameObject> objs = new List<GameObject>();
            foreach (ObjectGuid o in keep) { GameObject g = GameObject.GetObject<GameObject>(o); if (g != null && !g.HasBeenDestroyed) objs.Add(g); }
            int moved = 0, stuck = 0;
            foreach (GameObject g in objs)
            {
                // a vehicle may be a household's car: never moved (household untouched)
                if (g.Parent != null || !g.InWorld || g is Sims3.Gameplay.Objects.Vehicles.IOwnableVehicle || (g.ActorsUsingMe != null && g.ActorsUsingMe.Count > 0)) continue;
                try
                {
                    Vector3 pos = g.Position, fwd = g.ForwardVector, was = pos;
                    if (!GlobalFunctions.FindGoodLocationNearby(g, new ObjectGuid[] { g.ObjectId }, ref pos, ref fwd, 0f, GlobalFunctions.FindGoodLocationStrategies.All, FindGoodLocationBooleans.None)) { stuck++; continue; }
                    if ((pos - was).Length() > 0.05f) { g.SetPosition(pos); g.SetForward(fwd); moved++; }
                }
                catch (Exception) { stuck++; }
            }
            List<string> keptClasses = CbClassesOf(objs), all = new List<string>(lotClasses);
            all.AddRange(keptClasses);
            int twins = lot != null ? CloudedCore.SpawnTwins(all, keptClasses) : 0;
            if (moved + stuck + twins > 0)
                DiagLine("cloudedborn: kept-settle lot=0x" + id.ToString("X16") + " moved=" + moved + " stuck=" + stuck + " twins=" + twins);
            return twins;
        }

        // docs/370 §31: for each architecture object that was on the born lot before its page-in (the build managers' own,
        // [inferred] the instance their records point to), the layer's copy of the same class at the same spot is destroyed, so the
        // lot holds one, as vanilla does. An unpaired layer copy stays (count + 1: the check reads differs, fails closed). Born lots
        // only (never a household's: the mark refuses those); one in use is left (differs).
        static List<ObjectGuid> CbDropArchTwins(Lot lot, ulong id)
        {
            List<ObjectGuid> dropped = new List<ObjectGuid>(), ids;
            if (!sCbArch.TryGetValue(id, out ids) || lot.Household != null) return dropped;
            List<GameObject> arch = new List<GameObject>(), layer = new List<GameObject>();
            foreach (ObjectGuid o in ids) { GameObject g = GameObject.GetObject<GameObject>(o); if (g != null && !g.HasBeenDestroyed) arch.Add(g); }
            foreach (GameObject g in lot.GetObjects<GameObject>()) if (g != null && !g.HasBeenDestroyed && CbArchObj(g) && !ids.Contains(g.ObjectId)) layer.Add(g);
            string[] ac = new string[arch.Count], lc = new string[layer.Count];
            float[] ap = new float[3 * arch.Count], lp = new float[3 * layer.Count];
            int[] al = new int[arch.Count], ll = new int[layer.Count];
            for (int j = 0; j < arch.Count; j++) { GameObject g = arch[j]; Vector3 v = g.Position; ac[j] = g.GetType().FullName; ap[3 * j] = v.x; ap[3 * j + 1] = v.y; ap[3 * j + 2] = v.z; al[j] = g.Level; }
            for (int i = 0; i < layer.Count; i++) { GameObject g = layer[i]; Vector3 v = g.Position; lc[i] = g.GetType().FullName; lp[3 * i] = v.x; lp[3 * i + 1] = v.y; lp[3 * i + 2] = v.z; ll[i] = g.Level; }
            int[] pair = CloudedCore.ArchTwins(ac, ap, al, lc, lp, ll);
            int busy = 0;
            List<string> unpaired = new List<string>();   // diag (§35): which layer copies found no pre-existing twin
            for (int i = 0; i < layer.Count; i++)
            {
                if (pair[i] < 0) { unpaired.Add(lc[i] + "@L" + ll[i]); continue; }
                GameObject g = layer[i];
                if (g.ActorsUsingMe != null && g.ActorsUsingMe.Count > 0) { busy++; continue; }
                dropped.Add(g.ObjectId);
                try { g.Destroy(); } catch (Exception) { }
            }
            DiagLine("cloudedborn: arch-twins lot=0x" + id.ToString("X16") + " arch=" + arch.Count + " layer=" + layer.Count + " dropped=" + dropped.Count + " busy=" + busy
                + (unpaired.Count > 0 ? " unpaired " + CloudedCore.ClassList(unpaired) : ""));
            return dropped;
        }

        static int CbStillOnLot(Lot lot, List<ObjectGuid> ids)
        {
            if (ids == null || ids.Count == 0) return 0;
            int n = 0;
            foreach (GameObject g in lot.GetObjects<GameObject>()) if (g != null && ids.Contains(g.ObjectId)) n++;
            return n;
        }

        static uint CbWorth(ulong id) { try { return (uint)World.GetLotWorth(id); } catch (Exception) { return 0; } }

        static int CbIndex(ulong id)
        {
            int n = CloudedNative.Count();
            for (int i = 0; i < n; i++) if (CloudedNative.Id(i) == id) return i;
            return -1;
        }

        // P6 Mailbox pin lift: the world-start prune EA's Mailbox.OnPostWorldLoad runs on every mailbox, for the mailboxes of a
        // lot paged in after it (destroyed or invalid objects leave the invisible list)
        static void CbMailboxFixup(Lot lot)
        {
            foreach (Mailbox m in lot.GetObjects<Mailbox>())
                if (m != null && m.InvisibleObjectList != null)
                    m.InvisibleObjectList.RemoveAll(delegate(Sims3.Gameplay.Interfaces.IGameObject o) { return o == null || o.HasBeenDestroyed || !Sims3.SimIFace.Objects.IsValid(o.ObjectId); });
        }

        // a paged-in lot waiting for its check (docs/370 §14): the lot load binds the objects' script proxies, but their init
        // (ScriptProxy.PostLoad: OnLoad, PlaceObjectOnLot, OnStartup) runs in the host's next simulate pass, so until then lot
        // queries see none of them. rerun6: census 811c9dc5 (empty class list) on every page-in, and EnsureLotObjects in the
        // same call found no mailbox / trash can and created a second pair (objects=4 vanilla=2).
        class CbCheck { public ulong Id; public int Rc, Passes; public uint N, C, W, Flags; public string Why; public double Ms; public bool Replayed; public List<ObjectGuid> Dropped; }
        static readonly List<CbCheck> sCbChecks = new List<CbCheck>();

        // page one born lot in and queue its check against the mark. True when the lot is in (or was not born).
        static bool CbPageIn(ulong id, string why)
        {
            if (CbCount() <= 0 || CbIndex(id) < 0) return true;
            long t0 = CbNowUs();
            CbCheck k = new CbCheck();
            k.Id = id; k.Why = why;
            k.N = CloudedNative.Expect(Lo(id), Hi(id), 0); k.C = CloudedNative.Expect(Lo(id), Hi(id), 1);
            k.W = CloudedNative.Expect(Lo(id), Hi(id), 2); k.Flags = CloudedNative.Expect(Lo(id), Hi(id), 3);
            int rc = -40, lag = 0;
            try
            {
                RcBeforePageIn(id);   // re-cloud: token counters start fresh, page rows counted
                rc = CloudedNative.PageIn(Lo(id), Hi(id));
                if (rc == -7) rc = CbClearEnsure(id, out lag);
            }
            // native's census field is not the check any more (that comes after init): the managed pagein line is the result
            finally { CloudedNative.Done(Lo(id), Hi(id), rc, 1); }
            k.Rc = rc; k.Ms = (CbNowUs() - t0) / 1000.0;
            // -21 = native's count right after the load, before script init and EnsureLotObjects: the lot is in, the check decides
            int[] st;
            sCbSettle.TryGetValue(id, out st);
            if (rc == 0 || rc == -21)
            {
                int ff;
                if (st != null) DiagLine("cloudedborn: settled lot=0x" + id.ToString("X16") + " tries=" + st[0] + " lag=" + CloudedCore.LagName(st[1]) + " why=" + why);
                // the counted failure + backoff path is the ceiling; a page-in it lets through is never a first-try success (§43)
                if (sCbFails.TryGetValue(id, out ff) && ff > 0) DiagLine("cloudedborn: pagein-forced-retry lot=0x" + id.ToString("X16") + " failed=" + ff + " why=" + why);
                sCbSettle.Remove(id); sCbFails.Remove(id); sCbBackoff.Remove(id); sCbChecks.Add(k); return true;
            }
            // docs/370 §43: a lag is no failure: tried again next frame, no backoff, no line (rc1i/rerun19: 14 vacant lots -7 at Play)
            if (CloudedCore.SettleWait(st == null ? 0 : st[0], lag)) { if (st == null) sCbSettle[id] = st = new int[] { 0, lag }; st[0]++; return false; }
            sCbSettle.Remove(id);
            int f; sCbFails.TryGetValue(id, out f); sCbFails[id] = ++f;
            if (f == 1) PatchCounters()[1954]++;   // lots, not retries (rerun8: failed 23 = 2 lots at -21 + 3 lots' -7 retries)
            sCbBackoff[id] = CbNowUs() + (long)Math.Min(300000000.0, 5000000.0 * Math.Pow(2, Math.Min(f - 1, 6)));   // 5 s doubling to 5 min
            if (f == 1)
                DiagLine("cloudedborn: pagein lot=0x" + id.ToString("X16") + " why=" + why + " rc=" + rc + " ms=" + k.Ms.ToString("F1") + " objects=-1 vanilla=" + k.N
                    + " worth=0 vanilla-worth=" + k.W + " census=none");
            return false;
        }

        // once a frame: lots whose objects finished script init get EA's post-load step and the check against the mark
        static void CbRunChecks()
        {
            for (int i = sCbChecks.Count - 1; i >= 0; i--)
            {
                CbCheck k = sCbChecks[i];
                k.Passes++;
                Lot lot = LotManager.GetLot(k.Id);
                int nat = CloudedNative.LotCount(Lo(k.Id), Hi(k.Id));
                int vis = 0;
                if (lot != null) try { vis = lot.GetObjects<GameObject>().Length; } catch (Exception) { }
                if (lot != null && !CloudedCore.CheckReady(k.Passes, vis, nat)) continue;
                // docs/370 §27: EA's world-start fixups for this lot's objects once they finished init; the check comes a pass
                // later, after the destroyed world-builder data objects left the lot
                // §31: the layer's copies of the pre-existing architecture objects go first, so the replay sees the lot as vanilla has it
                if (lot != null && !k.Replayed) { k.Replayed = true; k.Dropped = CbDropArchTwins(lot, k.Id); CbWorldStartReplay(lot, k.Flags); continue; }
                if (lot != null && !CloudedCore.CheckAfterReplay(k.Passes, lot.GetObjects<Sims3.Gameplay.WorldBuilderUtil.WorldBuilderData.WorldBuilderDataObject>().Length + CbStillOnLot(lot, k.Dropped))) continue;
                sCbChecks.RemoveAt(i);
                CbFinish(k, lot);
            }
        }

        static void CbFinish(CbCheck k, Lot lot)
        {
            ulong id = k.Id;
            if (lot != null)
            {
                // EA's post-load step (LotManager.PostLoadLot) after init, so the world file's own mailbox / trash can are seen
                try { lot.EnsureLotObjects(); lot.UpdateVirtualResidentialSlots(); lot.UpdateCachedValues(true); lot.MakeLotMetricsDirty(); lot.RefreshObjectCaches(); CbMailboxFixup(lot); }
                catch (Exception x) { DiagLine("cloudedborn: recompute lot=0x" + id.ToString("X16") + " threw " + x.GetType().Name); }
            }
            // a lot re-clouded this session: checked against its census at re-cloud, not the world-file mark (CloudedRecloud.cs)
            if (RcIsOut(id)) { sCbKept.Remove(id); RcFinish(k, lot); return; }
            // without the random fruit, as the mark recorded it (docs/370 §16), and without the kept script spawns (§17)
            CbLotState st = CbState(lot, id);
            int twins = CbSettleKept(lot, id, st.Classes);
            int count = st.Count;
            uint census = lot != null ? st.Census : 0, worth = st.Worth;
            bool refill = (k.Flags & 4) != 0;
            bool ok = refill || (count == (int)k.N && census == k.C && worth == k.W && twins == 0);
            int rc = k.Rc == -21 && ok && !refill ? 0 : k.Rc;
            int[] c = PatchCounters();
            if (rc == 0) { c[1953]++; if (refill) c[1955]++; if (!ok) c[1959]++; }
            else c[1954]++;
            if (!ok && lot != null)
            {
                List<string> mark;
                string diff = sCbMarkClasses.TryGetValue(id, out mark) ? CloudedCore.ClassDiff(mark, st.Classes) : "mark classes not in this session";
                DiagLine("cloudedborn: differs lot=0x" + id.ToString("X16") + " rc=" + rc + " objects=" + count + "/" + k.N + " census " + census.ToString("x8") + "/" + k.C.ToString("x8")
                    + " worth " + worth + "/" + k.W + " random=" + st.Rand + " diff " + (diff.Length > 0 ? diff : "none") + " classes " + CloudedCore.ClassList(st.Classes));
            }
            if (rc == 0 && ok && !refill) RcBornPassed(id);   // re-cloud D3 baseline: the census now equals the world file's
            DiagLine("cloudedborn: pagein lot=0x" + id.ToString("X16") + " why=" + k.Why + " rc=" + rc + " ms=" + k.Ms.ToString("F1") + " passes=" + k.Passes + " objects=" + count
                + " vanilla=" + k.N + " random=" + st.Rand + (twins > 0 ? " twins=" + twins : "") + " worth=" + worth + " vanilla-worth=" + k.W + " census=" + (rc != 0 ? "none" : refill ? "refill" : ok ? "equal" : "differs"));
        }

        static long CbNowUs() { uint u = SrcNowUs(); sCbNow += unchecked(u - sCbLastUs); sCbLastUs = u; return sCbNow; }

        static bool CbBackedOff(ulong id) { long t; return sCbBackoff.TryGetValue(id, out t) && CbNowUs() < t; }

        // every born lot (Edit Town) or every vacant one (Play Flow, move dialog, NPC pick), now
        static void CbPageAll(string why, bool vacantOnly, LotManager.LotPredicate structural)
        {
            if (CbCount() <= 0) return;
            List<ulong> ids = new List<ulong>();
            for (int i = 0; i < CloudedNative.Count(); i++) ids.Add(CloudedNative.Id(i));
            int ep = sCbEpoch;
            foreach (ulong id in ids)
            {
                if (ep != sCbEpoch) break;
                if (vacantOnly && (CloudedNative.Expect(Lo(id), Hi(id), 3) & 2) == 0) continue;
                Lot lot = LotManager.GetLot(id);
                if (structural != null && lot != null && !structural(lot)) continue;
                if (CbBackedOff(id) || CbIndex(id) < 0) continue;
                if (CbPageIn(id, why)) PatchCounters()[1956]++;
            }
        }

        static void CbFirst(Lot lot, string why)
        {
            if (lot == null || CbCount() <= 0) return;
            try { if (CbIndex(lot.LotId) >= 0 && CbPageIn(lot.LotId, why)) PatchCounters()[1956]++; }
            catch (Exception x) { ShortcutLog("cloudedborn: " + why + " threw " + x.GetType().Name); }
        }

        // the live must-load scan (once a second): lots whose live facts are not cloudable go to sCbMust
        static void CbScan()
        {
            sCbMust.Clear();
            CbCountPendingSituations();
            Household hh = Household.ActiveHousehold;
            Lot active = LotManager.ActiveLot;
            Vector3 cam = CameraController.GetTarget();
            Sim[] sims = Sims3.Gameplay.Queries.GetObjects<Sim>();
            bool refsKnown, scriptKnown;
            Dictionary<ulong, bool> refs = CldSimRefs(sims, out refsKnown), scriptRefs = CldScriptRefs(out scriptKnown);
            bool future = GameUtils.IsFutureWorld();
            int n = CloudedNative.Count();
            for (int i = 0; i < n; i++)
            {
                ulong id = CloudedNative.Id(i);
                Lot lot = LotManager.GetLot(id);
                int r;
                CloudedCore.LotFacts f = new CloudedCore.LotFacts();
                try
                {
                    if (lot == null) continue;   // gone from the world: nothing to fill (native logs it)
                    CldFacts(f, lot, hh, active, cam, sims, refs, refsKnown, future);
                    if (f.HouseholdKnown == CloudedCore.kYes) CldScriptFact(f, lot, scriptRefs, scriptKnown);
                    // the lot's contents were judged by the mark; live, only who is near it or needs it can change the answer
                    f.Objects = (int)CloudedNative.Expect(Lo(id), Hi(id), 0); f.ObjectsScanned = CloudedCore.kYes; f.PinnedObject = null;
                    bool vac = (CloudedNative.Expect(Lo(id), Hi(id), 3) & 2) != 0;
                    r = CloudedCore.Decide(f, vac);
                    if (r != CloudedCore.kCloudable && UdOn() && UnloadDesimCore.Lifts(r)) r = UdLive(lot, f, vac, r);   // docs/370 §42
                }
                catch (Exception) { r = CloudedCore.kUnknownFact; }
                if (r != CloudedCore.kCloudable) sCbMust.Add(new KeyValuePair<ulong, int>(id, r));
            }
        }

        // docs/370 12.3 (O4): situations new since the last scan whose lot is still born (a pending lot reads empty to EA code).
        // The set keeps only live situations, so it cannot grow past the game's own list. Counter [1960].
        static Dictionary<Sims3.Gameplay.Autonomy.Situation, bool> sCbSeenSit = new Dictionary<Sims3.Gameplay.Autonomy.Situation, bool>();
        static void CbCountPendingSituations()
        {
            try
            {
                Dictionary<Sims3.Gameplay.Autonomy.Situation, bool> now = new Dictionary<Sims3.Gameplay.Autonomy.Situation, bool>();
                foreach (Sims3.Gameplay.Autonomy.Situation s in new List<Sims3.Gameplay.Autonomy.Situation>(Sims3.Gameplay.Autonomy.Situation.sAllSituations))
                {
                    if (s == null) continue;
                    now[s] = true;
                    if (sCbSeenSit.ContainsKey(s)) continue;
                    Lot l = s.Lot;
                    if (l != null && CbIndex(l.LotId) >= 0) PatchCounters()[1960]++;
                }
                sCbSeenSit = now;
            }
            catch (Exception) { }
        }

        static void CbStep(double tickMs)
        {
            int n = CbCount();
            if (GameStates.IsTravelling || GameStates.IsWorldShuttingDown || GameStates.IsGameShuttingDown) return;
            RcStep();   // a queued harness re-cloud (docs/370 §29), before the fill: it needs no born lot left
            if (sCbChecks.Count > 0) CbRunChecks();   // also after the last born lot is in
            UdTick();   // docs/370 §42 walk-offs in flight
            if (n <= 0) return;
            CbClock();
            if (GameStates.IsEditTownState) { CbPageAll("edit town", false, null); return; }
            if (GameStates.IsPlayFlowState) { CbPageAll("play flow", true, null); return; }
            if (!GameStates.IsLiveState) return;
            long now = CbNowUs();
            if (now >= sCbNextScan) { sCbNextScan = now + 1000000; CbScan(); }
            while (sCbMust.Count > 0)
            {
                ulong id = sCbMust[0].Key; int r = sCbMust[0].Value; sCbMust.RemoveAt(0);
                if (CbBackedOff(id) || CbIndex(id) < 0) continue;
                if (r == CloudedCore.kUnknownFact || r == CloudedCore.kNoHousehold) PatchCounters()[1958]++;   // unknown scope counts as household
                CbPageIn(id, "must-load: " + CloudedCore.Name(r));
                return;   // one per frame
            }
            if (sCbHold || Sims3.Gameplay.Gameflow.CurrentGameSpeed == Sims3.SimIFace.Gameflow.GameSpeed.Pause) return;   // background fill: never while paused (or held)
            ulong best = 0; float bestD = float.MaxValue;
            Vector3 cam = CameraController.GetTarget();
            for (int i = 0; i < n; i++)
            {
                ulong id = CloudedNative.Id(i);
                if (CbBackedOff(id) || RcIsOut(id)) continue;   // a re-clouded lot comes back on a must-load, never by the fill
                Lot lot = LotManager.GetLot(id);
                float d = lot == null ? float.MaxValue - 1 : CldDist(cam, lot);
                if (d < bestD) { bestD = d; best = id; }
            }
            if (best == 0) return;
            double need = CloudedCore.EstimateMs((int)CloudedNative.Expect(Lo(best), Hi(best), 0));
            if (!CloudedCore.SlackStep(ref sCbBank, tickMs, need)) return;
            long t0 = CbNowUs();
            CbPageIn(best, "fill");
            sCbBank -= (CbNowUs() - t0) / 1000.0;
        }

        // real-time loop (Sleep(0): once a frame, also while paused); ends with the world
        class CbTask : Task
        {
            readonly int mEp;
            public CbTask(int ep) { mEp = ep; }
            public override void Simulate()
            {
                int ep = mEp;
                long last = CbNowUs();
                try
                {
                    while (RecloudCore.TaskRuns(ep, sCbEpoch, GameStates.IsWorldShuttingDown))
                    {
                        long now = CbNowUs();
                        double tickMs = (now - last) / 1000.0;
                        last = now;
                        try { CbStep(tickMs); }
                        catch (Exception x) { ShortcutLog("cloudedborn: step threw " + x.GetType().Name + ": " + x.Message); }
                        Simulator.Sleep(0);
                    }
                }
                finally { if (sCbTaskEp == ep) sCbTaskEp = -1; }
            }
        }

        // harness check (reflect_call Ts3Fixes.Fixes.CloudedBornCheck): "status" = born lots left; "npcpick" = EA's NPC
        // move-in pick (null predicate), which pages every vacant born lot in first
        public static int CloudedBornLeft() { return CbCount(); }   // harness until: born lots left (-1 native off)

        public static string CloudedBornCheck(string op)
        {
            int n = CbCount();
            if (n < 0) return "cloudedborn: REFUSED native born not live";
            // re-cloud on demand (docs/370 §36, CloudedRecloud.cs): recloud[:<hex id>], recloud-in[:<hex id>], recloud-spawn, recloud-status
            if (op != null && op.StartsWith("recloud")) return RcHarness(op) ?? "recloud: REFUSED unknown op " + op;
            if (op == "npcpick")
            {
                int before = PatchCounters()[1956];
                Lot l = LotManager.SelectRandomLotForNPCMoveIn(null);
                string r = "cloudedborn: npcpick lot " + (l == null ? "none" : "0x" + l.LotId.ToString("X16")) + " forced " + (PatchCounters()[1956] - before) + " left " + CbCount();
                DiagLine(r);   // the queue's logRequire reads ts3native.log, not the reflect answer (rerun9: 0 lines though the step ran)
                return r;
            }
            if (op == "roundtrip") return CbRoundTrip();
            if (op == "desimhome" || op == "desimhomepos") return UdHomeCheck(op == "desimhomepos");
            if (op == "desimstate") return UdState();   // docs/370 �42: fades by kind, inventory stashed / restored, beds released   // docs/370 �42: a de-instantiated resident comes home (destination page-in)
            // harness (docs/370 §20): force the §17 script spawn on a still-born lot (EA's TrySpawnWeatherStone did not land on one in rerun12).
            // Same shape as EA's: an object made out of the world, placed with FindGoodLocation near a vacant community lot, added to the world.
            if (op == "spawn") return CbForceSpawn();
            // harness: keep born lots unfilled so a save lands mid-fill (rerun10: the fill was done in 1 s, no manifest was written)
            if (op == "hold") { sCbHold = true; DiagLine("cloudedborn: hold left " + n); return "cloudedborn: hold left " + n; }
            // harness: a repro's first game must be a first visit (the mark); a skip list from an earlier job would make it a born game
            if (op == "clean") return "cloudedborn: clean skip lists " + CloudedNative.Mark(4, 0, 0, 0, 0, 0, 0);
            int[] c = PatchCounters();
            return "cloudedborn: status left " + n + " marks " + c[1952] + " ok " + c[1953] + " failed " + c[1954] + " refills " + c[1955] + " forced " + c[1956]
                + " manifests " + c[1957] + " unknown " + c[1958] + " differs " + c[1959] + " sitpending " + c[1960] + " checks " + sCbChecks.Count;
        }

        static string CbForceSpawn()
        {
            int n = CbCount();
            List<string> skips = new List<string>();   // cb1f: the "none placed" answer names each lot's reason (repro polls, never a silent skip)
            for (int i = 0; i < n; i++)
            {
                ulong id = CloudedNative.Id(i);
                Lot lot = LotManager.GetLot(id);
                string skip = lot == null ? "no lot" : lot.Household != null ? "household" : null;   // household / unknown lots are never touched
                if (skip != null) { skips.Add(id.ToString("X16") + " " + skip); continue; }
                // rerun6: the only born lot already held a script spawn, so the kept path is exercised by that object (CbClearEnsure
                // keeps it and logs "kept lot= spawns=N"): answer with it, a real proof, not a refusal. Architecture (Stairs, Pool) is
                // lot content, not a spawn (§31): it does not count, a stone is placed beside it.
                GameObject have = null;
                foreach (GameObject g in CbSpawns(lot)) if (!CbArchObj(g)) { have = g; break; }
                if (have != null)
                {
                    string er = "cloudedborn: spawn lot=0x" + id.ToString("X16") + " class " + have.GetType().Name + " existing left " + CbCount();
                    DiagLine(er);
                    return er;
                }
                GameObject o = null; string cls = "WeatherStone";
                try { o = GlobalFunctions.CreateObjectOutOfWorld("WeatherStone", ProductVersion.EP8, null, null) as GameObject; } catch (Exception) { }
                if (o == null) { cls = "CarServiceSedan"; try { o = GlobalFunctions.CreateObjectOutOfWorld("CarServiceSedan", ProductVersion.BaseGame, null, null) as GameObject; } catch (Exception) { } }
                if (o == null) { skips.Add(id.ToString("X16") + " object not created"); continue; }
                bool placed = false;
                try { placed = GlobalFunctions.PlaceAtGoodLocation(o, new World.FindGoodLocationParams(lot.Position), false); } catch (Exception) { }
                if (!placed || o.LotCurrent == null || o.LotCurrent.LotId != id) { try { o.Destroy(); } catch (Exception) { } skips.Add(id.ToString("X16") + " no free spot on lot"); continue; }
                // EA's PlaceAtGoodLocation only sets position and facing; TrySpawnWeatherStone adds the stone to the world after it.
                // rerun14: without this the saved stone was out of the world and NRaas ErrorTrap destroyed it on the reload (§22)
                try { o.AddToWorld(); } catch (Exception) { }
                if (!o.InWorld) { try { o.Destroy(); } catch (Exception) { } skips.Add(id.ToString("X16") + " not in world after add"); continue; }
                string r = "cloudedborn: spawn lot=0x" + id.ToString("X16") + " class " + cls + " left " + CbCount();
                DiagLine(r);
                return r;
            }
            string none = "cloudedborn: spawn none placed (born " + n + ") skips " + string.Join("; ", skips.ToArray());
            DiagLine(none);
            return none;
        }

        // save round trip gate: every lot of the world file's skip list (vanilla first-visit count + class census) that is not born
        // now holds exactly its vanilla content; differing lots are named. Worth is not compared (bills and depreciation move it).
        static string CbRoundTrip()
        {
            int listed = 0, equal = 0, pending = 0;
            List<string> diff = new List<string>();
            foreach (Lot lot in LotManager.AllLots)
            {
                if (lot == null || lot.IsWorldLot) continue;
                uint lo = Lo(lot.LotId), hi = Hi(lot.LotId), count = CloudedNative.ListRow(lo, hi, 0);
                if (count == uint.MaxValue) continue;
                listed++;
                if (CbIndex(lot.LotId) >= 0) { pending++; continue; }
                CbLotState st = CbState(lot, lot.LotId);   // without the random fruit, as marked
                int now = st.Count;
                uint census = st.Census, want = CloudedNative.ListRow(lo, hi, 1);
                if (now == (int)count && census == want) equal++;
                else
                {
                    diff.Add("0x" + lot.LotId.ToString("X16") + " objects " + now + "/" + count + " census " + census.ToString("x8") + "/" + want.ToString("x8"));
                    // names the differing classes (docs/370 §35: rerun6 ip 113/105 with no class named); one line per lot (470-char cap)
                    List<string> mark;
                    string cd = sCbMarkClasses.TryGetValue(lot.LotId, out mark) ? CloudedCore.ClassDiff(mark, st.Classes) : "mark classes not in this session";
                    DiagLine("cloudedborn: roundtrip-diff lot=0x" + lot.LotId.ToString("X16") + " objects " + now + "/" + count + " diff " + (cd.Length > 0 ? cd : "none"));
                }
            }
            string r = "cloudedborn: roundtrip listed " + listed + " equal " + equal + " differs " + diff.Count + " pending " + pending;
            if (diff.Count > 0) r += " [" + string.Join("; ", diff.ToArray()) + "]";
            DiagLine(r);
            int[] cc = PatchCounters();
            DiagLine("cloudedborn: counters marks " + cc[1952] + " ok " + cc[1953] + " failed " + cc[1954] + " forced " + cc[1956] + " unknown " + cc[1958] + " differs " + cc[1959] + " sitpending " + cc[1960]);
            return r;
        }

        public class CbLotHook
        {
            public void MoveInHook(Household household, bool bOnLoad)
            {
                if (!bOnLoad) CbFirst((Lot)(object)this, "move-in");   // before EA reads the lot (beds, bills, worth)
                MoveInOrig(household, bOnLoad);
            }
            public void MoveInOrig(Household household, bool bOnLoad) { } // receives Lot.MoveIn(Household,bool)'s original body
        }

        public class CbHooks
        {
            // EA's own structural filter of the pick, so only lots it could return load
            static bool NpcCandidate(Lot l) { return !l.IsWorldLot && !l.IsReservedForPlayer && !l.IsApartmentLot && !l.IsDormitoryLot; }

            public static Lot NpcPickHook(LotManager.LotPredicate predicate)
            {
                try { CbPageAll("npc move-in pick", true, NpcCandidate); } catch (Exception x) { ShortcutLog("cloudedborn: npc pick threw " + x.GetType().Name); }
                Lot r = NpcPickOrig(predicate);
                CbFirst(r, "npc move-in lot");   // a null-predicate caller may get a born community lot
                return r;
            }
            public static Lot NpcPickOrig(LotManager.LotPredicate predicate) { return null; } // receives the original body

            public static Lot ChooseLotHook(List<Lot> candidates, Sim sim, string confirmText, bool doFundsCheck)
            {
                if (candidates != null) foreach (Lot l in new List<Lot>(candidates)) CbFirst(l, "real estate");
                return ChooseLotOrig(candidates, sim, confirmText, doFundsCheck);
            }
            public static Lot ChooseLotOrig(List<Lot> candidates, Sim sim, string confirmText, bool doFundsCheck) { return null; } // receives the original body

            public static bool MovingShowHook(IMovingModel model)
            {
                try { CbPageAll("move dialog", true, null); } catch (Exception x) { ShortcutLog("cloudedborn: move dialog threw " + x.GetType().Name); }
                return MovingShowOrig(model);
            }
            public static bool MovingShowOrig(IMovingModel model) { return false; } // receives the original body

            // docs/370 §27: EA's world-start step decides on HasData (any world-builder data object left) before it destroys them
            // all; the mark keeps that answer per lot (flag 8) so a page-in replays it the same way. Read only, then EA's body.
            public static void WbCompleteHook()
            {
                try { if (ShortcutOn("cloudedborn")) sCbWbData = Sims3.Gameplay.WorldBuilderUtil.WorldBuilderData.HasData ? 1 : 0; } catch (Exception) { sCbWbData = -1; }
                WbCompleteOrig();
                // last post-world initializer done: the mark sees EA's whole world-start state, the one a page-in replay rebuilds
                if (!sCbMarkPending) return;
                sCbMarkPending = false;
                try { if (ShortcutOn("cloudedborn")) CbMark(); }
                catch (Exception x) { string t = "cloudedborn: mark threw " + x.GetType().Name + ": " + x.Message; ShortcutLog(t); DiagLine(t); }
            }
            public static void WbCompleteOrig() { } // receives the original body
        }
    }
}
