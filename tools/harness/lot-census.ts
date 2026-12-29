// "Do most lots cloud now?" (queue clouded-census-1229). Repro commands of repro.ts:
//   lot_types  : first new game: home / community per lot id (one list_lots request), written for the census job.
//   cloud_census : both jobs (args born:false = the played town of the first job, no born lot expected): "visitorclear census" once settled and again after playMin of unpaused play.
// Test only, read only (set_speed normal is the one change).   node tools/harness/lot-census.ts --self-check
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname } from 'node:path';

export type Ag = (cmd: string, args?: object, timeoutS?: number) => Promise<any>;
export type Io = { ag: Ag; log: (l: string) => void; sleep: (ms: number) => Promise<unknown>; now: () => number; // selftest-pure-ok: injected clock
  logSize: () => number; logFrom: (start: number) => string; beat: () => Promise<number | null>; typesFile: string };

const PENDING = /previous request still pending/i;
const lastLine = (t: string) => t.trimEnd().split(/\r?\n/).at(-1)?.slice(0, 200) ?? '';

/** Hang or lag, said with the frame counter (agent heartbeat) and the last ts3native.log line. */
export async function hangText(io: Pick<Io, 'beat' | 'sleep' | 'logFrom'>): Promise<string> { // selftest-pure-ok: injected clock
  const a = await io.beat(); await io.sleep(10000); const b = await io.beat(); // selftest-pure-ok: injected clock
  const what = a === null || b === null ? 'agent status unreadable' : a === b ? 'game HANGS (frame counter frozen)' : 'game runs but LAGS (frame counter moves)';
  return `${what}: frame counter ${a} -> ${b} in 10 s; last log line: ${lastLine(io.logFrom(0)) || 'none'}`;
}

// One request at a time: a refused one was not sent, so it is asked again, with a limit.
async function ask(io: Io, cmd: string, args: object = {}, maxS = 600): Promise<any> {
  const t0 = io.now();
  for (let said = t0; ;) {
    const r = await io.ag(cmd, args, 120);
    if (r?.ok) return r.result;
    const error = String(r?.error);
    if (!PENDING.test(error) && !/no reply/i.test(error)) throw new Error(`${cmd}: ${error}`);
    if (io.now() - t0 > maxS * 1000) throw new Error(`${cmd}: not answered in ${maxS} s; ${await hangText(io)}`);
    if (io.now() - said >= 60000) { said = io.now(); io.log(`waiting ${Math.round((said - t0) / 1000)} s: ${cmd} ${JSON.stringify(args)} is pending (${error})`); }
    await io.sleep(5000); // selftest-pure-ok: injected clock
  }
}

export async function lotTypes(io: Io): Promise<string> {
  const lots: any[] = await ask(io, 'list_lots');
  const types: Record<string, string> = {};
  // shortcut: no per-lot World.LotIsEmpty (82 requests took 27 min behind the born-second-pass recloud), so empty lots count as their zone; ask list_lots for it if a world with empty lots matters
  for (const l of lots) types[BigInt(l.id).toString()] = String(l.type).startsWith('community') ? 'community' : 'home';
  if (!lots.length) throw new Error('lot_types: no lots');
  mkdirSync(dirname(io.typesFile), { recursive: true });
  writeFileSync(io.typesFile, JSON.stringify(types));
  const n = (t: string) => Object.values(types).filter(v => v === t).length;
  return `lot_types: ${lots.length} lots, home ${n('home')}, community ${n('community')}`;
}

export type Lot = { id: string; name: string; clouded: boolean; reason: string };
export type Census = { eligible: number; clouded: number; born: number; kept: number; noReason: number; lots: Lot[] };

/** The total line of the answer plus this call's per-lot lines; throws on a missing number. */
export function parseCensus(total: string, logText: string): Census {
  const m = /^visitor-census: (?:OK|FAIL) lots=(\d+) clouded=(\d+) born=(\d+) kept=(\d+) no-reason=(\d+)$/.exec(total.trim());
  if (!m) throw new Error(`census total line not readable: ${total.slice(0, 200)}`);
  const [eligible, clouded, born, kept, noReason] = m.slice(1).map(Number);
  const lots = [...logText.matchAll(/visitor-census: lot=0x([0-9A-F]{16}) name="(.*)" state=(clouded|kept reason=(.*?))\r?$/gm)]
    .map(x => ({ id: BigInt('0x' + x[1]).toString(), name: x[2], clouded: x[3] === 'clouded', reason: x[4] ?? '' }));
  return { eligible, clouded, born, kept, noReason, lots };
}

export function report(label: string, c: Census, total: number, types: Record<string, string>): { lines: string[]; fail: string[] } {
  const fail: string[] = [], kept = c.lots.filter(l => !l.clouded), out = c.lots.length - kept.length;
  if (out !== c.clouded || kept.length !== c.kept) fail.push(`per-lot lines say clouded ${out} kept ${kept.length}, total line ${c.clouded}/${c.kept}`);
  if (c.clouded + c.kept !== c.eligible) fail.push(`clouded ${c.clouded} + kept ${c.kept} != eligible ${c.eligible}`);
  if (c.noReason || kept.some(l => !l.reason || l.reason === 'none')) fail.push(`${c.noReason} kept lot(s) without a reason`);
  const untyped = c.lots.filter(l => !types[l.id]).length;
  if (untyped) fail.push(`${untyped} lot(s) without a type`);
  // "refused:<x>" and "occupied:<x>" are summed with their detail: the detail is the reason
  const by = new Map<string, string[]>();
  for (const l of kept) by.set(l.reason, [...(by.get(l.reason) ?? []), l.name || l.id]);
  const sums = [...by].sort((a, b) => b[1].length - a[1].length);
  const perType = ['home', 'community', 'empty'].map(t => {
    const of = c.lots.filter(l => types[l.id] === t);
    return `${t} ${of.filter(l => l.clouded).length}/${of.length} clouded`;
  }).join(', ');
  const pct = c.eligible ? Math.round(100 * c.clouded / c.eligible) : 0;
  return {
    fail,
    lines: [
      `census ${label}: total ${total}, eligible ${c.eligible}, clouded ${c.clouded}, born clouded ${c.born}, kept ${c.kept}; ${perType}`,
      `census ${label}: clouded (${out}): ${c.lots.filter(l => l.clouded).map(l => l.name || l.id).join('; ')}`,
      ...sums.map(([r, names]) => `census ${label}: kept reason=${r} (${names.length}): ${names.join('; ')}`),
      `SUMMARY ${label}: ${c.clouded} of ${c.eligible} lots clouded (${pct}%), kept because of ${sums.map(([r, n]) => `${r} ${n.length}`).join(', ') || 'nothing'}`,
    ],
  };
}

/** Lots the born second pass put back in its queue: the last answer was a cancel by time, save or a stale walk, with a retry left (SaveAllCore.SecondRequeue, 3 retries). */
export function requeued(logText: string): Set<string> {
  const fails = new Map<string, number>(), out = new Set<string>();
  for (const m of logText.matchAll(/born-second-pass recloud lot=0x([0-9A-F]{16}) answer (.*)/g)) {
    const id = BigInt('0x' + m[1]).toString(), failed = /walk stale|cancelled \((frozen-timeout|save)\)/.test(m[2]);
    if (failed) fails.set(id, (fails.get(id) ?? 0) + 1);
    if (failed && fails.get(id)! <= 3) out.add(id); else out.delete(id);
  }
  return out;
}

async function census(io: Io): Promise<Census> {
  const start = io.logSize();
  const total = String(await ask(io, 'reflect_call', { path: 'Ts3Fixes.Fixes.CloudedBornCheck', args: ['visitorclear census'] }));
  let c = parseCensus(total, io.logFrom(start));
  for (let i = 0; i < 6 && c.lots.length < c.eligible; i++) { await io.sleep(5000); c = parseCensus(total, io.logFrom(start)); } // selftest-pure-ok: injected clock
  return c;
}

async function play(io: Io): Promise<number> {
  const t = await ask(io, 'time');
  // the agent caps a dialog window at 900 s, the census runs up to 30 min: re-armed each call, or a late dialog pauses the game and locks the speed
  await ask(io, 'dialog_expect', { seconds: 900, accept_all: true, all_seconds: 900 });
  if (/^pause/i.test(String(t.speed))) await ask(io, 'set_speed', { speed: 'normal' });
  return Number(t.minutes_total);
}

/** Settled = the four counts equal in 3 reads 60 s apart while unpaused (born lots stopped paging in) and no lot still waiting for a re-cloud, at most settleMaxMin. */
export async function cloudCensus(io: Io, a: { playMin?: number; settleMaxMin?: number; born?: false; minClouded?: number }): Promise<string> {
  const types: Record<string, string> = JSON.parse(readFileSync(io.typesFile, 'utf8'));
  const total = (await ask(io, 'list_lots')).length;
  const t0 = io.now(), max = (a.settleMaxMin ?? 20) * 60000;
  let prev = '', same = 0, waiting = 0, c: Census;
  for (;;) {
    await play(io);
    c = await census(io);
    if (!prev) report('first read', c, total, types).lines.forEach(io.log); // a late failure keeps a SUMMARY
    const key = `${c.eligible}/${c.clouded}/${c.born}/${c.kept}`;
    same = key === prev ? same + 1 : 1; prev = key;
    io.log(`settling ${Math.round((io.now() - t0) / 1000)} s: eligible/clouded/born/kept ${key}, same ${same}/3`);
    const again = requeued(io.logFrom(0));
    waiting = c.lots.filter(l => !l.clouded && (l.reason === 'ready' || l.reason === 'wait' || again.has(l.id))).length;
    if (same >= 3 && c.noReason === 0 && !waiting || io.now() - t0 >= max) break;
    await io.sleep(60000); // selftest-pure-ok: injected clock
  }
  const first = report(waiting ? `NOT SETTLED (cap, ${waiting} lots still waiting)` : same >= 3 ? 'settled' : 'NOT settled (cap)', c, total, types);
  first.lines.forEach(io.log);
  const simStart = await play(io);
  let sim = simStart;
  for (let m = 1; m <= (a.playMin ?? 10); m++) { await io.sleep(60000); sim = await play(io); io.log(`playing minute ${m}: sim minutes +${sim - simStart}`); } // selftest-pure-ok: injected clock
  const e = await census(io), end = report('after play', e, total, types);
  end.lines.forEach(io.log);
  // a lot clouded at the settle that a Sim visits during the play is not lost
  const was = new Set(c.lots.filter(l => l.clouded).map(l => l.id));
  const visited = e.lots.filter(l => !l.clouded && l.reason.startsWith('occupied:') && was.has(l.id)).length;
  io.log(`after play minimum: clouded ${e.clouded}, with ${visited} visited ${e.clouded + visited}`);
  const fail = [...first.fail, ...end.fail, ...(sim > simStart ? [] : ['sim clock did not move during the play'])];
  if (waiting) fail.push(`${waiting} lots still waiting for a re-cloud at the cap`);
  if (c.clouded < (a.minClouded ?? 0)) fail.push(`clouded ${c.clouded} under the minimum ${a.minClouded}`);
  if (e.clouded + visited < (a.minClouded ?? 0)) fail.push(`after play: clouded ${e.clouded} plus visited ${visited} under the minimum ${a.minClouded}`);
  if (c.born === 0 && a.born !== false) fail.push('born 0: the skip list of the first job was not used');
  if (fail.length) throw new Error(`cloud_census: ${fail.join('; ')}`);
  return end.lines.at(-1)!;
}

if (process.argv[1]?.endsWith('lot-census.ts') && process.argv.includes('--self-check')) {
  const assert = (await import('node:assert/strict')).default;
  const line = (n: number, s: string) => `x visitor-census: lot=0x${n.toString(16).toUpperCase().padStart(16, '0')} name="L${n}" state=${s}\r\n`;
  const c = parseCensus('visitor-census: OK lots=3 clouded=1 born=1 kept=2 no-reason=0', line(1, 'clouded') + line(2, 'kept reason=near') + line(3, 'kept reason=near'));
  const r = report('t', c, 3, { 1: 'home', 2: 'community', 3: 'empty' });
  assert.deepEqual(r.fail, []);
  assert.equal(r.lines[1], 'census t: clouded (1): L1');
  assert.equal(r.lines.at(-1), 'SUMMARY t: 1 of 3 lots clouded (33%), kept because of near 2');
  assert.ok(r.lines[0].includes('home 1/1 clouded, community 0/1 clouded, empty 0/1 clouded'));
  assert.equal(report('t', { ...c, eligible: 4 }, 4, { 1: 'home', 2: 'home', 3: 'home' }).fail.length, 1);
  assert.equal(report('t', { ...c, lots: c.lots.slice(1) }, 3, {}).fail.length, 2);
  assert.throws(() => parseCensus('visitor-census: threw X', ''));
  let beats = 0;
  assert.match(await hangText({ beat: async () => 7, sleep: async () => {}, logFrom: () => 'a\nlast\n' }), /HANGS.*7 -> 7.*last log line: last/); // selftest-pure-ok: injected clock
  assert.match(await hangText({ beat: async () => ++beats, sleep: async () => {}, logFrom: () => '' }), /LAGS/); // selftest-pure-ok: injected clock
  // a pending request is asked again, not failed
  let n = 0;
  const io = { ag: async () => ++n < 3 ? { ok: false, error: 'RPCException: previous request still pending' } : { ok: true, result: [] }, now: () => n, sleep: async () => {}, log: () => {} } as unknown as Io; // selftest-pure-ok: injected clock
  assert.deepEqual(await ask(io, 'list_lots'), []);
  // lot_types is one request; a census job that dies late has already logged a SUMMARY
  const { tmpdir } = await import('node:os'), typesFile = `${tmpdir()}/lot-census-selfcheck.json`;
  const sent: string[] = [], said: string[] = [];
  const io2 = { typesFile, now: () => 0, ag: async (cmd: string) => { sent.push(cmd); return { ok: true, result: cmd === 'list_lots' ? [{ id: '1', type: 'residential' }, { id: '2', type: 'communityPark' }] : 'visitor-census: threw X' }; } } as unknown as Io;
  assert.equal(await lotTypes(io2), 'lot_types: 2 lots, home 1, community 1');
  assert.deepEqual(sent, ['list_lots']);
  let reads = 0;
  const io3 = { typesFile, now: () => 0, sleep: async () => {}, logSize: () => 0, log: (l: string) => said.push(l), logFrom: () => line(1, 'clouded'), // selftest-pure-ok: injected clock
    ag: async (cmd: string) => ({ ok: true, result: cmd === 'list_lots' ? [{}] : cmd === 'time' ? { minutes_total: 1, speed: 'normal' } : cmd === 'dialog_expect' ? {} : ++reads > 1 ? 'late failure' : 'visitor-census: OK lots=1 clouded=1 born=0 kept=0 no-reason=0' }) } as unknown as Io;
  await assert.rejects(cloudCensus(io3, {}), /not readable/);
  assert.ok(said.includes('SUMMARY first read: 1 of 1 lots clouded (100%), kept because of nothing'));
  // lots still waiting for a re-cloud are not settled, however static the counts are
  for (const reason of ['wait', 'ready']) for (const clears of [true, false]) {
    let t = 0, n = 0;
    const out: string[] = [], done = () => clears && n > 5;
    const io4 = { typesFile, now: () => t, sleep: async (ms: number) => { t += ms; }, logSize: () => 0, log: (l: string) => out.push(l), logFrom: () => line(1, done() ? 'clouded' : `kept reason=${reason}`), // selftest-pure-ok: injected clock
      ag: async (cmd: string) => ({ ok: true, result: cmd === 'list_lots' ? [{}] : cmd === 'time' ? { minutes_total: t, speed: 'normal' } : cmd === 'dialog_expect' ? {} : (n++, `visitor-census: OK lots=1 clouded=${+done()} born=1 kept=${+!done()} no-reason=0`) }) } as unknown as Io;
    const run = cloudCensus(io4, { playMin: 1, settleMaxMin: 10 });
      if (clears) await run; else await assert.rejects(run, /1 lots still waiting for a re-cloud at the cap/);
    assert.equal(out.some(l => l.startsWith('SUMMARY settled:')), clears);
    assert.equal(out.some(l => l.startsWith('SUMMARY NOT SETTLED (cap, 1 lots still waiting):')), !clears);
  }
  // a cancelled freeze is waiting while a retry is left, final once the 3 retries are used up
  const ans = (a: string) => 'x cloudedborn: born-second-pass recloud lot=0x0000000000000001 answer recloud: ' + a + '\r\n';
  const late = ans('REFUSED frozen lot cancelled (frozen-timeout)');
  for (const [log, waits] of [[late, true], [ans('REFUSED frozen lot cancelled (save)').repeat(3), true], [late.repeat(4), false],
    [late + ans('out'), false], [ans('REFUSED frozen lot cancelled (household)'), false]] as const) assert.equal(requeued(log).has('1'), waits, log);
  const out5: string[] = [];
  let t5 = 0;
  const io5 = { typesFile, now: () => t5, sleep: async (ms: number) => { t5 += ms; }, logSize: () => 0, log: (l: string) => out5.push(l), logFrom: () => late + line(1, 'kept reason=refused:x'), // selftest-pure-ok: injected clock
    ag: async (cmd: string) => ({ ok: true, result: cmd === 'list_lots' ? [{}] : cmd === 'time' ? { minutes_total: t5, speed: 'normal' } : cmd === 'dialog_expect' ? {} : 'visitor-census: OK lots=1 clouded=0 born=1 kept=1 no-reason=0' }) } as unknown as Io;
  await assert.rejects(cloudCensus(io5, { playMin: 1, settleMaxMin: 10 }), /still waiting for a re-cloud at the cap/);
  assert.ok(out5.some(l => l.startsWith('SUMMARY NOT SETTLED (cap, 1 lots still waiting):')));
  // the minimum holds after the play too; a lot a Sim visits during the play is not lost
  for (const [reason, ok] of [['near', false], ['occupied:Sim X', true]] as const) {
    let t = 0, n = 0;
    const io6 = { typesFile, now: () => t, sleep: async (ms: number) => { t += ms; }, logSize: () => 0, log: () => {}, logFrom: () => line(1, n > 3 ? `kept reason=${reason}` : 'clouded'), // selftest-pure-ok: injected clock
      ag: async (cmd: string) => ({ ok: true, result: cmd === 'list_lots' ? [{}] : cmd === 'time' ? { minutes_total: t, speed: 'normal' } : cmd === 'dialog_expect' ? {} : `visitor-census: OK lots=1 clouded=${+(++n <= 3)} born=1 kept=${+(n > 3)} no-reason=0` }) } as unknown as Io;
    const run = cloudCensus(io6, { playMin: 1, settleMaxMin: 10, minClouded: 1 });
    if (ok) await run; else await assert.rejects(run, /after play: clouded 0 plus visited 0 under the minimum 1/);
  }
  // settled, nothing waiting, but too few clouded: a FAIL, the minimum itself passes
  for (const [minClouded, ok] of [[1, true], [2, false]] as const) {
    let t6 = 0;
    const io6 = { typesFile, now: () => t6, sleep: async (ms: number) => { t6 += ms; }, logSize: () => 0, log: () => {}, logFrom: () => line(1, 'clouded'), // selftest-pure-ok: injected clock
      ag: async (cmd: string) => ({ ok: true, result: cmd === 'list_lots' ? [{}] : cmd === 'time' ? { minutes_total: t6, speed: 'normal' } : cmd === 'dialog_expect' ? {} : 'visitor-census: OK lots=1 clouded=1 born=0 kept=0 no-reason=0' }) } as unknown as Io;
    const run = cloudCensus(io6, { playMin: 1, born: false, minClouded });
    if (ok) await run; else await assert.rejects(run, /clouded 1 under the minimum 2/);
  }
  console.log('lot-census self-check OK');
}
