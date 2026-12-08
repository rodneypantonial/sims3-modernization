// Mutation check of the native clouded caches (docs/389 N1 lot memo + pair index, S2 memo slot check I-718-1) against
// selftest.exe --clouded: each mutant of clouded.cpp is built into a scratch copy of native/ts3native and must FAIL. Each
// mutant runs twice: with the random-equivalence test (TestClCacheRandom, clouded-test.h) and without it (TS3_CL_NO_RANDOM=1,
// the older fixed cases alone), so the report says which suite kills it. Windows + MSVC (vswhere), ~25 s per mutant.
//   node tools/selftest/cloudedcache/native-mutate.ts            all mutants
//   node tools/selftest/cloudedcache/native-mutate.ts --list     names only
// Manual (not in selftest-all: needs MSVC and ~5 min).
import { execFileSync, spawnSync } from 'node:child_process';
import { cpSync, existsSync, mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const NAT = join(ROOT, 'native', 'ts3native');
const WORK = join(ROOT, 'native', 'clmut-work');  // sibling of ts3native: its ../worldimage includes resolve; removed after a clean run
const src = readFileSync(join(NAT, 'clouded.cpp'), 'utf8');

// [name, from, to]: `from` must occur exactly once in clouded.cpp. Left out as equivalent: the memo kept when the top vector
// moves (ClLmOk's slot-in-vector check misses it anyway: a cost, not an answer) and the last twin winning at fill (unique lot
// ids, docs/51 I-722-1)
const muts: [string, string, string][] = [
  ['memo hit skips the slot-holds-node check (I-718-1)', ' || CL_RD(m->slot) != m->node) return false;', ') return false;'],
  ['memo hit skips the slot-in-vector check (I-718-1)', 'if (m->slot < b || m->slot >= e || ((m->slot - b) & 3) || ', 'if (m->slot < b || ((m->slot - b) & 3) || (e && false) || '],
  ['memo hit skips the id check', 'ClIsLotVt(CL_RD(node)) && CL_RD(node + 0x48) == (DWORD)id && CL_RD(node + 0x4C) == (DWORD)(id >> 32);', 'ClIsLotVt(CL_RD(node)) && (id || true);'],
  ['memo hit skips the lot vtable check', 'Readable((const void*)(uintptr_t)node, 0x410) && ClIsLotVt(CL_RD(node)) && ', 'Readable((const void*)(uintptr_t)node, 0x410) && '],
  ['failed memo check answers 0 (no walk)', '        if (ClLmOk(m, id)) return g_clLmHits++, m->node;\n    }', '        return ClLmOk(m, id) ? m->node : 0;\n    }'],
  ['memo fill keeps the holder of the top vector for every lot', 'ClCollect(b, e, lots, 4096, 0, slots, holders, wm + 0x9C);', 'ClCollect(b, e, lots, 4096, 0, slots, NULL, wm + 0x9C); for (int h = 0; h < 4096; h++) holders[h] = wm + 0x9C;'],
  ['pair index not rebuilt on a count change', '    if (!x.slot || x.gen != gen || x.n != n) {', '    if (!x.slot || x.gen != gen) {'],
  ['pair index not rebuilt on a new generation', '    if (!x.slot || x.gen != gen || x.n != n) {', '    if (!x.slot || x.n != n) {'],
  ['pair index: the last twin wins', 'if (a[x.slot[s]].lot == a[i].lot && a[x.slot[s]].obj == a[i].obj) break;  // the first row wins',
    'if (a[x.slot[s]].lot == a[i].lot && a[x.slot[s]].obj == a[i].obj) { x.slot[s] = i; break; }  // the first row wins'],
  ['pair index probe ignores the lot', '        if (i < 0) return -1;\n        if (a[i].obj == obj && a[i].lot == lot) return i;', '        if (i < 0) return -1;\n        if (a[i].obj == obj) return i;'],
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
muts.forEach(([n, from, to], i) => {
  if (only >= 0 && i !== only) return;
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
console.log(`native-mutate: ${killedNew}/${muts.length} killed with the random test, ${killedOld}/${muts.length} by the fixed cases alone`);
process.exit(survived ? 1 : 0);
