// repro.ts step "npc_ledger" (desimsave-1211): residents before a save against residents after a load, over a fresh game start.
//   {action:"clear", name}            delete the ledger file (first step of the job that makes the save)
//   {action:"mark", name}             remember each resident's last row with a Sim (before and after each hold)
//   {action:"save", name, minHeld}    just before the save: held = NPCs without a Sim now; fewer than minHeld fails (hollow)
//   {action:"list", name}             list the held NPCs' homes
//   {action:"check", name, needsTol}  after the load and page-ins: every held NPC has a Sim, every resident reads back the same
import assert from 'node:assert/strict';
import { existsSync, mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';

export type Row = { id: string | number; name: string; active: boolean; household: string | number; home: string; job: string; age: string; age_days: number; rel: Record<string, string>; sim: boolean; needs?: Record<string, number> };
export type Ledger = { marked: Record<string, Row>; saved?: Row[]; held?: string[] };
const key = (r: Row) => String(r.id);

export function mark(l: Ledger, rows: Row[]): void { for (const r of rows) if (r.sim) l.marked[key(r)] = r; }
// '' or why the save cannot be judged
export function hold(l: Ledger, rows: Row[], minHeld: number): string {
  mark(l, rows);
  l.saved = rows;
  l.held = rows.filter(r => !r.active && !r.sim && l.marked[key(r)]).map(key);
  return l.held.length < Math.max(1, minHeld) ? `FAIL: hollow: ${l.held.length} NPC(s) held at the save, want ${Math.max(1, minHeld)}` : '';
}
export function check(l: Ledger, rows: Row[], needsTol = 40): string[] {
  if (!l.saved?.length || !l.held?.length) return ['hollow: no held NPC in the ledger'];
  const out: string[] = [], now = new Map(rows.map(r => [key(r), r])), held = new Set(l.held);
  if (rows.length !== l.saved.length) out.push(`residents ${l.saved.length} before, ${rows.length} after`);
  for (const b of l.saved) {
    const a = now.get(key(b)), who = `${b.name} (${b.active ? 'household' : held.has(key(b)) ? 'held' : 'npc'})`;
    if (!a) { out.push(`${who}: record lost`); continue; }
    const mustBeIn = held.has(key(b)) || b.sim;
    if (mustBeIn && !a.sim) out.push(`${who}: record but no Sim, home ${a.home}`);
    for (const f of ['active', 'household', 'home', 'job', 'age', 'age_days'] as const) if (a[f] !== b[f]) out.push(`${who}: ${f} ${b[f]} -> ${a[f]}`);
    if (!held.has(key(b)) && !b.active) continue;
    for (const [o, v] of Object.entries(b.rel)) {
      const w = a.rel[o], [s, n] = v.split(' '), [s2, n2] = (w ?? '').split(' ');
      if (!w || s !== s2 || Math.abs(+n - +n2) > 5) out.push(`${who}: relationship ${o} ${v} -> ${w ?? 'none'}`);
    }
    const n0 = l.marked[key(b)]?.needs;
    if (a.sim && n0) for (const [k, v] of Object.entries(n0)) if (!(Math.abs((a.needs?.[k] ?? NaN) - v) <= needsTol)) out.push(`${who}: need ${k} ${v} -> ${a.needs?.[k] ?? 'none'}`);
  }
  return out;
}

type Ag = (cmd: string, args?: any) => Promise<any>;
async function readRows(ag: Ag): Promise<Row[]> {
  const rows: Row[] = [];
  for (;;) {
    const a = await ag('npc_records', { from: rows.length, count: 25 });
    if (!a?.ok) throw new Error(`npc_records: ${a?.error}`);
    rows.push(...a.result.rows);
    if (!a.result.rows.length || rows.length >= a.result.total) return rows;
  }
}
export async function npcLedger(args: any, ag: Ag, dir: string): Promise<{ ok: boolean; result?: any; error?: string }> {
  try {
    if (!/^[\w-]+$/.test(args?.name ?? '')) throw new Error('npc_ledger needs a name');
    const f = join(dir, `${args.name}.json`);
    if (args.action === 'clear') { rmSync(f, { force: true }); return { ok: true, result: 'cleared' }; }
    if (args.action !== 'mark' && !existsSync(f)) throw new Error(`hollow: no ledger ${args.name} (the job that makes the save did not get that far)`);
    const l: Ledger = existsSync(f) ? JSON.parse(readFileSync(f, 'utf8')) : { marked: {} };
    if (args.action === 'list') return { ok: true, result: (l.saved ?? []).filter(r => l.held?.includes(key(r))).map(r => `${r.name} ${r.home}`) };
    const rows = await readRows(ag);
    if (args.action === 'check') { const e = check(l, rows, args.needsTol); return e.length ? { ok: false, error: `${e.length} difference(s): ${e.join('; ')}`.slice(0, 4000) } : { ok: true, result: `same: ${rows.length} residents, held ${l.held!.length}, missing 0` }; }
    const why = args.action === 'save' ? hold(l, rows, args.minHeld ?? 1) : args.action === 'mark' ? (mark(l, rows), '') : `unknown action ${args.action}`;
    mkdirSync(dirname(f), { recursive: true });
    writeFileSync(f, JSON.stringify(l));
    return why ? { ok: false, error: why } : { ok: true, result: `${args.action}: ${rows.length} residents, held ${l.held?.length ?? 0}: ${rows.filter(r => l.held?.includes(key(r))).map(r => r.name).join(', ')}` };
  } catch (e) { return { ok: false, error: String(e) }; }
}

if (import.meta.main && process.argv[2] === '--self-check') {
  const R = (id: string, x: Partial<Row> = {}): Row => ({ id, name: id, active: false, household: 'h', home: 'L', job: 'Cook L2', age: 'Adult', age_days: 3, rel: { z: 'Friend 40' }, sim: true, needs: { Hunger: 50 }, ...x });
  const led = (): Ledger => { const l: Ledger = { marked: {} }; mark(l, [R('a'), R('b'), R('hh', { active: true })]); assert.equal(hold(l, [R('a', { sim: false, needs: undefined }), R('b'), R('hh', { active: true })], 1), ''); return l; };
  const ok = [R('a'), R('b'), R('hh', { active: true })], sw = (x: Partial<Row>) => [R('a', x), ...ok.slice(1)];
  assert.deepEqual(led().held, ['a']);
  assert.deepEqual(check(led(), ok), []);
  assert.match(hold({ marked: {} }, ok, 0), /hollow: 0/);
  assert.match(hold({ marked: {} }, [R('a', { sim: false })], 1), /hollow: 0/, 'never seen with a Sim is not held');
  assert.match(check({ marked: {} }, ok)[0], /hollow/);
  for (const [x, re] of [[{ sim: false, needs: undefined }, /a \(held\): record but no Sim/], [{ home: 'M' }, /home L -> M/], [{ job: '' }, /job Cook/], [{ age: 'Elder' }, /age Adult/], [{ age_days: 4 }, /age_days/], [{ household: 'x' }, /household h/],
    [{ rel: {} }, /relationship z Friend 40 -> none/], [{ rel: { z: 'Friend 46' } }, /relationship/], [{ rel: { z: 'Enemy 40' } }, /relationship/], [{ needs: { Hunger: 9 } }, /need Hunger/], [{ needs: {} }, /need Hunger 50 -> none/]] as [Partial<Row>, RegExp][])
    { const e = check(led(), sw(x)); assert.equal(e.length, 1, JSON.stringify([x, e])); assert.match(e[0], re); }
  assert.deepEqual(check(led(), ok.slice(1)).length, 2, 'lost record: count and name');
  assert.match(check(led(), [...ok.slice(0, 2), R('hh', { active: true, sim: false })])[0], /hh \(household\): record but no Sim/);
  console.log('npc-ledger self-check: PASS');
}
