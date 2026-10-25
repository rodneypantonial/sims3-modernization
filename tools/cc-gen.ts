// Synthetic custom content for memory stress tests (docs/191): clones base-game Buy/Build objects (OBJD) and CAS parts (CASP)
// as NEW items, each with its own copy of every mesh, texture, footprint, slot, light and thumbnail it uses, so the game
// cannot share one load between clones. Output holds EA-derived bytes: written only under game-copy/cc-synth/ (git-ignored),
// never committed. One .package per item (as downloaded CC), plus manifest.json.
//
//   node tools/cc-gen.ts --count 1000 --kind both --seed 1 [--out game-copy/cc-synth/1k] [--source objd:350,casp:7a27...]
//   node tools/cc-gen.ts --list-sources [--kind objects|cas]   default source picks with closure and bytes per item
//   node tools/cc-gen.ts --self-check                          synthetic fixture (no EA bytes): closure, rewrite, read-back
// Game folder: --game or TS3_GAME (default Steam path). Sources: base game Full/DeltaBuild0-2 + Thumbnails (Delta wins).
//
// How references are found [verified on base-game OBJD/OBJK/VPXY/CASP 2026-10-26]: TS3 resources store keys as 16-byte
// (type, group, instance) in TGI, ITG, TIG or IGT order (OBJD TGI block = TGI, CASP = ITG, material lists IGT/ITG). Every container body is scanned at
// every byte for a 16-byte key that exists in the game index with a followed type; each hit is a reference. A clone gets
// new instances (FNV-64 of seed/kind/item/old instance; the same old instance maps to the same new one inside an item, so
// OBJD/OBJK and thumbnail families stay paired) and every hit whose target is cloned is rewritten. Shared types (tuning XML,
// icons, BOND, BGEO, clips) keep pointing at the EA original. Leaf resources (textures, thumbnails) are copied with the
// game's own RefPack bytes, so no compressor is needed.
// Catalogue name/description: the OBJD holds two English STBL keys back to back [verified: 5 OBJDs]; they get new keys and the
// item package an English STBL (locale byte 0x00) "CCGen <name> #i". CASPs get no string (CAS shows no part name).
import assert from 'node:assert/strict';
import { closeSync, mkdirSync, mkdtempSync, openSync, readSync, rmSync, writeFileSync, readFileSync } from 'node:fs';
import { join, resolve, sep } from 'node:path';
import { tmpdir } from 'node:os';
import { parseArgs } from 'node:util';
import { readIndex, refpack } from './extract-assemblies.ts';
import { fnv64, writePackage, type Resource } from './dbpf.ts';

export const T = {
  OBJD: 0x319e4f1d, OBJK: 0x02dc343f, VPXY: 0x736884f1, MODL: 0x01661233, MLOD: 0x01d10f34, GEOM: 0x015a1849, IMG: 0x00b2d882,
  LITE: 0x03b4c61d, FTPT: 0xd382bf57, RSLT: 0xd3044521, RIG: 0x8eaf13de, TXTC: 0x033a1435, CASP: 0x034aeecb, STBL: 0x220557da,
};
// containers: scanned for references; leaves: copied raw. Both are cloned. Anything else referenced stays shared.
const CONTAINERS = new Set([T.OBJD, T.OBJK, T.VPXY, T.MODL, T.MLOD, T.GEOM, T.LITE, T.FTPT, T.RSLT, T.TXTC, T.CASP]);
const LEAVES = new Set([T.IMG, T.RIG]);
// thumbnails share the root's instance (groups 0/2/3/4 = sizes or presets) [verified: OBJD 0x350, CASP 704c11c8ceaea1ee]
const THUMBS = new Set([0x0580a2b4, 0x0580a2b5, 0x0580a2b6, 0x626f60cc, 0x626f60cd, 0x626f60ce]);
const CLONED = new Set([...CONTAINERS, ...LEAVES, ...THUMBS]);
// referenced but left shared, counted per item: tuning/material XML, icon PNG, BOND, BGEO, clip [types seen in OBJD/CASP lists]
const SHARED = new Set([0x0333406c, 0x2f7d0004, 0x0355e0a6, 0x062c8204, 0x6b20c4f3]);
const SCANNED = new Set([...CLONED, ...SHARED]);
// other items an OBJD/CASP names (parent objects, linked parts) stay EA's: following them would walk the whole catalogue
const ROOTS = new Set([T.OBJD, T.CASP]);
const follow = (t: number) => CLONED.has(t) && !ROOTS.has(t);

type Entry = { type: number; group: number; inst: bigint; offset: number; fileSize: number; memSize: number; compressed: number; fd: number; file: string };
export const keyOf = (t: number, g: number, i: bigint) => `${t.toString(16)}:${g.toString(16)}:${i.toString(16)}`;
const hex = (n: number | bigint) => n.toString(16);

export class Index {
  byKey = new Map<string, Entry>();
  byInst = new Map<bigint, Entry[]>();
  fds: number[] = [];
  add(file: string) { // header + index only; packages are GBs
    const fd = openSync(file, 'r'); this.fds.push(fd);
    const read = (pos: number, len: number) => { const b = Buffer.alloc(len); readSync(fd, b, 0, len, pos); return b; };
    const head = read(0, 96);
    if (head.toString('latin1', 0, 4) !== 'DBPF') throw new Error(`not DBPF: ${file}`);
    const syn = Buffer.concat([head, read(head.readUInt32LE(64), head.readUInt32LE(44))]); syn.writeUInt32LE(96, 64);
    for (const e of readIndex(syn)) {
      const x = { ...e, fd, file }, k = keyOf(e.type, e.group, e.inst);
      const old = this.byKey.get(k);
      this.byKey.set(k, x); // later package wins (Delta over Full)
      const l = this.byInst.get(e.inst) ?? this.byInst.set(e.inst, []).get(e.inst)!;
      if (old) l.splice(l.indexOf(old), 1);
      l.push(x);
    }
    return this;
  }
  raw(e: Entry) { const b = Buffer.alloc(e.fileSize); readSync(e.fd, b, 0, e.fileSize, e.offset); return b; }
  body(e: Entry) { const b = this.raw(e); return e.compressed === 0xffff ? refpack(b) : b; }
  close() { for (const fd of this.fds) closeSync(fd); this.fds = []; }
}

// every 16-byte key in b (TGI, ITG, TIG, IGT order; CASP texture lists use IGT [verified]) that the lookup knows with a type in `types`; at = offset of the 8 instance bytes
export function scanRefs(b: Buffer, types: Set<number>, has: (k: string) => boolean) {
  const out: { at: number; key: string; type: number; inst: bigint }[] = [];
  for (let i = 0; i + 16 <= b.length; i++) {
    const tries: [number, number, number][] = [[b.readUInt32LE(i), b.readUInt32LE(i + 4), i + 8], [b.readUInt32LE(i + 8), b.readUInt32LE(i + 12), i], [b.readUInt32LE(i), b.readUInt32LE(i + 12), i + 4], [b.readUInt32LE(i + 12), b.readUInt32LE(i + 8), i]];
    for (const [t, g, at] of tries) {
      if (!types.has(t)) continue;
      const inst = b.readBigUInt64LE(at), k = keyOf(t, g, inst);
      if (has(k)) out.push({ at, key: k, type: t, inst });
    }
  }
  return out;
}

// English STBL key -> string (locale byte 0x00); TS3 STBL: 'STBL', u8 version 2, u16, u32 count, 6 bytes, then u64 key, u32 chars, UTF-16LE
export function readStbl(b: Buffer): Map<bigint, string> {
  if (b.toString('latin1', 0, 4) !== 'STBL') throw new Error('not STBL');
  const m = new Map<bigint, string>(); const n = b.readUInt32LE(7); let p = 17;
  for (let i = 0; i < n; i++) { const c = b.readUInt32LE(p + 8); m.set(b.readBigUInt64LE(p), b.toString('utf16le', p + 12, p + 12 + c * 2)); p += 12 + c * 2; }
  if (p !== b.length) throw new Error(`STBL size ${p} != ${b.length}`);
  return m;
}
export function writeStbl(m: Map<bigint, string>): Buffer {
  const head = Buffer.alloc(17); head.write('STBL', 0, 'latin1'); head[4] = 2; head.writeUInt32LE(m.size, 7);
  return Buffer.concat([head, ...[...m].map(([k, s]) => { const e = Buffer.alloc(12); e.writeBigUInt64LE(k); e.writeUInt32LE(s.length, 8); return Buffer.concat([e, Buffer.from(s, 'utf16le')]); })]);
}

// CASP part name (7-bit length byte, UTF-16BE) behind the presets (u32 chars + UTF-16LE xml + u32 index each) [verified: 3 CASPs]
export function caspName(b: Buffer): string {
  let p = 12;
  for (let i = 0, n = b.readUInt32LE(8); i < n; i++) p += 4 + b.readUInt32LE(p) * 2 + 4;
  const len = b[p];
  return Buffer.from(b.subarray(p + 1, p + 1 + len)).swap16().toString('utf16le');
}

type Node = { e: Entry; body?: Buffer; refs: ReturnType<typeof scanRefs> };
export function closure(ix: Index, root: Entry): Map<string, Node> {
  const out = new Map<string, Node>(), todo = [root];
  for (const t of ix.byInst.get(root.inst) ?? []) if (THUMBS.has(t.type)) todo.push(t);
  while (todo.length) {
    const e = todo.pop()!, k = keyOf(e.type, e.group, e.inst);
    if (out.has(k)) continue;
    if (!CONTAINERS.has(e.type)) { out.set(k, { e, refs: [] }); continue; }
    const body = ix.body(e), refs = scanRefs(body, SCANNED, x => ix.byKey.has(x));
    out.set(k, { e, body, refs });
    for (const r of refs) if (follow(r.type)) todo.push(ix.byKey.get(r.key)!);
  }
  return out;
}

export type Item = { i: number; kind: 'object' | 'cas'; source: string; name: string; package: string; resources: number; diskBytes: number; memBytes: number; sharedRefs: number; root: string };
// one clone: every closure resource under a new instance, references rewritten, own STBL for an OBJD
export function cloneItem(ix: Index, root: Entry, i: number, seed: string, names: Map<bigint, string>): { res: Resource[]; item: Omit<Item, 'package'> } {
  const kind = root.type === T.OBJD ? 'object' : 'cas';
  const nodes = closure(ix, root);
  const newInst = (old: bigint) => fnv64(`cc-gen/${seed}/${kind}/${i}/${hex(old)}`);
  const res: Resource[] = [];
  let sharedRefs = 0, name = kind === 'cas' ? caspName(nodes.get(keyOf(root.type, root.group, root.inst))!.body!) : '';
  for (const n of nodes.values()) {
    const { e } = n;
    if (!n.body) { res.push({ type: e.type, group: e.group, instance: newInst(e.inst), data: ix.raw(e), ...(e.compressed === 0xffff ? { memSize: e.memSize } : {}) }); continue; }
    const b = Buffer.from(n.body);
    for (const r of n.refs) if (nodes.has(r.key)) b.writeBigUInt64LE(newInst(r.inst), r.at); else sharedRefs++;
    if (e === root && kind === 'object') { // catalogue name + description: first two adjacent English STBL keys
      let at = -1;
      for (let p = 0; p + 16 <= b.length && at < 0; p++) if (names.has(b.readBigUInt64LE(p)) && names.has(b.readBigUInt64LE(p + 8)) && b.readBigUInt64LE(p) > 0xffffffffn) at = p;
      if (at < 0) throw new Error(`OBJD ${hex(e.inst)}: no catalogue name key`);
      name = names.get(b.readBigUInt64LE(at))!;
      const nk = fnv64(`cc-gen/${seed}/${i}/name`), dk = fnv64(`cc-gen/${seed}/${i}/desc`);
      b.writeBigUInt64LE(nk, at); b.writeBigUInt64LE(dk, at + 8);
      res.push({ type: T.STBL, group: 0, instance: fnv64(`cc-gen/${seed}/${i}/stbl`) & 0x00ffffffffffffffn, // high byte 0x00 = English
        data: writeStbl(new Map([[nk, `CCGen ${name} #${i}`], [dk, `Synthetic CC (cc-gen seed ${seed} item ${i}), cloned from ${name}.`]])) });
    }
    res.push({ type: e.type, group: e.group, instance: newInst(e.inst), data: b });
  }
  const rootNew = keyOf(root.type, root.group, newInst(root.inst));
  return { res, item: { i, kind, source: keyOf(root.type, root.group, root.inst), name, resources: res.length,
    diskBytes: res.reduce((s, r) => s + r.data.length, 0), memBytes: res.reduce((s, r) => s + (r.memSize ?? r.data.length), 0), sharedRefs, root: rootNew } };
}

// read back one written package: every body readable, sizes as written, cloned references stay inside the package (or the game)
export function verifyPackage(pkg: Buffer, game: Index, oldInsts: Set<bigint>): { keys: string[]; problems: string[] } {
  const ix = readIndex(pkg), own = new Set(ix.map(e => keyOf(e.type, e.group, e.inst))), problems: string[] = [];
  if (own.size !== ix.length) problems.push('duplicate key inside the package');
  for (const e of ix) {
    const raw = pkg.subarray(e.offset, e.offset + e.fileSize);
    const b = e.compressed === 0xffff ? refpack(raw) : raw;
    if (b.length !== e.memSize) problems.push(`${keyOf(e.type, e.group, e.inst)}: size ${b.length} != ${e.memSize}`);
    if (game.byKey.has(keyOf(e.type, e.group, e.inst))) problems.push(`${keyOf(e.type, e.group, e.inst)}: key already in the game`);
    if (e.type === T.STBL) readStbl(b);
    if (!CONTAINERS.has(e.type)) continue;
    const refs = scanRefs(b, SCANNED, k => game.byKey.has(k) || own.has(k)), keyed = new Set(refs.map(r => r.at));
    for (const r of refs) if (!own.has(r.key) && follow(r.type)) problems.push(`${keyOf(e.type, e.group, e.inst)} still points at EA ${r.key}`);
    // a bare old instance outside any key = a reference form the scan does not know (keys of shared types may share an instance)
    for (let p = 0; p + 8 <= b.length; p++) { const v = b.readBigUInt64LE(p); if (v > 0xffffffffn && oldInsts.has(v) && !keyed.has(p)) { problems.push(`${keyOf(e.type, e.group, e.inst)}: old instance ${hex(v)} left at ${p}`); break; } }
  }
  return { keys: [...own], problems };
}

// default sources: deterministic picks of small/medium items (bytes on disk per clone in range)
export function pickSources(ix: Index, kind: 'object' | 'cas', names: Map<bigint, string>, want = 6, minB = 100_000, maxB = 3_000_000): Entry[] {
  const pool = [...ix.byKey.values()].filter(e => e.type === (kind === 'object' ? T.OBJD : T.CASP) && e.group === 0).sort((a, b) => (a.inst < b.inst ? -1 : 1));
  const out: Entry[] = [], body = new Map<string, number>();
  for (const e of pool) {
    if (out.length >= want) break;
    const part = kind === 'cas' ? /^[a-z]{2}(Hair|Top|Body)/.exec(caspName(ix.body(e)))?.[1] : 'object';
    if (!part || (kind === 'cas' && (body.get(part) ?? 0) >= want / 3)) continue; // cas: an even split of hair, top, full body
    try {
      const { item } = cloneItem(ix, e, 0, 'probe', names);
      if (item.diskBytes < minB || item.diskBytes > maxB) continue;
      body.set(part, (body.get(part) ?? 0) + 1);
      out.push(e);
    } catch { /* no catalogue name (hidden or debug object): skip */ }
  }
  return out;
}

export function englishNames(ix: Index) {
  const m = new Map<bigint, string>();
  for (const e of ix.byKey.values()) if (e.type === T.STBL && (e.inst >> 56n) === 0n) for (const [k, s] of readStbl(ix.body(e))) m.set(k, s);
  return m;
}

const GAME_PKGS = ['GameData/Shared/Packages/FullBuild0', 'GameData/Shared/Packages/FullBuild1', 'GameData/Shared/Packages/FullBuild2',
  'GameData/Shared/Packages/DeltaBuild0', 'GameData/Shared/Packages/DeltaBuild1', 'GameData/Shared/Packages/DeltaBuild2', 'Thumbnails/AllThumbnails', 'Thumbnails/CasThumbnails'];
const ROOT = resolve(import.meta.dirname, '..');

// writes the set; out must be a folder inside some game-copy/cc-synth/ (git-ignored; a worktree may write the main checkout's)
export function generate(ix: Index, o: { count: number; kinds: ('object' | 'cas')[]; seed: string; out: string; sources: Entry[]; names: Map<bigint, string> }) {
  if (!/[\\/]game-copy[\\/]cc-synth[\\/][^\\/]/i.test(resolve(o.out))) throw new Error(`--out must be under game-copy/cc-synth/ (got ${o.out})`);
  mkdirSync(o.out, { recursive: true });
  const items: Item[] = [], seen = new Map<string, string>(), problems: string[] = [];
  const byKind = o.kinds.map(k => o.sources.filter(e => (e.type === T.OBJD) === (k === 'object')));
  for (let i = 0; i < o.count; i++) {
    const srcs = byKind[i % o.kinds.length];
    if (!srcs.length) throw new Error(`no ${o.kinds[i % o.kinds.length]} source`);
    const root = srcs[Math.floor(i / o.kinds.length) % srcs.length];
    const { res, item } = cloneItem(ix, root, i, o.seed, o.names);
    const file = `ccgen-${o.seed}-${item.kind}-${String(i).padStart(5, '0')}.package`;
    const pkg = writePackage(res);
    writeFileSync(join(o.out, file), pkg);
    // read back from disk with our reader
    const v = verifyPackage(readFileSync(join(o.out, file)), ix, new Set([...closure(ix, root).values()].map(n => n.e.inst)));
    for (const k of v.keys) { if (seen.has(k)) problems.push(`${file}: key ${k} also in ${seen.get(k)}`); else seen.set(k, file); }
    problems.push(...v.problems.map(p => `${file}: ${p}`));
    items.push({ ...item, package: file });
  }
  const manifest = { tool: 'tools/cc-gen.ts', seed: o.seed, count: o.count, kinds: o.kinds, time: new Date().toISOString(),
    sources: o.sources.map(e => keyOf(e.type, e.group, e.inst)), totalDiskBytes: items.reduce((s, x) => s + x.diskBytes, 0),
    totalMemBytes: items.reduce((s, x) => s + x.memBytes, 0), uniqueKeys: seen.size, problems, items };
  writeFileSync(join(o.out, 'manifest.json'), JSON.stringify(manifest, null, 1));
  return manifest;
}

// ---------------------------------------------------------------- self-check: synthetic fixture, no EA bytes
function selfCheck() {
  const tgi = (t: number, g: number, i: bigint) => { const b = Buffer.alloc(16); b.writeUInt32LE(t); b.writeUInt32LE(g, 4); b.writeBigUInt64LE(i, 8); return b; };
  const itg = (t: number, g: number, i: bigint) => { const b = Buffer.alloc(16); b.writeBigUInt64LE(i); b.writeUInt32LE(t, 8); b.writeUInt32LE(g, 12); return b; };
  const k8 = (v: bigint) => { const b = Buffer.alloc(8); b.writeBigUInt64LE(v); return b; };
  const I = { objd: 0x350n, vpxy: 0x6c0cf2n, modl: 0x6c0cf2n, img: 0x1234567890abcdefn, rig: 0x5718e0c685f6db7fn, xml: 0xfafb98b5b96a98c9n, casp: 0x7a278a782ebe55fcn, cimg: 0x0b65c8919121fa3bn };
  const nameK = 0xa7acf7d94e7feaf9n, descK = 0x2438c41b2b13ed32n;
  const name = 'Test Stove', pname = 'afHairTest';
  const be = Buffer.from(pname, 'utf16le').swap16();
  const casp = Buffer.concat([Buffer.from([0x12, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]), Buffer.from([be.length]), be, Buffer.alloc(9), itg(T.IMG, 0, I.cimg), itg(T.VPXY, 1, I.vpxy)]);
  const g = { modl: 1 };
  const game = writePackage([
    { type: T.OBJD, group: 0, instance: I.objd, data: Buffer.concat([Buffer.alloc(12), k8(nameK), k8(descK), tgi(T.IMG, 0, I.img), tgi(0x0333406c, 0, I.xml), tgi(T.OBJK, 0, I.objd)]) },
    { type: T.OBJK, group: 0, instance: I.objd, data: Buffer.concat([Buffer.alloc(5), tgi(T.VPXY, 1, I.vpxy)]) },
    { type: T.VPXY, group: 1, instance: I.vpxy, data: Buffer.concat([itg(T.VPXY, 1, I.vpxy), tgi(T.MODL, g.modl, I.modl), tgi(T.RIG, 0, I.rig)]) },
    { type: T.MODL, group: 1, instance: I.modl, data: Buffer.concat([Buffer.alloc(3), itg(T.IMG, 0, I.img)]) },
    { type: T.IMG, group: 0, instance: I.img, data: Buffer.from('DDS texture bytes') },
    { type: T.IMG, group: 0, instance: I.cimg, data: Buffer.from('DDS cas texture') },
    { type: T.RIG, group: 0, instance: I.rig, data: Buffer.from('rig') },
    { type: 0x0333406c, group: 0, instance: I.xml, data: Buffer.from('<xml/>') },
    { type: 0x0580a2b4, group: 2, instance: I.objd, data: Buffer.from('thumb') },
    { type: T.CASP, group: 0, instance: I.casp, data: casp },
    { type: 0x626f60cc, group: 0, instance: I.casp, data: Buffer.from('cas thumb') },
    { type: T.STBL, group: 0, instance: 0x0011223344556677n, data: writeStbl(new Map([[nameK, name], [descK, 'A stove']])) },
  ]);
  const dir = mkdtempSync(join(tmpdir(), 'cc-gen-')), gp = join(dir, 'game.package');
  try {
    writeFileSync(gp, game);
    const ix = new Index().add(gp), names = englishNames(ix);
    assert.equal(names.get(nameK), name, 'STBL round trip');
    assert.equal(caspName(casp), pname, 'CASP name');
    const root = ix.byKey.get(keyOf(T.OBJD, 0, I.objd))!;
    const c = closure(ix, root);
    assert.deepEqual([...c.values()].map(n => n.e.type).sort(), [T.OBJD, T.OBJK, T.VPXY, T.MODL, T.IMG, T.RIG, 0x0580a2b4].sort(), 'object closure: shared XML left out, thumbnail in');
    const out = join(dir, 'game-copy', 'cc-synth', 'set');
    const m = generate(ix, { count: 4, kinds: ['object', 'cas'], seed: 't', out, sources: [root, ix.byKey.get(keyOf(T.CASP, 0, I.casp))!], names });
    assert.deepEqual(m.problems, [], 'read-back, references and key uniqueness');
    assert.equal(m.items.length, 4); assert.equal(m.uniqueKeys, 2 * 8 + 2 * 7); // object: OBJD OBJK VPXY MODL IMG RIG thumb STBL; cas: CASP IMG thumb + the VPXY chain
    assert.deepEqual(m.items.map(x => x.kind), ['object', 'cas', 'object', 'cas']);
    assert.equal(m.items[0].sharedRefs, 1, 'XML reference kept shared');
    const pk = readFileSync(join(out, m.items[0].package)), e = readIndex(pk);
    const stbl = readStbl(pk.subarray(e.find(x => x.type === T.STBL)!.offset).subarray(0, e.find(x => x.type === T.STBL)!.fileSize));
    assert.deepEqual([...stbl.values()][0], 'CCGen Test Stove #0', 'catalogue name');
    const objd = e.find(x => x.type === T.OBJD)!, ob = pk.subarray(objd.offset, objd.offset + objd.fileSize);
    assert.equal(ob.readBigUInt64LE(12), [...stbl.keys()][0], 'OBJD name key rewritten');
    assert.equal(ob.readBigUInt64LE(52), I.xml, 'shared XML instance unchanged');
    assert.equal(e.find(x => x.type === T.OBJK)!.inst, objd.inst, 'OBJD/OBJK stay paired');
    assert.ok(e.find(x => x.type === 0x0580a2b4)!.inst === objd.inst, 'thumbnail follows the OBJD instance');
    // a bad clone is caught: point the OBJK back at the EA VPXY
    const bad = Buffer.from(pk), ok = e.find(x => x.type === T.OBJK)!;
    tgi(T.VPXY, 1, I.vpxy).copy(bad, ok.offset + 5);
    assert.ok(verifyPackage(bad, ix, new Set([I.vpxy])).problems.some(p => /still points at EA/.test(p)), 'verify catches an EA reference');
    assert.throws(() => generate(ix, { count: 1, kinds: ['object'], seed: 't', out: join(dir, 'elsewhere'), sources: [root], names }), /must be under/);
    ix.close();
  } finally { rmSync(dir, { recursive: true, force: true }); }
  console.log('cc-gen self-check done');
}

if (process.argv[1]?.endsWith('cc-gen.ts')) {
  const { values: v } = parseArgs({ options: { count: { type: 'string', default: '10' }, kind: { type: 'string', default: 'both' }, seed: { type: 'string', default: '1' },
    out: { type: 'string' }, source: { type: 'string' }, game: { type: 'string' }, 'list-sources': { type: 'boolean' }, 'self-check': { type: 'boolean' } } });
  if (v['self-check']) { selfCheck(); process.exit(0); }
  if (!['objects', 'cas', 'both'].includes(v.kind!)) throw new Error('--kind objects|cas|both');
  const kinds: ('object' | 'cas')[] = v.kind === 'both' ? ['object', 'cas'] : v.kind === 'objects' ? ['object'] : ['cas'];
  const gameDir = v.game ?? process.env.TS3_GAME ?? 'C:/Program Files (x86)/Steam/steamapps/common/The Sims 3';
  const ix = new Index();
  for (const p of GAME_PKGS) ix.add(join(gameDir, `${p}.package`));
  const names = englishNames(ix);
  const sources = v.source ? v.source.split(',').map(s => { // objd:<inst hex> | casp:<inst hex>
    const [t, i] = s.split(':'), e = ix.byKey.get(keyOf(t === 'casp' ? T.CASP : T.OBJD, 0, BigInt(`0x${i}`)));
    if (!e) throw new Error(`source ${s} not in the game index`); return e;
  }) : kinds.flatMap(k => pickSources(ix, k, names));
  if (v['list-sources']) {
    for (const e of sources) { const { item } = cloneItem(ix, e, 0, 'probe', names); console.log(`${item.kind} ${hex(e.inst)} "${item.name}" ${item.resources} res, ${(item.diskBytes / 1e6).toFixed(2)} MB disk, ${(item.memBytes / 1e6).toFixed(2)} MB raw, ${item.sharedRefs} shared refs`); }
    process.exit(0);
  }
  const count = Number(v.count);
  const out = v.out ?? join(ROOT, 'game-copy', 'cc-synth', `${v.kind}-${count}-s${v.seed}`);
  const t0 = Date.now();
  const m = generate(ix, { count, kinds, seed: v.seed!, out, sources, names });
  ix.close();
  const per = (k: string) => { const x = m.items.filter(i => i.kind === k); return x.length ? `${k} ${x.length} items, ${(x.reduce((s, i) => s + i.diskBytes, 0) / x.length / 1e6).toFixed(2)} MB/item disk` : ''; };
  console.log(`cc-gen: ${m.count} packages in ${out.split(sep).join('/')} (${((Date.now() - t0) / 1000).toFixed(0)} s): ${per('object')} ${per('cas')}; total ${(m.totalDiskBytes / 1e9).toFixed(2)} GB disk, ${(m.totalMemBytes / 1e9).toFixed(2)} GB raw; ${m.uniqueKeys} unique keys; problems ${m.problems.length}`);
  for (const p of m.problems.slice(0, 10)) console.log(`  ${p}`);
  process.exit(m.problems.length ? 1 : 0);
}
