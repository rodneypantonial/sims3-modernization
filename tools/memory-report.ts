// Player / soak memory report (docs/191 "Player memory lines", docs/188 §7): reads one ts3native.log ([MemDiag] Light,
// ts3native 0.36.79+, release default on, or the full [MemDiag]) and prints, per metric:
//   - per load: the value at each world load (travel arrival included) and the change against the previous load
//   - over time: first -> last over the play samples, MB (or count) per hour, and a verdict
//       leak?   keeps growing: it still rises in the last third of the session and in most steps
//       cache   grew, then flat (a plateau: a cache filling to its size)
//       flat / falls
//   - destroyed-but-alive ("diag: memsus alive" lines): destroyed objects that survived 2+ GCs, by type, first -> last
//   - object counts by type per load ("diag: memsus types" lines)
//   - types tied to mods: "<assembly>/<class>" types matched to the script packages and assemblies the log lists
//   - type growth ("typegrowth:" lines, [MemDiag] TypeGrowth, docs/199) and GC size ("gcsize:" lines, [GC] SqrtHeapLimit)
// Reuses tools/mem-report.ts's line parser (diag: mem + memsus counts merged by sample number).
//   node tools/memory-report.ts <ts3native.log> [--json]
//   node tools/memory-report.ts --self-check
import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { parseArgs } from 'node:util';
import assert from 'node:assert/strict';
import { parseLog, type Sample } from './mem-report.ts';

// metrics shown (MB unless counts); others in the line are kept in --json only
export const METRICS: { key: string; label: string; count?: boolean }[] = [
  { key: 'wCom', label: 'commit' }, { key: 'priv', label: 'private' }, { key: 'big', label: 'largest free' },
  { key: 'rc', label: 'resource cache' }, { key: 'gcHeap', label: 'Mono heap' }, { key: 'eaDir', label: 'EA direct blocks' },
  { key: 'rest', label: 'unattributed' },
  ...['cc', 'ppc', 'etRef', 'gsc', 'mapv', 'wq', 'wpl', 'ogs', 'smh'].map((key) => ({ key, label: `handlers ${key}`, count: true })),
  { key: 'alive', label: 'destroyed but alive', count: true },
];

type Alive = { at: number; seen: number; trk: number; freed: number; alive: number; hook: number; ms: number; top: Record<string, number> };
type Types = { at: number; n: number; kinds: number; ms: number; top: Record<string, number> };
// [MemDiag] TypeGrowth (docs/199): top entries name:KB:+dKB:rank:phases, "*" = Cork candidate
type TgCls = { name: string; kb: number; dkb: number; rank: number; phases: number; cand: boolean };
type TgPass = { n: number; gc: number; objs: number; mb: number; marked: number; classes: number; census: number; graph: number; top: TgCls[]; holders: Record<string, Record<string, number>> };
// [GC] SqrtHeapLimit (docs/199)
type GcSize = { gc: number; mode: number; live: number; limit: number; heap: number; alloc: number; speed: number; gcMs: number; grewMB: number; forced: number; wouldFree: number; walkMs: number };

const kv = (s: string) => Object.fromEntries([...s.matchAll(/(\w+)=(\S+)/g)].map((m) => [m[1], m[2]]));
const topOf = (s?: string) => Object.fromEntries((s && s !== '-' ? s.split(',') : []).map((e) => {
  const i = e.lastIndexOf(':');
  return [e.slice(0, i), Number(e.slice(i + 1))];
}));

export function readLog(text: string) {
  const { run, samples } = parseLog(text);
  const alive: Alive[] = [], types: Types[] = [], loads: string[] = [], tg: TgPass[] = [], gcsize: GcSize[] = [];
  let packages: string[] = [], assemblies: string[] = [], lastN = 0;
  for (const line of text.split(/\r?\n/)) {
    const m = /^diag: mem #(\d+) /.exec(line);
    if (m) { lastN = Number(m[1]); continue; }
    let x = /^diag: memsus alive: (.*)$/.exec(line);
    if (x) {
      const v = kv(x[1]);
      alive.push({ at: lastN, seen: +v.seen, trk: +v.trk, freed: +v.freed, alive: +v.alive, hook: +v.hook, ms: +v.ms, top: topOf(v.top) });
      const s = samples.find((y) => y.n === lastN);
      if (s && s.v.alive === undefined) s.v.alive = +v.alive;
      continue;
    }
    x = /^diag: memsus types: (.*)$/.exec(line);
    if (x) { const v = kv(x[1]); types.push({ at: lastN, n: +v.n, kinds: +v.kinds, ms: +v.ms, top: topOf(v.top) }); continue; }
    x = /^typegrowth: #(\d+) (.*?) top=(.*)$/.exec(line);
    if (x) {
      const v = kv(x[2]);
      const top = (x[3] ? x[3].split(',') : []).map((e) => {
        const f = e.split(':'), cand = f[0].startsWith('*');
        return { name: cand ? f[0].slice(1) : f[0], kb: +f[1], dkb: +f[2], rank: +f[3], phases: +f[4], cand };
      });
      tg.push({ n: +x[1], gc: +v.gc, objs: +v.objs, mb: +v.MB, marked: +v.marked, classes: +v.classes, census: +v.census, graph: +v.graph, top, holders: {} });
      continue;
    }
    x = /^typegrowth: holders #(\d+) (\S+) KB=\S+ <-(.*)$/.exec(line);
    if (x) {
      const n = +x[1], pass = tg.find((t) => t.n === n);
      if (pass) pass.holders[x[2]] = topOf(x[3].trim().split(' ').filter(Boolean).join(','));
      continue;
    }
    x = /^gcsize: (.*)$/.exec(line);
    if (x) {
      const v = kv(x[1]);
      gcsize.push({ gc: +v.gc, mode: +v.mode, live: +v.live, limit: +v.limit, heap: +v.heap, alloc: +v.alloc, speed: +v.speed, gcMs: +v.gcMs,
        grewMB: +v.grewMB, forced: +v.forced, wouldFree: +v.wouldFree, walkMs: +v.walkMs });
      continue;
    }
    x = /^ts3fixes: world: ([^,]+),/.exec(line);
    if (x) { loads.push(x[1]); continue; }
    x = /^diag: script mods \(S3SA packages\): (.*)$/.exec(line);
    if (x) { packages = x[1].split(', ').map((p) => p.trim()); continue; }
    x = /^ts3fixes: script assemblies \(\d+\): (.*)$/.exec(line);
    if (x) assemblies = x[1].split(', ').map((a) => a.trim().split(/\s+/)[0]);
  }
  return { run, samples: samples.sort((a, b) => a.n - b.n), alive, types, loads, packages, assemblies, tg, gcsize };
}

// leak? / cache / flat / falls over one series (values in time order); thr = change that matters (MB or count)
export function verdict(vals: number[], thr: number): string {
  if (vals.length < 3) return 'too few samples';
  const first = vals[0], last = vals[vals.length - 1], g = last - first;
  if (Math.abs(g) < thr) return 'flat';
  if (g < 0) return 'falls';
  const third = vals[Math.floor((vals.length - 1) * 2 / 3)], late = last - third;
  let ups = 0;
  for (let i = 1; i < vals.length; i++) if (vals[i] - vals[i - 1] > 0) ups++;
  return late >= Math.max(thr / 2, g / 4) && ups >= (vals.length - 1) * 0.6 ? 'leak? (keeps growing)' : 'cache (plateau)';
}

const norm = (s: string) => s.toLowerCase().replace(/\.package$/, '').replace(/[^a-z0-9]/g, '');
// "<assembly>/<class>" -> the script package that most likely holds the assembly (name containment, either way)
export function modOf(type: string, packages: string[]): string {
  const i = type.indexOf('/');
  if (i < 0) return 'EA';
  const asm = norm(type.slice(0, i));
  const p = packages.find((x) => { const n = norm(x); return n.includes(asm) || (asm.length > 4 && asm.includes(n)); })
    ?? packages.find((x) => { const n = norm(x); return asm.length > 4 && n.length > 4 && (n.includes(asm.slice(0, 5)) || asm.includes(n.slice(0, 5))); });
  return p ? `${type.slice(0, i)} (${p})` : `${type.slice(0, i)} (package not listed)`;
}

const fmt = (x: number) => (Math.abs(x) >= 100 ? x.toFixed(0) : x.toFixed(1));

export function report(text: string): string {
  const r = readLog(text), out: string[] = [];
  out.push(`run ${r.run ?? '(no ts3native header)'}: ${r.samples.length} memory samples, ${r.loads.length} world loads (${r.loads.join(' -> ') || '-'}), ${r.alive.length} alive lines`);
  if (!r.samples.length) { out.push('no "diag: mem" lines: [MemDiag] Light off or ts3native older than 0.36.69'); return out.join('\n'); }
  const loadS = r.samples.filter((s) => s.tag === 'load'), play = r.samples.filter((s) => s.tag !== 'selftest');  // marks and saves too: a short session may have no periodic sample
  out.push('', 'metric | per load (value, change vs previous load) | over time first -> last, per hour | verdict');
  for (const m of METRICS) {
    const pts = play.filter((s) => typeof s.v[m.key] === 'number');
    if (!pts.length) continue;
    const vals = pts.map((s) => s.v[m.key] as number);
    const per = loadS.filter((s) => typeof s.v[m.key] === 'number').map((s, i, a) => {
      const v = s.v[m.key] as number, p = i ? a[i - 1].v[m.key] as number : null;
      return `${s.ev ? `[${s.ev}] ` : ''}${fmt(v)}${p === null ? '' : ` (${v - p >= 0 ? '+' : ''}${fmt(v - p)})`}`;
    }).join(', ');
    const a = pts[0], b = pts[pts.length - 1], dt = a.t !== undefined && b.t !== undefined ? (b.t - a.t) / 3600 : 0;
    const ph = dt > 0 ? `, ${(vals[vals.length - 1] - vals[0]) / dt >= 0 ? '+' : ''}${fmt((vals[vals.length - 1] - vals[0]) / dt)}/h` : '';
    // largest free shrinking is the bad direction: judge its negation
    const v = verdict(m.key === 'big' ? vals.map((x) => -x) : vals, m.count ? 2 : 8);
    out.push(`${m.label} (${m.key}${m.count ? '' : ', MB'}) | ${per || '-'} | ${fmt(vals[0])} -> ${fmt(vals[vals.length - 1])}${ph} | ${m.key === 'big' ? v.replace('growing', 'shrinking') : v}`);
  }
  if (r.alive.length) {
    const f = r.alive[0], l = r.alive[r.alive.length - 1];
    out.push('', `destroyed but alive (1 in 32 destroys tracked, alive = survived 2+ GCs): hook ${l.hook ? 'on' : 'NOT applied'}, destroys seen ${l.seen}, tracked ${l.trk}, freed ${l.freed}, alive ${f.alive} -> ${l.alive} (${verdict(r.alive.map((x) => x.alive), 2)}), read ${Math.max(...r.alive.map((x) => x.ms)).toFixed(2)} ms max`);
    const keys = [...new Set(r.alive.flatMap((x) => Object.keys(x.top)))];
    const rows = keys.map((k) => ({ k, first: f.top[k] ?? 0, last: l.top[k] ?? 0, max: Math.max(...r.alive.map((x) => x.top[k] ?? 0)), series: r.alive.map((x) => x.top[k] ?? 0) }))
      .sort((x, y) => y.last - x.last || y.max - x.max);
    for (const x of rows.slice(0, 12)) out.push(`  ${x.k}: ${x.first} -> ${x.last} (max ${x.max}) ${verdict(x.series, 2)}; ${modOf(x.k, r.packages)}`);
  }
  for (const t of r.types) {
    out.push('', `object types after load (sample #${t.at}): ${t.n} objects, ${t.kinds} types, read ${t.ms.toFixed(1)} ms`);
    for (const [k, n] of Object.entries(t.top)) out.push(`  ${k}: ${n}; ${modOf(k, r.packages)}`);
  }
  if (r.tg.length) {
    const ms = r.tg.map((t) => t.census + t.graph), l = r.tg[r.tg.length - 1];
    out.push('', `type growth (Cork, docs/199): ${r.tg.length} passes, pass ms avg ${fmt(ms.reduce((a, b) => a + b, 0) / ms.length)} max ${fmt(Math.max(...ms))} (census max ${fmt(Math.max(...r.tg.map((t) => t.census)))}, graph max ${fmt(Math.max(...r.tg.map((t) => t.graph)))}); live managed ${fmt(r.tg[0].mb)} -> ${fmt(l.mb)} MB, objects ${r.tg[0].objs} -> ${l.objs}, classes ${l.classes}`);
    const cands = [...new Set(r.tg.flatMap((t) => t.top.filter((c) => c.cand).map((c) => c.name)))];
    out.push(`  candidates (phases >= 2, rank > threshold, any pass): ${cands.length ? cands.join(', ') : 'none'}`);
    for (const c of l.top) {
      const first = r.tg.flatMap((t) => t.top).find((y) => y.name === c.name)!;
      const h = l.holders[c.name];
      out.push(`  ${c.cand ? '*' : ' '}${c.name}: ${fmt(first.kb)} -> ${fmt(c.kb)} KB, rank ${c.rank.toFixed(1)}, phases ${c.phases}${h ? `; held by ${Object.entries(h).slice(0, 4).map(([k, v]) => `${k} ${fmt(v)} KB`).join(', ')}` : ''}`);
    }
  }
  if (r.gcsize.length) {
    const g = r.gcsize, f = g[0], l = g[g.length - 1], sum = (k: keyof GcSize) => g.reduce((a, b) => a + b[k], 0);
    out.push('', `GC size (square-root rule, docs/199, mode ${[...new Set(g.map((x) => x.mode))].join('/')}): ${g.length} lines; live ${fmt(f.live)} -> ${fmt(l.live)} MB, limit ${fmt(f.limit)} -> ${fmt(l.limit)}, heap ${fmt(f.heap)} -> ${fmt(l.heap)} (max ${fmt(Math.max(...g.map((x) => x.heap)))}); alloc ${fmt(sum('alloc') / g.length)} MB/s, speed ${fmt(sum('speed') / g.length)} MB/s avg; grown by the rule ${fmt(sum('grewMB'))} MB, forced (collect_or_expand to the game) ${sum('forced')}, GC ms/cycle avg ${fmt(sum('gcMs') / g.length)}, walk ms max ${fmt(Math.max(...g.map((x) => x.walkMs)))}, would free (above the limit) last ${fmt(l.wouldFree)} MB`);
  }
  const mods = [...new Set([...r.alive.flatMap((x) => Object.keys(x.top)), ...r.types.flatMap((x) => Object.keys(x.top))].filter((k) => k.includes('/')))];
  out.push('', `mod types seen: ${mods.length ? mods.map((k) => modOf(k, r.packages)).filter((v, i, a) => a.indexOf(v) === i).join('; ') : 'none (EA types only)'}`);
  if (r.assemblies.length) out.push(`script assemblies in the log: ${r.assemblies.join(', ')}`);
  return out.join('\n');
}

function selfCheck() {
  assert.equal(verdict([100, 110, 120, 130, 140, 150], 8), 'leak? (keeps growing)');
  assert.equal(verdict([100, 160, 200, 201, 200, 202], 8), 'cache (plateau)');
  assert.equal(verdict([100, 101, 100, 102], 8), 'flat');
  assert.equal(verdict([100, 80, 60], 8), 'falls');
  assert.equal(verdict([1, 2], 8), 'too few samples');
  const pk = ['NRaas_Overwatch.package', 'ts3fixes.package', 'simler90GameplayCoreMod-UPDATE242-Steam.package'];
  assert.equal(modOf('Sim', pk), 'EA');
  assert.equal(modOf('NRaasOverwatch/StuckCheck', pk), 'NRaasOverwatch (NRaas_Overwatch.package)');
  assert.equal(modOf('Ts3Fixes/X', pk), 'Ts3Fixes (ts3fixes.package)');
  assert.match(modOf('simler90Extras/Y', pk), /simler90GameplayCoreMod/);
  assert.match(modOf('Unknown/Z', pk), /package not listed/);
  const mem = (n: number, tag: string, ev: string, priv: number, rc: number, t: number) =>
    `diag: mem #${n} ${tag}${ev ? ` ev=${ev}` : ''} priv=${priv} wPriv=${priv - 40} wCom=${priv + 500} free=1600 big=${3000 - priv}? img=400? map=100 stkRes=98 stkCom=10.0? miRes=192 miCom=60 eaDir=160? eaDirN=110? rp=0.0 pl=0.0? sp=0.0? gcHeap=350? gcFree=70? gcN=359? rc=${rc}? rcCold=30? rcBudget=200? rcN=1000? anim=4.0? rest=900? t=${t}`;
  const sus = (n: number, tag: string, wq: number) => `diag: memsus #${n} ${tag} cc=100 ccIcon=0? ppc=3 etRef=1 gsc=5 mapv=40 wq=${wq} wpl=2 ogs=5 smh=0? gcCnt=${380 + n} rdMs=0.25 lag=100 t=${n * 300}`;
  const alive = (k: number) => `diag: memsus alive: seen=${k * 300} trk=${k * 9} freed=${k * 5} alive=${k * 2} hook=1 ms=0.40 top=Ingredient:${k},NRaasOverwatch/Thing:${k - 1},Plate:1`;
  const lines = ['ts3native 0.36.79 2026-10-26 09:00:00',
    'diag: script mods (S3SA packages): NRaas_Overwatch.package, ts3fixes.package',
    'ts3fixes: script assemblies (2): NRaasOverwatch  3f0d4148, Ts3Fixes  a8848799',
    'ts3fixes: world: Bridgeport.world, lots 83 (residential 46), objects 10837'];
  for (let i = 1; i <= 7; i++) {
    lines.push(mem(i, i === 1 ? 'load' : 'periodic', '', 1500 + i * 20, i < 4 ? 170 + i * 60 : 360, i * 300), sus(i, i === 1 ? 'load' : 'periodic', 8 + i), alive(i));
    if (i === 1) lines.push('diag: memsus types: n=10837 kinds=300 ms=12.50 top=Sim:265,Plate:400,NRaasOverwatch/Thing:3');
  }
  const r = readLog(lines.join('\r\n'));
  assert.equal(r.samples.length, 7);
  assert.equal(r.samples[2].v.wq, 11, 'memsus merged by sample number');
  assert.equal(r.samples[6].v.alive, 14, 'alive merged into its sample');
  assert.equal(r.alive.length, 7);
  assert.deepEqual(r.types[0].top, { Sim: 265, Plate: 400, 'NRaasOverwatch/Thing': 3 });
  assert.deepEqual(r.loads, ['Bridgeport.world']);
  const txt = report(lines.join('\n'));
  assert.match(txt, /private \(priv, MB\) .*\| leak\? \(keeps growing\)/);
  assert.match(txt, /resource cache \(rc, MB\) .*\| cache \(plateau\)/);
  assert.match(txt, /largest free \(big, MB\) .*leak\? \(keeps shrinking\)/);
  assert.match(txt, /handlers wq .*\| leak\? \(keeps growing\)/);
  assert.match(txt, /handlers ppc .*\| flat/);
  assert.match(txt, /destroyed but alive .*alive 2 -> 14/);
  assert.match(txt, /NRaasOverwatch\/Thing: 0 -> 6 .*NRaas_Overwatch\.package/);
  assert.match(txt, /object types after load .*10837 objects/);
  assert.match(report('ts3native 0.36.53 x\nnothing'), /no "diag: mem" lines/);
  const tgl = [...lines,
    'typegrowth: #1 gc=40 objs=900000 MB=150.0 marked=200.0 classes=4000 census=60.0 graph=90.0 top=Sims3.Gameplay.Foo:100:+0:0.0:1,System.String:5000:+0:0.0:1',
    'typegrowth: #2 gc=41 objs=910000 MB=152.0 marked=202.0 classes=4001 census=62.0 graph=95.0 top=*Sims3.Gameplay.Foo:200:+100:150.0:3,System.String:5000:+0:0.0:2',
    'typegrowth: holders #2 Sims3.Gameplay.Foo KB=200 <- Sims3.Gameplay.Foo[]:180 Sims3.Gameplay.Bar:20 other:4',
    'gcsize: gc=40 mode=1 live=200.0 limit=380.0 heap=352.0 alloc=8.00 speed=900 gcMs=120.0 grewMB=0.0 forced=3 wouldFree=0.0 walkMs=2.10',
    'gcsize: gc=50 mode=1 live=210.0 limit=390.0 heap=384.0 alloc=9.00 speed=950 gcMs=100.0 grewMB=32.0 forced=1 wouldFree=0.0 walkMs=2.30'];
  const rt = readLog(tgl.join('\n'));
  assert.equal(rt.tg.length, 2);
  assert.deepEqual(rt.tg[1].top[0], { name: 'Sims3.Gameplay.Foo', kb: 200, dkb: 100, rank: 150, phases: 3, cand: true });
  assert.deepEqual(rt.tg[1].holders['Sims3.Gameplay.Foo'], { 'Sims3.Gameplay.Foo[]': 180, 'Sims3.Gameplay.Bar': 20, other: 4 });
  assert.equal(rt.gcsize.length, 2);
  assert.equal(rt.gcsize[1].grewMB, 32);
  const tt = report(tgl.join('\n'));
  assert.match(tt, /type growth \(Cork, docs\/199\): 2 passes, pass ms avg 154 max 157/);
  assert.match(tt, /candidates .*: Sims3\.Gameplay\.Foo/);
  assert.match(tt, /\*Sims3\.Gameplay\.Foo: 100 -> 200 KB, rank 150\.0, phases 3; held by Sims3\.Gameplay\.Foo\[\] 180 KB/);
  assert.match(tt, /GC size .*heap 352 -> 384 .*grown by the rule 32\.0 MB, forced \(collect_or_expand to the game\) 4/);
  console.log('memory-report self-check ok');
}

if (import.meta.filename === resolve(process.argv[1] ?? '')) {
  const { values, positionals } = parseArgs({ allowPositionals: true, options: { 'self-check': { type: 'boolean' }, json: { type: 'boolean' } } });
  if (values['self-check']) selfCheck();
  else if (!positionals[0]) { console.error('usage: node tools/memory-report.ts <ts3native.log> [--json] | --self-check'); process.exit(2); }
  else {
    const text = readFileSync(positionals[0], 'utf8');
    console.log(values.json ? JSON.stringify(readLog(text), null, 1) : report(text));
  }
}
