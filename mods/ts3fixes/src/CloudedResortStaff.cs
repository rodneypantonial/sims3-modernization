using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Services;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // A resort's hired Sims and uniforms (ResortWorker.mWorkerInfo, saved by EA per object id) survive the lot going out. Every
    // resort, household-owned included: nothing is changed in a record, EA's delete is only held back. docs/handoff/resort-staff-1228.md
    public static partial class Fixes
    {
        static readonly FieldInfo sRsfInfo = typeof(ResortWorker).GetField("mWorkerInfo", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly ResortStaffCore sRsf = new ResortStaffCore();
        static ulong sRsfDropping;   // the lot whose drop slice runs now
        static int sRsfKept, sRsfMoved, sRsfGone;

        static bool RsfOn() { return ShortcutOn("cloudedresortstaff"); }

        static void ApplyCloudedResortStaff()
        {
            if (sRsfInfo == null) { DiagLine("resortstaff: ResortWorker.mWorkerInfo not found, hooks off"); return; }
            Patch(typeof(ResortWorker), "UnregisterObject", new Type[] { typeof(ObjectGuid) }, typeof(RsfIdHook), "UnregisterHook", "UnregisterOrig");
            Patch(typeof(ResortWorker), "UnregisterObject", new Type[] { typeof(GameObject) }, typeof(RsfObjectHook), "DisposeHook", "DisposeOrig");
        }

        // world load: the lots left out, with the ids of the mark; quit: nothing is out
        static void RsfWorld(bool born)
        {
            sRsf.Clear(); sRsfDropping = 0; sRsfKept = sRsfMoved = sRsfGone = 0;
            int n = born ? CbCount() : 0;
            for (int i = 0; i < n; i++) { ulong lot = CloudedIc.Id(i); List<ulong> ids; sCiMark.TryGetValue(lot, out ids); sRsf.Out(lot, ids); }
        }

        static Dictionary<ObjectGuid, ResortWorker.WorkerInfo> RsfRecords(ResortWorker w)
        {
            return w == null || sRsfInfo == null ? null : sRsfInfo.GetValue(w) as Dictionary<ObjectGuid, ResortWorker.WorkerInfo>;
        }

        // EA's EndService for a record, except that the Sim leaves in EA's own one-shot task: SetToLeave can reach a sleep (it queues
        // an interaction, whose events may), and then no method of ours may be on the stack. EA's body finds no shift and returns.
        static void RsfEndShift(ResortWorker w, ResortWorker.WorkerInfo info)
        {
            ServiceSituation s = info.Situation;
            if (s == null) return;
            SimDescription d = SimDescription.Find(info.CurrentSimDescriptionID);
            if (d != null && w.IsServiceAssigned(d)) Simulator.AddObject(new Sims3.Gameplay.OneShotFunctionTask(s.SetToLeave));
            info.Situation = null; info.CurrentSimDescriptionID = 0; info.CurrentShift = 0;
        }

        // true = the record stays; else the caller runs EA's delete
        static bool RsfUnregister(ResortWorker w, ObjectGuid id, bool dispose)
        {
            Dictionary<ObjectGuid, ResortWorker.WorkerInfo> all = RsfRecords(w);
            ResortWorker.WorkerInfo info;
            if (all == null || !all.TryGetValue(id, out info)) return false;
            RsfEndShift(w, info);
            if (!RsfOn()) return false;
            bool keep = dispose ? sRsf.KeepOnDispose(sRsfDropping, id.Value) : sRsf.KeepOnPass(GameObject.GetObject(id) != null, CbCount() > 0);
            if (keep && ++sRsfKept <= 20) CbDiag("resortstaff: kept id=0x" + id.Value.ToString("X16") + " hired=0x" + info.DesiredSimDescriptionID.ToString("X16") + (dispose ? " drop" : " pass"));
            return keep;
        }

        static List<ResortWorker> RsfServices()
        {
            List<ResortWorker> r = new List<ResortWorker>();
            if (Services.AllServices != null) foreach (Service s in Services.AllServices) { ResortWorker w = s as ResortWorker; if (w != null) r.Add(w); }
            return r;
        }

        // a collision pair of a page-in (CiResPageIn)
        static void RsfMove(ulong from, ulong to)
        {
            if (!RsfOn()) return;
            foreach (ResortWorker w in RsfServices())
            {
                Dictionary<ObjectGuid, ResortWorker.WorkerInfo> all = RsfRecords(w);
                ResortWorker.WorkerInfo old;
                if (all == null || !ResortStaffCore.Move(all, new ObjectGuid(from), new ObjectGuid(to), out old)) continue;
                sRsfMoved++;
                if (old != null) RsfEndShift(w, old);
                GameObject g = GameObject.GetObject(new ObjectGuid(from));   // the id's new holder may be a post too: it gets its own empty record
                if (g != null && g.ResortStaffedObjectComponent != null) w.RegisterObject(g);
                DiagLine("resortstaff: moved 0x" + from.ToString("X16") + " -> 0x" + to.ToString("X16"));
            }
        }

        // after a page-in that brought the lot in, collision pairs moved first: records of objects that did not come back go
        static void RsfPageIn(ulong lot)
        {
            List<ulong> ids = sRsf.In(lot);
            if (ids.Count == 0 || !RsfOn()) return;
            try
            {
                foreach (ResortWorker w in RsfServices())
                {
                    Dictionary<ObjectGuid, ResortWorker.WorkerInfo> all = RsfRecords(w);
                    if (all == null || all.Count == 0) continue;
                    foreach (ulong v in ids)
                    {
                        ObjectGuid id = new ObjectGuid(v);
                        ResortWorker.WorkerInfo info;
                        if (!all.TryGetValue(id, out info) || GameObject.GetObject(id) != null) continue;
                        RsfEndShift(w, info);
                        all.Remove(id);
                        sRsfGone++;
                        DiagLine("resortstaff: object 0x" + v.ToString("X16") + " did not come back, record removed");
                    }
                }
            }
            catch (Exception x) { DiagLine("resortstaff: page-in lot=0x" + lot.ToString("X16") + " threw " + x.GetType().Name); }
        }

        // harness op "resort-staff": every record, for the before / out / after comparison
        static string RsfCheck()
        {
            int n = 0;
            foreach (ResortWorker w in RsfServices())
            {
                Dictionary<ObjectGuid, ResortWorker.WorkerInfo> all = RsfRecords(w);
                if (all == null) continue;
                foreach (KeyValuePair<ObjectGuid, ResortWorker.WorkerInfo> e in all)
                {
                    n++;
                    DiagLine("resortstaff: record " + w.GetType().Name + " id=0x" + e.Key.Value.ToString("X16") + " hired=0x" + e.Value.DesiredSimDescriptionID.ToString("X16")
                        + " custom=" + e.Value.IsUsingCustomUniform + " uniform=" + e.Value.AssignedUniformIndex + " found=" + (GameObject.GetObject(e.Key) != null));
                }
            }
            string v = "resortstaff: on=" + RsfOn() + " records " + n + " lots-out " + sRsf.Count + " kept " + sRsfKept + " moved " + sRsfMoved + " gone " + sRsfGone;
            DiagLine(v);
            return v;
        }

        public class RsfIdHook
        {
            public void UnregisterHook(ObjectGuid ownerObjectID)
            {
                if (!RsfUnregister((ResortWorker)(object)this, ownerObjectID, false)) UnregisterOrig(ownerObjectID);
            }
            public void UnregisterOrig(ObjectGuid ownerObjectID) { }
        }

        // only ResortStaffedObjectComponent.Dispose calls this overload: a sale, or our drop
        public class RsfObjectHook
        {
            public void DisposeHook(GameObject ownerObject)
            {
                ResortWorker w = (ResortWorker)(object)this;
                if (RsfUnregister(w, ownerObject.ObjectId, true)) return;
                // not EA's body: it calls the id overload, whose hook would take the sale for a staffing pass
                Dictionary<ObjectGuid, ResortWorker.WorkerInfo> all = RsfRecords(w);
                if (all != null) all.Remove(ownerObject.ObjectId);
            }
            public void DisposeOrig(GameObject ownerObject) { }
        }
    }
}
