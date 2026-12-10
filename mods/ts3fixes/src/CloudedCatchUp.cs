using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Objects.Gardening;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // docs/370 §54 (gap G9): a born lot's objects missed every alarm they set for themselves while the lot was out. At page-in
    // (CbFinish, after the census check and the day replay) the lot's own AlarmManager is replayed in virtual time: 0 = the moment
    // the lot was born, dt = now. Every allowed alarm of an object on the lot fires in time order through EA's own callback, the
    // way AlarmManager.Simulate would have fired it on a loaded lot (one-shot: removed first; alarms a callback adds count from the
    // virtual moment of that fire, so a plant's fruit timeout and fade-end run where vanilla runs them). Afterwards each surviving
    // allowed alarm is moved to vanilla's next fire. Pure scheduler: CloudedCore.CatchUpRun (self-test tools/selftest/cloudedcensus).
    //   Switch kCloudedCatchUp (shortcut "cloudedcatchup"), default off; needs cloudedborn.
    //   Allowed = object-only callbacks read in the script decompile (§54 table): plant growth (AutoGrow on every non-household lot,
    //   global RNG), fruit timeout and its fade end, prepared-food spoil steps, trash pile / shred / pumpkin / melted heap / wildflower
    //   ageing, honey and nectar production. Anything else keeps the alarm EA set at the page-in (counts from now, as before).
    //   Global RNG: the draws are EA's own and from EA's distribution, not vanilla's sequence (§54: no per-object stream exists).
    // Household / selected / unknown: household lots never cloud; the active household's lot and an unknown scope (no active
    // household) are skipped and logged. Alarm owners that are Sims are never fired (their alarms live on the global manager anyway).
    public static partial class Fixes
    {
        const int kCxCapFires = 2000;   // per lot; a capped lot keeps EA's page-in alarms for the rest (logged)

        // EA declaring type (or a base) + callback method name
        static readonly string[] kCxAllow = {
            "Plant.EvaluatePlantGrowth", "HarvestPlant.DeleteHarvestables", "HarvestPlant.DeleteHarvestablesEnd",
            "PreparedFood.ForceSpoil", "PreparedFood.FoodSpoilageAlarmHandler",
            "TrashPile.AlarmCallbackFreshToOld", "TrashPile.AlarmCallbackOldToAncient", "HarvestableShreds.AlarmCallbackDecay",
            "CarvedPumpkin.OnPumpkinRotted", "CarvedPumpkin.OnSelfExtinguish", "MeltedHeap.Melt",
            "Wildflower.OnBaseLifespanEnded", "Wildflower.OnLifespanEnded",
            "BeekeepingBox.ProduceHoney", "NectarRack.GenerateDailyBottles" };

        static FieldInfo sCxTimers, sCxTicks, sCxCb, sCxRepLen, sCxOwner, sCxData;
        static PropertyInfo sCxRepeating, sCxUnit, sCxCleared;
        static ulong sCxPick;   // harness: the lot the catch-up check compares (catchuppick)

        // docs/370 §63 kCloudedSpawnerCatchUp (random-equal, own sub-switch): spawner spawn / prune alarms. Spawn picks and
        // positions are EA's own global draws, so the spawned set is from EA's distribution, not vanilla's sequence.
        static readonly string[] kCxAllowSpawner = { "ObjectSpawner.TriggerSpawn", "ObjectSpawner.DeleteOldestUntakenObject" };
        static bool CxOn() { return Instantiator.kCloudedCatchUp && ShortcutOn("cloudedcatchup") && ShortcutOn("cloudedborn"); }

        // the clock the lot was born at: this session's mark or new-game load; a save's list: since its day 0, after 3:00 [inferred]
        static long CbBornSince(long tph) { return sCbBornT0 >= 0 ? sCbBornT0 : 3 * tph; }

        static string CxAllowed(Delegate cb)
        {
            if (cb == null || cb.Method == null) return null;
            for (Type t = cb.Method.DeclaringType; t != null && t != typeof(object); t = t.BaseType)
            {
                string k = t.Name + "." + cb.Method.Name;
                if (Array.IndexOf(kCxAllow, k) >= 0) return k;
                if (Instantiator.kCloudedSpawnerCatchUp && Array.IndexOf(kCxAllowSpawner, k) >= 0) return k;
                if (CxItemOn(CloudedCore.CatchUpItem(k))) return k;   // docs/370 §54.6: full replay per item switch
            }
            return null;
        }

        // docs/370 §54.6: one FEATURE switch per catch-up item (CloudedCore.kCatchUpItems); off = GC-9 once-fire
        static bool CxItemOn(string item)
        {
            switch (item)
            {
                case "fishingspot": return Instantiator.kCloudedCatchUpFishingSpots;
                case "fishtankdirt": return Instantiator.kCloudedCatchUpFishTankDirt;
                case "coopeggs": return Instantiator.kCloudedCatchUpCoopEggs;   // docs/403 §1b
                default: return false;
            }
        }

        static bool CxReflect()
        {
            if (sCxTimers != null) return sCxCleared != null && sCxData != null;
            sCxTimers = typeof(AlarmManager).GetField("mTimers", kInstAll);
            Type tt = typeof(AlarmManager).GetNestedType("Timer", BindingFlags.NonPublic);
            if (sCxTimers == null || tt == null) return false;
            sCxTicks = tt.GetField("AlarmDateAndTime"); sCxCb = tt.GetField("CallBack"); sCxRepLen = tt.GetField("RepeatLength"); sCxOwner = tt.GetField("ObjectRef");
            sCxRepeating = tt.GetProperty("Repeating"); sCxUnit = tt.GetProperty("UnitOfTime");
            if (sCxTicks == null || sCxCb == null || sCxRepLen == null || sCxOwner == null || sCxRepeating == null || sCxUnit == null) return false;
            sCxCleared = tt.GetProperty("Cleared");
            sCxData = tt.GetField("mData", kInstAll);
            return sCxCleared != null && sCxData != null;
        }

        // page-in entry (CbFinish). Re-cloud (§54.3) calls the same with the page-out clock as t0 (CxRecloud).
        // false = the catch-up itself threw (logged as FAIL; CbFinish fails the lot's check)
        static bool CxCatchUp(Lot lot, ulong id) { return lot == null || !CxOn() || !CxCatchUp(lot, id, CbBornSince(SimClock.ConvertToTicks(1f, TimeUnit.Hours))).StartsWith("FAIL "); }

        // a page-in whose catch-up threw fails its check after the fact (the census ran first, §54 order): counted as differs once,
        // no reload verdict "equal", no re-cloud D3 baseline; the differs line is what every clouded queue forbids
        static void CbCatchUpFailed(ulong id, bool ok, bool refill)
        {
            if (ok) PatchCounters()[6010]++;
            if (sCbReloadIn.ContainsKey(id)) sCbReloadIn[id] = false;
            if (sCbPageIn.ContainsKey(id)) sCbPageIn[id] = false;
            if (ok && !refill) sRcBorn.Remove(id);
            CbDiag("cloudedborn: differs lot=0x" + id.ToString("X16") + " rc=0 catchup-fail (clouded-catchup FAIL line above)");
        }

        internal static string CxCatchUp(Lot lot, ulong id, long t0) { return CxCatchUp(lot, id, t0, null); }

        // path: null = born (line unchanged); "recloud" = docs/370 §54.3, t0 = the page-out clock (memory only, RcLot.OutT)
        internal static string CxCatchUp(Lot lot, ulong id, long t0, string path)
        {
            string r;
            try { r = CxRun(lot, t0); } catch (Exception x) { r = "FAIL " + x.GetType().Name + ": " + x.Message; }
            CbDiag("clouded-catchup: lot=0x" + id.ToString("X16") + " " + r + (path != null ? " path=" + path : ""));
            return r;
        }

        // docs/370 §54.3: a re-clouded lot's page-in (RcFinish, after its census and identity diff) replays the same alarms from its
        // page-out moment, not the born clock. Same gates as the born path (CxOn, CxRun's household / unknown-scope exits).
        // false = the catch-up threw (FAIL line logged)
        static bool CxRecloud(Lot lot, ulong id, long outT) { return lot == null || !CxOn() || outT <= 0 || !CxCatchUp(lot, id, outT, "recloud").StartsWith("FAIL "); }

        static string CxRun(Lot lot, long t0)
        {
            long tph = SimClock.ConvertToTicks(1f, TimeUnit.Hours), now = SimClock.CurrentTicks;
            double dt = (double)(now - t0) / tph;
            string head = "dt=" + dt.ToString("F1") + "h";
            if (dt <= 0) return "mechanisms=none " + head;
            if (Household.ActiveHousehold == null) { CeExempt(lot); return "mechanisms=none " + head + " unknown-scope"; }
            if (lot.Household != null && lot.Household == Household.ActiveHousehold) { CeExempt(lot); return "mechanisms=none " + head + " household"; }
            AlarmManager mgr = lot.AlarmManager;
            if (mgr == null) return "mechanisms=none " + head + " no-alarm-manager";
            if (!CxReflect()) return "mechanisms=none " + head + " reflect-failed";
            int objsIn = lot.GetObjects<GameObject>().Length;
            int firesOut = Instantiator.kCloudedCatchUpFireDamp ? CxFireDamp(lot) : 0;   // §54.7: before the replay, so no fire alarm once-fires
            Dictionary<object, AlarmTimerCallback> cbs = new Dictionary<object, AlarmTimerCallback>();
            Dictionary<string, int> fired = new Dictionary<string, int>();
            Dictionary<GameObject, bool> plantAlarms = new Dictionary<GameObject, bool>();
            int threw = 0;
            // docs/370 §54.7: fishing-spot alarms are not replayed; their net state is set once after the run (CloudedCore.FishNet)
            Dictionary<GameObject, CxFish> fish = new Dictionary<GameObject, CxFish>();
            // docs/370 §54.8: plant growth days read the season of the replayed day (CxSjAction); owners = alarm key -> plant
            bool sj = Instantiator.kCloudedCatchUpSeasonJump && sCxAutoGrow != null && sPfDormant != null && sPrLeafless != null && SeasonsOn();
            Dictionary<object, GameObject> owners = new Dictionary<object, GameObject>();
            Dictionary<GameObject, bool> coops = new Dictionary<GameObject, bool>();   // docs/403 §1b: owners of an allowed AddEggs alarm
            Dictionary<object, int> prodCalls = new Dictionary<object, int>();   // docs/403 §1b: producer calls per owner (the storage cap is per coop, not per alarm)
            int sjSkip = 0, sjGrow = 0, sjUpd = 0;
            CloudedCore.CatchUpSnapshot snap = delegate
            {
                List<CloudedCore.CatchUpAlarm> l = new List<CloudedCore.CatchUpAlarm>();
                IDictionary timers = sCxTimers.GetValue(mgr) as IDictionary;
                if (timers == null) return l;
                cbs.Clear();
                long nowT = SimClock.CurrentTicks;
                foreach (DictionaryEntry e in timers)
                {
                    IList ts = e.Value as IList;
                    if (ts == null || ts.Count == 0) continue;
                    object t = ts[0];
                    if ((bool)sCxCleared.GetValue(t, null)) continue;
                    GameObject owner = sCxOwner.GetValue(t) as GameObject;
                    if (owner == null || owner is Sim) continue;   // object alarms only; never a Sim's
                    if (owner.Proxy == null) continue;   // Simulate drops a destroyed object's alarm without calling it
                    Delegate cb = sCxCb.GetValue(t) as Delegate;
                    string name = CxAllowed(cb);
                    if (name == "Plant.EvaluatePlantGrowth") { plantAlarms[owner] = true; if (sj) owners[e.Key] = owner; }
                    int endSteps = name != null ? CloudedCore.EndSteps(name) : 0;   // docs/403: an end-state item is set once, not replayed
                    bool once = endSteps > 0 || (name == null && ApOnce(cb, owner, lot));   // docs/376 GC-9: a parked lot-local alarm fires once
                    if (once && endSteps == 0) name = "once:" + ApKey(cb);
                    bool rep = (bool)sCxRepeating.GetValue(t, null);
                    long ticks = ((DateAndTime)sCxTicks.GetValue(t)).Ticks;
                    double period = rep ? (double)SimClock.ConvertToTicks((float)sCxRepLen.GetValue(t), (TimeUnit)sCxUnit.GetValue(t, null)) / tph : 0;
                    CloudedCore.CatchUpAlarm a = new CloudedCore.CatchUpAlarm();
                    a.Key = e.Key; a.Name = name; a.PeriodH = period; a.LeftH = Math.Max(0, (double)(ticks - nowT) / tph);
                    a.Allowed = name != null && ((byte)sCxData.GetValue(t) & 0x40) == 0;   // not YieldRequired: a yielding alarm needs its own task, not replayed. EA's getter body, read from mData: get_YieldRequired is swapped (GameSpeed78 AzTimerHook) and Invoke on a swapped method throws TargetException (c1205c8)
                    a.Once = once; a.Steps = endSteps;
                    a.Producer = endSteps > 0 && CloudedCore.IsProducer(name);   // docs/403 §1b: undamped batches (coop eggs)
                    if (a.Producer) a.Owner = owner;
                    if (a.Producer && a.Allowed && name == kCoopEggsCb) coops[owner] = true;
                    if (once && Instantiator.kCloudedCatchUpStaleOnce) a.SpanH = CloudedCore.OnceSpanH(ApKey(cb));   // docs/404 rank 3: a missed daily alarm fires only inside its active span
                    if (a.Allowed && CloudedCore.CatchUpItem(name) == "fishingspot")
                    {
                        CxFish f;
                        if (!fish.TryGetValue(owner, out f)) fish[owner] = f = new CxFish();
                        f.Set(name, a.LeftH, (AlarmTimerCallback)cb);
                        a.Allowed = false;
                    }
                    if (a.Allowed && !once && Instantiator.kCloudedCatchUpPlausible)
                    {
                        a.WindowH = CloudedCore.CatchUpWindowH(name);
                        a.Owner = owner; a.NegCap = CloudedCore.CatchUpNegCap(name, out a.NegGroup);
                    }
                    if (a.Allowed) cbs[e.Key] = (AlarmTimerCallback)cb;
                    l.Add(a);
                }
                return l;
            };
            CloudedCore.CatchUpFire fire = delegate(CloudedCore.CatchUpAlarm a)
            {
                AlarmTimerCallback cb;
                if (!cbs.TryGetValue(a.Key, out cb)) return;
                if (sj && a.Name == "Plant.EvaluatePlantGrowth")
                {
                    GameObject po; owners.TryGetValue(a.Key, out po);
                    int act = CxSjAction(po as Plant, a.Next, dt, tph, now);
                    int fc; fired.TryGetValue(a.Name, out fc);
                    if (act != CloudedCore.kSjCall) fired[a.Name] = fc + 1;   // the mechanism stays visible in the line
                    if (act == CloudedCore.kSjSkip) { sjSkip++; return; }
                    if (act == CloudedCore.kSjGrow)
                    {
                        sjGrow++;
                        try { CxSjGrow((Plant)po); } catch (Exception) { threw++; }
                        return;
                    }
                }
                if (a.Producer && a.Owner != null)   // a fed coop (05:00 + 17:00) or a carried twin has two AddEggs alarms: one cap per coop
                {
                    int pc; prodCalls.TryGetValue(a.Owner, out pc);
                    if (pc >= a.Steps) return;
                    prodCalls[a.Owner] = pc + 1;
                }
                if (a.PeriodH <= 0) mgr.RemoveAlarm((AlarmHandle)a.Key);   // Simulate removes a one-shot before its callback
                int n; fired.TryGetValue(a.Name, out n); fired[a.Name] = n + 1;
                try { cb(); }
                catch (Exception)
                {
                    threw++;
                    if (a.PeriodH > 0) mgr.RemoveAlarm((AlarmHandle)a.Key);   // as Simulate does with a repeating alarm that threw
                }
            };
            Dictionary<object, double> shifts = new Dictionary<object, double>();
            bool capped;
            CloudedCore.StaleSkips = 0;
            int fires = CloudedCore.CatchUpRun(snap, fire, dt, kCxCapFires, shifts, out capped);
            foreach (KeyValuePair<object, double> s in shifts) mgr.UpdateAlarmTime((AlarmHandle)s.Key, (float)s.Value, TimeUnit.Hours);
            foreach (CxFish f in fish.Values)
            {
                int bits = CloudedCore.FishNet(f.ActLeft, f.DeactLeft, f.DepLeft, dt);
                if ((bits & CloudedCore.kFnDeactivate) != 0) fires += CxNet(f.Deact, "FishingSpot.DeactivateSpawner", fired, ref threw);
                if ((bits & CloudedCore.kFnActivate) != 0) fires += CxNet(f.Act, "FishingSpot.ActivateSpawner", fired, ref threw);
                if ((bits & CloudedCore.kFnDeplete) != 0) fires += CxNet(f.Dep, "FishingSpotData.DepleteSpot", fired, ref threw);
            }
            if (sj)   // the seasonal state of today, once, EA's own (UpdateVisuals = UpdateSeasonalState + material): dormant / leafless, fruit of a leafless tree fades as on a loaded lot
                foreach (Plant sp in lot.GetObjects<Plant>()) { try { if (sp != null) { sp.UpdateVisuals(); sjUpd++; } } catch (Exception) { threw++; } }
            int plants = 0, noAlarm = 0;
            foreach (Plant p in lot.GetObjects<Plant>()) { plants++; if (!plantAlarms.ContainsKey(p)) noAlarm++; }
            int objsNow = lot.GetObjects<GameObject>().Length;
            List<string> mech = new List<string>();
            foreach (KeyValuePair<string, int> f in fired) mech.Add(f.Key + ":" + f.Value);
            mech.Sort(StringComparer.Ordinal);
            return "mechanisms=" + (mech.Count > 0 ? string.Join(",", mech.ToArray()) : "none") + " " + head + " fires=" + fires + " moved=" + shifts.Count
                + " plants=" + plants + " plants-without-alarm=" + noAlarm + " objs=" + objsIn + "->" + objsNow + " lost=" + Math.Max(0, objsIn - objsNow)
                + (sj ? " season-skip=" + sjSkip + " season-grow=" + sjGrow + " season-upd=" + sjUpd : "") + (firesOut > 0 ? " fires-out=" + firesOut : "") + (CloudedCore.StaleSkips > 0 ? " stale-skipped=" + CloudedCore.StaleSkips : "") + (capped ? " capped" : "") + (threw > 0 ? " threw=" + threw : "") + CeTail(coops.Count, fired);
        }

        static readonly MethodInfo sCxAutoGrow = typeof(Plant).GetMethod("AutoGrow", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, Type.EmptyTypes, null);

        static bool SeasonsOn()
        {
            try { return Sims3.Gameplay.Seasons.SeasonsManager.Enabled; } catch (Exception) { return false; }
        }

        // docs/370 §54.8: what the replayed growth day tau (virtual hours, dt = now) does for this plant. Shelter as EA's
        // UpdateSeasonalState [verified] plus plantroofshelter's roofed case; frost > 0.5 is EA's dormancy threshold [verified]
        static int CxSjAction(Plant p, double tauH, double dtH, long tph, long now)
        {
            if (p == null) return CloudedCore.kSjCall;
            try
            {
                bool sheltered = World.IsPosInsideGreenhouse(p.Position)
                    || (Sims3.Gameplay.Seasons.SeasonsManager.IsShelteredFromPrecipitation(p) && (!p.IsOutside || ShortcutOn("plantroofshelter")));
                long tick = now - (long)((dtH - tauH) * tph);
                int then = CloudedCore.SeasonAt(sSmSeasonT, sSmSeasonS, sSmLogStart, tick, (int)Sims3.Gameplay.Seasons.SeasonsManager.CurrentSeason);
                return CloudedCore.SeasonJumpAction(sheltered, tick >= sSmLogStart, then == CloudedCore.kSeasonWinter,
                    Sims3.Gameplay.Seasons.SeasonsManager.FrostLevel > 0.5f, PlantHelper.IsLotAutoPlantGrow(p.LotCurrent));
            }
            catch (Exception) { return CloudedCore.kSjCall; }
        }

        // a growth day of an auto-grow lot while today is dormant: the seasonal flags of a non-winter day, then EA's AutoGrow
        static void CxSjGrow(Plant p)
        {
            sPfDormant.SetValue(p, false); sPrLeafless.SetValue(p, false);
            sCxAutoGrow.Invoke(p, null);
        }

        // docs/370 §54.7 hazard damping: a fire still burning on an unseen lot at page-in has burnt out by then (EA: 5 min spread,
        // 180 min lifetime). EA's own ExtinguishFire per fire (also drops the spread fires on its burning objects' tiles), then the
        // lot's RemoveAllFires for any left on the record. Objects keep the burn state they already had; nothing new burns.
        static int CxFireDamp(Lot lot)
        {
            int n = 0;
            foreach (Sims3.Gameplay.Objects.Fire f in lot.GetObjects<Sims3.Gameplay.Objects.Fire>())
            {
                if (f == null || f.HasBeenDestroyed) continue;
                try { f.ExtinguishFire(); n++; } catch (Exception) { }
            }
            if (n > 0) CbInvoke0(lot, typeof(Lot).GetMethod("RemoveAllFires", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null));
            return n;
        }

        // docs/370 §54.7: one fishing spot's three daily alarms as the snapshot saw them (left < 0 = absent)
        sealed class CxFish
        {
            public double ActLeft = -1, DeactLeft = -1, DepLeft = -1;
            public AlarmTimerCallback Act, Deact, Dep;
            public void Set(string name, double left, AlarmTimerCallback cb)
            {
                if (name == "FishingSpot.ActivateSpawner") { ActLeft = left; Act = cb; }
                else if (name == "FishingSpot.DeactivateSpawner") { DeactLeft = left; Deact = cb; }
                else if (name == "FishingSpotData.DepleteSpot") { DepLeft = left; Dep = cb; }
            }
        }

        // one net-state call through EA's own callback (counted as a fire of that callback)
        static int CxNet(AlarmTimerCallback cb, string name, Dictionary<string, int> fired, ref int threw)
        {
            if (cb == null) return 0;
            int n; fired.TryGetValue(name, out n); fired[name] = n + 1;
            try { cb(); } catch (Exception) { threw++; }
            return 1;
        }

        // harness (queue clouded-catchup-1205): pick a born-candidate lot with plants in the mark game, log its state there (vanilla
        // control: the lot loaded since the new game) and after its page-in in the born game; the two state lines are compared.
        static string CxCheck(string op)
        {
            if (op == "catchuppick" || op.StartsWith("catchuppick:"))
            {
                string item = op.Length > 12 ? op.Substring(12) : null;   // docs/370 §54.6: a lot holding that item's alarm
                List<ulong> ids = new List<ulong>(sCbMarkClasses.Keys);
                ids.Sort();
                sCxPick = 0;
                foreach (ulong id in ids)
                {
                    Lot l = LotManager.GetLot(id);
                    // an untagged venue is must-load at world load (docs/376): its page-in never waits, so the lot is never clouded in game 2
                    if (l != null && l.Household == null && !(l.LotType != LotType.Residential && l.CommercialLotSubType == CommercialLotSubType.kCommercialUndefined)
                        && (item == null ? l.GetObjects<Plant>().Length > 0 : CxItemAlarms(l, item) > 0) && !CxRefused(l)) { sCxPick = id; break; }
                }
                string r = "clouded-catchup: pick lot=" + (sCxPick == 0 ? "none" : "0x" + sCxPick.ToString("X16")) + " marked=" + ids.Count;
                DiagLine(r);
                return r;
            }
            if (op == "catchuppage")
            {
                Lot l = sCxPick != 0 ? LotManager.GetLot(sCxPick) : null;
                bool born = l != null && CbIndex(sCxPick) >= 0;
                if (born) CbFirst(l, "catchup");
                string r = "clouded-catchup: page lot=0x" + sCxPick.ToString("X16") + " born=" + born + " left " + CbCount();
                DiagLine(r);
                return r;
            }
            if (op == "catchupstate")
            {
                Lot l = sCxPick != 0 ? LotManager.GetLot(sCxPick) : null;
                string r = "clouded-catchup: state lot=0x" + sCxPick.ToString("X16") + " " + (l == null ? "no-lot" : CxState(l))
                    + " born=" + (sCxPick != 0 && CbIndex(sCxPick) >= 0) + " day=" + SimClock.ElapsedTime(TimeUnit.Days).ToString("F2") + " on=" + CxOn();
                DiagLine(r);
                return r;
            }
            if (op == "catchupcarry") { DiagLine(sAcLast); return sAcLast; }   // docs/clouded-mutations-objtime.md §4
            if (op == "catchupcoop") return CePlace();   // docs/403 §1b
            return "clouded-catchup: unknown op " + op;
        }

        // harness: alarms on the lot's own manager whose callback belongs to a catch-up item (switch state ignored)
        static int CxItemAlarms(Lot lot, string item)
        {
            if (lot.AlarmManager == null || !CxReflect()) return 0;
            IDictionary timers = sCxTimers.GetValue(lot.AlarmManager) as IDictionary;
            int n = 0;
            if (timers != null)
                foreach (DictionaryEntry e in timers)
                {
                    IList ts = e.Value as IList;
                    Delegate cb = ts != null && ts.Count > 0 ? sCxCb.GetValue(ts[0]) as Delegate : null;
                    if (cb == null || cb.Method == null) continue;
                    for (Type t = cb.Method.DeclaringType; t != null && t != typeof(object); t = t.BaseType)
                        if (CloudedCore.CatchUpItem(t.Name + "." + cb.Method.Name) == item) { n++; break; }
                }
            return n;
        }

        // the pick must be a lot the re-cloud accepts (1209f sv-clouded-alarmcarry: a rabbit-hole lot was picked, refused, the job hollow)
        static bool CxRefused(Lot l)
        {
            try { return RcWouldRefuse(l); } catch (Exception) { return true; }
        }
        static string CxState(Lot lot)
        {
            int[] stages = new int[8];
            int plants = 0, dead = 0, weeds = 0, fruit = 0, fruitOff = 0;
            foreach (Plant p in lot.GetObjects<Plant>())
            {
                plants++;
                int s = (int)p.GrowthState;
                if (s >= 0 && s < stages.Length) stages[s]++;
                if (!p.Alive) dead++;
                if (p.HasWeeds) weeds++;
                HarvestPlant h = p as HarvestPlant;
                if (h != null) foreach (Slot sl in h.GetContainmentSlots()) if (h.GetContainedObject(sl) != null) { fruit++; if (!p.Alive || p.GrowthState != PlantGrowthState.Harvest) fruitOff++; }   // §54.7: fruit only on a live Harvest plant
            }
            List<string> st = new List<string>();
            for (int i = 0; i < stages.Length; i++) if (stages[i] > 0) st.Add((PlantGrowthState)i + ":" + stages[i]);
            int food = 0, spoiled = 0, spots = 0, spotsOn = 0, tanks = 0, dirt = 0, fires = lot.GetObjects<Sims3.Gameplay.Objects.Fire>().Length;
            foreach (GameObject g in lot.GetObjects<GameObject>())
            {
                Sims3.Gameplay.Objects.Fishing.FishingSpot fs = g as Sims3.Gameplay.Objects.Fishing.FishingSpot;   // docs/370 §54.6
                if (fs != null) { spots++; if (fs.HasActiveSpawnedObject) spotsOn++; }
                Sims3.Gameplay.Objects.Decorations.FishTank ft = g as Sims3.Gameplay.Objects.Decorations.FishTank;
                if (ft != null && ft.Cleanable != null) { tanks++; dirt += (int)Math.Round(-ft.Cleanable.DirtyLevel); }   // 0 clean .. 100 filthiest
                Sims3.Gameplay.Objects.CookingObjects.PreparedFood f = g as Sims3.Gameplay.Objects.CookingObjects.PreparedFood;
                if (f == null) continue;
                food++;
                if (f.IsSpoiled) spoiled++;
            }
            int dorm = 0, leafl = 0;
            foreach (Plant sp in lot.GetObjects<Plant>())
            {
                if (sPfDormant != null && (bool)sPfDormant.GetValue(sp)) dorm++;
                if (sPrLeafless != null && (bool)sPrLeafless.GetValue(sp)) leafl++;
            }
            string seas = "none";
            try { if (SeasonsOn()) seas = Sims3.Gameplay.Seasons.SeasonsManager.CurrentSeason + "/frost" + Sims3.Gameplay.Seasons.SeasonsManager.FrostLevel.ToString("F2"); } catch (Exception) { }
            return "plants=" + plants + " stages=" + (st.Count > 0 ? string.Join(",", st.ToArray()) : "none") + " dead=" + dead + " weeds=" + weeds + " fruit=" + fruit + " fruit-off-harvest=" + fruitOff + " dormant=" + dorm + " leafless=" + leafl + " season=" + seas + " seasonlog=" + sSmSeasonT.Count
                + " food=" + food + " spoiled=" + spoiled + " spots=" + spotsOn + "/" + spots + " tanks=" + tanks + " dirt=" + dirt + " fires=" + fires + CeState(lot);
        }
    }
}
