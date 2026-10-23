using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Objects;
using Sims3.Gameplay.StoryProgression;
using Sims3.UI.Hud;
using Sims3.SimIFace;

namespace Ts3Agent
{
    // Story fuzzer commands (docs/171 §3, piece A): life events through the game's own code paths, plus the world census
    // (§4) the engine plans stories from. Every command names the game call it makes; docs/171 §6 lists limits.
    public static partial class Handlers
    {
        static void RegisterStory()
        {
            Dispatcher.Register("make_occult", MakeOccult);
            Dispatcher.Register("start_fire", StartFire);
            Dispatcher.Register("pregnancy_advance", PregnancyAdvance);
            Dispatcher.Register("set_aging", SetAging);
            Dispatcher.Register("world_census", WorldCensus);
        }

        // make_occult {sim, type, death?}: type = an OccultTypes name (Vampire, Werewolf, Fairy, Witch, Genie, Mummy, Mermaid,
        // PlantSim, ImaginaryFriend, Robot, Frankenstein, Unicorn, TimeTraveler) -> OccultManager.AddOccultType(type,
        // addOutfit: true, isReward: false, fromRestore: false), what the game's own DEBUG "Occult... > Add..." cheat
        // (Sim.DEBUG_ModifyOccultTypes) runs; EP check = OccultManager.IsOccultTypeSupportedWithCurrentInstall.
        // Ghost: SimDescription.IsGhost + SetDeathStyle(death) + Urnstone.SimToPlayableGhost(sim, isCASGhost: true), the CAS
        // ghost path (CASLogic + BinCommon). Zombie (EP7): the Zombie buff (Origin.FromFullMoon), as LunarCycleManager's
        // full-moon picks get it (same as the zombies command).
        static object MakeOccult(Args a)
        {
            RequireLive();
            Sim sim = Util.FindSim(a, "sim");
            string type = a.Str("type").Trim();
            Dictionary<string, object> r = Util.Obj();
            r["sim"] = sim.FullName;
            r["type"] = type;
            if (string.Compare(type, "Zombie", true) == 0)
            {
                if (!GameUtils.IsInstalled(ProductVersion.EP7)) throw new McpException("make_occult Zombie needs Supernatural (EP7)");
                r["ok"] = sim.BuffManager.AddElement(BuffNames.Zombie, Origin.FromFullMoon);
                if (!(bool)r["ok"]) throw new McpException("make_occult: the game refused the Zombie buff for " + sim.FullName);
                return r;
            }
            if (string.Compare(type, "Ghost", true) == 0)
            {
                if (sim.SimDescription.IsGhost) throw new McpException(sim.FullName + " is already a ghost");
                SimDescription.DeathType dt = Util.ParseEnum<SimDescription.DeathType>(a.Str("death", "Electrocution"));
                sim.SimDescription.IsGhost = true;
                sim.SimDescription.SetDeathStyle(dt, sim.IsSelectable);
                Urnstone.SimToPlayableGhost(sim, true);
                r["death"] = dt.ToString();
                r["ok"] = sim.SimDescription.IsGhost;
                return r;
            }
            OccultTypes ot = Util.ParseEnum<OccultTypes>(type);
            if (ot == OccultTypes.None || ot == OccultTypes.Ghost) throw new McpException("make_occult: no transform for " + ot);
            if (!OccultManager.IsOccultTypeSupportedWithCurrentInstall(ot))
                throw new McpException("make_occult " + ot + ": the expansion for it is not installed");
            OccultManager om = sim.SimDescription.OccultManager;
            if (om.HasOccultType(ot)) throw new McpException(sim.FullName + " is already " + ot);
            if (!om.AddOccultType(ot, true, false, false))
                throw new McpException("make_occult: the game refused " + ot + " for " + sim.FullName + " (OccultBaseClass.CanAdd: age, species or a clashing occult)");
            r["ok"] = om.HasOccultType(ot);
            r["occults"] = om.CurrentOccultTypes.ToString();
            return r;
        }

        // start_fire {object | sim | x,z}: FireManager.AddFire(pos, allowOffHomeLot: true) -> Fire.CreateFire(lotId,
        // LotLocation): the same spawner stoves, fireplaces and candles use (BurstIntoFlame, spread, "Talk About Fire").
        // Firefighters come only through the lot's smoke detectors (FireManager.CheckForSmokeDetector) or a phone call.
        // The game refuses without an active Sim that has a home lot, off any lot (world lot id 0), and on tiles that
        // cannot burn (Fire.SpreadChanceForTile 0: water, pools).
        static object StartFire(Args a)
        {
            RequireLive();
            Vector3 pos;
            if (a.Has("object")) pos = Util.FindObject(a, "object").PositionOnFloor;
            else if (a.Has("sim")) pos = Util.FindSim(a, "sim").PositionOnFloor;
            else if (a.Has("x"))
            {
                float x = (float)a.Double("x"), z = (float)a.Double("z");
                pos = new Vector3(x, World.GetTerrainHeight(x, z), z);
            }
            else throw new McpException("start_fire needs object, sim or x,z");
            Fire fire = Sims3.Gameplay.Controllers.FireManager.AddFire(pos, true);
            if (fire == null) throw new McpException("start_fire: the game made no fire there (no active Sim with a home lot, not on a lot, or the tile cannot burn)");
            Lot lot = fire.LotCurrent;
            Dictionary<string, object> r = Util.Obj();
            r["fire"] = Util.Id(fire.ObjectId);
            r["lot"] = lot != null ? Util.LotName(lot) : null;
            r["lot_id"] = lot != null ? Util.Id(lot.LotId) : null;
            r["smoke_detectors"] = lot != null ? Sims3.Gameplay.Queries.GetObjects<Sims3.Gameplay.Controllers.SmokeDetector>(lot).Length : 0;
            r["x"] = Util.Round(pos.x); r["z"] = Util.Round(pos.z);
            return r;
        }

        // pregnancy_advance {sim, partner?, to: pregnant|labor|birth}: Pregnancy.Start(female, maleDescription) (the game's
        // try-for-baby result; partner defaults to sim's partner), then Pregnancy.HourlyCallback() once per pregnancy hour
        // up to the stage, as the game's own DEBUG "Pregnancy... > Have Baby" cheat steps it: labor = hour
        // kHourToStartContractions (water breaks, contractions), birth = kHoursOfPregnancy (HaveTheBaby). An already
        // pregnant sim is only advanced. Does nothing on vacation or in the University world (the callback returns there).
        static object PregnancyAdvance(Args a)
        {
            RequireLive();
            Sim sim = Util.FindSim(a, "sim");
            string to = a.Str("to", "pregnant").ToLowerInvariant();
            Pregnancy p = sim.SimDescription.Pregnancy;
            Dictionary<string, object> r = Util.Obj();
            if (p == null)
            {
                SimDescription partner = a.Has("partner") ? Util.FindSimDescription(a, "partner") : sim.SimDescription.Partner;
                if (partner == null) throw new McpException(sim.FullName + " has no partner: pass partner");
                Sim mom = sim.SimDescription.IsFemale ? sim : partner.CreatedSim;
                SimDescription dad = sim.SimDescription.IsFemale ? partner : sim.SimDescription;
                if (mom == null || !mom.SimDescription.IsFemale) throw new McpException("pregnancy_advance needs a female in the world (" + sim.FullName + " + " + partner.FullName + ")");
                if (!Pregnancy.Start(mom, dad))
                    throw new McpException("pregnancy_advance: the game refused (" + mom.FullName + ": no home lot, household full, aging up, plant sim gets a forbidden fruit, or already pregnant)");
                sim = mom;
                p = mom.SimDescription.Pregnancy;
                r["started_with"] = dad.FullName;
                if (p == null) { r["mom"] = mom.FullName; r["note"] = "plant sim: forbidden fruit in inventory"; return r; }
            }
            int goal = to == "birth" ? Pregnancy.kHoursOfPregnancy
                : to == "labor" ? (int)typeof(Pregnancy).GetField("kHourToStartContractions", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null)
                : to == "pregnant" ? 0 : -1;
            if (goal < 0) throw new McpException("to must be pregnant, labor or birth");
            int steps = 0;
            while (sim.SimDescription.Pregnancy == p && Pregnancy.kHoursOfPregnancy - p.HoursUntilBirth < goal && steps < 200)
            {
                int before = p.HoursUntilBirth;
                p.HourlyCallback();
                steps++;
                if (p.HoursUntilBirth == before) break;  // vacation / University / tourist leaving: the hour does not move
            }
            r["mom"] = sim.FullName;
            r["hour"] = Pregnancy.kHoursOfPregnancy - p.HoursUntilBirth;
            r["hours_until_birth"] = p.HoursUntilBirth;
            r["steps"] = steps;
            r["reached"] = Pregnancy.kHoursOfPregnancy - p.HoursUntilBirth >= goal;
            return r;
        }

        // set_aging {enabled?, lifespan?: short|medium|normal|long|epic, speed?: sim days per aging year, story?: bool}:
        // the Options dialog's own setters (OptionsModel): AgingManager.Singleton.Enabled, SetSimDaysPerAgingYear(level 0-4)
        // or SimDaysPerAgingYear = speed, StoryProgressionService.SetMode(Enabled|Disabled). Runtime only: the ini/option
        // files are not written, so the next game start uses the player's own settings.
        static object SetAging(Args a)
        {
            RequireLive();
            AgingManager am = AgingManager.Singleton;
            if (am == null) throw new McpException("no AgingManager in this world");
            if (a.Has("enabled")) am.Enabled = a.Bool("enabled", true);
            if (a.Has("lifespan"))
            {
                int level = Array.IndexOf(new string[] { "short", "medium", "normal", "long", "epic" }, a.Str("lifespan").ToLowerInvariant());
                if (level < 0) throw new McpException("lifespan must be short, medium, normal, long or epic");
                am.SetSimDaysPerAgingYear(level);
            }
            if (a.Has("speed")) am.SimDaysPerAgingYear = Math.Max(1f, (float)a.Double("speed"));
            if (a.Has("story"))
                StoryProgressionService.SetMode(a.Bool("story", true) ? StoryProgressionService.Mode.Enabled : StoryProgressionService.Mode.Disabled);
            Dictionary<string, object> r = Util.Obj();
            r["aging"] = am.Enabled;
            r["sim_days_per_year"] = am.SimDaysPerAgingYear;
            if (a.Has("story")) r["story"] = a.Bool("story", true);
            return r;
        }

        // world_census {samples?: 20}: what the world offers stories (docs/171 §4). Reads only: LotManager.AllLots
        // (CommercialLotSubType per community lot, IsDivingLot, kEP10_Port = houseboat docks), Queries.GetObjects
        // <RabbitHole> by class, every GameObject matched to the §4 object kinds by class or interface name (KindTypes),
        // SimDescription.GetSimDescriptionsInWorld by age / species / occult / household, GameUtils world and EPs,
        // season and moon from test_env {mode: read}. Objects keep up to `samples` ids per kind with their lot.
        static readonly string[][] KindTypes = {
            new string[] { "stove", "IStove" }, new string[] { "pool", "Pool" }, new string[] { "pool_ladder", "PoolLadder" },
            new string[] { "book", "Book" }, new string[] { "skill_book", "BookSkill" }, new string[] { "bookshelf", "Bookshelf" },
            new string[] { "instrument", "MusicalInstrument", "Violin" }, new string[] { "easel", "Easel" },
            new string[] { "chess", "IChessTable" }, new string[] { "gym", "IGymObject" }, new string[] { "telescope", "ITelescope" },
            new string[] { "garden_plot", "Plant" }, new string[] { "crystal_ball", "CrystalBall" },
            new string[] { "register", "IShoppingRegister" }, new string[] { "stall", "BaseFoodStand", "FVShoppingRegister", "LemonadeStand" },
            new string[] { "houseboat", "Houseboat" }, new string[] { "smoke_detector", "SmokeDetector" },
            new string[] { "fishing_spot", "FishingSpot" },
            // everyday home objects (docs/171 §11: without them a need like "fridge" is never seen and every run buys one);
            // type names read from the script DLL metadata
            new string[] { "fridge", "IFridge" }, new string[] { "bed", "IBed" }, new string[] { "crib", "ICrib" },
            new string[] { "shower", "IShower" }, new string[] { "toilet", "IToilet" }, new string[] { "sink", "Sink" },
            new string[] { "tv", "ITelevision" }, new string[] { "computer", "IComputer" }, new string[] { "mailbox", "IMailbox" },
            new string[] { "trash_can", "Trashcan" }, new string[] { "table", "ITableDining" }, new string[] { "bar", "Bar", "IBarProfessional" },
            new string[] { "dance_floor", "DanceFloor" }, new string[] { "cake", "ICake" }, new string[] { "phone", "Phone" },
            new string[] { "homework", "Homework" },
        };

        static object WorldCensus(Args a)
        {
            RequireLive();
            int samples = (int)a.Long("samples", 20);
            Dictionary<string, object> r = Util.Obj();
            r["world"] = GameUtils.GetCurrentWorld().ToString();
            r["world_file"] = GameStates.GetCurrentWorldName(false);
            List<object> eps = new List<object>();
            foreach (ProductVersion pv in Enum.GetValues(typeof(ProductVersion)))
            {
                string n = pv.ToString();
                if ((n.StartsWith("EP") || n.StartsWith("SP")) && GameUtils.IsInstalled(pv)) eps.Add(n);
            }
            r["eps"] = eps;
            Dictionary<string, object> env = TestEnv(new Args(new Dictionary<string, object> { { "mode", "read" } })) as Dictionary<string, object>;
            foreach (string k in new string[] { "season", "weather", "moon_phase", "days_to_full_moon", "hour" })
                if (env != null && env.ContainsKey(k)) r[k] = env[k];

            // lots: community venues by subtype, residential occupied / vacant; ports and dive lots also as kinds
            Dictionary<string, object> venues = Util.Obj();
            int resOccupied = 0, resVacant = 0;
            List<object> communityLots = new List<object>();
            foreach (Lot lot in LotManager.AllLots)
            {
                if (lot == null || lot.IsWorldLot) continue;
                if (lot.IsResidentialLot)
                {
                    if (lot.Household != null) resOccupied++; else resVacant++;
                    continue;
                }
                string sub = lot.CommercialLotSubType.ToString();
                venues[sub] = (venues.ContainsKey(sub) ? (int)venues[sub] : 0) + 1;
                Dictionary<string, object> o = Util.Obj();
                o["id"] = Util.Id(lot.LotId); o["name"] = Util.LotName(lot); o["venue"] = sub;
                o["diving"] = lot.IsDivingLot;
                o["pos"] = Pos(lot.GetCenterPosition());  // camera jumps between stories (docs/171 §7)
                communityLots.Add(o);
            }
            r["venues"] = venues;
            r["community_lots"] = communityLots;
            r["residential_occupied"] = resOccupied;
            r["residential_vacant"] = resVacant;

            Dictionary<string, object> rabbitHoles = Util.Obj();
            List<object> rhList = new List<object>();
            foreach (RabbitHole rh in Sims3.Gameplay.Queries.GetObjects<RabbitHole>())
            {
                string t = rh.GetType().Name;
                rabbitHoles[t] = (rabbitHoles.ContainsKey(t) ? (int)rabbitHoles[t] : 0) + 1;
                Dictionary<string, object> o = Util.Obj();
                o["id"] = Util.Id(rh.ObjectId); o["type"] = t; o["lot"] = rh.LotCurrent != null ? Util.LotName(rh.LotCurrent) : null;
                rhList.Add(o);
            }
            r["rabbit_holes"] = rabbitHoles;
            r["rabbit_hole_list"] = rhList;

            // objects by kind: one pass, kinds per class cached (base classes and interfaces by short name)
            Dictionary<Type, List<string>> kindsOf = new Dictionary<Type, List<string>>();
            Dictionary<string, int> counts = new Dictionary<string, int>();
            Dictionary<string, List<object>> sample = new Dictionary<string, List<object>>();
            int scanned = 0;
            foreach (GameObject go in Sims3.Gameplay.Queries.GetObjects<GameObject>())
            {
                if (go == null || go is Sim) continue;
                scanned++;
                List<string> kinds;
                Type t = go.GetType();
                if (!kindsOf.TryGetValue(t, out kinds)) { kinds = KindsOf(t); kindsOf[t] = kinds; }
                foreach (string k in kinds)
                {
                    counts[k] = (counts.ContainsKey(k) ? counts[k] : 0) + 1;
                    if (!sample.ContainsKey(k)) sample[k] = new List<object>();
                    if (sample[k].Count >= samples) continue;
                    Dictionary<string, object> o = Util.Obj();
                    o["id"] = Util.Id(go.ObjectId); o["type"] = t.Name;
                    Lot lot = go.LotCurrent;
                    o["lot"] = lot != null && !lot.IsWorldLot ? Util.Id(lot.LotId) : null;
                    o["inventory"] = !go.InWorld;
                    sample[k].Add(o);
                }
            }
            Dictionary<string, object> objects = Util.Obj();
            foreach (string[] kt in KindTypes)
            {
                Dictionary<string, object> o = Util.Obj();
                o["count"] = counts.ContainsKey(kt[0]) ? counts[kt[0]] : 0;
                o["samples"] = sample.ContainsKey(kt[0]) ? sample[kt[0]] : new List<object>();
                objects[kt[0]] = o;
            }
            r["objects"] = objects;
            r["objects_scanned"] = scanned;

            // Sims: counts by age, species, occult; households; a compact list the engine picks actors from
            Dictionary<string, object> byAge = Util.Obj(), bySpecies = Util.Obj(), byOccult = Util.Obj();
            List<object> sims = new List<object>();
            Dictionary<ulong, int> hhSize = new Dictionary<ulong, int>();
            foreach (SimDescription sd in SimDescription.GetSimDescriptionsInWorld())
            {
                if (sd == null) continue;
                Bump(byAge, sd.Age.ToString());
                Bump(bySpecies, sd.Species.ToString());
                List<string> occ = new List<string>();
                if (sd.OccultManager != null)
                    foreach (OccultTypes ot in Enum.GetValues(typeof(OccultTypes)))
                        if (ot != OccultTypes.None && (sd.OccultManager.CurrentOccultTypes & ot) == ot) occ.Add(ot.ToString());
                if (sd.IsGhost && !occ.Contains("Ghost")) occ.Add("Ghost");
                if (sd.IsZombie) occ.Add("Zombie");
                if (occ.Count == 0) Bump(byOccult, "None");
                foreach (string o in occ) Bump(byOccult, o);
                if (sd.Household != null) hhSize[sd.Household.HouseholdId] = (hhSize.ContainsKey(sd.Household.HouseholdId) ? hhSize[sd.Household.HouseholdId] : 0) + 1;
                if (sims.Count < 800)
                {
                    Dictionary<string, object> s = Util.Obj();
                    s["id"] = Util.Id(sd.SimDescriptionId); s["name"] = sd.FullName; s["age"] = sd.Age.ToString();
                    s["species"] = sd.Species.ToString(); s["female"] = sd.IsFemale;
                    s["occult"] = string.Join(",", occ.ToArray());
                    s["household"] = sd.Household != null ? Util.Id(sd.Household.HouseholdId) : null;
                    s["instantiated"] = sd.CreatedSim != null;
                    s["active_household"] = sd.Household != null && sd.Household == Household.ActiveHousehold;
                    sims.Add(s);
                }
            }
            r["sims_by_age"] = byAge;
            r["sims_by_species"] = bySpecies;
            r["sims_by_occult"] = byOccult;
            r["sims"] = sims;
            List<object> households = new List<object>();
            foreach (Household hh in Household.sHouseholdList)
            {
                if (hh == null) continue;
                Dictionary<string, object> o = Util.Obj();
                o["id"] = Util.Id(hh.HouseholdId); o["name"] = hh.Name;
                o["members"] = hhSize.ContainsKey(hh.HouseholdId) ? hhSize[hh.HouseholdId] : 0;
                o["lot"] = hh.LotHome != null ? Util.Id(hh.LotHome.LotId) : null;
                o["active"] = hh == Household.ActiveHousehold;
                households.Add(o);
            }
            r["households"] = households;
            return r;
        }

        static void Bump(Dictionary<string, object> d, string k) { d[k] = (d.ContainsKey(k) ? (int)d[k] : 0) + 1; }

        static List<string> KindsOf(Type t)
        {
            List<string> names = new List<string>();
            for (Type b = t; b != null; b = b.BaseType) names.Add(b.Name);
            foreach (Type i in t.GetInterfaces()) names.Add(i.Name);
            List<string> kinds = new List<string>();
            foreach (string[] kt in KindTypes)
                for (int j = 1; j < kt.Length; j++)
                    if (names.Contains(kt[j])) { kinds.Add(kt[0]); break; }
            return kinds;
        }
    }
}
