// docs/12392 package S: the household test for the clouding question. Windows (.NET Framework csc).
//   node tools/selftest/cloudscope/run.ts [--mutate]   (--mutate: each mutation must FAIL)
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..'), SRC = join(ROOT, 'mods', 'ts3fixes', 'src'), out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const rd = (f: string) => readFileSync(join(SRC, f), 'utf8').replace(/\r\n/g, '\n');
const core = rd('CloudedScopeCore.cs');
const rules = (text: string, tag: string): boolean => {
  const c = join(out, `cloudscope-core${tag}.cs`), exe = join(out, `cloudscope-test${tag}.exe`), stdio = tag ? 'ignore' : 'inherit';
  writeFileSync(c, text);
  execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'ScopeTest.cs'), c], { stdio });
  try { execFileSync(exe, [], { stdio, timeout: 60000 }); return true; } catch { return false; } // selftest-pure-ok: a hang limit only
};
let bad = 0;
const check = (name: string, ok: boolean) => { if (!ok) { bad++; console.log('FAIL ' + name); } };
check('rules', rules(core, ''));
import { createHash } from 'node:crypto';
const g = rd('CloudedScope.cs');
check('PlayerSims.cs unchanged', createHash('sha256').update(rd('PlayerSims.cs')).digest('hex') === '35d19013796956e91504189cc766e1ba8c1e04c064064e7c79dd59b111605a37');
check('no IsPlayerSim call', !/IsPlayerSim\(/.test(g));
check('a failed read is household', (g.match(/catch \(Exception\) \{ code = CloudScopeCore.kThrew; \}/g) ?? []).length === 2);
check('the NPC household owns no ghost and no lamp genie', g.includes('(dead || genie) && hh == Household.NpcHousehold'));
check('the memo counts for the same active household only', g.includes('sCqWas.TryGetValue(id, out was) && was == act'));
check('another household empties the memo', g.includes('else if (!none) sCqWas.Remove(id);'));
if (process.argv.includes('--mutate')) {
  const lines = core.split('\n').map((l, i) => ({ l, i })).filter(x => /^ {12}if \(.*\) return /.test(x.l) && !/IsNullOrEmpty/.test(x.l));
  for (const { l, i } of lines) check('SURVIVED without: ' + l.trim(), !rules(core.split('\n').filter((_, k) => k !== i).join('\n'), '-m'));
  console.log(`cloudscope mutations: ${lines.length} tried`);
}
console.log(bad ? `cloudscope: ${bad} FAIL` : 'cloudscope ok');
process.exit(bad ? 1 : 0);
