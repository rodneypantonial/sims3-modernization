// Street-cloud census (docs/372 SC0): counts the world-layer ("world lot") object records of .world files.
// Per world and class: footprint / model / script / physics / lighting / effect / tree component flags and counts of
// placed roots, children, not-placed records and tree instances. Counts only; no EA content is written.
//   node tools/street-census.ts [out.csv] [world ...]   default: every game-copy/worlds/*.world -> docs/data/street-census.csv
//   node tools/street-census.ts --self-check            synthetic fixtures + mutation proof
// Format (own reader, no deps): DBPF 2.0 index, RefPack bodies; layer list 0x4D1A5589 whose instance has a layer header
// 0x03D86EA4 (lot lists are skipped); record = id, 10, n component hashes (FNV-32 of the lower-case component name).
import assert from 'node:assert/strict';
import { existsSync, readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { basename, join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const T_OBJLIST = 0x4d1a5589, T_LAYERHDR = 0x03d86ea4, T_LAYEROBJ = 0x04a4d951, T_LOT = 0xd063545b;
const fnv32 = (s: string) => { let h = 0x811c9dc5; for (const c of Buffer.from(s, 'ascii')) { h = Math.imul(h, 0x01000193) >>> 0; h = (h ^ c) >>> 0; } return h; };
const C = Object.fromEntries(['transform', 'model', 'footprint', 'script', 'physics', 'lighting', 'effect', 'tree'].map(n => [n, fnv32(n)]));
const NOT_PLACED = -20000;

function refpack(src: Buffer): Buffer {
  let p = 0; const flags = src[p++];
  if (src[p++] !== 0xfb) throw new Error('not RefPack');
  const sb = flags & 0x80 ? 4 : 3; if (flags & 1) p += sb;
  let size = 0; for (let i = 0; i < sb; i++) size = size * 256 + src[p++];
  const out = Buffer.alloc(size); let o = 0;
  for (;;) {
    const b0 = src[p++]; let plain: number, copy = 0, off = 0;
    if (b0 < 0x80) { const b1 = src[p++]; plain = b0 & 3; copy = ((b0 & 0x1c) >> 2) + 3; off = ((b0 & 0x60) << 3) + b1 + 1; }
    else if (b0 < 0xc0) { const b1 = src[p++], b2 = src[p++]; plain = b1 >> 6; copy = (b0 & 0x3f) + 4; off = ((b1 & 0x3f) << 8) + b2 + 1; }
    else if (b0 < 0xe0) { const b1 = src[p++], b2 = src[p++], b3 = src[p++]; plain = b0 & 3; copy = ((b0 & 0x0c) << 6) + b3 + 5; off = ((b0 & 0x10) << 12) + (b1 << 8) + b2 + 1; }
    else if (b0 < 0xfc) plain = ((b0 & 0x1f) << 2) + 4;
    else { plain = b0 & 3; src.copy(out, o, p, p + plain); o += plain; break; }
    src.copy(out, o, p, p + plain); o += plain; p += plain;
    for (let i = 0; i < copy; i++, o++) out[o] = out[o - off];
  }
  if (o !== size) throw new Error(`RefPack size ${o} != ${size}`);
  return out;
}

type Res = { type: number; instance: bigint; body: () => Buffer };
function readResources(pkg: Buffer, types: number[]): Res[] {
  if (pkg.toString('latin1', 0, 4) !== 'DBPF') throw new Error('not a DBPF package');
  const count = pkg.readUInt32LE(36); let p = pkg.readUInt32LE(64);
  const flags = pkg.readUInt32LE(p); p += 4;
  const rd = () => pkg.readUInt32LE((p += 4) - 4);
  const cType = flags & 1 ? rd() : 0, cGroup = flags & 2 ? rd() : 0, cHi = flags & 4 ? rd() : 0;
  const out: Res[] = [];
  for (let i = 0; i < count; i++) {
    const type = flags & 1 ? cType : rd(); if (!(flags & 2)) rd(); const hi = flags & 4 ? cHi : rd();
    void cGroup;
    const lo = pkg.readUInt32LE(p), offset = pkg.readUInt32LE(p + 4), size = pkg.readUInt32LE(p + 8) & 0x7fffffff, comp = pkg.readUInt16LE(p + 16);
    p += 20;
    if (!types.includes(type)) continue;
    const data = pkg.subarray(offset, offset + size);
    if (comp !== 0 && comp !== 0xffff) throw new Error(`entry 0x${type.toString(16)} compression 0x${comp.toString(16)}`);
    out.push({ type, instance: (BigInt(hi) << 32n) | BigInt(lo), body: () => (comp === 0xffff ? refpack(data) : data) });
  }
  return out;
}

const utf16str = (b: Buffer, o: number) => { const n = b.readUInt32LE(o); return { s: b.toString('utf16le', o + 4, o + 4 + 2 * n), end: o + 4 + 2 * n }; };
const layerName = (b: Buffer) => { if (b.readUInt16LE(0) !== 4) throw new Error('layer header version is not 4'); return utf16str(b, 2).s; };
function layerObjectNames(b: Buffer): Map<bigint, string> {
  const m = new Map<bigint, string>(); let o = 4; const n = b.readUInt32LE(0);
  for (let i = 0; i < n; i++) { const id = b.readBigUInt64LE(o); const s = utf16str(b, o + 8); m.set(id, s.s); o = s.end; }
  return m;
}

export type Rec = { id: bigint; hs: number[]; pos: [number, number, number] | null; parent: bigint; script: string; trees: number };
// Object list -> records. Returns null for a lot list (lot rectangle not zero).
export function parseList(b: Buffer): { lot: boolean; recs: Rec[] } {
  if (b.readUInt32LE(0) !== 20 || b.readUInt32LE(4) !== 1 || b.readUInt32LE(8) !== 0x02dc343f) throw new Error('object list header is not 20 / 1 / 0x2DC343F');
  let p = 12; const K = b.readUInt32LE(p); p += 4 + K * 12;
  const M = b.readUInt32LE(p); p += 4;
  if (K > 65536 || M > 64) throw new Error(`object list: ${K} keys, ${M} key groups`);
  for (let m = 0; m < M; m++) p += 8 + b.readUInt32LE(p + 4) * 12;
  const blockAt = p; p += 32;
  const lot = [0, 4, 8, 12].some(o => b.readFloatLE(blockAt + o) !== 0);
  const nobjAt = b.readUInt32LE(blockAt + 16), tailLen = b.readUInt32LE(blockAt + 20), sectionLen = b.readUInt32LE(blockAt + 28);
  const count = b.readUInt32LE(p), recsAt = p + 4, sectionEnd = p + sectionLen;
  if (b.toString('latin1', nobjAt, nobjAt + 4) !== 'NOBJ' || nobjAt + tailLen !== b.length || sectionEnd > nobjAt) throw new Error('object list: lot block does not match the size');
  // Record heads (id, 10, n, n hashes): pass 1 takes heads that start with the transform and learns the hashes, pass 2
  // takes every head made of known hashes; the head count must equal `count`.
  const hashes = (q: number, known?: Set<number>) => {
    if (q + 20 > sectionEnd || b.readUInt32LE(q + 8) !== 10 || b.readBigUInt64LE(q) === 0n) return null;
    const n = b.readUInt32LE(q + 12); if (n < 1 || n > 40 || q + 16 + 4 * n + 6 > sectionEnd) return null;
    const hs = Array.from({ length: n }, (_, i) => b.readUInt32LE(q + 16 + 4 * i));
    if (!hs.every(h => h > 0xffff) || new Set(hs).size !== n) return null;
    return (known ? hs.every(h => known.has(h)) : hs[0] === C.transform && q + 16 + 4 * n + 42 <= sectionEnd) ? hs : null;
  };
  const known = new Set<number>();
  for (let q = recsAt; q + 20 <= sectionEnd; q++) { const hs = hashes(q); if (hs) { hs.forEach(h => known.add(h)); q += 15 + 4 * hs.length; } }
  const heads: { at: number; hs: number[] }[] = [];
  if (count) for (let q = recsAt; q + 20 <= sectionEnd; q++) { const hs = hashes(q, known); if (hs) { heads.push({ at: q, hs }); q += 15 + 4 * hs.length; } }
  if (heads.length !== count) throw new Error(`object list: ${heads.length} record heads for a count of ${count}`);
  const recs = heads.map(({ at, hs }, i): Rec => {
    const end = i + 1 < heads.length ? heads[i + 1].at : sectionEnd, id = b.readBigUInt64LE(at);
    let pos: Rec['pos'] = null, parent = 0n, trees = 0;
    if (hs[0] === C.transform) {
      const t = at + 16 + 4 * hs.length + 6;
      pos = [b.readFloatLE(t), b.readFloatLE(t + 4), b.readFloatLE(t + 8)]; parent = b.readBigUInt64LE(t + 28);
      if (hs.includes(C.tree) && !hs.includes(C.model) && hs.includes(fnv32('location'))) { // tree count at the end of the fixed walk
        let q = t + 36 + (parent !== 0n ? 6 : 0);
        if (hs.includes(C.script)) { const n = b.readUInt32LE(q + 4); q += 8 + n + 9; }
        if (hs.includes(C.physics)) q += 1;
        q += 6; const n = q + 4 <= end ? b.readUInt32LE(q) : 0;
        if (n > 65536 || q + 4 + 68 * n > end) throw new Error(`tree count ${n} does not fit`);
        trees = n;
      }
    }
    let script = '';
    if (hs.includes(C.script)) { // script block: u32 6, u32 len, ASCII class name
      for (let q = at; q + 8 < end; q++) {
        if (b.readUInt32LE(q) !== 6) continue; const len = b.readUInt32LE(q + 4);
        if (len < 8 || len > 256 || q + 8 + len > end) continue;
        const s = b.toString('latin1', q + 8, q + 8 + len);
        if (/^[A-Za-z_][\w.+`]*$/.test(s) && s.includes('.')) { script = s; break; }
      }
    }
    return { id, hs, pos, parent, script, trees };
  });
  return { lot, recs };
}

export type Row = { world: string; group: string; cls: string; footprint: number; model: number; script: number; physics: number; lighting: number; effect: number; tree: number; roots: number; children: number; notPlaced: number; treeInst: number };
// Group: what the street-cloud classes of docs/372 §4.1 need. cls: script class, else the layer object name without digits.
export function classify(r: Rec, objName: string): { group: string; cls: string } {
  const placed = r.pos !== null && !(r.pos[0] === NOT_PLACED && r.pos[1] === NOT_PLACED && r.pos[2] === NOT_PLACED);
  const has = (k: string) => r.hs.includes(C[k]);
  const cls = r.script || 'NS:' + objName.replace(/[_\d]+$/, '');
  let group: string;
  if (!placed && r.parent === 0n) group = 'not-placed';
  else if (/\.Actors\.Sim$/.test(r.script)) group = 'sim';
  else if (/Spawner|FishingSpot/.test(r.script) || /spawner|fishingspot/i.test(objName)) group = 'spawner';
  else if (/Lighting\./.test(r.script)) group = 'light';
  else if (has('tree') && !has('footprint')) group = 'tree-batch';
  else if (!has('footprint') && !has('model')) group = 'fx-nomodel';
  else if (!has('script')) group = 'static-deco';
  else group = 'other-script';
  return { group, cls };
}

export function census(world: string, pkg: Buffer, cls = classify): Row[] {
  const all = readResources(pkg, [T_OBJLIST, T_LAYERHDR, T_LAYEROBJ, T_LOT]);
  const hdr = new Set(all.filter(r => r.type === T_LAYERHDR).map(r => r.instance));
  const rows = new Map<string, Row>();
  for (const r of all.filter(x => x.type === T_OBJLIST && hdr.has(x.instance))) {
    const l = parseList(r.body()); if (l.lot) continue;
    const lo = all.find(q => q.type === T_LAYEROBJ && q.instance === r.instance);
    const names = lo ? layerObjectNames(lo.body()) : new Map<bigint, string>();
    for (const x of l.recs) {
      const { group, cls: c } = cls(x, names.get(x.id) ?? '?');
      const f = (k: string) => (x.hs.includes(C[k]) ? 1 : 0);
      const key = `${group}|${c}|${f('footprint')}${f('model')}${f('script')}${f('physics')}${f('lighting')}${f('effect')}${f('tree')}`;
      let row = rows.get(key);
      if (!row) rows.set(key, row = { world, group, cls: c, footprint: f('footprint'), model: f('model'), script: f('script'), physics: f('physics'), lighting: f('lighting'), effect: f('effect'), tree: f('tree'), roots: 0, children: 0, notPlaced: 0, treeInst: 0 });
      if (x.parent !== 0n) row.children++; else if (group === 'not-placed') row.notPlaced++; else row.roots++;
      row.treeInst += x.trees;
    }
  }
  return [...rows.values()].sort((a, b) => a.group.localeCompare(b.group) || a.cls.localeCompare(b.cls));
}

const HEAD = 'world,group,class,footprint,model,script,physics,lighting,effect,tree,roots,children,notPlaced,treeInstances';
export const toCsv = (rows: Row[]) => HEAD + '\n' + rows.map(r => [r.world, r.group, r.cls, r.footprint, r.model, r.script, r.physics, r.lighting, r.effect, r.tree, r.roots, r.children, r.notPlaced, r.treeInst].join(',')).join('\n') + '\n';

// ---- self-check: synthetic object list inside a synthetic DBPF ----
function recBuf(id: bigint, comps: string[], pos: number[], parent: bigint, script: string, treeN = 0): Buffer {
  const hs = comps.map(fnv32), parts: Buffer[] = [];
  const head = Buffer.alloc(16 + 4 * hs.length + 6); head.writeBigUInt64LE(id, 0); head.writeUInt32LE(10, 8); head.writeUInt32LE(hs.length, 12);
  hs.forEach((h, i) => head.writeUInt32LE(h, 16 + 4 * i)); parts.push(head);
  const t = Buffer.alloc(36 + (parent ? 6 : 0)); pos.forEach((v, i) => t.writeFloatLE(v, 4 * i)); t.writeFloatLE(1, 20); t.writeBigUInt64LE(parent, 28); parts.push(t);
  if (script) { const s = Buffer.alloc(8 + script.length + 9); s.writeUInt32LE(6, 0); s.writeUInt32LE(script.length, 4); s.write(script, 8, 'latin1'); parts.push(s); }
  if (comps.includes('physics')) parts.push(Buffer.alloc(1));
  if (comps.includes('tree')) { const n = Buffer.alloc(6 + 4 + 68 * treeN); n.writeUInt32LE(treeN, 6); parts.push(n); }
  parts.push(Buffer.alloc(8, 0xee));
  return Buffer.concat(parts);
}
function listBuf(recs: Buffer[], lot = false): Buffer {
  const pre = Buffer.alloc(20); pre.writeUInt32LE(20, 0); pre.writeUInt32LE(1, 4); pre.writeUInt32LE(0x02dc343f, 8);
  const body = Buffer.concat(recs); const blockAt = pre.length, section = 4 + body.length, nobjAt = blockAt + 32 + section;
  const blk = Buffer.alloc(32); if (lot) blk.writeFloatLE(5, 0); blk.writeUInt32LE(nobjAt, 16); blk.writeUInt32LE(8, 20); blk.writeUInt32LE(section, 28);
  const cnt = Buffer.alloc(4); cnt.writeUInt32LE(recs.length, 0);
  return Buffer.concat([pre, blk, cnt, body, Buffer.from('NOBJ'), Buffer.alloc(4)]);
}
function pkgBuf(res: { type: number; inst: bigint; data: Buffer }[]): Buffer {
  const hdr = Buffer.alloc(96); hdr.write('DBPF', 0, 'latin1'); hdr.writeUInt32LE(res.length, 36);
  let off = 96; const bodies = res.map(r => { const o = off; off += r.data.length; return o; });
  const idx = Buffer.alloc(4 + res.length * 32); // flags 0: every field per entry
  res.forEach((r, i) => { const o = 4 + i * 32; idx.writeUInt32LE(r.type, o); idx.writeUInt32LE(0, o + 4); idx.writeUInt32LE(Number(r.inst >> 32n), o + 8); idx.writeUInt32LE(Number(r.inst & 0xffffffffn), o + 12); idx.writeUInt32LE(bodies[i], o + 16); idx.writeUInt32LE((r.data.length | 0x80000000) >>> 0, o + 20); idx.writeUInt32LE(r.data.length, o + 24); idx.writeUInt16LE(0, o + 28); });
  hdr.writeUInt32LE(off, 64); return Buffer.concat([hdr, ...res.map(r => r.data), idx]);
}
function fixture(): Buffer {
  const u16 = (s: string) => { const b = Buffer.alloc(4 + 2 * s.length); b.writeUInt32LE(s.length, 0); b.write(s, 4, 'utf16le'); return b; };
  const H = Buffer.concat([Buffer.from([4, 0]), u16('StreetObjects'), Buffer.alloc(4)]);
  const full = ['transform', 'model', 'footprint', 'physics', 'location'];
  const recs = [
    recBuf(1n, full, [1, 2, 3], 0n, ''),                                              // static deco
    recBuf(2n, full, [NOT_PLACED, NOT_PLACED, NOT_PLACED], 0n, ''),                  // not placed
    recBuf(3n, [...full, 'script'], [4, 5, 6], 0n, 'Sims3.Gameplay.Objects.Lighting.LightOutdoorStreet'),
    recBuf(4n, [...full, 'script'], [7, 8, 9], 0n, 'Sims3.Gameplay.ObjectSpawner'),
    recBuf(5n, [...full, 'script'], [7, 8, 9], 4n, 'Sims3.Gameplay.ObjectSpawner'),   // child
    recBuf(6n, ['transform', 'location', 'tree'], [0, 0, 0], 0n, '', 3),            // tree batch, 3 instances
    recBuf(7n, ['transform', 'location', 'effect'], [1, 1, 1], 0n, ''),              // fx
  ];
  const names = Buffer.concat([Buffer.from([7, 0, 0, 0]), ...recs.map((_, i) => Buffer.concat([(() => { const b = Buffer.alloc(8); b.writeBigUInt64LE(BigInt(i + 1)); return b; })(), u16('Obj_' + (i + 1))]))]);
  return pkgBuf([
    { type: T_LAYERHDR, inst: 9n, data: H }, { type: T_LAYEROBJ, inst: 9n, data: names }, { type: T_OBJLIST, inst: 9n, data: listBuf(recs) },
    { type: T_OBJLIST, inst: 10n, data: listBuf([recBuf(1n, full, [1, 2, 3], 0n, '')], true) }, // lot list: skipped
  ]);
}
function check(cls: typeof classify) {
  const rows = census('fx', fixture(), cls), by = (g: string) => rows.filter(r => r.group === g);
  const sum = (g: string, k: 'roots' | 'children' | 'notPlaced' | 'treeInst') => by(g).reduce((n, r) => n + r[k], 0);
  assert.equal(sum('static-deco', 'roots'), 1); assert.equal(sum('not-placed', 'notPlaced'), 1);
  assert.equal(sum('light', 'roots'), 1); assert.equal(sum('spawner', 'roots'), 1); assert.equal(sum('spawner', 'children'), 1);
  assert.equal(sum('tree-batch', 'roots'), 1); assert.equal(sum('tree-batch', 'treeInst'), 3); assert.equal(sum('fx-nomodel', 'roots'), 1);
  assert.equal(rows.reduce((n, r) => n + r.roots + r.children + r.notPlaced, 0), 7); // lot list not counted
  assert.ok(by('static-deco')[0].footprint === 1 && by('static-deco')[0].model === 1 && by('static-deco')[0].physics === 1);
  assert.ok(toCsv(rows).startsWith(HEAD));
}
function selfCheck() {
  check(classify);
  // refpack: literal-only stream "abc"
  assert.equal(refpack(Buffer.from([0x10, 0xfb, 0, 0, 3, 0xff, 97, 98, 99])).toString(), 'abc');
  // mutation proof: a classifier that calls every footprint record a tree batch must fail the check
  assert.throws(() => check((r, n) => ({ ...classify(r, n), group: r.hs.includes(C.footprint) ? 'tree-batch' : 'x' })));
  assert.throws(() => check((r, n) => ({ ...classify(r, n), group: 'static-deco' })));
  console.log('street-census self-check OK');
}

function main() {
  const a = process.argv.slice(2);
  if (a.includes('--self-check')) return selfCheck();
  const out = a[0]?.endsWith('.csv') ? a.shift()! : join(ROOT, 'docs/data/street-census.csv');
  let files = a;
  if (!files.length) { const d = join(ROOT, 'game-copy/worlds'); files = existsSync(d) ? readdirSync(d).filter(f => f.endsWith('.world')).map(f => join(d, f)) : []; }
  if (!files.length) throw new Error('no .world files (give paths or fill game-copy/worlds)');
  const rows = files.flatMap(f => census(basename(f, '.world'), readFileSync(f)));
  writeFileSync(out, toCsv(rows));
  for (const w of new Set(rows.map(r => r.world))) {
    const g = new Map<string, number>(); for (const r of rows.filter(x => x.world === w)) g.set(r.group, (g.get(r.group) ?? 0) + r.roots + r.children + r.notPlaced);
    console.log(`${w}: ${[...g].map(([k, v]) => `${k} ${v}`).join(', ')}`);
  }
  console.log(`wrote ${out} (${rows.length} rows)`);
}
if (import.meta.main) main();
