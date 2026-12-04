// Slot spool packing core (docs/906). Packing rules by Dalexlol (PR #893, docs/906 §1-3), imported 2026-12-04 without his
// Linux/Wine runner (spool-run.sh, take/drive/finish, $TS3_RUNS, flock): queue.ts runs the packs here (docs/906 §5, job key "pack").
// Purpose, and the only one: several short, independent repro / fix-check jobs in one game load. Never timing or A/B jobs,
// clouded, Atlas slide/rebase/paging, load profiles, save-path tests or anything that needs a clean start (packRefusals).
// Packing rules (his, unchanged): same save, same game start (his fixes/agent/native package rule; ours: queue.ts keyOf), no
// earlyfix conflict (a switch on in one job and :false in another), no switch shared between one job's arms and another job's arms
// or earlyfix, repros of different jobs not in the same place (repro.ts run-many rule: numeric areas at least 150 m apart; a named
// area clashes with the same name) and no shared Sims, total minutes within PACK_MAX_MIN, oldest (= queue order) first.
//   node tools/harness/spool.ts [--self-check]
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { logCopy } from './session-reuse.ts';

const ROOT = resolve(import.meta.dirname, '..', '..');
export const PACK_MAX_MIN = 25;
const ANY = 'any';

type Arm = { name: string; set?: Record<string, unknown> };
export type SpoolJob = { id: string; repros?: string[]; save?: string; world?: string; start?: string; arms?: Arm[]; earlyfix?: string[]; minutes: number;
  fixes?: string; agent?: string; native?: string; repo?: string; at?: number };
export type Load = { save: string; minutes: number; jobs: SpoolJob[] };
type Lib = (repo: string) => any[];
let libCache: any[] | null = null;
export const lib: Lib = () => (libCache ??= JSON.parse(readFileSync(join(ROOT, 'tools', 'harness', 'repros.json'), 'utf8')));

const simsOf = (e: any) => new Set<string>([...(e.watch?.sims ?? []), ...(e.steps ?? []).map((s: any) => s.args?.sim).filter(Boolean)]);
const efMap = (l: string[]) => new Map(l.map(x => [x.replace(/:false$/, ''), !x.endsWith(':false')]));
const armKeys = (j: SpoolJob) => new Set((j.arms ?? []).flatMap(a => Object.keys(a.set ?? {})));

// why job b cannot share a load with job a ('' = it can). off: rule names switched off (self-check mutation proof only)
export function clash(a: SpoolJob, b: SpoolJob, libOf: Lib = lib, off: Set<string> = new Set()): string {
  if (!off.has('save') && a.save !== ANY && b.save !== ANY && a.save !== b.save) return `save ${a.save} / ${b.save}`;
  if (!off.has('save') && a.save === ANY && b.save === ANY && a.world !== b.world) return `world ${a.world} / ${b.world}`;
  if (!off.has('start') && (a.start ?? '') !== (b.start ?? '')) return 'game start differs (asi, ini, packages, content)';
  for (const k of ['fixes', 'agent', 'native'] as const) if (!off.has('start') && a[k] !== b[k]) return `${k} package differs`;
  const ea = efMap(a.earlyfix ?? []), eb = efMap(b.earlyfix ?? []);
  if (!off.has('earlyfix')) for (const [k, v] of ea) if (eb.has(k) && eb.get(k) !== v) return `earlyfix ${k} on in one, off in the other`;
  const ka = armKeys(a), kb = armKeys(b);
  if (!off.has('arms')) {
    for (const k of ka) if (kb.has(k) || eb.has(k)) return `switch ${k} is an arm switch of ${a.id} and set by ${b.id}`;
    for (const k of kb) if (ea.has(k)) return `switch ${k} is an arm switch of ${b.id} and set by ${a.id}`;
  }
  const ra = (a.repros ?? []).map(id => libOf(a.repo ?? ROOT).find(e => e.id === id)), rb = (b.repros ?? []).map(id => libOf(b.repo ?? ROOT).find(e => e.id === id));
  for (const x of ra) for (const y of rb) {
    if (!x || !y) continue;
    const ax = x.area, ay = y.area;
    if (!off.has('area') && Array.isArray(ax) && Array.isArray(ay) && Math.hypot(ax[0] - ay[0], ax[1] - ay[1]) < 150) return `${x.id} and ${y.id} under 150 m apart`;
    if (!off.has('area') && typeof ax === 'string' && ax === ay) return `${x.id} and ${y.id} both in area ${ax}`;
    const sx = simsOf(x); if (!off.has('sims')) for (const n of simsOf(y)) if (sx.has(n)) return `${x.id} and ${y.id} share Sim ${n}`;
  }
  return '';
}

// greedy, oldest first: the oldest job seeds the load, every later compatible job that fits the minutes joins; the rest wait
export function pack(jobs: SpoolJob[], maxMin = PACK_MAX_MIN, libOf: Lib = lib, off: Set<string> = new Set()): { loads: Load[]; why: Record<string, string> } {
  const left = [...jobs].sort((x, y) => (x.at ?? 0) - (y.at ?? 0)), loads: Load[] = [], why: Record<string, string> = {};
  while (left.length) {
    const seed = left.shift()!, ld: SpoolJob[] = [seed];
    let min = seed.minutes;
    for (let i = 0; i < left.length; i++) {
      const j = left[i];
      const c = ld.map(x => clash(x, j, libOf, off)).find(Boolean) || (!off.has('minutes') && min + j.minutes > maxMin ? `load full (${min}+${j.minutes} > ${maxMin} min)` : '');
      if (c) { why[j.id] ??= `not with ${seed.id}: ${c}`; continue; }
      ld.push(j); min += j.minutes; left.splice(i--, 1); delete why[j.id];
    }
    loads.push({ save: ld.find(j => j.save !== ANY)?.save ?? ANY, minutes: min, jobs: ld });
  }
  return { loads, why };
}

// ---- queue.ts side (docs/906 §5): what a queue job may never share a load with (preflight FAIL, queue.ts refuses the queue)
// shortcut: the step list is the agent commands that save, load, travel, quit to the menu or change the household; extend it when a new one appears
export const FORBIDDEN_STEP = /^(save_game|save_watch|load_save|load_world|fresh_world|main_menu|enter_play_flow|switch_household|uni_move_in|travel_\w+)$/;
export const CLOUDED_KEY = /cloud|^PagedLots\.|^Rings\./i;
export const ATLAS_FILE = /atlas/i;
const TIMING_PROFILE = ['ab', 'abOnFirst', 'fixedwork', 'untilCompares', 'travel', 'loadWorld', 'quitJobs', 'story', 'repros', 'rewindNext'];

export function packRefusals(j: any, libOf: Lib = lib, off: Set<string> = new Set()): string[] {
  const out: string[] = [], r = j.run ?? {}, kind = Object.keys(r)[0] ?? 'none', p = r.profile;
  const no = (rule: string, why: string) => { if (!off.has(rule)) out.push(why); };
  if (!r.repro && !p?.repro) no('kind', `run.${kind}${p ? ' without a repro' : ''}: pack takes only run.repro or run.profile with a repro`);
  if (p && j.noiseCheck !== false) no('timing', 'timing job (run.profile without noiseCheck false)');
  if (p) for (const k of TIMING_PROFILE) if (p[k] !== undefined && p[k] !== false) no('timing', `profile.${k}: timing, A/B or world change`);
  if (j.releaseDefaults && p && j.noiseCheck !== false) no('timing', 'releaseDefaults timing job');
  if (j.loadProfile || j.loadKind) no('load', `${j.loadProfile ? 'loadProfile' : `loadKind ${j.loadKind}`}: needs its own load`);
  if (j.atlasSet || j.atlasRequires || ATLAS_FILE.test(j.extraAsi?.asi ?? '') || ATLAS_FILE.test(j.modSet ?? '')) no('atlas', 'Atlas (atlasSet / atlasRequires / Atlas asi or modSet): slide, rebase and paging need a clean start');
  const keys = [...Object.keys(j.ini ?? {}), ...Object.keys(j.extraAsi?.ini ?? {})].filter(k => CLOUDED_KEY.test(k));
  if (keys.length) no('clouded', `clouded keys ${keys.join(', ')}`);
  for (const k of ['saveMatrix', 'quitsGame', 'expectHang', 'crashHunt', 'rewindRequire', 'reuseSession'] as const) if (j[k] !== undefined && j[k] !== false) no('kinds', `${k}: ${k === 'reuseSession' ? 'pack sets its own session reuse' : 'needs its own game start'}`);
  if (r.saveReload || r.matrix || r.worldimage || r.rewindGames || r.age) no('kinds', `run.${kind}: save/reload, rewind or worldimage run`);
  if (j.save === 'menu' || j.launch === 'menu' && !j.save) no('kinds', 'menu start');
  const id = r.repro ?? p?.repro, e = id ? libOf(ROOT).find((x: any) => x.id === id) : null;
  if (id && !e) no('kind', `repro ${id} not in repros.json`);
  if (e?.loop) no('timing', `repro ${id} has a loop (arms / stop rule): run it solo`);
  if (e?.save === 'menu') no('kinds', `repro ${id} needs the main menu`);
  const bad = [...new Set<string>((e?.steps ?? []).map((s: any) => s.cmd).filter((c: string) => FORBIDDEN_STEP.test(c ?? '')))];
  if (bad.length) no('steps', `repro ${id} steps ${bad.join(', ')} save, load, travel or change the household`);
  return out;
}

// minutes a job takes from the load: the profile window or the repro's fixed waits (whatever is longer), at least 1
// shortcut: steps after an until/waitUntil step are not counted (queue.ts fixedStepMin rule); a job key packMin would override it if ever needed
export function packMinutes(j: any, e: any): number {
  let s = 0;
  for (const t of e?.steps ?? []) { if (t.until || t.waitUntil) break; s += t.waitS ?? 0; }
  return Math.max(1, j.run?.profile?.minutes ?? 0, e?.watch?.minutes ?? 0, Math.ceil(s / 6) / 10);
}

// switches a job sets at run time (profile fixesOn / fixesOff, repro patches / native_set step args): its "arm" in the spool rules
const armOf = (j: any, e: any): Arm[] => {
  const set: Record<string, unknown> = {}, p = j.run?.profile ?? {};
  for (const [k, v] of [['fixesOn', true], ['fixesOff', false]] as const) for (const n of String(p[k] ?? '').split(',').filter(Boolean)) set[n.trim()] = v;
  for (const s of e?.steps ?? []) if ((s.cmd === 'patches' || s.cmd === 'native_set') && s.args && typeof s.args === 'object') Object.assign(set, s.args);
  return [{ name: 'def', set }];
};
export function toSpool(j: any, at: number, start: string, save: string, libOf: Lib = lib): SpoolJob {
  const id = j.run?.repro ?? j.run?.profile?.repro, e = libOf(ROOT).find((x: any) => x.id === id);
  return { id: j.id, repros: id ? [id] : [], save, start, arms: armOf(j, e), earlyfix: [], minutes: packMinutes(j, e), at };
}

// queue order -> pack plan: each maximal run of consecutive jobs with the same "pack" group is packed (spool rules); a load of 2+
// jobs gets packLoad "<group>#<n>" (queue.ts keyOf + session reuse), its jobs back to back; a load of one job runs solo
export function planPacks<J extends { id: string; pack?: string; packLoad?: string; rewind?: false }>(jobs: J[], info: (j: J) => { start: string; save: string }, libOf: Lib = lib, maxMin = PACK_MAX_MIN, off: Set<string> = new Set()): { jobs: J[]; lines: string[] } {
  const outJobs: J[] = [], lines: string[] = [];
  for (let i = 0; i < jobs.length;) {
    const g = jobs[i].pack;
    let k = i + 1;
    while (g && k < jobs.length && jobs[k].pack === g) k++;
    if (!g) { outJobs.push(jobs[i]); i = k; continue; }
    const run = jobs.slice(i, k), byId = new Map(run.map(x => [x.id, x]));
    const { loads, why } = pack(run.map((x, n) => { const f = info(x); return toSpool(x, n, f.start, f.save, libOf); }), maxMin, libOf, off);
    loads.forEach((l, n) => {
      const solo = l.jobs.length < 2, load = `${g}#${n + 1}`;
      for (const s of l.jobs) {
        const x = { ...byId.get(s.id)! };
        if (solo) { delete x.packLoad; lines.push(`pack ${g}: ${x.id} runs solo (${why[x.id] ?? 'no other job of the group fits with it'})`); }
        else { x.packLoad = load; x.rewind = false; }
        outJobs.push(x);
      }
      if (!solo) lines.push(`pack ${load}: ${l.jobs.map(s => s.id).join(', ')} in one load (${Math.round(l.minutes * 10) / 10} min of jobs, cap ${maxMin})`);
    });
    i = k;
  }
  return { jobs: outJobs, lines };
}

// a crash or hang at jobs[n] ends its load: every later job of that load becomes a VOID row (packVoided) plus one solo rerun
// "<id>-solo"; a relaunch copy of the crashed job (kcOf / retryOf) just loses its packLoad. Returns the ids voided.
export function voidRest<J extends { id: string; pack?: string; packLoad?: string; packVoided?: string; kcOf?: string; retryOf?: string }>(jobs: J[], n: number, why: string): string[] {
  const load = jobs[n]?.packLoad, voided: string[] = [];
  if (!load) return voided;
  for (let i = n + 1; i < jobs.length; i++) {
    const x = jobs[i];
    if (x.packLoad !== load || x.packVoided) continue;
    if (x.kcOf || x.retryOf) { const c = { ...x }; delete c.packLoad; delete c.pack; jobs[i] = c; continue; }
    const solo = { ...x, id: `${x.id}-solo`, retryOf: x.id }; delete solo.packLoad; delete solo.pack;
    jobs.splice(i, 1, { ...x, packVoided: `VOID: pack ${load}: ${why} before this job: run void, relaunched once solo as ${solo.id}` }, solo);
    voided.push(x.id); i++;
  }
  return voided;
}

function selfCheck() {
  // his fixtures (PR #893 selfCheck), job objects instead of job files
  const L: any[] = [
    { id: 'r1', save: 'Baseline-BP', area: [0, 0], steps: [{ cmd: 'x', args: { sim: 'Ann' } }] },
    { id: 'r2', save: 'Baseline-BP', area: [100, 0], steps: [] },
    { id: 'r3', save: 'Baseline-BP', area: [400, 0], steps: [{ cmd: 'x', args: { sim: 'Ann' } }] },
    { id: 'r4', save: 'Baseline-BP', area: [800, 0], steps: [] },
    { id: 'p1', save: 'any world (pure check)', steps: [] }, { id: 'p2', save: 'any world (pure check)', steps: [] },
    { id: 's1', save: 'Baseline-SV', steps: [] }, { id: 'n1', save: 'Baseline-BP', area: 'services', steps: [] },
    { id: 'n2', save: 'Baseline-BP', area: 'services', steps: [] }, { id: 'lp', save: 'Baseline-BP', loop: {} },
    { id: 'sv', save: 'Baseline-SV', steps: [{ cmd: 'save_game' }] }, { id: 'ps', save: 'Baseline-SV', steps: [{ cmd: 'patches', args: { gohome: true } }, { cmd: 'patches', args: {} }] },
  ];
  const lo = () => L, saveOf = (r: string) => { const s = L.find(e => e.id === r)!.save; return /pure check/.test(s) ? ANY : s; };
  const mk = (j: any, at: number): SpoolJob => ({ minutes: 5, earlyfix: [], arms: [{ name: 'def' }], ...j, save: j.save ?? saveOf(j.repros[0]), at });
  const ids = (l: Load) => l.jobs.map(j => j.id).join(',');
  // each rule: [name, jobs, check]; the check must hold with the rule and fail with the rule switched off (mutation proof)
  const rules: [string, SpoolJob[], (p: ReturnType<typeof pack>) => boolean][] = [
    ['area', [mk({ id: 'a', repros: ['r1'] }, 1), mk({ id: 'b', repros: ['r2'] }, 2), mk({ id: 'c', repros: ['r4'] }, 3)], p => ids(p.loads[0]) === 'a,c' && ids(p.loads[1]) === 'b' && /150 m/.test(p.why.b ?? '')],
    ['sims', [mk({ id: 'a', repros: ['r1'] }, 1), mk({ id: 'b', repros: ['r3'] }, 2)], p => p.loads.length === 2 && /share Sim Ann/.test(p.why.b ?? '')],
    ['area', [mk({ id: 'a', repros: ['n1'] }, 1), mk({ id: 'b', repros: ['n2'] }, 2)], p => p.loads.length === 2 && /area services/.test(p.why.b ?? '')],
    ['save', [mk({ id: 'a', repros: ['p1'] }, 1), mk({ id: 'b', repros: ['r1'] }, 2), mk({ id: 'c', repros: ['s1'] }, 3), mk({ id: 'd', repros: ['p2'] }, 4)], p => ids(p.loads[0]) === 'a,b,d' && p.loads[0].save === 'Baseline-BP' && ids(p.loads[1]) === 'c'],
    ['minutes', [mk({ id: 'a', repros: ['p1'], minutes: 20 }, 1), mk({ id: 'b', repros: ['p2'], minutes: 10 }, 2)], p => p.loads.length === 2 && /load full/.test(p.why.b ?? '')],
    ['earlyfix', [mk({ id: 'a', repros: ['p1'], earlyfix: ['x'] }, 1), mk({ id: 'b', repros: ['p2'], earlyfix: ['x:false'] }, 2)], p => p.loads.length === 2 && /earlyfix x/.test(p.why.b ?? '')],
    ['arms', [mk({ id: 'a', repros: ['p1'], earlyfix: ['y'] }, 1), mk({ id: 'b', repros: ['p2'], arms: [{ name: 'off', set: { y: false } }, { name: 'on', set: { y: true } }] }, 2)], p => p.loads.length === 2 && /switch y/.test(p.why.b ?? '')],
    ['start', [mk({ id: 'a', repros: ['p1'], fixes: '/x.package' }, 1), mk({ id: 'b', repros: ['p2'] }, 2)], p => p.loads.length === 2 && /fixes package/.test(p.why.b ?? '')],
    ['start', [mk({ id: 'a', repros: ['s1'], start: 'k1' }, 1), mk({ id: 'b', repros: ['s1'], start: 'k2' }, 2)], p => p.loads.length === 2 && /game start differs/.test(p.why.b ?? '')],
    ['save', [mk({ id: 'b', repros: ['p2'] }, 9), mk({ id: 'a', repros: ['p1'], world: 'IslaParadiso.world' }, 1)], p => p.loads[0].jobs[0].id === 'a' && p.loads.length === 2 && /world/.test(p.why.b ?? '')],
  ];
  for (const [name, js, ok] of rules) {
    assert.ok(ok(pack(js, PACK_MAX_MIN, lo)), `rule ${name}`);
    assert.ok(!ok(pack(js, PACK_MAX_MIN, lo, new Set([name]))), `mutation: rule ${name} off must break its fixture`);
  }
  // refusals: allowed fix-check shapes pass; every forbidden kind is refused, and each fixture fails to refuse with its rule off
  const fix = { id: 'f', save: 'Baseline-SV', noiseCheck: false, run: { profile: { minutes: 5, repro: 's1', fixesOn: 'gohome' } } };
  assert.deepEqual(packRefusals(fix, lo), []);
  assert.deepEqual(packRefusals({ id: 'g', run: { repro: 's1' } }, lo), []);
  assert.deepEqual(packRefusals({ id: 'g', run: { repro: 'ps' } }, lo), [], 'patches steps are allowed (the carry-over check restores switches)');
  const refuse: [string, any, RegExp][] = [
    ['timing', { ...fix, noiseCheck: undefined }, /timing job/],
    ['timing', { ...fix, run: { profile: { ...fix.run.profile, ab: 'gohome' } } }, /profile\.ab/],
    ['timing', { ...fix, releaseDefaults: true, noiseCheck: true }, /releaseDefaults timing/],
    ['timing', { id: 'g', run: { repro: 'lp' } }, /has a loop/],
    ['load', { ...fix, loadProfile: true }, /loadProfile/],
    ['load', { ...fix, loadKind: 'slide' }, /loadKind slide/],
    ['atlas', { ...fix, atlasSet: 'x' }, /Atlas/],
    ['atlas', { ...fix, extraAsi: { asi: 'game-copy/atlas.asi.m1204' } }, /Atlas/],
    ['clouded', { ...fix, ini: { 'PagedLots.CloudedBudgetMs': 4 } }, /clouded keys PagedLots\.CloudedBudgetMs/],
    ['clouded', { ...fix, ini: { 'Rings.EdgeClouds': 1 } }, /clouded keys/],
    ['kinds', { ...fix, saveMatrix: {} }, /saveMatrix/],
    ['kinds', { ...fix, rewindRequire: 'rewind' }, /rewindRequire/],
    ['kinds', { ...fix, quitsGame: true }, /quitsGame/],
    ['kinds', { id: 'g', save: 'S', run: { worldimage: { captures: 1 } } }, /rewind or worldimage run/],
    ['kinds', { id: 'g', save: 'S', run: { saveReload: ['a'] } }, /save\/reload/],
    ['kind', { id: 'g', save: 'S', run: { script: ['x.ts'] } }, /run\.script: pack takes only/],
    ['steps', { id: 'g', run: { repro: 'sv' } }, /steps save_game/],
  ];
  for (const [rule, j, re] of refuse) {
    assert.match(packRefusals(j, lo).join('; '), re, `refusal ${rule}: ${re}`);
    assert.doesNotMatch(packRefusals(j, lo, new Set([rule])).join('; '), re, `mutation: refusal ${rule} off`);
  }
  // regex cases against real step names and ini keys (repros.json, queues)
  for (const c of ['save_game', 'save_watch', 'load_save', 'load_world', 'fresh_world', 'main_menu', 'travel_home', 'travel_vacation', 'travel_university', 'travel_future', 'switch_household', 'uni_move_in', 'enter_play_flow']) assert.match(c, FORBIDDEN_STEP);
  for (const c of ['patches', 'reflect_call', 'set_speed', 'sim_go_home', 'save_game_x', 'go_here', 'houseboat_move', 'native_set', 'mem_mark']) assert.doesNotMatch(c, FORBIDDEN_STEP);
  for (const c of ['PagedLots.CloudedBudgetMs', 'Rings.EdgeClouds', 'Rings.MaxClouds', 'Clouded.Enable']) assert.match(c, CLOUDED_KEY);
  for (const c of ['Diag.Verbose', 'Fixes.GoHome', 'Throttle.RingsAll']) assert.doesNotMatch(c, CLOUDED_KEY);
  for (const c of ['game-copy/atlas.asi.m1204', 'game-copy/boundless-atlas/atlas.asi']) assert.match(c, ATLAS_FILE);
  assert.doesNotMatch('game-copy/ts3native.asi.m1204u', ATLAS_FILE);
  // plan: consecutive same-group jobs pack; a clashing one runs solo; a job outside the group splits the run
  const q = [{ id: 'a', pack: 'g', run: { repro: 'r1' } }, { id: 'b', pack: 'g', run: { repro: 'r2' } }, { id: 'c', pack: 'g', run: { repro: 'r4' } }, { id: 'd', run: { repro: 'r4' } }, { id: 'e', pack: 'g', run: { repro: 'r4' } }] as any[];
  const pl = planPacks(q, () => ({ start: 'k', save: 'Baseline-BP' }), lo);
  assert.deepEqual(pl.jobs.map(x => `${x.id}:${x.packLoad ?? '-'}`), ['a:g#1', 'c:g#1', 'b:-', 'd:-', 'e:-']);
  assert.ok(pl.jobs[0].rewind === false && pl.jobs[2].rewind === undefined, 'packed jobs leave rewind groups');
  assert.match(pl.lines.join('\n'), /b runs solo \(not with a: r1 and r2 under 150 m apart\)/);
  assert.deepEqual(planPacks(q, () => ({ start: 'k', save: 'Baseline-BP' }), lo, PACK_MAX_MIN, new Set(['area'])).jobs.map(x => x.packLoad ?? '-'), ['g#1', 'g#1', 'g#1', '-', '-'], 'mutation: area off packs b');
  const fo = (id: string, on: string) => ({ id, pack: 'h', run: { profile: { minutes: 5, repro: 'p1', fixesOn: on } } });
  const st = () => ({ start: 'k', save: ANY });
  assert.match(planPacks([fo('x', 'z,w'), fo('y', 'z')], st, lo).lines.join('\n'), /y runs solo \(not with x: switch z is an arm switch of x and set by y\)/, 'fixesOn counts as an arm switch');
  assert.equal(planPacks([fo('x', 'z,w'), fo('y', 'z')], st, lo, PACK_MAX_MIN, new Set(['arms'])).jobs[1].packLoad, 'h#1', 'mutation: arms off packs y');
  // per-job log segmentation: a packed job's ts3native.log copy is the start-up part plus its own lines (queue.ts logCopy at
  // sess.logOff / jobLogOff), so logRequire / logForbid never see a neighbour's lines
  const startup = 'ts3native 0.36.400 hook OK\n', la = 'gohome: fixed Ann\n', lb = 'doorgen: rebuilt 3\n';
  const buf = Buffer.from(startup + la + lb), seg = (from: number) => logCopy(buf, startup.length, from).toString();
  assert.equal(seg(startup.length + la.length), startup + lb, 'job b: start-up + own lines only');
  assert.equal(seg(startup.length), startup + la + lb, 'job a (first after the load) keeps its lines');
  assert.match(buf.toString(), /gohome: fixed/, 'mutation: the whole log (no segment) would show job a\'s line to job b');
  // VOID on crash: the rest of the load is void + solo once; a kc relaunch copy only leaves the pack; other loads untouched
  const vj: any[] = [{ id: 'a', packLoad: 'g#1' }, { id: 'a-kc', packLoad: 'g#1', kcOf: 'a' }, { id: 'b', packLoad: 'g#1' }, { id: 'c', packLoad: 'g#1' }, { id: 'd', packLoad: 'g#2' }];
  assert.deepEqual(voidRest(vj, 0, 'a crashed'), ['b', 'c']);
  assert.deepEqual(vj.map(x => `${x.id}:${x.packLoad ?? '-'}:${x.packVoided ? 'V' : ''}`), ['a:g#1:', 'a-kc:-:', 'b:g#1:V', 'b-solo:-:', 'c:g#1:V', 'c-solo:-:', 'd:g#2:']);
  assert.match(vj[2].packVoided, /^VOID: pack g#1: a crashed before this job: run void, relaunched once solo as b-solo$/);
  assert.equal(vj[3].retryOf, 'b');
  assert.deepEqual(voidRest(vj, 3, 'b-solo crashed'), [], 'a solo rerun voids nothing (once only)');
  assert.deepEqual(voidRest([{ id: 'x' }, { id: 'y', packLoad: 'g#1' }], 0, 'x crashed'), [], 'mutation guard: a job outside a pack voids nothing');
  assert.ok(lib('').length > 0, 'repros.json readable');
  console.log('spool self-check OK');
}

if (import.meta.main) {
  if (process.argv.length <= 2 || process.argv[2] === '--self-check') selfCheck();
  else { console.error('usage: spool.ts [--self-check] (queue.ts runs packs: job key "pack", docs/906 §5)'); process.exit(2); }
}
