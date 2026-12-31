// Offline test of RecloudPetCore (what a page-out does to pets and cages), with one mutant per step. Windows (.NET Framework csc).
//   node tools/selftest/petsettle/run.ts [--no-mutants]
import { execFileSync } from 'node:child_process';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const root = resolve(import.meta.dirname, '../../..');
const out = join(root, 'build', 'selftest', 'petsettle');
mkdirSync(out, { recursive: true });
const csc = join(process.env.WINDIR ?? 'C:\\Windows', 'Microsoft.NET', 'Framework64', 'v4.0.30319', 'csc.exe');
const src = readFileSync(join(root, 'mods/ts3fixes/src/RecloudPetCore.cs'), 'utf8');
const test = join(import.meta.dirname, 'PetSettleTest.cs');

const passes = (code: string, name: string) => {
  const cs = join(out, name + '.cs'), exe = join(out, name + '.exe');
  writeFileSync(cs, code);
  execFileSync(csc, ['/nologo', '/out:' + exe, cs, test], { stdio: 'inherit' });
  try { execFileSync(exe, { stdio: 'pipe' }); return true; } catch { return false; }
};

if (!passes(src, 'core')) { execFileSync(join(out, 'core.exe'), { stdio: 'inherit' }); process.exit(1); }
if (!process.argv.includes('--no-mutants')) {
  const lines = src.split('\n').filter(l => /a\.Add\(k/.test(l) || l.includes('if (p.PlayerUser) return a;'));
  let survived = 0;
  lines.forEach((l, i) => {
    if (passes(src.replace(l, ''), 'mutant' + i)) { survived++; console.log('SURVIVED: ' + l.trim()); }
  });
  console.log(`petsettle mutants ${lines.length - survived}/${lines.length} caught`);
  if (survived) process.exit(1);
}
console.log('petsettle OK');
