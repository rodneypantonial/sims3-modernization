using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.Serialization;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interfaces;
using Sims3.Gameplay.MapTags;
using Sims3.Gameplay.UI;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.UI;

namespace Ts3Fixes
{
    // docs/370 sec. 62 kCloudedMapTags (default off; needs kCloudedRabbitHoleDeferredQuery for the records): map tags of rabbit holes
    // on out lots (design C, Rodney 2026-12-05). Mods only ever see EA's own types: a clouded tag is a plain EA RabbitHoleMapTag in
    // EA's manager whose target field is null and whose record (lot, object id = the stable id, type, position) lives in sMt.
    //   served (no page-in): the manager key (ObjectGuid), draw position, filter, always-show, icons, plumbob / inside lists (an
    //       out lot has nobody inside), address. Per-type data comes from a prototype (an uninitialized instance of the record's
    //       type, never handed out) whose tuning / icon getters read statics.
    //   needs the object: Target (every caller not served above: mods, unlisted EA code, tooltip text, click): the lot pages in
    //       synchronously, the tag reattaches, the caller gets the real object. Each site is logged once.
    //   reattach: page-in (any path; swept each step) sets the target back and re-subscribes ObjectDisposed; re-cloud page-out
    //       (RhRecloudDetach) unsubscribes first, so EA's destroy handler does not drop the tag. Any other tag type with a target on
    //       the lot refuses the re-cloud.
    // Household, selected and unknown Sims: the tags are display; a household job building is never out (sec. 55.3), so its
    // work tags are never clouded. Save: MtSaveHook sweeps, then keeps every still-clouded tag out of the write (sec. 62.5).
    public static partial class Fixes
    {
        static bool MtOn() { return RhqOn() && Instantiator.kCloudedMapTags; }
        static bool MtLive() { return MtOn() && !sRhPaging && !OnWorker(); }

        // Pos = record position; Tag = EA's own draw point (object box top centre, MapTagController.GetMaptagPos) when it was read
        // while the object was in (re-cloud page-out); else Invalid and the record position stands in
        sealed class MtRec { public ulong Lot, Obj; public Type Type; public Vector3 Pos; public Vector3 Tag = Vector3.Invalid; }
        static readonly Dictionary<MapTag, MtRec> sMt = new Dictionary<MapTag, MtRec>();   // the reattach list: clouded tag -> record
        static readonly Dictionary<Type, RabbitHole> sMtProto = new Dictionary<Type, RabbitHole>();   // null value = not servable
        static readonly Dictionary<string, int> sMtSites = new Dictionary<string, int>();
        static MapTagManager sMtReset;          // inside MapTagManager.Reset (sim thread only; per-caller flag, no stack read)
        static bool sMtAfterRh;                 // its rabbit-hole query answered
        static List<RhqRec> sMtPend;            // out rabbit holes to tag after Reset
        static Dictionary<ulong, bool> sMtReplace;   // lots whose out rabbit hole replaces the lot tag
        static int sMtWin;                      // inside MapTagWin.Update
        static long sMtServed, sMtPageIns, sMtAdded, sMtReattached, sMtDangling, sMtReleased, sMtRetries, sMtFailed, sMtWorker, sMtSaveOut;
        static readonly Dictionary<ulong, bool> sMtPinned = new Dictionary<ulong, bool>();   // lots whose map-tag page-in failed once: never re-clouded this session
        static FieldInfo sMtTargetField, sMtGui;
        static MethodInfo sMtOnOwner;   // EA's private MapTag.OnOwnerDestroy (the owner's ObjectDisposed subscription)
        static EventInfo sMtDisposed;

        static void MtReset() { sMt.Clear(); sMtSites.Clear(); sMtReset = null; sMtPend = null; sMtReplace = null; sMtWin = 0; sMtServed = sMtPageIns = sMtAdded = sMtReattached = sMtDangling = sMtReleased = sMtRetries = sMtFailed = sMtWorker = sMtSaveOut = 0; sMtPinned.Clear(); }

        static void ApplyCloudedMapTags()
        {
            sMtTargetField = typeof(MapTag).GetField("mTargetObject", BindingFlags.Instance | BindingFlags.NonPublic);
            sMtDisposed = typeof(GameObject).GetEvent("ObjectDisposed", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            sMtOnDestroy = typeof(MapTag).GetMethod("OnObjectDestroy", BindingFlags.Instance | BindingFlags.NonPublic);
            sMtOnOwner = typeof(MapTag).GetMethod("OnOwnerDestroy", BindingFlags.Instance | BindingFlags.NonPublic);
            sMtGui = typeof(UIManager).GetField("gUIMgr", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (sMtTargetField == null || sMtDisposed == null || sMtOnDestroy == null || sMtOnOwner == null) { ShortcutLog("maptag: MapTag.mTargetObject / ObjectDisposed / OnOwnerDestroy not found, not installed"); return; }
            // the save first: without it a clouded tag could reach the save through its owner's ObjectDisposed list (fail closed)
            if (!Patch(typeof(OptionsModel), "SaveGameSynchronous", new Type[] { typeof(bool), typeof(bool) }, typeof(MtSaveHook), "SaveHook", "SaveOrig")) { ShortcutLog("maptag: save hook not installed, not installed"); return; }
            Patch(typeof(MapTagManager), "Reset", typeof(MtHooks), "ResetHook", "ResetOrig");
            Patch(typeof(MapTagManager), "AddTag", new Type[] { typeof(ISupportMapTags) }, typeof(MtHooks), "AddSupHook", "AddSupOrig");
            Patch(typeof(MapTag), "get_Target", typeof(MtHooks), "TargetHook", "TargetOrig");
            Patch(typeof(MapTag), "get_ObjectGuid", typeof(MtHooks), "GuidHook", "GuidOrig");
            Patch(typeof(MapTag), "get_LotId", typeof(MtHooks), "LotIdHook", "LotIdOrig");
            Patch(typeof(MapTag), "get_UsesCustomPosition", typeof(MtHooks), "CustomHook", "CustomOrig");
            Patch(typeof(MapTag), "get_Position", typeof(MtHooks), "PosHook", "PosOrig");
            Patch(typeof(RabbitHoleMapTag), "get_FilterType", typeof(MtHooks), "FilterHook", "FilterOrig");
            Patch(typeof(RabbitHoleMapTag), "get_AlwaysShow", typeof(MtHooks), "AlwaysHook", "AlwaysOrig");
            Patch(typeof(RabbitHoleMapTag), "get_ShouldShowActiveSimPlumbob", typeof(MtHooks), "PlumbHook", "PlumbOrig");
            Patch(typeof(RabbitHoleMapTag), "get_ContainsNonActiveHouseholdSims", typeof(MtHooks), "OthersHook", "OthersOrig");
            Patch(typeof(RabbitHoleMapTag), "get_SimsInside", typeof(MtHooks), "InsideHook", "InsideOrig");
            Patch(typeof(RabbitHoleMapTag), "get_LotAddress", typeof(MtHooks), "AddrHook", "AddrOrig");
            Patch(typeof(MapTagsModel), "GetRabbitHoleIconKey", typeof(MtHooks), "IconHook", "IconOrig");
            Patch(typeof(MapTagsModel), "GetAdditionalRabbitHoleIconKeys", typeof(MtHooks), "IconsHook", "IconsOrig");
            Patch(typeof(MapTagWin), "Update", typeof(MtHooks), "WinHook", "WinOrig");
        }

        static MtRec MtOf(MapTag t)
        {
            MtRec r;
            return sMt.Count != 0 && t != null && sMt.TryGetValue(t, out r) ? r : null;
        }

        // the prototype of an out rabbit hole's type: null = the type's tag cannot be served (Reset pages its rows in)
        static RabbitHole MtProto(Type t)
        {
            RabbitHole p;
            if (t == null) return null;
            if (sMtProto.TryGetValue(t, out p)) return p;
            p = null;
            try
            {
                MethodInfo c = t.GetMethod("CreateMapTag", new Type[] { typeof(Sim) });
                RabbitHole x = FormatterServices.GetUninitializedObject(t) as RabbitHole;
                bool tuning = x != null && x.RabbitHoleTuning != null;
                if (CloudedMapTagCore.Servable(c == null || c.DeclaringType != typeof(RabbitHole), tuning)) p = x;
            }
            catch (Exception) { p = null; }
            sMtProto[t] = p;
            if (p == null) ShortcutLog("maptag: type " + t.FullName + " not servable, its rows page in at Reset");
            return p;
        }

        // inside Reset, the GetObjects(RabbitHole) query: true = answered with loaded objects only (the out ones are tagged after
        // Reset from their records); false = not servable, the caller narrows (pages the rows in) as before
        static bool MtResetQuery()
        {
            if (sMtReset == null || sMtAfterRh) return false;
            List<RhqRec> outs = RhqOut(typeof(RabbitHole));
            if (outs == null) return false;
            Dictionary<ulong, bool> repl = new Dictionary<ulong, bool>();
            List<RhqRec> pend = new List<RhqRec>();
            foreach (RhqRec e in outs)
            {
                RabbitHole p = MtProto(e.Type);
                if (p == null) return false;
                RabbitHole.RabbitHoleTuningClass tu = p.RabbitHoleTuning;
                if (!tu.kHasMaptag) continue;
                pend.Add(e);
                if (tu.kReplaceLotMaptag) repl[e.Lot] = true;
            }
            sMtPend = pend; sMtReplace = repl; sMtAfterRh = true;
            return true;
        }

        static void MtAddPending(MapTagManager m)
        {
            List<RhqRec> pend = sMtPend;
            sMtPend = null;
            if (pend == null || m == null || m.Actor == null) return;
            foreach (RhqRec e in pend)
            {
                RabbitHoleMapTag t = new RabbitHoleMapTag(null, m.Actor);   // EA's own class and constructor; target null
                MtRec r = new MtRec();
                r.Lot = e.Lot; r.Obj = e.Obj; r.Type = e.Type; r.Pos = e.Pos;
                sMt[t] = r;
                if (m.AddTag(t) != t) sMt.Remove(t);   // a tag with that id already there (EA's dedupe by ObjectGuid)
                else sMtAdded++;
            }
        }

        // tags of m whose EA list ClearMaptags empties: leave the reattach list
        static void MtDropOwner(Sim actor)
        {
            List<MapTag> drop = new List<MapTag>();
            foreach (MapTag t in sMt.Keys) if (t.Owner == actor || t.Owner == null) drop.Add(t);
            foreach (MapTag t in drop) sMt.Remove(t);
        }

        static MethodInfo sMtOnDestroy;   // EA's private MapTag.OnObjectDestroy: equal delegates (same target + method) unsubscribe EA's own
        static Delegate MtHandler(MapTag t) { return Bind(sMtDisposed.EventHandlerType, t, sMtOnDestroy); }

        // page-in: back to EA's state (target set, destroy subscribed); the object gone or of another type = dangling: EA's tag
        // leaves the manager and EA's own AddTag remakes one for each rabbit hole now on the lot
        // lotIn false (a page-in that failed): attach only when the object is there anyway, else the tag stays clouded (no dangling
        // verdict on a lot that is not in) and reattaches when the lot comes in by another path
        static bool MtAttach(MapTag t, MtRec r, bool lotIn)
        {
            GameObject o = null;
            try { o = GameObject.GetObject<GameObject>(new ObjectGuid(r.Obj)); } catch (Exception) { }
            bool same = o != null && o.GetType() == r.Type;
            if (!same && !lotIn) return false;
            sMt.Remove(t);
            if (same)
            {
                sMtTargetField.SetValue(t, o);
                try { sMtDisposed.AddEventHandler(o, MtHandler(t)); } catch (Exception) { ShortcutLog("maptag: re-subscribe threw"); }
                sMtReattached++;
                return true;
            }
            sMtDangling++;
            string l = "maptag: dangling obj=" + r.Obj.ToString("X") + " lot=" + r.Lot.ToString("X");
            ShortcutLog(l); DiagLine(l);
            MapTagManager m = t.Owner == null ? null : t.Owner.MapTagManager;
            if (m == null) return false;
            if (m.GetTag(new ObjectGuid(r.Obj)) == t) m.RemoveTag(t);
            Lot lot = LotManager.GetLot(r.Lot);
            if (lot == null) return false;
            foreach (RabbitHole rh in lot.GetObjects<RabbitHole>())
                if (rh != null && rh.RabbitHoleTuning != null && rh.RabbitHoleTuning.kHasMaptag && !m.HasTag(rh)) m.AddTag(rh);
            return false;
        }

        static void MtReattachLot(ulong lot, bool lotIn)
        {
            List<KeyValuePair<MapTag, MtRec>> hit = new List<KeyValuePair<MapTag, MtRec>>();
            foreach (KeyValuePair<MapTag, MtRec> kv in sMt) if (kv.Value.Lot == lot) hit.Add(kv);
            foreach (KeyValuePair<MapTag, MtRec> kv in hit) MtAttach(kv.Key, kv.Value, lotIn);
        }

        // each step: tags whose lot came in by any path (camera, save page-all, another reader) reattach
        static void MtSweep()
        {
            if (sMt.Count == 0 || sRhPaging || OnWorker()) return;
            Dictionary<ulong, bool> lots = new Dictionary<ulong, bool>();
            foreach (MtRec r in sMt.Values) lots[r.Lot] = true;
            foreach (ulong lot in lots.Keys) if (CbIndex(lot) < 0) MtReattachLot(lot, true);
        }

        // a getter that needs the object: page the lot in first (bounded retries), then the caller reads EA's field.
        // Worker thread (autshadow M5, the only managed code off the sim thread): no page-in there; the pass aborts, its result is
        // thrown away and the sim thread runs the same scoring, where this read pages in (never a null the game keeps).
        // Page-in failed every try: the lot is pinned in for the session (no re-cloud) and reattaches when it comes in by any
        // path; if its object is in the world anyway the caller gets it, else the caller sees EA's answer for a gone target.
        static void MtNeed(MapTag t, MtRec r, string what)
        {
            if (OnWorker()) { sMtWorker++; AutShadowNative.Abort(kReasonOther); return; }
            string site = MtCaller();
            string kind = CloudedMapTagCore.SiteKind(site);
            bool ok = false;
            int tries = 0;
            while (!ok && CloudedMapTagCore.RetryPageIn(tries)) { tries++; ok = CbPageIn(r.Lot, "maptag " + what); }
            if (ok) { PatchCounters()[1956]++; sRhAnyOut = CbRhOut(); }
            sMtPageIns++;
            if (tries > 1) sMtRetries += tries - 1;
            if (CloudedMapTagCore.FirstSite(sMtSites, site))
            {
                string l = (kind == "unknown" ? "maptag: unknown caller " : "maptag: needs object ") + "asm=" + MtAsm + " site=" + site + " pagein lot=" + r.Lot.ToString("X") + (ok ? "" : " (page-in failed)");
                ShortcutLog(l); DiagLine(l);
            }
            if (CloudedMapTagCore.PinAfter(tries, ok) && !sMtPinned.ContainsKey(r.Lot))
            {
                sMtPinned[r.Lot] = true;
                string l = "maptag: lot=" + r.Lot.ToString("X") + " pinned in for the session (page-in tries=" + tries + " ok=" + ok + ")";
                ShortcutLog(l); DiagLine(l);
            }
            MtReattachLot(r.Lot, ok);
            if (!ok && MtOf(t) != null)
            {
                sMtFailed++;
                string l = "maptag: no object for lot=" + r.Lot.ToString("X") + " obj=" + r.Obj.ToString("X") + " after " + tries + " page-in tries: EA's answer for a gone target";
                ShortcutLog(l); DiagLine(l);
            }
        }

        static string MtAsm = "?";
        // the first frame outside our hooks and the hooked getter itself: "<type>.<method>" (asm in MtAsm); runs once per page-in
        static string MtCaller()
        {
            MtAsm = "?";
            try
            {
                for (int i = 1; i < 16; i++)
                {
                    MethodBase m = new StackFrame(i, false).GetMethod();
                    if (m == null) return "?";
                    Type d = m.DeclaringType;
                    if (d == null || d.FullName.StartsWith("Ts3Fixes.")) continue;
                    if (typeof(MapTag).IsAssignableFrom(d) && m.Name == "get_Target") continue;
                    MtAsm = d.Assembly.GetName().Name;
                    return d.FullName + "." + m.Name;
                }
            }
            catch (Exception) { }
            return "?";
        }

        // ---- re-cloud page-out (called from RhRecloudRefusal / RhRecloudDetach) ----
        static List<MapTagManager> MtManagers()
        {
            List<MapTagManager> ms = new List<MapTagManager>();
            foreach (Sim s in Sims3.Gameplay.Queries.GetObjects<Sim>()) if (s != null && s.MapTagManager != null && !ms.Contains(s.MapTagManager)) ms.Add(s.MapTagManager);
            return ms;
        }

        static bool MtOnLot(GameObject o, Lot lot) { return o != null && !(o is Lot) && o.LotCurrent == lot; }

        public static string MtRecloudRefusal(Lot lot)
        {
            if (!MtOn() || lot == null) return null;
            if (sMtPinned.ContainsKey(lot.LotId)) return "map tag page-in failed on this lot earlier (pinned in for the session)";
            int other = 0;
            try
            {
                foreach (MapTagManager m in MtManagers())
                    foreach (IMapTag it in m.GetCurrentMapTags())
                    {
                        MapTag t = it as MapTag;
                        if (t == null || MtOf(t) != null) continue;
                        if (MtOnLot(sMtTargetField.GetValue(t) as GameObject, lot) && t.GetType() != typeof(RabbitHoleMapTag)) other++;
                    }
            }
            catch (Exception) { return "map tag check threw"; }
            return CloudedMapTagCore.PageOutRefusal(other);
        }

        // right before the lot's objects are destroyed: rabbit-hole tags keep their place in EA's manager, unsubscribed
        public static int MtRelease(Lot lot)
        {
            if (!MtOn() || lot == null) return 0;
            int n = 0;
            foreach (MapTagManager m in MtManagers())
                foreach (IMapTag it in m.GetCurrentMapTags())
                {
                    MapTag t = it as MapTag;
                    if (t == null || t.GetType() != typeof(RabbitHoleMapTag) || MtOf(t) != null) continue;
                    GameObject o = sMtTargetField.GetValue(t) as GameObject;
                    if (!MtOnLot(o, lot)) continue;
                    MtRec r = new MtRec();
                    r.Lot = lot.LotId; r.Obj = o.ObjectId.Value; r.Type = o.GetType(); r.Pos = o.Position; r.Tag = MtVanillaPos(o);
                    try { sMtDisposed.RemoveEventHandler(o, MtHandler(t)); }
                    catch (Exception) { continue; }   // cannot unsubscribe: leave EA's tag as is (EA drops it at the destroy)
                    sMt[t] = r;   // before the field goes: the manager key (ObjectGuid) stays the same
                    sMtTargetField.SetValue(t, null);
                    MtProto(r.Type);
                    n++;
                }
            sMtReleased += n;
            return n;
        }

        // EA's draw point for an object tag (MapTagController.GetMaptagPos): box centre, y at the box top; Invalid when unread
        static Vector3 MtVanillaPos(GameObject o)
        {
            try
            {
                IUIManager g = sMtGui == null ? null : sMtGui.GetValue(null) as IUIManager;
                Vector3 lo = default(Vector3), hi = default(Vector3);
                if (g == null || !g.GetMapTagInfo(o.ObjectId.Value, ref lo, ref hi)) return Vector3.Invalid;
                Vector3 c = (lo + hi) * 0.5f;
                c.y += (hi.y - lo.y) * 0.5f;
                return c;
            }
            catch (Exception) { return Vector3.Invalid; }
        }

        // ---- save (OptionsModel.SaveGameSynchronous: Save, Save As and the async SaveGameTask all write inside it) ----
        // EA never saves a tag through the manager (mMapTagList and the other tag fields are [Persistable(false)]); a tag reaches a save
        // only through the owner's ObjectDisposed list (OnAddedToManager subscribes OnOwnerDestroy). Lots that are in reattach first
        // (sweep); a tag still clouded leaves the owner's list for the write and is back right after, so no tag with a null target
        // is written and no mod data either. After a load EA's Reset rebuilds every tag anyway.
        static List<MapTag> MtSaveBegin()
        {
            if (!MtOn() || sMt.Count == 0) return null;
            MtSweep();
            List<MapTag> off = new List<MapTag>();
            foreach (MapTag t in new List<MapTag>(sMt.Keys))
            {
                Sim o = t.Owner;
                if (o == null) continue;
                try { sMtDisposed.RemoveEventHandler(o, Bind(sMtDisposed.EventHandlerType, t, sMtOnOwner)); off.Add(t); }
                catch (Exception) { ShortcutLog("maptag: save unsubscribe threw"); }
            }
            sMtSaveOut += off.Count;
            if (off.Count > 0) { string l = "maptag: save, clouded tags kept out of the write n=" + off.Count; ShortcutLog(l); DiagLine(l); }
            return off;
        }

        static void MtSaveEnd(List<MapTag> off)
        {
            if (off == null) return;
            foreach (MapTag t in off)
                if (t.Owner != null) try { sMtDisposed.AddEventHandler(t.Owner, Bind(sMtDisposed.EventHandlerType, t, sMtOnOwner)); } catch (Exception) { ShortcutLog("maptag: save re-subscribe threw"); }
        }

        public class MtSaveHook
        {
            public bool SaveHook(bool forceUseSaveName, bool forceSaveAs)
            {
                List<MapTag> off = null;
                try { off = MtSaveBegin(); } catch (Exception) { }   // never block a save
                try { return SaveOrig(forceUseSaveName, forceSaveAs); }
                finally { try { MtSaveEnd(off); } catch (Exception) { } }
            }
            public bool SaveOrig(bool forceUseSaveName, bool forceSaveAs) { return false; } // OptionsModel.SaveGameSynchronous(bool, bool)
        }

        static string MtStats()
        {
            int clouded = sMt.Count;
            string s = "cloudedborn: maptagstats on " + MtOn() + " clouded " + clouded + " added " + sMtAdded + " served " + sMtServed + " pageins " + sMtPageIns
                + " reattached " + sMtReattached + " dangling " + sMtDangling + " released " + sMtReleased + " retries " + sMtRetries + " failed " + sMtFailed
                + " worker " + sMtWorker + " pinned " + sMtPinned.Count + " saveout " + sMtSaveOut;
            foreach (KeyValuePair<string, int> kv in sMtSites) s += " | " + CloudedMapTagCore.SiteKind(kv.Key) + " " + kv.Key + " x" + kv.Value;
            return s;
        }

        // harness ops: maptagreset = EA's Reset on the active manager (as a household switch does), then the stats;
        // maptagpos-base (vanilla control game, every lot in) stores EA's draw point per rabbit hole; maptagpos compares the
        // clouded tags' served position with it (kept across worlds, test only)
        static readonly Dictionary<ulong, Vector3> sMtBase = new Dictionary<ulong, Vector3>();
        static string MtCheck(string op)
        {
            if (op == "maptagreset")
            {
                MapTagManager m = MapTagManager.ActiveMapTagManager;
                if (m == null) return "cloudedborn: maptagreset no active manager";
                m.Reset();
                return MtStats();
            }
            if (op == "maptagpos-base")
            {
                sMtBase.Clear();
                foreach (RabbitHole rh in Sims3.Gameplay.Queries.GetObjects<RabbitHole>())
                {
                    if (rh == null) continue;
                    Vector3 v = MtVanillaPos(rh);
                    if (v != Vector3.Invalid) sMtBase[rh.ObjectId.Value] = v;
                }
                return "cloudedborn: maptagpos-base stored " + sMtBase.Count;
            }
            int eq = 0, diff = 0, unknown = 0;
            float worst = 0f;
            foreach (KeyValuePair<MapTag, MtRec> kv in sMt)
            {
                Vector3 b;
                if (!sMtBase.TryGetValue(kv.Value.Obj, out b)) { unknown++; continue; }
                Vector3 p = kv.Key.Position;
                float d = Math.Max(Math.Abs(p.x - b.x), Math.Max(Math.Abs(p.y - b.y), Math.Abs(p.z - b.z)));
                if (d > worst) worst = d;
                if (d <= 0.01f) eq++; else diff++;
            }
            return "cloudedborn: maptagpos equal " + eq + " differs " + diff + " unknown " + unknown + " worst " + worst.ToString("F2");
        }

        // harness op maptagprobe: an outside read of a clouded tag's Target (the frames above are the harness, not ours): pages in
        static string MtProbe()
        {
            foreach (KeyValuePair<MapTag, MtRec> kv in new List<KeyValuePair<MapTag, MtRec>>(sMt))
            {
                ulong want = kv.Value.Obj;
                GameObject o = kv.Key.Target;
                return "cloudedborn: maptagprobe obj=" + want.ToString("X") + " got=" + (o == null ? "null" : o.ObjectId.Value.ToString("X") + " " + o.GetType().Name) + " real=" + (o != null && o.ObjectId.Value == want) + " clouded=" + (MtOf(kv.Key) != null);
            }
            return "cloudedborn: maptagprobe none";
        }

        public static class MtHooks
        {
            public static void ResetHook(MapTagManager m)
            {
                if (!MtLive() || m == null) { ResetOrig(m); return; }
                MtDropOwner(m.Actor);
                sMtReset = m; sMtAfterRh = false; sMtPend = null; sMtReplace = null;
                try { ResetOrig(m); }
                finally { sMtReset = null; sMtAfterRh = false; sMtReplace = null; }
                MtAddPending(m);
            }
            public static void ResetOrig(MapTagManager m) { }

            public static MapTag AddSupHook(MapTagManager m, ISupportMapTags o)
            {
                Lot lot = o as Lot;
                if (lot != null && sMtReset == m && sMtReplace != null && CloudedMapTagCore.SuppressLotTag(true, sMtAfterRh, true, sMtReplace.ContainsKey(lot.LotId))) return null;
                return AddSupOrig(m, o);
            }
            public static MapTag AddSupOrig(MapTagManager m, ISupportMapTags o) { return null; }

            public static GameObject TargetHook(MapTag t)
            {
                MtRec r = MtOf(t);
                if (r != null) MtNeed(t, r, "target");
                return TargetOrig(t);
            }
            public static GameObject TargetOrig(MapTag t) { return null; }

            public static ObjectGuid GuidHook(MapTag t)
            {
                MtRec r = MtOf(t);
                if (r == null) return GuidOrig(t);
                sMtServed++;
                return CloudedMapTagCore.GuidHidden(true, sMtWin > 0) ? ObjectGuid.InvalidObjectGuid : new ObjectGuid(r.Obj);
            }
            public static ObjectGuid GuidOrig(MapTag t) { return ObjectGuid.InvalidObjectGuid; }

            public static ulong LotIdHook(MapTag t) { return MtOf(t) != null ? 0uL : LotIdOrig(t); }   // EA: 0 unless the target is a Lot
            public static ulong LotIdOrig(MapTag t) { return 0; }
            public static bool CustomHook(MapTag t) { return MtOf(t) != null || CustomOrig(t); }
            public static bool CustomOrig(MapTag t) { return false; }
            public static Vector3 PosHook(MapTag t) { MtRec r = MtOf(t); return r == null ? PosOrig(t) : r.Tag != Vector3.Invalid ? r.Tag : r.Pos; }
            public static Vector3 PosOrig(MapTag t) { return Vector3.Invalid; }

            public static MapTagFilterType FilterHook(RabbitHoleMapTag t)
            {
                MtRec r = MtOf(t);
                RabbitHole p = r == null ? null : MtProto(r.Type);
                if (p == null) return FilterOrig(t);
                sMtServed++;
                MapTagFilterType f = p.RabbitHoleTuning.MapTagFilterType;   // nobody inside an out lot: no household / plumbob bits
                if (t.Owner != null && GameUtils.GetCurrentWorld() == t.Owner.SimDescription.HomeWorld && p.RabbitHoleTuning.kCanInvestHere) f |= MapTagFilterType.RealEstate;
                return f;
            }
            public static MapTagFilterType FilterOrig(RabbitHoleMapTag t) { return MapTagFilterType.Work; }

            public static bool AlwaysHook(RabbitHoleMapTag t)
            {
                MtRec r = MtOf(t);
                if (r == null) return AlwaysOrig(t);
                sMtServed++;
                Sim o = t.Owner;
                if (o != null && typeof(IHospital).IsAssignableFrom(r.Type) && o.BuffManager != null && o.BuffManager.HasElement(BuffNames.BabyIsComing)) return true;
                if (o != null && typeof(IScienceLab).IsAssignableFrom(r.Type) && o.Inventory != null && (o.Inventory.Find<IVoucherCloneMe>() != null || o.Inventory.Find<IPetVoucherCloneMe>() != null) && o.OccultManager != null && !o.OccultManager.HasAnyOccultType()) return true;
                return t.AlwaysShowTime > 0f;   // MapTag.AlwaysShow
            }
            public static bool AlwaysOrig(RabbitHoleMapTag t) { return false; }

            public static bool PlumbHook(RabbitHoleMapTag t) { return MtOf(t) == null && PlumbOrig(t); }
            public static bool PlumbOrig(RabbitHoleMapTag t) { return false; }
            public static bool OthersHook(RabbitHoleMapTag t) { return MtOf(t) == null && OthersOrig(t); }
            public static bool OthersOrig(RabbitHoleMapTag t) { return false; }
            public static List<ObjectGuid> InsideHook(RabbitHoleMapTag t) { return MtOf(t) != null ? new List<ObjectGuid>() : InsideOrig(t); }
            public static List<ObjectGuid> InsideOrig(RabbitHoleMapTag t) { return null; }
            public static string AddrHook(RabbitHoleMapTag t)
            {
                MtRec r = MtOf(t);
                if (r == null) return AddrOrig(t);
                Lot lot = LotManager.GetLot(r.Lot);
                return lot != null ? lot.Address : string.Empty;
            }
            public static string AddrOrig(RabbitHoleMapTag t) { return null; }

            public static ResourceKey IconHook(MapTagsModel m, IMapTag tag)
            {
                MtRec r = MtOf(tag as MapTag);
                RabbitHole p = r == null ? null : MtProto(r.Type);
                if (p == null || tag.TagType != MapTagType.RabbitHole) return IconOrig(m, tag);
                sMtServed++;
                return p.RabbitHoleMapTagIconKey;
            }
            public static ResourceKey IconOrig(MapTagsModel m, IMapTag tag) { return ResourceKey.kInvalidResourceKey; }
            public static ResourceKey[] IconsHook(MapTagsModel m, IMapTag tag)
            {
                MtRec r = MtOf(tag as MapTag);
                RabbitHole p = r == null ? null : MtProto(r.Type);
                if (p == null || tag.TagType != MapTagType.RabbitHole) return IconsOrig(m, tag);
                return p.AdditionalRabbitHoleMapTagIconKeys;
            }
            public static ResourceKey[] IconsOrig(MapTagsModel m, IMapTag tag) { return null; }

            public static void WinHook(MapTagWin w)
            {
                if (sMt.Count == 0) { WinOrig(w); return; }
                sMtWin++;
                try { WinOrig(w); } finally { sMtWin--; }
            }
            public static void WinOrig(MapTagWin w) { }
        }
    }
}
