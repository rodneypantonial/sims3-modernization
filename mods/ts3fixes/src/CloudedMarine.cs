using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Objects.MarineLife;

namespace Ts3Fixes
{
    // cloudedrecloudmarine, game side of CloudedMarineCore.cs. No mod data in saves: nothing here is persisted.
    public static partial class Fixes
    {
        static bool McOn() { return RecloudOn() && ShortcutOn("cloudedrecloudmarine"); }
        static bool McEa(GameObject g) { return g.GetType() == typeof(Shark) || g.GetType() == typeof(Dolphin); }

        // the pre-checks let EA's animals pass so the job can start and remove them; the last check before the write stays strict
        static Dictionary<ulong, bool> McOmit(ulong id, Dictionary<ulong, bool> omit)
        {
            if (!McOn()) return omit;
            Dictionary<ulong, bool> all = omit == null ? new Dictionary<ulong, bool>() : new Dictionary<ulong, bool>(omit);
            int n = CloudedIc.LotCount(Lo(id), Hi(id));
            for (int i = 0; i < n; i++)
            {
                ulong o = CloudedIc.LotObject(Lo(id), Hi(id), i);
                GameObject g = RcObj(o) as GameObject;
                if (g is MarineLifeBase && McEa(g)) all[o] = true;
            }
            return all;
        }

        sealed class McWorld : CloudedMarineCore.IWorld
        {
            public Lot L;
            readonly Dictionary<object, Type> mPosture = new Dictionary<object, Type>();

            readonly List<GameObject> mJigs = new List<GameObject>();

            public long NowUs() { return CbNowUs(); }
            public List<object> Animals()
            {
                List<object> r = new List<object>();
                foreach (MarineLifeBase m in Sims3.Gameplay.Queries.GetObjects<MarineLifeBase>())
                    if (!m.HasBeenDestroyed && m.LotCurrent == L) r.Add(m);
                return r;
            }
            public bool PlayerOnLot()
            {
                foreach (Sim s in Sims3.Gameplay.Queries.GetObjects<Sim>())
                    if (s.LotCurrent == L && UdPlayer(s)) return true;
                return false;
            }
            public bool EaClass(object a) { return McEa((GameObject)a); }
            public List<object> Users(object a)
            {
                List<object> r = new List<object>();
                foreach (Sim s in Sims3.Gameplay.Queries.GetObjects<Sim>())
                {
                    if (s.InteractionQueue == null) continue;
                    foreach (InteractionInstance i in s.InteractionQueue.InteractionList)
                        if (object.ReferenceEquals(i.Target, a)) { r.Add(s); break; }
                }
                return r;
            }
            public bool Player(object s) { return UdPlayer((Sim)s); }
            public bool Dying(object s) { return ((Sim)s).IsDying(); }
            public bool AttackState(object a)
            {
                MarineLifeBase m = (MarineLifeBase)a;
                if (m.IsAttacking) return true;
                if (m.CurrentState == null) return false;
                MarineLifeStateType t = m.CurrentState.StateType;
                return t == MarineLifeStateType.AttackInit || t == MarineLifeStateType.AttackCircle
                    || t == MarineLifeStateType.Attack || t == MarineLifeStateType.AttackFinish;
            }
            public string Line(object a)
            {
                MarineLifeBase m = (MarineLifeBase)a;
                return "class=" + m.GetType().Name + " object=0x" + m.ObjectId.Value.ToString("X16") + " state="
                    + (m.CurrentState == null ? "none" : m.CurrentState.StateType.ToString());
            }
            public void DisableAttack(object a) { Shark k = a as Shark; if (k != null) k.DisableAttackMode(); }
            public void Mark(object a) { ((MarineLifeBase)a).Destroying = true; }
            public void ClearRoute(object a)
            {
                ((MarineLifeBase)a).mActiveRoute = null;
                Shark k = a as Shark; if (k != null) k.mRouteTargetSlotAvailable = false;
            }
            public void Cancel(object s)
            {
                Sim sim = (Sim)s;
                mPosture[s] = sim.Posture == null ? null : sim.Posture.GetType();
                foreach (InteractionInstance i in sim.InteractionQueue.InteractionList)
                {
                    FieldInfo f = i.GetType().GetField("mSharkAttackJig", BindingFlags.Instance | BindingFlags.NonPublic);
                    GameObject jig = f == null ? null : f.GetValue(i) as GameObject;
                    if (jig != null) mJigs.Add(jig);
                }
                sim.InteractionQueue.CancelAllInteractions();
            }
            // never a reset of the Sim: it is unknown whether that keeps the scuba posture
            public bool Free(object s, object a)
            {
                Sim sim = (Sim)s;
                foreach (InteractionInstance i in sim.InteractionQueue.InteractionList)
                    if (object.ReferenceEquals(i.Target, a)) return false;
                Type was;
                return !sim.IsDying() && (!mPosture.TryGetValue(s, out was) || (sim.Posture == null ? null : sim.Posture.GetType()) == was);
            }
            public void Destroy(object a)
            {
                MarineLifeBase m = (MarineLifeBase)a;
                object spawner = m.mSpawnerParent;
                m.Destroy();
                if (spawner != null) McForget(spawner, m);
            }
            // EA's SharkAttack.Cleanup destroys its jig; one it did not reach stays on the lot
            public void DropJigs()
            {
                foreach (GameObject j in mJigs)
                    if (!j.HasBeenDestroyed) { j.Destroy(); Log("leftover jig destroyed object=0x" + j.ObjectId.Value.ToString("X16")); }
                mJigs.Clear();
            }
            public void Log(string line) { DiagLine("recloud marine lot=0x" + L.LotId.ToString("X16") + " " + line); }
        }

        // EA drops the entry through the object's disposed event; if it is still there, call EA's own handler
        static void McForget(object spawner, MarineLifeBase m)
        {
            const BindingFlags f = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            FieldInfo set = typeof(ObjectSpawner).GetField("mObjectSet", f);
            IDictionary d = set == null ? null : set.GetValue(spawner) as IDictionary;
            if (d == null || !d.Contains(m)) return;
            MethodInfo drop = typeof(ObjectSpawner).GetMethod("OnObjectDisposed", f);
            if (drop != null) drop.Invoke(spawner, new object[] { m });
            DiagLine("recloud marine spawner-entry " + (d.Contains(m) ? "STILL LISTED" : "dropped") + " object=0x" + m.ObjectId.Value.ToString("X16"));
        }
    }
}
