// Offline test of the PwNat icalls (native/ts3native/clouded-pw-ic.inl), their row (clouded-pw-row.inl) and of "switch cloudedownpage at 0 reaches none of them".
//   node tools/selftest/pwnatbodies/run.ts [--mutate]
import { execFileSync, spawnSync } from 'node:child_process';
import { copyFileSync, mkdirSync, readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const OUT = join(ROOT, 'build', 'selftest', 'pwnatbodies');
const NAT = join(ROOT, 'native', 'ts3native');
const SRCDIR = join(ROOT, 'mods', 'ts3fixes', 'src');
const lf = (p: string) => readFileSync(p, 'utf8').replace(/\r\n/g, '\n');

// ---- the switch ----
const cs = new Map(readdirSync(SRCDIR).filter((f) => f.endsWith('.cs')).map((f) => [f, lf(join(SRCDIR, f)).replace(/\/\/.*/g, '')]));
export function switchProblems(src: Map<string, string>, cpp: string): string[] {
  const bad: string[] = [];
  const only = (re: RegExp, file: string) => { for (const [f, s] of src) if (f !== file && re.test(s)) bad.push(`${re.source} used in ${f}`); };
  only(/CloudedIc\.Pw/, 'CloudedPwNat.cs');
  only(/\bPwNat\.(Open|Start|Slice|Abort|TaskCtx|Hand|Seal)\b/, 'CloudedPwAdapter.cs');
  only(/\bPwDoorsNat\.Take\b/, 'CloudedPwAdapter.cs');
  only(/\bPwPackNat\.(Post|Poll|Row|Cancel)\b/, 'CloudedPwAdapter.cs');
  const all = [...src.values()].join('\n');
  const natSrc = src.get('CloudedPwNat.cs') ?? '', natAd = src.get('CloudedPwAdapter.cs') ?? '';
  if (!natSrc.includes('bool Ready() { return CloudedIc.Version() >= kIc && CloudedIc.Mark(28, 0, 0, 0, 0, 0, 0) == 0x50575348; }')) bad.push('PwNat.Ready does not ask for the version, then op 28');
  if (!natSrc.includes('bool Ready() { return PwNat.Ready(); }')) bad.push('PwPackNat.Ready does not ask PwNat');
  if (!natAd.includes('(on ? " native=" + (PwNat.Ready()')) bad.push('PwOn asks native with the switch at 0');
  if (!/if \(why == null && PwOn\(\) && !\(rkKept != null \|\| RkOn\(id\) \|\| rkDrop\.Exists\(RcIsHull\)\)\)[\s\S]{0,2000}?PwBegin\(/.test(src.get('CloudedRecloud.cs') ?? '')) bad.push('PwBegin is not behind PwOn');
  if ((all.match(/\bPwBegin\(/g) ?? []).length !== 2) bad.push('PwBegin has another caller');
  // two makers: PwBegin (behind PwOn) and the shadow run (behind PwShadowOn, its PwPlay inside PwShadow)
  if ((all.match(/\bnew Pw(Port|Play|Shadow)\(/g) ?? []).length !== 5) bad.push('PwPort, PwPlay or PwShadow is made elsewhere');
  if ((all.match(/\bPwShadowRun\(/g) ?? []).length !== 2 || !/if \(PwShadowOn\(\)\) \{ PwShadowRun\(/.test(src.get('CloudedRecloud.cs') ?? '')) bad.push('PwShadowRun is not behind PwShadowOn');
  if (!(src.get('CloudedPwAdapter.cs') ?? '').includes('if (!ShortcutOn("cloudedownpageshadow")) return false;')) bad.push('PwShadowOn does not ask its switch');
  for (const n of ['TaskCtx', 'Open', 'Start', 'Slice', 'Abort', 'Hand', 'Seal', 'Post', 'Poll', 'Row', 'Cancel'])
    if ((cpp.match(new RegExp(`ClIcPw${n}\\b`, 'g')) ?? []).length !== 1) bad.push(`ClIcPw${n}: more in clouded.cpp than its registration`);
  return bad;
}
const view = cs;
const problems = switchProblems(view, lf(join(NAT, 'clouded.cpp')));
for (const p of problems) console.log(`FAIL switch: ${p}`);
let bad = problems.length ? 1 : 0;

// ---- the icalls ----
mkdirSync(OUT, { recursive: true });
const vs = execFileSync(join(process.env['ProgramFiles(x86)']!, 'Microsoft Visual Studio/Installer/vswhere.exe'),
  ['-latest', '-products', '*', '-requires', 'Microsoft.VisualStudio.Component.VC.Tools.x86.x64', '-property', 'installationPath'], { encoding: 'utf8', windowsHide: true }).trim();
type Mut = [string, string, string];
// one test file over one .inl: the source as it is, then (with --mutate) every mutant must fail a CHECK
function unit(test: string, inl: string, muts: Mut[]) {
  copyFileSync(join(import.meta.dirname, test), join(OUT, test));
  writeFileSync(join(OUT, 'b.cmd'), `@call "${vs}\\VC\\Auxiliary\\Build\\vcvars32.bat" >nul 2>nul\r\n@cd /d "%~dp0"\r\n@cl /nologo /O2 /MT /EHa- /W4 /WX /wd4505 /wd4100 /wd4127 /Fet.exe ${test}\r\n`);
  const SRC = lf(join(NAT, inl));
  const run = (src: string) => {
    writeFileSync(join(OUT, inl), src);
    const b = spawnSync('cmd.exe', ['/d', '/c', join(OUT, 'b.cmd')], { encoding: 'utf8', windowsHide: true, timeout: 300e3 });
    if (b.status !== 0) return { built: false, rc: -1, text: b.stdout };
    const r = spawnSync(join(OUT, 't.exe'), [], { encoding: 'utf8', windowsHide: true, timeout: 60e3 });
    return { built: true, rc: r.status, text: r.stdout };
  };
  const base = run(SRC);
  console.log(base.text.trim().slice(0, 3000));
  if (base.rc !== 0) { bad = 1; return; }
  if (!process.argv.includes('--mutate')) return;
  for (const [name, from, to] of muts) {
    total++;
    const hit = SRC.includes(from), r = run(SRC.replace(from, () => to));
    if (hit && r.built && r.rc !== 0 && r.text.includes('FAIL line')) { killed++; continue; }
    bad++;
    console.log(`${!hit ? 'BAD PATTERN' : !r.built ? 'DOES NOT BUILD' : `SURVIVED rc=${r.rc}`}: ${name}`);
  }
}
let killed = 0, total = 0;
const icMuts: Mut[] = [
  ['any thread', '*(const DWORD*)(uintptr_t)PW_SIM_TID == GetCurrentThreadId()', 'true'],
  ['task asked when not live', 'if (!g_clLive || !ids || !PwIcOnSim()) return -1;', 'if (!ids || !PwIcOnSim()) return -1;'],
  ['task count wrong', '*(const uint32_t*)((const u8*)ids + 8));', '1);'],
  ['task elements off', 'PwNatTaskCtx((const uint64_t*)((const u8*)ids + 16)', 'PwNatTaskCtx((const uint64_t*)((const u8*)ids + 8)'],
  ['a task fault means none', '__except (EXCEPTION_EXECUTE_HANDLER) { return -1; }', '__except (EXCEPTION_EXECUTE_HANDLER) { return 0; }'],
  ['open swaps the id halves', 'ClU(lo, hi)', 'ClU(hi, lo)'],
  ['open keeps old progress', 'if (!rc) memset', 'if (rc) memset'],
  ['start without open', '|| !PwNatOpenNow()) return kPwNatState;\n    __try {\n        const int n', ') return kPwNatState;\n    __try {\n        const int n'],
  ['start keeps the managed array', 'g_pwIcIds, (uint32_t)n)', '(const uint64_t*)((const u8*)ids + 16), (uint32_t)n)'],
  ['start success reads as a failure', 'return rc == 1 ? 0 : rc;', 'return rc;'],
  ['too many ids accepted', '|| n > PW_IC_IDS', ''],
  ['slice without open', 'if (!g_clLive || !PwIcOnSim() || !PwNatOpenNow()) return kPwNatState;', 'if (!g_clLive || !PwIcOnSim()) return kPwNatState;'],
  ['budget not clamped', 'budgetUs > 1000000 ? 1000000u : ', ''],
  ['abort keeps the progress', 'if (PwIcOnSim()) memset', 'if (false) memset'],
  ['second hand-over', '|| g_pwIcTake || g_pwSess.stage) return 0;', ') return 0;'],
  ['short doors taken', '== 24);', '!= 0);'],
  ['refused hand-over keeps the session', '    PwNatAbort();\n    return 0;', '    return 0;'],
  ['seal of another take', '!take || (uint32_t)take != g_pwIcTake) return kPwNatState;\n    __try {\n        if (g_pwSess', '!take) return kPwNatState;\n    __try {\n        if (g_pwSess'],
  ['double seal posts', 'if (g_pwSess.stage >= 2) return 0;', ''],
  ['post before the seal', '|| g_pwSess.stage != 2) return 0;', ') return 0;'],
  ['poll before the post', 'if (g_pwSess.stage != 3) return kPwNatState;', ''],
  ['pending reads as done', 'if (rc) return rc == 1 ? 0 : rc;', 'if (rc < 0) return rc;'],
  ['row before poll', '(uint32_t)take != g_pwIcDone) return 0;', '(uint32_t)take != g_pwIcTake) return 0;'],
  ['row twice', '        g_pwIcTake = g_pwIcDone = 0;\n        return 1;', '        return 1;'],
  ['cancel leaves the session', 'PwNatAbort(), g_pwIcTake', 'g_pwIcTake'],
  ['cancel leaves the slot', '        PwPackCancel((uint32_t)take);\n', ''],
  ['abort keeps the take', 'if (PwIcOnSim()) memset(&g_pwIcNat, 0, sizeof g_pwIcNat), g_pwIcTake = g_pwIcDone = 0;', 'if (PwIcOnSim()) memset(&g_pwIcNat, 0, sizeof g_pwIcNat);'],
];
const rowMuts: Mut[] = [
  ['set full', 'if (g_clSetN >= CL_MAX) return false;', ''],
  ['second row of a lot', 'if (g_clSet[i].id == id) return false;', 'if (false) return false;'],
  ['kept objects pass', 'if (ClRckCount(id) || ClOmitCount(id))', 'if (ClOmitCount(id))'],
  ['omitted objects pass', 'if (ClRckCount(id) || ClOmitCount(id))', 'if (ClRckCount(id))'],
  ['row before the page is in place', 's && s->state == PW_DONE && ', 's && '],
  ['row of another lot', ' && s->job.lotId == id', ''],
  ['publish without the row', '|| !PwPackRow(take, false, &g_clSet[g_clSetN])', ''],
  ['row keeps', 'PwPackRow(take, false,', 'PwPackRow(take, true,'],
  ['no publish', 'ClRowPublish(page, h);', '(void)page, h = ClPageHdr();'],
  ['shadow reads the live page', 'if (g_pwEa.eaPage[0]) m.dir', 'if (false) m.dir'],
  ['old doors stay', 'g_pwDoorsLot = 0;', ''],
  ['doors not copied', 'memcpy(g_pwDoors, doors, sizeof g_pwDoors), ', ''],
  ['no objects accepted', 'n <= 0 ||', 'n < 0 ||'],
  ['cut list accepted', '|| n > (int)CL_IDS_MAX', ''],
  ['no folder accepted', 'if (!ClDir(dir)) return false;', 'ClDir(dir);'],
];
// LtFind and its codes as lotfd.cpp has them
const LOTFD = lf(join(NAT, 'lotfd.cpp'));
writeFileSync(join(OUT, 'ltfind.inl'), LOTFD.match(/^enum \{ LT_OK.*$/m)![0] + '\n' + LOTFD.match(/^static int LtFind\([^]*?^\}$/m)![0] + '\n');
const doorMuts: Mut[] = [
  ['retail answers', 'TS3A_PICK(true, true, false)', 'TS3A_PICK(false, true, false)'],
  ['not live', '!g_clLive || ', ''],
  ['any thread', ' || !PwIcOnSim()) return kPwDoorOff;', ') return kPwDoorOff;'],
  ['short array', '!= 24) return kPwDoorOff;', '== 0) return kPwDoorOff;'],
  ['no planner flag', 'rw[0x974] ? ', 'true ? '],
  ['no entry means no doors', '|| !e) return kPwDoorEntry;', ') return kPwDoorEntry;\n    if (!e) return rec[0] = 5, rec[1] = 2, rec[2] = rec[3] = rec[4] = rec[5] = 0, 1;'],
  ['version 3 read', '*(const DWORD*)(e + 0x20) || ', ''],
  ['edit under way read', ' || e[0x8D]', ''],
  ['ragged vector', '((end - begin) & 3) || ', ''],
  ['odd vector', '(begin & 3) || ', ''],
  ['endless vector', 'n > PW_DOOR_PORTALS || ', ''],
  ['null vector', ' || (n && !begin)', ''],
  ['odd portal', 'if ((uintptr_t)pt & 3) return kPwDoorShape;', ''],
  ['index past the end', 'i < n ?', 'i != 0xFFFFFFFF ?'],
  ['ids swapped', '0x18 + 4 * k', '0x1C - 4 * k'],
  ['id off', '*(const DWORD*)(pt + 0xC)', '*(const DWORD*)(pt + 0x10)'],
  ['lock waits', 'now = 0;', 'now = 1;'],
  ['busy lock ignored', '<= 0) return kPwDoorBusy;', '< -9) return kPwDoorBusy;'],
  ['lock kept', 'g_pwDoorUnlock(rw + 0x918);', ''],
  ['fault reads as taken', 'int rc = kPwDoorFault;', 'int rc = 1;'],
  ['written when unknown', 'if (rc == 1) memcpy', 'memcpy'],
];
unit('pwdoors-test.cpp', 'clouded-pw-doors.inl', doorMuts);
unit('pwic-test.cpp', 'clouded-pw-ic.inl', icMuts);
const PACK = lf(join(NAT, 'clouded-pw-pack.inl'));
writeFileSync(join(OUT, 'pwmeta.inl'), PACK.match(/^struct PwMeta \{[^]*?^\};$/m)![0] + '\n');
unit('pwrow-test.cpp', 'clouded-pw-row.inl', rowMuts);
if (process.argv.includes('--mutate') && !problems.length) {
  const swap: [string, string, string, string][] = [
    ['ready without the version', 'CloudedPwNat.cs', 'CloudedIc.Version() >= kIc && ', ''],
    ['ready without op 28', 'CloudedPwNat.cs', ' && CloudedIc.Mark(28, 0, 0, 0, 0, 0, 0) == 0x50575348', ''],
    ['pack always ready', 'CloudedPwNat.cs', 'return PwNat.Ready();', 'return true;'],
    ['switch 0 asks native', 'CloudedPwAdapter.cs', '(on ? " native="', '(true ? " native="'],
    ['take without the switch', 'CloudedRecloud.cs', 'why == null && PwOn()', 'why == null'],
    ['shadow without its switch', 'CloudedRecloud.cs', 'if (PwShadowOn()) {', '{'],
    ['shadow switch ignored', 'CloudedPwAdapter.cs', 'if (!ShortcutOn("cloudedownpageshadow")) return false;', ''],
    ['icall from outside', 'CloudedRecloud.cs', 'why == null && PwOn()', 'why == null && PwOn() && CloudedIc.PwOpen(0, 0) == 0'],
  ];
  for (const [name, f, from, to] of swap) {
    const m = new Map(view).set(f, view.get(f)!.replace(from, () => to));
    if (switchProblems(m, lf(join(NAT, 'clouded.cpp'))).length > problems.length) { killed++; continue; }
    bad++;
    console.log(`SURVIVED: ${name}`);
  }
  console.log(`pwnatbodies mutants: ${killed}/${total + swap.length} killed`);
}
process.exit(bad ? 1 : 0);
