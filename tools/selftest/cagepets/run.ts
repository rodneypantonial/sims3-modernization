// Verdict of the cagepets test command (ts3agent CagePetsCore.cs) on made-up reads. Windows (.NET Framework csc).
//   node tools/selftest/cagepets/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import assert from 'node:assert/strict';
import { mkdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { untilMet } from '../../harness/repro-loop.ts';
import { judge } from '../../harness/verdict.ts';

const ROOT = resolve(import.meta.dirname, '..', '..', '..'), out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const exe = join(out, 'cagepets-test.exe');
execFileSync(CSC, ['/nologo', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'CagePetsTest.cs'),
  join(ROOT, 'mods', 'ts3agent', 'src', 'plugin', 'Handlers', 'CagePetsCore.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit', timeout: 60000 }); // selftest-pure-ok: a hang limit only

// The game job's own poll steps: a lot that was never clouded is HOLLOW, a lot refused for its cage is a plain FAIL.
const LOT = '0x6C11001CBF267060', repros = JSON.parse(readFileSync(join(ROOT, 'tools', 'harness', 'repros.json'), 'utf8'));
const poll = async (id: string, answer: string) => {
  const s = repros.find((r: any) => r.id === id).steps.find((x: any) => x.until?.hollow && x.args?.args?.[0] === 'recloud-poll');
  let t = 0;
  const err = await untilMet(s.until, { ag: async () => ({ ok: true, result: answer }), sleep: async ms => { t += ms; }, now: () => t, halted: () => false }).then(() => '', (e: Error) => e.message);
  return { err, right: new RegExp(s.mustMatch).test(answer) };
};
for (const id of ['recloud-cagepets-sv', 'recloud-cagepets-fail-sv']) {
  const idle = await poll(id, 'recloud: idle');
  const v = judge('q', { job: id, verdict: [`FAIL: ${idle.err}`] });
  assert.equal(v.kind, 'HOLLOW', `${id}: never clouded reads ${v.kind}: ${idle.err}`);
  const refused = await poll(id, `recloud: recloud refused lot=${LOT}: object 00000000000012AB (id 4779) runs a script task the save would end`);
  assert.deepEqual(refused, { err: '', right: false }, `${id}: refused for the cage must fail the step's mustMatch, not read HOLLOW`);
}
assert.deepEqual(await poll('recloud-cagepets-sv', `recloud: recloud out lot=${LOT} objects=12`), { err: '', right: true });
assert.deepEqual(await poll('recloud-cagepets-fail-sv', 'recloud: FAIL write -29 (lot stays loaded, script tasks may have ended)'), { err: '', right: true });
console.log('cagepets never-clouded verdict ok');
