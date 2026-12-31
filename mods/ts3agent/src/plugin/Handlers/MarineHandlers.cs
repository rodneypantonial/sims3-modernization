using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Objects.MarineLife;
using Sims3.Gameplay.Objects.Spawners;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Ts3Agent
{
    // recloud-tasklots-marine repro. Test only. Sharks / dolphins of one dive lot, and one NPC diver that a shark attacks.
    public static partial class Handlers
    {
        static string sMarineNpc = "";
        static bool sMarineAttacked;

        static void RegisterMarine()
        {
            Dispatcher.Register("marine_state", MarineState);
            Dispatcher.Register("marine_spawn", MarineSpawn);
            Dispatcher.Register("marine_diver", MarineDiver);
            Dispatcher.Register("marine_attack", MarineAttack);
            Dispatcher.Register("marine_recloud", MarineRecloud);
        }

        static Lot MarineLot(Args a)
        {
            if (a.Has("lot")) return FindLot(a.Str("lot"));
            List<Lot> dives = DiveLots();
            if (dives.Count == 0) throw new McpException("hollow repro: no dive lot in " + GameUtils.GetCurrentWorld());
            return dives[0];
        }

        static List<MarineLifeBase> MarineOn(Lot lot)
        {
            List<MarineLifeBase> l = new List<MarineLifeBase>();
            foreach (MarineLifeBase m in Sims3.Gameplay.Queries.GetObjects<MarineLifeBase>())
                if (!m.HasBeenDestroyed && m.LotCurrent == lot) l.Add(m);
            return l;
        }

        static string MarineStateOf(MarineLifeBase m) { return m.CurrentState == null ? "none" : m.CurrentState.StateType.ToString(); }

        // ts3fixes' own household test (household, selectable, unknown scope): the agent must agree with the job under test
        static bool MarinePlayer(Sim s)
        {
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = asm.GetType("Ts3Fixes.Fixes", false);
                if (t == null) continue;
                MethodInfo m = t.GetMethod("UdPlayer", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (m == null) break;
                return (bool)m.Invoke(null, new object[] { s });
            }
            throw new McpException("hollow repro: Ts3Fixes.Fixes.UdPlayer not found");
        }

        // the diver picked by marine_diver: never a household, selectable or unknown Sim
        static Sim MarineNpc(Args a)
        {
            if (sMarineNpc == "") throw new McpException("hollow repro: marine_diver picked no NPC");
            Dictionary<string, object> v = Util.Obj();
            v["sim"] = sMarineNpc;
            Sim s = Util.FindSim(new Args(v), "sim");
            if (s.SimDescription == null || MarinePlayer(s)) throw new McpException(s.FullName + " is a household Sim: refused");
            return s;
        }

        // marine_state {lot?}: sharks, dolphins, animals (classes and states), and the NPC diver (lot, posture, on_shark).
        static object MarineState(Args a)
        {
            RequireLive();
            Lot lot = MarineLot(a);
            List<MarineLifeBase> all = MarineOn(lot);
            int sharks = 0; string list = "";
            foreach (MarineLifeBase m in all)
            {
                if (m is Shark) sharks++;
                list += (list == "" ? "" : ",") + m.GetType().Name + ":" + MarineStateOf(m);
            }
            Dictionary<string, object> r = Util.Obj();
            r["count"] = all.Count;
            r["sharks"] = sharks;
            r["list"] = list;
            r["attacked"] = sMarineAttacked;
            if (sMarineNpc != "" && !a.Has("no_npc"))
            {
                Sim s = MarineNpc(a);
                int on = 0;
                if (s.InteractionQueue != null)
                    foreach (Sims3.Gameplay.Interactions.InteractionInstance i in s.InteractionQueue.InteractionList)
                        if (i.Target is MarineLifeBase) on++;
                string posture = s.Posture == null ? "" : s.Posture.GetType().FullName;
                r["npc"] = s.FullName;
                r["npc_on_lot"] = s.LotCurrent == lot;
                r["npc_on_shark"] = on;
                r["npc_posture"] = posture;
                r["npc_scuba"] = posture.IndexOf("Scuba", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            return r;
        }

        // marine_recloud {lot?}: ts3fixes' own re-cloud of the dive lot (its refusals apply); poll CloudedBornCheck recloud-poll.
        static object MarineRecloud(Args a)
        {
            RequireLive();
            string op = "recloud:0x" + MarineLot(a).LotId.ToString("X16");
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = asm.GetType("Ts3Fixes.Fixes", false);
                MethodInfo m = t == null ? null : t.GetMethod("CloudedBornCheck", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (m != null) return m.Invoke(null, new object[] { op });
            }
            throw new McpException("hollow repro: Ts3Fixes.Fixes.CloudedBornCheck not found");
        }

        // marine_spawn {lot?}: the lot's marine life spawners spawn one animal each (EA's protected SpawnObject) if the lot has no shark.
        static object MarineSpawn(Args a)
        {
            RequireLive();
            Lot lot = MarineLot(a);
            int spawned = 0;
            foreach (MarineLifeSpawner sp in Sims3.Gameplay.Queries.GetObjects<MarineLifeSpawner>())
            {
                if (sp.LotCurrent != lot || MarineOn(lot).Exists(delegate(MarineLifeBase m) { return m is Shark; })) continue;
                MethodInfo f = sp.GetType().GetMethod("SpawnObject", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, Type.EmptyTypes, null);
                if (f == null) throw new McpException("MarineLifeSpawner.SpawnObject() not found");
                f.Invoke(sp, null);
                spawned++;
            }
            Dictionary<string, object> r = Util.Obj();
            r["spawned"] = spawned;
            r["count"] = MarineOn(lot).Count;
            return r;
        }

        // marine_diver {lot?}: phase 1 picks a grown NPC with a body in the world; every call then runs scuba_dive for it (visit, then dive).
        static object MarineDiver(Args a)
        {
            RequireLive();
            Lot lot = MarineLot(a);
            if (sMarineNpc == "")
                foreach (Sim s in Sims3.Gameplay.Queries.GetObjects<Sim>())
                {
                    if (s.SimDescription == null || MarinePlayer(s) || !s.SimDescription.IsHuman || !s.SimDescription.YoungAdultOrAbove) continue;
                    if (s.InteractionQueue == null || s.IsDying()) continue;
                    sMarineNpc = s.FullName;
                    break;
                }
            Sim npc = MarineNpc(a);
            Dictionary<string, object> v = Util.Obj();
            v["sim"] = npc.FullName;
            v["lot"] = "lot:" + lot.LotId;
            return ScubaDive(new Args(v));
        }

        // marine_attack {lot?}: a resting shark of the lot goes to AttackInit on the NPC diver (EA's own state request).
        static object MarineAttack(Args a)
        {
            RequireLive();
            Lot lot = MarineLot(a);
            Sim s = MarineNpc(a);
            if (s.LotCurrent != lot) throw new McpException("hollow repro: " + s.FullName + " is not on the dive lot");
            Shark shark = null;
            foreach (MarineLifeBase m in MarineOn(lot)) if (m is Shark) { shark = (Shark)m; break; }
            if (shark == null) throw new McpException("hollow repro: no shark on the dive lot");
            shark.RequestState(MarineLifeStateType.AttackInit, s.SimDescription);
            sMarineAttacked = true;
            Dictionary<string, object> r = Util.Obj();
            r["npc"] = s.FullName;
            r["shark"] = MarineStateOf(shark);
            return r;
        }
    }
}
