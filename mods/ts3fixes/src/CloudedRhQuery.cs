using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Core;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // docs/370 sec. 56 kCloudedRabbitHoleDeferredQuery (default off; needs kCloudedRabbitHoleLive): a rabbit-hole query pages in only
    // what its caller uses, instead of every out rabbit-hole row (sec. 55 (b)).
    //   records: the mark writes one record per rabbit hole of a proxy row into the skip list (object id, type key, position);
    //       the object id survives a page-in (stream create restores it, docs/51 V-613-1 / V-613-3).
    //   class 1 count: CountGlobalObjects = loaded + records (exact); exists sites (GetObjects, caller in the table) page in one lot
    //       only when nothing loaded matches.
    //   class 3 pick: the hooked pick helpers run the pick on loaded objects + records and page in only the winner's lot.
    //   class 2 / 4 and every caller not in the table: page in every out row, as sec. 55 (fail closed).
    // Records missing, unreadable or incomplete (an out rabbit-hole row with none, an unknown type key) = fail closed.
    // The result is the vanilla result for every caller (household, selected and unknown Sims included): no scope rule needed.
    public static partial class Fixes
    {
        static bool RhqOn() { return RhLiveOn() && Instantiator.kCloudedRabbitHoleDeferredQuery; }

        sealed class RhqRec { public ulong Lot, Obj, Guid; public Type Type; public Vector3 Pos; }   // Guid = RabbitHoleType, Pos = proxy position
        static List<RhqRec> sRhqRecs;          // null = not read this world
        static bool sRhqBad;                   // records unusable this world: fail closed
        static readonly Dictionary<string, int[]> sRhqSites = new Dictionary<string, int[]>();   // site -> calls, page-ins, class
        static readonly int[] sRhqClass = new int[5 * 2];   // per class: calls, page-ins
        static bool tRhqPass;   // inside a hooked helper (sim thread only; the game's Mono has no thread statics): inner queries pass through

        static void RhqReset() { sRhqRecs = null; sRhqBad = false; sRhqSites.Clear(); Array.Clear(sRhqClass, 0, sRhqClass.Length); }

        // ---- mark: one record per rabbit hole of a proxy row (CbMark, after the row is written) ----
        static void RhRecMark(Lot lot)
        {
            if (!RhqOn()) return;
            try
            {
                foreach (RabbitHole rh in lot.GetObjects<RabbitHole>())
                {
                    if (rh == null) continue;
                    ulong id = rh.ObjectId.Value, g = (ulong)rh.Guid;
                    Vector3 p = rh.RabbitHoleProxy != null ? rh.RabbitHoleProxy.Position : rh.Position;   // EA's closest pick reads the proxy
                    uint key = CloudedRhQueryCore.TypeHash(rh.GetType().FullName);
                    if (CloudedNative.Mark(7, Lo(lot.LotId), Hi(lot.LotId), Lo(id), Hi(id), key, Lo(g)) <= 0) return;
                    CloudedNative.Mark(8, Lo(lot.LotId), Hi(lot.LotId), CloudedRhQueryCore.FloatBits(p.x), CloudedRhQueryCore.FloatBits(p.y), CloudedRhQueryCore.FloatBits(p.z), Hi(g));
                }
            }
            catch (Exception x) { ShortcutLog("rhquery: mark threw " + x.GetType().Name); }
        }

        // ---- records of this world's skip list (read once; rows paged in since are skipped at use) ----
        static List<RhqRec> RhqRecs()
        {
            if (sRhqBad) return null;
            if (sRhqRecs != null) return sRhqRecs;
            try
            {
                Dictionary<uint, Type> types = new Dictionary<uint, Type>();
                foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type[] ts;
                    try { ts = a.GetTypes(); } catch (ReflectionTypeLoadException x) { ts = x.Types; }
                    foreach (Type t in ts) if (t != null && typeof(RabbitHole).IsAssignableFrom(t)) types[CloudedRhQueryCore.TypeHash(t.FullName)] = t;
                }
                List<RhqRec> r = new List<RhqRec>();
                int n = (int)CloudedNative.RhRec(-1, 0);
                for (int i = 0; i < n; i++)
                {
                    RhqRec e = new RhqRec();
                    e.Lot = CloudedNative.RhRec(i, 0) | (ulong)CloudedNative.RhRec(i, 1) << 32;
                    e.Obj = CloudedNative.RhRec(i, 2) | (ulong)CloudedNative.RhRec(i, 3) << 32;
                    if (!types.TryGetValue(CloudedNative.RhRec(i, 4), out e.Type)) { sRhqBad = true; ShortcutLog("rhquery: record type unknown, fail closed"); return null; }
                    e.Guid = CloudedNative.RhRec(i, 5) | (ulong)CloudedNative.RhRec(i, 9) << 32;
                    e.Pos = new Vector3(CloudedRhQueryCore.BitsFloat(CloudedNative.RhRec(i, 6)), CloudedRhQueryCore.BitsFloat(CloudedNative.RhRec(i, 7)), CloudedRhQueryCore.BitsFloat(CloudedNative.RhRec(i, 8)));
                    r.Add(e);
                }
                sRhqRecs = r;
                string l = "cloudedborn: rhquery records " + r.Count;
                ShortcutLog(l); DiagLine(l);
                return r;
            }
            catch (Exception x) { sRhqBad = true; ShortcutLog("rhquery: records threw " + x.GetType().Name + ", fail closed"); return null; }
        }

        // the records of the rows still out whose type answers t (and RabbitHoleType g unless Any); null = unusable: fail closed
        static List<RhqRec> RhqOut(Type t) { return RhqOut(t, RabbitHoleType.Any); }
        static List<RhqRec> RhqOut(Type t, RabbitHoleType g)
        {
            List<RhqRec> all = RhqRecs();
            if (all == null) return null;
            Dictionary<ulong, bool> rows = new Dictionary<ulong, bool>();
            int c = CbCount();
            for (int i = 0; i < c; i++) { ulong id = CloudedNative.Id(i); if (CbIsProxy(id, CloudedReaderProxyCore.kPxRabbitHole)) rows[id] = false; }
            List<RhqRec> r = new List<RhqRec>();
            foreach (RhqRec e in all)
            {
                if (!rows.ContainsKey(e.Lot)) continue;
                rows[e.Lot] = true;
                if (t.IsAssignableFrom(e.Type) && (g == RabbitHoleType.Any || e.Guid == (ulong)g)) r.Add(e);
            }
            int with = 0;
            foreach (bool b in rows.Values) if (b) with++;
            return CloudedRhQueryCore.Complete(rows.Count, with) ? r : null;
        }

        static void RhqNote(int cls, string site, int pageins)
        {
            if (cls < 0 || cls > 4) cls = 0;
            sRhqClass[cls * 2]++; sRhqClass[cls * 2 + 1] += pageins;
            int[] s;
            if (!sRhqSites.TryGetValue(site, out s))
            {
                sRhqSites[site] = s = new int[3];
                string l = "cloudedborn: rhquery: class=" + cls + " site=" + site + " pagein=" + pageins;   // first call per site only
                ShortcutLog(l); DiagLine(l);
            }
            s[0]++; s[1] += pageins; s[2] = cls;
        }

        // the first frame outside the query wrappers and our hooks: "<type>.<method>"
        static string RhqCaller()
        {
            try
            {
                for (int i = 1; i < 12; i++)
                {
                    MethodBase m = new StackFrame(i, false).GetMethod();
                    if (m == null) return "?";
                    Type d = m.DeclaringType;
                    if (d == null) continue;
                    string ns = d.FullName;
                    if (ns.StartsWith("Ts3Fixes.") || ns == "Sims3.SimIFace.Queries" || ns == "Sims3.Gameplay.Queries" || ns == "ScriptCore.Queries") continue;
                    if (d == typeof(RabbitHole) && m.Name.StartsWith("Get") && m.Name.Contains("RabbitHole")) continue;   // the helpers: their caller decides
                    return ns + "." + m.Name;
                }
            }
            catch (Exception) { }
            return "?";
        }

        static bool RhqPageOne(ulong lot, string why)
        {
            bool ok = CbPageIn(lot, why);
            if (ok) PatchCounters()[1956]++;
            sRhAnyOut = CbRhOut();
            return ok;
        }

        // GetObjects(Type) of a rabbit-hole type with rows out: true = handled (no page-in of every row)
        // false = not handled: the caller pages in (RhqNarrow) and notes site / cls with the page-ins
        static bool RhqObjects(Type t, out string site, out int cls)
        {
            site = RhqCaller();
            cls = CloudedRhQueryCore.Classify(site);
            if (cls != CloudedRhQueryCore.kCount) return false;
            List<RhqRec> outs = RhqOut(t);
            if (outs == null) { site += " (records)"; cls = CloudedRhQueryCore.kUnknown; return false; }
            int loaded = (int)RhLiveQueryHook.CountOrig(t);
            int k = CloudedRhQueryCore.ExistsPick(loaded, outs.Count);
            RhqNote(cls, site, k >= 0 && RhqPageOne(outs[k].Lot, "query exists " + t.Name) ? 1 : 0);
            return true;
        }

        static int RhOutRows()
        {
            int n = 0, c = CbCount();
            for (int i = 0; i < c; i++) if (CbIsProxy(CloudedNative.Id(i), CloudedReaderProxyCore.kPxRabbitHole)) n++;
            return n;
        }

        // CountGlobalObjects(Type): loaded + records, no page-in; -1 = records unusable (fail closed)
        static int RhqCount(Type t)
        {
            List<RhqRec> outs = RhqOut(t);
            if (outs == null) return -1;
            RhqNote(CloudedRhQueryCore.kCount, "count " + t.Name, 0);
            return outs.Count;
        }

        // the rows to page in for a query of t (RabbitHoleType g): only rows holding a matching record (exact: no other row adds to
        // the result); every out rabbit-hole row when the records are unusable (sec. 55). Returns the page-ins.
        static int RhqNarrow(Type t, RabbitHoleType g, string why)
        {
            List<RhqRec> outs = RhqOut(t, g);
            int before = RhOutRows();
            if (outs == null) RhPageRows(f => true, why);
            else
            {
                Dictionary<ulong, bool> lots = new Dictionary<ulong, bool>();
                foreach (RhqRec e in outs) lots[e.Lot] = true;
                foreach (ulong lot in lots.Keys) RhqPageOne(lot, why);
            }
            sRhAnyOut = CbRhOut();
            return before - RhOutRows();
        }

        static void ApplyCloudedRhQuery()
        {
            // class 1 sites (docs/370 sec. 56.1): the caller only tests "any?" (verified in the decompiled body)
            CloudedRhQueryCore.Site("Sims3.Gameplay.Actors.Sim+GoShopping+Definition.Test", CloudedRhQueryCore.kCount);
            CloudedRhQueryCore.Site("Sims3.Gameplay.Actors.Sim+GoToBookstore+Definition.Test", CloudedRhQueryCore.kCount);
            CloudedRhQueryCore.Site("Sims3.Gameplay.ActorSystems.Pregnancy+TakeToHospital+Definition.Test", CloudedRhQueryCore.kCount);
            CloudedRhQueryCore.Site("Sims3.Gameplay.Careers.AfterschoolActivity.WorldHasSchoolRabbitHole", CloudedRhQueryCore.kCount);
            Patch(typeof(Sims3.SimIFace.Queries), "CountObjects", new Type[] { typeof(Type) }, typeof(RhLiveQueryHook), "CountObjHook", "CountObjOrig");
            Patch(typeof(RabbitHole), "GetRabbitHolesOfType", typeof(RhqHelperHook), "OfTypeHook", "OfTypeOrig");
            Patch(typeof(RabbitHole), "GetClosestRabbitHoleOfType", typeof(RhqHelperHook), "ClosestHook", "ClosestOrig");
        }

        static bool RhqLive() { return RhqOn() && sRhAnyOut && !sRhPaging && !tRhqPass && !OnWorker(); }

        public static class RhqHelperHook
        {
            // H3: class 1 callers get loaded matches, or one lot paged in; every other caller pages in only rows with that type
            public static List<RabbitHole> OfTypeHook(RabbitHoleType t)
            {
                if (!RhqLive()) return OfTypeOrig(t);
                string site = RhqCaller();
                int cls = CloudedRhQueryCore.Classify(site), n = 0;
                tRhqPass = true;
                try
                {
                    List<RhqRec> outs = RhqOut(typeof(RabbitHole), t);
                    if (cls == CloudedRhQueryCore.kCount && outs != null)
                    {
                        List<RabbitHole> l = OfTypeOrig(t);
                        int k = CloudedRhQueryCore.ExistsPick(l.Count, outs.Count);
                        if (k < 0) { RhqNote(cls, site, 0); return l; }
                        n = RhqPageOne(outs[k].Lot, "query exists " + t) ? 1 : 0;
                    }
                    else { if (cls == CloudedRhQueryCore.kCount) cls = CloudedRhQueryCore.kUnknown; n = RhqNarrow(typeof(RabbitHole), t, "query type " + t); }
                    RhqNote(cls, site, n);
                    return OfTypeOrig(t);
                }
                finally { tRhqPass = false; }
            }
            public static List<RabbitHole> OfTypeOrig(RabbitHoleType t) { return null; }

            // H4: the closest pick on loaded proxies + records; only the winner's lot pages in, then EA's body picks it
            public static RabbitHole ClosestHook(RabbitHoleType t, Vector3 pos)
            {
                if (!RhqLive()) return ClosestOrig(t, pos);
                string site = RhqCaller();
                tRhqPass = true;
                try
                {
                    List<RhqRec> outs = RhqOut(typeof(RabbitHole), t);
                    int n;
                    if (outs == null) n = RhqNarrow(typeof(RabbitHole), t, "query closest " + t);
                    else
                    {
                        float best = float.MaxValue;
                        foreach (RabbitHole rh in OfTypeOrig(t))
                            if (rh != null && rh.RabbitHoleProxy != null) best = Math.Min(best, (rh.RabbitHoleProxy.Position - pos).LengthSqr());
                        float[] d = new float[outs.Count];
                        for (int i = 0; i < d.Length; i++) d[i] = (outs[i].Pos - pos).LengthSqr();
                        int k = CloudedRhQueryCore.PickClosest(best, d);
                        n = k >= 0 && RhqPageOne(outs[k].Lot, "query closest " + t) ? 1 : 0;
                    }
                    RhqNote(outs == null ? CloudedRhQueryCore.kUnknown : CloudedRhQueryCore.kPick, site, n);
                    return ClosestOrig(t, pos);
                }
                finally { tRhqPass = false; }
            }
            public static RabbitHole ClosestOrig(RabbitHoleType t, Vector3 pos) { return null; }
        }

        static string RhqStats()
        {
            string s = "cloudedborn: rhqstats on " + RhqOn() + " records " + (sRhqRecs == null ? (sRhqBad ? "bad" : "unread") : sRhqRecs.Count.ToString());
            string[] names = { "unknown", "count", "serve", "pick", "all" };
            for (int c = 0; c < 5; c++) s += " " + names[c] + " " + sRhqClass[c * 2] + "/" + sRhqClass[c * 2 + 1];
            int shown = 0;
            foreach (KeyValuePair<string, int[]> kv in sRhqSites)
                if (shown++ < 12) s += " | " + kv.Key + " c" + kv.Value[2] + " n" + kv.Value[0] + " p" + kv.Value[1];
            return s;
        }
    }
}
