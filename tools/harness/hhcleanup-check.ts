// Repro steps of hhcleanup-keep (docs/handoff/hhcleanup-keep-1229.md):
//   hh_damage {}                     list the households, then agent damage_households
//   hh_check {shared: once|both}     every normal household keeps its Sims; `once`: the shared Sim is in the played one
//                                    only; `both`: the played record is unknown, so it stays listed in both
//   hh_forget {name}                 delete the played-household sidecar of our own test save (first load with the mod)
// Self-check: node tools/harness/hhcleanup-check.ts --self-check
import assert from 'node:assert/strict';
import { readdirSync, rmSync } from 'node:fs';
import { join, resolve } from 'node:path';

export type Hh = { id: string; name: string; sims: string[]; strays: string[]; kinds: string[] };
export type Damage = Record<'played' | 'both' | 'shared_sim' | 'stray_sim' | 'dup' | 'null' | 'noproxy_old' | 'noproxy' | 'empty', string>;
type Res = { ok: boolean; result?: string; error?: string };

const normal = (h: Hh) => h.kinds.every(k => k === 'empty');

export function checkHouseholds(before: Hh[], now: Hh[], d: Damage, shared: 'once' | 'both'): string[] {
  const fail: string[] = [];
  const byId = new Map(now.map(h => [h.id, h]));
  const listed = new Map<string, string[]>();
  for (const h of now) {
    if (new Set(h.sims).size !== h.sims.length || h.sims.includes('null')) fail.push(`household ${h.id} "${h.name}" has a duplicate or null entry`);
    for (const s of new Set(h.sims)) if (s !== 'null') listed.set(s, [...listed.get(s) ?? [], h.id]);
  }
  for (const h of before) {
    if (!h.sims.length || !normal(h)) continue;
    const id = h.id === d.noproxy_old ? d.noproxy : h.id;
    const got = byId.get(id);
    if (!got) { fail.push(`GONE household ${id} "${h.name}"`); continue; }
    const want = new Set(h.sims);
    if (shared === 'both' && id === d.both) want.add(d.shared_sim);
    const missing = [...want].filter(s => !got.sims.includes(s)), extra = got.sims.filter(s => !want.has(s));
    if (missing.length || extra.length) fail.push(`household ${id} "${h.name}" missing {${missing.join(' ')}} extra {${extra.join(' ')}}`);
    const strays = got.strays.filter(s => !(shared === 'both' && s === d.shared_sim));
    if (strays.length) fail.push(`household ${id} "${h.name}": Sims pointing elsewhere {${strays.join(' ')}}`);
  }
  for (const [s, at] of listed) {
    const want = shared === 'both' && s === d.shared_sim ? 2 : 1;
    if (at.length !== want) fail.push(`Sim ${s} is in ${at.length} households (${at.join(' ')}), want ${want}`);
  }
  if (byId.has(d.empty)) fail.push(`the empty control household ${d.empty} is still there`);
  return fail;
}

let before: Hh[] | undefined, damage: Damage | undefined;

export async function hhStep(cmd: string, args: any, ag: (c: string, a?: object) => Promise<any>, user: string, out: (l: string) => void): Promise<Res> {
  if (cmd === 'hh_forget') {
    if (!/^Repro-hhcleanup-keep-[\w-]+$/.test(args.name ?? '')) return { ok: false, error: 'hh_forget: only Repro-hhcleanup-keep- saves' };
    const dir = join(user, 'ts3native', 'played');
    const files = readdirSync(dir).filter(f => f.startsWith(args.name) && f.endsWith('.txt'));
    for (const f of files) rmSync(join(dir, f));
    return files.length ? { ok: true, result: `forgot ${files.join(' ')}` } : { ok: false, error: `hh_forget: no sidecar for ${args.name} in ${dir}` };
  }
  const l = await ag('list_households', { include_special: true });
  if (!l.ok) return l;
  if (!Array.isArray(l.result) || !l.result.length || !l.result.every((h: any) => Array.isArray(h?.sims) && Array.isArray(h?.strays)))
    return { ok: false, error: `${cmd}: list_households gave no households with sims and strays (old agent package?)` };
  if (cmd === 'hh_damage') {
    const r = await ag('damage_households');
    if (!r.ok) return r;
    before = l.result; damage = r.result;
    return { ok: true, result: `damaged ${JSON.stringify(damage)}` };
  }
  if (!before || !damage) return { ok: false, error: 'hh_check: no hh_damage before it' };
  if (args.shared !== 'once' && args.shared !== 'both') return { ok: false, error: 'hh_check: shared is once or both' };
  const fail = checkHouseholds(before, l.result, damage, args.shared);
  for (const f of fail) out(`  ${f}`);
  return fail.length ? { ok: false, error: `hh_check FAIL (${fail.length}): ${fail.join(' | ').slice(0, 1500)}` }
    : { ok: true, result: `households ${l.result.length}, all ${args.shared === 'both' ? 'untouched (record unknown)' : 'repaired'}` };
}

// mutant: ["a lost household passes", "fail.push(`GONE household", "void (`GONE household"]
// mutant: ["a moved shared Sim passes when unknown", "s === d.shared_sim ? 2 : 1", "s === d.shared_sim ? 1 : 1"]
if (process.argv[1] && resolve(process.argv[1]) === import.meta.filename && process.argv.includes('--self-check')) {
  const hh = (id: string, sims: string[], extra: Partial<Hh> = {}): Hh => ({ id, name: `n${id}`, sims, strays: [], kinds: sims.length ? [] : ['empty'], ...extra });
  const d: Damage = { played: 'p', both: 'b', shared_sim: 'p1', stray_sim: 'p2', dup: 'd', null: 'n', noproxy_old: 'o', noproxy: 'x', empty: 'e' };
  const base = [hh('p', ['p1', 'p2']), hh('b', ['b1']), hh('o', ['o1'])];
  const good = [hh('p', ['p1', 'p2']), hh('b', ['b1']), hh('x', ['o1'])];
  assert.deepEqual(checkHouseholds(base, good, d, 'once'), []);
  const both = [good[0], hh('b', ['b1', 'p1'], { strays: ['p1'] }), good[2]];
  assert.deepEqual(checkHouseholds(base, both, d, 'both'), []);
  assert.ok(checkHouseholds(base, both, d, 'once').length);
  assert.ok(checkHouseholds(base, good, d, 'both').length, 'unknown record: nothing may move');
  const bad = (now: Hh[], re: RegExp) => assert.match(checkHouseholds(base, now, d, 'once').join(' | '), re);
  bad(good.slice(0, 2), /GONE household x/);
  bad([hh('p', ['p1']), hh('b', ['b1', 'p2']), good[2]], /household p .*missing \{p2\}/);
  bad([good[0], hh('b', ['b1', 'b1']), good[2]], /duplicate or null/);
  bad([good[0], hh('b', ['b1', 'null']), good[2]], /duplicate or null/);
  bad([hh('p', ['p1', 'p2'], { strays: ['p2'] }), good[1], good[2]], /pointing elsewhere \{p2\}/);
  bad([...good, hh('e', [])], /empty control/);
  console.log('hhcleanup-check self-check ok');
}
