// PreToolUse hook (AGENTS.md Token discipline (7), Rodney 2026-12-13): agents must not read game logs by hand (one triage cost ~120k tokens).
// Refuses Read / Grep content mode / Bash / PowerShell / ctx_* that read a log file; allows the repo's scripts, count and
// files_with_matches greps, writing logs, and commands that only name a log path (git add, ls, mv). Patterns: tools/harness/log-guard.config.json.
// Needs a log line? `node tools/harness/log-request.ts ask ...`; only Rodney approves (typed with `!`, this hook refuses approve/deny for everyone).
// Decision is deny (not "ask"): a background agent has nobody to answer an ask prompt and bypass-permissions mode skips it [not verified here, so not relied on].
// Off per machine: file .claude/log-guard-off in the main checkout (gitignored; the Lenovo) or env LOG_GUARD_OFF=1.
// Fail open: a hook error allows with one stderr line.   node .claude/hooks/log-read-guard.ts --self-check
import { strict as assert } from 'node:assert';
import { existsSync, readFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { execFileSync } from 'node:child_process';

type Input = { agent_id?: string; agent_type?: string; cwd?: string; tool_name?: string; tool_input?: Record<string, any> };
type Cfg = { dropPatterns?: string[]; logPatterns: string[]; allowPaths: string[]; guardedDirs: string[]; allowScripts: string[] };
type Grant = { file: string; lines: number; agent: string; expires: string };
type Ctx = { cfg: Cfg; grants: Grant[]; now: Date; mut?: Set<string> };
type Verdict = { allow: true; updatedInput?: Record<string, any> } | { allow: false; reason: string };

export const REASON = 'log-guard: no raw log reads (Rodney 2026-12-13). Use `node tools/harness/status.ts|verdict.ts|triage-diff.ts <queue>` or `log-lines.ts --job J --match RE` (max 40 lines). If still stuck: `node tools/harness/log-request.ts ask --file F --lines N --why "..." --tried "..."` (only Rodney approves), then take other work or leave it to the Lenovo (PR #3).';
export const APPROVE_REASON = 'log-guard: approve/deny of log requests is for Rodney only; he types `!node tools/harness/log-request.ts approve <id>` himself. Agents: ask, then use other work.';
export const DROP_REASON = 'log-guard: the to-lenovo exchange folder is written only by `node tools/harness/send-to-lenovo.ts --job J --why "..."` (no permission needed) and is never read back here; listing it is fine.';
export const WRONG = ' Wrong refusal? Report it to the main agent; do not use another tool.';
export const STORE_REASON = 'log-guard: probe-out/log-requests is written only by log-request.ts (ask/wait/list).';

const norm = (p: string) => p.replace(/\\/g, '/');
const READERS = new Set('cat head tail sed awk gawk grep egrep fgrep rg ag less more type bat strings xxd od hexdump jq cut sort uniq tr nl tac diff comm zcat base64 get-content gc select-string sls import-csv perl ruby'.split(' '));
const RUNNERS = new Set('node python python3 py deno bun tsx ts-node npx powershell pwsh'.split(' '));
const COPIERS = new Set('cp mv copy move copy-item move-item cpi mi ren rename'.split(' '));
const LISTERS = new Set('ls dir stat wc du find test get-childitem gci'.split(' '));
const WRAPPERS = new Set(['timeout', 'rtk', 'proxy', 'sudo', 'command', 'nohup', 'time', 'env', 'exec']);
// A loop that names a guarded path and reads inside its body: the body segment alone carries no path (PowerShell foreach / ForEach-Object, shell for / while).
const LOOP_READ = /(ForEach-Object|\bforeach\b|%)\s*[({][\s\S]*\b(Get-Content|gc|cat|type|Select-String|sls|ReadAll\w*)\b|\b(for|while)\b[\s\S]*\bdo\b[\s\S]*\b(cat|head|tail|sed|awk|grep|rg|less|more)\b/i;
const CODE_READ = /readFile|createReadStream|\bopen\s*\(|read_text|readlines|ReadAll|ReadLines|Get-Content|\b(cat|grep|head|tail|sed|awk|rg)\b/;

export function loadCfg(file = resolve(import.meta.dirname, '../../tools/harness/log-guard.config.json')): Cfg { return JSON.parse(readFileSync(file, 'utf8')); }
const rx = (l: string[]) => l.map(s => new RegExp(s, 'i'));

// Quote-aware split into segments (unquoted | || && ; newline) and words.
export function segments(cmd: string, naive = false): string[] {
  if (naive) return cmd.split(/\|\||&&|[|;\n]/);
  const out: string[] = []; let cur = '', q = '';
  for (let i = 0; i < cmd.length; i++) {
    const c = cmd[i];
    if (q) { cur += c; if (c === q) q = ''; continue; }
    if (c === '"' || c === "'") { q = c; cur += c; continue; }
    if (c === '|' || c === ';' || c === '\n' || (c === '&' && cmd[i + 1] === '&')) { out.push(cur); cur = ''; if (c === '&' || (c === '|' && cmd[i + 1] === '|')) i++; continue; }
    cur += c;
  }
  out.push(cur); return out;
}
export function expandBraces(g: string): string[] {
  const m = /\{([^{}]*)\}/.exec(g); if (!m) return g ? [g] : [];
  return m[1].split(',').flatMap(a => expandBraces(g.slice(0, m.index) + a + g.slice(m.index + m[0].length)));
}
export function words(seg: string): string[] { return (seg.match(/"[^"]*"|'[^']*'|\S+/g) ?? []).map(w => w.replace(/^["']|["']$/g, '')); }
const tokens = (t: string) => norm(t).split(/[\s"'`=,;()|<>&{}]+/).filter(Boolean);

export function decide(input: Input, ctx: Ctx): Verdict {
  const { cfg, mut } = ctx, logR = rx(cfg.logPatterns), allowR = rx(cfg.allowPaths), dirR = rx(cfg.guardedDirs), scrR = rx(cfg.allowScripts), dropR = rx(cfg.dropPatterns ?? []);
  const isDrop = (t: string) => dropR.some(r => r.test(norm(t)));
  const ti = input.tool_input ?? {}, tool = input.tool_name ?? '', me = input.agent_id ?? 'main';
  const isLog = (t: string) => { const n = norm(t).replace(/\*/g, 'x'); return (!mut?.has('dropfirst') && isDrop(t)) || !allowR.some(r => r.test(n)) && logR.some(r => r.test(n)); };
  const isDir = (t: string) => !allowR.some(r => r.test(norm(t))) && dirR.some(r => r.test(norm(t)));
  const abs = (t: string) => norm(resolve(input.cwd ?? process.cwd(), t)).toLowerCase();
  const grant = (t: string) => mut?.has('grant') ? undefined : ctx.grants.find(g => abs(g.file) === abs(t) && (g.agent === me || g.agent === 'any') && new Date(g.expires) > ctx.now);
  const deny = (reason = REASON): Verdict => ({ allow: false, reason: reason + WRONG });
  const ok: Verdict = { allow: true };

  const bash = (cmd: string): Verdict => {
    if (!mut?.has('approve') && /log-request(\.ts)?["']?\s+(approve|deny)\b/i.test(cmd)) return deny(APPROVE_REASON);
    if (input.agent_id && /log-request(\.ts)?["']?\s+usage\b/i.test(cmd)) return deny(APPROVE_REASON);
    if (/log-requests/i.test(cmd) && !/^\s*(timeout\s+\d+\s+)?node\s+\S*tools\/harness\/log-request\.ts\s+(ask|wait|list)\b/.test(norm(cmd))) return deny(STORE_REASON);
    if (!mut?.has('loop') && LOOP_READ.test(cmd) && tokens(cmd).some(t => isLog(t) || isDir(t))) return deny();
    for (const seg of segments(cmd, mut?.has('quote'))) {
      const w = words(seg); let i = 0;
      while (i < w.length && (/^\w+=/.test(w[i]) || WRAPPERS.has(w[i].toLowerCase()) || /^\d+$/.test(w[i]) || (i > 0 && w[i].startsWith('-') && WRAPPERS.has(w[i - 1].toLowerCase())))) i++;
      const verb = norm(w[i] ?? '').split('/').pop()!.toLowerCase().replace(/\.exe$/, '');
      const text = tokens(seg);
      if (!mut?.has('drop') && text.some(isDrop)) {
        const script = w.slice(i + 1).find(x => !x.startsWith('-') && x !== 'tsx');
        const sender = RUNNERS.has(verb) && !!script && scrR.some(r => r.test(norm(script))) && !/\s-(e|c|p|command)\b|--eval|--print/i.test(' ' + w.slice(i + 1, i + 3).join(' '));
        if (!sender && !LISTERS.has(verb)) return deny(DROP_REASON);
      }
      const logToks = text.filter(isLog), dirToks = text.filter(isDir);
      if (!logToks.length && !dirToks.length) continue;
      if (!mut?.has('script') && RUNNERS.has(verb)) {
        const script = w.slice(i + 1).find(x => !x.startsWith('-') && x !== 'tsx');
        if (script && scrR.some(r => r.test(norm(script))) && !/\s-(e|c|p|command)\b|--eval|--print/i.test(' ' + w.slice(i + 1, i + 3).join(' '))) continue;
        return deny();
      }
      if (!mut?.has('cp') && COPIERS.has(verb)) { const last = w[w.length - 1] ?? ''; const src = norm(logToks[0] ?? '').split('/').pop()!; const dst = norm(last).split('/').pop()!; if (logToks.length && !isLog(last) && /\.\w+$/.test(last) && !(/^(mv|move|move-item|mi|ren|rename)$/.test(verb) && dst.startsWith(src))) return deny(); continue; }
      const nested = /\$\(|`|<\(|xargs|-exec|ForEach|%\s*\{|Get-Content|ReadAll|ReadLines/.test(seg);
      const reads = !mut?.has('reader') && (READERS.has(verb) || (nested && text.some(t => READERS.has(t.toLowerCase()))) || /ReadAll|ReadLines/.test(seg));
      if (!reads) continue;
      const files = logToks.filter(t => !/^-/.test(t));
      if (/^(grep|egrep|fgrep|rg|select-string|sls)$/.test(verb) && !logToks.length && /\s-(l|c|L)\b|--count|--files-with/.test(' ' + seg)) continue; // dir-wide count / file list only
      const n = Number((seg.match(/\s-n\s*(\d+)/) ?? seg.match(/\s-(\d+)\b/) ?? [])[1]);
      if ((verb === 'head' || verb === 'tail') && files.length === 1 && n > 0 && !/-f\b/.test(seg)) { const g = grant(files[0]); if (g && n <= g.lines) continue; }
      return deny();
    }
    return ok;
  };

  if (tool === 'Read') { const p = String(ti.file_path ?? ''); if (!isLog(p)) return ok; const g = grant(p); return g && ti.limit > 0 && ti.limit <= g.lines ? ok : deny(); }
  if (tool === 'Grep') {
    if (mut?.has('grepmode') ? false : (ti.output_mode ?? 'files_with_matches') !== 'content') return ok;
    const p = String(ti.path ?? ''), gl = String(ti.glob ?? '');
    // Cause of the 12-13 false positive: the glob regex matched the DIRECTORY part (mods/ts3fixes/src/...). Now every brace alternative is tested as a file name.
    // A root path without a glob passes: ripgrep skips gitignored probe-out/ts3-runs; a path inside them is caught by isLog/isDir.
    const globLog = expandBraces(gl).some(g => isLog(g) || /\.(log|jsonl|dmp)$/i.test(g) || /[^/]*(ts3native|ts3fixes|ScriptError|crash|hang)[^/]*\.(log|txt|xml|jsonl)$/i.test(g));
    return isLog(p) || isDir(p) || globLog || ti.type === 'log' ? deny() : ok;
  }
  if (tool === 'Write' || tool === 'Edit' || tool === 'NotebookEdit') { const fp = String(ti.file_path ?? ''); return /log-requests/i.test(norm(fp)) ? deny(STORE_REASON) : !mut?.has('drop') && isDrop(fp) ? deny(DROP_REASON) : ok; }
  if (tool === 'Bash' || tool === 'PowerShell') {
    const cmd = String(ti.command ?? ''), v = bash(cmd);
    if (v.allow && input.agent_id && /^\s*node\s+\S*tools\/harness\/log-request\.ts\s+ask\s[^|;&<>`$]*$/.test(norm(cmd)) && !/--agent\b/.test(cmd))
      return { allow: true, updatedInput: { ...ti, command: `${cmd.trim()} --agent ${input.agent_id}` } };
    return v;
  }
  if (/ctx_execute_file$|ctx_index$/.test(tool)) { const p = String(ti.path ?? ''); return isLog(p) ? deny() : ok; }
  if (/ctx_batch_execute$/.test(tool)) { for (const c of ti.commands ?? []) { const v = bash(String(c?.command ?? '')); if (!v.allow) return v; } return ok; }
  if (/ctx_execute$/.test(tool)) { const code = String(ti.code ?? ''); const t = tokens(code); return (t.some(isLog) || t.some(isDir)) && CODE_READ.test(code) ? deny() : ok; }
  return ok;
}

function realCtx(): Ctx {
  const common = execFileSync('git', ['rev-parse', '--path-format=absolute', '--git-common-dir'], { encoding: 'utf8' }).trim();
  const main = resolve(dirname(common));
  return { cfg: loadCfg(), grants: [], now: new Date(), ...{ main } } as Ctx & { main: string };
}

function selfCheck() {
  const cfg = loadCfg(), now = new Date('2026-12-13T05:00:00Z');
  const grants: Grant[] = [{ file: 'C:/r/probe-out/q/j-ts3native.log', lines: 40, agent: 'a1', expires: '2026-12-13T05:30:00Z' }];
  const L = 'C:/r/probe-out/queue/job1-ts3native.log';
  type T = [string, string, any, boolean, string?]; // name, tool, input, expect allow, agent
  const B = (name: string, command: string, allow: boolean, agent = 'a1'): T => [name, 'Bash', { command }, allow, agent];
  const P = (name: string, command: string, allow: boolean): T => [name, 'PowerShell', { command }, allow, 'a1'];
  const table: T[] = [
    ['read ts3native', 'Read', { file_path: L }, false, 'a1'], ['read ScriptError', 'Read', { file_path: 'C:/Users/x/Documents/Electronic Arts/The Sims 3/ScriptError_1.xml' }, false, 'a1'],
    ['read dmp', 'Read', { file_path: 'C:/d/game.dmp' }, false, 'a1'], ['read repro jsonl', 'Read', { file_path: 'C:/r/probe-out/x/repro-1.jsonl' }, false, 'a1'],
    ['read crash report', 'Read', { file_path: 'C:/r/crash-reports/c1.txt' }, false, 'a1'], ['read in worktree', 'Read', { file_path: 'C:/r/.claude/worktrees/w/probe-out/q/a.log' }, false, 'a1'],
    ['read backslash path', 'Read', { file_path: 'C:\\r\\probe-out\\queue\\a.log' }, false, 'main'],
    ['read source ok', 'Read', { file_path: 'C:/r/tools/harness/status.ts' }, true, 'a1'], ['read doc ok', 'Read', { file_path: 'C:/r/docs/index.md' }, true, 'a1'],
    ['read own .claude log ok', 'Read', { file_path: 'C:/r/.claude/build-1213.log' }, true, 'a1'], ['read request store ok', 'Read', { file_path: 'C:/r/probe-out/log-requests/x.json' }, true, 'a1'],
    ['read granted with limit', 'Read', { file_path: 'C:/r/probe-out/q/j-ts3native.log', limit: 30 }, true, 'a1'],
    ['read granted no limit', 'Read', { file_path: 'C:/r/probe-out/q/j-ts3native.log' }, false, 'a1'], ['read granted over limit', 'Read', { file_path: 'C:/r/probe-out/q/j-ts3native.log', limit: 400 }, false, 'a1'],
    ['read granted other agent', 'Read', { file_path: 'C:/r/probe-out/q/j-ts3native.log', limit: 30 }, false, 'a2'],
    ['grep content on log', 'Grep', { pattern: 'ERR', path: L, output_mode: 'content' }, false, 'a1'], ['grep content dir', 'Grep', { pattern: 'ERR', path: 'C:/r/probe-out/queue', output_mode: 'content' }, false, 'a1'],
    ['grep content glob log', 'Grep', { pattern: 'ERR', glob: '*.log', output_mode: 'content' }, false, 'a1'],
    ['grep count log', 'Grep', { pattern: 'ERR', path: L, output_mode: 'count' }, true, 'a1'], ['grep files log', 'Grep', { pattern: 'ERR', path: 'C:/r/probe-out' }, true, 'a1'],
    ['grep content source', 'Grep', { pattern: 'ERR', path: 'C:/r/tools', output_mode: 'content' }, true, 'a1'],
    B('cat log', `cat ${L}`, false), B('head log', `head -50 ${L}`, false), B('tail -f', `tail -f ${L}`, false), B('sed log', `sed -n '1,9p' ${L}`, false), B('awk log', `awk '{print}' ${L}`, false),
    B('grep log', `grep -n ERR ${L}`, false), B('rg log', `rg ERR ${L}`, false), B('rtk grep log', `rtk grep ERR ${L}`, false), B('timeout cat', `timeout 20 cat ${L}`, false),
    B('grep pattern with pipe char', `grep "a|b" ${L}`, false), B('cat pipe head', `cat ${L} | head -5`, false), B('glob cat', `cat probe-out/queue/*ts3native*.log`, false),
    B('cat crash glob', `cat ts3native*.log`, false), B('cat ScriptError', `cat ScriptError_1.xml`, false), B('node -e log', `node -e "console.log(require('fs').readFileSync('${L}','utf8'))"`, false),
    B('python -c log', `python -c "print(open('${L}').read())"`, false), B('node own script log', `node scratch/a.cjs ${L}`, false), B('subshell cat', `echo $(cat ${L})`, false),
    B('xargs cat', `ls ${L} | xargs cat`, true), B('xargs cat same seg', `xargs cat ${L}`, false), B('grep -r dir', `grep -rn ERR probe-out/queue`, false),
    B('cp log to odd name', `cp ${L} /tmp/x/copy.txt`, false), B('cp log keeps name ok', `cp ${L} /tmp/x/job1-ts3native.log`, true), B('cp log to dir ok', `cp ${L} /tmp/x/`, true),
    P('Get-Content log', `Get-Content ${L} -Tail 50`, false), P('gc log', `gc ${L}`, false), P('Select-String log', `Select-String -Path ${L} -Pattern ERR`, false),
    P('ReadAllText', `[IO.File]::ReadAllText('${L}')`, false), P('Get-ChildItem ok', `Get-ChildItem probe-out/queue`, true), P('Get-Content source ok', `Get-Content tools/harness/status.ts`, true),
    B('git add log ok', `git add -f ${L}`, true), B('ls log ok', `ls -la ${L}`, true), B('mv log ok', `mv ${L} ${L}.old`, true), B('wc log ok', `wc -l ${L}`, true), B('rm log ok', `rm ${L}`, true),
    B('git commit msg word head ok', `git commit -m "head of ts3native.log fix"`, true), B('stat log ok', `stat ${L}`, true),
    B('redirect build log ok', `mvn -B package > .claude/build.log 2>&1`, true), B('tail own log ok', `tail -n 20 .claude/build-1213.log`, true),
    B('tail scratch build log ok', `tail -n 20 /tmp/scratch/selftest.log`, true), B('grep source ok', `grep -rn foo tools/harness`, true),
    B('status.ts ok', `node tools/harness/status.ts`, true), B('verdict.ts ok', `node tools/harness/verdict.ts probe-out/queue/q1.jsonl`, true),
    B('triage-diff log arg ok', `node tools/harness/triage-diff.ts ${L}`, true), B('waitfor ok', `timeout 60 node tools/harness/waitfor.ts probe-out/queue/job.log`, true),
    B('log-lines ok', `node tools/harness/log-lines.ts --job job1 --match ERR`, true), B('ask ok', `node tools/harness/log-request.ts ask --file ${L} --lines 40 --why "x" --tried "y"`, true),
    B('script piped to grep ok', `node tools/harness/status.ts | grep -i fail`, true), B('allowed script then cat log', `node tools/harness/status.ts; cat ${L}`, false),
    B('approve agent', `node tools/harness/log-request.ts approve 123`, false), B('deny agent', `node tools/harness/log-request.ts deny 123`, false), B('approve main', `node tools/harness/log-request.ts approve 123`, false, ''),
    B('approve via timeout', `timeout 20 node tools/harness/log-request.ts approve 1`, false), B('approve in chain', `echo hi && node tools/harness/log-request.ts approve 1`, false),
    B('write grant by hand', `echo '{"status":"approved"}' > probe-out/log-requests/x.json`, false), B('node writes store', `node -e "require('fs').writeFileSync('probe-out/log-requests/x.json','{}')"`, false),
    B('usage agent', `node tools/harness/log-request.ts usage 0`, false), B('usage main ok', `node tools/harness/log-request.ts usage 86`, true, ''), B('wait ok', `node tools/harness/log-request.ts wait 123 --minutes 10`, true), B('list ok', `node tools/harness/log-request.ts list`, true),
    B('head granted', `head -n 30 C:/r/probe-out/q/j-ts3native.log`, true), B('head granted too many', `head -n 300 C:/r/probe-out/q/j-ts3native.log`, false), B('tail -f granted', `tail -f C:/r/probe-out/q/j-ts3native.log`, false),
    B('cat granted', `cat C:/r/probe-out/q/j-ts3native.log`, false),
    ['write store file', 'Write', { file_path: 'C:/r/probe-out/log-requests/a.json' }, false, 'a1'], ['write source ok', 'Write', { file_path: 'C:/r/tools/x.ts' }, true, 'a1'],
    ['write log ok', 'Write', { file_path: L }, true, 'a1'],
    ['ctx_execute_file log', 'mcp__plugin_context-mode_context-mode__ctx_execute_file', { path: L, code: 'x', language: 'javascript' }, false, 'a1'],
    ['ctx_execute reads log', 'mcp__plugin_context-mode_context-mode__ctx_execute', { language: 'javascript', code: `console.log(require('fs').readFileSync('${L}','utf8').length)` }, false, 'a1'],
    ['ctx_execute no log ok', 'mcp__plugin_context-mode_context-mode__ctx_execute', { language: 'javascript', code: `console.log(1+1)` }, true, 'a1'],
    ['ctx_batch cat log', 'mcp__plugin_context-mode_context-mode__ctx_batch_execute', { commands: [{ label: 'a', command: `cat ${L}` }], queries: ['q'] }, false, 'a1'],
    ['ctx_batch git ok', 'mcp__plugin_context-mode_context-mode__ctx_batch_execute', { commands: [{ label: 'a', command: 'git status' }] }, true, 'a1'],
    ['grep glob brace non-log (the reported case)', 'Grep', { pattern: 'x', path: 'C:/r/.claude/worktrees/w', output_mode: 'content', glob: '{CHANGELOG.md,mods/ts3fixes/src/Instantiator.cs}' }, true, 'a1'],
    ['grep glob CHANGELOG', 'Grep', { pattern: 'x', path: 'C:/r/.claude/worktrees/w', output_mode: 'content', glob: 'CHANGELOG.md' }, true, 'a1'],
    ['grep glob docs md', 'Grep', { pattern: 'x', path: 'C:/r/.claude/worktrees/w', output_mode: 'content', glob: 'docs/*.md' }, true, 'a1'],
    ['grep glob ts3fixes dir only', 'Grep', { pattern: 'x', path: 'C:/r/.claude/worktrees/w', output_mode: 'content', glob: 'mods/ts3fixes/src/*.cs' }, true, 'a1'],
    ['grep glob brace with a log', 'Grep', { pattern: 'x', path: 'C:/r/.claude/worktrees/w', output_mode: 'content', glob: '{CHANGELOG.md,*.log}' }, false, 'a1'],
    ['grep glob brace ScriptError', 'Grep', { pattern: 'x', path: 'C:/r/.claude/worktrees/w', output_mode: 'content', glob: '{a.cs,ScriptError*.xml}' }, false, 'a1'],
    ['grep glob glob ts3native txt', 'Grep', { pattern: 'x', path: 'C:/r/.claude/worktrees/w', output_mode: 'content', glob: '**/ts3native*.log' }, false, 'a1'],
    ['grep glob glob json csv', 'Grep', { pattern: 'x', path: 'C:/r/.claude/worktrees/w', output_mode: 'content', glob: '*.{json,csv}' }, true, 'a1'],
    ['grep type ts', 'Grep', { pattern: 'x', path: 'C:/r', output_mode: 'content', type: 'ts' }, true, 'a1'], ['grep type cs', 'Grep', { pattern: 'x', path: 'C:/r', output_mode: 'content', type: 'cs' }, true, 'a1'], ['grep type log', 'Grep', { pattern: 'x', path: 'C:/r', output_mode: 'content', type: 'log' }, false, 'a1'],
    ['grep root no glob ok (rg skips ignored logs)', 'Grep', { pattern: 'x', path: 'C:/r', output_mode: 'content' }, true, 'a1'], ['grep in probe-out stays refused', 'Grep', { pattern: 'x', path: 'C:/r/probe-out/q', output_mode: 'content' }, false, 'a1'],
    B('send-to-lenovo job ok', `node tools/harness/send-to-lenovo.ts --job job1 --why "triage by the Lenovo"`, true), B('send-to-lenovo file log ok', `node tools/harness/send-to-lenovo.ts --file ${L} --why "triage by the Lenovo"`, true),
    B('send-to-lenovo timeout ok', `timeout 60 node tools/harness/send-to-lenovo.ts --job job1 --root C:/r/.claude/worktrees/w --why "triage by the Lenovo"`, true),
    B('send-to-lenovo then cat log', `node tools/harness/send-to-lenovo.ts --file ${L} --why "triage by the Lenovo"; cat ${L}`, false), B('node -e copies into drop', `node -e "require('fs').copyFileSync('${L}','C:/ts3-exchange/to-lenovo/x/a.log')"`, false),
    B('cp log to drop', `cp ${L} C:/ts3-exchange/to-lenovo/x/job1-ts3native.log`, false), B('copy log to drop backslash', `copy ${L} C:\\ts3-exchange\\to-lenovo\\x\\job1-ts3native.log`, false), B('cp log to drop dir', `cp ${L} C:/ts3-exchange/to-lenovo/`, false),
    B('cp doc to drop', `cp docs/a.md C:/ts3-exchange/to-lenovo/x/a.md`, false), B('redirect into drop', `echo x > C:/ts3-exchange/to-lenovo/x/a.txt`, false), P('Copy-Item to drop', `Copy-Item ${L} C:/ts3-exchange/to-lenovo/x/`, false),
    B('cat from drop', `cat C:/ts3-exchange/to-lenovo/x/manifest-1.txt`, false), B('head from drop', `head -5 C:/ts3-exchange/to-lenovo/x/a.md`, false), P('Get-Content drop', `Get-Content C:/ts3-exchange/to-lenovo/x/manifest-1.txt`, false),
    B('grep drop', `grep -r why C:/ts3-exchange/to-lenovo`, false), B('node reads drop', `node scratch/a.cjs C:/ts3-exchange/to-lenovo/x/a.txt`, false), B('ls drop ok', `ls -la C:/ts3-exchange/to-lenovo/`, true), P('Get-ChildItem drop ok', `Get-ChildItem C:/ts3-exchange/to-lenovo`, true),
    B('du drop ok', `du -sh C:/ts3-exchange/to-lenovo/x`, true), B('ls from-lenovo ok', `ls C:/ts3-exchange/from-lenovo`, true), B('cat from-lenovo ok', `cat C:/ts3-exchange/from-lenovo/note.txt`, true),
    ['read drop file', 'Read', { file_path: 'C:/ts3-exchange/to-lenovo/x/manifest-1.txt' }, false, 'a1'], ['read drop md', 'Read', { file_path: 'C:/ts3-exchange/to-lenovo/x/a.md' }, false, 'a1'],
    ['read from-lenovo ok', 'Read', { file_path: 'C:/ts3-exchange/from-lenovo/note.txt' }, true, 'a1'], ['grep content drop', 'Grep', { pattern: 'x', path: 'C:/ts3-exchange/to-lenovo', output_mode: 'content' }, false, 'a1'],
    ['write into drop', 'Write', { file_path: 'C:/ts3-exchange/to-lenovo/x/a.md' }, false, 'a1'], ['edit in drop backslash', 'Edit', { file_path: 'C:\\ts3-exchange\\to-lenovo\\x\\a.md' }, false, 'a1'],
    ['write from-lenovo ok', 'Write', { file_path: 'C:/ts3-exchange/from-lenovo/a.md' }, true, 'a1'],
    ['ctx_execute_file drop', 'mcp__plugin_context-mode_context-mode__ctx_execute_file', { path: 'C:/ts3-exchange/to-lenovo/x/a.md', code: 'x', language: 'javascript' }, false, 'a1'],
    ['gate summary ok', 'Read', { file_path: 'C:/r/probe-out/gate/gate-check.log' }, true, 'a1'], ['fm output in worktree ok', 'Read', { file_path: 'C:/r/.claude/worktrees/fold-mbx-1214-steam/probe-out/fm/summary.txt' }, true, 'a1'], ['selftest dir json ok', 'Read', { file_path: 'C:/r/probe-out/selftest/abc.json' }, true, 'a1'], ['.claude selftest log ok', 'Read', { file_path: 'C:/r/.claude/selftest-qc.log' }, true, 'a1'], ['.claude gate log ok', 'Read', { file_path: 'C:/r/.claude/gate-rh-1212b.log' }, true, 'a1'], ['.claude mutants log ok', 'Read', { file_path: 'C:/r/.claude/nahp-mutants.log' }, true, 'a1'], ['.claude selftest dir gate log ok', 'Read', { file_path: 'C:/r/.claude/x-selftest-1/gate-1.log' }, true, 'a1'], ['ts3native renamed into gate dir', 'Read', { file_path: 'C:/r/probe-out/gate/job-ts3native.log' }, false, 'a1'], ['ts3native renamed into fm dir', 'Read', { file_path: 'C:/r/probe-out/fm/job-1015-ts3native.log' }, false, 'a1'],
    ['ScriptError in gate dir', 'Read', { file_path: 'C:/r/probe-out/gate/ScriptError_1.xml' }, false, 'a1'], ['crash in selftest dir', 'Read', { file_path: 'C:/r/probe-out/selftest/crash-1.txt' }, false, 'a1'], ['probe log in fm dir', 'Read', { file_path: 'C:/r/probe-out/fm/job-probe.log' }, false, 'a1'], ['repro jsonl in fm dir', 'Read', { file_path: 'C:/r/probe-out/fm/repro-1.jsonl' }, false, 'a1'], ['ts3native named gate in .claude', 'Read', { file_path: 'C:/r/.claude/gate-ts3native.log' }, false, 'a1'], ['ts3native in .claude selftest dir', 'Read', { file_path: 'C:/r/.claude/x-selftest-1/ts3native.log' }, false, 'a1'], ['queue job log with gate in name stays refused', 'Read', { file_path: 'C:/r/probe-out/queue/q-gate-job.log' }, false, 'a1'], ['share folder gate name', 'Read', { file_path: 'C:/ts3-exchange/to-lenovo/x/gate-check.log' }, false, 'a1'], ['share folder probe-out gate', 'Read', { file_path: 'C:/ts3-exchange/to-lenovo/probe-out/gate/a.log' }, false, 'a1'], ['cat gate log ok', 'Bash', { command: 'cat probe-out/gate/gate-check.log' }, true, 'a1'],
    ['spec json ok', 'Read', { file_path: 'C:/r/probe-out/specs/q1.json' }, true, 'a1'], ['sm script ok', 'Read', { file_path: 'C:/r/probe-out/sm/run-1.sh' }, true, 'a1'], ['sm summary .o ok', 'Read', { file_path: 'C:/r/probe-out/sm/pipe-1.o' }, true, 'a1'], ['sm pipe output ok', 'Read', { file_path: 'C:/r/probe-out/sm/pipe-1.out' }, true, 'a1'], ['any lane sh ok', 'Read', { file_path: 'C:/r/probe-out/lane9/x.sh' }, true, 'a1'], ['worktree spec ok', 'Read', { file_path: 'C:/r/.claude/worktrees/w/probe-out/specs/q.json' }, true, 'a1'], B('ts3native json stays refused', `cat probe-out/specs/job-ts3native.json`, false), B('probe sh stays refused', `cat probe-out/sm/job-probe.sh`, false), ['repro in specs stays refused', 'Read', { file_path: 'C:/r/probe-out/specs/repro-1.jsonl' }, false, 'a1'],
    ['queue gate log stays refused', 'Read', { file_path: 'C:/r/probe-out/queue/q-pipe-job.log' }, false, 'a1'], ['sm job log stays refused', 'Read', { file_path: 'C:/r/probe-out/sm/job.log' }, false, 'a1'], ['sm crash stays refused', 'Read', { file_path: 'C:/r/probe-out/sm/crash-1.txt' }, false, 'a1'], B('cat spec ok', `cat probe-out/specs/q1.json`, true), B('grep sm script ok', `grep -n jobs probe-out/sm/run-1.sh`, true), B('head sm summary ok', `head -20 probe-out/sm/pipe-1.o`, true), B('bash sm script ok', `bash probe-out/sm/run-1.sh`, true), B('node queue with spec ok', `node tools/harness/queue.ts probe-out/specs/q1.json`, true), B('cat sm job log refused', `cat probe-out/sm/job.log`, false), B('cat ts3native json refused', `cat probe-out/specs/job-ts3native.json`, false),
    B('for loop cat logs', `for f in probe-out/queue/*.log; do cat "$f"; done`, false), B('while read loop head', `ls probe-out/queue | while read f; do head -5 probe-out/queue/$f; done`, false), B('PS foreach-object get-content', `Get-ChildItem probe-out/queue | ForEach-Object { Get-Content $_.FullName }`, false), B('PS foreach loop cat', `foreach ($f in Get-ChildItem probe-out/queue) { cat $f }`, false), B('for loop over source ok', `for f in tools/harness/*.ts; do head -3 "$f"; done`, true), B('PS foreach over source ok', `Get-ChildItem tools | ForEach-Object { Get-Content $_.FullName }`, true),
    ['unknown tool ok', 'Glob', { pattern: '**/*.log' }, true, 'a1'],
  ];
  const run = (mut?: string) => table.filter(([name, tool, ti, allow, agent]) => {
    const v = decide({ tool_name: tool, tool_input: ti, agent_id: agent || undefined, cwd: 'C:/r' }, { cfg, grants, now, mut: mut ? new Set([mut]) : undefined });
    return v.allow !== allow;
  }).map(r => r[0]);
  const bad = run(); assert.deepEqual(bad, [], 'table failures: ' + bad.join(', '));
  // Bash and PowerShell share one matcher: every Bash case must give the same answer as PowerShell (an agent once got past a Bash refusal with PowerShell)
  const pv = (tool: string, ti: any, agent?: string) => decide({ tool_name: tool, tool_input: ti, agent_id: agent || undefined, cwd: 'C:/r' }, { cfg, grants, now }).allow;
  const diff = table.filter(([, tool, ti, , agent]) => tool === 'Bash' && pv('Bash', ti, agent) !== pv('PowerShell', ti, agent)).map(r => r[0]); assert.deepEqual(diff, [], 'Bash/PowerShell differ: ' + diff.join(', '));
  // PowerShell spellings of each refused kind
  const PS = (c: string) => pv('PowerShell', { command: c }, 'a1');
  for (const c of [`Get-Content -Path ${L} -TotalCount 5`, `Get-Content -LiteralPath '${L}'`, `gc ${L} | Select-Object -First 5`, `type ${L}`, `cat ${L}`, `[IO.File]::ReadAllLines('${L}')`, `Select-String -Path ${L} -Pattern x`, `sls x ${L}`, `Get-Content probe-out\\queue\\a.log`, `Get-Content probe-out/sm/job.log`, `Get-Content C:/ts3-exchange/${'to-' + 'lenovo'}/x/a.md`, `Get-ChildItem probe-out/queue | ForEach-Object { Get-Content $_.FullName }`, `foreach ($f in Get-ChildItem probe-out/queue) { cat $f }`])
    assert.equal(PS(c), false, 'PowerShell allowed: ' + c);
  for (const c of ['Get-Content probe-out/specs/q1.json', 'Get-Content probe-out/sm/run-1.sh', 'Get-ChildItem probe-out/queue']) assert.equal(PS(c), true, 'PowerShell refused: ' + c);
  for (const m of ['approve', 'reader', 'grant', 'script', 'cp', 'grepmode', 'quote', 'drop', 'dropfirst', 'loop']) assert.ok(run(m).length > 0, `mutant ${m} survived`);
  // ask gets the agent id appended; main gets none
  const ask = decide({ tool_name: 'Bash', agent_id: 'a9', tool_input: { command: 'node tools/harness/log-request.ts ask --file x --lines 5 --why "w" --tried "t"' } }, { cfg, grants, now });
  assert.ok(ask.allow && ask.updatedInput?.command.endsWith('--agent a9'));
  const askMain = decide({ tool_name: 'Bash', tool_input: { command: 'node tools/harness/log-request.ts ask --file x' } }, { cfg, grants, now }); assert.ok(askMain.allow && !('updatedInput' in askMain));
  // every refusal explains itself
  const r = decide({ tool_name: 'Read', tool_input: { file_path: L } }, { cfg, grants: [], now }); assert.ok(!r.allow && r.reason.includes('log-request.ts ask'));
  console.log(`log-read-guard self-check ok (${table.length} cases, 10 mutants killed)`);
}

if (process.argv.includes('--self-check')) selfCheck();
else if (process.argv[1] && resolve(process.argv[1]) === resolve(import.meta.filename)) {
  try {
    const input: Input = JSON.parse(readFileSync(0, 'utf8'));
    const common = execFileSync('git', ['rev-parse', '--path-format=absolute', '--git-common-dir'], { encoding: 'utf8', cwd: input.cwd }).trim();
    if (process.env.LOG_GUARD_OFF === '1' || existsSync(resolve(dirname(common), '.claude', 'log-guard-off'))) process.exit(0);
    const { loadAll, readUsage, usageBlocked, loadLim } = await import('../../tools/harness/log-request.ts');
    const store = resolve(dirname(common), 'probe-out', 'log-requests'), now = new Date();
    const capped = usageBlocked(readUsage(store), now, loadLim()); // weekly usage above the cap: approvals stop counting
    const grants = capped ? [] : loadAll(store).filter(r => r.status === 'approved' && r.expires) as unknown as Grant[];
    const v = decide(input, { cfg: loadCfg(), grants, now });
    const out = !v.allow ? { permissionDecision: 'deny', permissionDecisionReason: v.reason } : v.updatedInput ? { permissionDecision: 'allow', updatedInput: v.updatedInput } : null;
    if (out) process.stdout.write(JSON.stringify({ hookSpecificOutput: { hookEventName: 'PreToolUse', ...out } }));
  } catch (e) {
    process.stderr.write(`log-read-guard: hook error, allowing: ${(e as Error).message}\n`);
  }
}
