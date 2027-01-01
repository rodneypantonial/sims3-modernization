// Behaviour test of the re-cloud commit's Sim walk (CiWalk / CiLate) and of its refusal gates, pasted from the sources by run.ts
// into fakes of the game types. A "commit" is: the sliced walk, a change in the world, then CiLate.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
namespace Ts3Fixes
{
    public class Household { }
    public class ObjectGuid { public ulong Value; public ObjectGuid(ulong v) { Value = v; } }
    public class GameObject { public ObjectGuid ObjectId = new ObjectGuid(7); public bool HasBeenDestroyed; public Lot LotCurrent; public static T GetObject<T>(ObjectGuid g) where T : class { return new GameObject() as T; } }
    public class Lot : GameObject { public ulong LotId = 1; }
    public class Sim : GameObject { }
    public class CareerLocation { public GameObject Owner; }
    public class Bag { public object A, B; }
    public class SimDescription
    {
        public static List<SimDescription> World = new List<SimDescription>();
        public static List<SimDescription> GetSimDescriptionsInWorld() { return new List<SimDescription>(World); }
        public ulong SimDescriptionId; public Sim CreatedSim; public Household Household; public Bag Holds = new Bag();
    }
    public static class Instantiator { public static bool kCloudedRecloudStampShadow, kCloudedRecloudStampDecide; }
    public static class CloudedIc
    {
        public static bool Fail; public static object Unreadable; public static int Begin;
        public static int RcKeep(int a, uint b, uint c, int d, int e) { return 0; }
        public static void Imposter(uint a, uint b, int c) { }
        public static int OutBegin(uint a, uint b) { return Begin; }
        // the "bytes" of an object: its fields' references
        public static int RecHash(object[] o, int[] a, long[] h, int[] st, int[] sz, int[] b, int from, int n, int threads)
        {
            if (Fail) return -1;
            for (int i = 0; i < n; i++)
            {
                long v = 17;
                foreach (FieldInfo f in o[i].GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                { object x = f.GetValue(o[i]); v = v * 31 + (x == null ? 0 : x is ValueType ? x.GetHashCode() : RuntimeHelpers.GetHashCode(x)); }
                h[i] = v; sz[i] = 8; st[i] = ReferenceEquals(o[i], Unreadable) ? 1 : 0;
            }
            return 0;
        }
    }
    static partial class Host
    {
        sealed class RcByRef : IEqualityComparer<object>
        {
            bool IEqualityComparer<object>.Equals(object a, object b) { return ReferenceEquals(a, b); }
            int IEqualityComparer<object>.GetHashCode(object o) { return RuntimeHelpers.GetHashCode(o); }
        }
        static Dictionary<ulong, bool> sRkKeep;
        static readonly List<string> Log = new List<string>();
        static long CbNowUs() { return System.Diagnostics.Stopwatch.GetTimestamp(); }
        static void DiagLine(string s) { Log.Add(s); }
        static void CbDiag(string s) { Log.Add(s); }
        static bool CiPlayer(SimDescription d) { return d.Household != null; }
        static bool RkKeptRef(GameObject g, CareerLocation cl) { return sRkKeep != null && g != null && sRkKeep.ContainsKey(g.ObjectId.Value); }

        // ---- the gates
        const int kRcRefused = 0, kSmFestRefused = 1;
        static readonly Dictionary<ulong, List<CloudedIdentityCore.Ref>> sCiOut = new Dictionary<ulong, List<CloudedIdentityCore.Ref>>();
        static int sCiAttached, sCiDangling, Releases; static bool Attached, BadAttach, sRcDamaged, sRcNativeFault;
        static string AcSays, RkSays, GateSays, RhSays;
        static bool Throws;
        static bool RcSlicing(ulong id) { return false; }
        static bool RcIsOut(ulong id) { return false; }
        static bool CiUrnsHeld(ulong id) { return false; }
        static void CiUrnsReattach(ulong id) { }
        static void CiResPageIn(ulong id) { }
        static void RsfPageIn(ulong id, bool b) { }
        static bool CiAttach(CloudedIdentityCore.Ref r) { if (BadAttach) return false; Attached = true; return true; }
        static void RcStage(string s) { }
        static void RcLap(string s) { }
        static uint Lo(ulong id) { return (uint)id; }
        static uint Hi(ulong id) { return (uint)(id >> 32); }
        static string RhRecloudGate(Lot l) { return RhSays; }
        static string AcRunning(Lot l, List<ulong> v) { return AcSays; }
        static string AcRefusal(Lot l) { return null; }
        static string RkRegister(ulong id, List<ulong> d, int n) { if (Throws) throw new InvalidOperationException(); return RkSays; }
        static string HsRegisterOmit(ulong id, List<ulong> d) { return null; }
        static string CiOutGate(Lot lot, CiWalk w)
        {
            if (GateSays != null) return GateSays;
            Releases++; Attached = false;
            sCiOut[lot.LotId] = new List<CloudedIdentityCore.Ref>(new[] { new CloudedIdentityCore.Ref("Career.mCareerLoc", 5, 6) });
            return null;
        }

        static int bad;
        static void Chk(bool ok, string what) { if (!ok) { bad++; Console.WriteLine("FAIL " + what); } }

        static SimDescription Desc(ulong id, bool player, bool live)
        {
            SimDescription d = new SimDescription(); d.SimDescriptionId = id;
            if (player) d.Household = new Household();
            if (live) d.CreatedSim = new Sim();
            SimDescription.World.Add(d);
            return d;
        }
        static CiWalk Walked(Lot lot) { CiWalk w = new CiWalk(lot); while (!w.Step(0)) { } return w; }
        static bool Logged(string s) { return Log.Exists(l => l.Contains(s)); }
        static void World()
        {
            SimDescription.World.Clear(); Log.Clear(); sRcStampOff = false; sRcStampDecided = 1;   // 1: no self-check in this commit
            CloudedIc.Fail = false; CloudedIc.Unreadable = null; sRkKeep = null;
            Instantiator.kCloudedRecloudStampDecide = true; Instantiator.kCloudedRecloudStampShadow = false;
        }

        static void Walks()
        {
            foreach (bool player in new[] { false, true })
            {
                string p = player ? " (household)" : "";
                World();
                Lot lot = new Lot(), other = new Lot(); other.LotId = 2;
                GameObject on = new GameObject(), off = new GameObject(); on.LotCurrent = lot; off.LotCurrent = other;
                SimDescription d = Desc(10, player, true); Bag deep = new Bag(); d.Holds.A = deep;
                CiWalk w = Walked(lot);
                CiLate(lot, w);
                Chk(w.Hits.Count == 0 && w.Refuse == null && Logged("result=decided") && Logged("changed=0"), "nothing changed: clean, decided by the stamp" + p);

                World(); SimDescription.World.Add(d);
                w = Walked(lot); deep.B = on;
                CiLate(lot, w);
                Chk(player ? w.Refuse != null : w.Hits.Contains("Bag.B") && w.Refuse == null, "holder added after its visit is found" + p);
                Chk(Logged("changed=1 ") && Logged("result=decided"), "one changed node" + p);

                World(); SimDescription.World.Add(d); deep.B = null;
                w = Walked(lot); Bag fresh = new Bag(); fresh.A = on; d.Holds = fresh;
                CiLate(lot, w);
                Chk(player ? w.Refuse != null : w.Hits.Contains("Bag.A"), "holder in a node changed to a new object is found" + p);

                World(); d.Holds = new Bag(); d.Holds.A = deep; SimDescription.World.Add(d); d.Holds.B = off;
                w = Walked(lot); off.LotCurrent = lot;
                CiLate(lot, w);
                Chk(Logged("changed=0") && Logged("moved=1"), "a move changes no byte" + p);
                Chk(player ? w.Refuse != null && w.Refuse.Contains("Bag.B") : w.Hits.Contains("Bag.B"), "object moved onto the lot is found" + p);

                World(); SimDescription.World.Add(d); d.Holds.B = null; CareerLocation cl = new CareerLocation(); cl.Owner = new GameObject(); cl.Owner.LotCurrent = other; d.Holds.B = cl;
                w = Walked(lot); cl.Owner.LotCurrent = lot;
                CiLate(lot, w);
                Chk(player ? w.Refuse != null : w.Hits.Contains("Bag.B"), "career location moved onto the lot is found" + p);

                World(); SimDescription.World.Add(d); d.Holds.B = off; off.LotCurrent = other;
                sRkKeep = new Dictionary<ulong, bool>(); sRkKeep[7] = true;
                w = Walked(lot); sRkKeep = null; off.LotCurrent = lot;
                CiLate(lot, w);
                Chk(w.Refuse == null && w.Hits.Count == 0, "a kept object that moves is no holder, by the walk's own kept set" + p);
                off.LotCurrent = other;
            }
            // one object, two holders with other keys, NPC and household
            {
                World(); Lot lot = new Lot(), other = new Lot(); GameObject off = new GameObject(); off.LotCurrent = other;
                Desc(1, false, false).Holds.A = off; Desc(2, false, false).Holds.B = off;
                CiWalk w = Walked(lot); off.LotCurrent = lot; CiLate(lot, w);
                Chk(w.Hits.Contains("Bag.A") && w.Hits.Contains("Bag.B") && w.Refuse == null, "a moved object gives every holder's key");
                World(); Desc(1, true, false).Holds.A = off; Desc(2, false, false).Holds.A = off; off.LotCurrent = other;
                w = Walked(lot); off.LotCurrent = lot; CiLate(lot, w);
                Chk(w.Refuse != null && w.Hits.Contains("Bag.A"), "a moved object refuses for its household holder and hits for the NPC");
            }
            // removed holder: the sliced walk's hit stays, so it can only refuse more
            {
                World(); Lot lot = new Lot(); GameObject on = new GameObject(); on.LotCurrent = lot;
                SimDescription d = Desc(1, false, true); d.Holds.A = on; CiWalk w = Walked(lot); d.Holds.A = null; CiLate(lot, w);
                Chk(w.Hits.Contains("Bag.A") && w.Refuse == null, "a removed holder keeps its hit");
            }
            // a node first met too deep to be read gets a shorter path in a changed node: only the claim map shows that it must be read now
            {
                World(); Lot lot = new Lot(); GameObject on = new GameObject(); on.LotCurrent = lot;
                SimDescription d = Desc(1, false, true); Bag b2 = new Bag(), b3 = new Bag(), b4 = new Bag(); d.Holds.A = b2; b2.A = b3; b3.A = b4; b4.A = on;
                CiWalk w = Walked(lot); Chk(w.Hits.Count == 0, "below the depth limit nothing is read"); d.Holds.B = b4; CiLate(lot, w);
                Chk(w.Hits.Contains("Bag.A") && Logged("result=decided"), "a claimed node on a shorter path is read");
            }
            // doubt = the full walk: new Sim, household status, failed hash, unreadable node
            for (int k = 0; k < 4; k++)
            {
                World(); Lot lot = new Lot(); GameObject on = new GameObject(); on.LotCurrent = lot;
                SimDescription d = Desc(1, false, true); CiWalk w = Walked(lot);
                if (k == 0) Desc(2, false, true).Holds.A = on; else d.Holds.A = on;
                if (k == 1) d.Household = new Household();
                if (k == 2) CloudedIc.Fail = true;
                if (k == 3) CloudedIc.Unreadable = d.Holds;
                CiLate(lot, w);
                Chk(Logged("result=doubt:") && !Logged("result=decided") && (k == 1 ? w.Refuse != null : w.Hits.Contains("Bag.A")), "doubt runs the full walk, case " + k);
            }
            // a re-walk that cannot finish is a doubt too, the full walk answers
            {
                World(); Lot lot = new Lot(); SimDescription d = Desc(1, false, false); CiWalk w = Walked(lot); d.Holds.A = new object[100001]; CiLate(lot, w);
                Chk(Logged("result=doubt:reference walk incomplete (array)") && w.Refuse == null, "unfinished re-walk is a doubt");
            }
            // self-check commit and shadow: the full walk runs and compares
            {
                World(); sRcStampDecided = 8; Lot lot = new Lot(); Desc(1, false, true); CiWalk w = Walked(lot); CiLate(lot, w);
                Chk(Logged("result=ok") && Logged("missed=0") && Logged("targets="), "every 8th decided commit runs the full walk");
                World(); Instantiator.kCloudedRecloudStampShadow = true; w = Walked(lot); CiLate(lot, w);
                Chk(Logged("result=ok") && !Logged("result=decided") && Logged("hash-ms="), "shadow: the full walk decides");
                World(); Instantiator.kCloudedRecloudStampDecide = false; w = Walked(lot); CiLate(lot, w);
                Chk(!Logged("recloud-stamp"), "both switches off: no stamp");
            }
        }

        // the end both page-out drivers have: finally { CiOutEnd(id); }
        static string Commit()
        {
            string[] ans = new string[1]; Lot lot = new Lot();
            try { IEnumerator<bool> it = Gates(lot, 1, new int[4], new List<ulong>(), new List<ulong>(), new List<ulong>(), ans); while (it.MoveNext()) { } }
            catch (InvalidOperationException) { ans[0] = "threw"; }
            finally { CiOutEnd(1); }
            return ans[0];
        }
        static void Refusals()
        {
            for (int k = 0; k < 7; k++)
            {
                RhSays = k == 0 ? "rh" : null; AcSays = k == 1 ? "alarm runs" : null; GateSays = k == 2 ? "holder" : null; RkSays = k == 3 ? "keep" : null;
                Throws = k == 4; CloudedIc.Begin = k == 5 ? -3 : k == 6 ? -99 : 0;
                Releases = 0; Attached = true; sCiOut.Clear(); sCiDangling = 0; sCiAttached = 0;
                string a = Commit();
                Chk(a != null && a != "out", "gate " + k + " refuses");
                Chk(Releases == (k < 3 ? 0 : 1), "gate " + k + " releases " + (k < 3 ? "nothing" : "once"));
                Chk(sCiOut.Count == 0 && Attached && sCiDangling == 0 && sCiAttached == Releases, "gate " + k + " leaves no released id");
            }
            RhSays = AcSays = GateSays = RkSays = null; Throws = false; CloudedIc.Begin = 0;
            sCiOut.Clear(); Chk(Commit() == "out", "no refusal goes on to the write");
        }

        static int Main()
        {
            Walks(); Refusals();
            Console.WriteLine(bad == 0 ? "recloudstampwalk: all ok" : "recloudstampwalk: " + bad + " FAIL");
            return bad == 0 ? 0 : 1;
        }
    }
}
