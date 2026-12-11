// Reads every per-lot object record (0x4D1A5589) of a save COPY and checks the layout in docs/handoff/save-merge-core-1211.md.
//   node tools/save-lot-records.ts <copy.nhd> [...]      reads only; exit 1 when a lot does not fit
import { readFileSync } from 'node:fs';
import { readIndex, refpack } from './extract-assemblies.ts';
import { openObjs, T_OBJS, TAG } from './save-objs.ts';

const HEADS = new Set([0x54cb7ebb, 0x2954e734, 0xee17c6ad, 0x23177498, 0x1a8feb14, 0x2ef1e401, 0xda6c50fd, 0x50b3d17c, 0xc807312a, 0x3fc40859, 0x461922c8, 0x3ae9a8e7, 0x22706efa, 0x61bd317c, 0xc602cd31, 0x80d91e9e]);
const SCRIPT = 0x23177498;
export type Lot = { group: number; end: number; objs: { at: number; id: bigint; script: { name: string; at: number; v: number; stack: number } | null }[] };
// nObjs = record count of the save's OBJS; className(i) = class of OBJS record i
export function readLot(r: Buffer, className: (i: number) => string): Lot {
  let p = 0; const u = () => { p += 4; return r.readUInt32LE(p - 4); };
  if (u() !== 20) throw new Error('version');
  for (let t = 0; t < 2; t++) for (let k = u(); k; k--) { u(); const c = u(); p += 12 * c; }
  p += 16; // position and turn
  if (u() || u()) throw new Error('embedded script stream');
  const group = u(), span = u(), end = p + span, count = (p += 4, r.readUInt32LE(p - 4)), objs: Lot['objs'] = [], at: number[] = [];
  const head = (q: number) => { if (q + 22 > end || r.readUInt32LE(q + 8) !== 10) return 0; const k = r.readUInt32LE(q + 12); if (k < 1 || k > 16 || q + 22 + 4 * k > end) return 0; for (let i = 0; i < k; i++) if (!HEADS.has(r.readUInt32LE(q + 16 + 4 * i))) return 0; return q + 22 + 4 * k; };
  for (let q = p; q < end; q++) if (head(q)) at.push(q);
  if (at.length !== count || (count ? at[0] !== p : p !== end)) throw new Error(`${at.length} objects of ${count}`);
  at.forEach((q, i) => {
    const to = at[i + 1] ?? end; let has = false; const b = head(q); for (let x = q + 16; x < b - 6; x += 4) has ||= r.readUInt32LE(x) === SCRIPT;
    const hit: { name: string; at: number; v: number; stack: number }[] = [];
    if (has) for (let x = b; x + 17 <= to; x++) {
      if (r.readUInt32LE(x) !== 6) continue; const n = r.readUInt32LE(x + 4); if (x + 17 + n > to) continue;
      const name = r.toString('latin1', x + 8, x + 8 + n); if (!/^[A-Za-z_][\w.+`]*$/.test(name)) continue;
      hit.push({ name, at: x + 9 + n, v: r.readInt32LE(x + 9 + n), stack: r.readInt32LE(x + 13 + n) });
    }
    if (hit.length !== +has) throw new Error(`object ${i}: ${hit.length} script parts`);
    const s = hit[0] ?? null; if (s && s.v >= 0 && className(s.v) !== s.name) throw new Error(`object ${i}: ${s.name} but record ${s.v} is ${className(s.v)}`);
    objs.push({ at: q, id: r.readBigUInt64LE(q), script: s });
  });
  let e = end; if (r.readUInt16LE(e) !== 0x101) throw new Error('shared sections'); let n = r.readUInt16LE(e + 2); e += 4; for (; n; n--) e += 8 + r.readUInt32LE(e + 4);
  if (e !== r.length) throw new Error('bytes after the shared sections');
  return { group, end, objs };
}
if (process.argv[1]?.endsWith('save-lot-records.ts')) {
  let bad = 0;
  for (const f of process.argv.slice(2)) {
    const pkg = readFileSync(f), ix = readIndex(pkg), get = (e: (typeof ix)[number]) => { const raw = pkg.subarray(e.offset, e.offset + e.fileSize); return Buffer.from(e.compressed ? refpack(raw) : raw); };
    const O = openObjs(get(ix.find(e => e.type === T_OBJS)!)), cls = (i: number) => i < O.n && O.o[O.off(i)] === TAG.Object ? O.classes[O.o.readInt32LE(O.off(i) + 1)].name : '';
    let ok = 0, objs = 0, none = 0, unbound = 0, scripts = 0; const why = new Map<string, number>();
    for (const e of ix.filter(x => x.type === 0x4d1a5589)) try {
      const L = readLot(get(e), cls); if (cls(L.group) !== 'ScriptCore.ScriptObjectGroup' || O.o.readBigUInt64LE(O.off(L.group) + 5) !== e.inst) throw new Error('group');
      ok++; for (const x of L.objs) { objs++; if (!x.script) none++; else if (x.script.v < 0) unbound++; else scripts++; }
    } catch (x) { bad++; const m = (x as Error).message; why.set(m, (why.get(m) ?? 0) + 1); }
    console.log(`${f.split(/[\\/]/).pop()}: lots ok ${ok}, objects ${objs} (script ${scripts}, no number ${unbound}, no script part ${none})`, [...why].slice(0, 8));
  }
  process.exit(bad ? 1 : 0);
}
