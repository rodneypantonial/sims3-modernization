using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Objects.Beds;
using Sims3.Gameplay.Objects.Counters;
using Sims3.Gameplay.Objects.Door;
using Sims3.Gameplay.Objects.Electronics;
using Sims3.Gameplay.Objects.HobbiesSkills;
using Sims3.Gameplay.Objects.Plumbing;
using Sims3.Gameplay.Objects.Tables;
using Sims3.Gameplay.Objects.Vehicles;
using Sims3.Gameplay.ObjectComponents;
using Sims3.Gameplay.WorldBuilderUtil;
using Sims3.SimIFace;
using Sims3.Gameplay.Interfaces;
using Queries = Sims3.Gameplay.Queries;

namespace Ts3Fixes
{
    // cloudedborn page-in replay of EA's world-start fixups (docs/370 §27, P6 / O3). A born lot misses the world-start
    // initializers that walk every object once; each step here is EA's own step, in EA's initializer order, restricted to the
    // objects of the lot paged in. Only lots the mark found cloudable come here, and those are never a household's lot at the
    // mark; a later move-in pages the lot in before EA reads it, so the objects are in their vanilla world-start state. No Sim
    // is touched. Pins replayed: Bed, Counter, ParkingSpace, MooringPost, TV, world builder data, Potion, SculptingStation,
    // SlidingBookcase (CloudedCore.PinLifted).
    public static partial class Fixes
    {
        // EA's HasData at this load's WorldBuilderData.StartupComplete: 1 yes, 0 no, -1 not seen (cloudedborn off, or no hook)
        static int sCbWbData = -1;
        static readonly ResourceKey CbWbdKey = GlobalFunctions.CreateProductKey("WorldBuilderDataObject");

        const BindingFlags kCbAny = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

        static void CbWorldStartReplay(Lot lot, uint flags)
        {
            ulong id = lot.LotId;
            string step = "begin";
            try
            {
                // Bed.PostLoadFixup: an end table held in a bed's containment slot is unparented and set at the slot
                step = "Bed";
                foreach (TableEnd t in Queries.GetObjects<TableEnd>())
                {
                    Bed bed = t == null || t.LotCurrent != lot ? null : t.Parent as Bed;
                    if (bed == null) continue;
                    foreach (Slot s in bed.GetContainmentSlots())
                        if (t == bed.GetContainedObject(s))
                        {
                            Vector3 p = bed.GetPositionOfSlot(s), fw = bed.GetForwardOfSlot(s);
                            t.UnParent(); t.SetPosition(p); t.SetForward(fw);
                            break;
                        }
                }
                // Counter.PostWorldLoadFixup: a sink in the food-prep slot moves to the sink slot
                step = "Counter";
                foreach (Counter c in Queries.GetObjects<Counter>())
                    if (c != null && c.LotCurrent == lot)
                    {
                        Sink sink = c.GetContainedObject(c.MapSlot(Cabinetry.kContainmentSlotFoodPrepBase)) as Sink;
                        if (sink != null) sink.ParentToSlot(c, c.MapSlot(Cabinetry.kSinkSlotBase));
                    }
                // ParkingSpace.PostWorldLoadFixup: the parked vehicle becomes the reserved one
                step = "ParkingSpace";
                FieldInfo psRes = typeof(ParkingSpace).GetField("mReservedVehicle", kCbAny);
                foreach (ParkingSpace ps in Queries.GetObjects<ParkingSpace>())
                    if (ps != null && ps.LotCurrent == lot)
                    {
                        IUsesParkingSpace v = ps.GetParkedVehicle();
                        if (v != null && v != ps.ReservedVehicle) psRes.SetValue(ps, v);
                    }
                // MooringPost.PostWorldLoadFixup: reserve the moored boat, its idle, tether and water footprint; no boat: footprint off
                step = "MooringPost";
                FieldInfo mpRes = typeof(MooringPost).GetField("mReservedVehicle", kCbAny);
                MethodInfo tether = typeof(MooringPost).GetMethod("StartTetherEffect", kCbAny), fpOn = typeof(MooringPost).GetMethod("EnableWaterFootprint", kCbAny),
                    fpOff = typeof(MooringPost).GetMethod("DisableWaterFootprint", kCbAny);
                foreach (MooringPost mp in Queries.GetObjects<MooringPost>())
                {
                    if (mp == null || mp.LotCurrent != lot) continue;
                    Boat b = mp.GetParkedBoat();
                    if (b != null)
                    {
                        if (b != mp.ReservedVehicle) mpRes.SetValue(mp, b);
                        b.StartBoatIdle(true);
                        tether.Invoke(mp, null);
                        fpOn.Invoke(mp, new object[] { false });
                    }
                    else fpOff.Invoke(mp, null);
                }
                // docs/370 §41.8: the per-object H3 target initializers, on this lot's objects only (EA runs them world-wide at world
                // start: GameObject.ValidateDataDrivenObjects, CookingProcess.PostWorldRecipeCheck, UberBoxPedestal.AdoptObjects)
                step = "H3 targets";
                foreach (GameObject g in lot.GetObjects<GameObject>())
                {
                    if (g == null || g.HasBeenDestroyed) continue;
                    Sims3.Gameplay.Interfaces.IDataDrivenObject dd = g as Sims3.Gameplay.Interfaces.IDataDrivenObject;
                    if (dd != null && !dd.IsDataValid()) { GameObject x = dd.GetObjectToDeleteOnInvalidData(); if (x != null && !x.HasBeenDestroyed) x.Destroy(); continue; }
                    Sims3.Gameplay.Interfaces.IPartOfCookingProcess cp = g as Sims3.Gameplay.Interfaces.IPartOfCookingProcess;
                    if (cp != null && cp.CookingProcess != null && cp.CookingProcess.Recipe == null)
                    {
                        cp.OnRecipeUninstalled();
                        if (Sims3.SimIFace.Objects.IsValid(g.ObjectId)) g.SetObjectToReset();
                    }
                    Sims3.Gameplay.InteractionsShared.IArtPedestal ap = g as Sims3.Gameplay.InteractionsShared.IArtPedestal;
                    if (ap != null) ap.AddInteractionsToDisplayedObject();
                }
                // docs/370 §41.8: three per-object world-start statics, on this lot's objects only. Each reads only the object and
                // its slots or lot (no season, alarm, random or household state), so page-in time gives vanilla's world-start result.
                // Potion.CheckVfxState: a potion held in a chemistry lab's slot 0 stops its visual effect
                step = "Potion";
                foreach (ChemistryLab cl in Queries.GetObjects<ChemistryLab>())
                    if (cl != null && cl.LotCurrent == lot) { Potion po = cl.GetContainedObject(Slot.ContainmentSlot_0) as Potion; if (po != null) po.StopVisualFX(); }
                // SculptingStation.StartUpInits: the sculpture on the station (slot 0, or a Sim sculpture's target) and the one in
                // slot 1 get the station's sell / continue / scrap interactions (OnAddedToStation is private)
                step = "SculptingStation";
                MethodInfo curSc = typeof(SculptingStation).GetMethod("GetCurrentSculpture", kCbAny), onAdded = typeof(SculptingStation).GetMethod("OnAddedToStation", kCbAny);
                foreach (SculptingStation ss in Queries.GetObjects<SculptingStation>())
                {
                    if (ss == null || ss.LotCurrent != lot) continue;
                    GameObject s0 = curSc.Invoke(ss, null) as GameObject, s1 = ss.GetContainedObject(Slot.ContainmentSlot_1) as GameObject;
                    if (s0 != null && s0.SculptureComponent != null) onAdded.Invoke(ss, new object[] { s0 });
                    if (s1 != null && s1.SculptureComponent != null) onAdded.Invoke(ss, new object[] { s1 });
                }
                // SlidingBookcase.PostWorldStartup: an unexplored bookcase fogs its back room (lights in it off). Before the world
                // builder step, as EA's StartupComplete is the last initializer (its light defaults run after the fog). The global fog
                // fade time it sets (1 s) is set again by every fog-marker writer before use (bookcase, TombRoomManager) [verified].
                step = "SlidingBookcase";
                foreach (SlidingBookcase sb in Queries.GetObjects<SlidingBookcase>())
                    if (sb != null && sb.LotCurrent == lot) sb.FogIfUnexplored();
                step = "world builder data";
                CbWorldBuilderReplay(lot, (flags & CloudedCore.kFlagWbData) != 0);
                // docs/370 §47 B2: tomb opacity cleanup + fog, keystone panels, treasure dedupe
                step = "tomb";
                CbTombAfter(lot);
                // TV.PostWorldInit (EP4 initializer): a TV left on the home-movie channel plays it again
                step = "TV";
                if (GameUtils.IsInstalled(ProductVersion.EP4))
                {
                    FieldInfo chan = typeof(TV).GetField("mPlayingChannel", kCbAny);
                    MethodInfo play = typeof(TV).GetMethod("PlayGivenChannel", kCbAny, null, new Type[] { typeof(string) }, null);
                    const string kHome = "Gameplay/Excel/TV/TVChannel:HomeMovie";
                    foreach (TV tv in Queries.GetObjects<TV>())
                        if (tv != null && tv.LotCurrent == lot && tv.IsTurnedOn() && (chan.GetValue(tv) as string) == kHome) play.Invoke(tv, new object[] { kHome });
                }
                // docs/370 §47: BuffetTable.PostLoadFixup (per table: served recipes vs the serving containers in its slots)
                step = "BuffetTable";
                foreach (Sims3.Gameplay.Objects.Miscellaneous.BuffetTable bt in lot.GetObjects<Sims3.Gameplay.Objects.Miscellaneous.BuffetTable>())
                    if (bt != null && !bt.HasBeenDestroyed) bt.OnLoadFixup();
                // docs/370 §47: HorseJump.PostWorldLoadStartup (new game only) links jumps whose end and start slots meet, on the
                // jump's own lot. EA's CheckForConnectingJumps reads the active lot when one is set (none at a new game's world
                // start [inferred, I-660-A03]); at page-in the active lot is the household's, so the link runs on LotCurrent here.
                step = "HorseJump";
                if (GameStates.IsNewGame) CbLinkHorseJumps(lot);
            }
            catch (Exception x) { DiagLine("cloudedborn: replay lot=0x" + id.ToString("X16") + " step " + step + " threw " + x.GetType().Name + ": " + x.Message); }
        }


        // EA's CheckForConnectingJumps loop for each jump of the lot, in lot order (first previous and first next match win)
        static void CbLinkHorseJumps(Lot lot)
        {
            Type hj = typeof(Sims3.Gameplay.Objects.HobbiesSkills.HorseJump);
            FieldInfo prev = hj.GetField("mPreviousConnectingJump", kCbAny), next = hj.GetField("mNextConnectingJump", kCbAny);
            PropertyInfo ss = hj.GetProperty("StartSlots", kCbAny), es = hj.GetProperty("EndSlots", kCbAny);
            Sims3.Gameplay.Objects.HobbiesSkills.HorseJump[] all = lot.GetObjects<Sims3.Gameplay.Objects.HobbiesSkills.HorseJump>();
            foreach (Sims3.Gameplay.Objects.HobbiesSkills.HorseJump me in all)
            {
                if (me == null) continue;
                Vector3 meStart = me.GetSlotPosition(((Slot[])ss.GetValue(me, null))[0]), meEnd = me.GetSlotPosition(((Slot[])es.GetValue(me, null))[0]);
                foreach (Sims3.Gameplay.Objects.HobbiesSkills.HorseJump o in all)
                {
                    if (prev.GetValue(me) != null && next.GetValue(me) != null) break;
                    if (o == null || o == me || o.IsCavaletti != me.IsCavaletti) continue;
                    if (o.GetSlotPosition(((Slot[])es.GetValue(o, null))[0]).IsSimilarTo(meStart, 0.05f)) { prev.SetValue(me, o); next.SetValue(o, me); }
                    else if (o.GetSlotPosition(((Slot[])ss.GetValue(o, null))[0]).IsSimilarTo(meEnd, 0.05f)) { next.SetValue(me, o); prev.SetValue(o, me); }
                }
            }
        }

        // WorldBuilderData.StartupBegin's per-lot steps, then (EA's HasData was true at the mark) the data readers between
        // StartupBegin and StartupComplete for this lot's objects, then StartupComplete's destroy. EA's world-start read window
        // (mode Read, fresh caches, key remap cleared after each object) is opened and closed around the reads, in one call with
        // no yield, so no other script reads data in it.
        static void CbWorldBuilderReplay(Lot lot, bool hasData)
        {
            Type wb = typeof(WorldBuilderData);
            // the world-builder data objects of this lot; any other one left in the world would join EA's data-keyed readers
            List<WorldBuilderData.WorldBuilderDataObject> mine = new List<WorldBuilderData.WorldBuilderDataObject>();
            int others = 0, adopted = 0;
            foreach (WorldBuilderData.WorldBuilderDataObject o in Queries.GetObjects<WorldBuilderData.WorldBuilderDataObject>())
            {
                if (o == null || o.HasBeenDestroyed) continue;
                if (o.LotCurrent == lot) { mine.Add(o); continue; }
                // §41.11: under play flow a data object can still sit on no lot (null or the world lot) at its lot's replay; EA's
                // reads would then find no data for the lot (Get goes through the object's lot). One standing on this lot is this lot's.
                if ((o.LotCurrent == null || o.LotCurrent.IsWorldLot) && LotManager.GetLotAtPoint(o.Position) == lot) { mine.Add(o); adopted++; continue; }
                others++;
            }
            // StartupBegin: destroy empty ones, all of them when the lot holds more than one, then replace wrong instances
            foreach (WorldBuilderData.WorldBuilderDataObject o in mine) o.DestroyIfEmpty();
            List<WorldBuilderData.WorldBuilderDataObject> left = new List<WorldBuilderData.WorldBuilderDataObject>();
            foreach (WorldBuilderData.WorldBuilderDataObject o in mine) if (o != null && !o.HasBeenDestroyed) left.Add(o);
            if (left.Count > 1) { foreach (WorldBuilderData.WorldBuilderDataObject o in left) Simulator.DestroyObject(o.ObjectId); left.Clear(); }
            // EA's replacement creates the new data object at LotCurrent: an adopted one off any lot is left as it is (logged)
            int oldInst = 0;
            foreach (WorldBuilderData.WorldBuilderDataObject o in left)
                if (o.LotCurrent == lot) o.ReplaceWithCorrectInstanceIfNecessary(); else if (o.GetResourceKey() != CbWbdKey) oldInst++;
            left.RemoveAll(o => o == null || o.HasBeenDestroyed);
            if (adopted > 0 || oldInst > 0) DiagLine("cloudedborn: replay lot=0x" + lot.LotId.ToString("X16") + " wbd-adopted=" + adopted + " old-instance=" + oldInst + " others=" + others);
            if (hasData)
            {
                FieldInfo mode = wb.GetField("sMode", kCbAny), c1 = wb.GetField("sWorldBuilderDataObjectCache", kCbAny),
                    c2 = wb.GetField("sWorldBuilderDataObjectLotCache", kCbAny), post = wb.GetField("PostLoadWorldBuilderData", kCbAny);
                object before = mode.GetValue(null);
                Delegate postBefore = post.GetValue(null) as Delegate;
                post.SetValue(null, null);
                mode.SetValue(null, WorldBuilderData.Mode.Read);
                c1.SetValue(null, null); c2.SetValue(null, null);
                // EA's lookup would cache this lot's one data object by LotCurrent; an adopted one is given to it directly
                if (left.Count == 1 && left[0].LotCurrent != lot)
                {
                    Dictionary<ulong, WorldBuilderData.WorldBuilderDataObject> lc = new Dictionary<ulong, WorldBuilderData.WorldBuilderDataObject>();
                    lc[lot.LotId] = left[0]; c2.SetValue(null, lc);
                }
                try
                {
                    WorldBuilderData.ClearKeyRemap();
                    // docs/370 §41.11: EA's data-keyed readers (Donatable, Treasure, Tomb) key off every data object in the world and
                    // run each object's own loader; here the same loaders run for the keys whose object is on this lot, whatever other
                    // data objects are still in the world, so play-flow page-ins (others > 0) no longer skip them
                    int keyed = CbReadKeyed(lot);
                    DiagLine("cloudedborn: replay lot=0x" + lot.LotId.ToString("X16") + " data-keyed readers ran: objects=" + keyed + " others=" + others);
                    // docs/370 §47 B2: TombRoomManager.PostWorldStartup's data step for this lot (markers per object, by LotCurrent)
                    CbTombWb(lot);
                    // AdventureComponent's reader walks every object: this lot's only
                    FieldInfo adv = typeof(AdventureComponent).GetField("mAdventureKey", kCbAny);
                    foreach (GameObject g in lot.GetObjects<GameObject>())
                        if (g != null && g.AdventureComponent != null)
                            adv.SetValue(g.AdventureComponent, WorldBuilderData.Get("AdventureComponent", g.ObjectId, "AdventureKey", string.Empty));
                    // StartupComplete: LoadWorldBuilderData on every IHasWorldBuilderData object (this lot's), remap cleared after each
                    WorldBuilderData.ClearKeyRemap();
                    foreach (IHasWorldBuilderData h in Queries.GetObjects<IHasWorldBuilderData>())
                    {
                        GameObject g = h as GameObject;
                        if (g == null || g.LotCurrent != lot) continue;
                        try { h.LoadWorldBuilderData(); } catch (Exception) { }
                        WorldBuilderData.ClearKeyRemap();
                    }
                }
                finally
                {
                    mode.SetValue(null, before);
                    c1.SetValue(null, null); c2.SetValue(null, null);
                }
                // StartupComplete's PostLoadWorldBuilderData: what this lot's objects subscribed runs once, as at world start
                Delegate added = post.GetValue(null) as Delegate;
                post.SetValue(null, postBefore);
                if (added != null)
                    foreach (Delegate d in added.GetInvocationList())
                        try { d.Method.Invoke(d.Target, new object[0]); } catch (Exception) { }
            }
            // StartupComplete destroys every data object (with or without data); the mark never saw them
            foreach (WorldBuilderData.WorldBuilderDataObject o in Queries.GetObjects<WorldBuilderData.WorldBuilderDataObject>())
                if (o != null && !o.HasBeenDestroyed && (o.LotCurrent == lot || mine.Contains(o))) o.Destroy();
        }

        // EA's three data-keyed readers in EA's order, each restricted to keys whose object is on this lot. Each key's loader is EA's
        // per-object one (Donatable / Treasure: Get through the object's own lot data object; Tomb: the root GetAllRoots returns,
        // first data object wins, the component added first when missing). Returns the objects loaded.
        static int CbReadKeyed(Lot lot)
        {
            int n = 0;
            MethodInfo don = typeof(DonatableComponent).GetMethod("LoadWorldBuilderData", kCbAny, null, Type.EmptyTypes, null);
            foreach (ObjectGuid k in WorldBuilderData.GetAllAttributes("DonatableComponent").Keys)
            {
                GameObject g = k.ObjectFromId<GameObject>();
                if (g != null && g.LotCurrent == lot && g.Donatable != null) { don.Invoke(g.Donatable, null); n++; }
            }
            MethodInfo tre = typeof(TreasureComponent).GetMethod("LoadWorldBuilderData", kCbAny, null, Type.EmptyTypes, null);
            foreach (ObjectGuid k in WorldBuilderData.GetAllAttributes("TreasureComponent").Keys)
            {
                GameObject g = k.ObjectFromId<GameObject>();
                if (g != null && g.LotCurrent == lot && g.TreasureComponent != null) { tre.Invoke(g.TreasureComponent, null); n++; }
            }
            MethodInfo tNew = null, tOld = null;
            foreach (MethodInfo m in typeof(TombObjectData).GetMethods(kCbAny))
            {
                ParameterInfo[] p = m.GetParameters();
                if (!m.IsStatic || p.Length != 2 || p[0].ParameterType != typeof(GameObject)) continue;
                if (m.Name == "LoadWorldBuilderDataForObject") tNew = m;
                else if (m.Name == "LoadOldWorldBuilderDataForObject") tOld = m;
            }
            foreach (KeyValuePair<ObjectGuid, IWorldBuilderData> kv in WorldBuilderData.GetAllRoots("TombObjectComponent"))
            {
                GameObject g = kv.Key.ObjectFromId<GameObject>();
                if (g == null || g.LotCurrent != lot) continue;
                if (TombObjectData.ComponentIsMissing(g) && g is ICanHasTombObjectComponent) g.AddComponent<TombObjectDynamicComponent>(new object[0]);
                MethodInfo m = tNew != null && tNew.GetParameters()[1].ParameterType.IsInstanceOfType(kv.Value) ? tNew
                    : tOld != null && tOld.GetParameters()[1].ParameterType.IsInstanceOfType(kv.Value) ? tOld : null;
                if (m != null) { m.Invoke(null, new object[] { g, kv.Value }); n++; }
            }
            return n;
        }

        // docs/370 §38 G1: before an architecture twin's layer copy (world-file id) is dropped, its world-builder data (EA keys it by
        // object id: Stairs mIsHidden, Pool) moves to the kept copy's id in the lot's data objects, so the replay's
        // LoadWorldBuilderData finds it as vanilla's world start does. Returns the entries moved, -1 when the kept id already
        // has data or the data cannot be read (the caller then keeps the layer copy: differs, fails closed).
        static int CbRekeyWbd(Lot lot, ObjectGuid from, ObjectGuid to)
        {
            try
            {
                FieldInfo fr = typeof(WorldBuilderData).GetField("mRoots", kCbAny), fa = typeof(WorldBuilderData).GetField("mAttributes", kCbAny);
                if (fr == null || fa == null) return -1;
                List<WorldBuilderData> data = new List<WorldBuilderData>();
                foreach (WorldBuilderData.WorldBuilderDataObject o in lot.GetObjects<WorldBuilderData.WorldBuilderDataObject>())
                    if (o != null && !o.HasBeenDestroyed && o.WorldBuilderData != null) data.Add(o.WorldBuilderData);
                int n = 0;
                for (int pass = 0; pass < 2; pass++)
                    foreach (WorldBuilderData d in data)
                    {
                        var roots = fr.GetValue(d) as Dictionary<string, Dictionary<ObjectGuid, IWorldBuilderData>>;
                        var attrs = fa.GetValue(d) as Dictionary<string, Dictionary<ObjectGuid, Dictionary<string, IWorldBuilderData>>>;
                        int a = CloudedCore.Rekey(roots, from, to, pass == 1), b = CloudedCore.Rekey(attrs, from, to, pass == 1);
                        if (a < 0 || b < 0) return -1;
                        if (pass == 1) n += a + b;
                    }
                return n;
            }
            catch (Exception) { return -1; }
        }
    }
}
