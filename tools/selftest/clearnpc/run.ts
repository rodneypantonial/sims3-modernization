// Offline self-check of the rules that clear a lost NPC from the save (mods/ts3fixes/src/ClearNpcCore.cs). Windows (.NET Framework csc).
//   node tools/selftest/clearnpc/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..'), out = join(ROOT, 'build', 'selftest'), exe = join(out, 'clearnpc-test.exe');
mkdirSync(out, { recursive: true });
execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'ClearNpcTest.cs'), join(ROOT, 'mods', 'ts3fixes', 'src', 'ClearNpcCore.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit', timeout: 20000 });
// the wiring
// the checks over the sources, `over` = a mutated file
const shapes = (over: Record<string, string> = {}): [string, boolean][] => {
const src = (f: string) => over[f] ?? readFileSync(join(ROOT, 'mods', 'ts3fixes', 'src', f), 'utf8');
const sb = src('CloudedSaveBarrier.cs'), ds = src('DesimSave.cs'), cn = src('ClearNpc.cs'), hr = src('HeldRefs.cs'), ph = src('PlayedHouseholds.cs');
const repair = ds.slice(ds.indexOf('static bool DsRepair('), ds.indexOf('static void DsCareer('));
// every text is there exactly once, each after the one before
const inOrder = (t: string, ...parts: string[]) => parts.every((p, i) => t.split(p).length === 2 && (i === 0 || t.indexOf(p) > t.indexOf(parts[i - 1])));
const between = (t: string, a: string) => t.slice(t.indexOf(a));
const link = ds.slice(ds.indexOf('static uint DsWriteLinked('), ds.indexOf('static Lot DsHome('));
return [
  ['refuse once: every lost Sim, repair on, a game save, the name proven; written behind GoRun', inOrder(between(ds, 'static string DsBeforeSave('), 'if (!travel && kind == CloudedSaveGuardCore.kGame && ShortcutOn("repairlostsim"))', 'if (!lost.Contains(id)) lost.Add(id);', 'sCn.Keep(lost);', 'if (!hhThrew && sCn.Broken == null && lost.Count > 0 && (sCn.AllCovered(lost) || CnSureNow()))', 'if (sCn.AllWarned(lost)) { sCnGo = true; sCnCopy = false; sCnLostNow = lost; }', 'else if (sHhbGame) { sCnWarn = lost; sCnCopy = true; }', 'if (names.Length == 0 || travel || sCnGo) HeldSaveEnd();')],
  ['every save starts without going on', ds.includes('sCnGo = false; sCnGoRes = 0; sCnWarn = null;') && sb.includes('? "?" : null; sCnCopy = sCnGo = false; sCnWarn = null;')],
  ['warned only after the player was told of a standing copy', ds.split('sCn.Warn(').length === 2 && inOrder(between(ds, 'static bool DsRefuse('), 'else SgNotice(DsRefuseText(names, false));', 'if (sCnWarn != null && sCnAsk) sCn.Warn(sCnWarn);')],
  ['going on is not refused and runs through GoRun', sb.includes('if (noSim != null && !copy && !go && DsRefuse(') && sb.includes('if (go) ea = delegate { int res = 0; try { return sCn.GoRun(sCnLostNow, sCnName, CnCarry(), delegate { return linked(); }, out res); } finally { sCnGoRes = res; } };')],
  ['no copy on the go-on write: told, not written again', sb.includes('else if (sCnGoRes == -1) { carried = 0; DsRefuse(false, noSim); }')],
  ['test faults inert until armed, ended by any other op', ds.includes('static bool sRpNoRepair, sRpNoCopy;') && ds.includes('if (!sRpNoCopy) return CloudedIc.Carry;') && ds.includes('sRpTest = sRpNoRepair = sRpNoCopy = false;')],
  ['every write, the copy too, puts a watched link back first, then logs a Sim left without one', sb.includes('SaveBarrierCore.Write raw = write, ea = delegate { return DsWriteLinked(raw); };') && link.split('DsWatchTick(').length === 2 && inOrder(link, 'try { DsWatchTick(false); } catch', 'uint r = write();', 'try { foreach (SimDescription d in sDsWatch.Keys) if (d.CreatedSim == null)', 'return r;')],
  ['a waiting repair refuses; no wait on a travel save or with no old save', repair.includes('bool wait = sHhbGame && !(sCn.CopyIs(sCnName) && !sCn.HasCopy);') && /"no copy of the old save yet" : [^;]*\);\s*return false;/.test(repair)],
  ['every save starts with nobody waiting, and a waiting repair asks for the copy', inOrder(between(ds, 'static string DsBeforeSave('), 'sRpNames = ""; sRpWait.Clear();', 'CnOn()) sCnCopy = CnPlan(', 'if (sRpWait.Count > 0 && CnSureNow()) sCnCopy = true;')],
  ['the repair text before the household one', inOrder(between(ds, 'static string DsRefuseText('), 'ClearNpcCore.RepairText(sRpNames, sCnAsk && sCn.HasCopy, sRpWait.Count == sCnNamed, CnFileThere());', 'if (sHhbNames.Length > 0) return')],
  ['a household body: two tries, then the repair', ds.includes('if (!DsMake(d, 1) && !DsMake(d, 2, out at, out haveAt)) DsRepair(d, at, haveAt); }')],
  ['a switched-to member: repaired only behind the switch and only when a make is due', inOrder(ds, 'if (ShortcutOn("repairlostsim")) lost.RemoveAll(', 'if (DsHhClaim(r, act) != UD.kHhMake) return false;', 'return (DsMake(r.D, 2, out at, out haveAt) || DsRepair(r.D, at, haveAt)) && DsHhClaim(r, act) == UD.kHhNone;')],
  ['the save name is read for the repair too', sb.includes('if (CnOn() || HhbOn() || ShortcutOn("repairlostsim")) sCnAttempt++;') && cn.includes('sCnAsked = info.ID ?? "";')],
  ['a destroy that throws still drops the link', repair.includes('finally { d.CreatedSim = cut ? null : before; }')],
  ['repairlostsim is ON by default, tunable XML too', src('Instantiator.cs').includes('kRepairLostSim = true;') && readFileSync(join(ROOT, 'tools', 'setup', 'build-fixes.ts'), 'utf8').includes('<kRepairLostSim value="True" />')],
  ['a new Sim that EA destroys again stays our claim', ds.includes('if (had == null || DsHasSim(d) || sDs.ContainsKey(d.SimDescriptionId)) return;') && between(ds, 'static bool DsBuild(', 'static void DsWatchTick(').includes('DsKeep(d, had);')],
  ['the return keeps it too', inOrder(src('DesimReturn.cs'), 'DsRec had = DsRecOf(id);', 'sim = UdRsInstantiate(d, home);', 'DsKeep(d, had);', 'if (sim == null || DsDoomed(d)) return DrFail(')],
  ['the creation hook keeps it for every Instantiate, a throw too', inOrder(between(src('UnloadDesim.cs'), 'public Sim PosHook(', 'public Sim PosOrig('), 'int claim = DsHold(', 'try { s = PosOrig(', 'DsBuilt(', 'finally { sDsMaking--; DsRelease((SimDescription)(object)this, claim); }') && inOrder(between(ds, 'static void DsRelease(', 'static void DsReset('), 'had.Key != d.SimDescriptionId', 'DsKeep(d, had.Value);')],
  ['a destroyed new Sim gets no items or car and keeps its fail count', inOrder(between(src('UnloadDesim.cs'), 'public Sim PosHook(', 'public Sim PosOrig('), 'sDsMaking++;', 'if (s != null && !DsHasSim((SimDescription)(object)this)) had = true;', 'sCn.Good(', 'if (s != null && !had) DvGrant(', 'UdRestore(s);', 'UdCarBack(')],
  ['no success is told from inside an Instantiate', ds.includes('if (d != null && sDsMaking == 0 && !DsFades(d)) sCn.Good(d.SimDescriptionId);')],
  ['the refuse line names the save', cn.includes('" save=" + (sCnName ?? "?")')],
  ['test: the lost Sim stays lost on the return path', src('UnloadDesim.cs').includes('if (sRpNoRepair && d.SimDescriptionId == sRpTestId) return null;')],
  ['the switch is in the take row', src('FarTake.cs').includes('repairlostsim')],
  ['only a save of the player, not its rewrite, and only with the switch', ds.includes('if (!travel && kind == CloudedSaveGuardCore.kGame && !sCarryRedo && CnOn()) sCnCopy = CnPlan(')],
  ['every save starts without a copy', ds.indexOf('sCnCopy = sCnAsk = sCnOver = false;') > ds.indexOf('static string DsBeforeSave(') && ds.indexOf('sCnCopy = sCnAsk = sCnOver = false;') < ds.indexOf('CnPlan(')],
  ['a check that threw copies nothing', sb.includes('noSim = DsCheckThrew("DsBeforeSave", x, false) ? "?" : null; sCnCopy = sCnGo = false;')],
  ['copy step after the guards, never SgKeepWrite', /if \(copy\) write = delegate \{ asked = true; if \(!CbLive\(\)\) return 11; RsSaveCheck\(\); return SgAskTell\(CslSaveRefuse\([^)]*\) \| SgRefuse\([^)]*\) \| BuSaveRefuse\([^)]*\)\) \? 11 : CnCopy\(ea\); \};/.test(sb)],
  ['the refusal is not written again', /if \(copy\)\s*\{\s*carried = 0;/.test(sb) && sb.indexOf('carried = 0;   //') > sb.indexOf('carried = sCarry.Count;')],
  ['scope: household, selected, unknown', cn.includes('DsScope(d) || PlayerDescRead(d) || (sel != null && sel.SimDescription == d) ? CN.kPlayer : CN.kNpc')],
  ['after a broken clear every save EA can refuse is refused', ds.includes('if (sCn.Broken != null && !(travel || sSgMove || kind == CloudedSaveGuardCore.kHold)) return "?";')],
  ['no kill found: no clear', cn.includes('sCn.Plan(CnKill() != null && !ShortcutOn("repairlostsim"), true,') && cn.includes('CnKill() == null ? (CN.Step)null')],
  ['the kill only inside the checked clear', cn.split('CnKillOne(').length === 3 && cn.split('CnKill()(').length === 2],
  ['every kill goes through the check of all', cn.split('sCn.Clear(').length === 2 && cn.indexOf('CN.ClearAll(lost,') > 0 && cn.indexOf('CN.ClearAll(lost,') < cn.indexOf('sCn.Clear(')],
  ['cleared before the names are joined', ds.indexOf('CnPlan(hh') < ds.indexOf('foreach (ulong id in n.Lost) if (!hhLost.Contains(id)) DsAddName(')],
  ['a make counts only with its lot in, read right before EA\'s call', ds.includes('real = CnReal(d, at); if (!DsTestFails(d)) d.Instantiate(at); }') && ds.includes('sCn.Tried(d.SimDescriptionId, ClearNpcCore.kMakeFailed, real);')],
  ['a failed make: body, other build, home and spot are read', /try \{ return CN\.RealMake\(d\.CreatedSim != null, sFi\.Building\(d\.SimDescriptionId\), CnHomeIn\(d\), CbOut\(LotManager\.GetLotAtPoint\(at\)\)\); \}\s*catch \(Exception\) \{ return false; \}/.test(cn)],
  ['a failed read is real only with its lot in, no body and no other build, a throw is not', /static bool CnRealRead\(SimDescription d\)\s*\{\s*try \{ return d\.CreatedSim == null && !sFi\.Building\(d\.SimDescriptionId\) && CnHomeIn\(d\) == null; \}\s*catch \(Exception\) \{ return false; \}/.test(cn) && cn.includes('sCn.Tried(id, w, CnRealRead(d));') && cn.split('sCn.Tried(').length === 2],
  ['who stays behind: every other member, as EA counts them', /if \(m != d\) rest\.Add\(new CN\.Member\(m\.IsPet, m\.TeenOrAbove, !m\.IsDead \|\| m\.IsPlayableGhost, sCnLost\.Contains\(m\.SimDescriptionId\)\)\);\s*return CN\.Abandons\(h\.LotHome == null, h\.IsPetHousehold, rest\);/.test(cn)],
  ['a lot that is out comes in, then the try is made again', ds.includes('if (!DsMake(d, attempt, out at, out haveAt) && !(CnPageIn(d) && DsMake(d, attempt, out at, out haveAt))')],
  ['every save counts its own tries', ds.indexOf('sCn.Begin();') > ds.indexOf('static string DsBeforeSave(') && ds.indexOf('sCn.Begin();') < ds.indexOf('UD.SaveMake(')],
  ['the check never pages in', cn.split('CbFirst(').length === 2 && /static bool CnPageIn\([^]*?CbFirst\(/.test(cn) && cn.includes('string no = CnHomeIn(d) ?? CN.Needed(sHeldScanned, sHeldNeeded.ContainsKey(d.SimDescriptionId));')],
  ['the scan counts as complete only at its end, with every field found', /sHeldNeeded\.Clear\(\);\s*sHeldScanned = false;/.test(hr) && /\}\s*sHeldScanned = sPregDad != null && sPregCheckDad != null && Household\.sHouseholdList != null && sOwnerOwner != null && sOwnerThief != null;[^\n]*\n\s*\}\s*catch/.test(hr)],
  ['as many tries as the save makes', /kSaveTries = 3;/.test(src('UnloadDesimCore.cs')) && /kTries = 3;/.test(src('ClearNpcCore.cs'))],
  ['announced only after the dialog that says so was shown; else the same words as a notice, without the promise', /bool ask = !sLsFault\.Fault && sLsRefused == null && sCn\.Broken == null && sHhbNames\.Length == 0 && sCnAsk && !ShortcutOn\("repairlostsim"\);\s*bool shown = false;\s*int saves = SaveRun\.Saves;\s*try\s*\{\s*if \(ModalDialog\.EnableModalDialogs\)[^\n]*\s*\{\s*using \(SaveRun\.Yield\(\)\) SimpleMessageDialog\.Show\("Save not written", DsRefuseText\(names, ask\), ModalDialog\.PauseMode\.PauseSimulator\);[^\n]*\s*shown = true;\s*\}\s*\}\s*catch [^\n]*\s*if \(shown\) \{ if \(ask && saves == SaveRun\.Saves\) sCn\.Tell\(\); \}[^\n]*\s*else SgNotice\(DsRefuseText\(names, false\)\);/.test(ds) && ds.split('sCn.Tell(').length === 2],
  ['over the cap: its own text, after the household one', /sCn\.Note\(sCnAttempt, lost, why\);\s*sCnOver = sCn\.Over && !ShortcutOn\("repairlostsim"\);/.test(cn) && /if \(sHhbNames\.Length > 0\) return [^\n]*\s*return sCn\.RefuseText\(sCnOver, sCnNamed, names, ask, CnOn\(\)\);/.test(ds)],
  ['the number is that of the names: household and NPC, each once, before any clear', ds.includes('sCnNamed = hhLost.Count + n.Lost.FindAll(delegate(ulong id) { return !hhLost.Contains(id); }).Count;') && ds.indexOf('sCnNamed = ') < ds.indexOf('CnPlan(hh')],
  ['a copy-only save that was written tells the player', /if \(copy\)\s*\{\s*carried = 0;[^\n]*\n\s*if \(r == 0\) SgNotice\(ClearNpcCore\.WroteText\(noSim\)\);[^\n]*\n\s*if \(r != 0 && asked\) DsRefuse\(false, noSim\);/.test(sb)],
  ['edit town blocks the clear', /static string CnBlock\(SimDescription d\)\s*\{[^\n]*\n(\s*\/\/[^\n]*\n)?\s*if \(GameStates\.IsEditTownState\) return "edit town";/.test(cn)],
  ['a relationship without the other Sim blocks the clear', /foreach \(Relationship rel in Relationship\.GetRelationships\(d\)\)\s*if \(rel != null && rel\.GetOtherSimDescription\(d\) == null\) return "relationship without a Sim";/.test(cn)],
  ['the copy is asked for before a clear, and before a household reset', cn.includes('sCn.Recheck(sCn.Plan(CnKill() != null && !ShortcutOn("repairlostsim"), true,') && ds.includes('(sCn.CoveredStill(id, CloudedIc.Carry) || CnSureNow() && sCn.CopyIs(sCnName) && sCn.Recheck(ClearNpcCore.kClear, CloudedIc.Carry) == ClearNpcCore.kClear); };')],
  ['the repair only after the normal tries, behind its switch', ds.split('DsRepair(').length === 5 && inOrder(ds.slice(ds.indexOf('UD.SaveTry make = delegate')), '!(CnPageIn(d) && DsMake(', '&& !(attempt == 2 && DsRepair(d, at, haveAt))) return false;') && ds.includes('if (!ShortcutOn("repairlostsim")) return false;')],
  ['a destroyed body is cleaned up through its proxy before the build', inOrder(repair, 'cut = true;', 'before.Proxy.Dispose(); else before.Dispose();', 'd.CreatedSim = null;', 'd.Instantiate(at);', 'd.Instantiate(at, k);')],
  ['every build of a save goes through DsBuild, only the tick makes one itself', (ds.match(/\.Instantiate\(/g) ?? []).length === 6 && (ds.match(/DsBuild\(d, [^\n]*\.Instantiate\(/g) ?? []).length === 5],
  ['no sleep where it aborts the game', ds.split('Simulator.Sleep(0)').length === 4 && ds.includes('if (CanYield()) using (SaveRun.Yield()) Simulator.Sleep(0);') && ds.includes('if (!CanYield()) break; using (SaveRun.Yield()) Simulator.Sleep(0);') && ds.includes('if (!CanYield()) return false; using (SaveRun.Yield()) Simulator.Sleep(0);')],
  ['a watched link is put back right before the write, and before the take-back reads it', sb.includes('DsWatchTick(false); ms = ') && /static void DsResumeTick\(\)\s*\{\s*DsWatchTick\(/.test(ds)],
  ['every save starts with no failed build; a flush that left some counts as one', inOrder(ds.slice(ds.indexOf('static string DsBeforeSave(')), 'sDsBuilds.Late = false;', 'sFt4.Errors++; sDsBuilds.Late = true;', 'if (placeholders > 0) sDsBuilds.Late = true;', 'DsHouseholdSave(true, ref names)')],
  ['its description is never taken from it, and an undo never links it again', !ds.includes('mSimDescription') && repair.includes('d.CreatedSim = cut ? null : before;')],
  ['a name that throws never stops a save step', ds.split('.FullName').length === 2],
  ['no throw of the repair is swallowed without a line', !repair.includes('catch (Exception) {')],
  ['a repair spot is never on a clouded lot', ds.includes('if (lot == null || CbOut(lot)) return false;') && /what \+= " spot";\s*\}\s*if \(CbOut\(LotManager\.GetLotAtPoint\(at\)\)\) \{[^\n]*return false; \}/.test(repair) && inOrder(repair, 'if (!haveAt)', 'if (CbOut(LotManager.GetLotAtPoint(at)))', 'before.Proxy.Dispose()')],
  ['the whole repair, its spot too, runs with our yields off', inOrder(repair, 'sNoYield++;', 'if (!haveAt)', 'finally { sNoYield--; }')],
  ['every Sim but a never-played NPC waits for a confirmed copy, then only one with no working body is touched', inOrder(repair, 'if (!ShortcutOn("repairlostsim")) return false;', 'ClearNpcCore.NeedsCopy(', '&& !(sHhbGame && (sCn.CoveredStill(d.SimDescriptionId, CloudedIc.Carry) || CnSureNow() && sCn.CopyThere(sCnName, CloudedIc.Carry))))', 'if (!ClearNpcCore.NoBody(delegate { return DsHasSim(d); }, threw)) return false;', 'ClearNpcCore.Repair(')],
  ['the save stamp: another clock must get a no, and an unsent line counts as a yes', ph.includes('bool other = !now || !DiagLine("played: sealis " + (SimClock.CurrentTicks + 1)) || DiagSend(6, 0);') && ph.includes('ClearNpcCore.Stamped(now, other)')],
  ['a travel world is told apart from a new town', ph.includes('ClearNpcCore.Complete(mark, GameStates.IsNewGame, GameStates.IsTravelling, ')],
  ['on', src('Instantiator.cs').includes('public static bool kClearLostNpc = true;')],
];
};
// every one of these has to break a check above
const mutants: [string, string, string, string][] = [
  ['barrier writes without the put-back', 'CloudedSaveBarrier.cs', 'return DsWriteLinked(raw);', 'return raw();'],
  ['put-back after the write', 'DesimSave.cs', 'uint r = write();', 'uint r = write(); DsWatchTick(false);'],
  ['goes on although who is lost is unknown', 'DesimSave.cs', 'if (!hhThrew && ', 'if ('],
  ['lost household Sim not counted', 'DesimSave.cs', 'if (!lost.Contains(id)) lost.Add(id);', ';'],
  ['two copies in one go-on', 'DesimSave.cs', 'sCnGo = true; sCnCopy = false;', 'sCnGo = true;'],
  ['covered household repair waits again', 'DesimSave.cs', '(sCn.CoveredStill(d.SimDescriptionId, CloudedIc.Carry) || ', '('],
  ['covered household reset waits again', 'DesimSave.cs', '(sCn.CoveredStill(id, CloudedIc.Carry) || ', '('],
  ['never refused first', 'DesimSave.cs', 'if (sCn.AllWarned(lost)) {', 'if (true) {'],
  ['warned without a copy', 'DesimSave.cs', 'if (sCnWarn != null && sCnAsk)', 'if (sCnWarn != null)'],
  ['going on is refused', 'CloudedSaveBarrier.cs', '!copy && !go && DsRefuse(', '!copy && DsRefuse('],
  ['written without GoRun', 'CloudedSaveBarrier.cs', 'if (go) ea = delegate', 'if (false) ea = delegate'],
  ['claim dropped for a destroyed build', 'DesimSave.cs', 'DsKeep(d, had);', ''],
  ['claim dropped for a destroyed return', 'DesimReturn.cs', 'DsKeep(d, had);', ''],
  ['items and car handed to a destroyed Sim', 'UnloadDesim.cs', 'DsHasSim((SimDescription)(object)this)) had = true;', 'DsHasSim((SimDescription)(object)this)) { }'],
  ['fail count wiped inside the creation', 'DesimSave.cs', 'sDsMaking == 0 && ', ''],
  ['claim dropped by the creation hook', 'UnloadDesim.cs', 'DsRelease((SimDescription)(object)this, claim);', ''],
  ['a kept claim over a Sim with a body', 'DesimSave.cs', 'had == null || DsHasSim(d) ||', 'had == null ||'],
  ['a doomed return counts as made', 'DesimReturn.cs', 'sim == null || DsDoomed(d)', 'sim == null'],
  ['no save name in the line', 'ClearNpc.cs', ' + " save=" + (sCnName ?? "?")', ''],
  ['failed copy silent', 'CloudedSaveBarrier.cs', 'else if (sCnGoRes == -1)', 'else if (false)'],
  ['go-on kept over a thrown check', 'CloudedSaveBarrier.cs', 'sCnCopy = sCnGo = false;', 'sCnCopy = false;'],
  ['no put-back', 'DesimSave.cs', 'try { DsWatchTick(false); } catch', 'try { } catch'],
  ['lost link not logged', 'DesimSave.cs', 'sDsWatch.Keys) if (d.CreatedSim == null)', 'sDsWatch.Keys) if (false)'],
  ['repair without a copy', 'DesimSave.cs', '&& !(sHhbGame && (sCn.CoveredStill(d.SimDescriptionId, CloudedIc.Carry) || CnSureNow() && sCn.CopyThere(sCnName, CloudedIc.Carry))))', '&& false)'],
  ['waits on a travel save', 'DesimSave.cs', 'bool wait = sHhbGame && ', 'bool wait = '],
  ['waiting list kept over saves', 'DesimSave.cs', 'sRpNames = ""; sRpWait.Clear();', ''],
  ['copy never asked', 'DesimSave.cs', 'if (sRpWait.Count > 0 && CnSureNow()) sCnCopy = true;', ''],
  ['promise although others are lost', 'DesimSave.cs', 'sRpWait.Count == sCnNamed', 'true'],
  ['no repair for the household', 'DesimSave.cs', 'out at, out haveAt)) DsRepair(d, at, haveAt); }', 'out at, out haveAt)) { } }'],
  ['switched-to repair without the switch', 'DesimSave.cs', 'if (ShortcutOn("repairlostsim")) lost.RemoveAll(', 'lost.RemoveAll('],
  ['switched-to repair of anyone', 'DesimSave.cs', 'if (DsHhClaim(r, act) != UD.kHhMake) return false;', ''],
  ['no save name', 'CloudedSaveBarrier.cs', ' || ShortcutOn("repairlostsim")) sCnAttempt++', ') sCnAttempt++'],
  ['a broken Sim is removed', 'ClearNpc.cs', 'CnKill() != null && !ShortcutOn("repairlostsim")', 'CnKill() != null'],
  ['repair before the page-in retry', 'DesimSave.cs', '&& !(attempt == 2 && DsRepair(d, at, haveAt))) return false;', ') return false;'],
  ['repair spot on a clouded lot', 'DesimSave.cs', 'if (lot == null || CbOut(lot)) return false;', 'if (lot == null) return false;'],
  ['disposed body linked again', 'DesimSave.cs', 'finally { d.CreatedSim = cut ? null : before; }', 'finally { d.CreatedSim = before; }'],
  ['switch not in the take row', 'FarTake.cs', 'repairlostsim', 'x'],
  ['a name that can throw', 'DesimSave.cs', 'static void DsAddName(ref string names, SimDescription d) { names += (names.Length > 0 ? ", " : "") + DsName(d); }', 'static void DsAddName(ref string names, SimDescription d) { names += d.FullName; }'],
];
const shape = shapes();
const bad = shape.filter(([, ok]) => !ok);
for (const [n] of bad) console.log('FAIL source shape: ' + n);
console.log(`clearnpc source shape: ${shape.length - bad.length}/${shape.length}`);
let killed = 0;
for (const [n, f, a, b] of mutants) {
  const t = readFileSync(join(ROOT, 'mods', 'ts3fixes', 'src', f), 'utf8');
  if (t.includes(a) && shapes({ [f]: t.replaceAll(a, b) }).some(([, ok]) => !ok)) killed++; else console.log('FAIL mutant lives: ' + n);
}
console.log(`clearnpc wiring mutations killed ${killed}/${mutants.length}`);
if (bad.length || killed < mutants.length) process.exit(1);
