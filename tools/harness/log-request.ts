// Permission to read raw game-log lines (AGENTS.md Token discipline (7), Rodney 2026-12-13). Agents may not read logs by hand (hook
// .claude/hooks/log-read-guard.ts); when a script cannot answer, an agent asks, Rodney approves.
//   node tools/harness/log-request.ts ask --file <path> --lines <max> --why "<reason>" --tried "<scripts used>"
//   node tools/harness/log-request.ts wait <id> [--minutes 10]    bounded wait (0 from 20:00 to 08:00 PHT, config)
//   node tools/harness/log-request.ts usage <percent>              main agent only, when Rodney states weekly usage; > cap: scripts only
//   node tools/harness/log-request.ts list                         open requests (agents put them in their report)
//   node tools/harness/log-request.ts approve <id> | deny <id>     ONLY Rodney, typed with `!` (the hook refuses it for every agent)
//   node tools/harness/log-request.ts --self-check
// Store: <main checkout>/probe-out/log-requests/<id>.json. A grant = one file, one agent, a line limit, 10 minutes from the approval.
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, readdirSync, readFileSync, statSync, writeFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';

export type Req = { id: string; agent: string; time: string; file: string; size: number; lines: number; why: string; tried: string; estTokens: number; status: 'open' | 'approved' | 'denied'; expires?: string };
export const NO_PERMISSION = 'no permission: use the scripts (status/verdict/triage-diff/log-lines), take other work, or hand the question to the Lenovo through PR #3.';
export const MIN_WHY = 25, MIN_TRIED = 10;
export const phtHour = (now: Date) => (now.getUTCHours() + 8) % 24;
export type Lim = { nightStartPht: number; nightEndPht: number; usageCapPercent: number; usageResetDowPht: number; usageResetHourPht: number };
export const loadLim = (): Lim => JSON.parse(readFileSync(resolve(import.meta.dirname, 'log-guard.config.json'), 'utf8'));
export const isNight = (now: Date, l: Lim) => { const h = phtHour(now); return h >= l.nightStartPht || h < l.nightEndPht; };
export const waitMinutes = (asked: number, now: Date, l: Lim) => (isNight(now, l) ? 0 : Math.min(Math.max(asked, 0), 10));
// Weekly usage (Rodney states the number, the main agent records it): counts until the next weekly reset (default Thursday 14:00 PHT).
export const lastReset = (now: Date, l: Lim) => { const d = new Date(now.getTime() + 8 * 3600e3); let c = Date.UTC(d.getUTCFullYear(), d.getUTCMonth(), d.getUTCDate() - ((d.getUTCDay() - l.usageResetDowPht + 7) % 7), l.usageResetHourPht); if (c > d.getTime()) c -= 7 * 86400e3; return new Date(c - 8 * 3600e3); };
export type Usage = { percent: number; time: string };
export const usageBlocked = (u: Usage | null | undefined, now: Date, l: Lim) => !!u && new Date(u.time) >= lastReset(now, l) && u.percent > l.usageCapPercent;
export const USAGE_REASON = 'usage above 95%: scripts only. No raw log reading, also with an approval; go on with status/verdict/triage-diff/log-lines or other work.';
export const readUsage = (dir = storeDir()): Usage | null => { try { return JSON.parse(readFileSync(resolve(dir, 'usage.json'), 'utf8')); } catch { return null; } };
export const validate = (a: { file?: string; lines?: number; why?: string; tried?: string }): string | null =>
  !a.file ? '--file missing' : !(a.lines! > 0 && a.lines! <= 2000) ? '--lines must be 1..2000'
  : (a.why ?? '').trim().length < MIN_WHY ? `--why needs >= ${MIN_WHY} characters (say what the scripts could not answer)`
  : (a.tried ?? '').trim().length < MIN_TRIED ? `--tried needs >= ${MIN_TRIED} characters (name the scripts you ran)` : null;
export const activeGrant = (reqs: Req[], file: string, agent: string, now: Date) =>
  reqs.find(r => r.status === 'approved' && r.file === file && (r.agent === agent || r.agent === 'any') && r.expires && new Date(r.expires) > now);

export function storeDir(): string {
  const common = execFileSync('git', ['rev-parse', '--path-format=absolute', '--git-common-dir'], { encoding: 'utf8' }).trim();
  return resolve(dirname(common), 'probe-out', 'log-requests');
}
export function loadAll(dir = storeDir()): Req[] {
  return existsSync(dir) ? readdirSync(dir).filter(f => f.endsWith('.json')).flatMap(f => { try { return [JSON.parse(readFileSync(resolve(dir, f), 'utf8')) as Req].filter(r => r.id); } catch { return []; } }) : [];
}
const norm = (p: string) => resolve(p).replace(/\\/g, '/');
const opt = (a: string[], k: string) => { const i = a.lastIndexOf(k); return i >= 0 ? a[i + 1] : undefined; };

function main(a: string[]) {
  const cmd = a[0], dir = storeDir(), now = new Date(), lim = loadLim();
  mkdirSync(dir, { recursive: true });
  const save = (r: Req) => writeFileSync(resolve(dir, r.id + '.json'), JSON.stringify(r, null, 1));
  const get = (id?: string) => { const f = resolve(dir, `${id ?? ''}.json`); if (!id || !/^[\w-]+$/.test(id) || !existsSync(f)) { console.error('unknown id'); process.exit(1); } return JSON.parse(readFileSync(f, 'utf8')) as Req; };
  if (cmd === 'usage') {
    const pc = Number(a[1]); if (!(pc >= 0 && pc <= 100)) { console.error('usage: usage <percent 0..100> (main agent, when Rodney states it)'); process.exit(1); }
    writeFileSync(resolve(dir, 'usage.json'), JSON.stringify({ percent: pc, time: now.toISOString() }));
    console.log(`weekly usage ${pc}% recorded${pc > lim.usageCapPercent ? ' (above cap: scripts only, asks refused, approvals stop counting)' : ''}; valid until ${new Date(lastReset(now, lim).getTime() + 7 * 86400e3).toISOString()}`);
  } else if (cmd === 'ask') {
    if (usageBlocked(readUsage(dir), now, lim)) { console.error(USAGE_REASON); process.exit(1); }
    const v = { file: opt(a, '--file'), lines: Number(opt(a, '--lines')), why: opt(a, '--why'), tried: opt(a, '--tried') };
    const bad = validate(v); if (bad) { console.error('refused: ' + bad); process.exit(1); }
    const file = norm(v.file!), size = existsSync(file) ? statSync(file).size : 0;
    const id = `${now.toISOString().replace(/\D/g, '').slice(2, 14)}-${Math.random().toString(36).slice(2, 6)}`;
    const r: Req = { id, agent: opt(a, '--agent') ?? 'any', time: now.toISOString(), file, size, lines: v.lines, why: v.why!.trim(), tried: v.tried!.trim(), estTokens: v.lines * 25, status: 'open' };
    save(r);
    console.log(`request ${id} written (file ${file}, ${size} bytes, <= ${v.lines} lines, ~${r.estTokens} tokens). Rodney approves with: !node tools/harness/log-request.ts approve ${id}`);
    console.log(`Next: node tools/harness/log-request.ts wait ${id} --minutes 10, or take other work. Name this open request in your final report.`);
  } else if (cmd === 'wait') {
    const r0 = get(a[1]), end = Date.now() + (usageBlocked(readUsage(dir), now, lim) ? 0 : waitMinutes(Number(opt(a, '--minutes') ?? 10), now, lim)) * 60000;
    let r = r0;
    for (;;) { r = get(a[1]); if (r.status !== 'open' || Date.now() >= end) break; Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, 5000); }
    console.log(r.status === 'approved' ? `approved: ${r.file}, <= ${r.lines} lines, until ${r.expires}. Use Read with limit<=${r.lines}, or head/tail -n.` : r.status === 'denied' ? 'denied. ' + NO_PERMISSION : (isNight(now, lim) || usageBlocked(readUsage(dir), now, lim) ? 'night or usage cap: no waiting, go on with the scripts. ' : '') + NO_PERMISSION + ` (request ${r.id} stays open)`);
    process.exit(r.status === 'approved' ? 0 : 3);
  } else if (cmd === 'list') {
    const open = loadAll(dir).filter(r => r.status === 'open');
    console.log(open.length ? open.map(r => `${r.id} ${r.agent} ${r.time} ${r.file} <=${r.lines} lines ~${r.estTokens}tok | why: ${r.why.slice(0, 160)} | tried: ${r.tried.slice(0, 80)}`).join('\n') : 'no open requests');
  } else if (cmd === 'approve' || cmd === 'deny') {
    const r = get(a[1]); r.status = cmd === 'approve' ? 'approved' : 'denied';
    if (cmd === 'approve') r.expires = new Date(now.getTime() + 10 * 60000).toISOString();
    save(r); console.log(`${r.id} ${r.status}${r.expires ? ' until ' + r.expires : ''}`);
  } else { console.error('usage: ask|wait|list|approve|deny, see file header'); process.exit(1); }
}

function selfCheck() {
  const ok = { file: 'a.log', lines: 40, why: 'script output is empty for this job id', tried: 'verdict.ts, triage-diff.ts' };
  assert.equal(validate(ok), null);
  assert.ok(validate({ ...ok, why: 'short' })); assert.ok(validate({ ...ok, tried: 'none' })); assert.ok(validate({ ...ok, lines: 0 })); assert.ok(validate({ ...ok, lines: 99999 })); assert.ok(validate({ ...ok, file: '' }));
  const L = loadLim(), at = (u: string) => new Date(`2026-12-13T${u}Z`); // PHT = UTC+8: 20:00 PHT = 12:00Z, 08:00 PHT = 00:00Z
  assert.equal(waitMinutes(10, at('11:59:00'), L), 10, '19:59'); assert.equal(waitMinutes(10, at('12:00:00'), L), 0, '20:00'); assert.equal(waitMinutes(10, at('23:59:00'), L), 0, '07:59'); assert.equal(waitMinutes(10, at('00:00:00'), L), 10, '08:00');
  const g: Req = { id: 'x', agent: 'a1', time: '', file: '/l/ts3native.log', size: 1, lines: 40, why: '', tried: '', estTokens: 1, status: 'approved', expires: '2026-12-13T05:30:00Z' };
  assert.ok(activeGrant([g], '/l/ts3native.log', 'a1', at('05:00:00')), 'valid');
  assert.ok(!activeGrant([g], '/l/ts3native.log', 'a1', at('05:31:00')), 'expired');
  assert.ok(!activeGrant([g], '/l/other.log', 'a1', at('05:00:00')), 'other file');
  assert.ok(!activeGrant([g], '/l/ts3native.log', 'a2', at('05:00:00')), 'other agent');
  assert.ok(!activeGrant([{ ...g, status: 'open' }], '/l/ts3native.log', 'a1', at('05:00:00')), 'open is not a grant');
  assert.ok(activeGrant([{ ...g, agent: 'any' }], '/l/ts3native.log', 'zz', at('05:00:00')), 'any agent');
  // usage: reset = Thursday 14:00 PHT = 06:00Z; 2026-12-13 is a Sunday, so the last reset was Thu 2026-12-10 06:00Z
  assert.equal(lastReset(at('05:00:00'), L).toISOString(), '2026-12-10T06:00:00.000Z');
  assert.equal(lastReset(new Date('2026-12-17T05:59:00Z'), L).toISOString(), '2026-12-10T06:00:00.000Z'); assert.equal(lastReset(new Date('2026-12-17T06:00:00Z'), L).toISOString(), '2026-12-17T06:00:00.000Z');
  const u = (percent: number, time = '2026-12-13T01:00:00Z') => ({ percent, time });
  assert.ok(!usageBlocked(u(86), at('05:00:00'), L), '86'); assert.ok(!usageBlocked(u(95), at('05:00:00'), L), '95 is not above'); assert.ok(usageBlocked(u(96), at('05:00:00'), L), '96');
  assert.ok(usageBlocked(u(96), new Date('2026-12-17T05:59:00Z'), L), 'before reset still counts'); assert.ok(!usageBlocked(u(96), new Date('2026-12-17T06:00:00Z'), L), 'after the reset it no longer counts');
  assert.ok(!usageBlocked(null, at('05:00:00'), L), 'no record');
  console.log('log-request self-check ok');
}
if (process.argv.includes('--self-check')) selfCheck();
else if (process.argv[1] && resolve(process.argv[1]) === resolve(import.meta.filename)) main(process.argv.slice(2));
