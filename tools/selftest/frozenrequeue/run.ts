// The forced frozen-timeout job (clouded-frozen-requeue-contract-r6-0101): the same lot goes out, another lot does not, no timeout is HOLLOW.
import { strict as assert } from 'node:assert';
import { readFileSync } from 'node:fs';
import { PRE_RE } from '../../harness/precheck.ts';

const at = (p: string) => JSON.parse(readFileSync(new URL(`../../harness/${p}`, import.meta.url), 'utf8'));
const L = '0xF59000345CBEAE40', other = '0x6C11001BA64BDAF0';
const req = Object.keys(at('queues/clouded-frozen-requeue-contract-r6-0101.json').jobs[0].logRequire).filter(r => r.includes(L)).map(r => new RegExp(r));
const log = (lot: string, how = 'frozen-timeout') => [
  `ts3fixes: cloudedborn: born-second-pass recloud lot=${lot} answer recloud: REFUSED frozen lot cancelled (${how})`,
  `ts3fixes: recloud-tmo: requeued lot=${lot} tries=1`,
  `ts3fixes: cloudedborn: born-second-pass recloud lot=${lot} answer recloud: recloud out lot=${lot} objects=9`];
const met = (lines: string[]) => req.filter(r => lines.some(l => r.test(l))).length;
assert.equal(req.length, 3);
assert.equal(met(log(L)), 3, 'same lot passes');
assert.equal(met(log(other)), 0, 'another lot does not');
assert.equal(met(log(L, 'save')), 2, 'a save cancel is not the timeout');
const refused = [...log(L).slice(0, 2), `ts3fixes: cloudedborn: born-second-pass recloud lot=${L} answer recloud: recloud refused lot=${L}: the Sim check ran out of time (retry)`];
assert.equal(met(refused), 2, 'a refusal on the requeued try is not recloud out');
const forbid = new RegExp(Object.keys(at('queues/clouded-frozen-requeue-contract-r6-0101.json').jobs[0].logForbid).find(r => r.includes(L))!);
assert.ok(forbid.test(`ts3fixes: cloudedborn: born-second-pass drop lot=${L} tries=3 why=x`), 'a drop after the last try fails the job');
assert.equal(met(log(L).slice(0, 2)), 2, 'no second verdict misses');
const step = at('repros.json').find((r: any) => r.id === 'clouded-frozen-requeue-bp').steps.find((s: any) => s.preNeed === 'frozenTimeout');
assert.ok(!new RegExp(step.mustMatch).test('log_match: none'), 'no timeout misses the step');
assert.match(`FAIL: HOLLOW-PRE ${step.preNeed}: x`, PRE_RE);
console.log('frozenrequeue: ok');
assert.ok(at('repros.json').find((r: { id: string }) => r.id === 'clouded-frozen-requeue-bp').steps.some((s: { until?: { cmd: string; args?: { reset?: boolean } } }) => s.until?.cmd === 'routing_now' && s.until.args?.reset === true), 'the quiet-town poll resets the routers that stay');
{ const s = at('repros.json').find((r: { id: string }) => r.id === 'clouded-frozen-requeue-bp').steps, i = s.findIndex((x: { until?: { cmd: string } }) => x.until?.cmd === 'routing_now');
  assert.ok([s[i + 1], s[i + 2]].every(x => x.cmd === 'routing_now' && !x.args && x.hollow && x.waitS >= 5 && new RegExp(x.mustMatch).test('{"count":0,"routing":[]}') && !new RegExp(x.mustMatch).test('{"count":2,"routing":[]}')), 'two more zero readings hold before the freeze is forced, else HOLLOW'); }
