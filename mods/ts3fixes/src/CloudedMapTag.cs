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
    // work tags are never clouded. Save: every lot pages in before a save (sec. 58.2), the sweep reattaches before the write.
    public static partial class Fixes
    {
        static bool MtOn() { return RhqOn() && Instantiator.kCloudedMapTags; }
        static bool MtLive() { return MtOn() && !sRhPaging && !OnWorker(); }

        sealed class MtRec { public ulong Lot, Obj; public Type Type; public Vector3 Pos; }
        static readonly Dictionary<MapTag, MtRec> sMt = new Dictionary<MapTag, MtRec>();   // the reattach list: clouded tag -> record
        static readonly Dictionary<Type, RabbitHole> sMtProto = new Dictionary<Type, RabbitHole>();   // null value = not servable
        static readonly Dictionary<string, int> sMtSites = new Dictionary<string, int>();
        static MapTagManager sMtReset;          // inside MapTagManager.Reset (sim thread only; per-caller flag, no stack read)
        static bool sMtAfterRh;                 // its rabbit-hole query answered
        static List<RhqRec> sMtPend;            // out rabbit holes to tag after Reset
        static Dictionary<ulong, bool> sMtReplace;   // lots whose out rabbit hole replaces the lot tag
        static int sMtWin;                      // inside MapTagWin.Update
        static long sMtServed, sMtPageIns, sMtAdded, sMtReattached, sMtDangling, sMtReleased;
        static FieldInfo sMtTargetField;
        static EventInfo sMtDisposed;

        static void MtReset() { sMt.Clear(); sMtSites.Clear(); sMtReset = null; sMtPend = null; sMtReplace = null; sMtWin = 0; sMtServed = sMtPageIns = sMtAdded = sMtReattached = sMtDangling = sMtReleased = 0; }

        static void ApplyCloudedMapTags()
        {
            sMtTargetField = typeof(MapTag).GetField("mTargetObject", BindingFlags.Instance | BindingFlags.NonPublic);
            sMtDisposed = typeof(GameObject).GetEvent("ObjectDisposed", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            sMtOnDestroy = typeof(MapTag).GetMethod("OnObjectDestroy", BindingFlags.Instance | BindingFlags.NonPublic);
            if (sMtTargetField == null || sMtDisposed == null || sMtOnDestroy == null) { ShortcutLog("maptag: MapTag.mTargetObject / ObjectDisposed not found, not installed"); return; }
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
        static void MtAttach(MapTag t, MtRec r)
        {
            sMt.Remove(t);
            GameObject o = null;
            try { o = GameObject.GetObject<GameObject>(new ObjectGuid(r.Obj)); } catch (Exception) { }
            if (o != null && o.GetType() == r.Type)
            {
                sMtTargetField.SetValue(t, o);
                try { sMtDisposed.AddEventHandler(o, MtHandler(t)); } catch (Exception) { ShortcutLog("maptag: re-subscribe threw"); }
                sMtReattached++;
                return;
            }
            sMtDangling++;
            string l = "maptag: dangling obj=" + r.Obj.ToString("X") + " lot=" + r.Lot.ToString("X");
            ShortcutLog(l); DiagLine(l);
            MapTagManager m = t.Owner == null ? null : t.Owner.MapTagManager;
            if (m == null) return;
            if (m.GetTag(new ObjectGuid(r.Obj)) == t) m.RemoveTag(t);
            Lot lot = LotManager.GetLot(r.Lot);
            if (lot == null) return;
            foreach (RabbitHole rh in lot.GetObjects<RabbitHole>())
                if (rh != null && rh.RabbitHoleTuning != null && rh.RabbitHoleTuning.kHasMaptag && !m.HasTag(rh)) m.AddTag(rh);
        }

        static void MtReattachLot(ulong lot)
        {
            List<KeyValuePair<MapTag, MtRec>> hit = new List<KeyValuePair<MapTag, MtRec>>();
            foreach (KeyValuePair<MapTag, MtRec> kv in sMt) if (kv.Value.Lot == lot) hit.Add(kv);
            foreach (KeyValuePair<MapTag, MtRec> kv in hit) MtAttach(kv.Key, kv.Value);
        }

        // each step: tags whose lot came in by any path (camera, save page-all, another reader) reattach
        static void MtSweep()
        {
            if (sMt.Count == 0 || sRhPaging || OnWorker()) return;
            Dictionary<ulong, bool> lots = new Dictionary<ulong, bool>();
            foreach (MtRec r in sMt.Values) lots[r.Lot] = true;
            foreach (ulong lot in lots.Keys) if (CbIndex(lot) < 0) MtReattachLot(lot);
        }

        // a getter that needs the object: page the lot in first, then the caller reads EA's field
        static void MtNeed(MapTag t, MtRec r, string what)
        {
            string site = MtCaller();
            string kind = CloudedMapTagCore.SiteKind(site);
            bool ok = false;
            if (!OnWorker()) { ok = CbPageIn(r.Lot, "maptag " + what); if (ok) { PatchCounters()[1956]++; sRhAnyOut = CbRhOut(); } }
            sMtPageIns++;
            if (CloudedMapTagCore.FirstSite(sMtSites, site))
            {
                string l = (kind == "unknown" ? "maptag: unknown caller " : "maptag: needs object ") + "asm=" + MtAsm + " site=" + site + " pagein lot=" + r.Lot.ToString("X") + (ok ? "" : " (page-in failed)");
                ShortcutLog(l); DiagLine(l);
            }
            if (ok) MtReattachLot(r.Lot);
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
                    r.Lot = lot.LotId; r.Obj = o.ObjectId.Value; r.Type = o.GetType(); r.Pos = o.Position;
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

        static string MtStats()
        {
            int clouded = sMt.Count;
            string s = "cloudedborn: maptagstats on " + MtOn() + " clouded " + clouded + " added " + sMtAdded + " served " + sMtServed + " pageins " + sMtPageIns
                + " reattached " + sMtReattached + " dangling " + sMtDangling + " released " + sMtReleased;
            foreach (KeyValuePair<string, int> kv in sMtSites) s += " | " + CloudedMapTagCore.SiteKind(kv.Key) + " " + kv.Key + " x" + kv.Value;
            return s;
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
            public static Vector3 PosHook(MapTag t) { MtRec r = MtOf(t); return r != null ? r.Pos : PosOrig(t); }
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
