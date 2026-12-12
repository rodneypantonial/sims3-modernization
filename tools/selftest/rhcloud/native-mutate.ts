// docs/1003 mutation check of the native rabbit-hole keep arm (ClRhKeepArm, ClPageRowFlags, OutBegin/OutWrite arm life) against selftest.exe --clouded. Copy of cloudedcache/native-mutate.ts; each mutant must FAIL.
// selftest.exe --clouded: each mutant of clouded.cpp is built into a scratch copy of native/ts3native and must FAIL. Each
// mutant runs twice: with the random-equivalence test (TestClCacheRandom, clouded-test.h) and without it (TS3_CL_NO_RANDOM=1,
// the older fixed cases alone), so the report says which suite kills it. Windows + MSVC (vswhere), ~25 s per mutant.
//   node tools/selftest/cloudedcache/native-mutate.ts            all mutants
//   node tools/selftest/cloudedcache/native-mutate.ts --list     names only
//   node tools/selftest/cloudedcache/native-mutate.ts --grep <t>  only the mutants whose name contains t
// Manual (not in selftest-all: needs MSVC and ~5 min).
import { execFileSync, spawnSync } from 'node:child_process';
import { cpSync, existsSync, mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const NAT = join(ROOT, 'native', 'ts3native');
const WORK = join(ROOT, 'native', 'rhmut-work');  // sibling of ts3native: its ../worldimage includes resolve; removed after a clean run
const src = readFileSync(join(NAT, 'clouded.cpp'), 'utf8');

// [name, from, to]: `from` must occur exactly once in clouded.cpp. Left out as equivalent (cost only, the answer stays the
// walk's): replay not descending into layers (the record cursor misaligns: every later hit fails), the lot-vtable verdict
// compare (ClIsLotVt does not change in the test), the VECBAD / UNR / OTHSPAN re-asks (the fake tree is always readable),
// the vector [b, e) compare (the replay reads every slot in walk order anyway: a moved, grown or shrunk vector, e.g. a layer
// erased, I-722-2, shows as another node or record kind at the next slot; killed there by the slot-holds-node mutant)
const muts: [string, string, string][] = [
  ["arm ignores the switch", "    if (!on || !lot || !obj || lot != outLot) return -1;", "    on = true;\n    if (!on || !lot || !obj || lot != outLot) return -1;"],
  ["arm ignores the open page-out lot", "    if (!on || !lot || !obj || lot != outLot) return -1;", "    outLot = lot;\n    if (!on || !lot || !obj || lot != outLot) return -1;"],
  ["arm accepts obj 0", "    if (!on || !lot || !obj || lot != outLot) return -1;", "    if (!on || !lot || lot != outLot) return -1;"],
  ["full table does not refuse first", "    if (g_clKeptFull) return -2;\n", ""],
  ["no start-over for a new lot", "    if (g_clOutKeep != lot) ClKeptForget(lot);\n", ""],
  ["table cap not checked", "    if (!ClKept(lot, obj) && g_clKeptN >= CL_CLOUD_MAX) return -2;\n", ""],
  ["arm not recorded", "    g_clOutKeep = lot;\n    return ClKeptCount(lot);", "    return ClKeptCount(lot);"],
  ["page row loses CL_KEEPS", "return CL_PAGED | (keeps ? CL_KEEPS : 0);", "return CL_PAGED | (keeps ? 0 : 0);"],
  ["OutBegin keeps a stale arm", "static void ClRhArmBegin() { g_clOutKeep = 0; }", "static void ClRhArmBegin() { }"],
  ["OutWrite keeps the arm", "g_clOutKeep == outId; g_clOutKeep = 0; return k;", "g_clOutKeep == outId; return k;"],
  ["OutWrite keeps for any lot", "g_clOutKeep != 0 && g_clOutKeep == outId;", "g_clOutKeep != 0 && outId != 0;"],
];

if (process.argv.includes('--list')) { muts.forEach(([n], i) => console.log(`${i} ${n}`)); process.exit(0); }
const nl = src.includes('\r\n') ? '\r\n' : '\n';
for (const [n, from] of muts) {
  const k = src.split(from.replace(/\n/g, nl)).length - 1;
  if (k !== 1) { console.log(`FAIL mutant "${n}": its text occurs ${k} times`); process.exit(1); }
}
const vswhere = join(process.env['ProgramFiles(x86)'] || 'C:\\Program Files (x86)', 'Microsoft Visual Studio', 'Installer', 'vswhere.exe');
if (!existsSync(vswhere)) { console.log('native-mutate: no Visual Studio (vswhere) - skipped'); process.exit(0); }
const vs = execFileSync(vswhere, ['-latest', '-products', '*', '-requires', 'Microsoft.VisualStudio.Component.VC.Tools.x86.x64', '-property', 'installationPath'], { encoding: 'utf8' }).trim();
rmSync(WORK, { recursive: true, force: true });
mkdirSync(WORK, { recursive: true });
cpSync(NAT, WORK, { recursive: true, filter: (p) => !/^[\\/]out([\\/]|$)/.test(p.slice(NAT.length)) });  // the build output folder only
const cmd = join(WORK, 'mut.cmd');
writeFileSync(cmd, `@echo off\r\ncall "${vs}\\VC\\Auxiliary\\Build\\vcvars32.bat" >nul || exit /b 1\r\ncd /d "${WORK}"\r\n`
  + `cl /nologo /O2 /MT /W4 /WX /wd4505 /Fe"${WORK}\\selftest.exe" selftest.cpp kernel32.lib /link /BASE:0x20000000 >cl.log 2>&1 || exit /b 2\r\n`);
const run = (noRandom: boolean) => spawnSync(join(WORK, 'selftest.exe'), ['--clouded'], { stdio: 'ignore', timeout: 180000, env: { ...process.env, ...(noRandom ? { TS3_CL_NO_RANDOM: '1' } : {}) } }).status === 0;
let killedNew = 0, killedOld = 0, survived = 0;
const only = process.argv.includes('--only') ? Number(process.argv[process.argv.indexOf('--only') + 1]) : -1;
const grep = process.argv.includes('--grep') ? process.argv[process.argv.indexOf('--grep') + 1] : '';
let ran = 0;
muts.forEach(([n, from, to], i) => {
  if ((only >= 0 && i !== only) || (grep && !n.includes(grep))) return;
  ran++;
  writeFileSync(join(WORK, 'clouded.cpp'), src.replace(from.replace(/\n/g, nl), to.replace(/\n/g, nl)));
  const b = spawnSync('cmd.exe', ['/c', cmd], { stdio: 'ignore', timeout: 600000 });
  if (b.status !== 0) { console.log(`FAIL mutant ${i} "${n}": build failed (see ${join(WORK, 'cl.log')})`); survived++; return; }
  const withRandom = !run(false), oldOnly = !run(true);
  if (withRandom) killedNew++;
  if (oldOnly) killedOld++;
  if (!withRandom) survived++;
  console.log(`mutant ${i} ${withRandom ? 'killed' : 'SURVIVED'} (fixed cases alone: ${oldOnly ? 'killed' : 'survived'}): ${n}`);
});
if (!survived) rmSync(WORK, { recursive: true, force: true });
console.log(`native-mutate: ${killedNew}/${ran} killed with the random test, ${killedOld}/${ran} by the fixed cases alone`);
process.exit(survived ? 1 : 0);
