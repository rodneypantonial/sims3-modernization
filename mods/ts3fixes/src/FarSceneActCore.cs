using System;

namespace Ts3Fixes
{
    // Game-independent rules of farsceneact (F7 base activity table) and farscenepacks (F8 pack scenes) of the far-Sim liveness design
    // (2026-12-18); game side FarSceneAct.cs. No game types: offline selftest tools/selftest/farsceneact.
    // A farscene (F2) Sim is placed beside the object of one table row on the viewed lot; each row names EA's object class, the EA
    // interaction definition to push at autonomy priority, the ages, the hours and its own fade test. EA names come from the static
    // reads of EA code on the laptops (PR #3 Read 5, part 2 and round 3), in our words; types are found by name at run time, so a
    // wrong name leaves the row unresolved and the scene falls back to F2 (EA chooses). [guess] marks a namespace or nesting the read
    // did not name: the resolver also tries the class as a top-level class of the same namespace.
    public sealed class FarSceneActCore
    {
        // ages, one bit each
        public const int AC = 1, AT = 2, AY = 4, AA = 8, AE = 16, ATeenUp = AT | AY | AA | AE, AChildUp = AC | ATeenUp, AYoungUp = AY | AA | AE;
        // target: an object of the row on the lot; a terrain hit (sea, sand, snow) or a Sim target is not built (the row counts stub)
        public const int TObject = 0, TTerrain = 1, TSim = 2;
        // fade test: the current interaction or the posture (its type, a base type or an interface, by simple name, '|' list), or a
        // bool method of the row object (no argument, or the Sim)
        public const int FIa = 0, FPosture = 1, FObj = 2, FObjSim = 3;
        // packs by EA's EP number (GameUtils.IsInstalled); 0 = base game
        public const int PBase = 0, PLateNight = 3, PGen = 4, PPets = 5, PShow = 6, PSeasons = 8, PUni = 9, PIsland = 10;
        public const int WWorld = 1, WNeedHh = 2;   // flags: the push writes to the world (objects, money, inventory); needs a household
        public const int kFailsOff = 3;             // design F7: a row that fails 3 times in a session is off for the session

        public sealed class Row
        {
            public readonly string Name, Obj, Def, Fade;
            public readonly int Pack, Ages, From, To, Target, FadeBy, Flags;
            public readonly bool Auto;
            public Row(string name, int pack, string obj, string def, bool auto, int ages, int from, int to, int target, int fadeBy, string fade, int flags)
            {
                Name = name; Pack = pack; Obj = obj; Def = def; Auto = auto; Ages = ages; From = from; To = to; Target = target; FadeBy = fadeBy; Fade = fade; Flags = flags;
            }
        }

        const string kO = "Sims3.Gameplay.Objects.", kEnv = "Sims3.Gameplay.Objects.Environment.", kHob = "Sims3.Gameplay.Objects.HobbiesSkills.";
        // Ages: the design's "Who" column where it is narrower than EA's tuning (Read 5 part 2 §3 lists the wider EA ages); farscene
        // itself casts young adults and adults only, so child rows wait for farscenegroup (F5). Hours: from == to = any hour.
        public static readonly Row[] kRows = {
            // F7 base rows (PR #3 Read 5 base rows)
            new Row("fishing", PBase, kO + "Fishing.FishingSpot", kO + "Fishing.FishAutonomously" /* [guess] namespace */, true, ATeenUp, 0, 0, TObject, FIa, "FishHere", 0),
            new Row("pool", PBase, "Sims3.Gameplay.Pools.Pool", "Sims3.Gameplay.Pools.GetInPool", true, AChildUp, 0, 0, TObject, FPosture, "SwimmingInPool", 0),
            new Row("ocean", PBase, "", "Sims3.Gameplay.Pools.SwimHere", true, AChildUp, 0, 0, TTerrain, FPosture, "SwimmingInPool", 0),
            new Row("grill", PBase, kO + "Appliances.Grill", kO + "Appliances.Grill_Have" /* [guess] namespace */, true, AYoungUp, 0, 0, TObject, FObj, "IsCookingSomething", WWorld),
            new Row("picnic", PBase, "PicnicTablePublic|PicnicBlanketPublic" /* [guess] bare names */, kO + "CookingObjects.PicnicBasket+PicnicAutonomously", true, AYoungUp, 0, 0, TObject, FIa, "GrabPlate|GrabPlate_PicnicTable|Eat" /* [guess] */, WWorld | WNeedHh),
            new Row("chess", PBase, kHob + "ChessTable", kHob + "ChessTable+PracticeChess", true, ATeenUp, 0, 0, TObject, FIa, "PracticeChess", 0),
            new Row("reading", PBase, kO + "Bookshelf", kO + "Bookshelf_ReadSomething", true, AChildUp, 0, 0, TObject, FIa, "ReadBook", 0),
            new Row("workout", PBase, "Sims3.Gameplay.Abstracts.AthleticGameObject", "Sims3.Gameplay.Abstracts.AthleticGameObject+WorkOut", true, ATeenUp, 0, 0, TObject, FIa, "WorkOut", 0),
            new Row("swing", PBase, kEnv + "SwingSet", kEnv + "SwingSet+Swing", true, AC, 0, 0, TObject, FPosture, "SwingingPosture", 0),
            // F8 pack rows (PR #3 Read 5 part 2 and round 3). Late Night at night: 20 to 3 h
            new Row("ln-dancefloor", PLateNight, kO + "Decorations.DanceFloor", kO + "Decorations.DanceFloor+Dance", false /* tuning refuses autonomous */, AYoungUp, 20, 3, TObject, FIa, "DanceSolo", 0),
            new Row("ln-stereo", PLateNight, kO + "Electronics.Stereo", kO + "Electronics.Stereo+DanceSolo", true, AChildUp, 20, 3, TObject, FIa, "DanceSolo", 0),
            new Row("ln-dj", PLateNight, kO + "PerformanceObjects.DJTurntable", kO + "PerformanceObjects.DJTurntable+DanceSolo", true, AChildUp, 20, 3, TObject, FIa, "DanceSolo", 0),
            new Row("ln-bar", PLateNight, kO + "Counters.BarAdvanced", kO + "Counters.BarAdvanced+OrderDrink", true, ATeenUp, 20, 3, TObject, FIa, "OrderDrink|WaitWithOrderedDrink", WWorld),
            new Row("ln-darts", PLateNight, kHob + "Dartboard", kHob + "Dartboard+ThrowDarts", true, ATeenUp, 20, 3, TObject, FIa, "ThrowDarts" /* [guess] */, 0),
            new Row("ln-foosball", PLateNight, kHob + "FoosballTable", kHob + "FoosballTable+PlayFoosballInteraction" /* [guess] nesting */, true, ATeenUp, 20, 3, TObject, FObjSim, "IsActorUsingMe", 0),
            new Row("ln-foodtruck", PLateNight, kO + "Vehicles.FoodTruck" /* [guess] namespace */, kO + "Vehicles.FoodTruckBase+OrderFood", true, ATeenUp, 0, 0, TObject, FIa, "OrderFood|EatHeldFood", WWorld),
            new Row("pets-icecream", PPets, kO + "Vehicles.IceCreamTruck", kO + "Vehicles.IceCreamTruck+OrderIceCream", true, AChildUp, 10, 18, TObject, FIa, "OrderIceCream|EatIceCreamMorsel" /* [guess] */, WWorld),
            new Row("seasons-leafpile", PSeasons, kEnv + "LeafPile", kEnv + "LeafPile+AutonomousRake", true, AChildUp, 0, 0, TObject, FIa, "Rake|PlayIn", WWorld),
            new Row("seasons-rink", PSeasons, kO + "SkatingRink", kO + "SkatingRink+Skate", true, AChildUp, 0, 0, TObject, FIa, "Skate", 0),
            new Row("seasons-snowman", PSeasons, "", kEnv + "Snowman+AutonomousMakeSnowman", true, AChildUp, 0, 0, TTerrain, FIa, "MakeSnowman", WWorld),
            new Row("seasons-snowangel", PSeasons, "", kEnv + "SnowAngel+AutonomousMakeSnowAngel", true, AChildUp, 0, 0, TTerrain, FIa, "MakeSnowAngel", WWorld),
            new Row("ip-snorkel", PIsland, "", "Sims3.Gameplay.Pools.SwimHere:SnorkelSingleton", true, AChildUp, 0, 0, TTerrain, FIa, "Snorkeling", WWorld),
            new Row("ip-lounger", PIsland, "Sims3.Gameplay.Pools.PoolLounger", "Sims3.Gameplay.Pools.PoolLounger+EnterRelaxing" /* [guess] nesting */, true, AChildUp, 0, 0, TObject, FPosture, "RelaxingPosture", 0),
            new Row("ip-towel", PIsland, "", kO + "Island.BeachTowelPosture+AutonomousEnterBeachTowel", true, AChildUp, 0, 0, TTerrain /* [guess] target not read */, FPosture, "BeachTowelPosture", WWorld),
            new Row("ip-sandcastle", PIsland, "", "Sims3.Gameplay.Core.Terrain+AutonomousPlayInSand", true, AC, 0, 0, TTerrain, FIa, "PlayInSand", WWorld),
            new Row("st-pooltable", PShow, kHob + "PoolTable", kHob + "PoolTable+PlayPoolAlone", true, ATeenUp, 0, 0, TObject, FIa, "PlayPoolAlone|PlayPool", 0),
            new Row("st-busker", PShow, "", "Sims3.Gameplay.ActiveCareer.ActiveCareers.PerformanceCareer+WatchPerformForTips", true, AChildUp, 0, 0, TSim, FIa, "WatchPerformForTips", WWorld),
            // Generations: children, after school [guess: 15 to 20 h; EA has no hour rule there, the mod sets it]
            new Row("gen-seesaw", PGen, kEnv + "Seesaw", kEnv + "PlayGroundObject+PlayOnPlayGround", true, AC, 15, 20, TObject, FIa, "PlayOnPlayGround|Join" /* [guess] */, 0),
            new Row("gen-springrider", PGen, kEnv + "PlaygroundRide", kEnv + "PlaygroundRide+Ride", true, AC, 15, 20, TObject, FIa, "Ride" /* [guess] */, 0),
            new Row("gen-sandbox", PGen, kEnv + "Sandbox", kEnv + "Sandbox+PlayOn", true, AC, 15, 20, TObject, FIa, "PlayInSand|ChildSandboxInteraction", WWorld),
            new Row("gen-treehouse", PGen, kEnv + "Treehouse", kEnv + "Treehouse+PlayIn", true, AC, 15, 20, TObject, FIa, "ITreehouseInteraction" /* [guess] */, 0),
            new Row("uni-kickybag", PUni, kHob + "HackySack", kHob + "HackySack+PlayHacky" /* [guess] nesting */, true, ATeenUp, 0, 0, TObject, FIa, "PlayHacky|PlayHackyWith", 0),
            new Row("uni-sketch", PUni, kHob + "SketchBook", kHob + "SketchBook+PracticeSketching" /* [guess] nesting */, true, AYoungUp, 0, 0, TObject, FIa, "PracticeSketching" /* [guess] */, WWorld),
        };

        // K: placements asked, no usable row on the lot, rows skipped (terrain or Sim target, not built), pack rows skipped (pack not
        // installed or farscenepacks off), unresolved rows (type or definition not found), placed beside a row object, no spot
        // beside it, pushed, refused by EA's test, forged pushes refused by go-live rule 3 (farsimForgedPush, must be 0), shown on
        // the row's own test, failed (no row fade in time), rows switched off, no household (picnic), errors
        public const int Asked = 0, NoRow = 1, Stub = 2, PackOff = 3, Unresolved = 4, Placed = 5, NoSpot = 6, Pushed = 7, Refused = 8,
            ForgedPush = 9, Shown = 10, Failed = 11, RowOff = 12, NoHh = 13, Errors = 14, kK = 15;
        public static readonly string[] kName = { "asked", "norow", "stub", "packoff", "unresolved", "placed", "nospot", "pushed", "refused",
            "farsimForgedPush", "shown", "failed", "rowoff", "nohh", "errors" };
        public readonly long[] K = new long[kK];
        public readonly int[] RowShown = new int[kRows.Length], RowFail = new int[kRows.Length], RowTried = new int[kRows.Length];
        readonly bool[] mOff = new bool[kRows.Length];
        int mStart;

        // a row may be asked: base rows need farsceneact, pack rows also farscenepacks and their pack
        // mutant: ["pack row without its pack", "packs && installed", "packs"]
        // mutant: ["pack row without farscenepacks", "packs && installed", "installed"]
        public static bool RowOn(int pack, bool act, bool packs, bool installed) { return act && (pack == PBase || (packs && installed)); }

        // mutant: ["any age", "(ages & age) != 0", "true"]
        public static bool AgeOk(int ages, int age) { return (ages & age) != 0; }

        // hour window [from, to), wrapping past midnight; from == to = any hour
        // mutant: ["window ignored", "if (from == to) return true;", "return true;"]
        // mutant: ["no wrap", "h >= from || h < to", "h >= from && h < to"]
        public static bool HourOk(int from, int to, float h)
        {
            if (from == to) return true;
            return from < to ? h >= from && h < to : h >= from || h < to;
        }

        public bool Off(int i) { return mOff[i]; }

        // the order rows are asked in: a different first row each time, so one lot shows its rows in turn
        public int Start() { int s = mStart; mStart = (mStart + 1) % kRows.Length; return s; }

        // why row i cannot be asked now: null = usable (the caller still needs its object on the lot)
        // mutant: ["a row stays on after 3 fails", "if (mOff[i]) return \"off\";", ""]
        // mutant: ["terrain rows asked", "if (r.Target != TObject) return \"stub\";", ""]
        // mutant: ["picnic without a household", "(r.Flags & WNeedHh) != 0 && !hasHh", "false"]
        public string Why(int i, bool act, bool packs, bool installed, int age, float h, bool hasHh, bool resolved)
        {
            Row r = kRows[i];
            if (!RowOn(r.Pack, act, packs, installed)) return "packoff";
            if (mOff[i]) return "off";
            if (r.Target != TObject) return "stub";
            if (!resolved) return "unresolved";
            if (!AgeOk(r.Ages, age) || !HourOk(r.From, r.To, h)) return "age-hour";
            if ((r.Flags & WNeedHh) != 0 && !hasHh) return "nohh";
            return null;
        }

        // a row's push or its fade failed: three in a session and it is off; true = it just went off
        // mutant: ["never off", "if (mOff[i] || RowFail[i] < kFailsOff) return false;", "return false;"]
        public bool Fail(int i)
        {
            RowFail[i]++; K[Failed]++;
            if (mOff[i] || RowFail[i] < kFailsOff) return false;
            mOff[i] = true; K[RowOff]++;
            return true;
        }
        public void Show(int i) { RowShown[i]++; K[Shown]++; }

        // go-live rule 3 (docs/355 §4 line 3, §4.2): no interaction is pushed except EA's visit, and the table allow-list: a table
        // row's own definition, at autonomy priority, on a farscene Sim that is still hidden, never household, selected or unknown scope
        // mutant: ["rule 3: any interaction", "tableRow && autonomyPriority", "autonomyPriority"]
        // mutant: ["rule 3: any priority", "autonomyPriority && sceneSim", "sceneSim"]
        // mutant: ["rule 3: any Sim", "sceneSim && npc", "npc"]
        // mutant: ["rule 3: household scope", "&& npc;", ";"]
        public static bool Rule3(bool tableRow, bool autonomyPriority, bool sceneSim, bool npc) { return tableRow && autonomyPriority && sceneSim && npc; }

        // a push the allow-list refuses is a forged push: counted (farsimForgedPush, must be 0) and never made
        // mutant: ["forged push not counted", "K[ForgedPush]++; return false;", "return false;"]
        public bool PushOk(bool tableRow, bool autonomyPriority, bool sceneSim, bool npc)
        {
            if (Rule3(tableRow, autonomyPriority, sceneSim, npc)) return true;
            K[ForgedPush]++; return false;
        }

        // fade test of a row Sim: outfit loaded, the row's own state, not routing (PR #3 Read 1 generic fallback: not routing)
        // mutant: ["fade while routing", "&& !routing", ""]
        // mutant: ["fade on any activity", "outfit && match", "outfit"]
        public static bool LooksRight(bool outfit, bool match, bool routing) { return outfit && match && !routing; }

        // name is one of the '|' list
        // mutant: ["prefix matches", "p == name", "name.StartsWith(p)"]
        public static bool NameIn(string list, string name)
        {
            if (string.IsNullOrEmpty(list) || string.IsNullOrEmpty(name)) return false;
            foreach (string p in list.Split('|')) if (p == name) return true;
            return false;
        }

        public static int Find(string name) { for (int i = 0; i < kRows.Length; i++) if (kRows[i].Name == name) return i; return -1; }

        public void Clear() { Array.Clear(K, 0, kK); Array.Clear(RowShown, 0, RowShown.Length); Array.Clear(RowFail, 0, RowFail.Length); Array.Clear(RowTried, 0, RowTried.Length); Array.Clear(mOff, 0, mOff.Length); mStart = 0; }

        // fixed names, read by the tours (tools/harness/queues/farsim-live-act-packs-1218-sv-ea169.json, -bp-steam167.json): the counters, then every row asked
        // so far as name=shown/failed/tried
        public string Line(string why, int live)
        {
            string l = "farsceneact: " + why + " live=" + live;
            for (int i = 0; i < kK; i++) l += " " + kName[i] + "=" + K[i];
            for (int i = 0; i < kRows.Length; i++) if (RowTried[i] > 0) l += " " + kRows[i].Name + "=" + RowShown[i] + "/" + RowFail[i] + "/" + RowTried[i] + (mOff[i] ? "/off" : "");
            return l;
        }
    }
}
