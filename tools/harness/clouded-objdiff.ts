// No-AI object diff of clouded round trips (docs/370 §96): reads the `cloudedborn: objdiff ...` rows of a job log, a ts3native log
// or a folder of them, and prints which objects differ, per lot and grouped by class across lots and worlds (one file = one world).
//   node tools/harness/clouded-objdiff.ts <log | folder> [--lots] [--json]
//   node tools/harness/clouded-objdiff.ts <old> <new> [--json]     compare two runs: same / new / gone diffs
//   node tools/harness/clouded-objdiff.ts --self-check
// Known causes are matched by class and kind (KNOWN below), not by message text, so a recurring class labels itself.
import assert from 'node:assert/strict';
import { existsSync, readFileSync, readdirSync, statSync } from 'node:fs';
import { join, resolve } from 'node:path';

export type Row = { world: string; lot: string; kind: 'missing' | 'extra' | 'changed'; cls: string; key: string; id: string; pos: string; owner: string; fields: string };
export type Sum = { world: string; lot: string; via: string; missing: number; extra: number; changed: number; rows: number };

export const ROW = /cloudedborn: objdiff lot=(0x[0-9A-F]{16}) kind=(missing|extra|changed) class=(\S+) key=(\S+) id=(\S+) pos=(\S+) owner=(\S+)(?: fields=(\S+))?/;
export const SUM = /cloudedborn: objdiff-sum lot=(0x[0-9A-F]{16}) via=(\w+) missing=(\d+) extra=(\d+) changed=(\d+) rows=(\d+)/;

// recurring classes of known causes (docs/370 sec. 17 kept spawns, sec. 41 world builder data, sec. 87/94 global manager and VFX)
export const KNOWN: { cause: string; cls: RegExp; kind?: Row['kind'][] }[] = [
  { cause: 'kept script spawn (WeatherStone)', cls: /^WeatherStone/, kind: ['extra', 'missing'] },
  { cause: 'world builder data object', cls: /^WorldBuilderData/ },
  { cause: 'native-only entry / parented VFX (no script object)', cls: /^NoScript$/ },
  { cause: 'global-manager or Sim-held object (sec. 87/94)', cls: /^(TrashPile|Vfx|Effect|FX)/ },
];
export const knownCause = (r: { cls: string; kind: string }): string => KNOWN.find((k) => k.cls.test(r.cls) && (!k.kind || k.kind.includes(r.kind as Row['kind'])))?.cause ?? '';

export function parse(text: string, world: string): { rows: Row[]; sums: Sum[] } {
  const rows: Row[] = [], sums: Sum[] = [];
  for (const ln of text.split(/\r?\n/)) {
    let m = ROW.exec(ln);
    if (m) { rows.push({ world, lot: m[1], kind: m[2] as Row['kind'], cls: m[3], key: m[4], id: m[5], pos: m[6], owner: m[7], fields: m[8] ?? '' }); continue; }
    m = SUM.exec(ln);
    if (m) sums.push({ world, lot: m[1], via: m[2], missing: +m[3], extra: +m[4], changed: +m[5], rows: +m[6] });
  }
  return { rows, sums };
}

export function logFiles(p: string): string[] {
  if (!existsSync(p)) throw new Error(`not found: ${p}`);
  if (statSync(p).isFile()) return [p];
  const out: string[] = [];
  const walk = (d: string, depth: number) => {
    for (const e of readdirSync(d, { withFileTypes: true })) {
      if (e.isDirectory() && depth < 3) walk(join(d, e.name), depth + 1);
      else if (e.isFile() && /\.log$/i.test(e.name)) out.push(join(d, e.name));
    }
  };
  walk(p, 0);
  return out;
}

export function load(p: string): { rows: Row[]; sums: Sum[] } {
  const rows: Row[] = [], sums: Sum[] = [];
  for (const f of logFiles(p)) { const r = parse(readFileSync(f, 'utf8'), f.slice(resolve(p).length).replace(/^[\\/]/, '') || f); rows.push(...r.rows); sums.push(...r.sums); }
  return { rows, sums };
}

export type Group = { cls: string; kind: string; count: number; lots: number; worlds: number; cause: string; fields: string };
export function group(rows: Row[]): Group[] {
  const g = new Map<string, { r: Row; n: number; lots: Set<string>; worlds: Set<string>; fields: Set<string> }>();
  for (const r of rows) {
    const k = `${r.cls}\t${r.kind}`;
    const e = g.get(k) ?? { r, n: 0, lots: new Set(), worlds: new Set(), fields: new Set() };
    e.n++; e.lots.add(`${r.world}|${r.lot}`); e.worlds.add(r.world); if (r.fields) for (const f of r.fields.split(',')) e.fields.add(f);
    g.set(k, e);
  }
  return [...g.values()].map((e) => ({ cls: e.r.cls, kind: e.r.kind, count: e.n, lots: e.lots.size, worlds: e.worlds.size, cause: knownCause(e.r), fields: [...e.fields].sort().join(',') }))
    .sort((a, b) => Number(!!a.cause) - Number(!!b.cause) || b.count - a.count || a.cls.localeCompare(b.cls));
}

export const sig = (r: Row): string => `${r.lot}\t${r.kind}\t${r.cls}\t${r.key}`;
export function compare(oldRows: Row[], newRows: Row[]): { same: string[]; added: string[]; gone: string[] } {
  const cnt = (rs: Row[]) => { const m = new Map<string, number>(); for (const r of rs) m.set(sig(r), (m.get(sig(r)) ?? 0) + 1); return m; };
  const a = cnt(oldRows), b = cnt(newRows), same: string[] = [], added: string[] = [], gone: string[] = [];
  for (const [k, n] of b) { const o = a.get(k) ?? 0; for (let i = 0; i < Math.min(n, o); i++) same.push(k); for (let i = o; i < n; i++) added.push(k); }
  for (const [k, o] of a) for (let i = b.get(k) ?? 0; i < o; i++) gone.push(k);
  const fmt = (k: string) => { const [lot, kind, cls, key] = k.split('\t'); return `${lot} ${kind} ${cls} key=${key}`; };
  return { same: same.map(fmt), added: added.map(fmt), gone: gone.map(fmt) };
}

function report(p: string, lots: boolean): string[] {
  const { rows, sums } = load(p);
  const out: string[] = [];
  if (!rows.length) return [`no objdiff rows in ${p} (no differing lot, or a build before docs/370 §96)`];
  const nl = new Set(rows.map((r) => `${r.world}|${r.lot}`)).size;
  out.push(`${rows.length} differing objects on ${nl} lots, ${new Set(rows.map((r) => r.world)).size} world log(s)`);
  for (const g of group(rows)) out.push(`  ${g.cls} ${g.kind} x${g.count} on ${g.lots} lot${g.lots === 1 ? '' : 's'}${g.fields ? ` (${g.fields})` : ''}  ${g.cause ? `[known: ${g.cause}]` : '[UNKNOWN]'}`);
  if (lots) for (const s of sums) out.push(`  lot ${s.lot} via=${s.via} missing=${s.missing} extra=${s.extra} changed=${s.changed}${s.rows > 40 ? ' (capped, +' + (s.rows - 40) + ' more)' : ''}`);
  if (lots) for (const r of rows) out.push(`    ${r.lot} ${r.kind} ${r.cls} key=${r.key} id=${r.id} pos=${r.pos} owner=${r.owner}${r.fields ? ' fields=' + r.fields : ''}`);
  return out;
}

function selfCheck(): void {
  const log = [
    '12:00:01 cloudedborn: objdiff-sum lot=0x00000000000000AB via=save missing=1 extra=2 changed=1 rows=4',
    '12:00:01 cloudedborn: objdiff lot=0x00000000000000AB kind=missing class=TreePlumbPurple key=0x1234 id=0x00000000000000C1 pos=3,0,3 owner=-',
    '12:00:01 cloudedborn: objdiff lot=0x00000000000000AB kind=extra class=WeatherStone key=0x99 id=0x00000000000000C2 pos=1.5,0,2 owner=-',
    '12:00:01 cloudedborn: objdiff lot=0x00000000000000AB kind=extra class=NoScript key=0x5 id=? pos=- owner=Door:00000000000000C3',
    '12:00:01 cloudedborn: objdiff lot=0x00000000000000AB kind=changed class=Chair key=0x7 id=0x00000000000000C4 pos=1,5,2 owner=- fields=pos,level',
    'cloudedborn: objdiff lot=0x00000000000000AB more=3',
    'cloudedborn: objdiff-sum lot=0x00000000000000CD via=pagein missing=1 extra=0 changed=0 rows=1',
    'cloudedborn: objdiff lot=0x00000000000000CD kind=missing class=TreePlumbPurple key=- id=? pos=- owner=-',
    'unrelated line lot=0x00000000000000AB kind=missing',
  ].join('\n');
  const { rows, sums } = parse(log, 'w1');
  assert.equal(rows.length, 5); assert.equal(sums.length, 2);
  assert.deepEqual([rows[0].kind, rows[0].cls, rows[0].key, rows[0].id, rows[0].pos], ['missing', 'TreePlumbPurple', '0x1234', '0x00000000000000C1', '3,0,3']);
  assert.equal(rows[2].owner, 'Door:00000000000000C3'); assert.equal(rows[3].fields, 'pos,level'); assert.equal(rows[2].id, '?');
  assert.equal(sums[0].via, 'save'); assert.equal(sums[1].rows, 1);
  // regex cases: no match for a bad kind, a short lot, a "more=" line, a summary mistaken for a row
  for (const bad of ['cloudedborn: objdiff lot=0xAB kind=missing class=A key=k id=? pos=- owner=-', 'cloudedborn: objdiff lot=0x00000000000000AB kind=gone class=A key=k id=? pos=- owner=-', 'cloudedborn: objdiff lot=0x00000000000000AB more=3'])
    assert.equal(ROW.test(bad), false, bad);
  assert.equal(SUM.test('cloudedborn: objdiff-sum lot=0x00000000000000AB via=save missing=1 extra=2 changed=1'), false);
  // grouping across lots and worlds, known cause by class and kind
  const two = [...rows, ...parse(log, 'w2').rows];
  const g = group(two), tp = g.find((x) => x.cls === 'TreePlumbPurple')!;
  assert.deepEqual([tp.kind, tp.count, tp.lots, tp.worlds, tp.cause], ['missing', 4, 4, 2, '']);
  assert.equal(g.find((x) => x.cls === 'WeatherStone')!.cause, 'kept script spawn (WeatherStone)');
  assert.equal(g.find((x) => x.cls === 'NoScript')!.cause.startsWith('native-only'), true);
  assert.equal(knownCause({ cls: 'WeatherStone', kind: 'changed' }), '');   // only extra / missing is the kept spawn
  assert.equal(g[0].cause, '');   // unknown first
  // compare: same / new / gone
  const c = compare(rows, rows.filter((r) => r.cls !== 'Chair').concat([{ ...rows[0], cls: 'Rock' }]));
  assert.deepEqual([c.same.length, c.added.length, c.gone.length], [4, 1, 1]);
  assert.ok(c.gone[0].includes('Chair') && c.added[0].includes('Rock'));
  console.log('clouded-objdiff self-check: PASS');
}

if (import.meta.main) {
  const args = process.argv.slice(2);
  if (args.includes('--self-check')) selfCheck();
  else {
    const json = args.includes('--json'), lots = args.includes('--lots'), paths = args.filter((a) => !a.startsWith('--'));
    if (paths.length < 1 || paths.length > 2) { console.error('usage: clouded-objdiff.ts <log|folder> [<new log|folder>] [--lots] [--json]'); process.exit(1); }
    try {
      if (paths.length === 2) {
        const c = compare(load(paths[0]).rows, load(paths[1]).rows);
        if (json) console.log(JSON.stringify(c, null, 1));
        else {
          console.log(`same ${c.same.length}, new ${c.added.length}, gone ${c.gone.length}`);
          for (const k of c.added) console.log(`  NEW  ${k}`);
          for (const k of c.gone) console.log(`  GONE ${k}`);
        }
      } else if (json) { const { rows, sums } = load(paths[0]); console.log(JSON.stringify({ groups: group(rows), rows, sums }, null, 1)); }
      else console.log(report(paths[0], lots).join('\n'));
    } catch (e: any) { console.error(e.message); process.exit(1); }
  }
}
