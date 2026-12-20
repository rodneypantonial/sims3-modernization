// Stop + SessionEnd + SessionStart hook: mechanical handoff for the main session (Rodney 2026-12-17). Hooks cannot make the model write, so on
// Stop and SessionEnd (any reason, incl. "clear") this streams the transcript JSONL and overwrites memory/auto-handoff.md with: Agent launches and
// which have no finished task-notification yet, the last ~10 user messages (200 chars), git branch/HEAD, worktree count, branches
// committed in the last 6 h. On SessionStart source "clear" it prints a <=5 line additionalContext pointing at that file plus the
// newest READ-FIRST handoff memory; on any start, one more line if the saved handoff belongs to another claude process. Never blocks or fails: every error is swallowed, exit 0.
// Open agents and loops (full prompts) are carried across /clears by id in memory/auto-handoff-state.json. Stop's live background_tasks and
// session_crons win over the transcript. Loops of a process that ended stay listed as NOT RUNNING
// until recreated, deleted or expired. Only the owning claude process writes: not a subagent, "claude -p" or a second terminal.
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
// Prompts and messages stay readable: only the secret values are cut from them, not the whole text.
const MARK = '[secret removed]';
const PASS = String.raw`(?:db|database|user|admin|root|sql|mysql|mariadb|pg|postgres|mongo|redis|smtp|mail|email|ftp|ssh|ldap|proxy|login|auth)[_-]?pass`; // a bare "pass" is mostly a test count
const KEY = String.raw`(?:token|secrets?|passw(?:or)?ds?|passphrase|pwd|\b${PASS}|(?:api|access|private|account)[ _-]?key)(?:[_-]?(?:access|key|value))*`;
const VALUE = String.raw`(?:\\?"(?:\\.|[^"\\\n])*"?|\\?'(?:\\.|[^'\\\n])*'?|\S+)`; // a quote that never closes runs to the end of the line
const FORMATS = [ // known by their look alone
  /gh[pousr]_\w+|github_pat_\w+|\bsk-[\w-]{8,}|\bxox[a-z]-[\w-]{8,}|\bxapp-[\w-]{8,}|hooks\.slack\.com\/services\/\S+/gi,
  /\bgl(?:pat|rt|dt|cbt|ptt|ft|soat|oas|agent|imt|ffct)-[\w-]{16,}|\bnpm_[a-z0-9]{30,}|\beyJ[\w-]{8,}\.[\w-]+(?:\.[\w-]*)?/gi,
  /\b(?:AKIA|ASIA)[0-9A-Z]{8,}|\b[srp]k_(?:live|test)_\w{8,}|\bAIza[\w-]{20,}|\bhf_[A-Za-z0-9]{16,}|\bSG\.[\w-]{10,}\.[\w-]{10,}/g,
  /-----BEGIN[\s\S]*?(?:-----END[^-]*-----|$)/gi, // no END: the key was cut off, so the rest is key
];
const KEYED = new RegExp([
  String.raw`(?<key>(?:--[\w-]{0,40}?)?(?:authorization|tokens|${KEY}))(?<sep>["'\\*]*\s*[:=]{1,2}>?\s*\**(?:\\?["']?(?:basic|bearer|token|digest)\s+)?|\s+(?:(?:is|was)(?:\s+now)?:?\s+)?)(?<val>${VALUE})`,
  String.raw`\b(?<scheme>basic|bearer)\s+(?<cred>\S+)`,
].join('|'), 'gi');
// $VAR, ${VAR}, $env:VAR, %VAR%, $(command), <placeholder>, our own mark. What follows a delimiter is checked on its own.
const REF = /^(?:\$\(|\$\{\{|\$(?:env:)?[a-z_]\w*(?![^&,;|\]}"'`\\@])|\$\{(?:env:)?\w+(?:\}(?![^&,;|\]}"'`\\@])|:?\?)|%\w+%(?![^&,;|\]}"'`\\@])|<[\w -]+>|\[secret(?: removed\])?)/i;
const WORD = /^(?:none|null|nil|undefined|true|false|yes|no|a|an|the|to|and|or|for|from|in|on|at|as|if|when|with|not|never|now|only|still|also|flag|option|string|set|unset|stored|read|used|needed|required|optional|missing|wrong|invalid|valid|expired|empty|correct|gone|ok|unchanged|same|hidden|redacted|removed|todo|auth)$/i;

/** Looks random. In prose only this counts, so "the password is hunter2" stays: no rule tells it from "the token is rc1219b". */
function opaque(v: string): boolean {
  if (v.length < 8 || /\.\w{1,4}$/.test(v)) return false; // file name
  const n = (re: RegExp) => (v.match(re) ?? []).length;
  if (!v.includes('/') && n(/\d/g) > 1 && /[a-z]/.test(v) && /[A-Z]/.test(v) && !/^[A-Z][a-z]{2,}\d+/.test(v)) return true;
  if (v.length < 16 || !/^[\w+/=.~-]+$/.test(v)) return false;
  return (n(/[a-z][A-Z]/g) > 2 && /\d|[A-Z]{2}|=$/.test(v)) || (n(/\d/g) > 3 && !/(?:^|[-_/.])[a-z]{3,}(?=[-_/.]|$)/.test(v));
}

/** Is the value after this key a literal secret, not a reference or an ordinary word? */
function isSecret(key: string, sep: string, raw: string, after: string): boolean {
  const v = raw.slice(0, 1000).replace(/^[\\"'`(*]+/, '').replace(/[\\"'`)*.,;:!?]{1,20}$/, '');
  if (!/[a-z0-9]/i.test(v) || REF.test(v)) return false;
  const random = v.split(/\s+/).some(opaque);
  if (/tokens$/i.test(key) || /\n/.test(sep) || /\b(?:is|was)\b/i.test(sep)) return random;
  const flag = !/[:=]/.test(sep);
  if (flag && !key.startsWith('--')) return random && /^pass/i.test(key);
  if (WORD.test(v) || (/pwd$/i.test(key) && /^(?:[/~.]|[a-z]:[\\/])/i.test(v))) return false; // pwd is also a folder
  if (sep.includes('=') || /^\\?["']/.test(raw)) return true;
  if (/^[a-z]+(?:[-'’/._][a-z]+)*$/i.test(v)) { // words: a value only when nothing but the next option follows, else prose
    return !/s$/i.test(key) && !/^[A-Z]+(?:_[A-Z]+)+$/.test(v) && (/["']$/.test(raw) || /^[^\S\n]*(?:\n|$)/.test(after) || (flag && /^\s+[-|&;]/.test(after)));
  }
  return !/^\d{1,3}$/.test(v);
}
const literal = (v: string) => { const t = v.replace(/^[\\"']+/, ''); return !!t && !REF.test(t) && !WORD.test(t); };
const CUT = /(…|\.\.\.) ?\[\+\d+ chars\]\s*$/; // Claude Code caps prompts in hook input at 1,000 characters
const DONE = /^(completed|failed|killed|cancelled|stopped|error)$/i;

export type Launch = { id: string; desc: string; type: string; ts: string; agentId?: string; done: boolean };
export type Loop = { kind: 'cron' | 'wakeup'; once?: boolean; cron: string; id: string; ts: string; prompt: string };
/** A loop that died with its claude process and that no later session has recreated yet. */
export type Lost = Loop & { from: { pid?: number; at: string } };
/** `made`: every loop created, also when gone again; `dropped`: job ids given to CronDelete, also when it failed (a lost loop has no job). */
export type Scan = { launches: Launch[]; users: string[]; loops?: Loop[]; at?: string; made?: Loop[]; dropped?: string[]; lost?: Lost[] };
/** `replaced`: pid of the dead process whose handoff is in auto-handoff-prev.md (0 = unknown); kept only while this owner lives. */
export type Owner = { session: string; pid?: number; procStart?: string; replaced?: number };
/** Open agents and loops as of transcript time `at`. */
export type State = { owner: Owner; at: string; agents: Launch[]; loops: Loop[]; lost?: Lost[] };

export const redact = (s: string) => {
  const tail = CUT.exec(s)?.[0] ?? ''; // an open quote must not swallow the mark that says the prompt is cut
  let t = s.slice(0, s.length - tail.length);
  for (const re of FORMATS) t = t.replace(re, MARK);
  t = t.replace(/(?<=:\/\/)(?:[^\s\/@]*:([^\s\/]*)|[^\s\/@:]+)(?=@)/g, (m, pw) => ((pw === undefined ? opaque(m) : literal(pw)) ? MARK : m)); // scheme://user:password@host, scheme://token@host
  let out = ''; let from = 0;
  KEYED.lastIndex = 0;
  for (let m; (m = KEYED.exec(t));) {
    const g = m.groups!; const end = KEYED.lastIndex;
    if (g.key ? isSecret(g.key, g.sep, g.val, t.slice(end, end + 40)) : opaque(g.cred)) { out += t.slice(from, m.index) + MARK; from = end; }
    else KEYED.lastIndex = m.index + (g.key ?? g.scheme).length; // what was read as its value may hold a key itself
  }
  t = out + t.slice(from);
  // curl -u user:password, mysql -p<password>, Cookie: name=value
  t = t.replace(/(\bcurl\b[^\n|;&]{0,400}?\s(?:-[a-zA-Z]*u\s*|--user[ =]\s*)["']?[^\s:"']*:)([^\s"']+)/g, (m, pre, v) => (literal(v) ? pre + MARK : m));
  t = t.replace(/(\b(?:mysql|mariadb)[\w-]*\b[^\n|;&]{0,400}?\s-p)(?!\d+:\d)("[^"\n]*"?|'[^'\n]*'?|[^\s"']+)/g, (m, pre, v) => (literal(v) ? pre + MARK : m));
  t = t.replace(/(?:\bcookie["'\\]*\s*:|--cookie[ =])\s*["']?[^\s=;"']+=[^\s;"']*(?:;\s*[^\s=;"']+=[^\s;"']*)*/gi, (m) => m.replace(/(?<==)[^\s;"']+/g, (v) => (literal(v) ? MARK : v)));
  return t + tail;
};
const clean = (s: string, n: number) => redact(s).replace(/\s+/g, ' ').trim().slice(0, n); // redact first: half a secret no longer matches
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
  const crons = new Map<string, Loop>(); // CronCreate tool_use id -> call awaiting its result
  const jobs = new Map<string, Loop>((prev?.loops ?? []).filter((l) => l.kind === 'cron').map((l) => [l.id, l])); // job id -> live job
  const dels = new Map<string, string>(); // CronDelete tool_use id -> job id
  const made: Loop[] = []; const dropped: string[] = [];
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
      for (const b of c) if (b?.type === 'tool_use' && b.name === 'CronCreate') {
        crons.set(b.id, { kind: 'cron', cron: String(b.input.cron ?? ''), id: '', ts: o.timestamp ?? '', prompt: String(b.input.prompt ?? '') });
      } else if (b?.type === 'tool_use' && b.name === 'CronDelete' && !old) { dels.set(b.id, String(b.input?.id ?? '')); dropped.push(String(b.input?.id ?? '')); }
      else if (b?.type === 'tool_use' && b.name === 'ScheduleWakeup' && !old) {
        if (b.input?.stop === true) wake = null;
        else if (b.input?.prompt) made.push(wake = { kind: 'wakeup', cron: `wakeup ${b.input.delaySeconds ?? '?'}s`, id: '', ts: o.timestamp ?? '', prompt: String(b.input.prompt) });
      } else if (b?.type === 'tool_use' && b.name === 'Agent' && !old && !byId.has(b.id)) {
        const l: Launch = { id: b.id, desc: clean(String(b.input?.description ?? ''), 80), type: String(b.input?.subagent_type ?? 'general-purpose'), ts: o.timestamp ?? '', done: false };
        byId.set(b.id, l);
      }
    } else if ((o.type === 'user' && !o.isMeta) || (o.type === 'queue-operation' && o.operation === 'enqueue')) {
      if (Array.isArray(c)) for (const b of c) if (b?.type === 'tool_result' && (crons.has(b.tool_use_id) || dels.has(b.tool_use_id))) {
        const txt = typeof b.content === 'string' ? b.content : JSON.stringify(b.content ?? '');
        const cr = crons.get(b.tool_use_id);
        const m = /Scheduled (?:recurring job|(one-shot) task) (\w+)/.exec(txt); // the result, not the input, tells the kind: recurring is optional and defaults to true
        if (cr && m && !b.is_error && (!old || jobs.has(m[2]))) {
          jobs.set(m[2], { ...cr, id: m[2], ...(m[1] ? { once: true } : {}) });
          if (!old) made.push(jobs.get(m[2])!);
        }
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
        if (u) { users.push(u); if (users.length > 10) users.shift(); }
      }
    }
  }
  return { launches: [...byId.values()], users: users.map((u) => clean(u, 200)), loops: [...jobs.values(), ...(wake ? [wake] : [])], at, made, dropped };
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
    // ScheduleWakeup does not report its job id: a saved wakeup is the live one-shot that no CronCreate made.
    const wake = loops.find((l) => l.kind === 'wakeup');
    const unknown = crons.filter((c) => c.recurring === false && !loops.some((l) => l.id === c.id));
    const wakeJob = wake && (unknown.find((c) => c.prompt === wake.prompt) ?? unknown[0]);
    loops = loops.filter((l) => (l.kind === 'cron' ? crons.some((c) => c.id === l.id) : !!wakeJob));
    for (const c of crons) if (c !== wakeJob && !loops.some((l) => l.id === c.id)) {
      loops.push({ kind: 'cron', ...(c.recurring === false ? { once: true } : {}), cron: String(c.schedule ?? ''), id: c.id, ts: '', prompt: String(c.prompt ?? '') });
    }
  }
  return { ...s, launches, loops };
}

/** Would this cron line have fired in (from, to]? Local time, like Claude Code. */
function firedBetween(cron: string, from: number, to: number): boolean {
  const f = cron.trim().split(/\s+/);
  if (f.length !== 5) return false;
  const hit = (field: string, n: number) => field.split(',').some((p) => {
    const m = /^(?:\*|(\d+)(?:-(\d+))?)(?:\/(\d+))?$/.exec(p);
    const lo = Number(m?.[1] ?? 0); const hi = Number(m?.[2] ?? (m?.[1] && !m[3] ? lo : 99));
    return !!m && n >= lo && n <= hi && (n - lo) % Number(m[3] ?? 1) === 0;
  });
  for (let t = (Math.floor(from / 60e3) + 1) * 60e3; t <= to; t += 60e3) {
    const d = new Date(t); const [dom, dow] = [hit(f[2], d.getDate()), hit(f[4], d.getDay()) || hit(f[4], d.getDay() || 7)];
    if (hit(f[0], d.getMinutes()) && hit(f[1], d.getHours()) && hit(f[3], d.getMonth() + 1) && (f[2] !== '*' && f[4] !== '*' ? dom || dow : dom && dow)) return true;
  }
  return false;
}

/** The lost loops that still have to be recreated: not recreated since, not dropped with CronDelete, not expired. */
function stillLost(lost: Lost[], s: Scan, now: Date): Lost[] {
  const back = [...(s.loops ?? []), ...(s.made ?? [])];
  const text = (l: Loop) => redact(l.prompt).replace(CUT, '');
  const same = (a: Loop, b: Loop) => { const [x, y] = [text(a), text(b)]; return x === y || (CUT.test(b.prompt) && !!y && x.startsWith(y)) || (CUT.test(a.prompt) && !!x && y.startsWith(x)); };
  return lost.filter((l) => {
    if (s.dropped?.includes(l.id)) return false;
    // The same prompt on another schedule counts, unless that one replaces another lost loop.
    if (back.some((b) => (b.id && b.id === l.id) || (same(l, b) && (b.cron === l.cron || !lost.some((o) => o !== l && o.cron === b.cron && same(o, b)))))) return false;
    if (now.getTime() - Date.parse(l.ts || l.from.at) > 30 * 24 * 3600e3) return false; // Claude Code drops a recurring job after 30 days
    return !(l.once && firedBetween(l.cron, Date.parse(l.from.at), now.getTime()));
  });
}

type Env = Record<string, string | undefined>;
const sdk = (entrypoint: unknown) => /^sdk/.test(String(entrypoint ?? '')); // "claude -p" and the Agent SDK

/** ~/.claude/sessions/<pid>.json: one per running claude process, with its current session id. */
function processes(sessionsDir: string): any[] {
  const all: any[] = [];
  try {
    for (const f of readdirSync(sessionsDir)) if (f.endsWith('.json')) {
      try { all.push(JSON.parse(readFileSync(join(sessionsDir, f), 'utf8'))); } catch { /* half-written */ }
    }
  } catch { /* no folder */ }
  return all;
}

/** Start time of a running process as Claude Code writes it in procStart (Windows file time); '' when unknown, then only the pid counts. */
function osStart(pid: number): string {
  if (process.platform !== 'win32') return '';
  try {
    return execFileSync('powershell.exe', ['-NoProfile', '-NonInteractive', '-Command', `(Get-Process -Id ${Number(pid)}).StartTime.ToFileTimeUtc()`], { encoding: 'utf8', timeout: 3000, windowsHide: true, stdio: ['ignore', 'pipe', 'ignore'] }).trim();
  } catch { return ''; }
}
const differ = (a?: string, b?: string) => !!a && !!b && a !== b; // an unknown start time never counts as another process
const sameProcess = (a: Owner, b: Owner) => a.pid === b.pid && !differ(a.procStart, b.procStart);

/** The saved owner is another claude process that still runs. */
function otherOwner(prev: State | null, pid: number | undefined, all: any[]): boolean {
  const own = prev?.owner.pid;
  const entry = all.find((e) => e?.pid === own);
  if (!own || own === pid || !entry || differ(prev.owner.procStart, entry.procStart)) return false;
  try { process.kill(own, 0); } catch { return false; }
  return !prev.owner.procStart || !differ(prev.owner.procStart, osStart(own)); // a crash leaves the session file; Windows gives the pid to any program
}

/** Owner to save as, or null when this session must not write. Claude Code gives hooks its pid and entrypoint; "claude -p --resume" shares the main session's id. */
export function claim(prev: State | null, session: string, sessionsDir: string, env: Env): Owner | null {
  const all = processes(sessionsDir);
  const envPid = Number(env.CLAUDE_PID) || undefined;
  const me = all.find((e) => (envPid ? e?.pid === envPid : e?.sessionId === session));
  if (sdk(env.CLAUDE_CODE_ENTRYPOINT) || (me && (me.kind !== 'interactive' || sdk(me.entrypoint)))) return null;
  const same = prev?.owner.session === session;
  const pid = envPid ?? me?.pid ?? (same ? prev?.owner.pid : undefined);
  if (otherOwner(prev, pid, all)) return null;
  if (prev && !same && !me && !(pid && prev.owner.pid === pid)) return null;
  const procStart = me?.procStart ?? (prev && prev.owner.pid === pid ? prev.owner.procStart : undefined);
  return { session, pid, ...(procStart ? { procStart: String(procStart) } : {}) };
}

export function loadState(file: string): State | null {
  try {
    const s = JSON.parse(readFileSync(file, 'utf8'));
    return typeof s?.owner?.session === 'string' && typeof s.at === 'string' && Array.isArray(s.agents) && Array.isArray(s.loops) ? s : null;
  } catch { return null; }
}

function replaceFile(file: string, text: string) {
  const tmp = `${file}.${process.pid}.tmp`; // two hooks may save at once
  try { writeFileSync(tmp, text); renameSync(tmp, file); } catch (e) { rmSync(tmp, { force: true }); throw e; }
}

function git(cwd: string, args: string[]): string {
  try { return execFileSync('git', args, { cwd, encoding: 'utf8', timeout: 4000, stdio: ['ignore', 'pipe', 'ignore'] }).trim(); } catch { return ''; }
}

function loopText(l: Loop, before = '', after = ''): string {
  const prompt = redact(l.prompt);
  const label = prompt.includes(MARK) ? 'prompt ALTERED (a secret was removed): do not recreate as is, get the original from CronList or the user' : CUT.test(prompt) ? 'prompt (CUT, full text unknown)' : 'full prompt';
  return `- ${before}${l.once ? 'one-shot ' : ''}${l.kind === 'cron' ? `cron "${l.cron}"` : l.cron}${l.id ? ` job ${l.id}` : ''}, launched ${l.ts ? pht(new Date(l.ts)) : '?'}${after}, ${label}:\n~~~~\n${prompt}\n~~~~`;
}

export function render(s: Scan, g: { branch: string; head: string; worktrees?: number; recent?: string[] }, now = new Date(), owner?: Owner): string {
  const running = s.launches.filter((l) => !l.done);
  const L = [
    '---', 'name: auto-handoff', 'description: mechanical handoff written at the last turn or session end (agents, last user messages, git); read after /clear', 'type: project', '---',
    `# Auto handoff (${pht(now)})`,
    'Mechanical, not verified: written by .claude/hooks/auto-handoff.ts from the transcript. Check git/queues before acting.',
    `## Git (main checkout)`, `- branch ${g.branch || '?'} @ ${g.head || '?'}${g.worktrees === undefined ? '' : `; worktrees: ${g.worktrees}`}`,
    ...(!g.recent ? ['- recent branches: only listed at session end'] : g.recent.length ? ['- branches committed in last 6 h:', ...g.recent.map((r) => `  - ${r}`)] : ['- no branch committed in last 6 h']),
    `## Agents: ${running.length} possibly still running (incl. from before earlier /clears)`,
    ...running.slice(-15).map((l) => `- RUNNING? ${redact(l.desc)} [${l.type}] launched ${l.ts ? pht(new Date(l.ts)) : '?'}${l.agentId ? ' id ' + l.agentId : ''}`),
    '## Active loops (they survive /clear and die when the claude process ends)',
    ...((s.loops ?? []).length ? (s.loops ?? []).map((l) => loopText(l)) : ['- none']),
    'After /clear: CronList; recreate a missing loop with the same cron and prompt, never two. A one-shot (recurring: false) only if its time has not passed. An ALTERED or CUT prompt never as is.',
    ...(s.lost?.length ? ['## Loops of ended claude processes, not recreated yet', 'Recreate each with CronCreate unless CronList shows it. The user stopped it: CronDelete its job id (the error is expected); that removes it here.', ...s.lost.map((l) => loopText(l, `NOT RUNNING: `, `, last seen in claude process ${l.from.pid ?? '?'} at ${l.from.at ? pht(new Date(l.from.at)) : '?'}`))] : []),
    ...(owner?.replaced === undefined ? [] : [`Only for claude process ${owner.pid ?? '?'}: the process before it (pid ${owner.replaced || '?'}) took its agents down with it; its last handoff: auto-handoff-prev.md`]),
    '## Last user messages (oldest first)', ...s.users.map((u) => `- ${redact(u)}`),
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
export async function save(inp: any, now = new Date(), env: Env = process.env) {
  const tp = inp.transcript_path;
  if (inp.agent_id || typeof tp !== 'string' || !existsSync(tp) || basename(dirname(tp)) !== MAIN_SLUG) return;
  const memDir = join(dirname(tp), 'memory');
  const [md, prevMd, stateFile] = ['auto-handoff.md', 'auto-handoff-prev.md', 'auto-handoff-state.json'].map((f) => join(memDir, f));
  const prev = loadState(stateFile);
  const owner = claim(prev, String(inp.session_id ?? basename(tp, '.jsonl')), join(dirname(tp), '..', '..', 'sessions'), env);
  if (!owner) return;
  const takeover = !!prev && !sameProcess(prev.owner, owner);
  let lost = Array.isArray(prev?.lost) ? prev.lost : [];
  if (prev && takeover) {
    // Loops die with their process. Read the end of its transcript too: it may hold changes after the last save.
    const oldTp = join(dirname(tp), basename(prev.owner.session) + '.jsonl');
    const last: Scan = oldTp !== tp && existsSync(oldTp) ? await scan(oldTp, prev) : { launches: [], users: [], loops: prev.loops, at: prev.at };
    const from = { pid: prev.owner.pid, at: last.at || now.toISOString() };
    lost = [...stillLost(lost, last, now), ...(last.loops ?? []).map((l, i) => ({ ...l, id: l.id || `wakeup-${Date.parse(from.at).toString(36)}${i}`, from }))];
  }
  // Lost jobs are scanned too: a resumed session may get its own back, and a live copy has a cut prompt.
  const s = settle(await scan(tp, prev && { ...prev, loops: [...(takeover ? [] : prev.loops), ...lost.filter((l) => l.kind === 'cron').map(({ from, ...l }) => l)] }), inp, now);
  if (!liveList(inp.session_crons)) s.loops = s.loops?.filter((l) => !lost.some((x) => x.id === l.id));
  s.lost = stillLost(lost, s, now);
  mkdirSync(memDir, { recursive: true });
  // A new process starts with empty live lists, so keep what the dead one had.
  if (prev && !takeover) owner.replaced = prev.owner.replaced;
  else if (prev && prev.agents.length + prev.loops.length && existsSync(md)) {
    copyFileSync(md, prevMd);
    owner.replaced = prev.owner.pid ?? 0;
  }
  const state: State = { owner, at: s.at ?? '', agents: s.launches.map((l) => ({ ...l, desc: redact(l.desc) })), loops: (s.loops ?? []).map((l) => ({ ...l, prompt: redact(l.prompt) })), lost: s.lost.map((l) => ({ ...l, prompt: redact(l.prompt) })) };
  replaceFile(stateFile, JSON.stringify(state, null, 1));
  replaceFile(md, render(s, gather(inp.cwd || process.cwd(), inp.hook_event_name === 'Stop'), now, owner));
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

/** SessionStart text: where the handoff is (after /clear) and, after any start, whether the saved one is this process's own. */
export function startText(inp: any, env: Env): string {
  const tp = inp.transcript_path;
  if (typeof tp !== 'string' || basename(dirname(tp)) !== MAIN_SLUG || sdk(env.CLAUDE_CODE_ENTRYPOINT)) return '';
  const memDir = join(dirname(tp), 'memory');
  const prev = loadState(join(memDir, 'auto-handoff-state.json'));
  const pid = Number(env.CLAUDE_PID) || undefined;
  const out = inp.source === 'clear' ? [startContext(memDir)] : [];
  const all = processes(join(dirname(tp), '..', '..', 'sessions'));
  if (prev && pid && otherOwner(prev, pid, all)) {
    out.push(`NOT THE HANDOFF OWNER: auto-handoff.md belongs to another running claude process (pid ${prev.owner.pid}, session ${prev.owner.session}). Loops and agents of this session are not saved there: check CronList and ListAgents, record them in a handoff yourself, and tell the user.`);
  } else if (prev && pid && !sameProcess(prev.owner, { session: '', pid, procStart: all.find((e) => e?.pid === pid)?.procStart }) && (prev.owner.replaced !== undefined || prev.lost?.length)) {
    out.push('auto-handoff.md is from a claude process that has ended. Ignore its pointer to auto-handoff-prev.md: that file is older still. Loops that were never recreated are in auto-handoff.md.');
  }
  return out.join('\n');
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
    // Active loops: active kept, deleted dropped, failed delete kept, one-shot marked, wakeup stopped, none, secret scrubbed.
    const CC = (id: string, cron: string, prompt: string, rec: boolean | undefined = true) => JSON.stringify({ type: 'assistant', timestamp: '2026-12-19T12:01:00Z', message: { content: [{ type: 'tool_use', id, name: 'CronCreate', input: { cron, prompt, recurring: rec } }] } });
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
    assert.deepEqual(lp.map((l) => [l.id, l.once]), [['zzz', true]]); // mutant: one-shots ignored, or listed as loops
    assert.match(render({ launches: [], users: [], loops: lp }, { branch: 'm', head: 'a' }), /- one-shot cron "\* \* \* \* \*" job zzz/);
    const noField = JSON.parse(CC('c1', '7 * * * *', 'default')); delete noField.message.content[0].input.recurring;
    lp = await loopsOf([JSON.stringify(noField), CR('c1', 'Scheduled recurring job ddd4')]);
    assert.deepEqual(lp.map((l) => [l.prompt, l.once]), [['default', undefined]]); // mutant: recurring === true
    lp = await loopsOf([W('w1', { delaySeconds: 600, prompt: 'first' }), W('w2', { delaySeconds: 300, prompt: 'second' })]);
    assert.deepEqual(lp.map((l) => l.prompt), ['second']); // mutant: keeping the first wakeup call
    lp = await loopsOf([W('w1', { delaySeconds: 600, prompt: 'first' }), W('w2', { stop: true })]);
    assert.equal(lp.length, 0); // mutant: ignoring stop:true
    assert.match(render({ launches: [], users: [], loops: [] }, { branch: 'm', head: 'a', worktrees: 1, recent: [] }), /Active loops[^\n]*\n- none\n/);
    lp = await loopsOf([CC('c1', '* * * * *', 'use ghp_abcdefghijklmnop'), CR('c1', 'Scheduled recurring job bbb2')]);
    assert.doesNotMatch(render({ launches: [], users: [], loops: lp }, { branch: 'm', head: 'a', worktrees: 1, recent: [] }), /ghp_/); // mutant: skipping redact() on the prompt
    assert.equal(redact('check token use; password: hunter2 now'), 'check token use; [secret removed] now'); // mutant: dropping the whole line
    // Fake secrets are joined at run time so that no token-shaped literal is in this file.
    const X = ['Zq7', 'hunter', 'Kp2'].join('');
    const b64 = Buffer.from('user:' + X).toString('base64');
    const pem = (end: string) => ['-----BEGIN', ' PRIVATE KEY-----\n', X, '\n', end].join('');
    const END = ['-----END', ' PRIVATE KEY-----'].join('');
    const jwt = ['ey' + 'J' + X + X, 'ey' + 'J' + X, X].join('.');
    for (const v of [`aws_secret_access_key = ${X}`, `secretKey: ${X}`, `{"clientSecret":"${X}"}`, `the password is ${X}`, `run --token ${X}`, `--api-key "a ${X}"`,
      `Authorization: Basic ${b64}`, `Authorization: Basic ${X}`, `"Authorization": "Bearer ${X}"`, `curl Basic ${b64}`, `https://user:${X}@host/p`, `redis://:${X}@host`,
      `password: "a b ${X}"`, `password: 'a b ${X}'`, `password: "a b ${X}`, `{\\"password\\": \\"a b ${X}\\"}`, `API key: ${X}`, ['xo' + 'xb', '12345678', X].join('-'),
      ['gl' + 'pat', X + X].join('-'), ['np' + 'm', (X + X + X).slice(0, 36)].join('_'), jwt, pem(END), pem('')]) {
      const got = redact(`before ${v} \nafter`);
      assert.ok(!got.includes(X) && !got.includes(b64) && got.startsWith('before '), got.replaceAll(X, '<X>'));
      if (v !== pem('')) assert.ok(got.endsWith('after'), got);
      assert.equal(redact(got), got); // saved text is redacted again on every save
    }
    for (const v of ['use fewer tokens per agent', 'max_tokens: 4096, --max-tokens 4096', 'Token discipline: one task', 'the token is expired', 'pass it with --token or not', 'docker login --password-stdin host',
      'basic auth, bearer auth', 'http://localhost:8080/@vite and git@github.com:o/r', 'ssh://git@github.com/o/r', 'no secrets in the diff', 'key: value']) assert.equal(redact(v), v);
    assert.match(redact(`password: "a b ${X}… [+510 chars]`), /^\[secret removed\]… \[\+510 chars\]$/);
    const t0 = performance.now(); redact('a-'.repeat(200000)); redact('token '.repeat(50000)); redact('eyJ'.repeat(100000)); // selftest-slow-ok: catches quadratic matching only
    assert.ok(performance.now() - t0 < 3000);
    // User messages: redacted in place, before the 200-character cut.
    writeFileSync(f, [U(`curl -H "Authorization: Basic ${b64}" https://u:${X}@h/x please`), U('z'.repeat(185) + ` password: "a b ${X}"`), U('fewer tokens per agent'), U('z'.repeat(175) + ' ' + ['np' + 'm', X + X + X].join('_'))].join('\n'));
    const us = (await scan(f)).users;
    assert.ok(!us.join().includes(b64.slice(0, 6)) && !us.join().includes(X) && !/"a/.test(us[1])); assert.match(us[0], /^curl .* please$/);
    assert.match(render({ launches: [], users: us }, { branch: 'm', head: 'a' }), /- fewer tokens per agent\n/);

    // Carry-over across sessions, through save() in a temp ~/.claude.
    const proj = join(d, 'projects', MAIN_SLUG); const mem = join(proj, 'memory'); const sess = join(d, 'sessions');
    mkdirSync(proj, { recursive: true }); mkdirSync(sess);
    const at = (min: number, l: string) => JSON.stringify({ ...JSON.parse(l), timestamp: new Date(Date.UTC(2026, 11, 20, 1, min)).toISOString() });
    const now = new Date('2026-12-20T03:00:00Z');
    const proc = (pid: number, sessionId: string, more = {}) => writeFileSync(join(sess, pid + '.json'), JSON.stringify({ pid, sessionId, kind: 'interactive', entrypoint: 'cli', ...more }));
    const tpOf = (sid: string) => join(proj, sid + '.jsonl');
    const run = (ev: string, sid: string, ls: string[] | null, more: object = {}, env: Env = {}) => {
      if (ls) writeFileSync(tpOf(sid), ls.join('\n'));
      return save({ hook_event_name: ev, session_id: sid, transcript_path: tpOf(sid), cwd: d, ...more }, now, env);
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
    // "claude -p --resume <main id>" shares the owner's session id; so does a second terminal that resumes it.
    const asEnv = (pid: number, entry = 'cli'): Env => ({ CLAUDE_PID: String(pid), CLAUDE_CODE_ENTRYPOINT: entry });
    proc(me, 's3');
    await run('Stop', 's3', null, none, asEnv(process.ppid, 'sdk-cli')); assert.equal(before(), b4); // mutant: same-id shortcut first
    proc(process.ppid, 's3'); await run('Stop', 's3', null, none, asEnv(process.ppid)); assert.equal(before(), b4);
    // A session that is not the owner is told so at its start; the owner and "claude -p" are not.
    const start = (source: string, env: Env) => startText({ source, transcript_path: tpOf('s3') }, env);
    for (const src of ['startup', 'resume', 'clear']) assert.match(start(src, asEnv(process.ppid)), new RegExp(`NOT THE HANDOFF OWNER.*pid ${me}, session s3`));
    assert.equal(start('resume', asEnv(me)), ''); assert.equal(start('resume', asEnv(process.ppid, 'sdk-cli')), ''); assert.doesNotMatch(start('clear', asEnv(me)), /NOT THE/);
    assert.equal(before(), b4);
    rmSync(join(sess, me + '.json')); rmSync(join(sess, process.ppid + '.json'));
    // A live list closes agents and loops, and a rescan of the same transcript does not bring them back.
    const t3 = [at(21, U('hello')), at(22, A('t4', 'brief')), at(22, R('t4', 'agd')), at(23, CC('c3', '9 * * * *', 'expired')), at(23, CR('c3', 'Scheduled recurring job loope'))];
    await run('Stop', 's3', t3, { background_tasks: [], session_crons: [cron('loopa')] });
    assert.deepEqual(ids(), ['', 'loopa']);
    await run('SessionEnd', 's3', null); assert.deepEqual(ids(), ['', 'loopa']); // mutant: ignoring prev.at revives agd and loope
    // A new interactive process takes over from a dead one and keeps the old handoff.
    b4 = mdText();
    proc(process.ppid, 's4'); await run('Stop', 's4', [at(41, U('new'))], none);
    assert.deepEqual(ids(), ['', '']); assert.equal(readFileSync(join(mem, 'auto-handoff-prev.md'), 'utf8'), b4); assert.match(mdText(), /auto-handoff-prev\.md/);
    await run('Stop', 's4', null, none); assert.match(mdText(), /auto-handoff-prev\.md/); // still the same process
    // One-shots: saved with their time; an unrelated one does not keep a fired wakeup listed.
    const once = (id: string, prompt = 'p') => ({ id, schedule: '47 16 20 12 *', recurring: false, prompt });
    const t4 = [at(42, CC('c4', '47 16 20 12 *', 'remind', false)), at(42, CR('c4', 'Scheduled one-shot task shota (x)')), at(43, W('w4', { delaySeconds: 600, prompt: 'wake me' }))];
    await run('Stop', 's4', t4, { background_tasks: [], session_crons: [once('shota', 'remind'), once('shotw', 'wake me'), once('shotx', 'other')] });
    assert.deepEqual(st().loops.map((l) => [l.kind, l.id, !!l.once, l.prompt]), [['cron', 'shota', true, 'remind'], ['wakeup', '', false, 'wake me'], ['cron', 'shotx', true, 'other']]);
    assert.match(mdText(), /- one-shot cron "47 16 20 12 \*" job shota/);
    await run('Stop', 's4', null, { background_tasks: [], session_crons: [once('shota', 'remind')] });
    assert.deepEqual(st().loops.map((l) => l.id), ['shota']); // mutant: any live one-shot keeps the wakeup
    // The pointer to the replaced process is for the next process only.
    await run('Stop', 's4', null, none);
    proc(99999999, 's5'); rmSync(join(sess, process.ppid + '.json'));
    assert.match(start('startup', asEnv(99999999)), /Ignore its pointer to auto-handoff-prev/);
    await run('Stop', 's5', [at(51, U('third process'))], none, asEnv(99999999));
    assert.equal(st().owner.session, 's5'); assert.ok(existsSync(join(mem, 'auto-handoff-prev.md'))); assert.doesNotMatch(mdText(), /auto-handoff-prev/); // mutant: pointer whenever the file exists
    // Another hook's temp file is in the way: each process uses its own.
    mkdirSync(join(mem, 'auto-handoff.md.tmp')); mkdirSync(join(mem, 'auto-handoff-state.json.tmp'));
    await run('Stop', 's5', [at(52, U('own temp name'))], none, asEnv(99999999)); assert.match(mdText(), /own temp name/);
    assert.deepEqual(readdirSync(mem).filter((n) => n.includes(`.${me}.`)), []);
    // Review findings 12-20: every case runs, so one broken fix is reported by name.
    const tip = { branch: 'm', head: 'a' };
    const C = ['Qx4', 'fake', 'Vb9'].join(''); const digits = '0123456789'.repeat(3);
    const loop = (prompt: string): Loop => ({ kind: 'cron', cron: '* * * * *', id: 'j', ts: '', prompt });
    const local = (t: Date) => [t.getMinutes(), t.getHours(), t.getDate(), t.getMonth() + 1, '*'].join(' ');
    const cases: Record<string, () => void | Promise<void>> = {
      '1 references and prose stay': () => {
        for (const v of ['GH_TOKEN="$PERSONAL_GITHUB_TOKEN" gh pr comment 3', 'x --token $TOKEN', 'x --token "${TOKEN}" y', 'the token is loaded from env', 'secrets: none', 'Secrets: never print them', 'Token: see docs',
          'GH_TOKEN=$(gh auth token) gh pr list', '$env:GH_TOKEN = $env:PERSONAL_TOKEN; gh', 'set TOKEN=%GH_TOKEN%', 'password: ${DB_PASSWORD}', 'curl -H "Authorization: Bearer $TOKEN" https://h/x', '{"token":"${TOKEN}"}',
          'TOKEN: ${{ secrets.GH_TOKEN }}', 'curl "https://h/?token=$T&page=2"', 'git push https://x-access-token:${GH_TOKEN}@github.com/o/r', 'curl -u "$USER:$PASS" https://h', 'curl -u bob https://h', 'mysql -u root -p"$DB_PASS" db', 'mysql -P3306 -p db',
          'DB_PASS=$PW', 'PASS=12 FAIL=0, first_pass=true', 'cd x; pwd=/c/Users/bob', 'Cookie: session=$SESSION', 'the cookie: see docs', 'https://rodney@host/x', 'my password manager, the password is now required', 'the password is Argon2id-hashed', 'the token is in TS3W.exe',
          'global-only-performance-patch', 'pass --token explicitly in each call', 'token == null', 'GH_TOKEN=\nrun the loop', 'the basic infrastructure-as-code setup', 'tokens: cache-read/cache-write split', 'hf_hub_download']) {
          assert.equal(redact(v), v);
          assert.match(render({ launches: [], users: [], loops: [loop(v)] }, tip), /full prompt:/);
        }
      },
      '1 altered loop is labelled': () => {
        const r = render({ launches: [], users: [], loops: [loop('GH_TOKEN=' + X + ' gh pr list')] }, tip);
        assert.match(r, /ALTERED.*do not recreate as is/i); assert.doesNotMatch(r, /full prompt:/);
      },
      '2 token formats and key=value': () => {
        for (const v of [['sk', 'live', C + C].join('_'), 'AI' + 'za' + C + digits, 'hf' + '_' + C + C, ['S' + 'G', C + C, C + C].join('.'), 'AccountKey=' + C + '==;x', 'DB_PASS=' + C, 'DB_PASS=swordfish', 'MYSQL_PWD=' + C, 'pwd=' + C, 'pwd=swordfish',
          'curl -s -u bob:' + C + ' https://h', 'curl -ubob:' + C, 'curl --user "bob:' + C + '" https://h', 'mysql -u root -p' + C + ' db', "mysqldump -p'" + C + "' db", 'https://' + C + '@host/x', 'Cookie: session=' + C, 'curl --cookie "a=$A; session=' + C + '"',
          'my password ' + C, 'password is now ' + C, 'password: swordfish', 'password=swordfish', 'x --password swordfish -v', 'GH_TOKEN="$A-' + C + '"', 'TOKEN=${A:-' + C + '}', 'TOKEN=$T&password=' + C]) {
          const got = redact(v + '\nafter');
          assert.ok(!got.includes(C), got.replaceAll(C, '<C>')); assert.doesNotMatch(got, /swordfish/);
          assert.match(got, /\[secret removed\][^]*\nafter$/); assert.equal(redact(got), got);
        }
      },
      '3 unrestored loops are carried': async () => {
        const A = 4111111, B = 4222222, D = 4333333; // no such processes
        const reset = () => { for (const dir of [mem, sess]) rmSync(dir, { recursive: true, force: true }); mkdirSync(sess); };
        const make = (id: string, job: string, min: number, prompt: string) => [at(min, CC(id, '*/30 * * * *', prompt)), at(min, CR(id, 'Scheduled recurring job ' + job))];
        const del = (min: number, job: string) => [at(min, CD('x' + min, job)), at(min, CR('x' + min, 'No such job', true))];
        const go = (pid: number, sid: string, ls: string[], crons?: object[]) => run(crons ? 'Stop' : 'SessionEnd', sid, ls, crons ? { session_crons: crons } : {}, asEnv(pid));
        const died = async () => { reset(); await go(A, 'la', [...make('a1', 'ja', 1, long), ...make('a2', 'jb', 2, 'other')], [cron('ja'), cron('jb')]); };
        const q = (min: number) => at(min, U('one question'));
        const CARRIED = /NOT RUNNING[^\n]*job ja[^\n]*process 4111111/;
        await died(); proc(B, 'lb'); await go(B, 'lb', [q(10)], []); await go(B, 'lb', [q(10)]);
        proc(D, 'lc'); await go(D, 'lc', [q(20)], []);
        assert.match(mdText(), CARRIED); assert.equal(mdText().split(long).length, 2); assert.deepEqual(ids(), ['', '']); // carried, once, not as running
        assert.match(start('startup', asEnv(A)), /never recreated/);
        // Recreated (new id): gone; the other one, stopped by CronDelete, too. Neither comes back for the next process.
        const t5 = [q(20), ...make('a3', 'jn', 21, long), ...del(22, 'jb')];
        await go(D, 'lc', t5, [cron('jn')]);
        assert.deepEqual(ids(), ['', 'jn']); assert.doesNotMatch(mdText(), /NOT RUNNING/);
        await go(D, 'lc', [...t5, at(23, CD('x', 'jn')), at(23, CR('x', 'Cancelled job jn.'))], []);
        proc(A, 'ld'); await go(A, 'ld', [q(30)], []); assert.doesNotMatch(mdText(), /NOT RUNNING/);
        // Recreated and deleted again before the first save.
        await died(); proc(B, 'lb'); await go(B, 'lb', [...make('a3', 'jn', 21, long), at(23, CD('x', 'jn')), at(23, CR('x', 'Cancelled job jn.'))], []); assert.doesNotMatch(mdText(), /job ja/);
        // Only SessionEnd, no live lists: not listed as running.
        await died(); proc(B, 'lb'); await go(B, 'lb', [q(10)]); assert.match(mdText(), CARRIED); assert.deepEqual(ids(), ['', '']);
        // The process restores its own jobs on resume: running again, full prompt kept.
        await go(B, 'lb', [q(10)], [cron('ja'), cron('jb', 'other')]); assert.doesNotMatch(mdText(), /NOT RUNNING/); assert.equal(st().loops.find((l) => l.id === 'ja')!.prompt, long);
        // Stopped or created in the dead session after its last save.
        await died(); writeFileSync(tpOf('la'), [...make('a1', 'ja', 1, long), ...make('a2', 'jb', 2, 'other'), at(4, CD('x4', 'jb')), at(4, CR('x4', 'Cancelled job jb.')), ...make('a5', 'jz', 5, 'late')].join('\n'));
        proc(B, 'lb'); await go(B, 'lb', [q(10)], []); assert.doesNotMatch(mdText(), /job jb/); assert.match(mdText(), CARRIED); assert.match(mdText(), /NOT RUNNING[^\n]*job jz/);
        // Expired: a one-shot whose time passed, a loop older than 30 days. A wakeup loop is carried.
        reset(); const utc = (h: number) => new Date(Date.UTC(2026, 11, 20, h, 30));
        const one = (id: string, w: Date) => [at(1, CC('o' + id, local(w), 'p ' + id, false)), at(1, CR('o' + id, 'Scheduled one-shot task ' + id))];
        const ancient = JSON.stringify({ ...JSON.parse(CC('old', '1 * * * *', 'ancient')), timestamp: '2026-11-01T00:00:00Z' });
        await go(A, 'la', [ancient, at(1, CR('old', 'Scheduled recurring job jold')), ...one('past', utc(2)), ...one('next', utc(4)), at(2, W('w', { delaySeconds: 600, prompt: 'wake loop' }))]);
        assert.deepEqual(ids(), ['', 'jold,past,next,']);
        proc(B, 'lb'); await go(B, 'lb', [q(10)], []);
        assert.doesNotMatch(mdText(), /job (past|jold)/); assert.match(mdText(), /NOT RUNNING[^\n]*job next/); assert.match(mdText(), /NOT RUNNING[^\n]*wakeup/);
        const wid = /job (wakeup-\w+)/.exec(mdText())![1];
        await go(B, 'lb', [q(10), ...del(11, wid)], []); assert.doesNotMatch(mdText(), /wake loop/); assert.match(mdText(), /job next/);
      },
      '4 owner pid reused': async () => {
        const other = process.ppid; // alive, but not a claude process started at "1"
        const owned = async (saved: string | undefined, listed: string | undefined) => {
          for (const dir of [mem, sess]) rmSync(dir, { recursive: true, force: true });
          mkdirSync(sess); proc(other, 'pa', { procStart: saved }); await run('Stop', 'pa', [at(1, U('a'))], none, asEnv(other));
          proc(other, 'pb', { procStart: listed }); proc(me, 'pc'); await run('Stop', 'pc', [at(2, U('b'))], none, asEnv(me));
          return st().owner.session;
        };
        const real = osStart(other) || undefined;
        assert.equal(await owned(real ?? '5', '7'), 'pc'); // another claude process has the pid now
        if (real) assert.equal(await owned('1', '1'), 'pc'); // stale session file: the pid is some other program
        assert.equal(await owned(real, real), 'pa'); // the real owner still holds it
        assert.equal(await owned(undefined, undefined), 'pa'); // unknown start: pid only
        await run('Stop', 'pa', [at(3, U('real'))], none, asEnv(other)); assert.match(mdText(), /- real\n/); // and the real session saves
        rmSync(join(sess, other + '.json')); await run('Stop', 'pa', [at(4, U('unlisted'))], none, asEnv(other)); assert.match(mdText(), /- unlisted\n/);
      },
    };
    const broken: string[] = [];
    for (const [name, check] of Object.entries(cases)) try { await check(); } catch (e: any) { broken.push(name + ': ' + String(e?.message).slice(0, 300)); }
    assert.deepEqual(broken, []);
    console.log('auto-handoff self-check ok');
  } finally { rmSync(d, { recursive: true, force: true }); }
}

async function main() {
  if (process.argv.includes('--self-check')) return selfCheck();
  let inp: any = {};
  try { inp = JSON.parse(readFileSync(0, 'utf8')); } catch { return; }
  const ev = inp.hook_event_name;
  if (ev === 'SessionStart') {
    const additionalContext = startText(inp, process.env);
    if (additionalContext) process.stdout.write(JSON.stringify({ hookSpecificOutput: { hookEventName: 'SessionStart', additionalContext } }));
  } else if (ev === 'SessionEnd' || ev === 'Stop') await save(inp);
}

// Hook-only entry: importing this file (tests) must not read stdin.
if (process.argv[1] && basename(process.argv[1]) === 'auto-handoff.ts') {
  main().catch((e) => {
    if (process.argv.includes('--self-check')) { console.error(e); process.exit(1); } // only the hook run hides errors
    if (process.env.AH_DEBUG) console.error(e);
  }).finally(() => process.exit(0));
}
