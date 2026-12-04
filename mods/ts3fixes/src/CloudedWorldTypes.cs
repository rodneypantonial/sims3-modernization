using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interfaces;
using Sims3.Gameplay.Objects.Miscellaneous;
using Sims3.Gameplay.TimeTravel;
using Sims3.SimIFace;
using Queries = Sims3.Gameplay.Queries;

namespace Ts3Fixes
{
    // Clouded lever 3 (docs/370 §45; rules in CloudedWorldTypesCore.cs; switch kCloudedWorldTypes, default off, needs
    // kCloudedBorn). Replaces the blanket world-type refusals of the cloudedborn mark with per-hook rules:
    // - future world: rule 12 only for residential lots (descendant home pick); cause-effect spawners and time statues pin;
    //   CauseEffectService.PostFutureWorldLoadProcess's per-lot steps replayed at page-in on lots still born when it ran;
    // - vacation: ObjectSpawner pin kept (first-arrival pre-spawn rolls are random), logged per lot by the mark;
    // - University: no blanket rule existed (verified), nothing changes.
    // Household: only lots the mark already finds cloudable; no Sim is touched (born lots hold no Sims; the replay skips
    // inventories and Sims as EA's CleanUpForMoving does, and a born lot has neither).
    public static partial class Fixes
    {
        static bool sCwtHooked;
        // CauseEffectService arrival pass this world: -1 not run, else CloudedWorldTypes.Replay's pass value
        static int sCwtPass = -1;
        static readonly Dictionary<ulong, bool> sCwtBornAtPass = new Dictionary<ulong, bool>();
        static int sCwtReplayed;

        static bool CwtOn() { return ShortcutOn("cloudedborn") && Instantiator.kCloudedWorldTypes; }

        static void ApplyCloudedWorldTypes()
        {
            sCwtHooked = Patch(typeof(CauseEffectService), "PostFutureWorldLoadProcess", null, typeof(CwtHook), "PassHook", "PassOrig");
            World.OnWorldQuitEventHandler -= CwtWorldQuit;
            World.OnWorldQuitEventHandler += CwtWorldQuit;
        }

        static void CwtWorldQuit(object sender, EventArgs e) { sCwtPass = -1; sCwtBornAtPass.Clear(); sCwtReplayed = 0; }

        static bool CwtFutureOn(bool future) { return CloudedWorldTypes.FutureOn(future, CwtOn(), sCwtHooked); }

        // the mark's rule 12 for one lot (false = the lot is not refused for being on a future world)
        static bool CwtFutureRefuses(bool future, Lot lot)
        {
            bool r = CloudedWorldTypes.FutureRefuses(future, CwtOn(), sCwtHooked, lot.IsResidentialLot);
            if (r && CwtFutureOn(future)) CbDiag("cloudedworldtypes: refused lot=0x" + lot.LotId.ToString("X16") + " why=" + CloudedWorldTypes.kWhyDescendant);
            return r;
        }

        static bool CwtSpawnerQuiet(bool future)
        {
            return CloudedWorldTypes.SpawnerQuiet(future, GameUtils.IsOnVacation(), ObjectSpawner.EnableSpawnerWarnings, CwtOn(), sCwtHooked);
        }

        // set by CbMark for the mark pass only
        static bool sCwtMarkFuture;
        static string CwtPin(GameObject g)
        {
            return CloudedWorldTypes.Pin(sCwtMarkFuture, g is ICauseEffectSpawner, g is ITimeStatue);
        }

        // page-in, after the world-start replay (EA runs the arrival pass after every post-world initializer)
        static void CwtReplay(Lot lot)
        {
            bool born;
            int steps = CloudedWorldTypes.Replay(sCwtPass, sCwtBornAtPass.TryGetValue(lot.LotId, out born) && born);
            if (steps == 0) return;
            string step = "begin";
            try
            {
                if ((steps & CloudedWorldTypes.kReplayMeteor) != 0)
                {
                    // MeteorShower.DisposeMeteorShowerRocks, this lot's part (burnt tiles are per lot id in the engine: EA's own
                    // loop already reached this lot)
                    step = "meteor";
                    foreach (MeteorShower m in Queries.GetObjects<MeteorShower>())
                        if (m != null && m.LotCurrent == lot) { m.RemoveFromWorld(); m.Destroy(); }
                    step = "rocks";
                    foreach (RockGemMetalBase r in Queries.GetObjects<RockGemMetalBase>())
                        if (r != null && r.LotCurrent == lot && !r.Collected && (r.Guid == RockGemMetal.SpaceRockLarge || r.Guid == RockGemMetal.SpaceRockMedium || r.Guid == RockGemMetal.SpaceRockSmall))
                        { r.RemoveFromWorld(); r.Destroy(); }
                    step = "fires";
                    MethodInfo fires = typeof(Lot).GetMethod("RemoveAllFires", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                    fires.Invoke(lot, null);
                }
                step = "CleanUpForMoving";
                lot.CleanUpForMoving();
                sCwtReplayed++;
                DiagLine("cloudedworldtypes: replay lot=0x" + lot.LotId.ToString("X16") + " steps=" + steps + " n=" + sCwtReplayed);
            }
            catch (Exception x) { DiagLine("cloudedworldtypes: replay lot=0x" + lot.LotId.ToString("X16") + " step " + step + " threw " + x.GetType().Name + ": " + x.Message); }
        }

        public class CwtHook
        {
            // read only around EA's body: the dirty flag is cleared inside it, so it is read first; lots still born then are
            // the ones its per-lot steps missed
            public void PassHook()
            {
                int pass = -1;
                try
                {
                    if (CwtOn())
                    {
                        sCwtBornAtPass.Clear();
                        for (int i = 0; i < CloudedNative.Count(); i++) sCwtBornAtPass[CloudedNative.Id(i)] = true;
                        FieldInfo f = typeof(CauseEffectService).GetField("sPersistableData", BindingFlags.Static | BindingFlags.NonPublic);
                        object pd = f == null ? null : f.GetValue(null);
                        FieldInfo d = pd == null ? null : pd.GetType().GetField("WorldStateDirty");
                        if (d != null)
                        {
                            bool dirty = (bool)d.GetValue(pd);
                            bool dys = ((CauseEffectService)(object)this).GetCurrentCauseEffectWorldState() == CauseEffectWorldState.kDystopiaState;
                            pass = !dirty ? 0 : dys ? 2 : 1;
                        }
                        // shortcut: dirty unread (EA field renamed) = no replay, logged; born lots then miss EA's cleanup pass.
                        // Upgrade to a mark-time refusal if this line is ever seen.
                        if (pass < 0) DiagLine("cloudedworldtypes: arrival pass state unknown, no replay");
                    }
                }
                catch (Exception x) { DiagLine("cloudedworldtypes: pass hook threw " + x.GetType().Name); pass = -1; }
                PassOrig();
                sCwtPass = pass;
                if (pass >= 0) DiagLine("cloudedworldtypes: arrival pass=" + pass + " born=" + sCwtBornAtPass.Count);
            }
            public void PassOrig() { } // receives CauseEffectService.PostFutureWorldLoadProcess's original body
        }
    }
}
