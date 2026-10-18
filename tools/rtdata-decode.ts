// Read-only decoder for the world waypoint graph R ("RTData", DBPF resource type 0x05CD4BB3) in a .world package.
// Layout and rules: docs/99. Prints stats; the game copy is never written.
// Usage: node tools/rtdata-decode.ts <file.world> [--chunk N]   |   node tools/rtdata-decode.ts --self-check
import { readFileSync } from 'node:fs';
import { readIndex, refpack } from './extract-assemblies.ts';

export const TYPE_RTDATA = 0x05cd4bb3;
const CHUNK = 32; // metres per chunk side
const POS = 0.125; // metres per position step inside a chunk (0xFE8278)

export type Waypoint = {
  edges: number; flags: number; type: number; blocked: boolean; edgeBytes: boolean;
  surface: number | null; // stored only in version >= 2; the loader computes it for version 1
  bx: number; bz: number; refs: number[]; edgeByte: number[];
};
export type RTData = { version: number; w: number; h: number; chunks: Waypoint[][] };

// One packed neighbour reference: bits 0-9 waypoint, 10-12 chunk dx+3, 13-15 chunk dz+3.
export function decodeRef(ref: number, chunk: number, w: number) {
  const dx = ((ref >> 10) & 7) - 3, dz = (ref >> 13) - 3;
  return { wp: ref & 0x3ff, dx, dz, chunk: chunk + dz * w + dx }; // no wrap check, as in the game
}

export function parse(b: Buffer): RTData {
  const version = b.readUInt32LE(0), w = b.readUInt32LE(4), h = b.readUInt32LE(8);
  const table = 12, raw = table + w * h * 4;
  if (raw > b.length) throw new Error(`chunk table runs past the resource (${w}x${h})`);
  const head = version < 2 ? 4 : 5; // version 1 has no surface byte
  const chunks: Waypoint[][] = [];
  for (let c = 0; c < w * h; c++) {
    const base = raw + b.readUInt32LE(table + c * 4);
    const count = b.readUInt16LE(base);
    const list: Waypoint[] = [];
    for (let i = 0; i < count; i++) {
      const p = base + b.readUInt16LE(base + 2 + i * 2);
      const n = b[p], flags = b[p + 1];
      const edgeBytes = (flags & 0x40) !== 0;
      const r = p + head, refs: number[] = [], edgeByte: number[] = [];
      for (let k = 0; k < n; k++) refs.push(b.readUInt16LE(r + k * 2));
      for (let k = 0; k < n; k++) edgeByte.push(edgeBytes ? b[r + n * 2 + k] : 0);
      list.push({
        edges: n, flags, type: flags & 0x1f, blocked: (flags & 0x80) !== 0, edgeBytes,
        surface: version < 2 ? null : b[p + 2], bx: b[p + head - 2], bz: b[p + head - 1], refs, edgeByte,
      });
    }
    chunks.push(list);
  }
  return { version, w, h, chunks };
}

// In-memory (and version-2 file) layout the loader 0x66D110 builds: per chunk u16 count + u16 offsets,
// then 5-byte headers (n, flags, surface, bx, bz) + refs + edge bytes. Size check against docs/91 §3.1.
export function memorySize(d: RTData): number {
  let s = 0;
  for (const ch of d.chunks) { s += 2 + 2 * ch.length; for (const wp of ch) s += 5 + 3 * wp.edges; }
  return s;
}

// Connected components the way RTData_BuildComponents 0x66CE10 floods them ("Routing/seeds").
export function components(d: RTData): { color: Int16Array[]; count: number } {
  const color = d.chunks.map(ch => new Int16Array(ch.length).fill(-2));
  d.chunks.forEach((ch, c) => ch.forEach((wp, i) => { if (wp.type === 0xe) color[c][i] = -1; }));
  let next = 0;
  for (let c = 0; c < d.chunks.length; c++) for (let i = 0; i < d.chunks[c].length; i++) {
    if (color[c][i] !== -2) continue;
    const stack = [[c, i]];
    while (stack.length) {
      const [sc, si] = stack.pop()!;
      if (color[sc][si] !== -2) continue;
      color[sc][si] = next;
      for (const ref of d.chunks[sc][si].refs) {
        const t = decodeRef(ref, sc, d.w);
        if (color[t.chunk]?.[t.wp] === -2) stack.push([t.chunk, t.wp]);
      }
    }
    next++; // shortcut: the game stores the colour in a signed byte and stops at colour -2 (254 floods); we count past it
  }
  return { color, count: next };
}

export function stats(d: RTData) {
  const types = new Map<number, number>(), bytes = new Map<number, number>();
  let wps = 0, edges = 0, blocked = 0, noEdgeBytes = 0, bad = 0, oneWay = 0, maxPerChunk = 0, unknownBit = 0;
  const has = (c: number, i: number, back: number) => d.chunks[c]?.[i]?.refs.some(r => {
    const t = decodeRef(r, c, d.w); return t.chunk * 1024 + t.wp === back;
  });
  d.chunks.forEach((ch, c) => {
    maxPerChunk = Math.max(maxPerChunk, ch.length);
    ch.forEach((wp, i) => {
      wps++; edges += wp.edges;
      types.set(wp.type, (types.get(wp.type) ?? 0) + 1);
      if (wp.blocked) blocked++;
      if (wp.flags & 0x20) unknownBit++;
      if (!wp.edgeBytes) noEdgeBytes++;
      wp.refs.forEach((r, k) => {
        bytes.set(wp.edgeByte[k], (bytes.get(wp.edgeByte[k]) ?? 0) + 1);
        const t = decodeRef(r, c, d.w);
        if (!d.chunks[t.chunk]?.[t.wp]) { bad++; return; }
        if (!has(t.chunk, t.wp, c * 1024 + i)) oneWay++;
      });
    });
  });
  const comp = components(d);
  return { wps, edges, blocked, unknownBit, noEdgeBytes, bad, oneWay, maxPerChunk, types, bytes, components: comp.count, memory: memorySize(d) };
}

export function loadFromPackage(path: string): Buffer {
  const pkg = readFileSync(path);
  const e = readIndex(pkg).find(x => x.type === TYPE_RTDATA);
  if (!e) throw new Error('no resource 0x05CD4BB3 in ' + path);
  const body = pkg.subarray(e.offset, e.offset + e.fileSize);
  return e.compressed === 0xffff ? refpack(body) : Buffer.from(body);
}

function hist(m: Map<number, number>) {
  return [...m].sort((a, b) => a[0] - b[0]).map(([k, v]) => `0x${k.toString(16)}:${v}`).join(' ');
}

// Synthetic 2x1-chunk graph in both file versions: checks offsets, ref packing, edge bytes, blocked bit, flood.
function selfCheck() {
  const wp = (n: number, flags: number, bx: number, bz: number, refs: number[], eb: number[], v: number) =>
    Buffer.from([n, flags, ...(v >= 2 ? [0x28] : []), bx, bz, ...refs.flatMap(r => [r & 0xff, r >> 8]), ...((flags & 0x40) ? eb : [])]);
  const ref = (wpi: number, dx: number, dz: number) => wpi | ((dx + 3) << 10) | ((dz + 3) << 13);
  for (const v of [1, 2]) {
    const c0 = [wp(1, 0x41, 8, 16, [ref(0, 1, 0)], [4], v), wp(0, 0x8e, 1, 2, [], [], v)];
    const c1 = [wp(1, 0x42, 200, 255, [ref(0, -1, 0)], [3], v)];
    const chunk = (list: Buffer[]) => {
      const head = Buffer.alloc(2 + 2 * list.length); head.writeUInt16LE(list.length, 0);
      let o = head.length; list.forEach((x, i) => { head.writeUInt16LE(o, 2 + i * 2); o += x.length; });
      return Buffer.concat([head, ...list]);
    };
    const a = chunk(c0), b = chunk(c1);
    const hdr = Buffer.alloc(12 + 8); hdr.writeUInt32LE(v, 0); hdr.writeUInt32LE(2, 4); hdr.writeUInt32LE(1, 8);
    hdr.writeUInt32LE(0, 12); hdr.writeUInt32LE(a.length, 16);
    const d = parse(Buffer.concat([hdr, a, b]));
    console.assert(d.chunks[0].length === 2 && d.chunks[1].length === 1, 'chunk counts');
    const w0 = d.chunks[0][0];
    console.assert(w0.type === 1 && w0.edgeBytes && w0.edgeByte[0] === 4 && w0.bx === 8 && w0.bz === 16, 'record fields v' + v);
    console.assert(decodeRef(w0.refs[0], 0, d.w).chunk === 1 && decodeRef(d.chunks[1][0].refs[0], 1, d.w).chunk === 0, 'ref packing');
    console.assert(d.chunks[0][1].blocked && d.chunks[0][1].type === 0xe, 'blocked bit and type');
    console.assert(d.chunks[0][0].surface === (v >= 2 ? 0x28 : null), 'surface byte');
    const s = stats(d);
    console.assert(s.components === 1 && s.oneWay === 0 && s.bad === 0, 'flood: type 0xE waypoint excluded, one component');
    console.assert(s.memory === (2 + 4 + 5 + 3 + 5) + (2 + 2 + 5 + 3), 'memory size');
  }
  console.log('rtdata-decode self-check done');
}

if (process.argv[1]?.endsWith('rtdata-decode.ts')) {
  const args = process.argv.slice(2);
  if (args[0] === '--self-check' || !args.length) selfCheck();
  else {
    const d = parse(loadFromPackage(args[0]));
    const s = stats(d);
    console.log(`version ${d.version}, ${d.w}x${d.h} chunks of ${CHUNK} m (${d.w * CHUNK} x ${d.h * CHUNK} m)`);
    console.log(`waypoints ${s.wps}, directed edges ${s.edges}, max per chunk ${s.maxPerChunk}, blocked ${s.blocked}, flag 0x20 set ${s.unknownBit}, without edge bytes ${s.noEdgeBytes}`);
    console.log(`refs out of range ${s.bad}, one-way edges ${s.oneWay}, components ${s.components}, in-memory size ${s.memory} bytes`);
    console.log('waypoint types', hist(s.types));
    console.log('edge bytes', hist(s.bytes));
    const ci = args.indexOf('--chunk');
    if (ci >= 0) {
      const c = Number(args[ci + 1]);
      d.chunks[c].forEach((wp, i) => console.log(i, `type 0x${wp.type.toString(16)} flags 0x${wp.flags.toString(16)}`,
        `pos ${((c % d.w) * CHUNK + wp.bx * POS).toFixed(3)},${(Math.floor(c / d.w) * CHUNK + wp.bz * POS).toFixed(3)}`,
        wp.refs.map((r, k) => { const t = decodeRef(r, c, d.w); return `${t.chunk}/${t.wp}:${wp.edgeByte[k]}`; }).join(' ')));
    }
  }
}
