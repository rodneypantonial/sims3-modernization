using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.Controllers;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interfaces;
using Sims3.Gameplay.ObjectComponents;
using Sims3.Gameplay.Objects;
using Sims3.Gameplay.Objects.Vehicles;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;

namespace Ts3Fixes
{
    // docs/208: two more docs/129 candidates on the [AutShadow] worker, Mode R only (shadow: compared, never used).
    //   env   = SimUpdate.CalculateSimEnvironmentScore's read part: the Sim's positive / negative environment score, the
    //           outside / window / light flags and the new-object count, before any buff, event or reaction.
    //   bcast = ReactionBroadcaster.GetInRadiusSims's candidate set: the Sims of the range query (radius + buffer +
    //           kBcMargin) that pass the room, species, tomb, CanReact and vehicle filters, in query order, with their
    //           distance verdict. Line of sight, could-see and the reacting set stay on the sim thread (docs/129 §2.2).
    // Both ride the autonomy batch's shared cut (docs/122 §14.18): the B13 request that starts a batch adds up to kEnvMax
    // Sims and kBcMax broadcasters (the latest whose game call went through our hooks), AutReference scores them on the
    // sim thread at the cut, AutWork on the worker, AutFinish compares bit for bit. Switches autoffenv / autoffbcast (off;
    // they need autshadow on: its probe, warm-up and mod guard). autoffdry: at the game's own call, the live driver is
    // compared with the worker's cut answer (staleness) and, for env, with what the game wrote (apply equivalence).
    // Counters 448-465 (docs/registry.md); abort reasons by native reason index in AppDomain ts3fixes.autoffload.reasons
    // (int[48]: env 0-23, bcast 24-47; 23 = a mod type on the worker's path).
    public static partial class Fixes
    {
        const int kEnvMax = 8, kBcMax = 16, kBcSims = 64, kOffRing = 32, kReasonModType = 23;
        const float kBcMargin = 2f;      // metres a Sim may move between the cut and the pulse (docs/208 §3.2); Mode R uses it on both sides
        const long kDryTicks = 240;      // a worker answer older than this (Simulator ticks since the request) is not dry-checked
        const int cEnv = 448, cBc = 457;

        sealed class EnvRes
        {
            public Sim S; public bool Done, Exc; public int Abort = -1;
            public float Pos, Neg; public int Flags, Num;   // flags: 1 outside, 2 window, 4 light, 8 empty room (dirtiness 0, early return), 16 residential
        }
        sealed class BcReq
        {
            public ReactionBroadcaster B; public IGameObject Obj; public float R; public CASAgeGenderFlags[] Species;
            public bool RoomOnly; public AutonomyLevel Level; public int Skip;   // Skip: 1 RoomCheck override (pool), 2 other override
        }
        sealed class BcRes
        {
            public bool Done, Exc; public int Abort = -1, N;
            public readonly Sim[] Sims = new Sim[kBcSims]; public readonly bool[] Near = new bool[kBcSims];
        }

        static readonly EnvRes[] sEnvRef = NewEnv(), sEnvWork = NewEnv();
        static readonly BcReq[] sBcReq = NewBcReq();
        static readonly BcRes[] sBcRef = NewBc(), sBcWork = NewBc();
        static readonly Sim[] sEnvSims = new Sim[kEnvMax];
        static int sEnvN, sBcN, sOffEnvRing, sOffBcRing;
        static bool sOffPosted, sOffRefRan;
        static long sOffTick;
        static readonly Sim[] sEnvRingSims = new Sim[kOffRing];
        static readonly ReactionBroadcaster[] sBcRing = new ReactionBroadcaster[kOffRing];
        static readonly int[] sOffReasons = new int[48];
        static readonly Dictionary<Type, bool> sOffTypes = new Dictionary<Type, bool>();  // filled on the sim thread only
        static FieldInfo fUpdSim, fBcReacting;
        static float sBcBuffer = 0.01f;
        static bool sOffHooksOk;

        static EnvRes[] NewEnv() { EnvRes[] a = new EnvRes[kEnvMax]; for (int i = 0; i < a.Length; i++) a[i] = new EnvRes(); return a; }
        static BcRes[] NewBc() { BcRes[] a = new BcRes[kBcMax]; for (int i = 0; i < a.Length; i++) a[i] = new BcRes(); return a; }
        static BcReq[] NewBcReq() { BcReq[] a = new BcReq[kBcMax]; for (int i = 0; i < a.Length; i++) a[i] = new BcReq(); return a; }

        static void ApplyAutOffload()
        {
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            try
            {
                fUpdSim = typeof(SimUpdate).GetField("mSim", all);
                fBcReacting = typeof(ReactionBroadcaster).GetField("mSimsReacting", all);
                FieldInfo buf = typeof(ReactionBroadcaster).GetField("kBroadcasterRadiusBuffer", all);
                if (fUpdSim == null || fBcReacting == null || buf == null) throw new MissingMemberException("private member not found");
                sBcBuffer = (float)buf.GetValue(null);
            }
            catch (Exception e) { AppliedLog().Add("AutOffload: off: " + e.Message); return; }
            List<string> failed = new List<string>();
            sOffHooksOk = Hook(failed, typeof(SimUpdate), "CalculateSimEnvironmentScore", null, typeof(AutEnvHook), "EnvHook", "EnvOrig")
                & Hook(failed, typeof(ReactionBroadcaster), "GetInRadiusSims", new Type[] { typeof(float) }, typeof(AutBcastHook), "RadiusHook", "RadiusOrig");
            if (failed.Count > 0) AppliedLog().Add("AutOffload: not patched: " + string.Join(", ", failed.ToArray()));
            AppDomain.CurrentDomain.SetData("ts3fixes.autoffload.reasons", sOffReasons);
        }

        // ---- request (sim thread, TryRequest before Post, first request of a batch) ----

        static void OffRequest()
        {
            sOffPosted = false; sOffRefRan = false; sEnvN = sBcN = 0;
            if (!sOffHooksOk) return;
            bool env = ShortcutOn("autoffenv"), bc = ShortcutOn("autoffbcast");
            if (!env && !bc) return;
            int[] c = PatchCounters();
            try
            {
                // newest first, each Sim / broadcaster once
                for (int k = 0; env && k < kOffRing && sEnvN < kEnvMax; k++)
                {
                    int at = (sOffEnvRing - 1 - k + 2 * kOffRing) % kOffRing;
                    Sim s = sEnvRingSims[at];
                    if (s == null || s.HasBeenDestroyed || s.LotCurrent == null || Array.IndexOf(sEnvSims, s, 0, sEnvN) >= 0) continue;
                    sEnvSims[sEnvN++] = s;
                    AutShadowNative.AddRow(s.ObjectId.Value, 1);
                    if (s.LotCurrent != null) AutShadowNative.AddRow(s.LotCurrent.ObjectId.Value, 0);
                }
                for (int k = 0; bc && k < kOffRing && sBcN < kBcMax; k++)
                {
                    int at = (sOffBcRing - 1 - k + 2 * kOffRing) % kOffRing;
                    ReactionBroadcaster b = sBcRing[at];
                    if (b == null || b.BroadcastingObject == null || b.BroadcasterParams == null) continue;
                    bool dup = false;
                    for (int j = 0; j < sBcN; j++) dup |= sBcReq[j].B == b;
                    if (dup) continue;
                    BcReq q = sBcReq[sBcN++];
                    q.B = b; q.Obj = b.BroadcastingObject; q.R = b.GetPulseRadius();
                    ReactionBroadcasterParams p = b.BroadcasterParams;
                    q.Species = p.SpeciesToEffect; q.RoomOnly = p.AffectBroadcasterRoomOnly; q.Level = p.AutonomyLevelToReact;
                    q.Skip = RoomCheckKind(b.GetType());
                    AutShadowNative.AddRow(q.Obj.ObjectId.Value, 0);
                }
            }
            catch (Exception e) { c[cEnv + 5]++; AutNote("offload request: " + e.Message); }
            c[cEnv] += sEnvN; c[cBc] += sBcN;
            sOffPosted = sEnvN + sBcN > 0;
            sOffTick = Simulator.TicksElapsed();
        }

        // 0 = the base RoomCheck (Lot.AreInSameRoom), 1 = PoolRoomCheckBroadcaster, 2 = any other override (mods)
        static readonly Dictionary<Type, int> sRoomKinds = new Dictionary<Type, int>();
        static int RoomCheckKind(Type t)
        {
            int k;
            if (sRoomKinds.TryGetValue(t, out k)) return k;
            MethodInfo m = t.GetMethod("RoomCheck", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            k = m == null || (m.DeclaringType == typeof(ReactionBroadcaster) && L3Ok(m)) ? 0 : m.DeclaringType.Name == "PoolRoomCheckBroadcaster" ? 1 : 2;
            sRoomKinds[t] = k;
            return k;
        }

        // A type whose environment virtuals are the game's own, unswapped (docs/128 G-M5 for this closure). Sim thread fills,
        // the worker only reads; a type the worker meets first aborts the Sim with kReasonModType (the reference ran first
        // at the same cut and saw the same objects, so this is rare).
        static bool OffTypeOk(Type t, bool onWorker)
        {
            bool ok;
            if (sOffTypes.TryGetValue(t, out ok)) return ok;
            if (onWorker) return false;
            ok = Array.IndexOf(kGameModules, t.Assembly.GetName().Name) >= 0;
            MethodInfo m = ok ? t.GetMethod("GetEnvironmentScore", new Type[] { typeof(Sim) }) : null;
            if (m != null) ok = Array.IndexOf(kGameModules, m.DeclaringType.Assembly.GetName().Name) >= 0 && L3Ok(m);
            sOffTypes[t] = ok;
            return ok;
        }

        // ---- the cut: reference (sim) and worker; then the finish ----

        static void OffScore(bool worker)
        {
            if (!sOffPosted) return;
            if (!worker) sOffRefRan = true;
            EnvRes[] er = worker ? sEnvWork : sEnvRef;
            BcRes[] br = worker ? sBcWork : sBcRef;
            int i = 0;
            for (; i < sEnvN; i++)
            {
                EnvRes r = er[i];
                r.Done = false; r.Exc = false; r.Abort = -1; r.S = sEnvSims[i];
                if (worker && AutShadowNative.Stopped()) break;
                try { EnvScore(sEnvSims[i], r, worker); }
                catch (Exception) { r.Exc = true; }
                Settle(ref r.Abort);
                r.Done = !(worker && AutShadowNative.Stopped());  // KeepPartial rule (docs/122 §14.21): valid if no stop after its reads
                if (!r.Done) return;
            }
            for (int j = 0; j < sBcN; j++)
            {
                BcRes r = br[j];
                r.Done = false; r.Exc = false; r.Abort = -1; r.N = 0;
                if (worker && AutShadowNative.Stopped()) return;
                try { BcCandidates(sBcReq[j], r); }
                catch (Exception) { r.Exc = true; }
                Settle(ref r.Abort);
                r.Done = !(worker && AutShadowNative.Stopped());
                if (!r.Done) return;
            }
        }

        static void Settle(ref int abort)
        {
            int ab = AutShadowNative.Aborted();  // always clear off the worker
            if (ab >= 0) { if (abort < 0) abort = ab; AutShadowNative.ResetAbort(); }
        }

        static void OffFinish(int lr)
        {
            if (!sOffPosted) return;
            sOffPosted = false;
            int[] c = PatchCounters();
            bool cmp = sOffRefRan && (lr == 0 || (lr == 1 && sKeepPartial));
            for (int i = 0; i < sEnvN; i++)
            {
                EnvRes w = sEnvWork[i], r = sEnvRef[i];
                if (!cmp || !w.Done || !r.Done) { c[cEnv + 4]++; w.Done = false; continue; }
                if (w.Exc || r.Exc) { c[cEnv + 5]++; w.Done = false; continue; }
                if (w.Abort >= 0 || r.Abort >= 0) { c[cEnv + 3]++; Reason(0, w.Abort >= 0 ? w.Abort : r.Abort); w.Done = false; continue; }
                bool eq = AutShadowCore.Bits(w.Pos) == AutShadowCore.Bits(r.Pos) && AutShadowCore.Bits(w.Neg) == AutShadowCore.Bits(r.Neg)
                    && w.Flags == r.Flags && w.Num == r.Num;
                c[eq ? cEnv + 1 : cEnv + 2]++;
                if (!eq) { w.Done = false; OffLog("env", r.S, w.Pos, r.Pos, w.Neg, r.Neg, w.Flags, r.Flags); }
            }
            for (int j = 0; j < sBcN; j++)
            {
                BcRes w = sBcWork[j], r = sBcRef[j];
                if (!cmp || !w.Done || !r.Done) { c[cBc + 5]++; w.Done = false; continue; }
                if (w.Exc || r.Exc) { c[cBc + 6]++; w.Done = false; continue; }
                if (w.Abort >= 0 || r.Abort >= 0) { c[cBc + 4]++; Reason(24, w.Abort >= 0 ? w.Abort : r.Abort); w.Done = false; continue; }
                int k = BcClass(w, r);
                c[cBc + 1 + k]++;  // 0 A0, 1 A1 (same set, other order), 2 A2
                if (k != 0) { w.Done = false; OffLog("bcast", sBcReq[j].Obj, w.N, r.N, 0, 0, k, 0); }
            }
            // worker answers that matched the reference stay for the dry check at the game's next call
            sOffDryTick = sOffTick; sOffDryEnvN = sEnvN; sOffDryBcN = sBcN;
        }

        static void Reason(int at, int r) { if (r >= 0 && r < 24) sOffReasons[at + r]++; }

        static int BcClass(BcRes w, BcRes r) { return AutOffloadCore.SeqClass(w.Sims, w.Near, w.N, r.Sims, r.Near, r.N); }

        static int sOffLogged;
        static void OffLog(string what, IGameObject o, float wa, float ra, float wb, float rb, int wf, int rf)
        {
            if (sOffLogged >= 100) return;
            sOffLogged++;
            try
            {
                AutShadowNative.Log("{\"t\":\"off-" + what + "\",\"obj\":" + (o != null ? o.ObjectId.Value : 0UL) + ",\"wa\":\"" + AutShadowCore.Bits(wa).ToString("X8")
                    + "\",\"ra\":\"" + AutShadowCore.Bits(ra).ToString("X8") + "\",\"wb\":\"" + AutShadowCore.Bits(wb).ToString("X8") + "\",\"rb\":\""
                    + AutShadowCore.Bits(rb).ToString("X8") + "\",\"wf\":" + wf + ",\"rf\":" + rf + "}");
            }
            catch (Exception) { }
        }

        // ---- drivers (sim thread for the reference and the dry check, worker for the run) ----

        // The read part of SimUpdate.CalculateSimEnvironmentScore, in the game's order, through the game's own static
        // helpers (CalculateObjectEnvironmentScore, CalculateContributingObjectScore). Skipped, as they write: Sim
        // reactions (DoSimEnvironmentUpdateInternal), environment events, every buff and motive write after the scan.
        static void EnvScore(Sim s, EnvRes r, bool worker)
        {
            r.Pos = r.Neg = 0f; r.Flags = 0; r.Num = 0;
            Lot lot = s.LotCurrent, home = s.LotHome;
            bool res = lot.IsResidentialLot, light = false, window = false;
            float pos = 0f, neg = 0f;
            int num = 0, flags = res ? 16 : 0;
            float ls = lot.GetEnvironmentScore(s);
            if (ls > 0f) pos += ls;
            if (ls < 0f) neg += ls;
            if (s.RabbitHoleEnvironmentScore == float.MinValue)
            {
                List<float> list = new List<float>();
                if (s.IsOutside)
                {
                    flags |= 1;
                    float range = EnvironmentScore.OutdoorEnvironmentRange;
                    GameObject[] objs = Sims3.Gameplay.Queries.GetObjects<GameObject>(s.Position, range);
                    List<EnvironmentObject> envs = new List<EnvironmentObject>();
                    foreach (Lot l in LotManager.LotsWithinRadialRange(s.PositionXZ, range)) if (res) envs.AddRange(l.GetObjects<EnvironmentObject>());
                    foreach (GameObject o in objs)
                    {
                        if (o is Sim) continue;
                        Lot ol = o.LotCurrent;
                        if (ol == null || o is EnvironmentObject || !o.IsOutside || !ol.IsResidentialLot) continue;
                        if (!EnvObjOk(o, worker)) return;
                        SimUpdate.CalculateObjectEnvironmentScore(s, o, list, ref pos, ref neg, ref light);
                        if (ol == home && FromCatalog(o)) num++;
                    }
                    foreach (EnvironmentObject e in envs)
                    {
                        if (!EnvObjOk(e, worker)) return;
                        float v = e.GetEnvironmentScore(s);
                        if (v == 0f) continue;
                        uint trees = Sims3.SimIFace.World.TreesWithinRadialRange(e.ObjectId, s.Position, range);
                        if (v < 0f) { neg += (float)trees * v; continue; }
                        for (int j = 0; j < trees; j++) list.Add(v);
                    }
                    SimUpdate.CalculateContributingObjectScore(list, ref pos, ref neg, (float)Math.PI * EnvironmentScore.OutdoorEnvironmentRange * EnvironmentScore.OutdoorEnvironmentRange, true);
                }
                else
                {
                    EnvironmentRoomInfo info = Sims3.SimIFace.World.GetInformationAboutRoom(lot.LotId, s.RoomId);
                    neg += (float)info.roomData.puddleCount * EnvironmentScore.PenaltyPerPuddleInRoom;
                    neg += (float)info.roomData.burntTileCount * EnvironmentScore.PenaltyPerBurntTileInRoom;
                    if (info.roomData.sizeInTileQuadrants == 0) { r.Pos = pos; r.Neg = neg; r.Flags = flags | 8; return; }
                    List<GameObject> inRoom = lot.GetObjectsInRoom<GameObject>(s.RoomId);
                    IAromainator[] aro = lot.GetObjects<IAromainator>();
                    int extra = aro.Length - lot.GetObjectsInRoom<IAromainator>(s.RoomId).Count;
                    for (int k = 0; k < extra; k++) inRoom.Add((GameObject)aro[k]);
                    foreach (GameObject o in inRoom)
                    {
                        if (o is Sim) continue;
                        if (!EnvObjOk(o, worker)) return;
                        if (!window) { Windows w = o as Windows; if (w != null && w.ConnectsToRoom(0)) window = true; }
                        SimUpdate.CalculateObjectEnvironmentScore(s, o, list, ref pos, ref neg, ref light);
                        if (lot == home && FromCatalog(o)) num++;
                    }
                    SimUpdate.CalculateContributingObjectScore(list, ref pos, ref neg, info.roomData.sizeInTileQuadrants / 4, false);
                }
            }
            r.Pos = pos; r.Neg = neg; r.Num = num;
            r.Flags = flags | (window ? 2 : 0) | (light ? 4 : 0);
        }

        static bool EnvObjOk(GameObject o, bool worker)
        {
            bool ok = OffTypeOk(o.GetType(), worker);
            IGameObject p = ok ? o.Parent : null;
            if (p != null) ok = OffTypeOk(p.GetType(), worker);
            if (!ok && worker) AutShadowNative.Abort(kReasonModType);
            return ok || !worker;  // the sim thread scores mod types as the game does (reference = game code)
        }

        static bool FromCatalog(GameObject o)
        {
            ComeAndSeeComponent cs = o.ComeAndSee;
            return cs != null && cs.ComeAndSeeType == ComeAndSeeType.AddedFromCatalog;
        }

        // The filter part of ReactionBroadcaster.GetInRadiusSims, on a radius kBcMargin wider (the candidate superset).
        static void BcCandidates(BcReq q, BcRes r)
        {
            r.N = 0;
            if (q.Skip != 0) { OffAbort(r); return; }
            IGameObject b = q.Obj;
            Sim[] sims = Sims3.Gameplay.Queries.GetObjects<Sim>(b.Position, q.R + sBcBuffer + kBcMargin);
            foreach (Sim sim in sims)
            {
                if (sim.GetType() != typeof(Sim)) { OffAbort(r); return; }
                if (!sim.InWorld || sim.RabbitHoleCurrent != null || sim.SimDescription.IsBonehilda || !HasSpecies(q.Species, sim.SimDescription.Species)) continue;
                if (TombRoomManager.IsObjectInATombRoom(sim) && sim.LotCurrent == b.LotCurrent && b.RoomId != sim.RoomId) continue;
                if (q.RoomOnly && !Lot.AreInSameRoom(sim, b)) continue;
                if (sim == b || !sim.CanReact(q.Level) || sim.Posture is SittingInVehicle) continue;
                bool dup = false;
                for (int i = 0; i < r.N && !dup; i++) dup = r.Sims[i] == sim;
                if (dup) continue;
                if (r.N >= kBcSims) { OffAbort(r); return; }
                r.Sims[r.N] = sim;
                r.Near[r.N++] = b.GetDistanceToObject(sim) <= q.R;
            }
        }

        // no generic Array.IndexOf on the worker: its EqualityComparer<T>.Default is a lazy static fill
        static bool HasSpecies(CASAgeGenderFlags[] a, CASAgeGenderFlags x)
        {
            for (int i = 0; i < a.Length; i++) if (a[i] == x) return true;
            return false;
        }

        // the worker aborts through ts3native (first reason wins, read by Settle); the sim thread must never call Abort
        static void OffAbort(BcRes r)
        {
            if (OnWorker()) AutShadowNative.Abort(kReasonModType);
            else if (r.Abort < 0) r.Abort = kReasonModType;
        }

        // ---- dry checks at the game's own call (sim thread, autoffdry) ----

        static long sOffDryTick;
        static int sOffDryEnvN, sOffDryBcN;
        static readonly EnvRes sDryEnv = new EnvRes();

        static EnvRes DryEnvFor(Sim s)
        {
            if (Simulator.TicksElapsed() - sOffDryTick > kDryTicks) return null;
            for (int i = 0; i < sOffDryEnvN; i++) if (sEnvWork[i].Done && sEnvWork[i].S == s) return sEnvWork[i];
            return null;
        }

        static BcRes DryBcFor(ReactionBroadcaster b)
        {
            if (Simulator.TicksElapsed() - sOffDryTick > kDryTicks) return null;
            for (int j = 0; j < sOffDryBcN; j++) if (sBcWork[j].Done && sBcReq[j].B == b) return sBcWork[j];
            return null;
        }

        // ---- hooks ----

        public class AutEnvHook
        {
            public void EnvHook()
            {
                if (!sOffHooksOk || !ShortcutOn("autoffenv")) { EnvOrig(); return; }
                Sim s = null;
                EnvRes w = null;
                int[] c = PatchCounters();
                try
                {
                    s = fUpdSim.GetValue((SimUpdate)(object)this) as Sim;
                    if (s != null) { sEnvRingSims[sOffEnvRing] = s; sOffEnvRing = (sOffEnvRing + 1) % kOffRing; }
                    w = s != null && ShortcutOn("autoffdry") ? DryEnvFor(s) : null;
                    if (w != null)
                    {
                        EnvScore(s, sDryEnv, false);
                        c[cEnv + 6]++;
                        if (AutShadowCore.Bits(w.Pos) == AutShadowCore.Bits(sDryEnv.Pos) && AutShadowCore.Bits(w.Neg) == AutShadowCore.Bits(sDryEnv.Neg)
                            && w.Flags == sDryEnv.Flags && w.Num == sDryEnv.Num) c[cEnv + 7]++;
                        w.Done = false;  // one dry check per answer
                    }
                }
                catch (Exception) { c[cEnv + 5]++; w = null; }
                EnvOrig();
                if (w == null) return;
                try
                {
                    // apply equivalence: the game's own Decoration / Dirtiness writes against the live driver (residential lots;
                    // the empty-room early return writes Dirtiness 0 only)
                    Motives m = s.Motives;
                    if ((sDryEnv.Flags & 16) == 0 || !m.HasMotive(CommodityKind.Decoration) || !m.HasMotive(CommodityKind.Dirtiness)) return;
                    bool eq = (sDryEnv.Flags & 8) != 0 ? m.GetValue(CommodityKind.Dirtiness) == 0f
                        : AutShadowCore.Bits(m.GetValue(CommodityKind.Decoration)) == AutShadowCore.Bits(sDryEnv.Pos)
                          && AutShadowCore.Bits(m.GetValue(CommodityKind.Dirtiness)) == AutShadowCore.Bits(sDryEnv.Neg);
                    if (eq) c[cEnv + 8]++;
                }
                catch (Exception) { c[cEnv + 5]++; }
            }
            public void EnvOrig() { } // receives SimUpdate.CalculateSimEnvironmentScore's original header
        }

        public class AutBcastHook
        {
            public Dictionary<ObjectGuid, Sim> RadiusHook(float pulseRadius)
            {
                if (!sOffHooksOk || !ShortcutOn("autoffbcast")) return RadiusOrig(pulseRadius);
                ReactionBroadcaster b = (ReactionBroadcaster)(object)this;
                sBcRing[sOffBcRing] = b; sOffBcRing = (sOffBcRing + 1) % kOffRing;
                Dictionary<ObjectGuid, Sim> d = RadiusOrig(pulseRadius);
                if (!ShortcutOn("autoffdry")) return d;
                int[] c = PatchCounters();
                try
                {
                    BcRes w = DryBcFor(b);
                    if (w == null || d == null) return d;
                    w.Done = false;
                    c[cBc + 7]++;
                    // the apply step as designed (docs/208 §3.3): the worker's candidates in its order, the sim-thread checks live
                    ReactionBroadcasterParams p = b.BroadcasterParams;
                    IGameObject o = b.BroadcastingObject;
                    Dictionary<Sim, Sim> reacting = fBcReacting.GetValue(b) as Dictionary<Sim, Sim>;
                    List<ObjectGuid> rebuilt = new List<ObjectGuid>();
                    for (int i = 0; i < w.N; i++)
                    {
                        Sim sim = w.Sims[i];
                        if (sim == null || sim.HasBeenDestroyed) continue;
                        if (p.ReactorLineOfSight && !sim.CanSeeObject(o)) continue;
                        if (p.ReactorCouldSeeCheck && !sim.CouldSeeObject(o, sim.Position)) continue;
                        if ((reacting != null && reacting.ContainsKey(sim)) || o.GetDistanceToObject(sim) <= pulseRadius) rebuilt.Add(sim.ObjectId);
                    }
                    bool eq = rebuilt.Count == d.Count;
                    int k = 0;
                    if (eq) foreach (ObjectGuid g in d.Keys) eq &= rebuilt[k++] == g;
                    if (eq) c[cBc + 8]++;
                }
                catch (Exception) { c[cBc + 6]++; }
                return d;
            }
            public Dictionary<ObjectGuid, Sim> RadiusOrig(float pulseRadius) { return null; } // receives ReactionBroadcaster.GetInRadiusSims's original header
        }
    }
}
