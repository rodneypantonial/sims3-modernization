using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay;
using Sims3.Gameplay.Objects.Decorations;
using Sims3.Gameplay.Objects.MinorPets;
using Sims3.SimIFace;
using Sims3.SimIFace.Enums;

namespace Ts3Agent
{
    // Test only (docs/handoff/recloud-tasklots-1231.md): caged small pets over a re-cloud. Runs only in a Repro- save or in the new
    // game load_world started (ts3fixes CloudedSaveGuardCore.TestWorld), never on the household's home lot.
    //   cagepets_put   {cage: id, empty?: true}  EA's own put-in (MinorPetTerrarium.Stock); empty: the cage is only tracked
    //                  {loose_near: id}          a loose small pet on that object's lot (the control: its lot must be refused)
    //   cagepets_proof {op: "ping"|"read"}       ping asks each pet's script to stop its animation (state 1); only that script writes 2.
    //                  read: one verdict line over all tracked cages, then the pets are set active again.
    public static partial class Handlers
    {
        static void RegisterCagePets()
        {
            Dispatcher.Register("cagepets_put", CagePetsPut);
            Dispatcher.Register("cagepets_proof", CagePetsProof);
        }

        sealed class CpCase { public ulong Cage, Pet; public MinorPetSpecies Species; public string Tick; }
        static readonly List<CpCase> sCp = new List<CpCase>();
        static bool sCpPinged;
        static readonly FieldInfo sCpState = typeof(MinorPet).GetField("mBehaviorSMCState", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        static readonly FieldInfo sCpTick = typeof(BirdCage).GetField("mLastUpdateTime", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        // the one test-world rule lives in ts3fixes; without ts3fixes nothing runs
        static void RequireTestWorld(string cmd)
        {
            MethodInfo m = null;
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = asm.GetType("Ts3Fixes.CloudedSaveGuardCore", false);
                if (t != null) { m = t.GetMethod("TestWorld"); break; }
            }
            if (m == null || !(bool)m.Invoke(null, new object[] { GameStates.LoadFileName, AppDomain.CurrentDomain.GetData("ts3agent.newgame") as string }))
                throw new McpException(cmd + ": test worlds only (a Repro- save or the harness's own new game)");
        }

        static Lot CpLot(GameObject g)
        {
            Lot lot = g.LotCurrent, home = Household.ActiveHousehold != null ? Household.ActiveHousehold.LotHome : null;
            if (lot == null || lot.IsWorldLot || home == null || lot == home) throw new McpException("cagepets_put: not on a lot away from the household's home");
            return lot;
        }

        static List<MinorPet> CpPets()
        {
            List<MinorPet> l = new List<MinorPet>();
            foreach (MinorPet p in Sims3.Gameplay.Queries.GetObjects<MinorPet>()) if (p != null && !p.HasBeenDestroyed) l.Add(p);
            return l;
        }

        static object CagePetsPut(Args a)
        {
            RequireLive();
            RequireTestWorld("cagepets_put");
            Dictionary<string, object> r = Util.Obj();
            if (a.Has("loose_near"))
            {
                GameObject near = Util.FindObject(a, "loose_near");
                Lot lot = CpLot(near);
                MinorPet loose = MinorPet.Make(MinorPetSpecies.TurtleEasternBox, false, false) as MinorPet;
                if (loose == null) throw new McpException("cagepets_put: EA made no pet");
                loose.SetPosition(lot.GetRandomPosition(false, true, TerrainType.LotTerrain));
                loose.AddToWorld();
                r["pet"] = Util.Id(loose.ObjectId); r["loose"] = true; r["in_lot"] = loose.LotCurrent == lot;
                return r;
            }
            MinorPetTerrarium cage = Util.FindObject(a, "cage") as MinorPetTerrarium;
            if (cage == null) throw new McpException("cagepets_put: not a bird cage or small-pet terrarium");
            CpLot(cage);
            foreach (CpCase o in sCp) if (o.Cage == cage.ObjectId.Value) throw new McpException("cagepets_put: this cage is already under test");
            if (cage.Pet != null) throw new McpException("cagepets_put: the cage is not empty");
            CpCase c = new CpCase();
            c.Cage = cage.ObjectId.Value;
            if (!a.Bool("empty", false))
            {
                // a species with no captured pet yet, so "exactly one in the world" can be counted
                Dictionary<MinorPetSpecies, bool> used = new Dictionary<MinorPetSpecies, bool>();
                foreach (MinorPet p in CpPets()) if (p.Captured) used[p.Species] = true;
                MinorPet pet = null;
                foreach (MinorPetSpecies s in new MinorPetSpecies[] { MinorPetSpecies.BirdParakeet, MinorPetSpecies.BirdCockatoo, MinorPetSpecies.LizardAnole, MinorPetSpecies.RodentRat, MinorPetSpecies.SnakeGarter, MinorPetSpecies.TurtleSpiny })
                {
                    if (used.ContainsKey(s)) continue;
                    pet = MinorPet.Make(s, true, false) as MinorPet;
                    if (pet != null && pet.Data != null && cage.AllowsPetType(pet.Data.MinorPetType)) break;
                    if (pet != null) pet.Destroy();
                    pet = null;
                }
                if (pet == null) throw new McpException("cagepets_put: no free species fits this cage");
                if (!pet.ParentToSlot(cage, cage.PetContainmentSlot)) { pet.Destroy(); throw new McpException("cagepets_put: the pet did not go into the cage"); }
                pet.SetBehaviorSMCStateActive();
                pet.StartBehaviorSMC(false);
                c.Pet = pet.ObjectId.Value; c.Species = pet.Species;
                r["pet"] = Util.Id(pet.ObjectId); r["species"] = pet.Species.ToString();
            }
            sCp.Add(c); sCpPinged = false;
            r["cage"] = Util.Id(c.Cage); r["tracked"] = sCp.Count;
            return r;
        }

        static object CagePetsProof(Args a)
        {
            RequireLive();
            RequireTestWorld("cagepets_proof");
            if (sCpState == null || sCpTick == null) throw new McpException("cagepets_proof: EA field not found");
            string op = a.Str("op", "read");
            if (op != "ping" && op != "read") throw new McpException("cagepets_proof: op ping|read");
            List<MinorPet> pets = CpPets();
            List<CageRow> rows = new List<CageRow>();
            foreach (CpCase c in sCp)
            {
                MinorPetTerrarium cage = GameObject.GetObject(new ObjectGuid(c.Cage)) as MinorPetTerrarium;
                MinorPet pet = c.Pet == 0 ? null : GameObject.GetObject(new ObjectGuid(c.Pet)) as MinorPet;
                string tick = cage is BirdCage ? Convert.ToString(sCpTick.GetValue(cage)) : null;
                if (op == "ping")
                {
                    if (pet != null) sCpState.SetValue(pet, Enum.ToObject(sCpState.FieldType, 1));
                    c.Tick = tick;
                    continue;
                }
                CageRow r = new CageRow();
                r.Cage = Util.Id(c.Cage); r.Pet = c.Pet == 0 ? null : Util.Id(c.Pet);
                r.CageFound = cage != null; r.PetFound = pet != null;
                r.InCage = pet != null && cage != null && pet.Parent == cage;
                foreach (MinorPet p in pets)
                {
                    if (cage != null && p.Parent == cage) r.Inside++;
                    if (c.Pet != 0 && p.Species == c.Species && p.Captured) r.World++;
                }
                if (pet != null) r.State = Convert.ToInt32(sCpState.GetValue(pet));
                if (tick != null) r.Tick = tick != c.Tick ? 1 : 0;
                rows.Add(r);
                if (pet != null) pet.SetBehaviorSMCStateActive();
            }
            if (op == "ping") { sCpPinged = sCp.Count > 0; return "cagepets: pinged " + sCp.Count; }
            string v = CagePetsCore.Verdict(rows, sCpPinged);
            sCpPinged = false;
            return v;
        }
    }
}
