// Stop + SessionEnd + SessionStart hook: mechanical handoff for the main session (Rodney 2026-12-17). Hooks cannot make the model write, so on
// Stop and SessionEnd (any reason, incl. "clear") this streams the transcript JSONL and overwrites memory/auto-handoff.md with: Agent launches and
// which have no finished task-notification yet, the last ~10 user messages (200 chars), git branch/HEAD, worktree count, branches
// committed in the last 6 h. On SessionStart source "clear" it prints a <=5 line additionalContext pointing at that file plus the
// newest READ-FIRST handoff memory. Never blocks or fails: every error is swallowed, exit 0.
// Open agents and loops (full prompts) are carried across /clears by id in memory/auto-handoff-state.json. Stop's live background_tasks and
// session_crons win over the transcript. Only the owning claude process writes: not a subagent, "claude -p" or a second terminal.
//   Registered in .claude/settings.json (Stop, SessionEnd, SessionStart; timeout 20), resolved via the git common dir like the other hooks.
//   node .claude/hooks/auto-handoff.ts --self-check
// Only the main checkout's session writes (transcript dir == main project slug); agents in worktrees have other slugs and are skipped.
import { strict as assert } from 'node:assert';
import { copyFileSync, createReadStream, existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, renameSync, rmSync, writeFileSync } from 'node:fs';
import { execFileSync } from 'node:child_process';
import { basename, dirname, join } from 'node:path';
import { tmpdir } from 'node:os';
import { createInterface } from 'node:readline';

export const MAIN_SLUG = 'C--Users-rodne-IdeaProjects-sims-3-modernization';
const SECRET = /token|secret|passw(or)?d|api[_-]?key|bearer|ghp_|github_pat_|AKIA[0-9A-Z]{8}|-----BEGIN|\bsk-[A-Za-z0-9]/i;
// Loop prompts must survive in full, so only the secret values are cut from them, not the whole text.
const SECRET_VALUE = /gh[pousr]_\w+|github_pat_\w+|AKIA[0-9A-Z]{8,}|\bsk-[\w-]{8,}|bearer\s+\S+|(?:token|secret|passw(?:or)?d|api[_-]?key)["']?\s*[:=]\s*\S+|-----BEGIN[\s\S]*/gi;
const CUT = /(…|\.\.\.) ?\[\+\d+ chars\]\s*$/; // Claude Code caps prompts in hook input at 1,000 characters
const DONE = /^(completed|failed|killed|cancelled|stopped|error)$/i;

export type Launch = { id: string; desc: string; type: string; ts: string; agentId?: string; done: boolean };
export type Loop = { kind: 'cron' | 'wakeup'; cron: string; id: string; ts: string; prompt: string };
export type Scan = { launches: Launch[]; users: string[]; loops?: Loop[]; at?: string };
export type Owner = { session: string; pid?: number };
/** Open agents and loops as of transcript time `at`. */
export type State = { owner: Owner; at: string; agents: Launch[]; loops: Loop[] };

const clean = (s: string, n: number) => s.replace(/\s+/g, ' ').trim().slice(0, n);
export const safe = (s: string) => (SECRET.test(s) ? '[line skipped: secret-like]' : s);
export const redact = (s: string) => s.replace(SECRET_VALUE, '[secret removed]');
export const pht = (d: Date) => new Date(d.getTime() + 8 * 3600e3).toISOString().replace('T', ' ').slice(0, 16) + ' PHT';

function userText(c: unknown): string | null {
  const t = typeof c === 'string' ? c : Array.isArray(c) && !c.some((b) => b?.type === 'tool_result')
    ? c.filter((b) => b?.type === 'text').map((b) => b.text).join(' ') : '';
  const s = t.trim();
  if (!s || /^<(task-notification|system-reminder|command-|local-command|user-prompt-submit-hook)/.test(s)) return null;
  return s;
}

/** With `prev`, starts from its open agents and loops and applies only what happened after `prev.at`, so nothing already closed comes back. */
export async function scan(path: string, prev: State | null = null): Promise<Scan> {
  const byId = new Map<string, Launch>((prev?.agents ?? []).map((l) => [l.id, { ...l }]));
  const byAgent = new Map<string, Launch>([...byId.values()].filter((l) => l.agentId).map((l) => [l.agentId!, l]));
  const users: string[] = [];
  const crons = new Map<string, Loop>(); // CronCreate tool_use id -> recurring call awaiting its result
  const jobs = new Map<string, Loop>((prev?.loops ?? []).filter((l) => l.kind === 'cron').map((l) => [l.id, l])); // job id -> live recurring loop
  const dels = new Map<string, string>(); // CronDelete tool_use id -> job id
  let wake: Loop | null = prev?.loops.find((l) => l.kind === 'wakeup') ?? null;
  let at = prev?.at ?? '';
  let ts = ''; // some replayed lines carry no timestamp: they count as part of the line before
  const rl = createInterface({ input: createReadStream(path, { encoding: 'utf8' }), crlfDelay: Infinity });
  for await (const line of rl) {
    const isUser = line.includes('"type":"user"');
    if (!isUser && !line.includes('<task-notification>') && !/"name":"(Agent|CronCreate|CronDelete|ScheduleWakeup)"/.test(line)) continue;
    let o: any;
    try { o = JSON.parse(line); } catch { continue; }
    const c = o.type === 'queue-operation' ? o.content : o.message?.content; // a notification that arrives mid-turn exists only as queue-operation
    ts = o.timestamp ?? ts;
    if (ts > at) at = ts;
    const old = !!prev && !!ts && ts <= prev.at;
    if (o.type === 'assistant' && Array.isArray(c)) {
      for (const b of c) if (b?.type === 'tool_use' && b.name === 'CronCreate' && b.input?.recurring === true) {
        crons.set(b.id, { kind: 'cron', cron: String(b.input.cron ?? ''), id: '', ts: o.timestamp ?? '', prompt: String(b.input.prompt ?? '') });
      } else if (b?.type === 'tool_use' && b.name === 'CronDelete' && !old) dels.set(b.id, String(b.input?.id ?? ''));
      else if (b?.type === 'tool_use' && b.name === 'ScheduleWakeup' && !old) {
        if (b.input?.stop === true) wake = null;
        else if (b.input?.prompt) wake = { kind: 'wakeup', cron: `wakeup ${b.input.delaySeconds ?? '?'}s`, id: '', ts: o.timestamp ?? '', prompt: String(b.input.prompt) };
      } else if (b?.type === 'tool_use' && b.name === 'Agent' && !old && !byId.has(b.id)) {
        const l: Launch = { id: b.id, desc: clean(String(b.input?.description ?? ''), 80), type: String(b.input?.subagent_type ?? 'general-purpose'), ts: o.timestamp ?? '', done: false };
        byId.set(b.id, l);
      }
    } else if ((o.type === 'user' && !o.isMeta) || (o.type === 'queue-operation' && o.operation === 'enqueue')) {
      if (Array.isArray(c)) for (const b of c) if (b?.type === 'tool_result' && (crons.has(b.tool_use_id) || dels.has(b.tool_use_id))) {
        const txt = typeof b.content === 'string' ? b.content : JSON.stringify(b.content ?? '');
        const cr = crons.get(b.tool_use_id);
        const m = /Scheduled recurring job (\w+)/.exec(txt);
        if (cr && m && !b.is_error && (!old || jobs.has(m[1]))) jobs.set(m[1], { ...cr, id: m[1] });
        const did = dels.get(b.tool_use_id);
        if (did && !b.is_error && /Cancelled job/i.test(txt)) jobs.delete(did); // failed delete keeps the loop listed
      }
      if (Array.isArray(c)) for (const b of c) if (b?.type === 'tool_result' && byId.has(b.tool_use_id)) {
        const txt = JSON.stringify(b.content ?? '');
        const m = /agentId: (\w+)/.exec(txt);
        if (m) { byId.get(b.tool_use_id)!.agentId = m[1]; byAgent.set(m[1], byId.get(b.tool_use_id)!); }
        else if (b.is_error) byId.get(b.tool_use_id)!.done = true; // refused launch
      }
      const s = typeof c === 'string' ? c : '';
      if (s.includes('<task-notification>')) {
        if (old) continue;
        const status = /<status>([^<]*)</.exec(s)?.[1] ?? '';
        const tu = /<tool-use-id>([^<]*)</.exec(s)?.[1];
        const ti = /<task-id>([^<]*)</.exec(s)?.[1];
        const l = (tu && byId.get(tu)) || (ti && byAgent.get(ti)) || null;
        if (l && DONE.test(status)) l.done = true;
        else if (l) l.done = false; // resumed agent notifies again; latest status wins
      } else if (o.type === 'user') {
        const u = userText(c);
        if (u) { users.push(clean(u, 200)); if (users.length > 10) users.shift(); }
      }
    }
  }
  return { launches: [...byId.values()], users, loops: [...jobs.values(), ...(wake ? [wake] : [])], at };
}

/** A live list from Stop, or null when it is absent or malformed (then the transcript guess stays). */
const liveList = (x: unknown): any[] | null => (Array.isArray(x) && x.every((e) => typeof e?.id === 'string') ? x : null);

/** Keep only what is open: Stop's live lists decide; without them, the transcript guess does. */
export function settle(s: Scan, inp: any, now: Date): Scan {
  const tasks = liveList(inp.background_tasks)?.filter((t) => !DONE.test(String(t.status ?? '')));
  const crons = liveList(inp.session_crons);
  let launches = s.launches.filter((l) => !l.done && (!l.ts || now.getTime() - Date.parse(l.ts) < 24 * 3600e3)); // older unfinished = missed notification, not running
  if (tasks) {
    const known = new Map(s.launches.map((l) => [l.agentId ?? l.id, l]));
    launches = tasks.filter((t) => known.has(t.id) || /agent|teammate|cloud/i.test(String(t.type ?? ''))).map((t) => ({
      ...(known.get(t.id) ?? { id: t.id, agentId: t.id, desc: clean(String(t.description ?? ''), 80), type: String(t.agent_type ?? t.type), ts: '' }), done: false }));
  }
  let loops = s.loops ?? [];
  if (crons) {
    // shortcut: any live one-shot keeps the saved wakeup (the list does not say which tool made it); match by prompt if stale wakeups show up
    loops = loops.filter((l) => (l.kind === 'cron' ? crons.some((c) => c.id === l.id) : crons.some((c) => c.recurring === false)));
    for (const c of crons) if (c.recurring !== false && !loops.some((l) => l.id === c.id)) {
      loops.push({ kind: 'cron', cron: String(c.schedule ?? ''), id: c.id, ts: '', prompt: String(c.prompt ?? '') });
    }
  }
  return { ...s, launches, loops };
}

/** Owner to save as, or null when this session must not write. ~/.claude/sessions/<pid>.json maps a process to its current session id. */
export function claim(prev: State | null, session: string, sessionsDir: string): Owner | null {
  const all: any[] = [];
  try {
    for (const f of readdirSync(sessionsDir)) if (f.endsWith('.json')) {
      try { all.push(JSON.parse(readFileSync(join(sessionsDir, f), 'utf8'))); } catch { /* half-written */ }
    }
  } catch { /* no folder */ }
  const me = all.find((e) => e?.sessionId === session);
  if (prev?.owner.session === session || (!prev && !me)) return { session, pid: me?.pid ?? prev?.owner.pid };
  if (!me || me.kind !== 'interactive' || /^sdk/.test(String(me.entrypoint ?? ''))) return null;
  const pid = prev?.owner.pid;
  if (pid && pid !== me.pid && all.some((e) => e?.pid === pid)) {
    try { process.kill(pid, 0); return null; } catch { /* owner process is gone */ }
  }
  return { session, pid: me.pid };
}

export function loadState(file: string): State | null {
  try {
    const s = JSON.parse(readFileSync(file, 'utf8'));
    return typeof s?.owner?.session === 'string' && typeof s.at === 'string' && Array.isArray(s.agents) && Array.isArray(s.loops) ? s : null;
  } catch { return null; }
}

function replaceFile(file: string, text: string) {
  writeFileSync(file + '.tmp', text);
  renameSync(file + '.tmp', file);
}

function git(cwd: string, args: string[]): string {
  try { return execFileSync('git', args, { cwd, encoding: 'utf8', timeout: 4000, stdio: ['ignore', 'pipe', 'ignore'] }).trim(); } catch { return ''; }
}

export function render(s: Scan, g: { branch: string; head: string; worktrees?: number; recent?: string[] }, now = new Date(), prevFile = false): string {
  const running = s.launches.filter((l) => !l.done);
  const L = [
    '---', 'name: auto-handoff', 'description: mechanical handoff written at the last turn or session end (agents, last user messages, git); read after /clear', 'type: project', '---',
    `# Auto handoff (${pht(now)})`,
    'Mechanical, not verified: written by .claude/hooks/auto-handoff.ts from the transcript. Check git/queues before acting.',
    `## Git (main checkout)`, `- branch ${g.branch || '?'} @ ${g.head || '?'}${g.worktrees === undefined ? '' : `; worktrees: ${g.worktrees}`}`,
    ...(!g.recent ? ['- recent branches: only listed at session end'] : g.recent.length ? ['- branches committed in last 6 h:', ...g.recent.map((r) => `  - ${r}`)] : ['- no branch committed in last 6 h']),
    `## Agents: ${running.length} possibly still running (incl. from before earlier /clears)`,
    ...running.slice(-15).map((l) => `- RUNNING? ${safe(l.desc)} [${l.type}] launched ${l.ts ? pht(new Date(l.ts)) : '?'}${l.agentId ? ' id ' + l.agentId : ''}`),
    '## Active loops (they survive /clear and die when the claude process ends)',
    ...((s.loops ?? []).length ? (s.loops ?? []).map((l) => `- ${l.kind === 'cron' ? `cron "${l.cron}" job ${l.id}` : l.cron}, launched ${l.ts ? pht(new Date(l.ts)) : '?'}, ${CUT.test(l.prompt) ? 'prompt (CUT, full text unknown)' : 'full prompt'}:\n~~~~\n${redact(l.prompt)}\n~~~~`) : ['- none']),
    'After /clear: CronList; recreate a missing loop with the same cron and prompt, never two.',
    ...(prevFile ? ['Loops and agents of the claude process before this one died with it; its last handoff: auto-handoff-prev.md'] : []),
    '## Last user messages (oldest first)', ...s.users.map((u) => `- ${safe(u)}`),
  ];
  return L.join('\n') + '\n';
}

function gather(cwd: string, quick: boolean) {
  const common = git(cwd, ['rev-parse', '--path-format=absolute', '--git-common-dir']);
  const root = common ? dirname(common) : cwd;
  const tip = { branch: git(root, ['rev-parse', '--abbrev-ref', 'HEAD']), head: git(root, ['rev-parse', '--short', 'HEAD']) };
  if (quick) return tip; // the two lists take seconds here (hundreds of worktrees, thousands of branches)
  const since = Date.now() / 1000 - 6 * 3600; // selftest-slow-ok: wall clock only picks the 6 h git window, never asserted
  const recent = git(root, ['for-each-ref', '--sort=-committerdate', '--format=%(refname:short) %(objectname:short) %(committerdate:unix)', 'refs/heads'])
    .split('\n').map((l) => l.split(' ')).filter((p) => p.length === 3 && Number(p[2]) > since).slice(0, 12).map((p) => `${p[0]} ${p[1]}`);
  return { ...tip, worktrees: git(root, ['worktree', 'list']).split('\n').filter(Boolean).length, recent };
}

/** Stop and SessionEnd: update the saved state and auto-handoff.md. */
export async function save(inp: any, now = new Date()) {
  const tp = inp.transcript_path;
  if (inp.agent_id || typeof tp !== 'string' || !existsSync(tp) || basename(dirname(tp)) !== MAIN_SLUG) return;
  const memDir = join(dirname(tp), 'memory');
  const [md, prevMd, stateFile] = ['auto-handoff.md', 'auto-handoff-prev.md', 'auto-handoff-state.json'].map((f) => join(memDir, f));
  const prev = loadState(stateFile);
  const owner = claim(prev, String(inp.session_id ?? basename(tp, '.jsonl')), join(dirname(tp), '..', '..', 'sessions'));
  if (!owner) return;
  const s = settle(await scan(tp, prev), inp, now);
  mkdirSync(memDir, { recursive: true });
  // A new process starts with empty live lists, so keep what the dead one had.
  if (prev && prev.owner.pid !== owner.pid && prev.agents.length + prev.loops.length && existsSync(md)) copyFileSync(md, prevMd);
  const state: State = { owner, at: s.at ?? '', agents: s.launches.map((l) => ({ ...l, desc: safe(l.desc) })), loops: (s.loops ?? []).map((l) => ({ ...l, prompt: redact(l.prompt) })) };
  replaceFile(stateFile, JSON.stringify(state, null, 1));
  replaceFile(md, render(s, gather(inp.cwd || process.cwd(), inp.hook_event_name === 'Stop'), now, existsSync(prevMd)));
}

export function newestReadFirst(memDir: string): string {
  try {
    const m = /^- \[[^\]]*\]\(([^)]+)\)[^\n]*READ FIRST/m.exec(readFileSync(join(memDir, 'MEMORY.md'), 'utf8'));
    return m ? m[1] : '';
  } catch { return ''; }
}

export function startContext(memDir: string): string {
  const rf = newestReadFirst(memDir);
  return [
    'Session was cleared. Before anything else, read these memory files (do not dump them to the user):',
    `1. ${join(memDir, 'auto-handoff.md')} (mechanical: running agents, last user messages, git)`,
    rf ? `2. ${join(memDir, rf)} (newest READ-FIRST handoff)` : '2. the newest READ FIRST handoff listed in MEMORY.md',
    'Then read STATUS.md. Running agents listed there may have finished; verify before acting.',
  ].join('\n');
}

async function selfCheck() {
  const d = mkdtempSync(join(tmpdir(), 'ah-'));
  try {
    const A = (id: string, desc: string) => JSON.stringify({ type: 'assistant', timestamp: '2026-12-17T01:00:00Z', message: { content: [{ type: 'tool_use', id, name: 'Agent', input: { description: desc, subagent_type: 'general-purpose' } }] } });
    const R = (id: string, ag: string) => JSON.stringify({ type: 'user', message: { content: [{ type: 'tool_result', tool_use_id: id, content: [{ type: 'text', text: `Async agent launched\nagentId: ${ag} (x)` }] }] } });
    const N = (id: string, ag: string, st: string) => JSON.stringify({ type: 'user', message: { content: `<task-notification>\n<task-id>${ag}</task-id>\n<tool-use-id>${id}</tool-use-id>\n<status>${st}</status>\n</task-notification>` } });
    const U = (t: string) => JSON.stringify({ type: 'user', message: { content: t } });
    const lines = [U('first msg'), A('t1', 'finished one'), R('t1', 'aaa'), A('t2', 'still running'), R('t2', 'bbb'), N('t1', 'aaa', 'completed'),
      U('my token is ghp_abcdefghijklmnop'), U('<system-reminder>x</system-reminder>'), 'garbage{', ...Array.from({ length: 12 }, (_, i) => U('m' + i))];
    const f = join(d, 't.jsonl');
    writeFileSync(f, lines.join('\n'));
    const s = await scan(f);
    assert.equal(s.launches.length, 2);
    assert.deepEqual(s.launches.map((l) => l.done), [true, false]);
    assert.equal(s.users.length, 10);
    assert.equal(s.users[9], 'm11');
    const out = render({ ...s, users: ['my token is ghp_abc', 'ok'] }, { branch: 'master', head: 'abc', worktrees: 3, recent: ['b 123'] }, new Date('2026-12-17T00:00:00Z'));
    assert.match(out, /type: project/);
    assert.match(out, /2026-12-17 08:00 PHT/);
    assert.match(out, /RUNNING\? still running/);
    assert.doesNotMatch(out, /finished one \[/);
    assert.doesNotMatch(out, /ghp_/);
    assert.ok(out.split('\n').length <= 80);
    writeFileSync(join(d, 'MEMORY.md'), '## Start here\n- [a](a.md) — plain\n- [HANDOFF x](h-x.md) — READ FIRST: y\n');
    assert.equal(newestReadFirst(d), 'h-x.md');
    assert.ok(startContext(d).split('\n').length <= 5);
    // Active loops: active kept, deleted dropped, failed delete kept, non-recurring ignored, wakeup stopped, none, secret scrubbed.
    const CC = (id: string, cron: string, prompt: string, rec = true) => JSON.stringify({ type: 'assistant', timestamp: '2026-12-19T12:01:00Z', message: { content: [{ type: 'tool_use', id, name: 'CronCreate', input: { cron, prompt, recurring: rec } }] } });
    const CR = (id: string, text: string, err = false) => JSON.stringify({ type: 'user', message: { content: [{ type: 'tool_result', tool_use_id: id, content: text, ...(err ? { is_error: true } : {}) }] } });
    const CD = (id: string, job: string) => JSON.stringify({ type: 'assistant', message: { content: [{ type: 'tool_use', id, name: 'CronDelete', input: { id: job } }] } });
    const W = (id: string, input: object) => JSON.stringify({ type: 'assistant', timestamp: '2026-12-19T12:05:00Z', message: { content: [{ type: 'tool_use', id, name: 'ScheduleWakeup', input }] } });
    const loopsOf = async (ls: string[]) => { writeFileSync(f, ls.join('\n')); return (await scan(f)).loops ?? []; };
    const full = 'do the triage cycle\nline two ' + 'x'.repeat(300); // mutant: truncating the prompt fails the endsWith check
    let lp = await loopsOf([CC('c1', '*/30 * * * *', full), CR('c1', 'Scheduled recurring job 44b6c331 (Every 30 minutes).')]);
    assert.equal(lp.length, 1); assert.equal(lp[0].id, '44b6c331'); assert.equal(lp[0].cron, '*/30 * * * *'); assert.equal(lp[0].prompt, full);
    const rl = render({ launches: [], users: [], loops: lp }, { branch: 'm', head: 'a', worktrees: 1, recent: [] }, new Date('2026-12-19T12:10:00Z'));
    assert.match(rl, /## Active loops/); assert.match(rl, /job 44b6c331, launched 2026-12-19 20:01 PHT/); assert.ok(rl.includes('x'.repeat(300)));
    assert.match(rl, /After \/clear: CronList; recreate a missing loop with the same cron and prompt, never two\./);
    lp = await loopsOf([CC('c1', '* * * * *', 'p'), CR('c1', 'Scheduled recurring job aaa1'), CD('d1', 'aaa1'), CR('d1', 'Cancelled job aaa1.')]);
    assert.equal(lp.length, 0); // mutant: ignoring CronDelete leaves a dead loop listed
    lp = await loopsOf([CC('c1', '* * * * *', 'p'), CR('c1', 'Scheduled recurring job aaa1'), CD('d1', 'aaa1'), CR('d1', 'No such job', true)]);
    assert.equal(lp.length, 1); // mutant: treating any CronDelete as success hides a live loop
    lp = await loopsOf([CC('c1', '* * * * *', 'once', false), CR('c1', 'Scheduled one-shot task zzz')]);
    assert.equal(lp.length, 0); // mutant: dropping the recurring check lists one-shots
    lp = await loopsOf([W('w1', { delaySeconds: 600, prompt: 'first' }), W('w2', { delaySeconds: 300, prompt: 'second' })]);
    assert.deepEqual(lp.map((l) => l.prompt), ['second']); // mutant: keeping the first wakeup call
    lp = await loopsOf([W('w1', { delaySeconds: 600, prompt: 'first' }), W('w2', { stop: true })]);
    assert.equal(lp.length, 0); // mutant: ignoring stop:true
    assert.match(render({ launches: [], users: [], loops: [] }, { branch: 'm', head: 'a', worktrees: 1, recent: [] }), /Active loops[^\n]*\n- none\n/);
    lp = await loopsOf([CC('c1', '* * * * *', 'use ghp_abcdefghijklmnop'), CR('c1', 'Scheduled recurring job bbb2')]);
    assert.doesNotMatch(render({ launches: [], users: [], loops: lp }, { branch: 'm', head: 'a', worktrees: 1, recent: [] }), /ghp_/); // mutant: skipping safe() on the prompt
    assert.equal(redact('check token use; password: hunter2 now'), 'check token use; [secret removed] now'); // mutant: safe() here loses the whole prompt

    // Carry-over across sessions, through save() in a temp ~/.claude.
    const proj = join(d, 'projects', MAIN_SLUG); const mem = join(proj, 'memory'); const sess = join(d, 'sessions');
    mkdirSync(proj, { recursive: true }); mkdirSync(sess);
    const at = (min: number, l: string) => JSON.stringify({ ...JSON.parse(l), timestamp: new Date(Date.UTC(2026, 11, 20, 1, min)).toISOString() });
    const now = new Date('2026-12-20T03:00:00Z');
    const proc = (pid: number, sessionId: string, more = {}) => writeFileSync(join(sess, pid + '.json'), JSON.stringify({ pid, sessionId, kind: 'interactive', entrypoint: 'cli', ...more }));
    const tpOf = (sid: string) => join(proj, sid + '.jsonl');
    const run = (ev: string, sid: string, ls: string[] | null, more: object = {}) => {
      if (ls) writeFileSync(tpOf(sid), ls.join('\n'));
      return save({ hook_event_name: ev, session_id: sid, transcript_path: tpOf(sid), cwd: d, ...more }, now);
    };
    const st = () => loadState(join(mem, 'auto-handoff-state.json'))!;
    const mdText = () => readFileSync(join(mem, 'auto-handoff.md'), 'utf8');
    const ids = () => [st().agents.map((l) => l.agentId).join(), st().loops.map((l) => l.id).join()];
    const me = process.pid; // a pid that is alive
    const long = 'cycle\n' + 'y'.repeat(1500) + ' END';
    const cut = long.slice(0, 1000) + '… [+510 chars]';
    const task = (id: string) => ({ id, type: 'subagent', status: 'running', description: 'live ' + id, agent_type: 'Explore' });
    const cron = (id: string, prompt = cut) => ({ id, schedule: '*/30 * * * *', recurring: true, prompt });

    proc(me, 's1');
    const t1 = [at(1, CC('c1', '*/30 * * * *', long)), at(1, CR('c1', 'Scheduled recurring job loopa')), at(2, CC('c2', '5 * * * *', 'second')), at(2, CR('c2', 'Scheduled recurring job loopb')),
      at(3, A('t1', 'long one')), at(3, R('t1', 'aga')), at(4, A('t2', 'short one')), at(4, R('t2', 'agb')), at(5, A('t3', 'refused')), at(5, CR('t3', 'hook error', true))];
    await run('SessionEnd', 's1', t1);
    assert.deepEqual(ids(), ['aga,agb', 'loopa,loopb']);
    // Second transcript, no live lists: agb finishes mid-turn (queue-operation only), loopb is deleted.
    proc(me, 's2');
    const done = JSON.parse(N('t2', 'agb', 'completed')).message.content;
    await run('SessionEnd', 's2', [at(11, U('hi')), at(12, JSON.stringify({ type: 'queue-operation', operation: 'enqueue', content: done })), at(13, CD('d1', 'loopb')), at(13, CR('d1', 'Cancelled job loopb.'))]);
    assert.deepEqual(ids(), ['aga', 'loopa']); // mutant: no seed loses both; ignoring queue-operation keeps agb
    // Third transcript: loop made two transcripts ago, agent outlived two clears, live prompt is cut.
    proc(me, 's3');
    await run('Stop', 's3', [at(21, U('hello'))], { background_tasks: [task('aga'), task('agx'), { id: 'sh', type: 'shell', status: 'running' }], session_crons: [cron('loopa'), cron('loopu')] });
    assert.deepEqual(ids(), ['aga,agx', 'loopa,loopu']);
    assert.equal(st().loops[0].prompt, long); // mutant: taking the live copy keeps 1,000 characters
    assert.ok(mdText().includes(long)); assert.match(mdText(), /long one/); assert.match(mdText(), /CUT, full text unknown/); assert.match(mdText(), /survive \/clear/);
    const before = () => readFileSync(join(mem, 'auto-handoff-state.json'), 'utf8') + mdText();
    let b4 = before();
    // Missing or malformed live lists keep the guess.
    for (const bad of [{}, { background_tasks: null, session_crons: 'x' }, { background_tasks: [null], session_crons: [{ id: 5 }] }]) {
      await run('Stop', 's3', null, bad); assert.equal(before(), b4);
    }
    await save({}); await save({ hook_event_name: 'Stop', transcript_path: 7 }); assert.equal(before(), b4);
    // A subagent, "claude -p" and a second terminal must not write.
    const none = { background_tasks: [], session_crons: [] };
    await run('Stop', 's3', null, { ...none, agent_id: 'aga' }); assert.equal(before(), b4);
    proc(process.ppid, 'other'); await run('Stop', 'other', [at(30, U('o'))], none); assert.equal(before(), b4); // mutant: no owner check
    proc(99999999, 's3'); proc(me, 'other'); // swap pids: owner pid is me, alive, now shown as another session
    rmSync(join(sess, process.ppid + '.json'));
    proc(process.ppid, 'third'); await run('SessionEnd', 'third', [at(31, U('o'))]); assert.equal(before(), b4);
    rmSync(join(sess, me + '.json')); // owner process gone
    proc(process.ppid, 'third', { entrypoint: 'sdk-cli' }); await run('Stop', 'third', null, none); assert.equal(before(), b4); // "claude -p" never takes over
    await run('Stop', 'unlisted', [at(32, U('o'))], none); assert.equal(before(), b4);
    // A live list closes agents and loops, and a rescan of the same transcript does not bring them back.
    const t3 = [at(21, U('hello')), at(22, A('t4', 'brief')), at(22, R('t4', 'agd')), at(23, CC('c3', '9 * * * *', 'expired')), at(23, CR('c3', 'Scheduled recurring job loope'))];
    await run('Stop', 's3', t3, { background_tasks: [], session_crons: [cron('loopa')] });
    assert.deepEqual(ids(), ['', 'loopa']);
    await run('SessionEnd', 's3', null); assert.deepEqual(ids(), ['', 'loopa']); // mutant: ignoring prev.at revives agd and loope
    // A new interactive process takes over from a dead one and keeps the old handoff.
    b4 = mdText();
    proc(process.ppid, 's4'); await run('Stop', 's4', [at(41, U('new'))], none);
    assert.deepEqual(ids(), ['', '']); assert.equal(readFileSync(join(mem, 'auto-handoff-prev.md'), 'utf8'), b4); assert.match(mdText(), /auto-handoff-prev\.md/);
    console.log('auto-handoff self-check ok');
  } finally { rmSync(d, { recursive: true, force: true }); }
}

async function main() {
  if (process.argv.includes('--self-check')) return selfCheck();
  let inp: any = {};
  try { inp = JSON.parse(readFileSync(0, 'utf8')); } catch { return; }
  const ev = inp.hook_event_name;
  const tp: string = inp.transcript_path ?? '';
  const memDir = tp ? join(dirname(tp), 'memory') : '';
  if (ev === 'SessionStart') {
    if (inp.source !== 'clear' || !tp || basename(dirname(tp)) !== MAIN_SLUG) return;
    process.stdout.write(JSON.stringify({ hookSpecificOutput: { hookEventName: 'SessionStart', additionalContext: startContext(memDir) } }));
  } else if (ev === 'SessionEnd' || ev === 'Stop') await save(inp);
}

// Hook-only entry: importing this file (tests) must not read stdin.
if (process.argv[1] && basename(process.argv[1]) === 'auto-handoff.ts') {
  main().catch((e) => {
    if (process.argv.includes('--self-check')) { console.error(e); process.exit(1); } // only the hook run hides errors
    if (process.env.AH_DEBUG) console.error(e);
  }).finally(() => process.exit(0));
}
