// Does our load lose a mop Jig, or was it already missing from the save? (docs/data/results/2026-12-31-save-matrix.md, run-1)
// Queue script job (run.script), game loaded on a live lot:
//   jig-reload.ts make <Matrix-name>   force a mop, save under that name while the Jig exists (Born=0)
//   jig-reload.ts make <Matrix-name> born1   the same at Born=1, only saving while the mop interaction still runs
//   jig-reload.ts lookup born0|born1   on a load of that save: look the Jig id up paused, now and after 10 s
//   jig-reload.ts lookup born1 strict   FAIL unless the saved Jig is there: same id, class, lot, level and place
// Without strict, lookup exits 0 whenever the lookup was valid, whether the Jig is present or not (the A/B reports,
// it does not judge). Test-only; loads are never saved.
import assert from 'node:assert/strict';
import { mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { stallGuard } from './game-alive.ts';
import { BIN } from './game-exe.ts';

const SAVE = process.argv[3] ?? '', PORT = 47891;
const OUT = join(resolve(import.meta.dirname, '..', '..'), 'probe-out', 'jig-reload');
const sleep = (ms: number) => new Promise(r => setTimeout(r, ms));
const log = (m: string) => console.log(`${new Date().toISOString().slice(11, 19)} ${m}`);

/** Born value of the last start line in ts3native.log, undefined without one. */
export function bornOf(text: string): string | undefined {
  // Born=1 counts only on the OK line (a failed hook prints it as SKIP); Born=0 always prints as SKIP.
  const m = [...text.matchAll(/(OK|SKIP) +clouded: born version \d+ Born=(\d+) /g)].at(-1);
  return m && (m[1] === 'OK' || m[2] === '0') ? m[2] : undefined;
}
/** yes / no, or a throw when the answer is not about the object (timeout, game gone, wrong object). */
export function present(r: { ok?: boolean; result?: { type?: string }; error?: unknown }): 'yes' | 'no' {
  if (r.ok && /(^|\.)\w*Jig\w*$/.test(r.result?.type ?? '')) return 'yes';
  if (!r.ok && /no object with id/.test(String(r.error))) return 'no';
  throw new Error(`lookup could not run: ${JSON.stringify(r).slice(0, 200)}`);
}

export type Saved = { id: string; born?: string; type?: string; lot?: string; level?: number; position?: { x: number; y: number; z: number } };
/** The name of the running (first queued) interaction of the selected Sim in a `look` answer; throws unless it is a mop. */
export function mopRunning(look: any): string {
  const name = String(look?.active_sim?.queue?.[0]?.name ?? '');
  if (!/\bmop/i.test(name)) throw new Error(`mop interaction not running just before the save (running: ${name || 'nothing'})`);
  return name;
}
/** Strict lookup: throws unless r (object_details of the saved id) is the Jig the save was made with. */
export function sameJig(s: Saved, r: any): void {
  if (s.born !== '1' || !s.type || !s.lot || s.level === undefined || !s.position) throw new Error('id.json is not from a born1 make');
  if (present(r) !== 'yes') throw new Error(`Jig ${s.id} that was in the save is MISSING after the load`);
  const d = r.result;
  const off = d.position ? Math.hypot(d.position.x - s.position.x, d.position.y - s.position.y, d.position.z - s.position.z) : NaN;
  if (d.type !== s.type || d.lot !== s.lot || d.level !== s.level || !(off <= 0.5)) {
    throw new Error(`id ${s.id} is not the saved Jig: ${d.type} lot ${d.lot} level ${d.level} moved ${off}; saved ${s.type} lot ${s.lot} level ${s.level}`);
  }
}

/** true once the agent's async log says the save worked, false while it runs; throws on a failed save. */
export function saveDone(lines: string[] | undefined, name: string): boolean {
  const line = lines?.findLast(l => l.includes(`save ${name} -> `));
  if (line && !line.endsWith(`save ${name} -> ok`)) throw new Error(`save failed: ${line}`);
  return !!line;
}
/** born1 make: only the class the mop's Jig printed in the Born=0 A/B runs; a social or other Jig is not it. */
export function mopJig(type: unknown): void {
  if (type !== 'Sims3.Gameplay.Core.Jig') throw new Error(`new Jig is class=${type}, not the mop's Sims3.Gameplay.Core.Jig: run again`);
}

async function get(path: string): Promise<any> {
  return (await fetch(`http://127.0.0.1:${PORT}/${path}`, { signal: AbortSignal.timeout(30000) })).json();
}
async function agent(cmd: string, args?: object): Promise<any> {
  const q = new URLSearchParams({ cmd, timeout: '20000' });
  if (args) q.set('args', JSON.stringify(args));
  return get(`agent?${q}`);
}
async function must(cmd: string, args?: object): Promise<any> {
  const r = await agent(cmd, args);
  if (!r.ok) throw new Error(`${cmd}: ${r.error}`);
  return r.result;
}
async function paused(): Promise<void> {
  await must('set_speed', { speed: 'pause' });
  const speed = String((await must('time')).speed);
  if (!/pause/i.test(speed)) throw new Error(`game not paused: speed ${speed}`);
}
const born = () => bornOf(readFileSync(join(BIN, 'ts3native.log'), 'utf8'));
const objects = async (query: string): Promise<any[]> => {
  const r = await must('list_objects', { query, include_sims: false, limit: 50 });
  return Array.isArray(r) ? r : r.objects ?? [];
};

async function make(arm: string): Promise<void> {
  if (`born${born()}` !== arm) throw new Error(`make ${arm}, ts3native.log says Born=${born()}`);
  rmSync(join(OUT, 'id.json'), { force: true }); // a failed make leaves nothing for a lookup to read
  await must('autopilot', { enabled: false });
  await paused();
  const before = new Set((await objects('jig')).map(o => String(o.id)));
  const control = (await objects('')).find(o => !o.in_use && !/jig|puddle/i.test(`${o.type} ${o.name}`));
  if (!control) throw new Error('no control object on the lot');
  log(`add_puddle: ${JSON.stringify(await must('add_puddle', { near: 'self', forward: 2, order: 'def:moppuddle' }))}`);
  await must('set_speed', { speed: 'normal' });
  let jig: any;
  for (const end = Date.now() + 300_000; !jig; await sleep(500)) {
    jig = (await objects('jig')).find(o => !before.has(String(o.id)));
    if (!jig && Date.now() > end) throw new Error('no new Jig within 300 s of the mop order');
  }
  await paused();
  const id = String(jig.id), d = await must('object_details', { target: id });
  log(`jig-make: id=${id} class=${d.type} in_use=${d.in_use} used_by=${JSON.stringify(d.used_by)} control=${control.id}`);
  if (arm === 'born1') mopJig(d.type);
  await agent('auto_dialog');
  let mop: string | undefined;
  if (arm === 'born1') {
    mop = mopRunning(await must('look'));
    if (present(await agent('object_details', { target: id })) !== 'yes') throw new Error(`jig ${id} gone before the save`);
    log(`jig-make: presave id=${id} present mop="${mop}" born=1 lot=${d.lot} at=${JSON.stringify(d.position)}`);
  }
  await must('save_game', { name: SAVE });
  const guard = stallGuard(`save ${SAVE}`, { port: PORT });
  for (const end = Date.now() + 300_000; ; await sleep(2000)) {
    if (saveDone((await agent('async_log')).result, SAVE)) break;
    const why = await guard();
    if (why || Date.now() > end) throw new Error(why || `save ${SAVE} not finished within 300 s`);
  }
  if (present(await agent('object_details', { target: id })) !== 'yes') throw new Error(`jig ${id} gone during the save: not saved mid-mop, run again`);
  mkdirSync(OUT, { recursive: true });
  writeFileSync(join(OUT, 'id.json'), JSON.stringify({ id, control: String(control.id), save: SAVE, born: born(), type: d.type, lot: d.lot, level: d.level, position: d.position, mop }));
  log(`jig-make: saved ${SAVE} with id=${id} present`);
}

async function lookup(arm: string, strict: boolean): Promise<void> {
  const saved = JSON.parse(readFileSync(join(OUT, 'id.json'), 'utf8'));
  const { id, control, save } = saved;
  await paused();
  const st = await must('game_state');
  const loaded = String(st.load_file ?? '').split(/[\\/]/).pop()?.replace(/\.sims3$/, '');
  if (loaded !== save) throw new Error(`loaded ${loaded}, expected ${save}`);
  if (`born${born()}` !== arm) throw new Error(`arm ${arm}, ts3native.log says Born=${born()}`);
  for (const after of [0, 10]) {
    await sleep(after * 1000);
    await paused();
    const c = await agent('object_details', { target: control });
    if (!c.ok) throw new Error(`control object ${control} not found (lot not loaded?): ${c.error}`);
    const r = await agent('object_details', { target: id });
    log(`jig-lookup: id=${id} present=${present(r)} arm=${arm} paused=yes t=${after}s`);
    if (strict) { sameJig(saved, r); log(`jig-lookup: strict ok, the saved Jig is there t=${after}s`); }
  }
}

// a FAIL: line is the queue's verdict text; without it the row only says "exit 1 with no verdict line"
function failed(e: Error): void { console.log(`FAIL: jig-reload: ${e.message}`); process.exitCode = 1; }

if (process.argv[2] === '--self-check') {
  assert.ok(readFileSync(join(import.meta.dirname, 'cycle.ts'), 'utf8').includes(`default: '${PORT}'`), 'PORT must be the probe port cycle.ts uses');
  assert.equal(bornOf('x SKIP clouded: born version 1 Born=0 SaveLoad=0 '), '0');
  assert.equal(bornOf('x OK   clouded: born version 1 Born=1 SaveLoad=1 '), '1');
  assert.equal(bornOf('x SKIP clouded: born version 1 Born=1 SaveLoad=0 '), undefined);
  assert.equal(bornOf('nothing'), undefined);
  assert.equal(present({ ok: true, result: { type: 'Sims3.Gameplay.Objects.Jig' } }), 'yes');
  assert.equal(present({ ok: false, error: 'McpException: no object with id 5' }), 'no');
  assert.throws(() => present({ ok: false, error: 'timeout' }));
  assert.throws(() => present({ ok: true, result: { type: 'Sims3.Gameplay.Objects.Chair' } }));
  const saved = { id: '5', born: '1', type: 'Sims3.Gameplay.Core.Jig', lot: 'A', level: 0, position: { x: 1, y: 2, z: 3 } };
  const at = (o: object) => ({ ok: true, result: { type: saved.type, lot: 'A', level: 0, position: { x: 1, y: 2, z: 3 }, ...o } });
  sameJig(saved, at({}));
  assert.throws(() => sameJig(saved, { ok: false, error: 'McpException: no object with id 5' }), /MISSING/);
  assert.throws(() => sameJig(saved, { ok: false, error: 'timeout' }), /could not run/);
  for (const wrong of [{ type: 'Sims3.Gameplay.Objects.SocialJig' }, { lot: 'B' }, { level: 1 }, { position: { x: 3, y: 2, z: 3 } }, { position: undefined }]) {
    assert.throws(() => sameJig(saved, at(wrong)), /not the saved Jig/);
  }
  assert.throws(() => sameJig({ ...saved, born: '0' }, at({})), /born1 make/);
  assert.throws(() => sameJig({ id: '5' }, at({})), /born1 make/);
  assert.equal(mopRunning({ active_sim: { queue: [{ name: 'Mop Up Puddle' }] } }), 'Mop Up Puddle');
  assert.throws(() => mopRunning({ active_sim: { queue: [] } }), /nothing/);
  assert.throws(() => mopRunning({ active_sim: { queue: [{ name: 'Go Here' }, { name: 'Mop Up Puddle' }] } }), /Go Here/);
  assert.throws(() => mopRunning({}), /not running/);
  assert.equal(saveDone(['1:00 save Matrix-a started'], 'Matrix-a'), false);
  assert.equal(saveDone(['1:00 save Matrix-a -> ok'], 'Matrix-a'), true);
  assert.throws(() => saveDone(['1:00 save Matrix-a -> error: IOException: x'], 'Matrix-a'), /save failed/);
  assert.throws(() => mopJig('Sims3.Gameplay.Core.SocialJig'), /class=.*SocialJig/);
  assert.throws(() => mopJig('Sims3.Gameplay.Objects.Jig'), /not the mop/);
  mopJig('Sims3.Gameplay.Core.Jig');
  console.log('jig-reload self-check ok');
} else if (process.argv[2] === 'make' && SAVE.startsWith('Matrix-') && /^born[01]$/.test(process.argv[4] ?? 'born0')) await make(process.argv[4] ?? 'born0').catch(failed);
else if (process.argv[2] === 'lookup' && /^born[01]$/.test(process.argv[3] ?? '') && /^(strict)?$/.test(process.argv[4] ?? '')) await lookup(process.argv[3], process.argv[4] === 'strict').catch(failed);
else { console.error('usage: jig-reload.ts make Matrix-<name> [born1] | lookup born0|born1 [strict] | --self-check'); process.exit(2); }

// mutant: ["strict passes on a missing Jig", "if (present(r) !== 'yes') throw", "if (present(r) !== 'yes') return; if (false) throw"]
// mutant: ["strict takes any Jig at the id", "!(off <= 0.5)", "false"]
// mutant: ["make saves without the mop running", "if (!/\\bmop/i.test(name))", "if (false)"]
// mutant: ["strict accepts a born0 save", "s.born !== '1' || ", ""]
// mutant: ["a failed save passes", "if (line && !line.endsWith(", "if (false && !line.endsWith("]
// mutant: ["another class of Jig passes", "if (type !== 'Sims3", "if (false && type !== 'Sims3"]
