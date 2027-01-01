// Rule 481: a job runs a shipped-ON ts3fixes switch OFF and so silently kills other shipped-ON features (visit-home 12-31:
// cloudedrecloudauto off made cloudedrecloudroutecross a no-op). Defaults and dependencies are read from the queue tree's
// sources: SwDefault's cases (Fixes.cs), the tunables (Instantiator.cs) and the one-line gates
// `static bool XOn() { return A() && ShortcutOn("b") && Instantiator.kC; }`. Negated and || terms are not requirements.
// A job says it means it with "offOnPurpose": { "<switch>": "<reason>" } (job or queue key); that does not cover a job or
// queue that claims (note, log rules, repro checks) to prove a switch that the OFF one kills.
import assert from 'node:assert/strict';
import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import type { AuditCtx, Finding } from './types.ts';
import { envFor } from './env.ts';
import { jobsOf, reproIds } from './lint-util.ts';
import { recloudAutoFor } from '../recloud-auto.ts';
// mutant: ["audit() dead (docs/1014 #9; check: node tools/harness/test-audit.ts --self-check)","return tree ? ctx.queues.flatMap","return tree && false ? ctx.queues.flatMap"]
// mutant: ["called gates not followed","return call ? need(call[1], seen) : [];","return [];"]
// mutant: ["harness recloud default ignored","if (auto !== null) set","if (false) set"]
// mutant: ["repro steps not passed","reproIds(j).flatMap(id => repros.get(id)?.steps ?? []), queueWhy","[], queueWhy"]
// mutant: ["slot advice dropped","causes.includes('cloudedrecloudauto') ?","false ?"]
// mutant: ["reason ignored","!claimed.length && off.every(","false && off.every("]
// mutant: ["claim waived by reason","!claimed.length && off.every(","off.every("]
// mutant: ["shared reason accepted",">= SHARED",">= Infinity"]
// mutant: ["forced claim unchecked","FORCED_CLAIM.test(","false && FORCED_CLAIM.test("]

export const rules = [{ id: 'dead-switch', n: 481, moments: 'write,start', source: 'visit-home-shipped-1230' }];
export type Tree = { shipped: Set<string>; needs: Map<string, Set<string>>; kname: Map<string, string> };
type Repro = { id: string; steps?: any[] };

export function parseTree(sources: string[]): Tree {
  const all = sources.join('\n'), kname = new Map<string, string>(), byK = new Map<string, string>(), on = new Set<string>();
  for (const m of all.matchAll(/\bbool (k\w+) = true\b/g)) on.add(m[1]);
  for (const m of all.matchAll(/case "(\w+)": return Instantiator\.(k\w+);/g)) { kname.set(m[1], m[2]); byK.set(m[2], m[1]); }
  const gates = new Map<string, string[]>();
  for (const m of all.matchAll(/static bool (\w+On)\(\)\s*(?:\{\s*return\b|=>)([^;]+);/g)) {
    if (!/\|\|/.test(m[2].replace(/\([^()]*\|\|[^()]*\)/g, ''))) gates.set(m[1], m[2].split('&&').map(s => s.trim()));
  }
  const direct = (t: string) => /^ShortcutOn\("(\w+)"\)$/.exec(t)?.[1] ?? byK.get(/^Instantiator\.(k\w+)$/.exec(t)?.[1] ?? '');
  const need = (g: string, seen: Set<string>): string[] => {
    if (seen.has(g)) return []; seen.add(g);
    return (gates.get(g) ?? []).flatMap(t => { const d = direct(t), call = /^(\w+On)\(\)$/.exec(t); if (d) return [d]; return call ? need(call[1], seen) : []; });
  };
  // a gate belongs to its own term named by the fewest gates (cloudedcatchup && cloudedborn belongs to cloudedcatchup)
  const count = new Map<string, number>();
  for (const terms of gates.values()) for (const d of new Set(terms.map(direct))) if (d) count.set(d, (count.get(d) ?? 0) + 1);
  const needs = new Map<string, Set<string>>();
  for (const [g, terms] of gates) {
    const own = terms.map(direct).filter((x): x is string => !!x).sort((a, b) => count.get(a)! - count.get(b)!)[0];
    if (!own) continue;
    const s = needs.get(own) ?? new Set<string>();
    for (const n of need(g, new Set())) if (n !== own) s.add(n);
    needs.set(own, s);
  }
  const names = new Set([...needs.keys(), ...[...needs.values()].flatMap(s => [...s]), ...kname.keys()]);
  return { shipped: new Set([...names].filter(n => on.has(kname.get(n) ?? ''))), needs, kname };
}

// the switches the job sets, in the order the run applies them: harness recloud default, profile lists, repro patches steps
export function effectiveOff(t: Tree, j: any, repros: Map<string, Repro>, queueWhy?: Record<string, string>): string[] {
  const set = new Map<string, boolean>(), auto = recloudAutoFor(j, j.ourMods === false, reproIds(j).flatMap(id => repros.get(id)?.steps ?? []), queueWhy);
  if (auto !== null) set.set('cloudedrecloudauto', auto);
  for (const [list, v] of [[j.run?.profile?.fixesOn, true], [j.run?.profile?.fixesOff, false]] as const) for (const n of String(list ?? '').split(',').filter(Boolean)) set.set(n, v);
  for (const id of reproIds(j)) for (const s of repros.get(id)?.steps ?? []) if (s?.cmd === 'patches') for (const [n, v] of Object.entries(s.args ?? {})) if (typeof v === 'boolean') set.set(n, v);
  return [...set].filter(([n, v]) => !v && t.shipped.has(n)).map(([n]) => n);
}

// one text on this many different repros was written without reading them
const SHARED = 5, FORCED_CLAIM = /every re-?cloud\b.*\bforced/i;
const FORCED_OP = /"recloud(?:"|:|-npc|-unit|-kind:|-in:|-fill|-auto:now)|^\["(?:recloud_free|npc_home_recloud|clouded_sweep)"/;
const reCloudOp = (steps: any[]) => steps.some(s => !['patches', 'log_match'].includes(s?.cmd) && FORCED_OP.test(JSON.stringify([s?.cmd, s?.args])));

// reason -> the different repros (job id without one) that give it, over all queues; rerun copies count once
export function reasonUses(jsons: any[]): Map<string, Set<string>> {
  const uses = new Map<string, Set<string>>();
  for (const q of jsons) for (const j of q ? jobsOf(q) : []) for (const r of Object.values<any>({ ...q.offOnPurpose, ...j.offOnPurpose })) {
    if (!uses.has(r)) uses.set(r, new Set());
    uses.get(r)!.add(reproIds(j).join('+') || j.id);
  }
  return uses;
}

// a job note must not say the trigger is off while the job runs with it on, or the reverse
const NOTE_OFF = /cloudedrecloudauto off\b|no recloudAuto in the run object|\b(?:re-cloud )?trigger (?:is )?off\b|automatic (?:re-?)?clouding (?:is )?off\b/i;
const NOTE_ON = /cloudedrecloudauto (?:is )?on\b|recloudAuto on\b|\b(?:re-cloud )?trigger (?:is )?on\b|automatic (?:re-?)?clouding (?:is |stays )?on\b/i;
export const noteTrigger = (note: string, auto: boolean | null): string =>
  auto === true && NOTE_OFF.test(note) ? 'the note says the re-cloud trigger is off, but the job runs with it on'
    : auto === false && NOTE_ON.test(note) ? 'the note says the re-cloud trigger is on, but the job runs with it off' : '';

export function deadSwitches(queue: string, json: any, repros: Map<string, Repro>, t: Tree, uses = reasonUses([json])): Finding[] {
  return jobsOf(json).flatMap(j => {
    if (j.ourMods === false) return [];
    const off = effectiveOff(t, j, repros, json?.offOnPurpose), steps = reproIds(j).flatMap(id => repros.get(id)?.steps ?? []);
    const out: Finding[] = [], say = (msg: string) => out.push({ rule: 'dead-switch', kind: 'violation', queue, msg: `job ${j.id}: ${msg}` });
    const wrong = noteTrigger(String(j.note ?? ''), recloudAutoFor(j, false, steps, json?.offOnPurpose));
    if (wrong) say(wrong);
    const dead = [...t.needs].filter(([n, req]) => t.shipped.has(n) && !off.includes(n) && off.some(o => req.has(o))).map(([n]) => n).sort();
    if (!dead.length) return out;
    const claims = JSON.stringify([j.note, json?.note, j.logRequire, j.logForbid, steps.filter(s => s?.cmd !== 'patches')]).toLowerCase();
    const claimed = dead.filter(n => [n, t.kname.get(n)].some(w => w && new RegExp(`\\b${w}\\b`, 'i').test(claims)));
    const why = { ...json?.offOnPurpose, ...j.offOnPurpose };
    if (!claimed.length && off.every(o => !dead.some(d => t.needs.get(d)!.has(o)) || (typeof why[o] === 'string' && why[o]))) {
      for (const o of off.filter(o => dead.some(d => t.needs.get(d)!.has(o)))) {
        const n = uses.get(why[o]!)?.size ?? 0;
        if (n >= SHARED) say(`offOnPurpose.${o}: the same reason text is on ${n} different repros; give this job its own reason from its steps`);
        else if (FORCED_CLAIM.test(why[o]!) && !reCloudOp(steps)) say(`offOnPurpose.${o} says every re-cloud is forced, but the job has no re-cloud op`);
      }
      return out;
    }
    const causes = off.filter(o => dead.some(d => t.needs.get(d)!.has(o)));
    say(`${causes.join(', ')} OFF (ships ON${causes.includes('cloudedrecloudauto') && j.recloudAuto !== true ? '; harness default without "recloudAuto": true' : ''}) kills ${dead.join(', ')}`
      + (claimed.length ? `; claims to prove ${claimed.join(', ')}: turn the switch on` : causes.includes('cloudedrecloudauto') ? ': set "recloudAuto": true, or, when the job forces each lot out with an op (the automatic trigger can hold the single re-cloud slot), add "offOnPurpose": { "<switch>": "<reason>" }'
        : ': turn it on or add "offOnPurpose": { "<switch>": "<reason>" }'));
    return out;
  });
}

const trees = new Map<string, Tree | null>();
export function treeOf(repo: string): Tree | null {
  if (!trees.has(repo)) {
    const d = join(repo, 'mods/ts3fixes/src');
    trees.set(repo, existsSync(d) ? parseTree(readdirSync(d).filter(f => f.endsWith('.cs')).map(f => readFileSync(join(d, f), 'utf8'))) : null);
  }
  return trees.get(repo)!;
}

function repoQueues(repo: string): any[] {
  const d = join(repo, 'tools/harness/queues');
  return existsSync(d) ? readdirSync(d).filter(f => f.endsWith('.json')).map(f => { try { return JSON.parse(readFileSync(join(d, f), 'utf8')); } catch { return null; } }) : [];
}

export function audit(ctx: AuditCtx): Finding[] {
  if (ctx.moment !== 'write' && ctx.moment !== 'start') return [];
  const tree = treeOf(ctx.repo), repros = envFor(ctx).repros as Map<string, Repro>;
  const uses = reasonUses([...repoQueues(ctx.repo), ...ctx.queues.map(q => q.json)]);
  return tree ? ctx.queues.flatMap(q => q.json ? deadSwitches(q.name, q.skip?.length ? { ...q.json, jobs: jobsOf(q.json).filter(j => !q.skip!.includes(j.id)) } : q.json, repros, tree, uses) : []) : [];
}

if (process.argv.includes('--self-check') && /dead-switch\.ts$/.test(process.argv[1] ?? '')) {
  const t = parseTree(['case "cloudedrecloudauto": return Instantiator.kA;\ncase "cloudedrecloud": return Instantiator.kR;\ncase "cross": return Instantiator.kC;\ncase "npc": return Instantiator.kN;',
    'public static bool kA = true; public static bool kR = true; public static bool kC = true; public static bool kN = true; public static bool kSail = true; public static bool kBoat = true;',
    'static bool RcOn() { return ShortcutOn("cloudedrecloud"); }\nstatic bool RtOn() { return ShortcutOn("cloudedrecloudauto") && !sOff && RcOn(); }\nstatic bool XOn() { return RtOn() && ShortcutOn("cross"); }\nstatic bool NOn() => RtOn() && ShortcutOn("npc");']);
  assert.deepEqual([...t.needs.get('cross')!].sort(), ['cloudedrecloud', 'cloudedrecloudauto']);
  assert.deepEqual([...t.needs.get('cloudedrecloudauto')!], ['cloudedrecloud']);
  const arm = { id: 'r', steps: [{ cmd: 'patches', args: { cloudedrecloud: true } }] }, repros = new Map<string, Repro>([['r', arm], ['auto', { id: 'auto', steps: [{ cmd: 'patches', args: {}, note: 'recloud-auto:now' }] }]]);
  const run = (job: any, q: any = {}) => deadSwitches('q', { ...q, jobs: [{ id: 'visit-home', run: { repro: 'r' }, ...job }] }, repros, t).map(f => f.msg);
  assert.match(run({})[0], /cloudedrecloudauto OFF .*harness default.* kills cross, npc/);
  assert.deepEqual(run({ recloudAuto: true }), []);
  assert.deepEqual(run({ offOnPurpose: { cloudedrecloudauto: 'control arm' } }), []);
  assert.deepEqual(run({}, { offOnPurpose: { cloudedrecloudauto: 'control arm' } }), []);
  assert.equal(run({ offOnPurpose: { cloudedrecloudauto: '' } }).length, 1, 'empty reason');
  assert.match(run({ offOnPurpose: { cloudedrecloudauto: 'x' }, note: 'proves npc' })[0], /claims to prove npc/);
  assert.deepEqual(run({ ourMods: false }), []);
  assert.deepEqual(run({ run: { repro: 'auto' } }), [], 'a repro step turns it on');
  assert.match(run({})[0], /recloudAuto.*single re-cloud slot.*offOnPurpose/);
  const same = (n: number) => deadSwitches('q', { jobs: Array.from({ length: n }, (_, i) => ({ id: `j${i}`, run: { repro: `p${i}` }, offOnPurpose: { cloudedrecloudauto: 'control arm' } })) }, repros, t);
  assert.deepEqual(same(4), []);
  assert.match(same(5)[0].msg, /same reason text is on 5 different repros/);
  const forced = { offOnPurpose: { cloudedrecloudauto: 'Every re-cloud in this job is a forced harness op.' } };
  repros.set('op', { id: 'op', steps: [{ cmd: 'reflect_call', args: { args: ['recloud:0x1'] } }] });
  assert.deepEqual(run({ ...forced, run: { repro: 'op' } }), []);
  assert.match(run(forced)[0], /no re-cloud op/);
  for (const [note, auto, bad] of [['Runs with cloudedrecloudauto off.', false, false], ['Runs with cloudedrecloudauto off (no recloudAuto in the run object).', true, true], ['Automatic clouding stays on.', true, false], ['automatic clouding is on', false, true]] as const)
    assert.equal(!!noteTrigger(note, auto), bad, note);
  assert.match(run({ recloudAuto: true, note: 'trigger off' })[0], /note says the re-cloud trigger is off/);
  console.log('dead-switch self-check ok');
}
