// docs/12387 kCloudedVisitorClear: the pure rules and the source shape. Windows (.NET Framework csc). Each mutant breaks one rule or hook and must be caught.
//   node tools/selftest/visitorclear/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const read = (f: string) => readFileSync(join(SRC, f), 'utf8').replace(/\r\n/g, '\n');
const CORE = 'CloudedVisitorClearCore.cs', CHECK = 'CloudedVisitorCheckCore.cs';
function rules(core: string, name: string, quiet: boolean, check = read(CHECK)): boolean {
  const cs = join(out, `${name}.cs`), exe = join(out, `${name}.exe`);
  const cs2 = join(out, `${name}-check.cs`);
  writeFileSync(cs, core); writeFileSync(cs2, check);
  execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'ClearTest.cs'), cs, cs2, join(SRC, 'CloudedScopeCore.cs')], { stdio: 'inherit' });
  try { execFileSync(exe, [], { stdio: quiet ? 'pipe' : 'inherit', timeout: 60000 }); return true; } // selftest-pure-ok: a hang limit only
  catch { return false; }
}

const SHAPES: [string, string][] = [
  // visitorclear id: the watch is set by put, reads EA's load list, and reports it
  ['CloudedVisitorClear.cs', 'sVcPutSim = s.SimDescription.SimDescriptionId; VcWatchLoad();'],
  ['CloudedVisitorCheck.cs', 'World.OnWorldLoadFinishedEventHandler += VcLoadSeen;'],
  ['CloudedVisitorCheck.cs', 'sVcSeen = null; sVcLoaded = "none";'],
  ['CloudedVisitorCheck.cs', 'sVcSeen = null; sVcLoaded = "unread";'],
  ['CloudedVisitorCheck.cs', 'GetField("sLoadedSimDescriptions", BindingFlags.Static | BindingFlags.NonPublic)'],
  ['CloudedVisitorCheck.cs', 'if (d != null && d.SimDescriptionId == sVcPutSim) sVcSeen = d;'],
  ['CloudedVisitorCheck.cs', 'sVcLoaded = (sVcSeen != null).ToString();'],
  ['CloudedVisitorCheck.cs', 'bodies++; d = o.SimDescription;'],
  ['CloudedVisitorCheck.cs', '(d != null && d.IsValidDescription && d.Household == null) + " loaded=" + sVcLoaded'],
  ['CloudedVisitorClear.cs', 'float since = Core.NoHhSince(known, e.Key, e.Value, now, nowUs);'],
  ['CloudedVisitorClear.cs', 'sVcNoHhSince[d.SimDescriptionId] = new KeyValuePair<float, long>(since, nowUs);'],
  ['Instantiator.cs', 'kCloudedVisitorClear = false;'],
  ['CloudedVisitorClear.cs', 'if (VcPlayer(s) ||'], ['CloudedVisitorClear.cs', 'bool fresh = VcHhFresh(s); string why; return CqHousehold(s, out why) || fresh;'],
  // review fixes: a household-less Sim keeps no lot once it has stayed one; bed list sent only when read; one failed remove
  ['CloudedRecloudTrigger.cs', 'bool hh = s != null && RtKeepsLot(s);'],
  ['CloudedRecloudTrigger.cs', 'try { return s.SimDescription.Household != null || !VcOn() || VcPlayer(s); }'],
  ['CloudedVisitorClear.cs', 'if (d.Household != null) { sVcNoHhSince.Remove(d.SimDescriptionId); return false; }'],
  ['CloudedVisitorClear.cs', 'return Core.NoHhFresh(since, now);'],
  ['CloudedVisitorClear.cs', 'sVcNoHhSince.Clear(); sVcGone.Clear();'],
  ['CloudedVisitorClear.cs', 'if (!sDsBedsWhole) return;'],
  ['CloudedVisitorClear.cs', 'sDsBedsWhole = true;\n                if (read.Count > 0)'],
  ['CloudedVisitorClear.cs', 'try { gone = ways[i].Remove(s, lot); }'],
  ['CloudedVisitorClear.cs', 'if (OsLeavingHolds(lot) != null) { why = Core.kLeaving; return null; }'],
  ['CloudedVisitorClear.cs', 'why = UdPlayer(s) ? Core.kNoHh : VcOwn(s, lot, carriers);'],
  ['CloudedVisitorClear.cs', 'tied = OsTiedAsk(s, lot).Act != OtherSimsCore.kPass;'],
  ['CloudedVisitorClear.cs', 'Core.Ask(VcOdd(s, carriers) || other,'],
  ['CloudedVisitorClear.cs', 'return s.Parent != null || carriers.ContainsKey(s) || UdNoReturn(s)'],
  ['CloudedRecloudTrigger.cs', 'int rg = RtRingGate(lot, CloudedCore.kCloudable); return rg != CloudedCore.kCloudable ? CloudedCore.Name(rg) : VcClearNow(lot, p);'],
  // animals never pick a clouded lot
  ['CloudedVisitorClear.cs', 'if (lot == null || !ShortcutOn("cloudedvisitorclear") || !HpClouded(lot.LotId)) return false;'],
  ['CloudedVisitorClear.cs', 'catch (Exception) { return false; }\n        }\n        static string VcCounts()'],
  ['EpBatch4bLogic.cs', 'if (VcRefusePick(pick, "wildhorse")) return null;\n                return pick;'],
  ['StrayCap.cs', 'if (VcRefusePick(lot, "stray")) { visitLength = 0f; return null; }\n                SimDescription d = SepPick('],
  // fade path
  ['CloudedVisitorClear.cs', 'if (!sCbSaveHooked) return false;\n                UdStart(s, lot);\n                return s.HasBeenDestroyed || sUdFading.ContainsKey(s);'],
  ['CloudedVisitorClear.cs', 'if (why == Core.kFade) { why = Core.kMay; return sVcFade; }'],
  ['CloudedVisitorClear.cs', 'poolOk = service ? VcService(d) : d.IsStray || !GameUtils.IsOnVacation();'],
  ['CloudedVisitorClear.cs', 'holds = VcHolds(s); known = RvTied(d);'],
  ['CloudedVisitorClear.cs', 'if (DsHome(d) != null) return false;'],
  ['CloudedVisitorClear.cs', 'if (v.IsServiceAssigned(d)) return false;'],
  ['CloudedVisitorClear.cs', 'if (!Core.Allowed(v.ServiceType.ToString())) return false;'],
  ['CloudedVisitorClear.cs', 'Count > 0 || VcCarries(s); }'],
  ['CloudedVisitorClear.cs', 'return s.GetObjectInRightHand() != null || s.CarryStateMachine != null;'],
  ['CloudedVisitorClear.cs', 's.Household.SharedFamilyInventory.Inventory == null);'],
  // Sims without a household, and the other types (docs/12392)
  ['CloudedVisitorClear.cs', 'if (os.Type == OtherSimsCore.kTied) { why = Core.kTied; return null; }'],
  ['CloudedVisitorClear.cs', 'if (os.Act == OtherSimsCore.kLeave) { why = Core.kMay; return sVcOs; }'],
  ['CloudedVisitorClear.cs', 'return a.Act == OtherSimsCore.kLeave && OsLeave(s, lot, a);'],
  ['CloudedVisitorClear.cs', 'why = VcOwn(s, lot, carriers);\n                    if (why != Core.kFade) return null;\n                    why = Core.kMay; return sVcNoHh;'],
  ['CloudedVisitorClear.cs', 'if (os.Type != OtherSimsCore.kNotMine) { why = os.Type == OtherSimsCore.kTied ? Core.kTied : Core.kNotReady; return null; }'],
  ['CloudedVisitorClear.cs', 'if (!sCbSaveHooked || s.SimDescription.Household != null) return false;'],
  ['CloudedVisitorClear.cs', 'UdFade(s, VcPlayer(s));'],
  ['CloudedVisitorClear.cs', 'return Core.AskNoHh(VcOdd(s, carriers) || other, tied || with || act, VcPlayer(s) || !TownieUnseenCut(s), VcHolds(s), VcNeeded(s, d),'],
  ['CloudedVisitorClear.cs', 'if (v.IsServiceAssigned(d) || v.IsSimDescriptionInPool(d)) return true;'],
  ['CloudedVisitorClear.cs', 'p.SimDescriptionIds.Contains(d.SimDescriptionId)) return true;'],
  ['DesimSave.cs', 's != PlumbBob.SelectedActor && !s.IsSelectable && !DsNoHhOurs(s)))) continue;'],
  ['DesimSave.cs', 'why != CloudScopeCore.Name(CloudScopeCore.kNotLive) && why != CloudScopeCore.Name(CloudScopeCore.kNoActive)) return true;'],
  ['DesimSave.cs', 'return act == null || CqKin(s.SimDescription, act);'],
  // townie the far rule refuses
  ['CloudedVisitorClear.cs', 'fade = !pool && !far && VcFadeable(s, d);'],
  ['CloudedVisitorClear.cs', 'if (fade) holds = VcCarries(s) || VcItemsLost(s);\n'],
  ['CloudedVisitorClear.cs', 'FxDescScope(d) == FarScope.Other && s.Service == null && !d.HasActiveRole'],
  ['CloudedVisitorClear.cs', '!FarSimOwnCore.SituationFact(AutonomyRestrictions.IsTotallyOffForAllSims'],
  ['CloudedVisitorClear.cs', '!d.AgingState.IsAgingInProgress()) && !d.IsDead && !d.IsGhost && Ft4CareerOk(d);'],
  ['CloudedVisitorClear.cs', '&& !FarBuffCore.Refuse(FbClass(s), true)'],
  // bed records in the per-save file; the test op
  ['CloudedBorn.cs', 'try { PlayedSyncKey(); DsBedSave(); }'],
  ['CloudedVisitorClear.cs', 'static bool DsBedsOn() { return UdOn() || Ft4On() || ScnOn() || ShortcutOn("cloudedvisitorclear"); }'],
  ['CloudedVisitorClear.cs', 'if (!DsBedsOn() && sDsBeds.Count == 0) return;'],
  ['CloudedVisitorClear.cs', 'ActiveHousehold == null || !DsBedsOn()) return;'],
  ['CloudedVisitorClear.cs', 'DsBedsRead();   // a save before the first tick'],
  ['CloudedVisitorClear.cs', 'if (!Core.BedKeep(DsPlayer(r.D))) continue;'],
  ['CloudedVisitorClear.cs', '!Core.BedKeep(DsPlayer(d)) || d.Household == null'],
  ['CloudedVisitorClear.cs', 'if (!DiagLine("played: bedsame") || !DiagSend(6, 0)) { sDsBedsWhole = true; return; }'],
  ['CloudedVisitorClear.cs', 'if (!sDsBeds.ContainsKey(e.Key)) sDsBeds[e.Key] = e.Value;'],
  ['CloudedVisitorClear.cs', 'if (first >= 0) { drop[first]++; continue; }'],
  ['DesimSave.cs', 'DsBedsRead();\n            if'],
  ['DesimSave.cs', 'sDsBedsRead = sDsBedsWhole = false;'],
  // test ops mark, check, census
  ['CloudedVisitorClear.cs', 'string skip = VcPutSkip(s, far);\n                    if (skip == CloudedVisitorCheckCore.kIdentityOnly)'],
  ['CloudedVisitorClear.cs', 'sVcPutSim = s.SimDescription.SimDescriptionId;'],
  ['CloudedVisitorClear.cs', 'if (skip == CloudedVisitorCheckCore.kIdentityOnly) { if (spare == null) spare = s; continue; }'],
  ['CloudedVisitorClear.cs', 'if (spare != null) return VcMove(spare, far, kind, " " + CloudedVisitorCheckCore.kIdentityOnly, noHh);'],
  ['CloudedVisitorCheck.cs', 'if (VK.Hollow(m.Pet, beds - beds0, rels - rels0, moods - moods0)) hollow++;'],
  ['CloudedVisitorCheck.cs', 'DiagLine("visitorclear check: compared id=" + m.Id'],
  ['CloudedVisitorClear.cs', 'sVcLoads++; sVcWhy.Clear();'], ['CloudedRecloud.cs', 'HmWorldQuit(); sVcWhy.Clear();'],
  ['CloudedVisitorCheck.cs', 'if (VcPlayer(s)) return VcSay('],
  ['CloudedVisitorCheck.cs', 'if (VcPlayer(o) || !Core.BedKeep(DsPlayer(o.SimDescription))) continue;'],
  ['CloudedVisitorCheck.cs', 'if (sVcMarks.Count == 0) return VcSay("visitorclear check: FAIL no marks'],
  ['CloudedVisitorCheck.cs', '" loads-since-mark=" + loads'], ['CloudedVisitorCheck.cs', 'if (why == "none") none++;'],
  ['CloudedRecloudTrigger.cs', 'VcWhyScan(id, cause);'], ['CloudedRecloudTrigger.cs', 'VcWhyAnswer(id, answer);'],
  ['CloudedBorn.cs', 'if (op == "visitorclear mark") return VcMarkNow();'], ['CloudedBorn.cs', 'if (op == "visitorclear check") return VcCheckNow();'],
  ['CloudedBorn.cs', 'if (op == "visitorclear census") return VcCensus();'],
  // log lines
  ['CloudedVisitorClear.cs', 'DiagLine("visitor-clear: switch=" + on);'],
  ['CloudedVisitorClear.cs', 'if (now == null || now == g.Value.Value) continue;'],
  ['CloudedVisitorClear.cs', 'VcBack();\n            int n;'],
  // test op make / put (docs/12387): household refused, product clouding + desim-return make the body, put takes only the made Sim
  ['CloudedBorn.cs', 'if (op != null && op.StartsWith("visitorclear make ")) return VcMake(op.Substring(18));'],
  ['CloudedVisitorClear.cs', 'if (!Core.BedKeep(DsPlayer(d)) || (d.CreatedSim != null && VcPlayer(d.CreatedSim))) return VcSay("visitorclear make: REFUSED household scope sim=" + name);'],
  ['CloudedVisitorClear.cs', 'if (!sVcMadeGone) return VcSay("visitorclear make: REFUSED clouding never took the body sim=" + name);'],
  ['CloudedVisitorClear.cs', 'if (home == null || home == LotManager.ActiveLot || sVcForceNo.ContainsKey(home.LotId) || VcLotOutNow(home.LotId)) continue;'],
  ['CloudedVisitorClear.cs', 'if (b == null || b.HasBeenDestroyed || VcPlayer(b)) continue;'],
  ['CloudedVisitorClear.cs', 'body.SetPosition(home.EntryPoint());'],
  ['CloudedVisitorClear.cs', 'if (RcHomeRefusal(home, Household.ActiveHousehold) != null) continue;'],
  ['CloudedVisitorClear.cs', 'if (!VcHasBed(x, home)) continue;'],
  ['CloudedVisitorCheck.cs', 'if (VcPlayer(o) || !Core.BedKeep(DsPlayer(o.SimDescription))) continue;'],
  ['CloudedVisitorCheck.cs', 'if (home == null || home == lot || home == LotManager.ActiveLot || HpClouded(home.LotId)) continue;'],
  ['CloudedVisitorClear.cs', 'if (CbPageIn(home.LotId, "harness make")) sVcPages++;'],
  ['CloudedVisitorClear.cs', 'if (sVcMade != 0 && (s == null || s.SimDescription == null || s.SimDescription.SimDescriptionId != sVcMade)) continue;'],
  ['CloudedVisitorClear.cs', 'sVcWatches = 0; sVcMade = 0;'],
  ['CloudedVisitorClear.cs', 'if (VcPlayer(s) || !Core.BedKeep(DsPlayer(s.SimDescription))) return 2;'],
  // per-lot clear limit (069d19f783): scan and clear ask it, a clear records it, lot-out and save load free it
  ['CloudedVisitorClear.cs', 'if (VcLotTried(lot)) { sVcScanWhy = Core.kAgain; return false; }'],
  ['CloudedVisitorClear.cs', 'if (VcLotTried(lot)) return "visitors: cleared before (retry)";'],
  ['CloudedVisitorClear.cs', 'Core.Stamp(sVcTried, lot.LotId, CbNowUs());'],
  ['CloudedVisitorClear.cs', 'if (RcIsOut(id)) sVcTried.Remove(id);'],
  ['CloudedVisitorClear.cs', 'sVcTried.Clear();'],
];
const missing = (src: (f: string) => string) => SHAPES.filter(([f, s]) => !src(f).includes(s));

if (!rules(read(CORE), 'visitorclear-test', false)) process.exit(1);
for (const [f, s] of missing(read)) { console.log(`FAIL shape ${f}: ${s}`); process.exit(1); }

const MUTANTS: [string, string][] = [
  ['if (odd) return kOdd;', ''], ['if (tied) return kTied;', ''], ['if (seen) return kSeen;', ''], ['if (kind) return kKind;', ''],
  ['!poolOk ? kPool :', ''], ['holds ? kItems :', ''], ['known ? kKnown :', ''], ['again ? kAgain : kFade', 'kFade'],
  ['if (!hasHome) return kNoHome;', ''], ['if (farRuleOk) return again ? kAgain : kMay;', ''], ['return again ? kAgain : kMay;', 'return kMay;'],
  ['!fadeOk ? kFarRule :', ''], ['return !fadeOk ? kFarRule : holds ? kItems :', 'return !fadeOk ? kFarRule :'],
  ['return !fadeOk ? kFarRule : holds ? kItems : again ? kAgain : kFade;', 'return !fadeOk ? kFarRule : holds ? kItems : kFade;'],
  ['"Firefighter" }', '"Firefighter", "Butler" }'], ['cleared && sinceS < kAgainS', 'cleared'],
  ['n > kMaxSims', 'false'], ['if (whys[i] != kMay) return false;', ';'], ['removedThere && isOut', 'removedThere'],
  ['return !player;', 'return true;'],
  ['t.Count >= kKeep && ', ''], [' && !t.ContainsKey(key)', ''], ['e.Value < at', 'true'], ['t.Remove(old);', ''], ['return Again(had,', 'return Again(false,'],
  ['!(now - since >= kNoHhMin)', 'false'], ['nowUs - askedUs <= kNoHhAskUs', 'true'], ['known && ', ''], ['kNoHhMin = 60', 'kNoHhMin = 0'],
  ['odd ? kOdd :', ''], ['tied ? kTied :', ''], ['seen ? kSeen :', ''], ['holds ? kItems : needed', 'needed'], ['needed ? kNeeded :', ''], [': again ? kAgain : kFade;\n        }\n\n        // a household', ': kFade;\n        }\n\n        // a household'],
];
let survived = 0;
MUTANTS.forEach(([a, b], n) => {
  const core = read(CORE);
  if (!core.includes(a)) { console.log(`FAIL mutant text gone: ${a}`); survived++; return; }
  if (rules(core.replace(a, b), `visitorclear-mutant${n}`, true)) { console.log(`FAIL mutant survived: ${a}`); survived++; }
});
// the mutant lines of CloudedVisitorCheckCore.cs; the lines themselves are taken out first, so a text is only found in the code
const own = [...read(CHECK).matchAll(/^\s*\/\/ mutant: (\[.*\])$/gm)].map(m => JSON.parse(m[1]) as [string, string, string]);
if (own.length < 28) { console.log(`FAIL only ${own.length} mutant lines in ${CHECK}`); survived++; }
own.forEach(([what, a, b], n) => {
  const check = read(CHECK).replace(/^\s*\/\/ mutant: .*$/gm, '');
  if (!check.includes(a)) { console.log(`FAIL mutant text gone: ${what}`); survived++; return; }
  if (rules(read(CORE), `visitorclear-own${n}`, true, check.replace(a, () => b))) { console.log(`FAIL mutant survived: ${what}`); survived++; }
});
// shape mutants: the source without that text must be reported
for (const [f, s] of SHAPES) if (!missing(g => (g === f ? read(g).split(s).join('') : read(g))).some(([mf, ms]) => mf === f && ms === s)) { console.log(`FAIL shape mutant survived: ${f}: ${s}`); survived++; }
console.log(`visitorclear mutants: ${MUTANTS.length + own.length + SHAPES.length - survived} killed, ${survived} survived`);
if (survived) process.exit(1);
