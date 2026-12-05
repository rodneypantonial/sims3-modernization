using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // docs/376 §11.6 (Rodney 2026-12-05), kCloudedHouseholdPlan (default off; needs cloudedborn). Live side of
    // CloudedHouseholdCore, called from the born live scan (CbScan, once a second):
    //   route-through: a household-scope Sim (IsPlayerSim: household, selected, selectable, unknown) that is routing pages in every
    //   clouded lot its current route's segments cross (Route.GetNumSegments / GetSegmentStart/EndPoint [V, decompiled
    //   Sims3.SimIFace.Route]); NPCs keep route-around (CloudedHouseholdCore.RouteAroundApplies). A route that cannot be read = the
    //   Sim's whole straight line to every lot within kCldFarM is not known: the lot is held (page-in), never skipped.
    //   camera fly-over: the camera eye (CameraController.GetPosition) near a clouded lot pages it in, as the target already does.
    //   GC-12: an NPC description's preferred car does not pin its lot (CldVehPicksFill); EA's GetVehicleForSim then picks another
    //   car or none [V, decompiled Sim.cs], and a reserved car still pins.
    // Log lines only (no counters: the 6000 block is not in tools/registry.ts yet): "clouded-household: pagein lot=0x.. why=..".
    public static partial class Fixes
    {
        static bool HpOn() { return Instantiator.kCloudedHouseholdPlan && ShortcutOn("cloudedborn"); }

        struct HpSeg { public float Ax, Az, Bx, Bz; public string Who; }
        static readonly List<HpSeg> sHpSegs = new List<HpSeg>();
        static readonly List<Vector3> sHpBlind = new List<Vector3>();   // household Sims routing whose route could not be read
        static readonly Dictionary<ulong, bool> sHpLogged = new Dictionary<ulong, bool>();   // bounded by the world's lots
        static Vector3 sHpEye;

        // once per scan: the household routes and the camera eye
        static void HpScanBegin(Sim[] sims)
        {
            sHpSegs.Clear(); sHpBlind.Clear();
            if (!HpOn()) return;
            try { sHpEye = CameraController.GetPosition(); } catch (Exception) { sHpEye = CameraController.GetTarget(); }
            foreach (Sim s in sims)
            {
                if (s == null || !IsPlayerSim(s)) continue;
                try
                {
                    if (s.HasBeenDestroyed || s.SimRoutingComponent == null || !s.SimRoutingComponent.IsRouting) continue;
                    Route r = s.SimRoutingComponent.GetCurrentRoute();
                    uint n = r == null ? 0 : r.GetNumSegments();
                    if (n == 0) { sHpBlind.Add(s.Position); continue; }
                    for (uint i = 0; i < n; i++)
                    {
                        Vector3 a, b;
                        if (!r.GetSegmentStartPoint(i, out a) || !r.GetSegmentEndPoint(i, out b)) { sHpBlind.Add(s.Position); break; }
                        HpSeg g = new HpSeg(); g.Ax = a.x; g.Az = a.z; g.Bx = b.x; g.Bz = b.z; g.Who = s.FullName; sHpSegs.Add(g);
                    }
                }
                catch (Exception) { try { sHpBlind.Add(s.Position); } catch (Exception) { } }
            }
        }

        // a clouded lot the scan found cloudable: kSimRefers when a household route crosses it, kCameraNear when the eye is near
        static int HpMust(Lot lot, ulong id)
        {
            if (!HpOn()) return CloudedCore.kCloudable;
            float x0, z0, x1, z1;
            string why = null;
            if (!HpBox(lot, out x0, out z0, out x1, out z1)) why = "lot box unreadable";
            else
            {
                foreach (HpSeg g in sHpSegs)
                    if (CloudedHouseholdCore.SegHitsBox(g.Ax, g.Az, g.Bx, g.Bz, x0, z0, x1, z1, 1f)) { why = "route " + g.Who; break; }
                if (why == null) foreach (Vector3 p in sHpBlind) if (CldNear(p, lot)) { why = "route unreadable"; break; }
            }
            int r = CloudedCore.kCloudable;
            if (why != null) r = CloudedCore.kSimRefers;
            else if (CloudedHouseholdCore.CameraNear(CldDist(sHpEye, lot), float.MaxValue, kCldFarM)) { r = CloudedCore.kCameraNear; why = "camera eye"; }
            if (why != null && !sHpLogged.ContainsKey(id))
            {
                sHpLogged[id] = true;
                DiagLine("clouded-household: pagein lot=0x" + id.ToString("X16") + " why=" + why);
            }
            if (why == null) sHpLogged.Remove(id);
            return r;
        }

        static bool HpBox(Lot lot, out float x0, out float z0, out float x1, out float z1)
        {
            x0 = z0 = float.MaxValue; x1 = z1 = float.MinValue;
            try
            {
                Corners k = lot.Corners;
                if (k == null) return false;
                for (int i = 0; i < 4; i++) { Vector3 q = k[i]; x0 = Math.Min(x0, q.x); z0 = Math.Min(z0, q.z); x1 = Math.Max(x1, q.x); z1 = Math.Max(z1, q.z); }
                return true;
            }
            catch (Exception) { return false; }
        }

        // GC-12: does this description's preferred car pin its lot?
        static bool HpCarPins(SimDescription d) { return CloudedHouseholdCore.CarPins(HpOn(), d == null || IsPlayerDesc(d), false); }
    }
}
