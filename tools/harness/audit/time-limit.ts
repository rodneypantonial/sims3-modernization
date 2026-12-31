// Rule time-limit (docs/1011): timeoutMin against the waits the job's repro steps are allowed to take. Below the upper sum
// (waitS + timeoutS + until.maxS of every step) it warns; below the fixed waitS a normal PASS also needs, it is a violation.
//   node tools/harness/audit/time-limit.ts --self-check
import assert from 'node:assert/strict';
import { envFor, jobsOf } from './env.ts';
import type { AuditCtx, Finding } from './types.ts';
// mutant: ["until default 300 s lost", "u.maxS ?? 300", "u.maxS ?? 0"]
// mutant: ["reload steps not counted", "s.args?.reload", "s.args?.noreload"]
// mutant: ["hard limit never", "limit < need ?", "false ?"]

const START_MIN = 3; // game start + load, as queue.ts REPRO_LOAD_MIN

type Repro = { steps?: any[]; loop?: { steps?: any[]; maxMinutes?: number } };
// seconds: single = the longest one wait a step may take; fixed = waitS only; max = waitS + the step's reply timeout + until / waitUntil caps; load_save args.reload steps included
function sum(steps: any[] = []): { fixed: number; max: number; single: number } {
  let fixed = 0, max = 0, single = 0;
  for (const s of steps) {
    const u = s.until, inner = Array.isArray(s.args?.reload) ? sum(s.args.reload) : { fixed: 0, max: 0, single: 0 };
    fixed += (s.waitS ?? 0) + inner.fixed;
    max += (s.waitS ?? 0) + (s.timeoutS ?? 0) + (u ? u.maxS ?? 300 : 0) + (s.waitUntil ? s.maxS ?? 0 : 0) + inner.max;
    single = Math.max(single, inner.single, s.waitS ?? 0, s.timeoutS ?? 0, u ? u.maxS ?? 300 : 0, s.waitUntil ? s.maxS ?? 0 : 0);
  }
  return { fixed, max, single };
}

export function timeLimits(queue: string, json: any, repros: Map<string, Repro>): Finding[] {
  const out: Finding[] = [];
  for (const j of jobsOf(json)) {
    const say = (kind: Finding['kind'], msg: string) => out.push({ rule: 'time-limit', kind, queue, msg: `${j.id}: ${msg}` });
    const r = j.run ?? {}, p = r.profile ?? {};
    if (r.matrix || j.saveMatrix || r.script?.[0]?.includes('save-matrix')) { say('proposal', 'time limit not checked: a matrix job builds its own steps (save-matrix.ts)'); continue; }
    const items: { id: string; windowMin: number }[] = [
      ...(r.repro ? [{ id: r.repro, windowMin: 0 }] : []),
      ...(p.repro ? [{ id: p.repro, windowMin: p.minutes ?? 0 }] : []),
      ...(p.repros ?? []).map((x: any) => ({ id: typeof x === 'string' ? x : x?.id, windowMin: x?.minutes ?? p.minutes ?? 0 })),
    ];
    if (!items.length) continue;
    let fixed = 0, max = 0, single = 0, unknown = '';
    for (const it of items) {
      const repro = repros.get(it.id);
      if (!repro) { unknown = it.id; continue; }
      const s = sum(repro.steps), loop = sum(repro.loop?.steps?.filter(x => x.setup));
      // a profile window holds the steps (a loop repeats inside it); without a window a loop runs up to its own maxMinutes
      fixed += s.fixed + loop.fixed;
      single = Math.max(single, s.single, loop.single);
      max += Math.max(s.max, it.windowMin * 60) + loop.max + (it.windowMin ? 0 : (repro.loop?.maxMinutes ?? 0) * 60);
    }
    if (unknown) say('proposal', `time limit not fully checked: repro ${unknown} is not in repros.json`);
    const limit = j.timeoutMin ?? 60, need = fixed / 60 + START_MIN, upper = max / 60 + START_MIN;
    if (limit >= upper && limit >= need) continue;
    const nums = `timeoutMin ${limit}, fixed waits + start ${need.toFixed(1)} min, all allowed waits + start ${upper.toFixed(1)} min`;
    limit < need ? say('violation', `${nums}: a normal PASS is cut off | fix: raise timeoutMin to ${Math.ceil(upper)}`) :
    limit < single / 60 ? say('violation', `${nums}: below the longest single wait (${(single / 60).toFixed(1)} min), which then never ends on its own | fix: raise timeoutMin to ${Math.ceil(upper)}`) : say('proposal', `${nums}: a slow run is killed before its own waits end`);
  }
  return out;
}

export function audit(ctx: AuditCtx): Finding[] {
  if (ctx.moment !== 'write' && ctx.moment !== 'start') return [];
  const repros = envFor(ctx).repros as Map<string, Repro>;
  return ctx.queues.flatMap(q => q.json ? timeLimits(q.name, q.skip?.length ? { jobs: jobsOf(q.json).filter(j => !q.skip!.includes(j.id)) } : q.json, repros) : []);
}

if (process.argv.includes('--self-check') && /time-limit\.ts$/.test(process.argv[1] ?? '')) {
  const repros = new Map<string, Repro>([
    ['a', { steps: [{ waitS: 120 }, { waitS: 60, timeoutS: 60, until: {} }, { cmd: 'load_save', args: { reload: [{ waitS: 60, until: { maxS: 600 } }] } }, { waitUntil: {}, maxS: 120 }] }], // fixed 4 min, max 20 min
    ['l', { steps: [{ waitS: 60 }], loop: { maxMinutes: 30, steps: [{ setup: true, waitS: 60 }, { waitS: 999 }] } }],
  ]);
  const run = (job: any) => timeLimits('q', { jobs: [{ id: 'j', run: { repro: 'a' }, ...job }] }, repros);
  assert.deepEqual(run({ timeoutMin: 25 }), [], 'good');
  assert.match(run({ timeoutMin: 24 })[0].msg, /timeoutMin 24, fixed waits \+ start 7\.0 min, all allowed waits \+ start 25\.0 min/);
  assert.equal(run({ timeoutMin: 24 })[0].kind, 'proposal', 'below the upper sum: warn');
  assert.equal(run({ timeoutMin: 6 })[0].kind, 'violation', 'below the fixed waits');
  assert.deepEqual(run({}), [], 'default 60');
  assert.equal(run({ timeoutMin: 10 })[0].kind, 'proposal', 'holds the longest single wait');
  assert.equal(run({ timeoutMin: 9 })[0].kind, 'violation', 'below the longest single wait of 10 min');
  assert.match(run({ run: { repro: 'l' } , timeoutMin: 10 })[0].msg, /start 5\.0 min, all allowed waits \+ start 35\.0 min/);
  assert.match(run({ run: { profile: { repros: ['a', 'l'], minutes: 40 } } })[0].msg, /all allowed waits \+ start 84\.0 min/);
  assert.match(run({ run: { repro: 'nope' } })[0].msg, /not in repros\.json/);
  assert.match(run({ run: { matrix: ['x'] } })[0].msg, /not checked: a matrix job/);
  assert.deepEqual(run({ run: { menuMemory: {} } }), [], 'no repro steps');
  console.log('time-limit self-check ok');
}
