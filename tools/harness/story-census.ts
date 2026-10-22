// Story census (docs/171 §4, §7): what a world has, so the story fuzzer only picks templates whose needs hold.
//   node tools/harness/story-census.ts --save Baseline-SV [--refresh]   world_census through the probe (game in live mode),
//                                                                         cached in tools/harness/stories/census/<save>.json
//   node tools/harness/story-census.ts --show FILE                       print the need table of a cached census
//   node tools/harness/story-census.ts                                    self-check (fixture, no game)
// Raw answer (agent world_census, piece A) as read here; missing fields count as "none" (a need on them is then missing):
//   { world, save?, eps: ["EP1",...], season?: "Summer", moon?: 0..7 | "FullMoon",
//     lots: [{ id, name, venue?, community?, household?, pos?: {x,y,z} }], rabbitholes: [{ type, name?, id?, lot? }],
//     objects: { <kind>: count | [{ id, name?, lot? }] } | [{ kind, count?, ids? }], shops: same as objects, skillclasses: [names],
//     sims: [{ id, name, age, occult?: string | [..], species?, household?, active?: bool, in_world? }] }
// Need status: available (the world has it), preparable (prepare: true and the engine can make it cheaply: object = buy_object +
// place on a driven lot, age / occult / pet = make_sim (+ make_occult), season / moon = test_env fixed, only when the run's
// environment guard is off), missing (skipped, listed in the coverage table).
import assert from 'node:assert/strict';
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

export const KINDS = ['world', 'ep', 'venue', 'rabbithole', 'shop', 'object', 'skillclass', 'age', 'occult', 'season', 'moon', 'pet'] as const;
export type Kind = typeof KINDS[number];
export type Need = { kind: Kind; value?: string | string[]; prepare?: boolean };
export type Census = { world: string; save: string; raw: any; have: Record<Kind, Map<string, number>> };
export type NeedStatus = 'available' | 'preparable' | 'missing';
const PREPARABLE: Kind[] = ['object', 'age', 'occult', 'pet', 'season', 'moon'];
export const CENSUS_DIR = resolve(import.meta.dirname, 'stories', 'census');

// one spelling per value: "Pool Ladder" = "pool_ladder" = "poolladder"
export const norm = (s: unknown) => String(s ?? '').toLowerCase().replace(/[^a-z0-9]/g, '');
// moon names test_env's moon_phase understands [verified: HarnessHandlers TestEnv, 0 full, 2 first quarter]; others by number
export const MOON: Record<string, number> = { full: 0, fullmoon: 0, firstquarter: 2 };
// census EP codes (ProductVersion EPn) -> the set names templates use (docs/171 §8); a census that already sends names matches as is
export const EP_NAMES: Record<string, string> = { ep1: 'WorldAdventures', ep2: 'Ambitions', ep3: 'LateNight', ep4: 'Generations', ep5: 'Pets', ep6: 'Showtime',
  ep7: 'Supernatural', ep8: 'Seasons', ep9: 'UniversityLife', ep10: 'IslandParadise', ep11: 'IntoTheFuture' };
// "any" / "*" / no value: any of that kind
export const isAny = (v: unknown) => v === undefined || [v].flat().some(x => x === '*' || norm(x) === 'any');

export function normalize(raw: any, save = String(raw?.save ?? '')): Census {
  const have = Object.fromEntries(KINDS.map(k => [k, new Map<string, number>()])) as Census['have'];
  const add = (k: Kind, v: unknown, n = 1) => { const key = norm(v); if (key) have[k].set(key, (have[k].get(key) ?? 0) + n); };
  const counts = (k: Kind, o: any) => {
    if (Array.isArray(o)) for (const e of o) typeof e === 'string' ? add(k, e) : add(k, e?.kind ?? e?.type ?? e?.name, Number(e?.count ?? e?.ids?.length ?? 1));
    else for (const [key, v] of Object.entries(o ?? {})) add(k, key, Array.isArray(v) ? v.length : Number(v) || 0);
  };
  add('world', raw?.world);
  for (const e of raw?.eps ?? []) { add('ep', e); if (EP_NAMES[norm(e)]) add('ep', EP_NAMES[norm(e)]); }
  for (const l of raw?.lots ?? []) if (l?.venue) add('venue', l.venue);
  counts('rabbithole', raw?.rabbitholes);
  counts('object', raw?.objects);
  counts('shop', raw?.shops);
  for (const c of raw?.skillclasses ?? []) add('skillclass', c);
  for (const s of raw?.sims ?? []) {
    add('age', s?.age);
    for (const o of [s?.occult ?? []].flat()) add('occult', o);
    if (s?.species && norm(s.species) !== 'human') add('pet', s.species);
  }
  if (raw?.season) add('season', raw.season);
  if (raw?.moon !== undefined && raw?.moon !== null) {
    add('moon', raw.moon);
    const name = Object.entries(MOON).find(([, n]) => n === Number(raw.moon))?.[0];
    if (name) add('moon', name);
  }
  for (const k of KINDS) for (const [v, n] of have[k]) if (n <= 0) have[k].delete(v); // count 0 = none
  return { world: String(raw?.world ?? ''), save, raw, have };
}

// value absent or "*": any of that kind; a list: any one of them
export function hasNeed(c: Census, n: Need): boolean {
  const m = c.have[n.kind];
  if (!m) return false;
  const vals = isAny(n.value) ? [] : [n.value!].flat();
  return vals.length ? vals.some(v => m.has(norm(v))) : m.size > 0;
}
// envFree: the run's 30 s test_env guard is off (profile-world --no-env), so a season / moon set by test_env stays
export function needStatus(c: Census, n: Need, o: { envFree?: boolean } = {}): NeedStatus {
  if (hasNeed(c, n)) return 'available';
  if (!n.prepare || !PREPARABLE.includes(n.kind)) return 'missing';
  if ((n.kind === 'season' || n.kind === 'moon') && !o.envFree) return 'missing';
  if (n.kind === 'moon' && [n.value ?? ''].flat().every(v => MOON[norm(v)] === undefined && !/^[0-7]$/.test(String(v)))) return 'missing';
  if (n.kind !== 'season' && n.kind !== 'moon' && isAny(n.value)) return 'missing'; // what to make?
  return 'preparable';
}

const safe = (s: string) => s.replace(/\.sims3$/i, '').replace(/[^A-Za-z0-9_.-]/g, '_');
export const censusFile = (save: string) => join(CENSUS_DIR, `${safe(save)}.json`);

// the cached answer, else world_census (one call on the sim thread) written to the cache
export async function getCensus(ag: (cmd: string, args?: object, timeoutMs?: number) => Promise<any>, save: string, refresh = false): Promise<{ census: Census; cached: boolean }> {
  const f = censusFile(save);
  if (!refresh && existsSync(f)) return { census: normalize(JSON.parse(readFileSync(f, 'utf8')), save), cached: true };
  const r = await ag('world_census', {}, 30000);
  if (!r?.ok) throw new Error(`world_census failed: ${r?.error ?? 'no answer'}`);
  mkdirSync(CENSUS_DIR, { recursive: true });
  writeFileSync(f, JSON.stringify({ ...r.result, save, cachedAt: new Date().toISOString() }, null, 1));
  return { census: normalize(r.result, save), cached: false };
}

export const FIXTURE = {
  world: 'Sunset Valley', save: 'Fixture-SV', eps: ['EP1', 'EP3', 'EP8'], season: 'Summer', moon: 2,
  lots: [
    { id: 'L1', name: 'Home', household: 'Goth', pos: { x: 100, y: 0, z: 100 } },
    { id: 'L2', name: 'Park', venue: 'BigPark', community: true, pos: { x: 300, y: 0, z: 120 } },
    { id: 'L3', name: 'Gym', venue: 'Gym', community: true, pos: { x: 500, y: 0, z: 400 } },
    { id: 'L4', name: 'Landgraab', household: 'Landgraab', pos: { x: 700, y: 0, z: 200 } },
  ],
  rabbitholes: [{ type: 'Bookstore', id: 'R1', name: 'Books' }, { type: 'CityHall', id: 'R2' }],
  objects: { stove: [{ id: 'O1', lot: 'L1' }], book: 12, chess: [{ id: 'O3', lot: 'L2' }], pool: 0 },
  sims: [
    ...['Adult', 'Adult', 'Child', 'Teen'].map((age, i) => ({ id: `S${i}`, name: `Goth ${i}`, age, household: 'Goth', active: true, in_world: true })),
    ...['YoungAdult', 'Adult', 'Elder', 'Teen', 'YoungAdult', 'Adult', 'Child', 'Elder', 'YoungAdult', 'Adult'].map((age, i) =>
      ({ id: `T${i}`, name: `Townie ${i}`, age, household: `H${i % 4}`, in_world: i < 7, ...(i === 2 && { occult: 'Vampire' }) })),
    { id: 'P1', name: 'Rex', age: 'Adult', species: 'Dog', household: 'H1', in_world: true },
  ],
};

if (import.meta.url === `file:///${process.argv[1]?.replace(/\\/g, '/').replace(/^\//, '')}`) {
  const { parseArgs } = await import('node:util');
  const { values } = parseArgs({ options: { save: { type: 'string' }, refresh: { type: 'boolean' }, show: { type: 'string' } } });
  const table = (c: Census) => { for (const k of KINDS) console.log(`${k.padEnd(11)} ${[...c.have[k]].map(([v, n]) => n > 1 ? `${v} x${n}` : v).join(', ') || '-'}`); };
  if (values.show) table(normalize(JSON.parse(readFileSync(values.show, 'utf8'))));
  else if (values.save) {
    const ag = async (cmd: string, args?: object, to = 8000) => {
      const q = new URLSearchParams({ cmd, timeout: String(to) }); if (args) q.set('args', JSON.stringify(args));
      try { return await (await fetch(`http://127.0.0.1:47891/agent?${q}`, { signal: AbortSignal.timeout(to + 5000) })).json(); } catch (e) { return { ok: false, error: String(e) }; }
    };
    const { census, cached } = await getCensus(ag, values.save, values.refresh);
    console.log(`${census.world} (${cached ? 'cached' : 'fresh'}: ${censusFile(values.save)})`); table(census);
  } else {
    const c = normalize(FIXTURE);
    assert.equal(c.world, 'Sunset Valley');
    assert.equal(c.have.object.get('stove'), 1); assert.equal(c.have.object.get('book'), 12); assert.ok(!c.have.object.has('pool'), 'count 0 = none');
    assert.equal(c.have.age.get('adult'), 6); assert.ok(c.have.occult.has('vampire')); assert.ok(c.have.pet.has('dog'));
    assert.ok(c.have.moon.has('firstquarter') && c.have.moon.has('2'));
    const st = (n: Need, envFree = false) => needStatus(c, n, { envFree });
    assert.equal(st({ kind: 'venue', value: 'Big Park' }), 'available');
    assert.equal(st({ kind: 'rabbithole', value: ['Library', 'bookstore'] }), 'available');
    assert.equal(st({ kind: 'rabbithole', value: 'Spa', prepare: true }), 'missing', 'rabbit holes are never prepared');
    assert.equal(st({ kind: 'object', value: 'pool', prepare: true }), 'preparable');
    assert.equal(st({ kind: 'object', value: 'pool' }), 'missing');
    assert.equal(st({ kind: 'object', prepare: true }), 'available', 'any object');
    assert.equal(st({ kind: 'occult', value: 'Werewolf', prepare: true }), 'preparable');
    assert.equal(st({ kind: 'season', value: 'Winter', prepare: true }), 'missing', 'test_env guard on');
    assert.equal(st({ kind: 'season', value: 'Winter', prepare: true }, true), 'preparable');
    assert.equal(st({ kind: 'moon', value: 'full', prepare: true }, true), 'preparable');
    assert.equal(st({ kind: 'moon', value: 'waxing', prepare: true }, true), 'missing', 'no phase number for that name');
    assert.equal(st({ kind: 'ep', value: 'EP8' }), 'available');
    assert.equal(st({ kind: 'ep', value: 'Seasons' }), 'available', 'EP8 = Seasons');
    assert.equal(st({ kind: 'ep', value: 'IslandParadise' }), 'missing');
    assert.equal(st({ kind: 'venue', value: 'any' }), 'available');
    assert.equal(st({ kind: 'world', value: 'Bridgeport', prepare: true }), 'missing');
    assert.equal(normalize({ objects: [{ kind: 'Easel', count: 2 }, 'Telescope'] }).have.object.get('easel'), 2);
    console.log('story-census selftest: PASS');
  }
}
