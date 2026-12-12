// Deterministic test audit (docs/1011 §3): the rules of AGENTS.md / session memory as code, one entry point, no model, no game.
// Prints nothing when there is nothing to say; otherwise one line per finding:
//   V <rule> <queue>: <what is wrong> | fix: <command>      violation: exit 2 at write / start / gate
//   P <rule> <queue>: <proposal> (saves ~N min) | do: <command>   proposal: exit 0; never applied by this script
//   node tools/harness/test-audit.ts --at write <queue.json> [...]          queue.ts --dry-run calls it
//   node tools/harness/test-audit.ts --at start <queue.json|script> [...]   chain.ts start calls it (absolute queue paths, chain order)
//   node tools/harness/test-audit.ts --at register <build set>              builds.ts add calls it: not-started queues on that set's lineage
//   node tools/harness/test-audit.ts --list | --self-check [--mutants]
//   common: [--json] [--budget-min N] [--cutoff HH:MM] [--base <ref, default master>] [--repo <dir, default this tree>]
// Rules are plugins: every tools/harness/audit/*.ts module that exports audit(ctx: AuditCtx): Finding[] (audit/types.ts), loaded
// in name order; optional `rules` export ({ id, n, moments, source }) feeds --list. Waivers are data: a queue key
// "auditWaive": { "<rule id or number>": "<reason>" } drops that rule's findings for the queue ("chain:<rule>" for a chain-level
// finding such as rule 34). No flag skips the audit. --cutoff HH:MM (or TS3_AUDIT_CUTOFF): a night chain, budget = minutes to the cutoff.
// mutant: ["chain waiver ignored", "pre ? qs.some(q => has(q.json?.auditWaive))", "pre ? false"]
// mutant: ["queue waiver waives the chain", "f.queue === 'chain' ? 'chain:' : ''", "''"]
// mutant: ["waiver needs no reason", "typeof w[pre + f.rule] === 'string'", "w[pre + f.rule] !== undefined"]
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { basename, dirname, join, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import { parseArgs } from 'node:util';
import type { AuditCtx, AuditQueue, Finding, Moment } from './audit/types.ts';

const HERE = import.meta.dirname, AUDIT = join(HERE, 'audit');
// run logs and results live in the main checkout's probe-out / docs; a worktree also counts its own
export const runRoots = (repo: string): string[] => { let main = repo; try { main = dirname(execFileSync('git', ['rev-parse', '--path-format=absolute', '--git-common-dir'], { cwd: repo, encoding: 'utf8', windowsHide: true, stdio: ['ignore', 'pipe', 'ignore'] }).trim()); } catch { /* not a git tree */ } return [...new Set([resolve(repo), resolve(main)])]; };
type Plugin = { file: string; audit: (c: AuditCtx) => Finding[]; rules?: { id: string; n: number; moments: string; source: string }[] };

export async function plugins(dir = AUDIT): Promise<Plugin[]> {
  const out: Plugin[] = [];
  for (const f of readdirSync(dir).filter(f => /^[^.].*\.ts$/.test(f)).sort()) {
    const m = await import(pathToFileURL(join(dir, f)).href);
    if (typeof m.audit === 'function') out.push({ file: f, audit: m.audit, rules: m.rules });
  }
  return out;
}
export const queueOf = (p: string): AuditQueue => {
  const path = resolve(p), name = basename(path).replace(/\.(json|sh|ps1|cmd)$/i, '');
  if (!/\.json$/i.test(path)) return { name, path, json: null };
  return { name, path, json: JSON.parse(readFileSync(path, 'utf8')) };
};
// waiver by rule id or by its number in docs/1011 §2
// a chain-level finding (queue "chain") is waived by "auditWaive": { "chain:<rule id or number>": "<reason>" } in any queue of the chain
export function waived(f: Finding, qs: AuditQueue[], ps: Plugin[]): boolean {
  const n = ps.flatMap(p => p.rules ?? []).find(r => r.id === f.rule)?.n, pre = f.queue === 'chain' ? 'chain:' : '';
  const has = (w: any) => !!w && typeof w === 'object' && (typeof w[pre + f.rule] === 'string' || (n !== undefined && typeof w[pre + n] === 'string'));
  return pre ? qs.some(q => has(q.json?.auditWaive)) : has(qs.find(q => q.name === f.queue)?.json?.auditWaive);
}
export const line = (f: Finding) => `${f.kind === 'violation' ? 'V' : 'P'} ${f.rule} ${f.queue ?? '-'}: ${f.msg}`;
export const exitOf = (fs: Finding[], m: Moment) => fs.some(f => f.kind === 'violation') && m !== 'register' ? 2 : 0;

export async function run(ctx: AuditCtx, ps?: Plugin[]): Promise<Finding[]> {
  ps ??= await plugins();
  if (!ctx.started) { const { started } = await import('./repin.ts'), roots = runRoots(ctx.repo); ctx = { ...ctx, started: (n: string) => !!started(n, roots) }; }
  const out: Finding[] = [];
  for (const p of ps) {
    try { out.push(...p.audit(ctx)); }
    catch (e) { out.push({ rule: 'plugin', kind: 'proposal', queue: p.file, msg: `audit module failed, its rules did not run: ${String(e).slice(0, 200)}` }); }
  }
  const rel = (m: string) => m.split(ctx.repo + (ctx.repo.includes('\\') ? '\\' : '/')).join(''); // repo-relative paths in commands
  return out.filter(f => !waived(f, ctx.queues, ps)).map(f => ({ ...f, msg: rel(f.msg) }));
}

// not-started queues of this tree that pin a build of <set> or of its lineage (register moment)
async function registerQueues(repo: string, set: string): Promise<AuditQueue[]> {
  const { started } = await import('./repin.ts'), { pinsOf, jobsOf, setTag } = await import('./audit/env.ts'), roots = runRoots(repo);
  const builds = JSON.parse(readFileSync(join(repo, 'docs/data/builds.json'), 'utf8')).builds as any[];
  const lin = new Set(builds.filter(b => setTag(b.name) === set).map(b => b.lineage).filter(Boolean));
  const tags = new Set([set, ...builds.filter(b => lin.has(b.lineage)).map(b => setTag(b.name))]);
  const dir = join(repo, 'tools/harness/queues'), out: AuditQueue[] = [];
  for (const f of readdirSync(dir).filter(f => f.endsWith('.json'))) {
    let q: AuditQueue; try { q = queueOf(join(dir, f)); } catch { continue; }
    if (jobsOf(q.json).some((j: any) => pinsOf(j).some(p => tags.has(setTag(p)))) && !started(q.name, roots)) out.push(q);
  }
  return out;
}

async function selfCheck(mutants: boolean) {
  const pins = await import('./audit/pins.ts'), lint = await import('./audit/queue-lint.ts'), prop = await import('./audit/proposals.ts');
  const env = (await import('./audit/env.ts'));
  const B = (name: string, x: object = {}) => ({ name, ...x });
  const E = (x: object = {}): any => ({
    builds: [B('ts3native.asi.s1', { version: '0.36.1-s1', commit: 'aaaaaaa1', lineage: 'int', created: '2026-12-01' }), B('ts3native.asi.s2', { version: '0.36.2-s2', commit: 'bbbbbbb2', lineage: 'int', created: '2026-12-02' }),
      B('ts3native.asi.lane', { version: '0.36.3-l', commit: 'ccccccc3' }), B('ts3fixes.package.s2', { commit: 'bbbbbbb2' })],
    base: [B('ts3native.asi.s1'), B('ts3native.asi.s2'), B('ts3fixes.package.s2')],
    ledger: [{ at: '', branch: 'bugfix/x', commit: 'fffffff9', kind: 'game', scope: 'clouded', note: '' }, { at: '', branch: 'unmerged', commit: 'ddddddd7', kind: 'game', scope: 'all' }, { at: '', branch: 'bugfix/h', commit: 'eeeeeee8', kind: 'harness', scope: 'all' }],
    // fffffff9 is in s2 only; eeeeeee8 is in the harness head; 1234567 is unknown to git
    ancestor: (c: string, of: string) => c === 'fffffff9' ? ['bbbbbbb2', 'master'].includes(of) : c === 'eeeeeee8' ? ['head', 'master'].includes(of) : c === 'ddddddd7' ? false : undefined,
    head: 'head', repros: new Map(), now: new Date('2026-12-16T00:00:00Z'), coverage: () => null, ...x });
  const cases = { '^ts3native 0.36.2-s2 ': { match: ['ts3native 0.36.2-s2 2026'], noMatch: ['ts3native 0.36.1-s1 2026'] } };
  const J = (id: string, x: object = {}) => ({ id, asi: 'game-copy/ts3native.asi.s2', fixesPackage: 'game-copy/ts3fixes.package.s2', save: 'BP', timeoutMin: 20, run: { repro: id }, logRequire: { '^ts3native 0.36.2-s2 ': 1 }, ...x });
  const Q = (name: string, json: any, path = `${name}.json`) => ({ name, path, json });
  const good = Q('clouded-good', { rewind: 'auto', rewindGroupBySave: true, independentJobs: true, regexCases: cases, jobs: [J('a'), J('smoke-b', { stopQueueOnFail: true })] });
  const ctx = (m: Moment, ...qs: any[]): AuditCtx => ({ moment: m, queues: qs, repo: '.', base: 'master' });
  const all = (c: AuditCtx, e = E()) => [...pins.check(c, e), ...lint.check(c, e, () => ''), ...prop.check(c, e)];
  const ids = (fs: Finding[]) => fs.map(f => `${f.kind[0]}:${f.rule}`).sort();

  const fixtures: [string, () => void][] = [
    ['clean queue: no finding', () => assert.deepEqual(all(ctx('write', good)), [])],
    ['6 unregistered pin', () => assert.deepEqual(ids(pins.check(ctx('write', Q('q', { rewind: 'auto', jobs: [J('a', { asi: 'game-copy/ts3native.asi.nope' })] })), E())), ['v:unregistered-pin'])],
    ['16 lane pin without gateBranch, quiet with it', () => {
      const lane = { rewind: 'auto', jobs: [J('a', { asi: 'game-copy/ts3native.asi.lane', fixesPackage: undefined, logRequire: {} })] };
      assert.deepEqual(ids(pins.check(ctx('write', Q('q', lane)), E())), ['v:lane-gate']);
      assert.deepEqual(pins.check(ctx('write', Q('q', { ...lane, gateBranch: 'feature/x' })), E()), []); }],
    ['7 superseded set of a lineage; pinReason exempt', () => {
      const old = { rewind: 'auto', jobs: [J('a', { asi: 'game-copy/ts3native.asi.s1', logRequire: { '^ts3native 0.36.1-s1 ': 1 } })] };
      assert.ok(ids(pins.check(ctx('write', Q('q', old)), E())).includes('v:superseded'));
      assert.ok(!ids(pins.check(ctx('write', Q('q', { ...old, jobs: [{ ...old.jobs[0], pinReason: 'baseline' }] })), E())).includes('v:superseded')); }],
    ['7 a tuning variant is not superseded by its own set, but by a newer set or a rebuild', () => {
      const P = 'ts3fixes.package.', S = { lineage: 'int', srcDigest: 'd2' }, on = B(`${P}s2-on`, { ...S, created: '2026-12-02T05:40:51' }), plain = B(`${P}s2`, { ...S, created: '2026-12-02T05:41:03' });
      const hit = (pin: string, ...builds: any[]) => pins.check(ctx('write', Q('q', { rewind: 'auto', jobs: [{ id: 'a', fixesPackage: `game-copy/${P}${pin}` }] })), E({ builds, base: null })).filter(f => f.rule === 'superseded').map(f => f.msg);
      assert.deepEqual(hit('s2-on', on, plain), []);
      assert.deepEqual(hit('s2', { ...on, created: '2026-12-02T06:00:00' }, plain), []);
      assert.match(hit('s2-on', on, plain, B(`${P}s4`, { ...S, srcDigest: 'd3', created: '2026-12-03' }))[0], /has s4 /);
      assert.equal(hit('s2', plain, B(`${P}s2-fix`, { ...S, srcDigest: 'd4', created: '2026-12-03' })).length, 1, 'a fix build named after the set has another source');
      assert.equal(hit('s2b', { ...on, name: `${P}s2b` }, B(`${P}s2c`, { ...S, created: '2026-12-03' })).length, 1, 'same source, another set'); }],
    ['3 stale version read-back (escaped dots too)', () => {
      const f = pins.check(ctx('write', Q('q', { rewind: 'auto', jobs: [J('a', { logRequire: { '^ts3native 0\\.36\\.1-s1 ': 1 } })] })), E());
      assert.deepEqual(ids(f), ['v:stale-version']); assert.match(f[0].msg, /names 0\.36\.1-s1, the pinned ts3native\.asi\.s2 is 0\.36\.2-s2/); }],
    ['8 fix missing: game fix in scope not in the pinned build; harness fix not in head', () => {
      const q = Q('clouded-x', { rewind: 'auto', jobs: [J('a', { asi: 'game-copy/ts3native.asi.s1', fixesPackage: undefined, logRequire: {} })] });
      assert.deepEqual(ids(pins.check(ctx('write', q), E())).filter(x => x === 'v:fix-missing'), ['v:fix-missing']);
      assert.deepEqual(ids(pins.check(ctx('write', { ...q, name: 'other-x' }), E())).filter(x => x === 'v:fix-missing'), [], 'scope clouded only');
      assert.equal(pins.check(ctx('write', q), E({ head: 'old' })).filter(f => f.rule === 'fix-missing').length, 2, 'harness fix missing from an old tree');
      assert.deepEqual(pins.check(ctx('write', q), E({ ancestor: () => undefined })).filter(f => f.rule === 'fix-missing'), [], 'unknown commit: no finding');
      { const setup = { at: '', branch: 'bugfix/s', commit: 'aaaaaaa5', kind: 'setup', scope: 'all' }; // a setup fix is in no build: never owed to a pin
        assert.deepEqual(pins.check(ctx('write', q), E({ ledger: [setup], ancestor: (c: string, of: string) => c === 'aaaaaaa5' ? of === 'master' : undefined })).filter(f => f.rule === 'fix-missing'), [], 'setup ledger rows are exempt'); }
      const two = { ...q, json: { ...q.json, jobs: [{ ...q.json.jobs[0], fixesPackage: 'game-copy/ts3fixes.package.s2' }] } };
      assert.deepEqual(pins.check(ctx('write', two), E()).filter(f => f.rule === 'fix-missing'), [], 'in one of the pinned builds (fixes package) is enough');
      const pinned = { ...q, json: { ...q.json, jobs: [{ ...q.json.jobs[0], pinReason: 'baseline' }] } };
      assert.deepEqual(pins.check(ctx('write', pinned), E()).filter(f => f.rule === 'fix-missing'), [], 'pinReason: a deliberate old build'); }],
    ['promotion: a violation before PROMOTE_AT prints as a proposal; unregistered-pin never waits', () => {
      const early = E({ now: new Date('2026-12-12T00:00:00Z') });
      assert.deepEqual(ids(pins.check(ctx('write', Q('q', { rewind: 'auto', jobs: [J('a', { logRequire: { '^ts3native 0.36.1-s1 ': 1 } })] })), early)), ['p:stale-version']);
      assert.deepEqual(ids(pins.check(ctx('write', Q('q', { rewind: 'auto', jobs: [J('a', { asi: 'ts3native.asi.nope' })] })), early)), ['v:unregistered-pin']); }],
    ['9 rewind: missing, array queue, false without reason; false with reason ok', () => {
      for (const json of [{ regexCases: cases, jobs: [J('a')] }, [J('a', { regexCases: cases })], { rewind: false, regexCases: cases, jobs: [J('a')] }]) assert.deepEqual(ids(lint.check(ctx('write', Q('q', json)), E())), ['v:rewind']);
      assert.deepEqual(lint.check(ctx('write', Q('q', { rewind: false, rewindReason: 'quit-save', regexCases: cases, jobs: [J('a')] })), E()), []); }],
    ['12 clouded queue without rewindGroupBySave; one job or a fold is fine', () => {
      const q = (x: object) => Q('clouded-q', { rewind: 'auto', regexCases: cases, ...x });
      assert.deepEqual(ids(lint.check(ctx('write', q({ jobs: [J('a'), J('b')] })), E())), ['v:clouded-group']);
      assert.deepEqual(lint.check(ctx('write', q({ jobs: [J('a')] })), E()), []);
      assert.deepEqual(lint.check(ctx('write', q({ jobs: [J('a', { foldGroup: 'g' }), J('b', { foldGroup: 'g' })] })), E()), []); }],
    ['13 smoke without stopQueueOnFail in an independentJobs queue', () =>
      assert.deepEqual(ids(lint.check(ctx('write', Q('q', { rewind: 'auto', independentJobs: true, regexCases: cases, jobs: [J('a-smoke')] })), E())), ['v:smoke-stop'])],
    ['34 budget: not in queue-lint (history.ts is the one estimator)', () => {
      const big = Q('q', { rewind: 'auto', regexCases: cases, jobs: [J('a', { timeoutMin: 200 }), J('b', { timeoutMin: 100 })] });
      assert.deepEqual(lint.check(ctx('start', big), E()), []); }],
    ['64 wait hygiene of a chain script', () => {
      const c = (t: string) => lint.check(ctx('start', { name: 's', path: 's.sh', json: null }), E(), () => t);
      assert.deepEqual(ids(c('node chain.ts start x\nsleep 299\n')), ['v:wait-hygiene']);
      assert.deepEqual(c('node tools/harness/chain.ts start x a.json\n'), []);
      for (const [what, rc] of Object.entries(lint.regexCases)) { const re = what === 'smoke id' ? lint.SMOKE_ID : lint.WAIT_BAD.find(w => w[1] === what)![0]; for (const m of rc.match) assert.ok(re.test(m), `${what} ${m}`); for (const m of rc.noMatch) assert.ok(!re.test(m), `${what} !${m}`); } }],
    ['36 suite: two chain queues on one build set; never at write', () => {
      const a = Q('qa', { rewind: 'auto', jobs: [J('a')] }), b = Q('qb', { rewind: 'auto', jobs: [J('b')] });
      assert.deepEqual(ids(prop.check(ctx('start', a, b), E())), ['p:suite']);
      assert.deepEqual(prop.check(ctx('write', a, b), E()), []); }],
    ['30 sweep: one skip line without world-coverage.ts, its lines with it', () => {
      const s = Q('sw', { rewind: 'auto', jobs: [J('a', { sweepRewind: true }), J('b', { sweepRewind: true })] });
      assert.match(prop.check(ctx('write', s), E()).find(f => f.rule === 'sweep')!.msg, /not on this tree/);
      assert.deepEqual(prop.check(ctx('write', s), E({ coverage: () => [] })).filter(f => f.rule === 'sweep'), []);
      assert.equal(prop.check(ctx('write', s), E({ coverage: () => ['UNCOVERED x'] })).filter(f => f.rule === 'sweep').length, 1); }],
    ['10 order + 28 fold: born-clouded jobs of one world split by another world', () => {
      const load = (w: string) => ({ cmd: 'load_world', args: { file: `${w}.world` } }), play = { cmd: 'picker_play' };
      const born = (w: string, own: string) => [load(w), play, { cmd: 'main_menu' }, load(w), { ...play }, { cmd: 'reflect_call', args: { path: 'C', args: [own] } }];
      const repros = new Map(['a', 'b', 'c'].map(id => [id, { id, steps: born(id === 'b' ? 'IP' : 'SV', id) }]));
      const jobs = ['a', 'b', 'c'].map(id => ({ id, asi: 'x', save: 'menu', run: { repro: id }, timeoutMin: 20 }));
      const f = prop.check(ctx('write', Q('w', { rewind: 'auto', jobs })), E({ repros }));
      assert.ok(f.some(x => x.rule === 'order' && /a, c, b/.test(x.msg)), JSON.stringify(f));
      assert.ok(f.some(x => x.rule === 'fold' && /a\+c/.test(x.msg)), JSON.stringify(f)); }],
    ['29 merge: equal profile jobs fold into one with several repros', () => {
      const pj = (id: string) => ({ id, asi: 'x', save: 'BP', run: { profile: { repro: id, minutes: 5 } } });
      const f = prop.check(ctx('write', Q('m', { rewind: 'auto', jobs: [pj('a'), pj('b'), pj('c')] })), E());
      assert.ok(f.some(x => x.rule === 'merge' && /3 jobs -> 1/.test(x.msg)), JSON.stringify(f));
      const pj1 = (id: string) => ({ id, asi: 'x', save: 'BP', run: { profile: { repro: id, minutes: 1 } } }); // 2 x (1+3 load) = 8 min, merged 5: saves 3 < MIN_SAVE
      const small = prop.check(ctx('write', Q('m', { rewind: 'auto', jobs: [pj1('a'), pj1('b')] })), E());
      assert.ok(!small.some(x => x.rule === 'merge'), 'a merge saving under MIN_SAVE minutes is noise: ' + JSON.stringify(small)); }],
    ['core: waiver by id and by number, line format, exit codes', () => {
      const ps = [{ file: 'x.ts', audit: () => [], rules: [{ id: 'rewind', n: 9, moments: '', source: '' }] }];
      const f: Finding = { rule: 'rewind', kind: 'violation', queue: 'q', msg: 'm' };
      assert.ok(waived(f, [Q('q', { auditWaive: { 9: 'old queue' } })], ps)); assert.ok(waived(f, [Q('q', { auditWaive: { rewind: 'x' } })], ps));
      assert.ok(!waived(f, [Q('q', {})], ps)); assert.ok(!waived(f, [Q('q', { auditWaive: { 9: 1 } })], ps), 'a waiver needs a reason string'); assert.ok(!waived(f, [Q('q', { auditWaive: { rewind: true } })], ps), 'by id too');
      const fc: Finding = { rule: '34', kind: 'violation', queue: 'chain', msg: 'm' }, p34 = [{ file: 'h.ts', audit: () => [], rules: [{ id: '34', n: 34, moments: '', source: '' }] }];
      assert.ok(waived(fc, [Q('a', {}), Q('b', { auditWaive: { 'chain:34': 'long night' } })], p34), 'chain-level waiver in any queue of the chain');
      assert.ok(!waived(fc, [Q('a', { auditWaive: { 34: 'queue only' } })], p34), 'a queue waiver does not waive the chain');
      assert.ok(!waived({ ...fc, queue: 'a' }, [Q('a', { auditWaive: { 'chain:34': 'x' } })], p34), 'a chain waiver does not waive a queue finding');
      assert.equal(line(f), 'V rewind q: m'); assert.equal(exitOf([f], 'write'), 2); assert.equal(exitOf([f], 'register'), 0); assert.equal(exitOf([{ ...f, kind: 'proposal' }], 'start'), 0); }],
    ['env: pin names and set tags', () => {
      assert.equal(env.pinName('game-copy/ts3fixes.package.clouded-cost-1208z'), 'ts3fixes.package.clouded-cost-1208z'); assert.equal(env.pinName('native/ts3native.ini'), undefined);
      assert.deepEqual([...env.PIN_KEYS], ['asi', 'iniBase', 'fixesPackage', 'fixesBuild', 'agentPackage']); assert.deepEqual(env.pinsOf({ fixesBuild: 'ts3fixes.package.s2', agentPackage: 'ts3agent.package.s2' }), ['ts3fixes.package.s2', 'ts3agent.package.s2']);
      assert.equal(env.jobsOf({ agentPackage: 'ts3agent.package.s2', jobs: [{ id: 'a' }, { id: 'b', agentPackage: 'ts3agent.package.s1' }] }).map((j: any) => j.agentPackage).join(','), 'ts3agent.package.s2,ts3agent.package.s1', 'queue-level agentPackage fills a job without one only');
      assert.equal(env.setTag('ts3fixes.package.s2-arrive'), 's2-arrive'); assert.equal(env.setTag('ts3agent.lane-1212'), 'lane-1212'); }],
  ];
  for (const [n, f] of fixtures) { try { f(); } catch (e) { console.error(`FAIL ${n}: ${String(e).slice(0, 400)}`); process.exit(1); } }
  // a plugin that throws reports itself instead of stopping the audit
  const bad = await run(ctx('write'), [{ file: 'bad.ts', audit: () => { throw new Error('boom'); } }]);
  assert.equal(bad[0].rule, 'plugin');
  console.log(`test-audit self-check ok (${fixtures.length} fixtures)`);
  if (mutants) await runMutants();
}

// real mutants: edit a copy of a rule module, rerun this self-check on it, the copy must fail (docs/1011 §3.1)
export const MUTANTS: [string, string, string][] = [
  ['pins.ts', "if (!b) {", 'if (false) {'],
  ['pins.ts', '!inBase.has(p) && !gate', '!inBase.has(p)'],
  ['pins.ts', "(x.created ?? '') > (b.created ?? '')", "(x.created ?? '') >= (b.created ?? '')"],
  ['pins.ts', 'v !== asi.version', 'false'],
  ['pins.ts', "has.every(h => h === false)", "has.some(h => h === false)"],
  ['pins.ts', "s === 'all' || q.name.includes(s)", "true"],
  ['pins.ts', "if (j.pinReason) continue;", ''],
  ['env.ts', 'e.now < PROMOTE_AT', 'false'],
  ['pins.ts', "e.ancestor(fix.commit, ctx.base) !== true ||", ''],
  ['queue-lint.ts', "typeof j0.rewindReason !== 'string'", 'true'],
  ['queue-lint.ts', 'jobs.length > 1 &&', ''],
  ['queue-lint.ts', 'j.stopQueueOnFail !== true', 'false'],
  ['queue-lint.ts', '-smoke$)/i', '-smoke)/i'],
  ['queue-lint.ts', '(?:[6-9]\\d|\\d{3,})', '\\d+'],
  ['proposals.ts', 'if (saved > 0)', 'if (saved > 99)'],
  ['proposals.ts', 'saves >= MIN_SAVE) P(\'fold\'', 'saves >= 1e9) P(\'fold\''],
  ['proposals.ts', "if (ctx.moment === 'start') { // 36", 'if (true) { // 36'],
  ['proposals.ts', 'lines === null ||', 'false &&'],
];
async function runMutants() {
  let killed = 0; const survived: string[] = [];
  for (const [file, from, to] of MUTANTS) {
    const src = join(AUDIT, file), text = readFileSync(src, 'utf8');
    assert.ok(text.includes(from), `mutant site gone: ${file} ${from}`);
    // first occurrence outside `// mutant:` marker lines (run-mutants.ts markers quote the same code text)
    const masked = text.replace(/^[ \t]*\/\/[ \t]*mutant:.*$/gm, l => ' '.repeat(l.length)), at = masked.indexOf(from);
    assert.ok(at >= 0, `mutant site only in a marker line: ${file} ${from}`);
    writeFileSync(src, text.slice(0, at) + to + text.slice(at + from.length));
    try {
      const { spawnSync } = await import('node:child_process');
      const r = spawnSync(process.execPath, [import.meta.filename, '--self-check'], { encoding: 'utf8', windowsHide: true, timeout: 120000 });
      if (r.status !== 0) killed++; else survived.push(`${file}: ${from}`);
    } finally { writeFileSync(src, text); }
  }
  console.log(`test-audit mutants: ${killed} of ${MUTANTS.length} killed${survived.length ? `; survived: ${survived.join(' | ')}` : ''}`);
  if (survived.length) process.exit(1);
}

if (import.meta.main) {
  const { values, positionals } = parseArgs({ allowPositionals: true, options: { at: { type: 'string' }, json: { type: 'boolean' }, 'budget-min': { type: 'string' }, cutoff: { type: 'string' }, base: { type: 'string', default: 'master' },
    repo: { type: 'string' }, list: { type: 'boolean' }, 'self-check': { type: 'boolean' }, mutants: { type: 'boolean' } } });
  if (values['self-check']) await selfCheck(!!values.mutants);
  else if (values.list) { for (const p of await plugins()) for (const r of p.rules ?? []) console.log(`${String(r.n).padStart(3)} ${r.id.padEnd(18)} ${r.moments.padEnd(22)} ${p.file.padEnd(16)} ${r.source}`); }
  else {
    const m = values.at as Moment, repo = resolve(values.repo ?? join(HERE, '..', '..'));
    if (!['write', 'start', 'register', 'gate'].includes(m) || !positionals.length) { console.error('usage: test-audit.ts --at write|start <queue.json|script> ... | --at register <build set> | --list | --self-check [--mutants]'); process.exit(2); }
    if (values['budget-min']) process.env.TS3_AUDIT_BUDGET_MIN = values['budget-min'];
    if (values.cutoff) process.env.TS3_AUDIT_CUTOFF = values.cutoff;
    let queues: AuditQueue[];
    try { queues = m === 'register' ? await registerQueues(repo, positionals[0]) : positionals.map(queueOf); }
    catch (e) { console.log(`V parse -: ${String(e).slice(0, 300)}`); process.exit(2); }
    const fs = await run({ moment: m, queues, repo, base: values.base! });
    if (values.json) console.log(JSON.stringify(fs, null, 1));
    else for (const f of fs) console.log(line(f));
    process.exit(exitOf(fs, m));
  }
}
