// Queue lint of docs/1011 §2.1 / §2.2 / §2.4: 9 rewind auto, 12 clouded queue grouped by save, 13 smoke stops an
// independentJobs queue, 34 expected wall time vs budget, 64 wait hygiene of a chain / backlog script (start moment).
import { existsSync, readFileSync } from 'node:fs';
import { estMin } from '../queue-merge.ts';
import type { AuditCtx, Finding } from './types.ts';
// mutant: ["audit() dead (docs/1014 #9; check: node tools/harness/test-audit.ts --self-check)","export const audit = (ctx: AuditCtx) => check(ctx, envFor(ctx));","export const audit = (ctx: AuditCtx) => [];"]
import { type Env, envFor, finding, jobsOf } from './env.ts';
// self-check: node tools/harness/test-audit.ts --self-check covers this module
// mutant: ["smoke stop not enforced", "j.stopQueueOnFail !== true", "j.stopQueueOnFail === true"]
// mutant: ["rewind false needs no reason", "typeof j0.rewindReason !== 'string'", "false"]
// mutant: ["budget start never fails", "total > e.budgetMin) V(", "total < 0) V("]
// mutant: ["sleep 60 allowed", "[6-9]\\d|", "[7-9]\\d|"]

export const rules = [
  { id: 'rewind', n: 9, moments: 'write,start', source: 'AGENTS.md' },
  { id: 'clouded-group', n: 12, moments: 'write,start', source: 'AGENTS.md' },
  { id: 'smoke-stop', n: 13, moments: 'write,start', source: 'AGENTS.md' },
  { id: 'budget', n: 34, moments: 'write(P),start(V)', source: 'docs/1011' },
  { id: 'wait-hygiene', n: 64, moments: 'start', source: 'AGENTS.md, docs/1009' },
];
// shell waits that leak or stall (AGENTS.md "Waiting"): sleep over 60 s, a sleep loop, tail -f / -F
export const WAIT_BAD: [RegExp, string][] = [
  [/\bsleep\s+(?:[6-9]\d|\d{3,})\b/, 'sleep over 60 s'],
  [/\b(?:while|until)\b[^\n]*(?:\n[^\n]*){0,6}?\bsleep\b/, 'sleep loop'],
  [/\btail\s+-[fF]\b/, 'tail -f'],
];
export const regexCases = {
  'sleep over 60 s': { match: ['sleep 299', 'sleep 60 && x'], noMatch: ['sleep 30', 'sleep 5s'] },
  'sleep loop': { match: ['while true; do x; sleep 5; done', 'until [ -f a ]; do\n sleep 2\ndone'], noMatch: ['while read l; do echo $l; done'] },
  'smoke id': { match: ['bp-writer-memos-smoke', 'smoke-bp'], noMatch: ['sv-fold-smoke-identity', 'bp-smokey'] },
  'tail -f': { match: ['tail -f log | grep x', 'tail -F a'], noMatch: ['tail -n 5 log'] },
};
// a measurement / gate smoke job: id ends in -smoke or starts with smoke- (sv-fold-smoke-identity is a fold check, not a gate)
export const SMOKE_ID = /(?:^smoke-|-smoke$)/i;
const fmt = (m: number) => m >= 90 ? `${(m / 60).toFixed(1)} h` : `${Math.round(m)} min`;

export function check(ctx: AuditCtx, e: Env, readScript = (p: string) => existsSync(p) ? readFileSync(p, 'utf8') : ''): Finding[] {
  const out: Finding[] = [], V = (rule: string, q: string, msg: string) => out.push(finding(rule, 'violation', q, msg, e));
  let total = 0;
  if (ctx.moment === 'register') return out; // register runs the pin rules only (docs/1011 §3.2: 3, 7, 8)
  for (const q of ctx.queues) {
    if (/\.(sh|ps1|cmd)$/i.test(q.path)) { // a chain / backlog script given at start
      const t = readScript(q.path);
      for (const [re, what] of WAIT_BAD) if (re.test(t)) V('wait-hygiene', q.name, `${what} in a chain script | fix: node tools/harness/watch.ts / waitfor.ts (one bounded wait), not a shell loop`);
      continue;
    }
    const j0 = q.json ?? {}, jobs = jobsOf(j0); // rule 1 (regexCases) stays in queue.ts parse, which this dry-run already ran
    if (Array.isArray(j0) || j0.rewind === undefined) V('rewind', q.name, 'no queue-level "rewind" | fix: "rewind": "auto"');
    else if (j0.rewind === false && typeof j0.rewindReason !== 'string') V('rewind', q.name, '"rewind": false without "rewindReason" | fix: "rewind": "auto", or give the reason');
    if (/clouded/i.test(q.name) && jobs.length > 1 && !j0.rewindGroupBySave && !jobs.some((j: any) => j.foldGroup))
      V('clouded-group', q.name, `clouded queue of ${jobs.length} jobs without rewindGroupBySave (one snapshot per world) | fix: node tools/harness/snapshot-worlds.ts ${q.path} --out ${q.path}`);
    if (j0.independentJobs) for (const j of jobs) if (SMOKE_ID.test(j.id) && j.stopQueueOnFail !== true)
      V('smoke-stop', q.name, `smoke job ${j.id} in an independentJobs queue without job-level "stopQueueOnFail": true`);
    const min = jobs.reduce((s: number, j: any) => s + estMin(j), 0); total += min;
    if (ctx.moment === 'write' && min > e.budgetMin) out.push(finding('budget', 'proposal', q.name, `~${fmt(min)} expected, over the ${fmt(e.budgetMin)} day budget: take the fold / merge / order proposals, or split it for the second laptop`, e));
  }
  if (ctx.moment === 'start' && total > e.budgetMin) V('budget', 'chain', `~${fmt(total)} expected over ${ctx.queues.length} queue(s), budget ${fmt(e.budgetMin)} (--budget-min / TS3_AUDIT_BUDGET_MIN) | fix: apply the P lines, then move a queue to the second laptop`);
  return out;
}
export const audit = (ctx: AuditCtx) => check(ctx, envFor(ctx));
