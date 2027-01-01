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
  execFileSync(csc, ['/nologo', '/out:' + exe, cs, test], { stdio: 'inherit', windowsHide: true });
  try { execFileSync(exe, { stdio: 'pipe', windowsHide: true }); return true; } catch { return false; }
};

// the two "object in use" filters ahead of the settle step ask RcUseHolds
const game = readFileSync(join(root, 'mods/ts3fixes/src/CloudedRecloud.cs'), 'utf8');
const pets = readFileSync(join(root, 'mods/ts3fixes/src/CloudedRecloudPets.cs'), 'utf8');
if (!pets.includes('run.Waited != i && budgetUs != long.MaxValue) { run.Waited = i; return RecloudPetCore.kStepWait; }')) { console.log('FAIL wiring: pet waits one step'); process.exit(1); }
for (const call of ['if (g != null && RcUseHolds(g)) used = true;', 'if (g.InUse && RcUseHolds(g)) return at',
  'stepped ? kPetBudgetUs : long.MaxValue',
  'RcMarkOurs(vector); swGen = RcGen(id);', 'string st0 = RcStale(id, vector, swGen);', '!(sRcOurs.ContainsKey(oid) && !RcPlayerUses(g))',
  '!FpoBusy(g) || RcPlayerUses(g)) continue;', 'if (!UdPlayer(u)) sRcOurs[u.ObjectId.Value] = true;', 'RcPetSettle(id, lot) ?? RcTaskRefusal(id'])
  if (!game.includes(call)) { console.log('FAIL wiring: ' + call); process.exit(1); }

if (!passes(src, 'core')) { execFileSync(join(out, 'core.exe'), { stdio: 'inherit', windowsHide: true }); process.exit(1); }
if (!process.argv.includes('--no-mutants')) {
  const lines = src.split('\n').filter(l => /a\.Add\(k/.test(l) || l.includes('if (p.PlayerUser) return a;'));
  let survived = 0;
  const cuts: [string, string][] = [...lines.map(l => [l, ''] as [string, string]),
    ['!settles || ', ''], [' || users == 0', ''], [' || playerUser', ''],
    ['now() - t0 >= budgetUs', 'false'], ['more = true; break;', 'break;'], ['next++;', 'next += 2;'], ['if (why != null) return why;', ''],
    ['more = true; return null;', 'return null;'], ['if (why == kStepWait)', 'if (false)']];
  cuts.forEach(([a, b], i) => {
    if (!src.includes(a)) { survived++; console.log('STALE: ' + a); }
    else if (passes(src.replace(a, b), 'mutant' + i)) { survived++; console.log('SURVIVED: ' + a.trim()); }
  });
  console.log(`petsettle mutants ${cuts.length - survived}/${cuts.length} caught`);
  if (survived) process.exit(1);
}
console.log('petsettle OK');
