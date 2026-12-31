// Faults the 12-31 auditors found by hand (chain-audit-1231 items 7, 10, 16, 22, 27, 32), moments write/start, for the repros a
// queue runs. All are J: the text shows a risk, a person decides. Pure over the queue json and repros.json; prints nothing.
import assert from 'node:assert/strict';
import type { AuditCtx, Finding } from './types.ts';
import { jobsOf, reproIds } from './lint-util.ts';
import { envFor } from './env.ts';

export const rules = [
  { id: 'older-lines', n: 103, moments: 'write,start', source: 'chain-audit-1231 item 7' },
  { id: 'pending-once', n: 104, moments: 'write,start', source: 'chain-audit-1231 item 7' },
  { id: 'same-repro', n: 105, moments: 'write,start', source: 'chain-audit-1231 item 7' },
  { id: 'require-soft', n: 107, moments: 'write,start', source: 'chain-audit-1231 item 10' },
  { id: 'recloud-refusal', n: 108, moments: 'write,start', source: 'chain-audit-1231 item 16' },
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
export const pendingOnce = (steps: any[]): string[] => steps.filter(s => s.soft === undefined && /pending 0\b/.test(String(s.mustMatch ?? '')) && !s.until && !s.mustMatchRetryS).map(s => String(s.args?.args?.[0] ?? s.cmd));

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

export function check(queue: string, json: any, repros: Map<string, Repro>): Finding[] {
  const out: Finding[] = [];
  for (const id of new Set(jobsOf(json).flatMap(reproIds))) {
    const steps = stepsOf(repros.get(id)?.steps ?? []);
    const o = olderLines(steps), p = pendingOnce(steps);
    if (o.length) out.push(J('older-lines', queue, `repro ${id}: value_check ${o.join(', ')} after a value_mark log "(?!)" accepts a line from before the event (second load, or the same line already read); mark the same log regex, or use beat`));
    const r = refusalBlind(steps);
    if (r.length) out.push(J('recloud-refusal', queue, `repro ${id}: re-cloud wait matches only "recloud out" with no retryOn (${r.slice(0, 3).join(', ')}); add retryOn on "recloud refused ... (retry)"`));
    if (p.length) out.push(J('pending-once', queue, `repro ${id}: "pending 0" read once (${p.join(', ')}): a good build can still be pending; add until or mustMatchRetryS`));
  }
  for (const j of jobsOf(json)) {
    const steps = reproIds(j).flatMap(id => stepsOf(repros.get(id)?.steps ?? []));
    const soft = requireSoft(j, steps);
    if (soft.length) out.push(J('require-soft', queue, `job ${j.id}: logRequire /${soft[0]}/${soft.length > 1 ? ` (+${soft.length - 1})` : ''} fails the job on a line whose repro step is soft; move it to logReport, or prove it in another job`));
  }
  return out;
}

export function audit(ctx: AuditCtx): Finding[] {
  if (ctx.moment !== 'write' && ctx.moment !== 'start') return [];
  const repros = envFor(ctx).repros as Map<string, Repro>;
  const live = ctx.queues.map(q => ({ ...q, json: q.json && { ...q.json, jobs: jobsOf(q.json).filter(j => !q.skip?.includes(j.id)) } }));
  return [...live.flatMap(q => q.json ? check(q.name, q.json, repros) : []), ...sameRepro(live)];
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
  const wait = (x: object = {}) => ({ cmd: 'c', until: { cmd: 'reflect_call', args: { args: ['recloud-poll'] }, all: [{ path: '', matches: 'recloud out lot=' }], ...x } });
  assert.equal(refusalBlind([wait()]).length, 1);
  assert.equal(refusalBlind([wait({ retryOn: { matches: 'x' } })]).length, 0);
  console.log('lint-wait self-check ok');
}
