using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Objects.Beds;
using Sims3.Gameplay.Objects.Counters;
using Sims3.Gameplay.Objects.Electronics;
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
    // is touched. Pins replayed: Bed, Counter, ParkingSpace, MooringPost, TV, world builder data (CloudedCore.PinLifted).
    public static partial class Fixes
    {
        // EA's HasData at this load's WorldBuilderData.StartupComplete: 1 yes, 0 no, -1 not seen (cloudedborn off, or no hook)
        static int sCbWbData = -1;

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
                step = "world builder data";
                CbWorldBuilderReplay(lot, (flags & CloudedCore.kFlagWbData) != 0);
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
                CbOwnablesReplay(lot, ref step);
            }
            catch (Exception x) { DiagLine("cloudedborn: replay lot=0x" + id.ToString("X16") + " step " + step + " threw " + x.GetType().Name + ": " + x.Message); }
        }


        // docs/370 §50 (kCloudedOwnables lifts these pins at the mark): EA's three per-object world-start statics, on this lot's objects.
        // Lots marked without the switch hold none of these objects, so the steps find nothing there.
        delegate void CbVoidFn();   // the game mscorlib (2.0) has no plain Action
        static void CbOwnablesReplay(Lot lot, ref string step)
        {
            // Vehicle.PostWorldLoadFixup: map tags of the occupants' household, fog/snow look (EP8), hover effect of a vehicle in use (EP11)
            step = "Vehicle";
            MethodInfo fog = typeof(Vehicle).GetMethod("OnStartupFogSnow", kCbAny), hover = typeof(Vehicle).GetMethod("CreateHoverEffectHelper", kCbAny);
            bool ep8 = GameUtils.IsInstalled(ProductVersion.EP8), ep11 = GameUtils.IsInstalled(ProductVersion.EP11);
            foreach (Vehicle v in Queries.GetObjects<Vehicle>())
            {
                if (v == null || v.LotCurrent != lot) continue;
                foreach (Sims3.Gameplay.Actors.Sim sim in v.Occupants)
                {
                    if (sim == null || sim.MapTagManager == null || sim.Household == null) continue;
                    foreach (Sims3.Gameplay.Actors.Sim a in sim.Household.AllActors)
                        if (a != null && a.MapTagManager != null && a.MapTagManager.HasTag(sim))
                        {
                            if (a.MapTagManager.HasTag(v)) a.MapTagManager.RefreshTag(v); else a.MapTagManager.AddTag(v);
                        }
                }
                // bound delegates, not Invoke: ts3fixes swaps CreateHoverEffectHelper (Batch582), and Invoke on a swapped method throws
                if (ep8) ((CbVoidFn)Delegate.CreateDelegate(typeof(CbVoidFn), v, fog))();
                if (ep11 && v.InUse) ((CbVoidFn)Delegate.CreateDelegate(typeof(CbVoidFn), v, hover))();
            }
            // BikeRack.PostWorldLoadFixup: each bike slot's contained bicycle becomes the reserved one
            step = "BikeRack";
            FieldInfo bikes = typeof(BikeRack).GetField("mReservedBikes", kCbAny), slots = typeof(BikeRack).GetField("kBikeSlots", kCbAny);
            foreach (BikeRack r in Queries.GetObjects<BikeRack>())
            {
                if (r == null || r.LotCurrent != lot) continue;
                Bicycle[] res = (Bicycle[])bikes.GetValue(r);
                Slot[] sl = (Slot[])slots.GetValue(null);
                for (int i = 0; i < sl.Length; i++) res[i] = r.GetContainedObject(sl[i]) as Bicycle;
            }
            // Crib.PostWorldLoad: a held stuffed animal that is gone (or no stuffed animal) is cleared, else parented again without fade
            step = "Crib";
            FieldInfo held = typeof(Crib).GetField("mContainedStuffedAnimal", kCbAny);
            MethodInfo parent = typeof(Crib).GetMethod("ParentStuffedAnimal", kCbAny);
            foreach (Crib c in Queries.GetObjects<Crib>())
            {
                if (c == null || c.LotCurrent != lot) continue;
                ObjectGuid g = (ObjectGuid)held.GetValue(c);
                if (g == ObjectGuid.InvalidObjectGuid) continue;
                IScriptProxy p = Simulator.GetProxy(g);
                IStuffedAnimal sa = p == null ? null : p.Target as IStuffedAnimal;
                if (sa == null) held.SetValue(c, ObjectGuid.InvalidObjectGuid);
                else parent.Invoke(c, new object[] { sa, false });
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
            int others = 0;
            foreach (WorldBuilderData.WorldBuilderDataObject o in Queries.GetObjects<WorldBuilderData.WorldBuilderDataObject>())
                if (o != null) { if (o.LotCurrent == lot) mine.Add(o); else others++; }
            // StartupBegin: destroy empty ones, all of them when the lot holds more than one, then replace wrong instances
            foreach (WorldBuilderData.WorldBuilderDataObject o in mine) o.DestroyIfEmpty();
            List<WorldBuilderData.WorldBuilderDataObject> left = new List<WorldBuilderData.WorldBuilderDataObject>();
            foreach (WorldBuilderData.WorldBuilderDataObject o in mine) if (o != null && !o.HasBeenDestroyed) left.Add(o);
            if (left.Count > 1) { foreach (WorldBuilderData.WorldBuilderDataObject o in left) Simulator.DestroyObject(o.ObjectId); left.Clear(); }
            foreach (WorldBuilderData.WorldBuilderDataObject o in left) o.ReplaceWithCorrectInstanceIfNecessary();
            if (hasData)
            {
                FieldInfo mode = wb.GetField("sMode", kCbAny), c1 = wb.GetField("sWorldBuilderDataObjectCache", kCbAny),
                    c2 = wb.GetField("sWorldBuilderDataObjectLotCache", kCbAny), post = wb.GetField("PostLoadWorldBuilderData", kCbAny);
                object before = mode.GetValue(null);
                Delegate postBefore = post.GetValue(null) as Delegate;
                post.SetValue(null, null);
                mode.SetValue(null, WorldBuilderData.Mode.Read);
                c1.SetValue(null, null); c2.SetValue(null, null);
                try
                {
                    WorldBuilderData.ClearKeyRemap();
                    // the data-keyed readers walk every data object left: only this lot's, unless another one is still there
                    if (others == 0)
                    {
                        DonatableComponent.LoadAllWorldBuilderData();
                        TreasureComponent.LoadAllWorldBuilderData();
                        TombObjectData.LoadWorldBuilderData();
                    }
                    else DiagLine("cloudedborn: replay lot=0x" + lot.LotId.ToString("X16") + " data-keyed readers skipped: " + others + " data objects of other lots");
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
                if (o != null && o.LotCurrent == lot) o.Destroy();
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
