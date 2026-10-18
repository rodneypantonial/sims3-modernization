// Report of a routing snapshot P4 shadow run (docs/94 §5 phase P4, §4.3 classes, §13 record): classifies every shadow
// compare into M0-M5, prints the gate G4 verdict per world, a per-IC class table and the first mismatches with diffs.
//   node tools/harness/shadow-compare-report.ts <shadow.jsonl> [...] [--first 10]
//   node tools/harness/shadow-compare-report.ts --self-check
//
// Record (one JSON line per compare, written by the native side at collect; spec = docs/94 §13, keep both in step):
//   { "v": 2, "plan": 1234, "ic": "Plan" | "Replan" | "PlanFromPoint" | "ReplanFromPosition", "world": "BP",
//     "search": "G" | "R", "epoch": 77, "ver": 76,
//     "start": [x, y, z], "goal": [x, y, z],        request: first start record, game's chosen goal record
//     "tie": [0, 3],                                 goal indices of the job's tie set (docs/99 §4.1), [] or absent = no tie
//     "refused": null | "option" | "kind" | "lot" | "epoch" | "<reason>",   set = M4, no copy answer
//     "stale": false,                                a dirty mark for a lot on the path arrived after the cut = M5
//     "nr": 0,                                       v2 (docs/94 §17.4 D5): bits of the non-routing writer families that
//                                                    changed in the window and the plan read (1 physics, 2 terrain swap,
//                                                    4 destroy, 8 lot index, 16 world events 0x0D-0x10, 32 blend, 64 lock
//                                                    keys); a mismatch (M1-M3) with nr != 0 is time skew = M5
//     "gameUs": 812, "jobUs": 640,                   game plan time on the sim thread, our worker job time
//     "game": Answer, "copy": Answer }               copy is null when refused
//   Answer = { "mType": 1, "status": 2, "startIdx": 0, "goalIdx": 3,
//     "paths": [ { "type": "0xC6600B67", "obj": "0x0", "len": 12.5,       PathType hash, path object id, path +0x8C
//                  "o58": ["0x5A1F00000001"],                             path options +0x58 id list (docs/93 §4.4)
//                  "nodes": [[x, y, z, seg, flags, type], ...] } ] }      48-byte node xyz, +0x20, +0x2C; O2 node +0x1C (-1 unknown)
//   Ids are hex strings (u64). Route cost = sum of path len (route +0xA4 is that sum).
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

type Node = [number, number, number, number, number, number];
type Path = { type: string; obj: string; len: number; o58?: string[]; nodes: Node[] };
type Answer = { mType: number; status: number; startIdx: number; goalIdx: number; paths: Path[] };
export type Rec = {
  v: number; plan: number; ic: string; world: string; search: 'G' | 'R'; epoch?: number; ver?: number;
  start?: number[] | null; goal?: number[] | null; tie?: number[]; refused?: string | null; stale?: boolean; nr?: number;
  gameUs: number; jobUs: number; game: Answer; copy: Answer | null;
};
export type Cls = 'M0' | 'M1' | 'M2' | 'M3' | 'M4' | 'M5';

const EPS_POS = 1e-3;  // docs/94 M0: positions within 1e-3
const near = (a: number, b: number) => Math.abs(a - b) <= EPS_POS * Math.max(1, Math.abs(a), Math.abs(b));
const cost = (a: Answer) => a.paths.reduce((s, p) => s + p.len, 0);
const sameSet = (a: string[] = [], b: string[] = []) => a.length === b.length && [...a].sort().join() === [...b].sort().join();

// class plus the diff lines that put it there (empty for M0); v2: a mismatch with non-routing writes in the window is M5
export function classify(r: Rec): { cls: Cls; why: string[] } {
  const k = classifyCopy(r);
  if (r.nr && (k.cls === 'M1' || k.cls === 'M2' || k.cls === 'M3'))
    return { cls: 'M5', why: [`nr 0x${r.nr.toString(16)} (non-routing writes in the window), would be ${k.cls}`, ...k.why] };
  return k;
}

function classifyCopy(r: Rec): { cls: Cls; why: string[] } {
  if (r.refused || !r.copy) return { cls: 'M4', why: [`refused: ${r.refused ?? 'no copy answer'}`] };
  if (r.stale) return { cls: 'M5', why: ['stale version'] };
  const g = r.game, c = r.copy;
  if (g.mType !== c.mType || g.status !== c.status) return { cls: 'M3', why: [`mType/status game ${g.mType}/${g.status} copy ${c.mType}/${c.status}`] };
  if (g.mType !== 1) return { cls: 'M0', why: [] };  // same failure code: status only (docs/93 §8)
  const m2: string[] = [], m1: string[] = [];
  if (g.startIdx !== c.startIdx) m2.push(`start index game ${g.startIdx} copy ${c.startIdx}`);
  if (g.goalIdx !== c.goalIdx) {
    const tie = r.tie ?? [];
    // docs/108 §7, docs/99 §4.1: ties are drawn by the job's RNG, any member of the tie set is a valid answer
    if (tie.includes(g.goalIdx) && tie.includes(c.goalIdx)) return { cls: 'M1', why: [`goal-tie: game ${g.goalIdx} copy ${c.goalIdx}, tie set [${tie}]`] };
    m2.push(`goal index game ${g.goalIdx} copy ${c.goalIdx}${tie.length ? `, tie set [${tie}]` : ''}`);
  }
  if (!near(cost(g), cost(c))) m2.push(`cost game ${cost(g).toFixed(4)} copy ${cost(c).toFixed(4)}`);
  const sig = (a: Answer) => a.paths.map(p => `${p.type}/${p.obj}`).join(' ');
  if (sig(g) !== sig(c)) m2.push(`subpaths game [${sig(g)}] copy [${sig(c)}]`);
  else g.paths.forEach((gp, i) => {
    const cp = c.paths[i];
    if (!sameSet(gp.o58, cp.o58)) m2.push(`path ${i} O+0x58 game [${gp.o58 ?? []}] copy [${cp.o58 ?? []}]`);
    if (!near(gp.len, cp.len)) m1.push(`path ${i} +0x8C game ${gp.len} copy ${cp.len}`);
    if (gp.nodes.length !== cp.nodes.length) { m1.push(`path ${i} node count game ${gp.nodes.length} copy ${cp.nodes.length}`); return; }
    for (let n = 0; n < gp.nodes.length; n++) {
      const a = gp.nodes[n], b = cp.nodes[n], d: string[] = [];
      if (!near(a[0], b[0]) || !near(a[2], b[2])) d.push(`xz ${a[0]},${a[2]} vs ${b[0]},${b[2]}`);
      if (!near(a[1], b[1])) d.push(`y ${a[1]} vs ${b[1]}`);  // docs/99 §12.5: y and +0x20 feed every follow reader
      if (!near(a[3], b[3])) d.push(`+0x20 ${a[3]} vs ${b[3]}`);
      if (a[4] !== b[4]) d.push(`flags 0x${a[4].toString(16)} vs 0x${b[4].toString(16)}`);
      if (a[5] !== b[5]) d.push(`type ${a[5]} vs ${b[5]}`);
      if (d.length) { m1.push(`path ${i} node ${n}: ${d.join('; ')}`); break; }  // first differing node per path
    }
  });
  // end point: last node of the last path against the game's
  const end = (a: Answer) => a.paths.at(-1)?.nodes.at(-1);
  const ge = end(g), ce = end(c);
  if (ge && ce && (!near(ge[0], ce[0]) || !near(ge[2], ce[2])) && !m2.some(s => s.startsWith('goal'))) m2.push(`end point game ${ge[0]},${ge[2]} copy ${ce[0]},${ce[2]}`);
  if (m2.length) return { cls: 'M2', why: [...m2, ...m1] };
  if (m1.length) return { cls: 'M1', why: m1 };
  return { cls: 'M0', why: [] };
}

export type Verdict = { world: string; search: string; n: Record<Cls, number>; compares: number; gameUs: number; jobUs: number;
  m1NonTie: number; verdict: 'PASS' | 'FAIL' | 'OPEN'; reasons: string[] };

// G4 (docs/94 §5): >= 10k compares, M3 = 0, M2 = 0 under G (explained under R), M4 < 5%, worker job time <= game plan time.
// Compares = fresh records with both answers (M0-M3); M4 share is over all records; job time is summed over the compares.
export function gate(world: string, recs: Rec[], minCompares = 10000): Verdict {
  const n = { M0: 0, M1: 0, M2: 0, M3: 0, M4: 0, M5: 0 } as Record<Cls, number>;
  let gameUs = 0, jobUs = 0, m1NonTie = 0;
  const search = [...new Set(recs.map(r => r.search))].join('+');
  for (const r of recs) {
    const { cls, why } = classify(r);
    n[cls]++;
    if (cls === 'M1' && !why[0].startsWith('goal-tie')) m1NonTie++;
    if (cls < 'M4') { gameUs += r.gameUs; jobUs += r.jobUs; }
  }
  const compares = n.M0 + n.M1 + n.M2 + n.M3, fails: string[] = [], open: string[] = [];
  if (compares < minCompares) fails.push(`${compares} compares < ${minCompares}`);
  if (n.M3) fails.push(`M3 = ${n.M3}`);
  if (n.M2) (search === 'R' ? open : fails).push(`M2 = ${n.M2}${search === 'R' ? ' (R: explain each class)' : ''}`);
  if (n.M4 >= 0.05 * recs.length) fails.push(`M4 ${pct(n.M4, recs.length)} >= 5%`);
  if (jobUs > gameUs) fails.push(`job time ${ms(jobUs)} > game plan time ${ms(gameUs)}`);
  // under G the copy runs the game's own code: a non-tie M1 should not happen (docs/94 §4.4 K3 G: M0 every case)
  if (m1NonTie && search !== 'R') open.push(`M1 without a goal tie = ${m1NonTie} under G (read each)`);
  return { world, search, n, compares, gameUs, jobUs, m1NonTie, verdict: fails.length ? 'FAIL' : open.length ? 'OPEN' : 'PASS', reasons: [...fails, ...open] };
}

const pct = (a: number, b: number) => `${b ? (100 * a / b).toFixed(2) : '0.00'}%`;
const ms = (us: number) => `${(us / 1000).toFixed(1)} ms`;

export function report(recs: Rec[], first = 10, minCompares = 10000) {
  const lines: string[] = [], out = (s: string) => lines.push(s);
  const worlds = [...new Set(recs.map(r => r.world))];
  const verdicts = worlds.map(w => gate(w, recs.filter(r => r.world === w), minCompares));
  for (const v of verdicts) {
    const tot = Object.values(v.n).reduce((s, x) => s + x, 0);
    out(`${v.world} (${v.search}): ${tot} records, ${v.compares} compares; ` +
      (['M0', 'M1', 'M2', 'M3', 'M4', 'M5'] as Cls[]).map(c => `${c} ${v.n[c]} (${pct(v.n[c], tot)})`).join(', ') +
      `; M1 goal-tie ${v.n.M1 - v.m1NonTie}; job ${ms(v.jobUs)} vs game ${ms(v.gameUs)}`);
    out(`  G4 ${v.verdict}${v.reasons.length ? ': ' + v.reasons.join('; ') : ''}`);
  }
  out('\nPer IC (all worlds): M0 / M1 / M2 / M3 / M4 / M5');
  const byIc = new Map<string, Record<Cls, number>>();
  const bad: { r: Rec; cls: Cls; why: string[] }[] = [];
  for (const r of recs) {
    const k = classify(r);
    const row = byIc.get(r.ic) ?? { M0: 0, M1: 0, M2: 0, M3: 0, M4: 0, M5: 0 };
    row[k.cls]++; byIc.set(r.ic, row);
    if (k.cls === 'M1' || k.cls === 'M2' || k.cls === 'M3') bad.push({ r, ...k });
  }
  for (const [ic, row] of byIc) out(`  ${ic.padEnd(20)} ${Object.values(row).join(' / ')}`);
  // M3 first, then M2, then M1, file order inside a class
  bad.sort((a, b) => (b.cls > a.cls ? 1 : b.cls < a.cls ? -1 : 0));
  out(`\nFirst ${Math.min(first, bad.length)} of ${bad.length} mismatches (M3, M2, M1):`);
  for (const { r, cls, why } of bad.slice(0, first)) {
    out(`  ${cls} plan ${r.plan} ${r.ic} ${r.world} epoch ${r.epoch ?? '?'} ver ${r.ver ?? '?'} start ${r.start ?? '?'} goal ${r.goal ?? '?'}`);
    for (const w of why) out(`    ${w}`);
  }
  return { lines, verdicts };
}

function selfCheck() {
  const node = (x: number, y = -100, seg = 1, flags = 0, type = 0): Node => [x, y, 0, seg, flags, type];
  const ans = (o: Partial<Answer> = {}): Answer => ({ mType: 1, status: 2, startIdx: 0, goalIdx: 0,
    paths: [{ type: '0xC6600B67', obj: '0x0', len: 2, o58: ['0x1'], nodes: [node(0, 10, 0, 0), node(1), node(2, 10, 1, 8)] }], ...o });
  const rec = (o: Partial<Rec> = {}): Rec => ({ v: 1, plan: 1, ic: 'Replan', world: 'BP', search: 'G', gameUs: 100, jobUs: 50, game: ans(), copy: ans(), ...o });
  const cls = (r: Rec) => classify(r).cls;
  const withNodes = (nodes: Node[], o: Partial<Path> = {}) => ans({ paths: [{ ...ans().paths[0], nodes, ...o }] });
  const base = ans().paths[0].nodes;

  assert.equal(cls(rec()), 'M0');
  assert.equal(cls(rec({ game: ans({ mType: 16, status: 8 }), copy: ans({ mType: 16, status: 8, goalIdx: 4 }) })), 'M0');  // failure: status only
  assert.equal(cls(rec({ refused: 'lot', copy: null })), 'M4');
  assert.equal(cls(rec({ stale: true, copy: ans({ mType: 2 }) })), 'M5');
  assert.equal(cls(rec({ copy: ans({ mType: 16, status: 8 }) })), 'M3');
  assert.equal(cls(rec({ copy: ans({ status: 1 }) })), 'M3');
  // goal ties: any member of the tie set is M1 goal-tie; outside the set M2
  let k = classify(rec({ tie: [0, 2], copy: ans({ goalIdx: 2 }) }));
  assert.equal(k.cls, 'M1'); assert.match(k.why[0], /^goal-tie/);
  assert.equal(cls(rec({ tie: [0, 2], copy: ans({ goalIdx: 3 }) })), 'M2');
  assert.equal(cls(rec({ copy: ans({ goalIdx: 1 }) })), 'M2');
  assert.equal(cls(rec({ copy: ans({ startIdx: 1 }) })), 'M2');
  // cost, subpath type, object id, O+0x58, end point: M2
  assert.equal(cls(rec({ copy: withNodes(base, { len: 2.5 }) })), 'M2');
  assert.equal(cls(rec({ copy: withNodes(base, { type: '0x1' }) })), 'M2');
  assert.equal(cls(rec({ copy: withNodes(base, { obj: '0x5' }) })), 'M2');
  assert.equal(cls(rec({ copy: withNodes(base, { o58: [] }) })), 'M2');
  assert.equal(cls(rec({ copy: withNodes(base, { o58: ['0x1'] }) })), 'M0');  // order-free set compare
  assert.equal(cls(rec({ copy: withNodes([base[0], base[1], node(2.5, 10, 1, 8)]) })), 'M2');
  // same cost and ends, different nodes: M1 (xz, y, +0x20, flags, type, count)
  for (const n of [node(1.5), node(1, 0), node(1, -100, 1.2), node(1, -100, 1, 0x10), node(1, -100, 1, 0, 3)]) {
    k = classify(rec({ copy: withNodes([base[0], n, base[2]]) }));
    assert.equal(k.cls, 'M1', JSON.stringify(n)); assert.match(k.why[0], /^path 0 node 1: /);
  }
  assert.match(classify(rec({ copy: withNodes([base[0], base[1], base[1], base[2]]) })).why[0], /node count game 3 copy 4/);
  assert.equal(cls(rec({ copy: withNodes(base.map(n => [n[0] + 1e-4, ...n.slice(1)] as Node)) })), 'M0');  // within 1e-3
  // v2 nr (docs/94 §17.4 D5): a mismatch with non-routing writes in the window is M5; a match stays M0
  k = classify(rec({ v: 2, nr: 4, copy: ans({ goalIdx: 1 }) }));
  assert.equal(k.cls, 'M5'); assert.match(k.why[0], /^nr 0x4 .*would be M2/);
  assert.equal(cls(rec({ v: 2, nr: 1 })), 'M0');
  assert.equal(cls(rec({ v: 2, nr: 1, refused: 'clone', copy: null })), 'M4');
  // a line exactly as ts3native 0.28.0 writes it (p4.cpp P4Record, selftest TestP4): M0, and M1 with one node's y changed
  const nat = '{"v":2,"plan":100,"ic":"Replan","world":"ST","search":"G","epoch":1,"ver":9,"start":[1.5,2,3],"goal":[3.5,4,5],"tie":[],' +
    '"refused":null,"stale":false,"nr":0,"gameUs":1,"jobUs":0,"game":{"mType":1,"status":2,"startIdx":0,"goalIdx":1,"paths":[{"type":' +
    '"0xC6600B67","obj":"0x0","len":7.5,"o58":[],"nodes":[[10,-100,20,0,0,-1],[11,-100,19,1.25,0,-1],[12,-100,18,2.5,8,-1]]}]},"copy":' +
    '{"mType":1,"status":2,"startIdx":0,"goalIdx":1,"paths":[{"type":"0xC6600B67","obj":"0x0","len":7.5,"o58":[],"nodes":[[10,-100,20,0,0,-1],' +
    '[11,-100,19,1.25,0,-1],[12,-100,18,2.5,8,-1]]}]}}';
  assert.equal(cls(JSON.parse(nat)), 'M0');
  const natY = nat.slice(0, nat.lastIndexOf('[11,-100')) + '[11,0' + nat.slice(nat.lastIndexOf('[11,-100') + 8);
  assert.equal(cls(JSON.parse(natY)), 'M1');
  assert.equal(cls(JSON.parse(natY.replace('"nr":0', '"nr":4'))), 'M5');

  // gate: 10 compares needed (scaled down), M3 / M2 under G / M4 >= 5% / slow jobs fail; M2 under R and non-tie M1 under G are OPEN
  const many = (n: number, o: Partial<Rec> = {}) => Array.from({ length: n }, (_, i) => rec({ plan: i, ...o }));
  assert.equal(gate('BP', many(10), 10).verdict, 'PASS');
  assert.equal(gate('BP', many(9), 10).verdict, 'FAIL');
  assert.equal(gate('BP', [...many(20), rec({ copy: ans({ mType: 2 }) })], 10).verdict, 'FAIL');
  assert.equal(gate('BP', [...many(20), rec({ copy: ans({ goalIdx: 1 }) })], 10).verdict, 'FAIL');
  let v = gate('IP', [...many(20, { search: 'R' }), rec({ search: 'R', copy: ans({ goalIdx: 1 }) })], 10);
  assert.equal(v.verdict, 'OPEN'); assert.match(v.reasons[0], /R: explain/);
  assert.equal(gate('BP', [...many(19), rec({ refused: 'kind', copy: null })], 10).verdict, 'FAIL');   // 1/20 = 5%
  assert.equal(gate('BP', [...many(20), rec({ refused: 'kind', copy: null })], 10).verdict, 'PASS');   // 1/21 < 5%
  assert.equal(gate('BP', many(10, { jobUs: 200 }), 10).verdict, 'FAIL');
  assert.equal(gate('BP', [...many(10), rec({ stale: true, jobUs: 1e6 })], 10).verdict, 'PASS');      // M5 not a compare
  v = gate('BP', [...many(10), rec({ tie: [0, 1], copy: ans({ goalIdx: 1 }) })], 10);
  assert.equal(v.verdict, 'PASS'); assert.equal(v.n.M1, 1); assert.equal(v.m1NonTie, 0);
  assert.equal(gate('BP', [...many(10), rec({ copy: withNodes([base[0], node(1.5), base[2]]) })], 10).verdict, 'OPEN');

  // report: per world verdict lines, mismatch list ordered M3 > M2 > M1 with diffs
  const r = report([...many(10), rec({ world: 'IP', plan: 7, copy: withNodes([base[0], node(1, 0), base[2]]) }),
    rec({ world: 'IP', plan: 8, copy: ans({ mType: 16, status: 8 }) })], 5, 10);
  const txt = r.lines.join('\n');
  assert.match(txt, /^BP \(G\): 10 records, 10 compares; M0 10/m);
  assert.match(txt, /G4 PASS/);
  assert.match(txt, /IP \(G\).*\n  G4 FAIL: 2 compares < 10; M3 = 1; M1 without a goal tie = 1/);
  assert.match(txt, /M3 plan 8 Replan IP[^\n]*\n    mType\/status game 1\/2 copy 16\/8\n  M1 plan 7[^\n]*\n    path 0 node 1: y -100 vs 0/);
  console.log('shadow-compare-report self-check ok');
}

if (process.argv[1] && fileURLToPath(import.meta.url) === process.argv[1]) {
  const args = process.argv.slice(2);
  if (args.includes('--self-check')) selfCheck();
  else {
    const fi = args.indexOf('--first');
    const first = fi >= 0 ? Number(args[fi + 1]) : 10;
    const files = args.filter((a, i) => !a.startsWith('--') && !(fi >= 0 && i === fi + 1));
    if (!files.length) {
      console.log('usage: node tools/harness/shadow-compare-report.ts <shadow.jsonl> [...] [--first 10] | --self-check');
      process.exitCode = 2;
    } else {
      const recs: Rec[] = [];
      for (const f of files) for (const [i, l] of readFileSync(f, 'utf8').split(/\r?\n/).entries()) {
        if (!l.trim()) continue;
        const r = JSON.parse(l);
        if (r.v !== 1 && r.v !== 2) throw new Error(`${f}:${i + 1}: record v${r.v}, this report reads v1-v2 (docs/94 §13)`);
        recs.push(r);
      }
      const { lines, verdicts } = report(recs, first);
      console.log(lines.join('\n'));
      if (verdicts.some(v => v.verdict === 'FAIL')) process.exitCode = 1;
    }
  }
}
