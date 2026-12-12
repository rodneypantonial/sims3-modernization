// Test-only repro step run by the harness, not the game (repro.ts, clouded carry-save queue (a), docs/1001 §5 byte-diff gate):
//   carry_diff {name, minLots?}   every lot ts3native logged "OK   clouded: carry write lot=0x..." for is read back from the new
//   save <user>\Saves\<name>.sims3 and compared with the page-out cache (<user>\ts3native\lw\clouded\saveload-source.nhd, the held
//   copy the carry read from) resource by resource:
//     0x4D1A5589 lot record   byte-equal except the patched index fields (group index, each object's script index), found the way
//                             native ClCarryIds / ClCarryBuild find them (clouded-carry.inl, ported below)
//     0x05ED1226 key table    byte-equal (the replay redoes the same local=1 inserts, I-827-4)
//     0xB125533A lot+0x2D0    byte-equal (EA writes it from the live lot before our call, V-827-1), or absent in both
// Read-only. Answer: "carrydiff <name> lots=N rec=a/N keys=b/N lotdata=c/N patched=W" (W = differing 4-byte index fields);
// any mismatch, a FAIL carry write line or fewer than minLots (default 1) carried lots is an error naming the lot.
//   node tools/harness/carry-diff.ts --self-test
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { readIndex, refpack } from '../extract-assemblies.ts';
const SAVE_NAME = /^[A-Za-z0-9][A-Za-z0-9._-]*$/;  // = save-hash.ts (importing it would run its --self-test too)

export const T_REC = 0x4d1a5589, T_KEYS = 0x05ed1226, T_LOTDATA = 0xb125533a;
export const CARRY_OK = /OK {3}clouded: carry write lot=0x([0-9A-F]{16})/g;
export const CARRY_FAIL = /FAIL clouded: carry write lot=0x([0-9A-F]{16})/;
const SCRIPT_TYPE = 0x23177498;

const rd = (b: Buffer, p: number) => b.readInt32LE(p);
const rd64 = (b: Buffer, p: number) => b.readBigUInt64LE(p);

// native ClCarryObjAt
function objAt(r: Buffer, p: number, end: number): boolean {
  if (p + 16 > end || rd(r, p + 8) !== 0xa) return false;
  const nc = rd(r, p + 12) >>> 0;
  if (nc < 1 || nc > 64 || p + 16 + 4 * nc + 6 > end) return false;
  let s = 0;
  for (let i = 0; i < nc; i++) s += (rd(r, p + 16 + 4 * i) >>> 0) === SCRIPT_TYPE ? 1 : 0;
  return s === 1;
}
// native ClCarryIds: held object ids, ascending; string = refused
function ids(r: Buffer): bigint[] | string {
  if (r.length < 24) return 'short record';
  let sec = 0, end = 0;
  for (let p = 16; p + 16 <= r.length && !sec; p++) {
    const len = rd(r, p - 8) >>> 0;
    if (rd(r, p - 4) >= 1 && len >= 4 && p - 4 + len <= r.length && objAt(r, p, p - 4 + len)) sec = p, end = p - 4 + len;
  }
  if (!sec) return 'no object section';
  const want = rd(r, sec - 4), out: bigint[] = [];
  for (let p = sec; p + 16 <= end; p++) if (objAt(r, p, end)) { if (out.length >= want) return 'count differs'; out.push(rd64(r, p)); }
  if (out.length !== want) return 'count differs';
  out.sort((a, b) => (a < b ? -1 : a > b ? 1 : 0));
  for (let i = 1; i < out.length; i++) if (out[i] === out[i - 1]) return 'id twice';
  return out;
}
// native ClCarryBuild: offsets of the group index and of each object's script index; string = refused
export function patchFields(r: Buffer): { groupOff: number; offs: number[] } | string {
  const id = ids(r);
  if (typeof id === 'string') return id;
  const has = new Set(id), n = id.length;
  let sec = 0, end = 0;
  for (let p = 16; p + 12 <= r.length && !sec; p++)
    if (rd(r, p + 8) === 0xa && has.has(rd64(r, p)) && rd(r, p - 4) === n) {
      const len = rd(r, p - 8) >>> 0;
      if (len >= 4 && p - 4 + len <= r.length) sec = p, end = p - 4 + len;
    }
  if (!sec) return 'no object section';
  const at: number[] = [];
  for (let p = sec; p + 12 <= end; p++) if (rd(r, p + 8) === 0xa && has.has(rd64(r, p))) { if (at.length >= n) return 'id twice'; at.push(p); }
  if (at.length !== n || at[0] !== sec) return 'id missing';
  at.push(end);
  const seen = new Set<bigint>(), offs: number[] = [];
  for (let i = 0; i < n; i++) {
    const oid = rd64(r, at[i]);
    if (seen.has(oid)) return 'id twice';
    seen.add(oid);
    let chains = 0, off = -1;
    for (let q = at[i] + 12; q + 17 <= at[i + 1]; q++) {
      if (rd(r, q) !== 6) continue;
      const len = rd(r, q + 4) >>> 0;
      if (q + 8 + len + 9 > at[i + 1]) continue;
      chains++, off = q + 8 + len + 1;
    }
    if (chains !== 1) return `object ${oid.toString(16)} has ${chains} script chains`;
    offs.push(off);
  }
  return { groupOff: sec - 12, offs };
}

// cached vs saved record: null = equal outside the patched fields (count of differing fields in w), else why not
export function recDiff(cached: Buffer, saved: Buffer, w: { patched: number }): string | null {
  if (cached.length !== saved.length) return `size ${saved.length} != cached ${cached.length}`;
  const f = patchFields(cached);
  if (typeof f === 'string') return `cached record refused: ${f}`;
  const allowed = [f.groupOff, ...f.offs];
  const inField = (p: number) => allowed.some(o => p >= o && p < o + 4);
  for (let p = 0; p < cached.length; p++) if (cached[p] !== saved[p] && !inField(p)) return `byte 0x${p.toString(16)} differs outside the index fields`;
  w.patched += allowed.filter(o => !cached.subarray(o, o + 4).equals(saved.subarray(o, o + 4))).length;
  return null;
}

// type + instance -> unpacked bytes, over every DBPF file given (first hit wins; group ignored as native ClDbpf does)
export function resIn(pkgs: Buffer[], type: number, inst: bigint): Buffer | null {
  for (const pkg of pkgs) {
    if (pkg.length < 96 || pkg.toString('latin1', 0, 4) !== 'DBPF') continue;
    for (const e of readIndex(pkg))
      if (e.type >>> 0 === type && e.inst === inst) {
        const raw = pkg.subarray(e.offset, e.offset + e.fileSize);
        return e.compressed === 0xffff ? refpack(raw) : Buffer.from(raw);
      }
  }
  return null;
}

export function carryDiff(cachePkg: Buffer | null, savePkgs: Buffer[], log: string, name: string, minLots = 1): { ok: boolean; result?: string; error?: string } {
  const fail = CARRY_FAIL.exec(log);
  if (fail) return { ok: false, error: `carrydiff ${name}: FAIL carry write lot=0x${fail[1]} in the log` };
  const lots = [...new Set([...log.matchAll(CARRY_OK)].map(m => m[1]))];
  if (lots.length < minLots) return { ok: false, error: `carrydiff ${name}: ${lots.length} carried lots < ${minLots} (hollow)` };
  if (!cachePkg) return { ok: false, error: `carrydiff ${name}: page-out cache saveload-source.nhd missing` };
  if (!savePkgs.length) return { ok: false, error: `carrydiff ${name}: no save package` };
  let rec = 0, keys = 0, lotdata = 0;
  const w = { patched: 0 }, bad: string[] = [];
  for (const hex of lots) {
    const inst = BigInt('0x' + hex);
    const c = resIn([cachePkg], T_REC, inst), s = resIn(savePkgs, T_REC, inst);
    const why = !c ? 'record not in the cache' : !s ? 'record not in the save' : recDiff(c, s, w);
    if (why) bad.push(`lot=0x${hex} rec: ${why}`); else rec++;
    const ck = resIn([cachePkg], T_KEYS, inst), sk = resIn(savePkgs, T_KEYS, inst);
    if (ck && sk && ck.equals(sk)) keys++; else bad.push(`lot=0x${hex} keys: ${!ck ? 'not in the cache' : !sk ? 'not in the save' : 'differ'}`);
    const cd = resIn([cachePkg], T_LOTDATA, inst), sd = resIn(savePkgs, T_LOTDATA, inst);
    if ((!cd && !sd) || (cd && sd && cd.equals(sd))) lotdata++; else bad.push(`lot=0x${hex} lotdata: ${!cd ? 'not in the cache' : !sd ? 'not in the save' : 'differ'}`);
  }
  const line = `carrydiff ${name} lots=${lots.length} rec=${rec}/${lots.length} keys=${keys}/${lots.length} lotdata=${lotdata}/${lots.length} patched=${w.patched}`;
  return bad.length ? { ok: false, error: `${line}: ${bad.slice(0, 5).join('; ')}` } : { ok: true, result: line };
}

// the repro step: files from the user folder, log text from the caller
export function carryDiffStep(user: string, log: string, args: { name?: string; minLots?: number } | undefined): { ok: boolean; result?: string; error?: string } {
  const a = args ?? {};
  if (!a.name || !SAVE_NAME.test(a.name)) return { ok: false, error: `carry_diff: bad save name ${JSON.stringify(a.name)}` };
  const cache = join(user, 'ts3native', 'lw', 'clouded', 'saveload-source.nhd'), dir = join(user, 'Saves', `${a.name}.sims3`);
  const pkgs = existsSync(dir) && statSync(dir).isDirectory() ? readdirSync(dir).map(f => join(dir, f)).filter(p => statSync(p).isFile()).map(p => readFileSync(p)) : [];
  return carryDiff(existsSync(cache) ? readFileSync(cache) : null, pkgs, log, a.name, a.minLots ?? 1);
}

if (process.argv[2] === '--self-test') {
  const assert = await import('node:assert/strict');
  const { writePackage } = await import('../dbpf.ts');
  const u32 = (v: number) => { const b = Buffer.alloc(4); b.writeUInt32LE(v >>> 0); return b; };
  const u64 = (v: bigint) => { const b = Buffer.alloc(8); b.writeBigUInt64LE(v); return b; };
  // record: 16 bytes head, group index, size, count, then objects {id, 0xA, nComp 1, script type, 3 handles, script chain}
  const chain = (script: number) => Buffer.concat([u32(6), u32(3), Buffer.from('abc'), Buffer.from([0]), u32(script), u32(0xffffffff)]);
  const obj = (id: bigint, script: number, extra = Buffer.alloc(0)) => Buffer.concat([u64(id), u32(0xa), u32(1), u32(SCRIPT_TYPE), Buffer.alloc(6, 0x11),
    chain(script), extra, Buffer.alloc(5, 0x22)]);
  const mkRec = (group: number, s1: number, s2: number, extra2 = Buffer.alloc(0)) => {
    const body = Buffer.concat([obj(0x1001n, s1), obj(0x1002n, s2, extra2)]);
    return Buffer.concat([Buffer.alloc(16, 0x33), u32(group), u32(body.length + 4), u32(2), body, Buffer.alloc(8, 0x44)]);
  };
  const keyTab = Buffer.from([3, 0, 1, 0, 0, 0, 0]);
  const LOT = 0x00000000ABCD0001n;
  const pkg = (rec: Buffer, keys = keyTab, lotdata: Buffer | null = Buffer.from('lotdata')) => writePackage([
    { type: T_REC, group: 0, instance: LOT, data: rec }, { type: T_KEYS, group: 0x00f0b54d, instance: LOT, data: keys },
    ...(lotdata ? [{ type: T_LOTDATA, group: 0, instance: LOT, data: lotdata }] : [])]);
  const log = 'x\n[t] OK   clouded: carry write lot=0x00000000ABCD0001 objects=2 keys=1 bytes=99\n';
  const cache = pkg(mkRec(7, 10, 11));

  const f = patchFields(mkRec(7, 10, 11));
  assert.ok(typeof f !== 'string');
  assert.equal((f as any).offs.length, 2);
  assert.equal(mkRec(7, 10, 11).readInt32LE((f as any).groupOff), 7, 'group field found');
  assert.equal(mkRec(7, 10, 11).readInt32LE((f as any).offs[1]), 11, 'second script index found');

  const ok = carryDiff(cache, [pkg(mkRec(3, 40, 41))], log, 'S');
  assert.equal(ok.result, 'carrydiff S lots=1 rec=1/1 keys=1/1 lotdata=1/1 patched=3', ok.error);
  assert.match(carryDiff(cache, [cache], log, 'S').result!, /patched=0$/, 'unchanged indexes are fine');
  // a byte outside the index fields
  const r2 = mkRec(3, 40, 41); r2[2] ^= 1;
  assert.match(carryDiff(cache, [pkg(r2)], log, 'S').error!, /rec=0\/1 .*byte 0x2 differs/);
  // the stack index (after the script index) is not an allowed field
  const r3 = mkRec(7, 10, 11); r3.writeInt32LE(5, (f as any).offs[0] + 4);
  assert.match(carryDiff(cache, [pkg(r3)], log, 'S').error!, /outside the index fields/);
  // size differs, key table differs, lot data differs / missing, both missing ok
  assert.match(carryDiff(cache, [pkg(Buffer.concat([mkRec(7, 10, 11), Buffer.alloc(1)]))], log, 'S').error!, /size/);
  assert.match(carryDiff(cache, [pkg(mkRec(7, 10, 11), Buffer.from([3, 0, 1, 1, 0, 0, 0]))], log, 'S').error!, /keys=0\/1 .*keys: differ/);
  assert.match(carryDiff(cache, [pkg(mkRec(7, 10, 11), keyTab, Buffer.from('lotdatX'))], log, 'S').error!, /lotdata: differ/);
  assert.match(carryDiff(cache, [pkg(mkRec(7, 10, 11), keyTab, null)], log, 'S').error!, /lotdata: not in the save/);
  assert.equal(carryDiff(pkg(mkRec(7, 10, 11), keyTab, null), [pkg(mkRec(7, 10, 11), keyTab, null)], log, 'S').ok, true, 'absent in both');
  // record missing in the save, cache missing, hollow, FAIL line, no save package
  assert.match(carryDiff(cache, [writePackage([{ type: 1, group: 0, instance: 1n, data: Buffer.alloc(4) }])], log, 'S').error!, /record not in the save/);
  assert.match(carryDiff(null, [cache], log, 'S').error!, /cache .* missing/);
  assert.match(carryDiff(cache, [cache], 'nothing carried', 'S').error!, /0 carried lots < 1 \(hollow\)/);
  assert.match(carryDiff(cache, [cache], log + 'FAIL clouded: carry write lot=0x00000000ABCD0001 emit=0 patch=-5: x\n', 'S').error!, /FAIL carry write/);
  assert.match(carryDiff(cache, [], log, 'S').error!, /no save package/);
  // a record with two script chains in one object is refused, never compared loosely
  assert.match(String(patchFields(mkRec(7, 10, 11, chain(12)))), /2 script chains/, 'two chains refused');
  assert.match(carryDiff(pkg(mkRec(7, 10, 11, chain(12))), [pkg(mkRec(7, 10, 11, chain(12)))], log, 'S').error!, /cached record refused/);
  // log regexes
  assert.equal([...'OK   clouded: carry write lot=0x00000000ABCD0001 a\nOK  clouded: carry write lot=0x00000000ABCD0002'.matchAll(CARRY_OK)].length, 1);
  assert.equal(CARRY_FAIL.test('FAIL clouded: carry write lot=0x00000000ABCD0001 emit=1 patch=0'), true);
  assert.equal(CARRY_FAIL.test('OK   clouded: carry write lot=0x00000000ABCD0001'), false);
  // the step: name check, files from a temp user folder
  const u = mkdtempSync(join(tmpdir(), 'carrydiff-'));
  try {
    assert.equal(carryDiffStep(u, log, { name: '..\\x' }).ok, false, 'path traversal refused');
    mkdirSync(join(u, 'ts3native', 'lw', 'clouded'), { recursive: true }); mkdirSync(join(u, 'Saves', 'S.sims3'), { recursive: true });
    writeFileSync(join(u, 'ts3native', 'lw', 'clouded', 'saveload-source.nhd'), cache);
    writeFileSync(join(u, 'Saves', 'S.sims3', 'world.nhd'), pkg(mkRec(3, 40, 41)));
    writeFileSync(join(u, 'Saves', 'S.sims3', 'Meta.data'), Buffer.from('not dbpf'));
    assert.equal(carryDiffStep(u, log, { name: 'S' }).result, 'carrydiff S lots=1 rec=1/1 keys=1/1 lotdata=1/1 patched=3');
    assert.match(carryDiffStep(u, log, { name: 'S', minLots: 2 }).error!, /< 2/);
  } finally { rmSync(u, { recursive: true, force: true }); }
  console.log('carry-diff selftest: PASS');
}
