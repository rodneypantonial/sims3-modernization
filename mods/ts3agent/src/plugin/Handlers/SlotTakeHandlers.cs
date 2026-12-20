using System;
using System.Collections.Generic;
using Sims3.Gameplay;
using Sims3.SimIFace;

namespace Ts3Agent
{
    // slot_take {lots: ["<decimal lot id>", ...], seconds?: 240} (TEST-ONLY, harness repros clouded-epvenue-*-slot / save-pending, docs/405 §10).
    // The re-cloud job slot (sRcJob) is shared. The EP-venue queue (EvrStep) hands a lot and reads its answer one CbStep after the job
    // ended; the collision (counter 9580, and "answer lost to" on the old code) needs another job to begin in between, which the
    // second pass only did by timing. This task makes it certain: each time an EP-venue job has ended (sEvrJob set, sRcJob null) it
    // begins the next listed lot through the harness op "recloud:0x<id>" (RcHarness: the same refusals as any re-cloud, household /
    // selected / unknown-scope lots stay refused). Off until a repro step calls it; reads and calls ts3fixes by reflection only,
    // so the same agent runs against the control (rc1219d) and the fixed ts3fixes. A new call replaces the previous watcher.
    public static partial class Handlers
    {
        static void RegisterSlotTake() { Dispatcher.Register("slot_take", SlotTake); }

        static int sStGen;
        static readonly List<string> sStLog = new List<string>();

        static object StGet(string member) { try { return Resolve("Ts3Fixes.Fixes." + member); } catch (Exception) { return null; } }

        static object SlotTake(Args a)
        {
            RequireLive();
            List<object> lots = a.List("lots");
            if (lots == null || lots.Count == 0) throw new McpException("slot_take needs lots");
            int gen = ++sStGen, seconds = Math.Max(10, (int)a.Long("seconds", 240));
            sStLog.Clear();
            List<string> ops = new List<string>();
            foreach (object o in lots) ops.Add("recloud:0x" + ulong.Parse(Convert.ToString(o)).ToString("X16"));
            Simulator.AddObject(new OneShotFunctionTask(delegate
            {
                int t0 = System.Environment.TickCount, next = 0, took = 0;
                try
                {
                    while (gen == sStGen && System.Environment.TickCount - t0 < seconds * 1000 && next < ops.Count)
                    {
                        if (StGet("sEvrJob") as string != null && StGet("sRcJob") as string == null)
                        {
                            Dictionary<string, object> d = new Dictionary<string, object>();
                            d["path"] = "Ts3Fixes.Fixes.RcHarness";
                            d["args"] = new List<object> { ops[next] };
                            object r = ReflectCall(new Args(d));
                            string s = Convert.ToString(r);
                            if (s != null && s.Contains("recloud: begun")) { took++; DiagLine("slot_take: took the job slot with " + ops[next] + " after " + StGet("sEvrJob")); }
                            else sStLog.Add(ops[next] + " " + s);
                            next++;
                        }
                        Simulator.Sleep(1);
                    }
                }
                catch (Exception e) { DiagLine("slot_take: error " + e.GetType().Name + ": " + e.Message); }
                finally { DiagLine("slot_take: done, took " + took + " of " + ops.Count + (gen == sStGen ? "" : " (replaced)")); }
            }));
            Dictionary<string, object> res = Util.Obj();
            res["slot_take"] = "armed";
            res["lots"] = ops.Count;
            return res;
        }
    }
}
