using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Objects.Environment;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.Gameplay.UI;

namespace Ts3Fixes
{
    // docs/370 §63 kCloudedWeatherStone (default off, needs cloudedborn): EA's WeatherStone.TrySpawnWeatherStone draws a random
    // community lot (not a port) and places the stone near it with FindGoodLocation. A born lot answers with terrain only, so the
    // spot would differ and the stone would sit by a lot that never pages in. When a candidate lot is out, this runs EA's loop
    // with one change: each drawn lot pages in (only that lot) before its spot is searched. EA's draws, EA's placement call, EA's
    // retry count; random-equal (Rodney 2026-12-05). No candidate out: EA's body unchanged. Community lots only (no household).
    public static partial class Fixes
    {
        static int sCbStonePaged, sCbStonePlaced;
        // docs/370 §194: ids made inside TrySpawnWeatherStone while a lot is in re-cloud-out (the stone, script objects made in the call)
        internal static int sWsScope;
        internal static readonly Dictionary<ulong, bool> sWsTags = new Dictionary<ulong, bool>();
        // docs/370 §202 (quit-cancel-1210): objects the vacation pre-spawn made (CbVacationPreSpawn), made id -> spawner id; the
        // re-cloud census pairs them only while their spawner is live (RecloudCore.SpawnerMade). Cleared with sWsTags.
        internal static readonly Dictionary<ulong, ulong> sSpMadeBy = new Dictionary<ulong, ulong>();
        internal static void WsMade(ObjectGuid g)
        {
            if (g == ObjectGuid.InvalidObjectGuid) return;
            if (sWsScope > 0 && sWsTags.Count < 64) sWsTags[g.Value] = true;
            if (sFpPole != 0 && sFpKids.Count < 512) sFpKids[g.Value] = sFpPole;   // §198; shortcut: 512 per session, a miss only keeps the FAIL
            if (sMtScope > 0 && sMtTags.Count < 64) sMtTags[g.Value] = true;   // shortcut: 64 ids per world session (a meteor makes ~10); a miss only keeps the FAIL
        }
        // docs/370 §196: same mechanism for Meteor.MeteorCollisionCallback (rocks, fires made at the impact, up to 15 m away, maybe on a re-clouding lot)
        internal static int sMtScope;
        internal static readonly Dictionary<ulong, bool> sMtTags = new Dictionary<ulong, bool>();
        public class CbMeteorHook
        {
            public static void CollisionHook()
            {
                bool tag = sRcLots.Count > 0; if (tag) sMtScope++;
                try { CollisionOrig(); } finally { if (tag) sMtScope--; }
            }
            public static void CollisionOrig() { } // receives Meteor.MeteorCollisionCallback's original body
        }

        static bool CbStoneOn() { return ShortcutOn("cloudedborn") && Instantiator.kCloudedWeatherStone && CbCount() > 0; }

        static void ApplyCloudedWeatherStone()
        {
            Patch(typeof(WeatherStone), "TrySpawnWeatherStone", Type.EmptyTypes, typeof(CbStoneHook), "SpawnHook", "SpawnOrig");
            Patch(typeof(Sims3.Gameplay.Objects.Miscellaneous.Meteor), "MeteorCollisionCallback", Type.EmptyTypes, typeof(CbMeteorHook), "CollisionHook", "CollisionOrig");   // §196 (tag only)
        }

        // true = handled here; false = EA's body runs (guards fail, no candidate out, or a reflection miss)
        static bool CbStoneSpawn()
        {
            WeatherStone live = WeatherStone.Instance;
            if (!WeatherStone.ShouldSpawn || GameUtils.IsAnyTravelBasedWorld() || Responder.Instance.TutorialModel.IsTutorialRunning() || (live != null && !live.HasBeenDestroyed)) return false;
            FieldInfo inst = typeof(WeatherStone).GetField("sInstance", BindingFlags.NonPublic | BindingFlags.Static);
            if (inst == null) return false;
            List<Lot> list = new List<Lot>();
            bool anyOut = false;
            foreach (Lot l in LotManager.AllLotsWithoutCommonExceptions)
                if (l.IsCommunityLot && l.CommercialLotSubType != CommercialLotSubType.kEP10_Port) { list.Add(l); anyOut |= CbIndex(l.LotId) >= 0; }
            if (!anyOut) return false;
            WeatherStone s = GlobalFunctions.CreateObjectOutOfWorld("WeatherStone", ProductVersion.EP8) as WeatherStone;
            inst.SetValue(null, s);
            bool placed = false;
            for (int tries = 10; !placed && list.Count > 0 && tries > 0; tries--)
            {
                Lot lot = RandomUtil.GetRandomObjectFromList(list);
                if (CbIndex(lot.LotId) >= 0 && CbPageIn(lot.LotId, "weather stone")) sCbStonePaged++;
                Vector3 pos = lot.Position, fwd = lot.ForwardVector;
                FindGoodLocationBooleans c = FindGoodLocationBooleans.PreferEmptyTiles | FindGoodLocationBooleans.Routable | FindGoodLocationBooleans.LocatorMustBeOnGrassDirtOrSand | FindGoodLocationBooleans.AllowOnSlopes;
                if (s != null && GlobalFunctions.FindGoodLocation(s, new World.FindGoodLocationParams(pos, c), out pos, out fwd))
                {
                    Vector3 dir = (pos - lot.Position).Normalize();
                    if (dir == Vector3.Zero) dir = fwd;
                    s.SetPosition(pos);
                    s.SetForward(dir);
                    s.AddToWorld();
                    placed = true;
                    sCbStonePlaced++;
                    DiagLine("cloudedborn: weather stone lot=0x" + lot.LotId.ToString("X16") + " paged " + sCbStonePaged + " placed " + sCbStonePlaced);
                    break;
                }
                list.Remove(lot);
            }
            if (!placed)
            {
                if (s != null) s.Destroy();
                inst.SetValue(null, null);
            }
            return true;
        }

        public class CbStoneHook
        {
            public static void SpawnHook()
            {
                bool done = false;
                bool tag = sRcLots.Count > 0; if (tag) sWsScope++;
                try { done = CbStoneOn() && CbStoneSpawn(); }
                catch (Exception x) { DiagLine("cloudedborn: weather stone threw " + x.GetType().Name + ": " + x.Message); done = WeatherStone.Instance != null; }
                if (!done) { try { SpawnOrig(); } catch (Exception) { if (tag) sWsScope--; throw; } }
                if (tag) { try { WeatherStone w = WeatherStone.Instance; if (w != null && !w.HasBeenDestroyed) WsMade(w.ObjectId); } catch (Exception) { } sWsScope--; }
                try { CbKeepLate(WeatherStone.Instance); } catch (Exception) { }   // a stone placed on a lot whose check is pending
            }
            public static void SpawnOrig() { } // receives WeatherStone.TrySpawnWeatherStone's original body
        }
    }
}
