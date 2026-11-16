using System;
using System.Reflection;
using System.Text;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interactions;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // burnttilefloor (tuning kBurntTileFloor, off by default; docs/277 §3, §4.1). EA bug fix.
    //
    // Sim+MopBurntTiles (MopFloor, solo, autonomous "clean up burnt floor") asks its definition's GetMoppableLocations(lot)
    // = World.GetBurntTiles(lot) in both its Test (offer while any tile passes IsLocationMoppableBySim + CanMopPuddle) and its
    // Run (pushes Terrain.MopBurnt for the first valid tile) [verified, decompiled]. Nothing tests the floor: on the SV-Spring
    // Keaton lot every MopBurnt plan in 11 runs aimed at goal 1064.7,52.8,1243.2, 3.0 m above the floor the Sims stand on, and
    // ended FailedBecauseNoDestinationSpecified; the tile stays burnt, so autonomy offers the same tile again (docs/277 §3;
    // same shape as the roof puddles of splashroof, docs/546 §16).
    //
    // The fix filters that one list: a burnt tile above the ground floor with no solid floor under it (SrRoofSpot's floor rule
    // on the tile's own LotLocation: level > 0 and !World.HasSolidFloor) is left out. Test then answers false when only such
    // tiles are left (no offer, no search spent on it), and Run goes to the first real tile. For every Sim, household included:
    // the visible outcome equals vanilla's (the tile is never mopped either way, docs/277 §4.1 household rule; EA bug fix behind
    // its own switch). Nothing is written: the tile stays burnt in the save. Other GetBurntTiles callers are untouched.
    // Counters (registry fixes-1135): [1135] tiles left out, [1136] lists that lost a tile, [1137] lists left empty, [1138] errors.
    // Harness check: BurntTileCheck ("list", "push", "result"), repro burnt-tile-floor.
    public static partial class Fixes
    {
        const int kCBtDropped = 1135, kCBtLists = 1136, kCBtEmpty = 1137, kCBtErr = 1138;
        static bool sBtReady;

        static void ApplyBurntTileFloor()
        {
            Type mop = typeof(Sim).GetNestedType("MopBurntTiles", BindingFlags.Public | BindingFlags.NonPublic);
            Type def = mop != null ? mop.GetNestedType("Definition", BindingFlags.Public | BindingFlags.NonPublic) : null;
            if (def == null) { AppliedLog().Add("burnttilefloor: Sim+MopBurntTiles+Definition not found"); return; }
            sBtReady = Patch(def, "GetMoppableLocations", new Type[] { typeof(ulong) }, typeof(BurntTileHook), "LocHook", "LocOrig");
        }

        // a tile a Sim cannot stand on: above the ground floor, no solid floor there (world lot never)
        static bool BtNoFloor(ulong lot, LotLocation loc)
        {
            return lot != 0 && lot != ulong.MaxValue && loc.mLevel > 0 && !World.HasSolidFloor(lot, loc);
        }

        public class BurntTileHook
        {
            public LotLocation[] LocHook(ulong lotId)
            {
                LotLocation[] all = LocOrig(lotId);
                if (!sBtReady || all == null || all.Length == 0 || OnWorker() || !ShortcutOn("burnttilefloor")) return all;
                int[] c = PatchCounters();
                try
                {
                    int keep = 0;
                    bool[] drop = new bool[all.Length];
                    for (int i = 0; i < all.Length; i++) { drop[i] = BtNoFloor(lotId, all[i]); if (!drop[i]) keep++; }
                    if (keep == all.Length) return all;
                    LotLocation[] r = new LotLocation[keep];
                    for (int i = 0, k = 0; i < all.Length; i++) if (!drop[i]) r[k++] = all[i];  // EA's order kept
                    c[kCBtDropped] += all.Length - keep; c[kCBtLists]++;
                    if (keep == 0) c[kCBtEmpty]++;
                    return r;
                }
                catch (Exception) { c[kCBtErr]++; return all; }
            }
            public LotLocation[] LocOrig(ulong lotId) { return null; } // receives Sim+MopBurntTiles+Definition.GetMoppableLocations's original header
        }

        // Harness check (test only, agent reflect_call), on the active Sim's lot:
        //   list    burnt tiles: count, how many have no floor (level, HasSolidFloor), first 12
        //   push    queues EA's MopBurntTiles on every household Sim on that lot (the repro forces the try, docs rule "repro actions")
        //   result  counters 1135-1138
        public static object BurntTileCheck(string what)
        {
            int[] c = PatchCounters();
            if (what == "result")
                return "burnttilefloor: tiles left out 1135=" + c[kCBtDropped] + ", lists 1136=" + c[kCBtLists] + ", left empty 1137=" + c[kCBtEmpty] + ", errors 1138=" + c[kCBtErr];
            Sim sim = Sim.ActiveActor;
            Lot lot = sim != null ? sim.LotCurrent : null;
            if (lot == null || lot.IsWorldLot) return "burnttilefloor check: no active Sim on a lot";
            if (what == "list")
            {
                LotLocation[] t = World.GetBurntTiles(lot.LotId, LotLocation.Invalid);
                StringBuilder b = new StringBuilder();
                int nf = 0;
                for (int i = 0; i < t.Length; i++)
                {
                    bool no = BtNoFloor(lot.LotId, t[i]);
                    if (no) nf++;
                    if (i < 12) b.Append(" [").Append(t[i].mX).Append(',').Append(t[i].mZ).Append(" L").Append(t[i].mLevel).Append(no ? " nofloor]" : " floor]");
                }
                return "burnttilefloor: lot " + lot.LotId.ToString("X") + " burnt tiles " + t.Length + ", no floor " + nf + ":" + b;
            }
            if (what == "push")
            {
                int n = 0;
                foreach (Sim s in lot.GetSims())
                {
                    if (s == null || s.Household != sim.Household || s.IsPet) continue;
                    InteractionInstance ii = Sim.MopBurntTiles.Singleton.CreateInstance(s, s, new InteractionPriority(InteractionPriorityLevel.UserDirected), false, true);
                    if (ii != null && s.InteractionQueue.Add(ii)) n++;
                }
                return "burnttilefloor: MopBurntTiles queued for " + n + " household Sims on lot " + lot.LotId.ToString("X") + " (switch " + (ShortcutOn("burnttilefloor") ? "on" : "off") + ")";
            }
            return "burnttilefloor <list|push|result>";
        }
    }
}
