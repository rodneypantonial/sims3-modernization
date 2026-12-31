// Faults the 12-31 auditors found by hand (chain-audit-1231 items 7, 10, 16, 22, 27, 32), moments write/start, for the repros a
// queue runs. All are J: the text shows a risk, a person decides. Pure over the queue json and repros.json; prints nothing.
import assert from 'node:assert/strict';
import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import type { AuditCtx, Finding } from './types.ts';
import { jobsOf, reproIds } from './lint-util.ts';
import { envFor } from './env.ts';
import { treeOf } from './dead-switch.ts';
import { recloudAutoFor } from '../recloud-auto.ts';

export const rules = [
  { id: 'older-lines', n: 103, moments: 'write,start', source: 'chain-audit-1231 item 7' },
  { id: 'pending-once', n: 104, moments: 'write,start', source: 'chain-audit-1231 item 7' },
  { id: 'same-repro', n: 105, moments: 'write,start', source: 'chain-audit-1231 item 7' },
  { id: 'require-soft', n: 107, moments: 'write,start', source: 'chain-audit-1231 item 10' },
  { id: 'recloud-refusal', n: 108, moments: 'write,start', source: 'chain-audit-1231 item 16' },
  { id: 'pending-trigger', n: 109, moments: 'write,start', source: 'chain-audit-1231 item 22' },
  { id: 'off-unsaid', n: 110, moments: 'write,start', source: 'chain-audit-1231 item 22' },
  { id: 'require-stricter', n: 111, moments: 'write,start', source: 'chain-audit-1231 item 27' },
  { id: 'notice-unwritten', n: 112, moments: 'write,start', source: 'chain-audit-1231 item 32' },
  { id: 'save-nowait', n: 113, moments: 'write,start', source: 'chain-audit-1231 item 32' },
  { id: 'busy-resend', n: 114, moments: 'write,start', source: 'chain-audit-1231, coordinator 12-31' },
  { id: 'refused-end', n: 115, moments: 'write,start', source: 'chain-audit-part3-1231 item 63' },
  { id: 'census-jump', n: 116, moments: 'write,start', source: 'chain-audit-part3-1231 item 62' },
  { id: 'recloud-unread', n: 117, moments: 'write,start', source: 'release audit 12-31' },
];

type Repro = { id: string; steps?: any[] };
const stepsOf = (node: any): any[] => (Array.isArray(node) ? node.flatMap(stepsOf) : !node || typeof node !== 'object' ? []
  : [...(typeof node.cmd === 'string' ? [node] : []), ...Object.entries(node).filter(([k]) => !['regexCases', 'cleanup', 'until', 'args'].includes(k)).flatMap(([, v]) => stepsOf(v))]);
const J = (rule: string, queue: string, msg: string): Finding => ({ rule, kind: 'judge', queue, msg });

// a value_mark with log "(?!)" marks 0, so the check reads the last matching line of the whole log, however old
export const olderLines = (steps: any[]): string[] => {
  const never = new Set<string>(), seen: string[] = [], out: string[] = []; let loads = 0;
  for (const s of steps) {
    if (/^load_(save|world)$/.test(s.cmd)) loads++;
    const a = s.args ?? {};
    if (s.cmd === 'value_mark') a.log === '(?!)' ? never.add(a.name) : never.delete(a.name);
    if (s.cmd === 'value_check' && a.log && !a.beat && a.atLeast >= 1 && never.has(a.name) && (loads >= 2 || seen.includes(a.log))) out.push(a.name);
    if (s.cmd === 'value_check' && a.log) seen.push(a.log);
  }
  return out;
};
// a lot is "pending" only until its page-in ends: after a wait for that (or a Save As-free save, for saveload-roundtrip) it reads 0 at once
const drained = (s: any) => !!s.until && (/CloudedBornLeft|RecloudPending/.test(JSON.stringify(s.until.args ?? '')) && (s.until.all ?? []).some((c: any) => c.equals === 0)
  || /checks 0\b/.test(JSON.stringify(s.until.all ?? '')));
export const pendingOnce = (steps: any[]): string[] => {
  const out: string[] = []; let done = false, saved = false;
  for (const s of steps) {
    const op = String(s.args?.args?.[0] ?? s.cmd);
    if (/^(load_save|load_world|travel_\w+)$/.test(s.cmd) || STARTS.test(op) || op.startsWith('recloud-in')) done = saved = false;
    if (drained(s)) done = true;
    if (s.cmd === 'save_game') saved = true;
    if (s.soft === undefined && /pending 0\b/.test(String(s.mustMatch ?? '')) && !s.until && !s.mustMatchRetryS && !done && !(saved && op === 'saveload-roundtrip')) out.push(op);
  }
  return out;
};

const SAID = new Set(['id', 'note', 'timeoutMin', 'estMin', 'pinReason', 'foldGroup', 'keepPin', 'logRequire', 'logForbid', 'regexCases']);
export function sameRepro(queues: { name: string; json: any; skip?: string[] }[]): Finding[] {
  const by = new Map<string, string[]>();
  for (const q of queues) for (const j of jobsOf(q.json)) if (!q.skip?.includes(j.id) && reproIds(j).length)
    { const k = JSON.stringify(Object.entries(j).filter(([n]) => !SAID.has(n)).sort()); by.set(k, [...(by.get(k) ?? []), `${q.name}:${j.id}`]); }
  return [...by.values()].filter(v => v.length > 1).map(v => J('same-repro', v[0].split(':')[0], `the same run (repro, save, pins, settings) ${v.length} times: ${v.join(', ')}; drop all but one unless the repeat is the test`));
}

// the plain text a regex starts with, past its anchor and logger tag: two regexes with the same start read the same log line
export const lit = (re: string): string => (/^(?:[^\\^$.|?*+()[\]{}]|\\[^\w])*/.exec(re.replace(/^\^?(?:(?:ts3fixes|ts3native|log_match): )?/, ''))?.[0] ?? '').replace(/\\(.)/g, '$1');
const sameLine = (a: string, b: string) => { const x = lit(a), y = lit(b); return Math.min(x.length, y.length) >= 12 && (x.startsWith(y) || y.startsWith(x)); };
const regexesOf = (s: any): string[] => [s.args?.match, s.args?.log, s.mustMatch, ...(s.until?.all ?? []).map((c: any) => c.matches), s.until?.args?.match].filter((x): x is string => typeof x === 'string');
// per logRequire key of the job: the repro steps that read the same line
export const requireSteps = (job: any, steps: any[]) => Object.keys(job.logRequire ?? {}).map(key => ({ key,
  hits: steps.flatMap(s => { const res = regexesOf(s).filter(r => sameLine(key, r)); return res.length ? [{ soft: s.soft !== undefined, res }] : []; }) }));
export const requireSoft = (job: any, steps: any[]): string[] => requireSteps(job, steps).filter(x => x.hits.length && x.hits.every(h => h.soft)).map(x => x.key);

// a re-cloud wait that knows only "recloud out": a refusal runs it to maxS, and a retry answer is never retried
export const refusalBlind = (steps: any[]): string[] => steps.filter(s => {
  const u = s.until;
  return s.soft === undefined && u && JSON.stringify([u.cmd, u.args]).includes('recloud-poll') && !u.retryOn
    && (u.all ?? []).some((c: any) => /recloud out/.test(c.matches ?? '')) && !/refused/i.test(JSON.stringify([u.all, u.failOn ?? null]));
}).map(s => String(s.args?.args?.[0] ?? s.cmd));

// a wait that ends on a refusal too, with no retryOn, while its own or a later check needs the lot out: a busy answer is taken as the end.
// Not flagged: an until that also ends on "idle" (ends on any answer by design), a recloud-in that accepts "started 0"
const wantsOut = (x: unknown) => /recloud out/.test(JSON.stringify(x ?? null));
const needsOut = (s: any) => s.soft === undefined && ((/^recloud-in/.test(String(s.args?.args?.[0] ?? '')) && !(s.mustMatch && new RegExp(s.mustMatch).test('recloud: in asked 1 started 0 ')))
  || wantsOut([s.mustMatch, s.args?.match, s.until?.all]));
const endsRefused = (re: RegExp) => re.test('recloud: recloud refused lot=0x0000000000000000 ') && !re.test('recloud: idle');
export const refusedEnd = (steps: any[]): string[] => steps.flatMap((s, i) => {
  const u = s.until;
  return s.soft === undefined && u && !u.retryOn && (u.all ?? []).some((c: any) => c.matches && endsRefused(new RegExp(c.matches)))
    && (wantsOut(s.mustMatch) || steps.slice(i + 1).some(needsOut)) ? [String(s.args?.args?.[0] ?? s.cmd)] : [];
});

// a re-cloud begin whose answer nothing reads: "REFUSED busy" goes unseen and the next wait runs out
export const unreadRecloud = (steps: any[]): string[] => steps.flatMap(s => {
  const op = String(s.args?.args?.[0] ?? '');
  return s.soft === undefined && !s.mustMatch && !s.until && /^recloud:/.test(op) ? [op] : [];
});

// Sims die and are born over a day change: a "none missing" census must have its mark after the last one
// shortcut: only clock_hour to another weekday counts, not hours played past midnight
export const censusOverJump = (steps: any[]): number => {
  let day = '', marked = false, jumped = false, out = 0;
  for (const s of steps) {
    if (s.cmd === 'clock_hour' && s.args?.day) { jumped ||= marked && s.args.day !== day; day = s.args.day; }
    else if (s.cmd !== 'sim_census') continue;
    else if (s.args?.mark) { marked = true; jumped = false; }
    else if (jumped && s.soft === undefined && /missing/.test(String(s.mustMatch ?? ''))) out++;
  }
  return out;
};

// with the automatic trigger on, new re-clouds keep queueing, so RecloudPending may never read 0
export const waitsPendingZero = (steps: any[]): boolean => steps.some(s => s.soft === undefined && /RecloudPending/.test(JSON.stringify(s.until?.args ?? '')) && (s.until.all ?? []).some((c: any) => c.equals === 0));
// shortcut: hand list of logs-only diagnostics; add a name when another one is flagged
const MEASURE = new Set(['livecensus']);
// a release job that turns on a switch which ships off has to say so: otherwise its PASS reads as shipped behaviour
export function offUnsaid(queue: string, json: any, job: any, steps: any[], kname: Map<string, string>, shipped: Set<string>): string[] {
  if (!(job.releaseDefaults ?? json?.releaseDefaults ?? /release/i.test(queue))) return [];
  const on = steps.filter(s => s.cmd === 'patches').flatMap(s => Object.entries(s.args ?? {})).filter(([n, v]) => v === true && kname.has(n) && !shipped.has(n) && !MEASURE.has(n)).map(([n]) => n);
  const note = String(job.note ?? '') + ' ' + String(json?.note ?? '');
  return /ships? off|off by default|default(?:s)? off/i.test(note) ? [] : [...new Set(on)].filter(n => !note.includes(n));
}

// the logRequire demands a number of 1+ or 2+ that the repro's own check of the same line does not: a good build passes the step and fails the job
const floors = (re: string) => (re.match(/\[[1-9]-9\]/g) ?? []).length;
export const requireStricter = (job: any, steps: any[]): string[] => requireSteps(job, steps)
  .filter(x => x.hits.some(h => !h.soft) && x.hits.every(h => h.soft || h.res.every(r => floors(r) < floors(x.key)))).map(x => x.key);

// a required notice whose text is in no source string: the save path cannot write it. `source` = the fix sources, "a" + "b" joined
export const unwritten = (job: any, source: string): string[] => Object.keys(job.logRequire ?? {}).filter(k => {
  const at = k.indexOf('notice: '), text = at < 0 ? '' : lit(k.slice(at + 8));
  return source !== '' && text.length >= 12 && !source.includes(text);
});
// repro.ts waits for the disk after every save_game except Save As (save-written.ts), so only that one can race the next step
const OVER = /^(save_game|load_save|load_world|main_menu|travel_\w+|quit\w*)$/, waits = (s: any) => /save_in_progress/.test(JSON.stringify(s.until ?? null));
export const saveNoWait = (steps: any[]): string[] => steps.flatMap((s, i) => {
  if (s.cmd !== 'save_game' || !s.args?.save_as || waits(s)) return [];
  const rest = steps.slice(i + 1), end = rest.findIndex(x => OVER.test(x.cmd));
  return rest.slice(0, end < 0 ? rest.length : end).some(waits) ? [] : [String(s.args?.name ?? i + 1)];
});
const sources = new Map<string, string>();
const sourceOf = (repo: string) => {
  if (!sources.has(repo)) {
    const d = join(repo, 'mods/ts3fixes/src');
    sources.set(repo, existsSync(d) ? readdirSync(d).filter(f => f.endsWith('.cs')).map(f => readFileSync(join(d, f), 'utf8')).join('\n').replace(/"\s*\+\s*"/g, '') : '');
  }
  return sources.get(repo)!;
};

// an until that sends the job-starting op again gets "REFUSED busy" while the job runs; poll it instead (a wait for "begun" may resend)
// the ops that begin the job (CloudedRecloud.cs RcHarness, RhHarness, FpoArriveOp); every other recloud-* op only reads or arms
const STARTS = /^recloud($|:|-npc$|-kind:|-unit|-rhnpc$|-rhplayer$|-farrive:)/;
export const busyResend = (steps: any[]): string[] => steps.flatMap(s => {
  const op = String(s.until?.args?.args?.[0] ?? '');
  return STARTS.test(op) && !(s.until.all ?? []).some((c: any) => /begun/.test(c.matches ?? '')) ? [op] : [];
});

export function check(queue: string, json: any, repros: Map<string, Repro>, tree?: { kname: Map<string, string>; shipped: Set<string> } | null, source = ''): Finding[] {
  const out: Finding[] = [];
  for (const id of new Set(jobsOf(json).flatMap(reproIds))) {
    const steps = stepsOf(repros.get(id)?.steps ?? []);
    const o = olderLines(steps), p = pendingOnce(steps);
    if (o.length) out.push(J('older-lines', queue, `repro ${id}: value_check ${o.join(', ')} after a value_mark log "(?!)" accepts a line from before the event (second load, or the same line already read); mark the same log regex, or use beat`));
    const r = refusalBlind(steps);
    if (r.length) out.push(J('recloud-refusal', queue, `repro ${id}: re-cloud wait matches only "recloud out" with no retryOn (${r.slice(0, 3).join(', ')}); add retryOn on "recloud refused ... (retry)"`));
    const n = saveNoWait(steps);
    if (n.length) out.push(J('save-nowait', queue, `repro ${id}: save_game ${n.slice(0, 3).join(', ')} with no wait for save_in_progress=false before the next load, save or the end`));
    const b = busyResend(steps);
    if (b.length) out.push(J('busy-resend', queue, `repro ${id}: until resends ${b.slice(0, 3).join(', ')}, which answers REFUSED busy while its job runs; poll recloud-poll instead`));
    const e = refusedEnd(steps);
    if (e.length) out.push(J('refused-end', queue, `repro ${id}: until ends on "refused" with no retryOn (${e.slice(0, 3).join(', ')}) and a later step needs the lot out; wait for "recloud out" and add retryOn`));
    const u = unreadRecloud(steps);
    if (u.length) out.push(J('recloud-unread', queue, `repro ${id}: ${u.slice(0, 3).join(', ')} with no mustMatch and no until: a refusal is never read; mustMatch "begun" and wait on recloud-poll`));
    if (censusOverJump(steps)) out.push(J('census-jump', queue, `repro ${id}: sim_census "missing 0" compares across a clock_hour day jump; take a new mark after it`));
    if (p.length) out.push(J('pending-once', queue, `repro ${id}: "pending 0" read once (${p.join(', ')}): a good build can still be pending; add until or mustMatchRetryS`));
  }
  for (const j of jobsOf(json)) {
    const steps = reproIds(j).flatMap(id => stepsOf(repros.get(id)?.steps ?? []));
    const gone = unwritten(j, source);
    if (gone.length) out.push(J('notice-unwritten', queue, `job ${j.id}: logRequire /${gone[0]}/: no fix source holds this notice text`));
    const strict = requireStricter(j, steps);
    if (strict.length) out.push(J('require-stricter', queue, `job ${j.id}: logRequire /${strict[0]}/${strict.length > 1 ? ` (+${strict.length - 1})` : ''} asks for a non-zero count the repro's own check does not; a good build may fail it`));
    if (waitsPendingZero(steps) && recloudAutoFor(j, false, steps, json?.offOnPurpose)) out.push(J('pending-trigger', queue, `job ${j.id}: waits for RecloudPending = 0 with the re-cloud trigger on; the count may never reach 0`));
    const off = tree ? offUnsaid(queue, json, j, steps, tree.kname, tree.shipped) : [];
    if (off.length) out.push(J('off-unsaid', queue, `job ${j.id}: release job turns on ${off.join(', ')}, which ships off; say so in the note`));
    const soft = requireSoft(j, steps);
    if (soft.length) out.push(J('require-soft', queue, `job ${j.id}: logRequire /${soft[0]}/${soft.length > 1 ? ` (+${soft.length - 1})` : ''} fails the job on a line whose repro step is soft; move it to logReport, or prove it in another job`));
  }
  return out;
}

export function audit(ctx: AuditCtx): Finding[] {
  if (ctx.moment !== 'write' && ctx.moment !== 'start') return [];
  const repros = envFor(ctx).repros as Map<string, Repro>;
  const live = ctx.queues.map(q => ({ ...q, json: q.json && { ...q.json, jobs: jobsOf(q.json).filter(j => !q.skip?.includes(j.id)) } }));
  return [...live.flatMap(q => q.json ? check(q.name, q.json, repros, treeOf(ctx.repo), sourceOf(ctx.repo)) : []), ...sameRepro(live)];
}

if (process.argv.includes('--self-check') && /lint-wait\.ts$/.test(process.argv[1] ?? '')) {
  const mark = (log: string) => ({ cmd: 'value_mark', args: { name: 'n', log } }), chk = { cmd: 'value_check', args: { name: 'n', log: 'x (\\d)', atLeast: 1 } }, load = { cmd: 'load_save' };
  assert.deepEqual(olderLines([load, load, mark('(?!)'), chk]), ['n']);
  assert.deepEqual(olderLines([load, mark('(?!)'), chk]), [], 'one load, first read');
  assert.deepEqual(olderLines([load, load, mark('x (\\d)'), chk]), [], 'real mark');
  const st = { cmd: 'reflect_call', args: { args: ['roundtrip'] }, mustMatch: 'pending 0 ' };
  assert.deepEqual(pendingOnce([st]), ['roundtrip']);
  assert.deepEqual(pendingOnce([{ ...st, mustMatchRetryS: 60 }]), [], 'retried');
  const job = (id: string, save = 'S') => ({ id, save, run: { repro: 'r' }, note: id });
  assert.equal(sameRepro([{ name: 'a', json: [job('1')] }, { name: 'b', json: [job('2')] }]).length, 1);
  assert.equal(sameRepro([{ name: 'a', json: [job('1')] }, { name: 'b', json: [job('2', 'T')] }]).length, 0, 'other save');
  const req = { logRequire: { 'cloudedborn: catchup slices=[2-9]': 1 } }, step = { cmd: 'log_match', args: { match: 'cloudedborn: catchup slices=' } };
  assert.equal(lit('^ts3fixes: recloud: out lot=0x[0-9A-F]'), 'recloud: out lot=0x');
  assert.equal(requireSoft(req, [{ ...step, soft: 'ok' }]).length, 1);
  assert.equal(requireSoft(req, [{ ...step, soft: 'ok' }, step]).length, 0, 'a hard step checks it too');
  const rc = (x: object = {}) => ({ cmd: 'c', until: { cmd: 'reflect_call', args: { args: ['recloud-poll'] }, all: [{ path: '', matches: 'recloud out lot=' }], ...x } });
  assert.equal(refusalBlind([rc()]).length, 1);
  assert.equal(refusalBlind([rc({ retryOn: { matches: 'x' } })]).length, 0);
  const zero = { cmd: 'c', until: { args: { path: 'X.RecloudPending' }, all: [{ path: '', equals: 0 }] } };
  assert.equal(waitsPendingZero([zero]), true);
  assert.equal(waitsPendingZero([{ ...zero, soft: true }]), false);
  const kn = new Map([['newthing', 'kNew'], ['oldthing', 'kOld']]), sh = new Set(['oldthing']), on = [{ cmd: 'patches', args: { newthing: true, oldthing: true } }];
  assert.deepEqual(offUnsaid('release-x', {}, {}, on, kn, sh), ['newthing']);
  assert.deepEqual(offUnsaid('release-x', {}, {}, [{ cmd: 'patches', args: { livecensus: true } }], new Map([['livecensus', 'kLiveCensus']]), sh), []);
  assert.deepEqual(offUnsaid('release-x', {}, { note: 'newthing ships off' }, on, kn, sh), []);
  assert.deepEqual(offUnsaid('proof-x', {}, {}, on, kn, sh), [], 'not a release job');
  const strictJ = { logRequire: { 'cloudedborn: catchup slices=([2-9])': 1 } };
  assert.equal(requireStricter(strictJ, [step]).length, 1);
  assert.equal(requireStricter(strictJ, [{ ...step, mustMatch: 'cloudedborn: catchup slices=([2-9])' }]).length, 0);
  const note = { logRequire: { 'save-guard: notice: These lots could not load': 1 } };
  assert.equal(unwritten(note, 'Notice("Old text")').length, 1);
  assert.equal(unwritten(note, '"These lots could not load: "').length, 0);
  const save = { cmd: 'save_game', args: { name: 'S', save_as: true } }, wait = { cmd: 'game_state', until: { all: [{ path: 'save_in_progress', equals: false }] } };
  assert.deepEqual(saveNoWait([save, { cmd: 'load_save' }, wait]), ['S']);
  assert.deepEqual(saveNoWait([save, wait, { cmd: 'load_save' }]), []);
  assert.deepEqual(saveNoWait([{ cmd: 'save_game', args: { name: 'S' } }, { cmd: 'load_save' }]), [], 'the runner waits for a plain save');
  const rt = { cmd: 'c', args: { args: ['roundtrip'] }, mustMatch: 'pending 0 ' }, left = { cmd: 'c', until: { args: { path: 'CloudedBornLeft' }, all: [{ equals: 0 }] } };
  assert.deepEqual(pendingOnce([rt]), ['roundtrip']);
  assert.deepEqual(pendingOnce([left, rt]), []);
  assert.deepEqual(pendingOnce([left, { cmd: 'load_save' }, rt]), ['roundtrip']);
  const send = (op: string, matches: string) => ({ cmd: 'c', until: { args: { args: [op] }, all: [{ path: '', matches }] } });
  assert.deepEqual(busyResend([send('recloud-rhnpc', 'recloud out')]), ['recloud-rhnpc']);
  for (const op of ['recloud-instate:0x1', 'recloud-auto:status', 'recloud-askstate', 'recloud-rhout']) assert.deepEqual(busyResend([send(op, 'x')]), [], op);
  assert.deepEqual(busyResend([send('recloud-poll', 'recloud out'), send('recloud', 'begun recloud')]), []);
  const end = (matches: string, x: object = {}) => ({ cmd: 'c', until: { all: [{ path: '', matches }], ...x } }), inn = { cmd: 'c', args: { args: ['recloud-in'] } };
  assert.equal(refusedEnd([end('^recloud: recloud (out|refused) lot='), inn]).length, 1);
  assert.equal(refusedEnd([end('^recloud: recloud out lot='), inn]).length, 0);
  assert.equal(refusedEnd([end('^recloud: recloud (out|refused) lot=', { retryOn: { matches: 'x' } }), inn]).length, 0);
  assert.equal(refusedEnd([end('^recloud: (?!running)'), inn]).length, 0, 'ends on idle too');
  const refOrOut = '^recloud: recloud (out|refused) lot=';
  assert.equal(refusedEnd([{ ...end(refOrOut), mustMatch: '^recloud: recloud out lot=' }]).length, 1, 'own mustMatch needs out');
  assert.equal(refusedEnd([end(refOrOut)]).length, 0, 'nothing needs out');
  assert.equal(refusedEnd([end(refOrOut), { ...inn, mustMatch: 'in asked [0-9]+ started [0-9]+ ' }]).length, 0, 'recloud-in takes started 0');
  assert.equal(refusedEnd([end(refOrOut), { ...inn, mustMatch: 'in asked [0-9]+ started [1-9]' }]).length, 1);
  const begin = { cmd: 'c', args: { args: ['recloud:0x1'] } };
  assert.deepEqual(unreadRecloud([begin]), ['recloud:0x1']);
  assert.deepEqual(unreadRecloud([{ ...begin, mustMatch: 'begun' }, { ...begin, until: {} }, { cmd: 'c', args: { args: ['recloud-in'] } }]), []);
  const cen = (mark?: boolean) => ({ cmd: 'sim_census', args: { mark }, mustMatch: mark ? undefined : '"missing": 0' }), day = (d: string) => ({ cmd: 'clock_hour', args: { day: d, hour: 6 } });
  assert.equal(censusOverJump([day('Monday'), cen(true), day('Tuesday'), cen()]), 1);
  assert.equal(censusOverJump([day('Monday'), cen(true), day('Tuesday'), cen(true), cen()]), 0);
  console.log('lint-wait self-check ok');
}
