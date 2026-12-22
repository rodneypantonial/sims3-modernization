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
const src = (f: string) => readFileSync(join(ROOT, 'mods', 'ts3fixes', 'src', f), 'utf8');
const sb = src('CloudedSaveBarrier.cs'), ds = src('DesimSave.cs'), cn = src('ClearNpc.cs');
const shape: [string, boolean][] = [
  ['only a save of the player, not its rewrite, and only with the switch', ds.includes('if (!travel && kind == CloudedSaveGuardCore.kGame && !sCarryRedo && CnOn()) sCnCopy = CnPlan(')],
  ['every save starts without a copy', ds.indexOf('sCnCopy = sCnAsk = false;') > ds.indexOf('static string DsBeforeSave(') && ds.indexOf('sCnCopy = sCnAsk = false;') < ds.indexOf('CnPlan(')],
  ['a check that threw copies nothing', sb.includes('noSim = "?"; sCnCopy = false;')],
  ['copy step after the guards, never SgKeepWrite', /if \(copy\) write = delegate \{ asked = true; if \(!CbLive\(\)\) return 11; RsSaveCheck\(\); return CslSaveRefuse\([^)]*\) \| SgRefuse\([^)]*\) \? 11 : CnCopy\(ea\); \};/.test(sb)],
  ['the refusal is not written again', /if \(copy\)\s*\{\s*carried = 0;/.test(sb) && sb.indexOf('carried = 0;   //') > sb.indexOf('carried = sCarry.Count;')],
  ['scope: household, selected, unknown', cn.includes('DsScope(d) || PlayerDescRead(d) || (sel != null && sel.SimDescription == d) ? CN.kPlayer : CN.kNpc')],
  ['after a broken clear every save EA can refuse is refused', ds.includes('if (sCn.Broken != null && !(travel || sSgMove || kind == CloudedSaveGuardCore.kHold)) return "?";')],
  ['no kill found: no clear', cn.includes('sCn.Plan(CnKill() != null, true,') && cn.includes('CnKill() == null ? (CN.Step)null')],
  ['the kill only inside the checked clear', cn.split('CnKillOne(').length === 3 && cn.split('CnKill()(').length === 2],
  ['cleared before the names are joined', ds.indexOf('CnPlan(hh') < ds.indexOf('foreach (ulong id in n.Lost)')],
  ['on', src('Instantiator.cs').includes('public static bool kClearLostNpc = true;')],
];
const bad = shape.filter(([, ok]) => !ok);
for (const [n] of bad) console.log('FAIL source shape: ' + n);
console.log(`clearnpc source shape: ${shape.length - bad.length}/${shape.length}`);
if (bad.length) process.exit(1);
