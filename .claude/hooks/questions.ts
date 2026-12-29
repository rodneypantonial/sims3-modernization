// Claude Code hook (SessionStart, UserPromptSubmit, Stop) + check for orchestrator-guard.ts: the open questions of one terminal.
// File: .claude/questions/<pid>-<start time>.json in the main checkout (gitignored). The key is the claude process (auto-handoff.ts identify), so it
// survives /clear and no terminal touches the file of another. A JSON list; the model writes { text, options, state: "open" }, the hook adds the rest.
// SessionStart gives the open ones as ONE numbered batch. A prompt that is only an answer ("1a 2b 3 yes") closes those by code; the rest stays open.
// Open questions of a terminal that was closed move to the next session that starts, marked "from another terminal".
// Open over 6 h: may be answered from a written rule of the user, with its source, never on release, merge, saves, security or money (check()).
//   node .claude/hooks/questions.ts --self-check
import { strict as assert } from 'node:assert';
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, renameSync, rmSync, writeFileSync } from 'node:fs';
import { homedir, tmpdir } from 'node:os';
import { basename, dirname, join, resolve } from 'node:path';
import { alive, identify } from './auto-handoff.ts';

/** `shown`: was in a batch. `aged`: the 6 h note was given. `reported`: a rule answer was told to the user. `from`: the closed terminal it came from. */
export type Q = { id: number; askedAt: string; text: string; options: string[]; state: 'open' | 'answered' | 'rule-answered'; answer?: string; rule?: string; shown?: boolean; aged?: boolean; reported?: boolean; from?: string };
const ROOT = resolve(import.meta.dirname, '..', '..');
const DIR = join(ROOT, '.claude', 'questions');
const AGE = 6 * 3600e3;
// A false match only keeps a question open for the user.
const NEVER = /releas|publish|\bship|\btags?\b|deploy|\bpush|merg|sav(?:e|ing)|secur|secret|token|passw|credential|\bkeys?\b|money|\bpric|\bcost|\bpa(?:y|id)|\bbuy|bought|purchas|spend|subscri|licen[cs]e|\bv\d+\.\d|[$€£]\s?\d/i;
const letter = (i: number) => String.fromCharCode(97 + i);

/** The questions in this text; throws when it is damaged. */
function parse(raw: string): Q[] {
  const a = JSON.parse(raw.replace(/^\uFEFF/, ''));
  if (!Array.isArray(a)) throw new Error('not a JSON list');
  for (const q of a) {
    if (typeof q?.text !== 'string' || !q.text.trim()) throw new Error('a question has no text');
    if (!Array.isArray(q.options) || q.options.length > 26 || q.options.some((o: unknown) => typeof o !== 'string' || !o.trim())) throw new Error('options must be a list of at most 26 texts');
    if (!['open', 'answered', 'rule-answered'].includes(q.state)) throw new Error('state must be open, answered or rule-answered');
  }
  return a;
}
function write(file: string, qs: Q[]) {
  mkdirSync(dirname(file), { recursive: true });
  const tmp = `${file}.${process.pid}.tmp`;
  writeFileSync(tmp, JSON.stringify(qs, null, 1) + '\n');
  renameSync(tmp, file);
}
/** Number and time for new questions: the time comes from here, so the model cannot backdate the 6 h. */
function number(qs: Q[], now: number) {
  let top = Math.max(0, ...qs.map((q) => q.id || 0));
  return qs.map((q) => q.id ? q : { ...q, id: ++top, askedAt: new Date(now).toISOString(), options: q.options.map((o, i) => o.toLowerCase().startsWith(letter(i)) ? o.replace(/^[a-z][).:]\s*(?=\S)/i, '') : o) });
}

/** Files that hold rules of the user. Notes of agents and handoffs are no source. */
function ruleLine(rule: unknown, root: string, mem: string, home: string): boolean {
  const m = /^(.+\.md):(\d+)$/i.exec(String(rule ?? '').trim());
  if (!m) return false;
  const f = /^~[\\/]/.test(m[1]!) ? join(home, m[1]!.slice(2)) : /^memory[\\/]/i.test(m[1]!) ? resolve(mem, m[1]!.slice(7)) : resolve(root, m[1]!);
  const isRule = [join(root, 'CLAUDE.md'), join(root, 'AGENTS.md'), join(home, '.claude', 'CLAUDE.md')].some((x) => same(x, f)) || (same(dirname(f), mem) && !/^(?:auto-)?handoff|^MEMORY\.md$/i.test(basename(f)));
  try { return isRule && /\w/.test((readFileSync(f, 'utf8').split('\n')[Number(m[2]) - 1] ?? '').replace(/^#.*/, '')); } catch { return false; }
}
const norm = (p: string) => { const x = p.replaceAll('\\', '/'); return process.platform === 'linux' ? x : x.toLowerCase(); };
const same = (a: string, b: string) => norm(resolve(a)) === norm(resolve(b));

/** Why the model may not write this over the file; '' when it may. `old`: null when there is no file yet. */
export function check(old: string | null, next: string, now: number, root: string, mem: string, home = homedir()): string {
  let was: Q[] = []; let qs: Q[];
  try { was = old === null ? [] : parse(old); } catch { return 'the questions file is damaged; it is set aside at the next prompt, do not overwrite it now'; }
  try { qs = parse(next); } catch (e) { return `not valid: ${(e as Error).message}`; }
  const fixed = ({ state, answer, rule, ...rest }: Q) => JSON.stringify(Object.entries(rest).sort());
  for (const o of was) {
    const n = o.id ? qs.filter((q) => q.id === o.id) : qs.filter((q) => !q.id && fixed(q) === fixed(o)); // no id yet: written in this same turn
    if (n.length !== 1) return `question ${o.id || JSON.stringify(o.text.slice(0, 60))} is missing or doubled: every question stays in the file`;
    if (fixed(n[0]!) !== fixed(o)) return `question ${o.id}: only state, answer and rule may change`;
  }
  for (const q of qs) {
    const o = q.id ? was.find((x) => x.id === q.id) : undefined;
    if (!o) {
      const extra = Object.keys(q).filter((k) => !['text', 'options', 'state'].includes(k));
      if (extra.length || q.state !== 'open') return `a new question has only text, options and state "open" (the hook adds the rest)${extra.length ? `, not ${extra.join(', ')}` : ''}`;
      continue;
    }
    if (q.state === o.state && q.answer === o.answer && q.rule === o.rule) continue;
    if (q.state === 'open') continue; // opened again
    if (typeof q.answer !== 'string' || !q.answer.trim()) return `question ${q.id}: an answered question needs "answer"`;
    if (q.state === 'answered') continue;
    if (o.state !== 'open') return `question ${q.id} is closed already`;
    if (!(now - Date.parse(o.askedAt) > AGE)) return `question ${q.id} is open for less than 6 h: only the user answers it`;
    if (NEVER.test([q.text, ...q.options, q.answer].join('\n'))) return `question ${q.id} may touch release, merge, saves, security or money: only the user answers it`;
    if (!ruleLine(q.rule, root, mem, home)) return `question ${q.id}: "rule" must be <file>.md:<line> of a rule the user set (CLAUDE.md, AGENTS.md, ~/.claude/CLAUDE.md or memory/<file>.md, no handoff). No such rule: it stays open`;
  }
  return '';
}

/** For orchestrator-guard.ts. null: this call is not about a questions file; '': allowed; else why it is refused. */
export function guard(i: any, now = Date.now(), dir = DIR, who: (i: any) => { key: string; mem: string } | null = (x) => identify(x, process.env), home = homedir()): string | null {
  const ti = i.tool_input ?? {}; const p = ti.file_path ?? ti.notebook_path ?? ti.path;
  if (typeof p !== 'string' || !p) return null;
  const f = resolve(i.cwd ?? process.cwd(), p);
  if (!/\/\.claude\/questions(?:\/|$)/i.test(f.replaceAll('\\', '/'))) return null;
  const me = i.agent_id || i.agent_type ? null : who(i);
  if (!me) return 'questions: only the main session of a terminal uses its questions file; put the question in your report';
  const own = join(dir, me.key + '.json');
  if (!same(f, own)) return `questions: this belongs to another terminal; yours is ${own}`;
  if (i.tool_name === 'Read' || i.tool_name === 'Grep') return null; // the normal rules decide
  if (i.tool_name !== 'Write') return 'questions: change this file with Write only (the whole list), so it can be checked';
  const why = check(existsSync(own) ? readFileSync(own, 'utf8') : null, String(ti.content ?? ''), now, resolve(dir, '..', '..'), me.mem, home);
  return why && `questions: ${why}`;
}

/** Closes what a pure answer like "1a 2b 3 yes" says. null: the prompt is something else, the model records it. */
export function answer(prompt: string, qs: Q[]): string[] | null {
  if (!/^\s*(?:\d+\s*[).:]?\s*(?:yes|no|[a-z])(?![a-z\d])[\s,;.]*)+$/i.test(prompt) || !qs.some((q) => q.shown && q.state === 'open')) return null;
  const all = [...prompt.matchAll(/(\d+)\s*[).:]?\s*(yes|no|[a-z])(?![a-z\d])/gi)].map((m) => [Number(m[1]), m[2]!.toLowerCase()] as const);
  return [...new Set(all.map(([id]) => id))].map((id) => {
    const said = all.filter(([x]) => x === id); const q = qs.find((x) => x.id === id && (x.shown || x.state !== 'open'));
    if (!q) return `${id}: no such question.`;
    if (q.state !== 'open') return `${id}: closed already (${q.answer}).`;
    if (said.length > 1) return `${id}: answered twice, stays open.`;
    const v = said[0]![1]; const hit = v.length === 1 ? [v.charCodeAt(0) - 97] : q.options.flatMap((o, i) => new RegExp(`^${v}\\b`, 'i').test(o) ? [i] : []);
    const o = hit.length === 1 ? q.options[hit[0]!] : undefined;
    if (o === undefined) return `${id}: "${v}" fits no single option, stays open.`;
    q.state = 'answered'; q.answer = `${letter(hit[0]!)}) ${o}`; delete q.rule;
    return `${id}: ${q.answer} (${q.text.replace(/\s+/g, ' ').slice(0, 100)})`;
  });
}

/** Open questions of terminals that are gone move into this one. */
function adopt(dir: string, key: string, qs: Q[], isAlive: (key: string) => boolean): Q[] {
  if (!existsSync(dir)) return qs;
  for (const f of readdirSync(dir)) {
    const other = /^(\d+-\w+)\.json$/.exec(f)?.[1];
    if (!other || other === key) continue;
    const from = join(dir, f); const taken = join(dir, `${f}.${process.pid}.taken`);
    try {
      let theirs: Q[]; try { theirs = parse(readFileSync(from, 'utf8')); } catch { theirs = [{ id: 1, askedAt: new Date(0).toISOString(), text: `The questions file of a closed terminal is damaged; its questions may be lost. Look at ${taken}?`, options: [], state: 'open' }]; }
      const isBad = !!theirs[0] && Date.parse(theirs[0].askedAt) === 0;
      const keep = theirs.filter((q) => q.state === 'open' || (q.state === 'rule-answered' && !q.reported));
      if (isAlive(other)) continue;
      renameSync(from, taken); // two sessions that start together: only one gets the file
      try {
        const top = Math.max(0, ...qs.map((q) => q.id || 0));
        const more = [...qs, ...keep.map((q, i) => ({ ...q, id: top + 1 + i, askedAt: isBad || !q.askedAt ? new Date().toISOString() : q.askedAt, shown: false, from: other }))]; // selftest-slow-ok: a time stamp
        if (keep.length) write(join(dir, key + '.json'), more);
        qs = more;
      } catch (e) { renameSync(taken, from); throw e; }
      if (!isBad) rmSync(taken, { force: true });
    } catch { /* another session took it, or it is held: the next start tries again */ }
  }
  return qs;
}

/** One hook event. Returns the text for the model, '' for none. */
export function run(event: string, prompt: string, key: string, now: number, dir = DIR, isAlive: (key: string) => boolean = () => true): string {
  const file = join(dir, key + '.json'); const out: string[] = [];
  let qs: Q[] = []; const raw = existsSync(file) ? readFileSync(file, 'utf8') : '';
  try { if (raw) qs = parse(raw); } catch {
    if (event === 'Stop') return ''; // its output does not reach the model: the next prompt says it
    const bad = join(dir, `bad-${key}-${now}.json`);
    renameSync(file, bad);
    out.push(`The questions file was damaged and is kept as ${bad}. Tell the user, and write its open questions again (that file, and "## Open questions" in handoff-live.md, have them).`);
  }
  if (event === 'SessionStart') {
    if (qs.length && qs.every((q) => q.state === 'answered' || q.reported)) { qs = []; rmSync(file, { force: true }); } // all done: numbers start at 1 again
    qs = adopt(dir, key, qs, isAlive);
  }
  qs = number(qs, now);
  if (event === 'UserPromptSubmit') {
    const got = answer(prompt, qs);
    if (got) out.push(`Answers to the open questions, recorded in the questions file:\n${got.join('\n')}\nAct on them. If the user meant something else, set that question to open again.`);
  }
  const open = qs.filter((q) => q.state === 'open');
  const old = open.filter((q) => now - Date.parse(q.askedAt) > AGE);
  if (event === 'SessionStart') {
    out.unshift(`Questions file of this terminal: ${file} (format and rules: handoff skill, "Open questions"). Other files in that folder belong to other terminals.`);
    if (open.length) out.push(`Open questions. Put them once, as this one numbered batch, word for word, at the end of your first answer. An answer looks like "1a 2b"; what is not answered stays open.\n${open.map((q) => `${q.id}. ${q.from ? '(from another terminal, now closed) ' : ''}${q.text}${q.options.map((o, i) => `\n   ${letter(i)}) ${o}`).join('')}`).join('\n')}`);
    for (const q of open) q.shown = true;
  }
  const aged = event === 'Stop' ? [] : event === 'SessionStart' ? old : old.filter((q) => !q.aged);
  if (aged.length) out.push(`Open for over 6 h: ${aged.map((q) => q.id).join(', ')}. Only if a rule the user already set answers it: state "rule-answered", answer, rule "<file>.md:<line>". Never on release, merge, saves, security or money. No such rule: leave it open.`);
  for (const q of aged) q.aged = true;
  const told = event === 'Stop' ? [] : qs.filter((q) => q.state === 'rule-answered' && !q.reported);
  if (told.length) out.push(`Tell the user in this answer that these were answered from a rule, not by them:\n${told.map((q) => `${q.id}. ${q.text}\n   ${q.answer} (rule: ${q.rule})`).join('\n')}`);
  for (const q of told) q.reported = true;
  if (qs.length && JSON.stringify(qs, null, 1) + '\n' !== raw) write(file, qs);
  return out.join('\n');
}

function selfCheck() {
  const d = mkdtempSync(join(tmpdir(), 'questions-')); const dir = join(d, '.claude', 'questions'); const mem = join(d, 'mem'); const home = join(d, 'home');
  const T = Date.parse('2026-12-29T00:00:00Z'); const H = 3600e3; const A = '11-1'; const B = '22-2';
  const f = (k: string) => join(dir, k + '.json'); const get = (k: string): Q[] => JSON.parse(readFileSync(f(k), 'utf8'));
  const put = (k: string, x: unknown) => { mkdirSync(dir, { recursive: true }); writeFileSync(f(k), typeof x === 'string' ? x : JSON.stringify(x)); };
  const q = (text: string, options = ['red', 'blue']) => ({ text, options, state: 'open' });
  const go = (event: string, k = A, now = T, prompt = '', live: string[] = [A, B]) => run(event, prompt, k, now, dir, (x) => live.includes(x));
  const states = (k = A) => get(k).map((x) => x.state).join();
  const fresh = () => rmSync(dir, { recursive: true, force: true });
  try {
    // numbers and times come from the hook; a batch after the clear; a partial answer leaves the rest open
    assert.equal(go('Stop'), ''); assert.ok(!existsSync(dir), 'no question: no file');
    put(A, [q('Colour?', ['a) red', 'b) blue']), q('Size?', ['small', 'big']), q('Go?', ['yes', 'no'])]); go('Stop');
    assert.deepEqual(get(A).map((x) => [x.id, x.askedAt, x.options[0]]), [[1, '2026-12-29T00:00:00.000Z', 'red'], [2, '2026-12-29T00:00:00.000Z', 'small'], [3, '2026-12-29T00:00:00.000Z', 'yes']]);
    assert.equal(go('UserPromptSubmit', A, T, '1a'), '', 'not shown yet: "1a" is about something else'); assert.equal(states(), 'open,open,open');
    const batch = go('SessionStart'); assert.match(batch, /\n1\. Colour\?\n {3}a\) red\n {3}b\) blue\n2\. Size\?\n {3}a\) small\n {3}b\) big\n3\. Go\?/); assert.equal(batch.split('Colour?').length, 2);
    assert.match(go('UserPromptSubmit', A, T, '1b 3 yes'), /1: b\) blue \(Colour\?\)\n3: a\) yes \(Go\?\)/); assert.equal(states(), 'answered,open,answered');
    assert.match(go('SessionStart'), /first answer[^\n]*\n2\. Size\?/, 'the rest is asked again under the same number'); assert.doesNotMatch(go('SessionStart'), /Colour/);
    assert.match(go('UserPromptSubmit', A, T, '1a'), /1: closed already/); assert.equal(get(A)[0]!.answer, 'b) blue');
    for (const [p, re] of [['2c', /fits no single option/], ['2a 2b', /twice/], ['2 yes', /fits no single option/], ['9a', /no such question/]] as const) { assert.match(go('UserPromptSubmit', A, T, p), re, p); assert.equal(get(A)[1]!.state, 'open', p); }
    for (const p of ['2a please', 'do 2a', '2 apples', '2ab', '2', '']) { assert.equal(go('UserPromptSubmit', A, T, p), '', p); assert.equal(get(A)[1]!.state, 'open', p); }
    go('UserPromptSubmit', A, T, ' 2) A. '); assert.equal(states(), 'answered,answered,answered'); go('SessionStart'); assert.ok(!existsSync(f(A)), 'all closed: numbers start again');

    // two terminals: a live one keeps its file, a closed one hands over once
    put(A, [q('Mine?')]); put(B, [q('Theirs?')]); go('Stop'); go('Stop', B);
    assert.doesNotMatch(go('SessionStart'), /Theirs/); assert.equal(get(B).length, 1);
    const both = go('SessionStart', A, T, '', [A]); assert.match(both, /\n1\. Mine\?/); assert.match(both, /\n2\. \(from another terminal, now closed\) Theirs\?/); assert.ok(!existsSync(f(B)));
    assert.doesNotMatch(go('SessionStart', '33-3', T, '', [A]), /Theirs/, 'only one session gets them'); assert.deepEqual(readdirSync(dir), [A + '.json']);
    put(B, '{cut'); assert.match(go('SessionStart', A, T, '', [A]), /closed terminal is damaged/); assert.equal(readdirSync(dir).filter((x) => x.endsWith('.taken')).length, 1);

    // damaged file: kept and said
    fresh(); put(A, '[{"text": "Col'); assert.equal(go('Stop'), ''); assert.ok(existsSync(f(A)));
    assert.match(go('UserPromptSubmit', A, T, 'hi'), /damaged and is kept as .*bad-11-1-/); assert.equal(readFileSync(join(dir, `bad-${A}-${T}.json`), 'utf8'), '[{"text": "Col');

    // 6 h: told once per question on a prompt; the answer is told to the user once
    fresh(); put(A, [q('Colour?')]); go('Stop'); assert.equal(go('UserPromptSubmit', A, T + 5 * H, 'x'), '');
    assert.match(go('UserPromptSubmit', A, T + 7 * H, 'x'), /over 6 h: 1\./); assert.equal(go('UserPromptSubmit', A, T + 7 * H, 'x'), '');
    put(A, [{ ...get(A)[0], state: 'rule-answered', answer: 'red', rule: 'CLAUDE.md:2' }]);
    assert.match(go('UserPromptSubmit', A, T + 7 * H, 'x'), /answered from a rule[^\n]*\n1\. Colour\?\n {3}red \(rule: CLAUDE\.md:2\)/); assert.equal(go('UserPromptSubmit', A, T + 7 * H, 'x'), '');

    // what the model may write
    mkdirSync(mem); mkdirSync(join(home, '.claude'), { recursive: true });
    writeFileSync(join(d, 'CLAUDE.md'), '# Rules\nRed is the colour.\n\n'); writeFileSync(join(d, 'notes.md'), 'x\nx\n'); writeFileSync(join(mem, 'colour.md'), 'Red.\n'); writeFileSync(join(mem, 'handoff-live.md'), 'Red.\n');
    const o: Q = { id: 1, askedAt: new Date(T).toISOString(), text: 'Colour?', options: ['red', 'blue'], state: 'open', shown: true };
    const c = (next: unknown, hours = 7, old: unknown = [o]) => check(old === null ? null : JSON.stringify(old), typeof next === 'string' ? next : JSON.stringify(next), T + hours * H, d, mem, home);
    const rule = (r?: string, more: Partial<Q> = {}) => ({ ...o, ...more, state: 'rule-answered', answer: 'red', rule: r });
    assert.equal(c([q('New?')], 0, null), ''); assert.equal(c([o, q('New?')]), ''); assert.equal(c([{ ...o, state: 'answered', answer: 'a' }]), '');
    assert.equal(c([q('New?'), q('Two?')], 0, [q('New?')]), '', 'two writes in one turn');
    assert.match(c([]), /missing/); assert.match(c([q('Two?')], 0, [q('New?')]), /missing/); assert.match(c([{ ...o, text: 'Color?' }]), /only state/); assert.match(c([{ ...o, askedAt: new Date(0).toISOString() }]), /only state/);
    assert.match(c([o, { ...q('New?'), askedAt: 'x' }]), /not askedAt/); assert.match(c([o, { ...q('New?'), state: 'answered', answer: 'x' }]), /new question/); assert.match(c([{ ...o, state: 'answered' }]), /needs "answer"/);
    assert.match(c('[{'), /not valid/); assert.match(c([o], 7, 'x'), /damaged/);
    for (const r of ['CLAUDE.md:2', join(d, 'CLAUDE.md') + ':2', 'memory/colour.md:1']) assert.equal(c([rule(r)]), '', r);
    for (const r of [undefined, 'CLAUDE.md', 'CLAUDE.md:1', 'CLAUDE.md:3', 'CLAUDE.md:99', 'notes.md:1', 'none.md:1', 'memory/handoff-live.md:1', 'memory/../notes.md:1']) assert.match(c([rule(r)]), /"rule" must be/, String(r));
    assert.match(c([rule('CLAUDE.md:2')], 5), /less than 6 h/);
    for (const text of ['Release it?', 'Merge now?', 'Change the save path?', 'Autosaves off?', 'Show the token?', 'Security fix?', 'Pay for it?', 'Push it?', 'Is v0.3.8 good?', 'Spend $5?']) { const x = { ...o, text }; assert.match(c([rule('CLAUDE.md:2', x)], 7, [x]), /only the user answers/, text); }

    // the guard: own file with Write, nothing else
    const g = (tool_name: string, file_path: string, more: object = {}, content = JSON.stringify([q('New?')])) => guard({ tool_name, cwd: d, tool_input: { file_path, content }, ...more }, T, dir, () => ({ key: A, mem }), home);
    fresh(); assert.equal(g('Write', f(A)), ''); assert.equal(g('Write', '.claude/questions/11-1.json'), ''); assert.equal(g('Read', f(A)), null);
    assert.match(g('Edit', f(A))!, /Write only/); assert.match(g('Write', f(A), {}, 'x')!, /not valid/);
    for (const t of ['Write', 'Read', 'Edit']) { assert.match(g(t, f(B))!, /another terminal/); assert.match(g(t, f(A), { agent_id: 'x' })!, /only the main session/); }
    assert.match(guard({ tool_name: 'Grep', cwd: d, tool_input: { path: dir } }, T, dir, () => ({ key: A, mem }))!, /another terminal/);
    assert.match(guard({ tool_name: 'Write', cwd: d, tool_input: { file_path: f(A) } }, T, dir, () => null)!, /only the main session/, 'a session of another checkout');
    for (const p of ['.claude/settings.json', '.claude/questions/../settings.json', '.claude/hooks/questions.ts', '.claude/questions.json']) assert.equal(g('Write', p), null, p);
  } finally { rmSync(d, { recursive: true, force: true }); }
  console.log('questions self-check ok');
}

// Hook-only entry: importing this file must not read stdin.
if (process.argv[1] && basename(process.argv[1]) === 'questions.ts') {
  if (process.argv.includes('--self-check')) selfCheck();
  else try {
    const inp = JSON.parse(readFileSync(0, 'utf8')); const me = identify(inp, process.env);
    const text = me && run(String(inp.hook_event_name), String(inp.prompt ?? ''), me.key, Date.now(), DIR, (k) => alive(k, me.sessions)); // selftest-slow-ok: the hook entry, no check
    if (text) process.stdout.write(text + '\n');
  } catch (e) { process.stderr.write(`questions: ${(e as Error).message}\n`); } // never blocks
}
