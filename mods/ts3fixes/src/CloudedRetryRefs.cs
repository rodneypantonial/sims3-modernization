using System;
using System.Collections.Generic;
using System.Reflection;
using ScriptCore;
using Sims3.Gameplay.Interfaces;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // kCloudedRetryRefs (docs/handoff/lot-retry-refs-1224.md): a short lot's retry gets the first load's objects back, so live objects and
    // newly created ones keep pointing at each other. A guard that fails = a failed repair (SgNoScript: the save is refused once, then a
    // safety copy); in a travel or town-move save the retry just reads as before.
    public static partial class Fixes
    {
        static FieldInfo sLrTablesF, sLrOffsetsF;
        static bool sLrHooked, sLrNoRefuse;                  // sLrNoRefuse: the running save is a travel / town move (SbRun)
        static ulong sLrArm, sLrLot, sLrLastLot;             // lot in the native page-in now; lot of sLrReader / sLrLast
        static PersistReader sLrReader;                      // the armed load's reader until its EndLoadObjects
        static Dictionary<int, bool> sLrSeeded;              // its seeded indexes -> bound when captured
        static CloudedRetryRefsCore.Kept sLrLast;            // the table of the last load, until its verdict
        static int sLrBytes;                                 // stream length of sLrReader's load
        static readonly Dictionary<ulong, CloudedRetryRefsCore.Kept> sLrKept = new Dictionary<ulong, CloudedRetryRefsCore.Kept>();   // short lots; null = no table

        static object LrProxy(object o) { IScriptLogic s = o as IScriptLogic; return s == null ? null : (object)s.Proxy; }
        static bool LrDestroyed(object o) { IScriptObject s = o as IScriptObject; return s != null && s.HasBeenDestroyed; }
        static bool LrKeep(object o) { return !(o is TaskStateCollection); }

        internal static void LrArm(ulong id)
        {
            if (id != 0 && !Instantiator.kCloudedRetryRefs) { LrReset(); return; }
            sLrArm = id;
        }

        static void LrReset() { sLrArm = 0; sLrReader = null; sLrSeeded = null; sLrLast = null; sLrKept.Clear(); }

        static void LrLog(ulong lot, string what) { string l = "retry-refs: lot=0x" + lot.ToString("X16") + " " + what; ShortcutLog(l); DiagLine(l); }

        static void LrFail(ulong lot, string why)
        {
            LrLog(lot, "not repaired: " + why);
            if (!(sSaveBarrier && sLrNoRefuse)) SgNoScript(lot, "its retry could not keep the script references: " + why);
        }

        // ReadObjects hook, before the read (whole or sliced)
        static void LrRead(PersistReader r)
        {
            ulong lot = sLrArm;
            if (lot == 0 || !sLrHooked) return;
            try
            {
                if (!ReferenceEquals(sRsGroupF.GetValue(null), r)) return;
                sLrArm = 0; sLrReader = r; sLrLot = lot; sLrSeeded = null;
                sLrBytes = LrBytes(r);
                CloudedRetryRefsCore.Kept k;
                if (!sLrKept.TryGetValue(lot, out k)) return;   // a first load
                int count = (int)sRsCountF.GetValue(r);
                string why = CloudedRetryRefsCore.Check(k, count, sLrBytes, LrProxy, LrDestroyed);
                if (why != null) { LrFail(lot, why); return; }
                sLrSeeded = CloudedRetryRefsCore.Seed(k, (object[][])sLrTablesF.GetValue(r), (int[][])sLrOffsetsF.GetValue(r));
                LrLog(lot, "seeded objects=" + sLrSeeded.Count + " of " + count);
            }
            catch (Exception x) { if (sLrKept.ContainsKey(lot)) LrFail(lot, "table unreadable, " + x.GetType().Name); }
        }

        static int LrBytes(PersistReader r) { return ((FastStreamReader)sRsReaderF.GetValue(r)).ToArray().Length; }

        // EndLoadObjects hook, before EA's body: every bind is done
        static void LrEnd()
        {
            PersistReader r = sLrReader;
            if (r == null) return;
            sLrReader = null;
            Dictionary<int, bool> seeded = sLrSeeded; sLrSeeded = null;
            try
            {
                if (!ReferenceEquals(sRsGroupF.GetValue(null), r)) return;
                object[][] tables = (object[][])sLrTablesF.GetValue(r);
                try
                {
                    CloudedRetryRefsCore.Kept k;
                    if (seeded != null && sLrKept.TryGetValue(sLrLot, out k) && k.Tasks && r.GetObjectByType(typeof(TaskStateCollection)) == null)
                        LrFail(sLrLot, "TaskStateCollection unreadable");
                    sLrLast = CloudedRetryRefsCore.Capture(tables, (int)sRsCountF.GetValue(r), sLrBytes, LrProxy, LrKeep);
                    sLrLastLot = sLrLot;
                }
                finally { if (seeded != null) CloudedRetryRefsCore.Unseed(seeded, tables); }
            }
            catch (Exception x) { LrLog(sLrLot, "end threw " + x.GetType().Name); }
        }

        // CbPageIn, after SgPageInEnd: whole = free; short = keep this load's table; given up / no second load = free the objects
        static void LrPageInEnd(ulong id, int rc)
        {
            CloudedRetryRefsCore.Kept last = sLrLastLot == id ? sLrLast : null;
            sLrLast = null;
            if (rc == 0 || rc == -21) { if (sLrKept.Remove(id)) LrLog(id, "whole, table freed"); return; }
            if (rc != CloudedSaveGuardCore.kRcShort || !Instantiator.kCloudedRetryRefs) return;
            int n; sSgPartial.TryGetValue(id, out n);
            if (n >= CloudedSaveGuardCore.kShortLoads || sSgNoScript.ContainsKey(id)) last = null;
            sLrKept[id] = last;
            LrLog(id, last == null ? "short, table freed" : "short, table kept objects=" + last.Objects + " lots=" + sLrKept.Count);
        }

        // the native stream reader gives up on a script (0x950418): never Dispose a seeded one, it can be a live object's script
        static bool LrDisposeSeeded(uint index)
        {
            if (sLrSeeded == null || !sLrSeeded.ContainsKey((int)index) || !ReferenceEquals(sRsGroupF.GetValue(null), sLrReader)) return false;
            sLrReader[(int)index] = null;
            LrFail(sLrLot, "EA dropped a kept script index=" + index);
            return true;
        }

        // a bind of a script that was live when captured would move it to a new proxy
        static void LrBind(uint index)
        {
            bool bound;
            if (sLrSeeded == null || !sLrSeeded.TryGetValue((int)index, out bound) || !bound || !ReferenceEquals(sRsGroupF.GetValue(null), sLrReader)) return;
            sLrReader[(int)index] = null;
            LrFail(sLrLot, "a live script was asked for again index=" + index);
        }
    }
}
