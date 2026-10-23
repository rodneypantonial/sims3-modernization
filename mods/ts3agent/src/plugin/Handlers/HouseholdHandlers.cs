using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.DreamsAndPromises;
using Sims3.Gameplay.Socializing;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;
using Sims3.UI.CAS;
using Sims3.UI.Controller;

namespace Ts3Agent
{
    // Story households (docs/181): a household made the way a player makes one in Create A Sim and moves in through Edit Town,
    // with the game's own calls. Live mode only (our stand-in for Edit Town, which pauses the clock; the whole build is one
    // agent call on the sim thread). The generator (tools/harness/story-households.ts) picks valid CAS traits, the lifetime wish
    // and favourites; this handler checks them again with the game's own rules before anything is made.
    public static partial class Handlers
    {
        static void RegisterHouseholds()
        {
            Dispatcher.Register("make_household", MakeHousehold);
        }

        // make_household {name, sims: [{key, first, last, age, gender, traits: [TraitNames], wish?: primitive id (YA+),
        //   food?, music?, color?, zodiac?, voice?: A|B|C}], relations?: [{a, b, type: spouse|partner|parent|sibling|roommate}],
        //   lot?: lot id (else the most expensive vacant residential lot the funds buy that CanSupportPopulation), dry?: true}
        // CAS steps: SimUtils.SimCreationSpec.Instantiate (Genetics.MakeDescendant for a child of a man and a woman), the CAS
        // trait slots (TraitManager.RemoveAllElements + AddElement, age / visible / conflict / count checked like CAS), the CAS
        // favourites, zodiac and voice setters, SimDescription.LifetimeWish (DreamsAndPromisesManager.GetMajorDream must know it),
        // Genealogy.AddChild / AddSibling / Marry and the CAS relationship step (the CASLogic.LTRForceChangeState sequence), CAS
        // starting funds (CASLogic.GetHouseholdStartingFunds); move-in: BinCommon.PayForLot (furnished) + BinCommon.CreateAndMoveIn.
        // Caps (R-HH-1): 2..8 humans, no pets (pets come by adoption in play), no Baby (CAS makes Toddler and older).
        static object MakeHousehold(Args a)
        {
            RequireLive();
            // Edit Town's own refusal (move, reaper, social worker, age-up, fire, burglar: R-MODE-5)
            Household cur = Household.ActiveHousehold;
            string why = null;
            if (cur != null && cur.LotHome != null && !InWorldSubState.IsEditTownValid(cur.LotHome, ref why))
                throw new McpException("not available: Edit Town refused (" + (why ?? "busy") + ")");
            List<object> sims = a.List("sims");
            if (sims == null || sims.Count < 2 || sims.Count > 8) throw new McpException("sims: 2..8 humans (R-HH-1; pets join by adoption in play)");
            bool dry = a.Bool("dry", false);
            int adults = 0;
            List<Dictionary<string, object>> specs = new List<Dictionary<string, object>>();
            foreach (object o in sims)
            {
                Dictionary<string, object> s = o as Dictionary<string, object>;
                if (s == null) throw new McpException("sims: objects expected");
                CASAgeGenderFlags age = ParseFlag(Get(s, "age"));
                if (age == CASAgeGenderFlags.Baby) throw new McpException(Get(s, "first") + ": CAS makes Toddler and older; a Baby comes by birth or adoption");
                if ((age & (CASAgeGenderFlags.YoungAdult | CASAgeGenderFlags.Adult | CASAgeGenderFlags.Elder)) != 0) adults++;
                specs.Add(s);
            }
            if (adults == 0) throw new McpException("a CAS household needs a Young Adult or older");

            // the traits and the wish are checked against the game's tables before any Sim exists
            List<string> problems = new List<string>();
            foreach (Dictionary<string, object> s in specs)
            {
                CASAgeGenderFlags age = ParseFlag(Get(s, "age"));
                CASAGSAvailabilityFlags ags = CASUtils.CASAGSAvailabilityFlagsFromCASAgeGenderFlags(age | CASAgeGenderFlags.Human);
                List<TraitNames> names = TraitList(s);
                int slots = SlotsFor(age);
                if (names.Count > slots) problems.Add(Get(s, "first") + ": " + names.Count + " traits, " + age + " has " + slots);
                for (int i = 0; i < names.Count; i++)
                {
                    Trait t = TraitManager.GetTraitFromDictionary(names[i]);
                    if (t == null || !t.IsVisible) { problems.Add(Get(s, "first") + ": " + names[i] + " is not a CAS trait here"); continue; }
                    if (!t.TraitValidForAgeSpecies(ags)) problems.Add(Get(s, "first") + ": " + names[i] + " not for " + age);
                    for (int j = 0; j < i; j++) if (TraitManager.DoTraitsConflict(names[j], names[i])) problems.Add(Get(s, "first") + ": " + names[j] + " conflicts with " + names[i]);
                }
                if (s.ContainsKey("wish") && s["wish"] != null)
                {
                    if ((age & (CASAgeGenderFlags.YoungAdult | CASAgeGenderFlags.Adult | CASAgeGenderFlags.Elder)) == 0) problems.Add(Get(s, "first") + ": lifetime wish only for YA+");
                    else if (DreamsAndPromisesManager.GetMajorDream(Convert.ToUInt32(s["wish"])) == null) problems.Add(Get(s, "first") + ": lifetime wish " + s["wish"] + " unknown (expansion?)");
                }
            }
            if (problems.Count > 0) throw new McpException(string.Join("; ", problems.ToArray()));

            Household h = Household.Create();
            Dictionary<string, SimDescription> byKey = new Dictionary<string, SimDescription>();
            Dictionary<string, object> r = Util.Obj();
            try
            {
                h.SetName(a.Str("name", "Story"));
                List<object> rel = a.List("relations") ?? new List<object>();
                foreach (Dictionary<string, object> s in specs)
                {
                    CASAgeGenderFlags age = ParseFlag(Get(s, "age"));
                    SimUtils.SimCreationSpec spec = new SimUtils.SimCreationSpec();
                    spec.Age = age;
                    spec.Gender = ParseFlag(Get(s, "gender"));
                    spec.GivenName = Get(s, "first");
                    spec.FamilyName = Get(s, "last");
                    spec.Normalize();
                    // a child of a man and a woman already made gets the game's genetics; everyone else a random CAS Sim
                    SimDescription dad = null, mom = null;
                    foreach (object o in rel)
                    {
                        Dictionary<string, object> x = o as Dictionary<string, object>;
                        SimDescription p;
                        if (x == null || Get(x, "type") != "parent" || Get(x, "b") != Get(s, "key") || !byKey.TryGetValue(Get(x, "a"), out p)) continue;
                        if (p.IsMale && dad == null) dad = p; else if (p.IsFemale && mom == null) mom = p;
                    }
                    SimDescription sd = dad != null && mom != null ? spec.Instantiate(dad, mom, false) : spec.Instantiate();
                    sd.FirstName = spec.GivenName;
                    sd.LastName = spec.FamilyName;
                    sd.TraitManager.RemoveAllElements();
                    foreach (TraitNames n in TraitList(s)) if (!sd.TraitManager.AddElement(n)) throw new McpException(sd.FullName + ": the game refused " + n);
                    if (s.ContainsKey("wish") && s["wish"] != null) sd.LifetimeWish = Convert.ToUInt32(s["wish"]);
                    if (Has(s, "food")) sd.FavoriteFood = (FavoriteFoodType)Enum.Parse(typeof(FavoriteFoodType), Get(s, "food"), true);
                    if (Has(s, "music")) sd.FavoriteMusic = (FavoriteMusicType)Enum.Parse(typeof(FavoriteMusicType), Get(s, "music"), true);
                    if (Has(s, "color"))
                        for (int i = 0; i < CASCharacter.GetNumberOfFavoriteColors(); i++)
                            if (string.Equals(CASCharacter.GetFavoriteColorNameByIndex(i), Get(s, "color"), StringComparison.OrdinalIgnoreCase)) sd.FavoriteColor = CASCharacter.GetFavoriteColorByIndex(i);
                    if (Has(s, "zodiac")) sd.Zodiac = (Zodiac)Enum.Parse(typeof(Zodiac), Get(s, "zodiac"), true);
                    if (Has(s, "voice")) sd.VoiceVariation = (VoiceVariationType)Enum.Parse(typeof(VoiceVariationType), Get(s, "voice"), true);
                    h.Add(sd);
                    byKey[Get(s, "key")] = sd;
                }
                foreach (object o in rel)
                {
                    Dictionary<string, object> x = o as Dictionary<string, object>;
                    SimDescription p, q;
                    if (x == null || !byKey.TryGetValue(Get(x, "a"), out p) || !byKey.TryGetValue(Get(x, "b"), out q)) throw new McpException("relation: unknown Sim key");
                    string type = Get(x, "type");
                    if (type == "parent") { p.Genealogy.AddChild(q.Genealogy); CasRelationship(p, q, LongTermRelationshipTypes.GoodFriend); }
                    else if (type == "sibling") { if (!Genealogy.IsSibling(p.Genealogy, q.Genealogy)) p.Genealogy.AddSibling(q.Genealogy); CasRelationship(p, q, LongTermRelationshipTypes.Friend); }
                    else if (type == "spouse") { p.Genealogy.Marry(q.Genealogy); CasRelationship(p, q, LongTermRelationshipTypes.Spouse); }
                    else if (type == "partner") CasRelationship(p, q, LongTermRelationshipTypes.Partner);
                    else if (type == "roommate") CasRelationship(p, q, LongTermRelationshipTypes.Friend);
                    else throw new McpException("relation type " + type + ": spouse|partner|parent|sibling|roommate");
                }
                List<ISimDescription> members = new List<ISimDescription>();
                foreach (SimDescription sd in byKey.Values) members.Add(sd);
                int funds = CASLogic.GetHouseholdStartingFunds(members);
                h.SetFamilyFunds(funds);
                Lot lot = a.Has("lot") ? LotManager.GetLot(a.ULong("lot")) : PickMoveInLot(members.Count, funds);
                if (lot == null) throw new McpException("no vacant residential lot with " + members.Count + " beds and a fridge for " + funds + " simoleons (furnished)");
                if (lot.Household != null || !lot.IsResidentialLot) throw new McpException("lot " + lot.Name + " is not a vacant residential lot");
                if (!lot.CanSupportPopulation(members.Count)) throw new McpException("lot " + lot.Name + " has no fridge or fewer than " + members.Count + " beds (R-HH-2)");
                r["lot"] = lot.Name;
                r["lot_id"] = lot.LotId.ToString();
                r["lot_cost"] = lot.Cost;
                r["starting_funds"] = funds;
                if (dry) { r["dry"] = true; Discard(h, byKey); return r; }
                // BinCommon is internal to the game assembly: its two static methods by reflection
                Type bin = typeof(Household).Assembly.GetType("Sims3.Gameplay.BinCommon");
                MethodInfo pay = bin == null ? null : bin.GetMethod("PayForLot", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                MethodInfo move = bin == null ? null : bin.GetMethod("CreateAndMoveIn", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (pay == null || move == null) throw new McpException("BinCommon.PayForLot / CreateAndMoveIn not found");
                if (!(bool)pay.Invoke(null, new object[] { h, lot, true })) throw new McpException("funds " + funds + " do not buy " + lot.Name + " (" + lot.Cost + ")");
                move.Invoke(null, new object[] { h, lot });
            }
            catch (Exception)
            {
                if (h.LotHome == null) Discard(h, byKey);
                throw;
            }
            List<object> made = new List<object>();
            foreach (KeyValuePair<string, SimDescription> kv in byKey)
            {
                Dictionary<string, object> d = Util.Obj();
                d["key"] = kv.Key;
                d["id"] = Util.Id(kv.Value.SimDescriptionId);
                d["name"] = kv.Value.FullName;
                List<object> traits = new List<object>();
                foreach (Trait t in kv.Value.TraitManager.List) if (t.IsVisible) traits.Add(t.Guid.ToString());
                d["traits"] = traits;
                d["wish"] = kv.Value.LifetimeWish;
                made.Add(d);
            }
            r["household"] = h.Name;
            r["household_id"] = Util.Id(h.HouseholdId);
            r["funds_after"] = h.FamilyFunds;
            r["sims"] = made;
            return r;
        }

        // nothing moved in: the descriptions and the household go again (the game's own dispose path)
        static void Discard(Household h, Dictionary<string, SimDescription> byKey)
        {
            foreach (SimDescription sd in byKey.Values) { if (sd.Household == h) h.Remove(sd); sd.Dispose(); }
            h.Dispose();
        }

        // the lot a player would pick with this budget: vacant, residential (not an apartment or dorm), a fridge and a bed per Sim
        // (Lot.CanSupportPopulation, the game's own move-in test), furnished cost within the funds; the most expensive such lot
        static Lot PickMoveInLot(int n, int funds)
        {
            Lot best = null;
            foreach (object o in LotManager.AllLots)
            {
                Lot l = o as Lot;
                if (l == null || l.IsWorldLot || !l.IsResidentialLot || l.IsApartmentLot || l.IsDormitoryLot || l.Household != null) continue;
                if (l.Cost > funds || !l.CanSupportPopulation(n)) continue;
                if (best == null || l.Cost > best.Cost) best = l;
            }
            return best;
        }

        // CASLogic.LTRForceChangeState's sequence: partner, first-kiss bit for romance, forced state, liking in the CAS default range
        static void CasRelationship(SimDescription a, SimDescription b, LongTermRelationshipTypes type)
        {
            Relationship rel = Relationship.Get(a, b, true);
            if (rel == null || rel.LTR.CurrentLTR == type) return;
            LTRData d = LTRData.Get(type);
            if (d.SetsPartner) a.SetPartner(b);
            if (d.IsRomantic) rel.LTR.AddInteractionBit(LongTermRelationship.InteractionBits.Kissed);
            rel.LTR.ForceChangeState(type);
            rel.LTR.SetLiking(RandomUtil.GetFloat(d.MinDefaultLikingFromCAS, d.MaxDefaultLikingFromCAS));
        }

        // CAS trait slots by age (TraitManager.NumTraitsForAge tunables): Toddler 2, Child 3, Teen 4, YA+ 5
        static int SlotsFor(CASAgeGenderFlags age)
        {
            if ((age & (CASAgeGenderFlags.YoungAdult | CASAgeGenderFlags.Adult | CASAgeGenderFlags.Elder)) != 0) return TraitManager.kTraitsForYoungAdultAndOlder;
            if (age == CASAgeGenderFlags.Teen) return TraitManager.kTraitsForTeens;
            if (age == CASAgeGenderFlags.Child) return TraitManager.kTraitsForChildren;
            return TraitManager.kTraitsForBabiesAndToddlers;
        }

        static List<TraitNames> TraitList(Dictionary<string, object> s)
        {
            List<TraitNames> l = new List<TraitNames>();
            List<object> raw = s.ContainsKey("traits") ? s["traits"] as List<object> : null;
            if (raw != null) foreach (object o in raw) l.Add(Util.ParseEnum<TraitNames>(Convert.ToString(o)));
            return l;
        }

        static CASAgeGenderFlags ParseFlag(string v) { return (CASAgeGenderFlags)Enum.Parse(typeof(CASAgeGenderFlags), v, true); }
        static bool Has(Dictionary<string, object> d, string k) { return d.ContainsKey(k) && d[k] != null && Convert.ToString(d[k]) != ""; }
        static string Get(Dictionary<string, object> d, string k) { return Has(d, k) ? Convert.ToString(d[k]) : null; }
    }
}
