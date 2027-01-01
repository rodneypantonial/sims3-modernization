using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Core;
using Sims3.SimIFace;

namespace Ts3Agent
{
    // Test only, docs/handoff/pw-tests-0101.md, called with reflect_call. Ops, lot as 0x hex:
    //   snap:<lot>   remember the lot's objects (type and place)     same:<lot>  compare with that, also after a reload
    //   arm:<lot>    once the own writer's drop of this lot runs, take a list of its record away: the drop throws and so does every booking
    //   state:<lot>  armed / held / stuck / told / out               free        give the list back: the next try books the lot
    public static class PwStuck
    {
        const BindingFlags kAll = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly Dictionary<ulong, Dictionary<string, int>> sSnap = new Dictionary<ulong, Dictionary<string, int>>();
        static ulong sLot;      // 0 = not armed
        static object sSlice, sList;
        static int sNext;
        static string sErr = "-";

        static Type Fx()
        {
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies()) { Type t = a.GetType("Ts3Fixes.Fixes", false); if (t != null) return t; }
            throw new InvalidOperationException("no ts3fixes");
        }
        static object Get(object o, string f) { return o.GetType().GetField(f, kAll).GetValue(o); }
        static object Port() { FieldInfo f = Fx().GetField("sPwPort", kAll); return f == null ? null : f.GetValue(null); }
        static object Ask(string m, object arg) { return Fx().GetMethod(m, kAll).Invoke(null, new object[] { arg }); }

        sealed class Watch : Task
        {
            public override void Simulate()
            {
                try { while (sLot != 0 && sSlice == null) { Look(); Simulator.Sleep(0); } }
                catch (Exception x) { sErr = x.GetType().Name; sLot = 0; }
                finally { Simulator.DestroyObject(ObjectId); }
            }
        }

        static void Look()
        {
            object port = Port();
            if (port == null) return;
            IDictionary open = (IDictionary)Get(port, "mOut");
            if (!open.Contains(sLot)) return;
            object s = open[sLot];
            if (Get(s, "GapIds") != null) return;   // not detached yet: a throw there is another path
            sNext = (int)Get(s, "Next");
            sList = Get(s, "NativeOnly");
            s.GetType().GetField("NativeOnly", kAll).SetValue(s, null);
            sSlice = s;
        }

        static void Free()
        {
            if (sSlice != null) sSlice.GetType().GetField("NativeOnly", kAll).SetValue(sSlice, sList);
            sSlice = sList = null; sLot = 0;
        }

        static Dictionary<string, int> Objects(Lot lot)
        {
            Dictionary<string, int> d = new Dictionary<string, int>();
            foreach (GameObject o in lot.GetObjects<GameObject>())
            {
                if (o is Sim || o is Lot) continue;
                Vector3 p = o.Position;
                string k = o.GetType().FullName + "@" + p.x.ToString("F1") + "," + p.y.ToString("F1") + "," + p.z.ToString("F1");
                int n; d.TryGetValue(k, out n); d[k] = n + 1;
            }
            return d;
        }

        public static string Op(string op)
        {
            if (op == "free") { bool held = sSlice != null; Free(); return "pwstuck: free held=" + (held ? 1 : 0); }
            int c = op.IndexOf(':');
            ulong id = Convert.ToUInt64(op.Substring(c + 3), 16);
            string what = op.Substring(0, c), name = " lot=0x" + id.ToString("X16");
            Lot lot = LotManager.GetLot(id);
            if (lot == null) return "pwstuck: REFUSED no lot" + name;
            if (what == "snap") { Dictionary<string, int> d = Objects(lot); sSnap[id] = d; int n = 0; foreach (int v in d.Values) n += v; return "pwstuck: snap" + name + " objects=" + n; }
            if (what == "same")
            {
                Dictionary<string, int> was, now = Objects(lot);
                if (!sSnap.TryGetValue(id, out was)) return "pwstuck: REFUSED no snap" + name;
                int lost = 0, extra = 0, n = 0; string first = "-";
                foreach (KeyValuePair<string, int> k in was) { int v; now.TryGetValue(k.Key, out v); n += k.Value; if (v < k.Value) { lost += k.Value - v; if (first == "-") first = k.Key; } }
                foreach (KeyValuePair<string, int> k in now) { int v; was.TryGetValue(k.Key, out v); if (k.Value > v) { extra += k.Value - v; if (first == "-") first = k.Key; } }
                return "pwstuck: same" + name + " objects=" + n + " lost=" + lost + " extra=" + extra + " first=" + first;
            }
            if (what == "arm")
            {
                // household, selected and unknown lots: never
                if (lot.IsActive || !false.Equals(Ask("FarLotExempt", lot))) return "pwstuck: REFUSED household or unknown scope" + name;
                if (sLot != 0) return "pwstuck: REFUSED armed already" + name;
                sErr = "-"; sNext = -1; sLot = id;
                Simulator.AddObject(new Watch());
                return "pwstuck: armed" + name;
            }
            if (what == "state")
            {
                object port = Port();
                bool told = port != null && ((IDictionary)Get(port, "mTold")).Contains(id);
                return "pwstuck: state" + name + " held=" + (sSlice != null && sLot == id ? 1 : 0) + " next=" + sNext + " stuck=" + (true.Equals(Ask("PwStuck", id)) ? 1 : 0)
                    + " told=" + (told ? 1 : 0) + " out=" + (true.Equals(Ask("RcIsOut", id)) ? 1 : 0) + " err=" + sErr;
            }
            return "pwstuck: REFUSED unknown op";
        }
    }
}
