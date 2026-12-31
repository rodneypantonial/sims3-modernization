// Does our load lose a mop Jig, or was it already missing from the save? (docs/data/results/2026-12-31-save-matrix.md, run-1)
// Queue script job (run.script), game loaded on a live lot:
//   jig-reload.ts make <Matrix-name>   force a mop, save under that name while the Jig exists (needs Born=0)
//   jig-reload.ts lookup born0|born1   on a load of that save: look the Jig id up paused, now and after 10 s
// lookup exits 0 whenever the lookup was valid, whether the Jig is present or not. Test-only; loads are never saved.
import assert from 'node:assert/strict';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { stallGuard } from './game-alive.ts';
import { BIN } from './game-exe.ts';

const SAVE = process.argv[3] ?? '', PORT = 47891;
const OUT = join(resolve(import.meta.dirname, '..', '..'), 'probe-out', 'jig-reload');
const sleep = (ms: number) => new Promise(r => setTimeout(r, ms));
const log = (m: string) => console.log(`${new Date().toISOString().slice(11, 19)} ${m}`);

/** Born value of the last start line in ts3native.log, undefined without one. */
export function bornOf(text: string): string | undefined {
  return [...text.matchAll(/clouded: born version \d+ Born=(\d+) /g)].at(-1)?.[1];
}
/** yes / no, or a throw when the answer is not about the object (timeout, game gone, wrong object). */
export function present(r: { ok?: boolean; result?: { type?: string }; error?: unknown }): 'yes' | 'no' {
  if (r.ok && /(^|\.)\w*Jig\w*$/.test(r.result?.type ?? '')) return 'yes';
  if (!r.ok && /no object with id/.test(String(r.error))) return 'no';
  throw new Error(`lookup could not run: ${JSON.stringify(r).slice(0, 200)}`);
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

async function make(): Promise<void> {
  if (born() !== '0') throw new Error(`make needs Born=0, ts3native.log says ${born()}`);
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
  await agent('auto_dialog');
  await must('save_game', { name: SAVE });
  const guard = stallGuard(`save ${SAVE}`, { port: PORT });
  for (const end = Date.now() + 300_000; ; await sleep(2000)) {
    if ((await agent('async_log')).result?.some((l: string) => l.includes(`save ${SAVE} -> `))) break;
    const why = await guard();
    if (why || Date.now() > end) throw new Error(why || `save ${SAVE} not finished within 300 s`);
  }
  if (present(await agent('object_details', { target: id })) !== 'yes') throw new Error(`jig ${id} gone during the save: not saved mid-mop, run again`);
  mkdirSync(OUT, { recursive: true });
  writeFileSync(join(OUT, 'id.json'), JSON.stringify({ id, control: String(control.id), save: SAVE }));
  log(`jig-make: saved ${SAVE} with id=${id} present`);
}

async function lookup(arm: string): Promise<void> {
  const { id, control, save } = JSON.parse(readFileSync(join(OUT, 'id.json'), 'utf8'));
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
    log(`jig-lookup: id=${id} present=${present(await agent('object_details', { target: id }))} arm=${arm} paused=yes t=${after}s`);
  }
}

if (process.argv[2] === '--self-check') {
  assert.ok(readFileSync(join(import.meta.dirname, 'cycle.ts'), 'utf8').includes(`default: '${PORT}'`), 'PORT must be the probe port cycle.ts uses');
  assert.equal(bornOf('x clouded: born version 1 Born=0 SaveLoad=1 '), '0');
  assert.equal(bornOf('nothing'), undefined);
  assert.equal(present({ ok: true, result: { type: 'Sims3.Gameplay.Objects.Jig' } }), 'yes');
  assert.equal(present({ ok: false, error: 'McpException: no object with id 5' }), 'no');
  assert.throws(() => present({ ok: false, error: 'timeout' }));
  assert.throws(() => present({ ok: true, result: { type: 'Sims3.Gameplay.Objects.Chair' } }));
  console.log('jig-reload self-check ok');
} else if (process.argv[2] === 'make' && SAVE.startsWith('Matrix-')) await make();
else if (process.argv[2] === 'lookup' && /^born[01]$/.test(process.argv[3] ?? '')) await lookup(process.argv[3]);
else { console.error('usage: jig-reload.ts make Matrix-<name> | lookup born0|born1 | --self-check'); process.exit(2); }
