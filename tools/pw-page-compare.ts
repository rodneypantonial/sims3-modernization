// Compares our lot page's script records (OBJS) with EA's page of the same lot, record by record (docs/handoff/pw-wp3-1231.md). Reads only.
//   node tools/pw-page-compare.ts <ea.objs> <ours.objs> <roots> [<our record ends, JSON array>]
// Records are paired by the walk from the first <roots> records, never by their number. Every class, object and key index is replaced by
// what it points at. A record the parser cannot read is "unknown", never equal. Exit 0 only when nothing differs and nothing is unknown.
import { readFileSync } from 'node:fs';
import { pathToFileURL } from 'node:url';
import { openObjs, parseRecord, type Mark, type Objs, type Site } from './save-objs.ts';

export type Diff = { record: number; type: string; field: string; what: string };
export type Result = { equal: boolean; diffs: Diff[]; unknown: Diff[]; harmless: Record<string, number> };
// the only differences that are not faults, each with the reason it cannot change what the game loads
export const HARMLESS: Record<string, string> = {
  'record-order': 'a record has another number; every reference to it was followed and the two records compared',
  'class-order': 'the class table is in another order; a page is read with its own table',
  'key-order': 'the resource key table is in another order; a page is read with its own table',
  'dead-bytes': 'a record written twice leaves its first bytes behind; the table no longer points at them',
};

export function compare(a: Buffer, b: Buffer, roots: number, endsB?: number[]): Result {
  const diffs: Diff[] = [], unknown: Diff[] = [], harmless: Record<string, number> = {};
  const note = (cause: string, n = 1) => { harmless[cause] = (harmless[cause] ?? 0) + n; };
  const page = (record: number, what: string) => ({ record, type: 'page', field: '', what });
  const done = (): Result => ({ equal: !diffs.length && !unknown.length, diffs, unknown, harmless });
  let A: Objs, B: Objs;
  try { A = openObjs(a); B = openObjs(b); } catch (e) { unknown.push(page(-1, `unreadable page: ${(e as Error).message}`)); return done(); }
  if (endsB) { if (endsB.length !== B.n) { unknown.push(page(-1, 'our end list is not one per record')); return done(); } B.end = i => endsB[i]; }
  if (!(roots > 0 && roots <= A.n && roots <= B.n)) { unknown.push(page(-1, `roots ${roots} of ${A.n} and ${B.n}`)); return done(); }

  const cls = (S: Objs, v: number) => S.classes[v].raw!.toString('latin1');
  const key = (S: Objs, v: number) => S.o.toString('latin1', S.o.readInt32LE(24) + 4 + 16 * v, S.o.readInt32LE(24) + 20 + 16 * v);
  const list = (S: Objs) => ({ classes: S.classes.map((_, v) => cls(S, v)), keys: Array.from({ length: S.keys }, (_, v) => key(S, v)) });
  const la = list(A), lb = list(B);
  for (const [k, cause] of [['classes', 'class-order'], ['keys', 'key-order']] as const) {
    if (JSON.stringify([...la[k]].sort()) !== JSON.stringify([...lb[k]].sort())) diffs.push(page(-1, `${k} differ: ${la[k].length} and ${lb[k].length}`));
    else if (JSON.stringify(la[k]) !== JSON.stringify(lb[k])) note(cause);
  }
  if (endsB) { const dead = B.offTab - 28 - endsB.reduce((n, e, i) => n + e - B.off(i), 0); if (dead > 0) note('dead-bytes', dead); }

  const to = new Map<number, number>(), from = new Set<number>(), queue: [number, number][] = [], guesses: Diff[] = [];
  const pair = (i: number, j: number) => { to.set(i, j); from.add(j); queue.push([i, j]); };
  for (let i = 0; i < roots; i++) pair(i, i);

  const read = (S: Objs, i: number) => {
    const marks: Mark[] = [], sites: Site[] = parseRecord(S, i, undefined, undefined, marks).sort((x, y) => x.at - y.at);
    return { sites, marks, start: S.off(i), end: S.end ? S.end(i) : S.off(i + 1) };
  };
  const typeOf = (S: Objs, i: number, r: ReturnType<typeof read>) => r.sites[0]?.kind === 'cls' && r.sites[0].at === r.start + 1 ? S.classes[r.sites[0].v].name : `tag ${S.o[r.start]}`;
  const after = (S: Objs, s: Site) => { if (s.kind !== 'vcls' && s.kind !== 'len') return s.at + 4; let p = s.at; while (S.o[p] & 128) p++; return p + 1; };

  for (let q = 0; q < queue.length; q++) {
    const [i, j] = queue[q];
    if (i !== j) note('record-order');
    let x: ReturnType<typeof read>, y: ReturnType<typeof read>;
    try { x = read(A, i); y = read(B, j); } catch (e) { unknown.push({ record: i, type: '?', field: '', what: `cannot read (ours ${j}): ${(e as Error).message}` }); continue; }
    const type = typeOf(A, i, x);
    const differ = (at: number, what: string) => diffs.push({ record: i, type, field: x.marks.filter(m => m.f && m.at <= at).at(-1)?.f ?? `byte ${at - x.start}`, what });
    if (x.marks.some(m => m.guess)) guesses.push({ record: i, type, field: '', what: 'formatter body: its indexes are only guessed' });
    // the sites cut a record into literal bytes and indexes; both must agree, in turn
    let pa = x.start, pb = y.start, k = 0;
    for (;; k++) {
      // native handles are not page indexes: they stay in the literal bytes
      const s = x.sites.filter(v => v.kind !== 'native')[k], t = y.sites.filter(v => v.kind !== 'native')[k];
      const ea = s ? s.at : x.end, eb = t ? t.at : y.end;
      if (!A.o.subarray(pa, ea).equals(B.o.subarray(pb, eb))) { let n = 0; while (pa + n < ea && A.o[pa + n] === B.o[pb + n]) n++; differ(pa + n, 'value differs'); if (ea - pa !== eb - pb) break; } // same width: the walk goes on
      if (!s || !t) { if (s || t) differ(ea, 'another shape'); break; }
      if (s.kind !== t.kind) { differ(ea, `${s.kind} and ${t.kind}`); break; }
      if ((s.kind === 'cls' || s.kind === 'vcls') && cls(A, s.v) !== cls(B, t.v)) differ(ea, `class ${A.classes[s.v].name} and ${B.classes[t.v].name}`);
      if (s.kind === 'key' && key(A, s.v) !== key(B, t.v)) differ(ea, 'another resource key');
      if (s.kind === 'len' && (s.v > 0x7fffffff || t.v > 0x7fffffff) && s.v !== t.v) differ(ea, 'protected marker differs');
      if (s.kind === 'ref') {
        if (!s.v || !t.v) { if (s.v !== t.v) differ(ea, 'null on one side'); }
        else if (to.has(s.v - 1) || from.has(t.v - 1)) { if (to.get(s.v - 1) !== t.v - 1) differ(ea, 'points at another object'); }
        else pair(s.v - 1, t.v - 1);
      }
      pa = after(A, s); pb = after(B, t);
    }
  }
  for (let i = 0; i < A.n; i++) if (!to.has(i)) unknown.push({ record: i, type: 'EA', field: '', what: 'missing in ours or not reached from the roots' });
  for (let j = 0; j < B.n; j++) if (!from.has(j)) unknown.push({ record: j, type: 'ours', field: '', what: 'extra in ours or not reached from the roots' });
  // a guessed body passed above with every index resolved, but a guessed index may not be one: equal only if both pages number all alike
  if (diffs.length || unknown.length || harmless['record-order'] || harmless['class-order'] || harmless['key-order']) unknown.push(...guesses);
  return done();
}

if (import.meta.url === pathToFileURL(process.argv[1] ?? '').href) {
  const [ea, ours, roots, ends] = process.argv.slice(2);
  if (!roots) { console.error('usage: pw-page-compare.ts <ea.objs> <ours.objs> <roots> [<ends.json>]'); process.exit(2); }
  const r = compare(readFileSync(ea), readFileSync(ours), Number(roots), ends ? JSON.parse(readFileSync(ends, 'utf8')) : undefined);
  for (const [kind, rows] of [['DIFF', r.diffs], ['UNKNOWN', r.unknown]] as const) for (const d of rows) console.log(`${kind} record ${d.record} ${d.type} ${d.field}: ${d.what}`);
  for (const [cause, n] of Object.entries(r.harmless)) console.log(`harmless ${cause} ${n}: ${HARMLESS[cause]}`);
  console.log(`${r.equal ? 'equal' : 'NOT equal'}: ${r.diffs.length} differences, ${r.unknown.length} unknown`);
  process.exit(r.equal ? 0 : 1);
}
