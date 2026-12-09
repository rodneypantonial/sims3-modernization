using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interfaces;
using Sims3.Gameplay.Objects;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // docs/370 §162 EP census (EA laptop fix2 triage, 2026-12-09). Census only: nothing here changes what EA does to a Sim or an
    // object; the hooks record ids and run EA's body unchanged. Rules in CloudedEpCensusCore (pure, selftest epcensus).
    // A: a Spirit made this session by SpiritMaker.MakeSpiritFromSpawner (EA's random spawner roll, 10 % day / 25 % night) is a
    //    random object, out of count, census and worth at every end, and out of the native-only key list. A Spirit loaded from a
    //    save, or made by a career / Sim interaction, has no origin record and still counts.
    // D: a SocialJig whose startup ran after EA's world start (EA's social placement; Jig.ExportContent returns false, so a jig is
    //    never saved [verified, decompiled Jig.cs]) is Sim-bound transient content; one started during the world load counts.
    public static partial class Fixes
    {
        static readonly Dictionary<ulong, int> sCbTransient = new Dictionary<ulong, int>();   // object id -> origin, cleared at world quit
        static int sCbSpiritSpawner;   // > 0 inside EA's MakeSpiritFromSpawner

        static void ApplyCloudedEpCensus()
        {
            Patch(typeof(SpiritMaker), "MakeSpiritFromSpawner", new Type[] { typeof(Lot) }, typeof(CbSpiritHooks), "FromSpawnerHook", "FromSpawnerOrig");
            Patch(typeof(SpiritMaker), "MakeSpirit", new Type[] { typeof(Lot), typeof(bool), typeof(ISpirit).MakeByRefType(), typeof(bool) }, typeof(CbSpiritHooks), "MakeHook", "MakeOrig");
            Patch(typeof(SocialJig), "OnStartup", Type.EmptyTypes, typeof(CbJigHook), "StartHook", "StartOrig");
        }

        static void CbTransientAdd(ulong id, int origin)
        {
            if (id != 0 && ShortcutOn("cloudedborn")) sCbTransient[id] = origin;
        }

        static bool CbTransientObj(GameObject g)
        {
            int o;
            if (g == null || !sCbTransient.TryGetValue(g.ObjectId.Value, out o)) return false;
            return CloudedEpCensusCore.TransientOut(o, g is Sims3.Gameplay.Objects.Spawners.Spirit, g is SocialJig);
        }

        // native-only entry (no script proxy): a recorded spawner Spirit stays out of the key list (the class is the origin's)
        static bool CbTransientNative(ulong id)
        {
            int o;
            return sCbTransient.TryGetValue(id, out o) && CloudedEpCensusCore.TransientOut(o, o == CloudedEpCensusCore.kOriginSpawnerSpirit, false);
        }

        public static class CbSpiritHooks
        {
            public static bool FromSpawnerHook(Lot lot)
            {
                sCbSpiritSpawner++;
                try { return FromSpawnerOrig(lot); }
                finally { sCbSpiritSpawner--; }
            }
            public static bool FromSpawnerOrig(Lot lot) { return lot == null; } // receives SpiritMaker.MakeSpiritFromSpawner
            public static bool MakeHook(Lot lot, bool setHidden, out ISpirit spirit, bool allowMovement)
            {
                bool r = MakeOrig(lot, setHidden, out spirit, allowMovement);
                try { if (r && spirit != null && sCbSpiritSpawner > 0) CbTransientAdd(spirit.ObjectId.Value, CloudedEpCensusCore.kOriginSpawnerSpirit); }
                catch (ResetException) { throw; }
                catch (Exception) { }
                return r;
            }
            public static bool MakeOrig(Lot lot, bool setHidden, out ISpirit spirit, bool allowMovement) { spirit = null; return setHidden && allowMovement && lot == null; } // receives SpiritMaker.MakeSpirit (4 args)
        }

        public abstract class CbJigHook : SocialJig
        {
            public void StartHook()
            {
                StartOrig();
                try { if (sCbWorldStarted) CbTransientAdd(ObjectId.Value, CloudedEpCensusCore.kOriginSocialJig); }
                catch (ResetException) { throw; }
                catch (Exception) { }
            }
            public void StartOrig() { } // receives SocialJig.OnStartup
        }

        // C: every reflection call of an EA instance method in the clouded replays goes through here (docs/370 §162 C)
        static void CbInvoke0(object o, MethodInfo m)
        {
            if (CloudedEpCensusCore.BindCall(m.IsStatic, m.ReturnType == typeof(void), m.GetParameters().Length, o != null)) ((CbVoidFn)Bind(typeof(CbVoidFn), o, m))();
            else m.Invoke(o, null);
        }

        // B: ids of the lot's objects (before / after the treasure roll)
        static List<ulong> CbLotObjIds(Lot lot)
        {
            List<ulong> l = new List<ulong>();
            foreach (GameObject g in lot.GetObjects<GameObject>()) if (g != null) l.Add(g.ObjectId.Value);
            return l;
        }
    }
}
