// Release test-evidence gate (docs/RELEASE.md "Test evidence"; handoff docs/handoff/release-evidence-1220.md).
// For every fix that changed between two releases: who made it, which PR, how it was tested, tested build, stale flag.
//   node tools/release/evidence.ts --list <prev tag> <release commit>      changed switches (default diff only)
//   node tools/release/evidence.ts --check <tag> [prev] [rel] [--full]      exit 1 + short list of what is missing
//   node tools/release/evidence.ts --write-notes <tag> [prev] [rel]         Tested section (markdown, stdout)
//   node tools/release/evidence.ts --collect <tag> <queue[=build sha]>...   our verdicts from `verdict.ts --json` into <tag>-ours.json
//   node tools/release/evidence.ts --self-test
// Data in docs/data/release-evidence/ (override: EVIDENCE_DIR): <tag>-contributor.json (reviewed; <tag>-contributor-raw.json is never
// read as evidence), <tag>-ours.json (rows from verdict.ts, written by --collect), <tag>-open-proofs.json, manual-items.json (changes
// --list cannot see, ignored commits), acceptances.json (explicit human acceptance of an untested fix; agents never add entries), ranges.json
// ({<tag>: {prev, rel}}; prev/rel args override). Statuses best to worst: ours (a PASS row of ours, full situation), contrib-in-game,
// decision-step (only the fix's decision step was forced), offline, none. Only ours and contrib-in-game pass on their own; the rest need an
// acceptance. A stale flag (evidence build older than the last commit that mentions the fix) blocks; "unknown" build is shown, not blocking.
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { existsSync, readFileSync, writeFileSync, mkdirSync, mkdtempSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..');
const git = (args: string[]) => execFileSync('git', args, { cwd: ROOT, encoding: 'utf8', maxBuffer: 1 << 29, timeout: 120000, windowsHide: true });
const show = (ref: string, file: string) => git(['show', `${ref}:${file}`]);
export const tunables = (src: string) => Object.fromEntries([...src.matchAll(/<(k\w+) value="([^"]*)"/g)].map(m => [m[1], m[2]]));
export function iniKeys(src: string): Record<string, string> {
  const out: Record<string, string> = {};
  let section = '';
  for (const l of src.split(/\r?\n/)) {
    const s = /^\[(.+)\]/.exec(l), k = /^(\w+)\s*=\s*([^;]*)/.exec(l);
    if (s) section = s[1]; else if (k) out[`[${section}] ${k[1]}`] = k[2].trim();
  }
  return out;
}
// new switches that ship off change nothing for a player, so they are left out
export const changed = (a: Record<string, string>, b: Record<string, string>) => [...new Set([...Object.keys(a), ...Object.keys(b)])]
  .filter(k => a[k] !== b[k] && !(a[k] === undefined && /^(False|0)$/.test(b[k]))).map(k => ({ id: k, from: a[k] ?? null, to: b[k] ?? null }));
const listChanged = (prev: string, rel: string) => ([['tools/setup/build-fixes.ts', tunables], ['native/ts3native/ts3native.ini', iniKeys]] as const)
  .flatMap(([f, p]) => changed(p(show(prev, f)), p(show(rel, f))));

// ---- model ----
export type Status = 'ours' | 'contrib-in-game' | 'decision-step' | 'offline' | 'none';
const RANK: Status[] = ['ours', 'contrib-in-game', 'decision-step', 'offline', 'none'];
const LABEL: Record<Status, string> = { ours: 'tested by us', 'contrib-in-game': 'contributor in game', 'decision-step': 'contributor decision-step probe only',
  offline: 'offline only', none: 'none' };
const SELF_PASSING: Status[] = ['ours', 'contrib-in-game'];
export type Contrib = { pr: number; title?: string; author: string; fixes: string[]; status: string; result?: string; build: string | null; sourceUrl?: string; quote?: string; notes?: string };
export type OurRow = { queue: string; job: string | null; kind: string; fixes: string[]; build: string | null; scope?: 'full' | 'decision-step'; source?: string };
export type Manual = { items: { id: string; title: string; pr?: number; author?: string; names: string[]; commits?: string[]; note?: string }[]; ignoreCommits?: { sha: string; reason: string }[]; ignorePatterns?: { pattern: string; reason: string }[] };
export type Proof = { id: string; title: string; state: 'open' | 'done'; verdict?: string; source?: string; build?: string | null };
export type Acceptance = { ids: string[]; by: string; date: string; reason: string };
export type Commit = { sha: string; author: string; subject: string; tokens: Set<string> };
export type Inputs = { tag: string; switches: { id: string; from: string | null; to: string | null }[]; commits: Commit[]; contributor: Contrib[]; ours: OurRow[]; manual: Manual;
  proofs: Proof[]; acceptances: Acceptance[]; onNames?: Set<string>; offNames?: Set<string>; isAncestor: (a: string, b: string) => boolean | null };
export type Row = { id: string; author: string; pr: string; manual: boolean; status: Status; build: string | null; stale: 'yes' | 'unknown' | 'no'; accepted: boolean; why: string[] };

export const norm = (s: string) => s.replace(/^\[.*\]\s*/, '').replace(/^k(?=[A-Z])/, '').toLowerCase().replace(/[^a-z0-9]/g, '');
const keyName = (id: string) => id.replace(/^\[.*\]\s*/, '');
const isSha = (b: string | null): b is string => !!b && /^[0-9a-f]{7,40}$/.test(b);
const CONTRIB_STATUS: Record<string, Status> = { 'in-game': 'contrib-in-game', 'decision-step': 'decision-step', offline: 'offline' };

export function evaluate(i: Inputs) {
  const items = [
    ...i.switches.map(s => ({ id: s.id, names: [s.id], manual: false as boolean, pr: undefined as number | undefined, author: undefined as string | undefined })),
    ...i.manual.items.map(m => ({ id: m.id, names: m.names, manual: true as boolean, pr: m.pr, author: m.author })),
  ];
  const problems: string[] = [];
  const rows: Row[] = items.map(it => {
    const keys = new Set([it.id, ...it.names].map(norm));
    const touched = i.commits.filter(c => it.names.some(n => c.tokens.has(keyName(n))));
    const intro = touched.at(-1), last = touched[0];
    const cands: { st: Status; build: string | null; who: string; why: string }[] = [];
    for (const o of i.ours) if (o.fixes.some(f => keys.has(norm(f)))) {
      if (o.kind === 'PASS') cands.push({ st: o.scope === 'decision-step' ? 'decision-step' : 'ours', build: o.build, who: 'us', why: `${o.queue}${o.job ? '/' + o.job : ''} PASS` });
      else cands.push({ st: 'none', build: null, who: 'us', why: `${o.queue}${o.job ? '/' + o.job : ''} ${o.kind} (not a pass)` });
    }
    let contribPr: number | undefined, contribAuthor: string | undefined;
    for (const c of i.contributor) if (c.fixes.some(f => keys.has(norm(f))) || (it.manual && it.pr !== undefined && c.pr === it.pr)) {
      contribPr = c.pr; contribAuthor = c.author;
      cands.push({ st: CONTRIB_STATUS[c.status] ?? 'none', build: c.build, who: c.author, why: `PR #${c.pr} ${c.status}${c.status === 'unclear' ? ' (unclear)' : ''}` });
    }
    cands.sort((a, b) => RANK.indexOf(a.st) - RANK.indexOf(b.st));
    const best = cands[0] ?? { st: 'none' as Status, build: null, who: '', why: 'no evidence row' };
    const stale: Row['stale'] = best.st === 'none' ? 'unknown' : !isSha(best.build) || !last ? 'unknown'
      : (i.isAncestor(last.sha, best.build) === null ? 'unknown' : i.isAncestor(last.sha, best.build) ? 'no' : 'yes');
    const pr = it.pr ?? (/#(\d+)/.exec(intro?.subject ?? '')?.[1] ?? contribPr);
    const accepted = i.acceptances.some(a => a.ids.some(x => keys.has(norm(x))));
    const ok = (SELF_PASSING.includes(best.st) && stale !== 'yes') || accepted;
    const why = [best.why, ...cands.slice(1, 3).map(c => c.why)];
    if (!ok && stale === 'yes') why.push('evidence build older than the last change');
    return { id: it.id, author: it.author ?? contribAuthor ?? intro?.author ?? '?', pr: pr ? `#${pr}` : '?', manual: it.manual, status: best.st, build: best.build, stale, accepted, why,
      ok } as Row & { ok: boolean };
  });
  const bad = (rows as (Row & { ok: boolean })[]).filter(r => !r.ok);
  if (bad.length) problems.push(`${bad.length} fixes without an accepted status: ${RANK.map(s => `${bad.filter(r => r.status === s).length} ${LABEL[s]}`).filter(x => !x.startsWith('0')).join(', ')}`);
  const openProofs = i.proofs.filter(p => p.state !== 'done' || !p.verdict);
  for (const p of openProofs) problems.push(`open proof: ${p.id} (${p.title})`);
  const known = new Set(items.flatMap(it => it.names.map(keyName)));
  const ignored = new Set((i.manual.ignoreCommits ?? []).map(c => c.sha));
  const mcommits = i.manual.items.flatMap(m => m.commits ?? []);
  // a commit that names only switches shipping off changes nothing for a player; one that names no switch, or an unchanged default-on one, is reported
  const offN = [...(i.offNames ?? [])].map(norm).filter(n => n.length >= 6), onN = [...(i.onNames ?? [])].map(norm).filter(n => n.length >= 6);
  const words = (c: Commit) => [...[...c.tokens].filter(t => t.length >= 6), ...(c.subject.match(/\w{6,}/g) ?? [])].map(w => w.toLowerCase());
  const shipsOffOnly = (c: Commit) => { const w = words(c); return w.some(x => offN.some(n => x.includes(n))) && !w.some(x => onN.some(n => x.includes(n))); };
  // a class name that contains a listed switch name (FireClipCore for kFireClip) also counts as naming it
  const nn = [...known].map(norm).filter(n => n.length >= 6), memo = new Map<string, boolean>();
  const nameHit = (w: string) => { const l = w.toLowerCase(); let v = memo.get(l); if (v === undefined) memo.set(l, v = l.length >= 6 && nn.some(n => l.includes(n))); return v; };
  const mentions = (c: Commit) => [...c.tokens].some(t => known.has(t) || nameHit(t)) || (c.subject.match(/\w+/g) ?? []).some(nameHit);
  const pats = (i.manual.ignorePatterns ?? []).map(p => new RegExp(p.pattern, 'i'));
  const unmapped = i.commits.filter(c => !mentions(c) && !pats.some(p => p.test(c.subject)) && !shipsOffOnly(c) && ![...ignored, ...mcommits].some(s => c.sha.startsWith(s) || s.startsWith(c.sha))
    && !i.manual.items.some(m => m.pr !== undefined && new RegExp(`#${m.pr}\\b`).test(c.subject)));
  if (unmapped.length) problems.push(`${unmapped.length} commits touch fix source and map to no listed item (add to manual-items.json: items, ignoreCommits or ignorePatterns, each with a reason)`);
  return { rows: rows as (Row & { ok: boolean })[], bad, openProofs, unmapped, problems };
}

// ---- data files ----
const DIR = () => process.env.EVIDENCE_DIR ?? join(ROOT, 'docs/data/release-evidence');
function load<T>(name: string, optional?: T): T {
  const f = join(DIR(), name);
  if (!existsSync(f)) { if (optional !== undefined) return optional; throw new Error(`missing evidence file: ${f}`); }
  return JSON.parse(readFileSync(f, 'utf8'));
}
export function loadContributor(tag: string, file?: string): Contrib[] {
  if (/-raw\.json$/.test(file ?? '')) throw new Error('the unreviewed -raw contributor file is not evidence');
  const rows = load<Contrib[]>(file ?? `${tag}-contributor.json`);
  if (!Array.isArray(rows)) throw new Error(`${tag}-contributor.json is not an array`);
  return rows;
}
const forTag = <T extends { release?: string }>(rows: T[], tag: string) => rows.filter(r => !r.release || r.release === tag);

function history(prev: string, rel: string): Commit[] {
  const out = git(['log', '--no-merges', '-p', '-U0', '--format=@@@%H|%an|%s', `${prev}..${rel}`, '--', 'tools/setup/build-fixes.ts', 'native/ts3native/ts3native.ini',
    'mods/ts3fixes/src', 'native/ts3native', ':(exclude)native/ts3native/out*']);
  return out.split('@@@').slice(1).map(b => {
    const nl = b.indexOf('\n'), [sha, author, ...s] = b.slice(0, nl).split('|');
    const tokens = new Set(b.slice(nl).split('\n').filter(l => /^[+-][^+-]/.test(l)).join('\n').match(/\w+/g) ?? []);
    return { sha, author, subject: s.join('|'), tokens };
  });
}
const ancestor = (a: string, b: string): boolean | null => {
  try { execFileSync('git', ['merge-base', '--is-ancestor', a, b], { cwd: ROOT, windowsHide: true, timeout: 30000, stdio: 'ignore' }); return true; }
  catch (e: any) { return e.status === 1 ? false : null; }
};

export function gather(tag: string, prevArg?: string, relArg?: string): Inputs {
  const range = load<Record<string, { prev: string; rel: string }>>('ranges.json', {})[tag];
  const prev = prevArg ?? range?.prev, rel = relArg ?? range?.rel;
  if (!prev || !rel) throw new Error(`no range for ${tag}: pass <prev> <rel> or add it to ranges.json`);
  const contributor = loadContributor(tag);
  // <tag>-ours-map.json (optional, hand-kept): verdict switch name -> exact fix ids it proves; verdict names are families, matching stays exact
  const map = load<Record<string, string[]>>(`${tag}-ours-map.json`, {});
  const ours = load<{ rows: OurRow[] }>(`${tag}-ours.json`).rows.map(o => ({ ...o, fixes: [...o.fixes, ...o.fixes.flatMap(f => map[f] ?? [])] }));
  const cur = { ...tunables(show(rel, 'tools/setup/build-fixes.ts')), ...Object.fromEntries(Object.entries(iniKeys(show(rel, 'native/ts3native/ts3native.ini'))).map(([k, v]) => [keyName(k), v])) };
  const names = (on: boolean) => new Set(Object.entries(cur).filter(([, v]) => /^(False|0)$/.test(v) !== on).map(([k]) => k));
  return { tag, switches: listChanged(prev, rel), onNames: names(true), offNames: names(false), commits: history(prev, rel), contributor, ours,
    manual: { ...load<Manual>('manual-items.json', { items: [] }), items: forTag(load<Manual>('manual-items.json', { items: [] }).items as any[], tag) as any },
    proofs: forTag(load<(Proof & { release?: string })[]>(`${tag}-open-proofs.json`, []), tag), acceptances: forTag(load<(Acceptance & { release?: string })[]>('acceptances.json', []), tag), isAncestor: ancestor };
}

// ---- outputs ----
export function report(r: ReturnType<typeof evaluate>, full: boolean) {
  const cnt = RANK.map(s => `${r.rows.filter(x => x.status === s).length} ${LABEL[s]}`).join(', ');
  const lines = [`${r.rows.length} fixes: ${cnt}; ${r.rows.filter(x => x.stale === 'yes').length} stale, ${r.rows.filter(x => x.stale === 'unknown').length} build unknown, ${r.rows.filter(x => x.accepted).length} accepted by record`];
  if (!r.problems.length) return lines.concat('evidence check PASS').join('\n');
  lines.push(...r.problems.map(p => 'MISSING: ' + p));
  const cap = full ? Infinity : 12;
  lines.push(...r.bad.slice(0, cap).map(x => `  ${x.id}  ${x.pr}  ${x.author}  ${LABEL[x.status]}${x.stale === 'yes' ? ' STALE' : ''}  (${x.why[0]})`));
  if (r.bad.length > cap) lines.push(`  ... ${r.bad.length - cap} more (--full)`);
  lines.push(...r.unmapped.slice(0, cap).map(c => `  unmapped ${c.sha.slice(0, 10)} ${c.author}: ${c.subject.slice(0, 70)}`));
  if (r.unmapped.length > cap) lines.push(`  ... ${r.unmapped.length - cap} more unmapped (--full)`);
  return lines.join('\n');
}
export function notes(r: ReturnType<typeof evaluate>, proofs: Proof[], acc: Acceptance[]) {
  const grp = (s: Status, head: string) => {
    const x = r.rows.filter(y => y.status === s);
    return x.length ? [`**${head}** (${x.length}): ${x.map(y => `${y.id} (${y.pr}, ${y.author}${y.stale === 'yes' ? ', stale' : y.stale === 'unknown' ? ', build unknown' : ''})`).join(', ')}`, ''] : [];
  };
  return ['### Tested', '',
    ...grp('ours', 'Tested by us in the full situation (queue verdict PASS)'),
    ...grp('contrib-in-game', 'Contributor, in game (their own build)'),
    ...grp('decision-step', 'Contributor, only the fix\'s decision step was forced (not the whole situation)'),
    ...grp('offline', 'Offline checks only'),
    ...grp('none', 'No test'),
    ...(acc.length ? ['**Accepted without a passing test (recorded):** ' + acc.map(a => `${a.ids.join(', ')} (${a.by}, ${a.date}: ${a.reason})`).join('; '), ''] : []),
    ...(proofs.length ? ['**Required proofs:**', ...proofs.map(p => `- ${p.id}: ${p.state === 'done' && p.verdict ? p.verdict + (p.source ? ` (${p.source})` : '') : 'OPEN'}`), ''] : []),
  ].join('\n');
}
export function collect(tag: string, specs: string[], run: (q: string) => string): OurRow[] {
  return specs.flatMap(sp => {
    const [queue, build] = sp.split('='), b = build ?? null;
    let jobs: any[] = [];
    try { jobs = JSON.parse(run(queue)).jobs ?? []; } catch { /* no output = no rows */ }
    if (!jobs.length) return [{ queue, job: null, kind: 'MISSING', fixes: [], build: b, source: 'verdict.ts --json: no rows' }];
    return jobs.map(j => ({ queue, job: j.job as string, kind: j.kind as string, fixes: [...new Set([j.switch, ...(j.switches ?? []).map((s: any) => s.sw)].filter(Boolean))] as string[], build: b, scope: 'full' as const, source: 'verdict.ts --json' }));
  });
}
const runVerdict = (q: string) => { try { return execFileSync(process.execPath, ['tools/harness/verdict.ts', q, '--json'], { cwd: ROOT, encoding: 'utf8', maxBuffer: 1 << 26, timeout: 120000, windowsHide: true }); } catch (e: any) { return e.stdout?.toString() ?? ''; } };

// ---- CLI ----
const [cmd, ...rest] = process.argv.slice(2);
const pos = rest.filter(x => !x.startsWith('--'));
if (import.meta.filename === resolve(process.argv[1] ?? '')) {
  try {
    if (cmd === '--self-test') selfTest();
    else if (cmd === '--list' && pos[0] && pos[1]) {
      const rows = listChanged(pos[0], pos[1]);
      for (const r of rows) console.log(`${r.id}\t${r.from ?? 'new'}\t${r.to ?? 'removed'}`);
      console.log(`${rows.length} switches`);
    } else if (cmd === '--check' && pos[0]) {
      const i = gather(pos[0], pos[1], pos[2]), r = evaluate(i);
      console.log(report(r, rest.includes('--full')));
      process.exit(r.problems.length ? 1 : 0);
    } else if (cmd === '--write-notes' && pos[0]) {
      const i = gather(pos[0], pos[1], pos[2]);
      console.log(notes(evaluate(i), i.proofs, i.acceptances));
    } else if (cmd === '--collect' && pos[0] && pos[1]) {
      mkdirSync(DIR(), { recursive: true });
      const rows = collect(pos[0], pos.slice(1), runVerdict);
      writeFileSync(join(DIR(), `${pos[0]}-ours.json`), JSON.stringify({ about: 'our verdicts from verdict.ts --json; MISSING = no rows found, VOID is not a pass', rows }, null, 1) + '\n');
      const k: Record<string, number> = {}; for (const r of rows) k[r.kind] = (k[r.kind] ?? 0) + 1;
      console.log(`${rows.length} rows: ${JSON.stringify(k)}`);
    } else { console.error('usage: evidence.ts --list <prev> <rel> | --check <tag> [prev] [rel] [--full] | --write-notes <tag> [prev] [rel] | --collect <tag> <queue[=sha]>... | --self-test'); process.exit(2); }
  } catch (e: any) { console.error(`evidence: ${e.message}`); process.exit(1); }
}

function selfTest() {
  assert.deepEqual(changed(tunables('<kA value="False" /><kC value="1" />'), tunables('<kA value="True" /><kB value="True" /><kD value="False" /><kC value="1" />')),
    [{ id: 'kA', from: 'False', to: 'True' }, { id: 'kB', from: null, to: 'True' }], 'flipped and new-on listed; new-off and equal not');
  assert.deepEqual(changed({ kA: 'True' }, {}), [{ id: 'kA', from: 'True', to: null }], 'removed switch listed');
  assert.deepEqual(iniKeys('[S]\nA=1 ; note\n;B=2'), { '[S] A': '1' });
  const cm = (sha: string, author: string, subject: string, ...t: string[]): Commit => ({ sha, author, subject, tokens: new Set(t) });
  const base = (): Inputs => ({ tag: 't', switches: [{ id: 'kFooBar', from: 'False', to: 'True' }], commits: [cm('bbbbbbb1', 'rodney', 'fix again', 'kFooBar'), cm('aaaaaaa1', 'dal', 'add foo (#5)', 'kFooBar')],
    contributor: [], ours: [], manual: { items: [] }, proofs: [], acceptances: [], isAncestor: () => true });
  const probs = (i: Inputs) => evaluate(i).problems.join('|');
  assert.equal(probs(base()).includes('1 fixes without an accepted status'), true, 'no evidence: refused');
  assert.equal(evaluate(base()).rows[0].pr, '#5');
  assert.equal(evaluate(base()).rows[0].author, 'dal', 'author = commit that introduced it');
  // contributor evidence
  const c = (status: string, build: string | null = null): Contrib => ({ pr: 5, author: 'dal', fixes: ['foobar'], status, build });
  assert.equal(probs({ ...base(), contributor: [c('in-game')] }), '', 'contributor in game passes (build unknown only shown)');
  assert.equal(evaluate({ ...base(), contributor: [c('in-game')] }).rows[0].stale, 'unknown');
  for (const s of ['decision-step', 'offline', 'none', 'n/a-result', 'unclear']) assert.notEqual(probs({ ...base(), contributor: [c(s)] }), '', `${s} alone is refused`);
  assert.equal(evaluate({ ...base(), contributor: [c('decision-step')] }).rows[0].status, 'decision-step', 'decision-step kept apart');
  assert.equal(probs({ ...base(), contributor: [c('decision-step')], acceptances: [{ ids: ['kFooBar'], by: 'r', date: 'd', reason: 'x' }] }), '', 'recorded acceptance passes');
  // stale
  assert.notEqual(probs({ ...base(), contributor: [c('in-game', 'abcdef1')], isAncestor: () => false }), '', 'known-stale evidence refused');
  assert.equal(evaluate({ ...base(), contributor: [c('in-game', 'abcdef1')], isAncestor: () => false }).rows[0].stale, 'yes');
  assert.equal(probs({ ...base(), contributor: [c('in-game', 'abcdef1')] }), '', 'fresh known build passes');
  // ours: VOID/missing never pass
  const o = (kind: string): OurRow => ({ queue: 'q', job: 'j', kind, fixes: ['foobar'], build: null });
  assert.equal(probs({ ...base(), ours: [o('PASS')] }), '');
  assert.equal(evaluate({ ...base(), ours: [o('PASS')] }).rows[0].status, 'ours');
  for (const k of ['VOID', 'MISSING', 'FAIL', 'HOLLOW', 'MISMATCH']) assert.notEqual(probs({ ...base(), ours: [o(k)] }), '', `${k} is not a pass`);
  assert.deepEqual(collect('t', ['q1', 'q2=abc1234'], q => q === 'q1' ? JSON.stringify({ jobs: [{ job: 'j', kind: 'VOID', switch: 'x', switches: [{ sw: 'y' }] }] }) : 'not json')
    .map(r => [r.queue, r.kind, r.fixes.join(','), r.build]), [['q1', 'VOID', 'x,y', null], ['q2', 'MISSING', '', 'abc1234']]);
  // manual items and unmapped commits
  const i2 = { ...base(), contributor: [c('in-game')], commits: [...base().commits, cm('ccccccc1', 'dal', 'buff (#9)', 'kOther')] };
  assert.equal(evaluate(i2).unmapped.length, 1, 'commit that maps to no item reported');
  assert.equal(probs({ ...i2, manual: { items: [], ignoreCommits: [{ sha: 'ccccccc1', reason: 'r' }] } }), '');
  assert.equal(probs({ ...i2, manual: { items: [{ id: 'buff', title: 't', pr: 9, names: ['kOther'] }] } }).includes('without an accepted'), true, 'manual item needs evidence too');
  // open proofs
  const pf: Proof = { id: 'p', title: 'T', state: 'open' };
  const ok = { ...base(), contributor: [c('in-game')] };
  assert.notEqual(probs({ ...ok, proofs: [pf] }), '', 'open proof refused');
  assert.notEqual(probs({ ...ok, proofs: [{ ...pf, state: 'done' }] }), '', 'done without verdict refused');
  assert.equal(probs({ ...ok, proofs: [{ ...pf, state: 'done', verdict: 'PASS' }] }), '');
  // files
  const d = mkdtempSync(join(tmpdir(), 'evid-')), old = process.env.EVIDENCE_DIR;
  process.env.EVIDENCE_DIR = d;
  try {
    assert.throws(() => loadContributor('t'), /missing evidence file/, 'missing contributor file fails clearly');
    writeFileSync(join(d, 't-contributor-raw.json'), '{}');
    assert.throws(() => loadContributor('t'), /missing evidence file/, 'raw file next to it is not read');
    assert.throws(() => loadContributor('t', 't-contributor-raw.json'), /not evidence/, 'raw file refused');
    writeFileSync(join(d, 't-contributor.json'), '[]');
    assert.deepEqual(loadContributor('t'), []);
  } finally { if (old === undefined) delete process.env.EVIDENCE_DIR; else process.env.EVIDENCE_DIR = old; rmSync(d, { recursive: true, force: true }); }
  assert.match(notes(evaluate({ ...base(), contributor: [c('decision-step')] }), [], []), /only the fix's decision step was forced/);
  assert.match(report(evaluate(base()), false), /MISSING/);
  console.log('evidence self-test ok');
}
