using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // docs/1001 [Clouded] CarrySave (kCloudedCarrySave, shortcut cloudedcarrysave): at a game save a save-load deferred lot whose
    // record native can carry stays out (no page-in); its next defer row keeps its T0. Rules in CloudedCarryCore.
    public static partial class Fixes
    {
        static readonly Dictionary<ulong, long> sCarry = new Dictionary<ulong, long>();   // carried in this save: lot -> its T0
        static readonly Dictionary<ulong, int> sCarryTries = new Dictionary<ulong, int>();   // fallback page-ins tried in this save

        static bool CarryOn() { return Instantiator.kCloudedCarrySave && ShortcutOn("cloudedcarrysave") && CslNative() && CloudedIc.Version() >= 14; }

        // household home, a household / selected Sim on the lot, or unknown scope (no active household): never carried
        static bool CarryExempt(Lot lot)
        {
            if (lot == null || Household.ActiveHousehold == null || lot.Household == Household.ActiveHousehold) return true;
            try { foreach (Sim s in lot.GetObjects<Sim>()) if (s == null || HouseholdExempt(s)) return true; }
            catch (Exception) { return true; }
            return false;
        }

        // a live object on a deferred lot: something reached it while held, its carried bytes would drop it
        static bool CarryTouched(Lot lot)
        {
            try { return lot.GetObjects<GameObject>().Length > 0; } catch (Exception) { return true; }
        }

        // ---- docs/1001 §7 item 2: re-emit of a carried lot's held objects inside EA's script save session ----
        static FieldInfo sCarryWriterF, sCarryGroupEvF, sCarryInstF;
        static MethodInfo sCarryPreSave;
        static bool sCarryBound;

        // the writer field, the group pre-save and the emitter handle for native (op 6: MonoMethod*, its name is checked natively)
        static bool CarryBind()
        {
            if (sCarryBound) return true;
            Type lsm = typeof(ScriptCore.PersistWriter).Assembly.GetType("ScriptCore.LoadSaveManager");
            Type grp = typeof(ScriptCore.PersistWriter).Assembly.GetType("ScriptCore.ScriptObjectGroup");
            if (lsm == null || grp == null) return false;
            sCarryWriterF = lsm.GetField("mObjectGroupWriter", BindingFlags.NonPublic | BindingFlags.Static);
            sCarryInstF = lsm.GetField("sInstance", BindingFlags.NonPublic | BindingFlags.Static);
            sCarryGroupEvF = lsm.GetField("ObjectGroupSaving", BindingFlags.NonPublic | BindingFlags.Instance);
            sCarryPreSave = grp.GetMethod("PreSave", BindingFlags.Public | BindingFlags.Instance);
            MethodInfo emit = typeof(Fixes).GetMethod("CarryEmit", BindingFlags.NonPublic | BindingFlags.Static);
            if (sCarryWriterF == null || sCarryInstF == null || sCarryPreSave == null || emit == null) return false;
            long h = emit.MethodHandle.Value.ToInt64();
            sCarryBound = CloudedIc.Carry(6, (uint)h, (uint)(h >> 32)) > 0;
            return sCarryBound;
        }

        // before the pick: every old index of the lot's record (native op 7, set by op 0) is a held object of this load, the group
        // index a held group; native answers int.MinValue past the last object. Anything else: not carried (page-in).
        static bool CarryMapOk()
        {
            return CloudedCarryCore.MapOk(delegate(int k) { return sCslHeld.ContainsKey(k) && CslAt(k) != null; }, delegate(int k) { return CslAt(k) is IScriptObjectGroup; },
                delegate(int i, bool g) { return CloudedIc.Carry(7, (uint)i, g ? 1u : 0u); });
        }

        // native, from the 0xAB4A06 thunk (sim thread, between BeginSaveObjects and EndSaveObjects): group then objects through
        // EA's writer (as SaveObjectGroup / SaveObject do), new indexes back by op 8. 1 = all mapped, else 0 (native logs, counts).
        static int CarryEmit(int lo, int hi)
        {
            try
            {
                ScriptCore.PersistWriter w = sCarryWriterF.GetValue(null) as ScriptCore.PersistWriter;
                if (w == null) return 0;
                int og = CloudedIc.Carry(7, 0, 1);
                object g = og >= 0 ? CslAt(og) : null;
                if (g == null) return 0;
                w.AddGroup(g);
                object inst = sCarryInstF.GetValue(null);
                Delegate ev = inst != null && sCarryGroupEvF != null ? sCarryGroupEvF.GetValue(inst) as Delegate : null;
                if (ev != null) try { ev.DynamicInvoke(new object[] { g }); } catch (Exception) { }   // EA: ObjectGroupSaving(value) before PreSave
                sCarryPreSave.Invoke(g, null);
                if (CloudedIc.Carry(8, 0x7FFFFFFF, (uint)w.AddObject(g)) <= 0) return 0;   // i = 0x7FFFFFFF: the group
                for (int i = 0; ; i++)
                {
                    int old = CloudedIc.Carry(7, (uint)i, 0);
                    if (old == int.MinValue) break;
                    if (old < 0) continue;
                    object o = CslAt(old);
                    if (o == null || CloudedIc.Carry(8, (uint)i, (uint)w.AddObject(o)) <= 0) return 0;
                }
                return 1;
            }
            catch (Exception) { return 0; }
        }

        // the barrier's settle (CslPageInDeferred): true = carry this lot (it stays deferred into the save)
        static bool CarryPick(ulong id, bool travel)
        {
            Lot lot = null;
            try { lot = LotManager.GetLot(id); } catch (Exception) { }
            bool on = CarryOn();
            bool exempt = !on || CarryExempt(lot);
            bool cache = on && !exempt && CarryBind() && CloudedIc.Carry(0, Lo(id), Hi(id)) > 0 && CarryMapOk();   // native: record + patch table ready; managed: old -> held map complete
            int why = CloudedCarryCore.Why(on, exempt, cache, on && !exempt && CarryTouched(lot), on && cache && CloudedIc.Carry(1, Lo(id), Hi(id)) > 0, travel);
            if (CloudedCarryCore.Plan(why) == CloudedCarryCore.kCarry)
            {
                if (!sCarry.ContainsKey(id)) { sCarry[id] = CslLotT0(id); CloudedIc.Carry(2, Lo(id), Hi(id)); PatchCounters()[6285]++; PatchCounters()[6288] += Math.Max(0, CloudedIc.Carry(9, Lo(id), Hi(id))); }
                return true;
            }
            if (on) { int t; sCarryTries.TryGetValue(id, out t); sCarryTries[id] = t + 1; PatchCounters()[6286]++; CbDiag("clouded carry: page in lot=0x" + id.ToString("X16") + " why=" + CloudedCarryCore.Name(why) + " try=" + (t + 1)); }
            return false;
        }

        // SbNotSettled: lots still out after the retries (memory save-retry-then-refuse); the refusal is CloudedCore.SaveRefuse of
        // feature/far-sim-takeover-1211 once merged, here the line and counter 6287
        static int CarryRefuseCheck()
        {
            int n = 0;
            foreach (KeyValuePair<ulong, int> e in sCarryTries)
                if (CloudedCarryCore.Refuse(e.Value, CslDeferred(e.Key)))
                {
                    n++; PatchCounters()[6287]++;
                    string l = "clouded carry: refuse lot=0x" + e.Key.ToString("X16") + " tries=" + e.Value + " (still out, never written empty)";
                    ShortcutLog(l); DiagLine(l);
                }
            return n;
        }

        // CslStage: a carried lot's next defer row (its load row + T0); true = staged
        static bool CarryStage(ulong id)
        {
            long t0;
            if (!sCarry.TryGetValue(id, out t0)) return false;
            ulong v = (ulong)CloudedCarryCore.RowT0(true, t0);
            return CloudedIc.DeferStage(5, Lo(id), Hi(id), (uint)v, (uint)(v >> 32), 0) > 0;
        }

        static void CarryReset() { sCarry.Clear(); sCarryTries.Clear(); try { if (CslNative() && CloudedIc.Version() >= 14) CloudedIc.Carry(3, 0, 0); } catch (Exception) { } }
    }
}
