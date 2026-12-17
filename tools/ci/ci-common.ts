// Shared pieces of the R7 build tooling on the build laptop (docs/1022): config, the busy guard (game first), the untrusted
// result.json parser, the text sanitizer for PR comments, the git mirror of redemptor/* heads and the PR comment poster.
// Used by tools/ci/mod-poller.ts, tools/ci/rea-runner.ts and tools/ci/preflight.ts. Nothing here runs branch content.
//   node tools/ci/ci-common.ts --self-check
// Every external effect (processes, files, network, clock) is injected, so the self-check runs on Linux with fakes.
// mutant: ["result size cap off", "if (bytes > RESULT_MAX_BYTES)", "if (false)"]
// mutant: ["result sha not compared", "if (o.sha !== expectSha)", "if (false)"]
// mutant: ["unknown result key accepted", "const extra = Object.keys(o).filter(k => !RESULT_KEYS.includes(k));", "const extra: string[] = [];"]
// mutant: ["verdict set widened", "!VERDICTS.includes(b.verdict)", "typeof b.verdict !== 'string'"]
// mutant: ["count upper bound off", "n <= max", "true"]
// mutant: ["too many failing lines accepted", "o.failing.length > FAILING_MAX", "false"]
// mutant: ["backticks kept", ".replace(/`/g, \"'\")", ""]
// mutant: ["mentions kept", ".replace(/@/g, '(at)')", ""]
// mutant: ["blob kept", ".replace(BLOB, '<blob>')", ""]
// mutant: ["user path kept", ".replace(USER_PATH, '$1\\\\Users\\\\<user>')", ""]
// mutant: ["hold ignored", "if (e.exists(join(e.queueDir, 'hold')))", "if (false)"]
// mutant: ["EA game exe not seen", "if (OTHER_GAME_EXES.includes(n))", "if (false)"]
// mutant: ["apex marker ignored", "if (e.exists(join(e.mainRoot, 'probe-out', 'apex', 'restore-pending.json')))", "if (false)"]
// mutant: ["selftest TIMING lock ignored", "if (e.exists(join(e.mainRoot, 'probe-out', 'selftest', 'lock')))", "if (false)"]
// mutant: ["backlog ignored", "if (backlog.length)", "if (false)"]
// mutant: ["windows path allows quotes", "WIN_ABS = /^[A-Za-z]:\\\\(?:[A-Za-z0-9 _.()+-]+\\\\)*[A-Za-z0-9 _.()+-]*$/", "WIN_ABS = /^[A-Za-z]:\\\\.*$/"]
// mutant: ["branch allows dot-dot", "!b.includes('..')", "true"]
import assert from 'node:assert/strict';
import { join, sep } from 'node:path';
import { fileURLToPath } from 'node:url';
import { parseArgs } from 'node:util';

// ---------- patterns (each has matching and non-matching cases in selfCheck) ----------
export const SHA = /^[0-9a-f]{40}$/;
// redemptor/<topic>, up to 4 path parts of [A-Za-z0-9._-]; '..' and a '.lock' end refused separately (git refuses them too)
export const BRANCH = /^redemptor\/[A-Za-z0-9][A-Za-z0-9._-]{0,63}(?:\/[A-Za-z0-9][A-Za-z0-9._-]{0,63}){0,3}$/;
export const branchOk = (b: string) => BRANCH.test(b) && !b.includes('..') && !b.endsWith('.lock');
export const REPO = /^[A-Za-z0-9-]{1,39}\/[A-Za-z0-9._-]{1,100}$/;
// absolute Windows path without the characters cmd.exe, PowerShell or XML treat specially (& | < > ^ % " ' ` ! ; , = $ @)
export const WIN_ABS = /^[A-Za-z]:\\(?:[A-Za-z0-9 _.()+-]+\\)*[A-Za-z0-9 _.()+-]*$/;
// the same rule for POSIX paths (self-check and Linux dry runs only)
export const POSIX_ABS = /^\/(?:[A-Za-z0-9 _.()+-]+\/)*[A-Za-z0-9 _.()+-]*$/;
export const absPathOk = (p: string, platform = process.platform) => (platform === 'win32' ? WIN_ABS : POSIX_ABS).test(p) && !/(^|[\\/])\.\.([\\/]|$)/.test(p);
// a fine-grained PAT (github_pat_...) or a classic one (ghp_...): only these characters ever go into a header
export const TOKEN = /^(?:github_pat_|ghp_)[A-Za-z0-9_]{20,250}$/;

// ---------- config (probe-out/ci/config.json on the build laptop; never in git) ----------
export type ReaEdition = { project: string; name: string; program: string; managedIndex?: string };
export type Config = {
  host?: string; repo: string; pr: number; steamRefDir: string; eaRefDir?: string; toolsDir: string; tokenFile: string;
  runsPerHour: number; timeoutMin: number; maxOutMB: number; memoryMB: number; allowedUtcHours?: number[];
  rea?: { headless: string; editions: Partial<Record<'steam167' | 'ea169' | 'retail167', ReaEdition>> };
};
const int = (v: unknown, lo: number, hi: number) => typeof v === 'number' && Number.isInteger(v) && v >= lo && v <= hi;
export function parseConfig(text: string, platform = process.platform): Config {
  const o = JSON.parse(text), bad: string[] = [];
  const path = (k: string, v: unknown, need = true) => { if (v === undefined && !need) return; if (typeof v !== 'string' || !absPathOk(v, platform)) bad.push(`${k}: absolute path without special characters`); };
  const allowed = ['host', 'repo', 'pr', 'steamRefDir', 'eaRefDir', 'toolsDir', 'tokenFile', 'runsPerHour', 'timeoutMin', 'maxOutMB', 'memoryMB', 'allowedUtcHours', 'rea'];
  for (const k of Object.keys(o)) if (!allowed.includes(k)) bad.push(`unknown key ${k}`);
  if (typeof o.repo !== 'string' || !REPO.test(o.repo)) bad.push('repo: owner/name');
  if (!int(o.pr, 1, 1e7)) bad.push('pr: a PR number');
  path('steamRefDir', o.steamRefDir); path('eaRefDir', o.eaRefDir, false); path('toolsDir', o.toolsDir); path('tokenFile', o.tokenFile);
  o.runsPerHour ??= 2; o.timeoutMin ??= 30; o.maxOutMB ??= 512; o.memoryMB ??= 8192;
  if (!int(o.runsPerHour, 1, 4)) bad.push('runsPerHour: 1-4');
  if (!int(o.timeoutMin, 5, 30)) bad.push('timeoutMin: 5-30 (rule 2: hard timeout 30 min)');
  if (!int(o.maxOutMB, 16, 4096)) bad.push('maxOutMB: 16-4096');
  if (!int(o.memoryMB, 2048, 32768)) bad.push('memoryMB: 2048-32768');
  if (o.allowedUtcHours !== undefined && !(Array.isArray(o.allowedUtcHours) && o.allowedUtcHours.length <= 24 && o.allowedUtcHours.every((h: unknown) => int(h, 0, 23)))) bad.push('allowedUtcHours: hours 0-23');
  if (o.rea !== undefined) {
    path('rea.headless', o.rea?.headless);
    for (const [ed, v] of Object.entries(o.rea?.editions ?? {}) as [string, any][]) {
      if (!['steam167', 'ea169', 'retail167'].includes(ed)) { bad.push(`rea.editions.${ed}: unknown edition`); continue; }
      if (v === null) continue;
      path(`rea.editions.${ed}.project`, v?.project); path(`rea.editions.${ed}.managedIndex`, v?.managedIndex, false);
      if (!/^[A-Za-z0-9_.-]{1,64}$/.test(v?.name ?? '') || !/^[A-Za-z0-9_.-]{1,64}$/.test(v?.program ?? '')) bad.push(`rea.editions.${ed}: name and program are plain file names`);
    }
  }
  if (bad.length) throw new Error(`bad config: ${bad.join('; ')}`);
  return o as Config;
}

// ---------- text that goes into a PR comment ----------
const BLOB = /[A-Za-z0-9+/=_-]{40,}/g;                    // long encoded runs: never carried out of the Sandbox in a comment
const USER_PATH = /([A-Za-z]:)\\Users\\[^\\\s"']+/gi;     // personal path -> placeholder
// one line, printable, no backticks (no fence break-out), no @ (no mentions), capped
export function safeLine(s: string, max = 200): string {
  const t = String(s).replace(/[\u0000-\u001f\u007f-\u009f\u2028\u2029]/g, ' ').replace(/[^\x20-\x7e]/g, '?')
    .replace(USER_PATH, '$1\\Users\\<user>')
    .replace(BLOB, '<blob>')
    .replace(/`/g, "'")
    .replace(/@/g, '(at)')
    .trim();
  return t.length > max ? `${t.slice(0, max - 3)}...` : t;
}

// ---------- result.json from the Sandbox: UNTRUSTED (branch code wrote the folder it sits in) ----------
export const RESULT_SCHEMA = 'ts3-ci-result/1';
export const RESULT_MAX_BYTES = 65536;
export const FAILING_MAX = 20;
const VERDICTS = ['PASS', 'FAIL', 'SKIP'];
const RESULT_KEYS = ['schema', 'sha', 'steam', 'ea', 'selftest', 'failing', 'durationS'];
export type Build = { verdict: 'PASS' | 'FAIL' | 'SKIP'; sha256?: string; seconds?: number };
export type CiResult = { schema: string; sha: string; steam: Build; ea: Build; selftest: { pass: number; fail: number; timeout: number; skip: number; ran: boolean }; failing: string[]; durationS: number };
export type Parsed = { ok: true; r: CiResult } | { ok: false; why: string };
const plain = (v: unknown): v is Record<string, unknown> => typeof v === 'object' && v !== null && !Array.isArray(v) && Object.getPrototypeOf(v) === Object.prototype;
const count = (n: unknown, max = 100000) => typeof n === 'number' && Number.isInteger(n) && n >= 0 && n <= max;
export function parseResult(raw: string | Uint8Array, expectSha: string): Parsed {
  const bytes = typeof raw === 'string' ? Buffer.byteLength(raw) : raw.length;
  if (bytes > RESULT_MAX_BYTES) return { ok: false, why: `result.json is ${bytes} bytes (cap ${RESULT_MAX_BYTES})` };
  let o: any;
  try { o = JSON.parse(typeof raw === 'string' ? raw : Buffer.from(raw).toString('utf8')); } catch { return { ok: false, why: 'result.json is not JSON' }; }
  if (!plain(o)) return { ok: false, why: 'result.json is not an object' };
  const extra = Object.keys(o).filter(k => !RESULT_KEYS.includes(k));
  if (extra.length) return { ok: false, why: `unknown keys: ${extra.slice(0, 5).map(k => safeLine(k, 30)).join(', ')}` };
  if (o.schema !== RESULT_SCHEMA) return { ok: false, why: 'wrong schema' };
  if (o.sha !== expectSha) return { ok: false, why: 'result sha is not the sha the poller exported' };
  const build = (b: unknown): b is Build => {
    if (!plain(b) || Object.keys(b).some(k => !['verdict', 'sha256', 'seconds'].includes(k))) return false;
    if (typeof b.verdict !== 'string' || !VERDICTS.includes(b.verdict)) return false;
    if (b.sha256 !== undefined && !(typeof b.sha256 === 'string' && /^[0-9a-f]{64}$/.test(b.sha256))) return false;
    return b.seconds === undefined || count(b.seconds, 7200);
  };
  if (!build(o.steam) || !build(o.ea)) return { ok: false, why: 'bad steam/ea build entry' };
  const st = o.selftest;
  if (!plain(st) || Object.keys(st).some(k => !['pass', 'fail', 'timeout', 'skip', 'ran'].includes(k)) || typeof st.ran !== 'boolean'
    || !['pass', 'fail', 'timeout', 'skip'].every(k => count(st[k]))) return { ok: false, why: 'bad selftest entry' };
  if (!Array.isArray(o.failing) || o.failing.length > FAILING_MAX || o.failing.some((l: unknown) => typeof l !== 'string' || l.length > 400)) return { ok: false, why: `failing: at most ${FAILING_MAX} strings of at most 400 characters` };
  if (!count(o.durationS, 7200)) return { ok: false, why: 'bad durationS' };
  return { ok: true, r: { ...o, failing: o.failing.map((l: string) => safeLine(l)) } as CiResult };
}

// the one comment per head sha (docs/1022 §4, rule 3): heading, sha, both builds, selftest counts, first failing lines; nothing else
export function buildComment(o: { sha: string; branch: string; parsed?: Parsed; problem?: string }): string {
  const L = ['**From Alienware build**', '', `sha \`${o.sha.slice(0, 12)}\` on \`${safeLine(o.branch, 100)}\``];
  if (o.problem) L.push(`- run: FAIL (${safeLine(o.problem, 160)})`);
  if (o.parsed && !o.parsed.ok) L.push(`- result: FAIL (result.json refused: ${safeLine(o.parsed.why, 160)})`);
  if (o.parsed?.ok) {
    const r = o.parsed.r, b = (x: Build) => `${x.verdict}${x.seconds !== undefined ? ` (${x.seconds} s)` : ''}${x.sha256 ? `, package sha256 \`${x.sha256.slice(0, 12)}\`` : ''}`;
    L.push(`- ts3fixes Steam 1.67: ${b(r.steam)}`, `- ts3fixes EA 1.69: ${b(r.ea)}`,
      `- selftest-all: ${r.selftest.ran ? `${r.selftest.pass} PASS, ${r.selftest.fail} FAIL, ${r.selftest.timeout} TIMEOUT, ${r.selftest.skip} SKIP` : 'did not finish'} (TIMING checks deferred)`,
      `- run: ${r.durationS} s in Windows Sandbox (no network)`);
    if (r.failing.length) L.push('', 'First failing lines:', '```', ...r.failing.slice(0, FAILING_MAX), '```');
  }
  return L.join('\n');
}

// ---------- busy guard (rule 1: game first) ----------
export type Proc = { pid: number; ppid: number; name: string; cmd: string; start?: string; mppid?: number };
// TS3W.exe is in harnessBusy (track.ts classify, GAME_EXE); the EA edition runs as these two
export const OTHER_GAME_EXES = ['ts3.exe', 'sims3launcher.exe'];
export const SANDBOX_PROC = /^(WindowsSandbox(Client|RemoteSession|Server)?|wsb)(\.exe)?$/i;
export type BusyEnv = {
  queueDir: string; mainRoot: string; ciDir: string; procs: Proc[]; now: number;
  exists: (p: string) => boolean; read: (p: string) => string | null; list: (p: string) => string[];
  harnessBusy: (queueDir: string, procs: Proc[], now: number) => string[];   // tools/harness/idle-watchdog.ts busyReasons
  allowedUtcHours?: number[]; ignoreSandbox?: boolean;
};
// reasons the machine is busy; empty = free. ignoreSandbox: the abort check during our own Sandbox run
export function busyNow(e: BusyEnv): string[] {
  const r = [...e.harnessBusy(e.queueDir, e.procs, e.now)];   // job-running (live pid), chain-run.lock, main.lock < 30 min, chains, queue.ts, TS3W.exe
  if (e.exists(join(e.queueDir, 'hold'))) r.push(`hold (${safeLine(e.read(join(e.queueDir, 'hold')) ?? '?', 60)})`);
  if (e.exists(join(e.queueDir, 'night-chain.lock'))) r.push('night-chain.lock');
  const backlog = e.list(join(e.queueDir, 'backlog')).filter(f => /^\d+-[\w.-]+\.sh$/.test(f));
  if (backlog.length) r.push(`backlog: ${backlog.length} chain(s) waiting to start`);
  if (e.exists(join(e.mainRoot, 'probe-out', 'apex', 'restore-pending.json'))) r.push('apex-run restore pending');
  if (e.exists(join(e.mainRoot, 'probe-out', 'selftest', 'lock'))) r.push('selftest TIMING lock held');
  for (const p of e.procs) {
    const n = p.name.toLowerCase();
    if (OTHER_GAME_EXES.includes(n)) r.push(`game ${p.name} pid ${p.pid}`);
    if (/^node(\.exe)?$/.test(n) && /apex-run\.ts/.test(p.cmd)) r.push(`apex-run pid ${p.pid}`);
    if (!e.ignoreSandbox && SANDBOX_PROC.test(p.name)) r.push(`a Windows Sandbox runs (${p.name})`);
  }
  if (e.allowedUtcHours?.length && !e.allowedUtcHours.includes(new Date(e.now).getUTCHours())) r.push('outside allowedUtcHours');
  return [...new Set(r)];
}

// ---------- the git mirror of redemptor/* heads (probe-out/ci/mirror.git, depth 1; never the main checkout) ----------
export type Run = (cmd: string, args: string[], opt?: { env?: Record<string, string>; cwd?: string }) => { code: number; out: string };
export type Head = { branch: string; sha: string; at: number };
// token only through git's config environment (never on a command line or in a URL)
export const gitAuthEnv = (token: string): Record<string, string> => {
  if (!TOKEN.test(token)) throw new Error('token has an unexpected form');
  return { GIT_CONFIG_COUNT: '1', GIT_CONFIG_KEY_0: 'http.https://github.com/.extraheader', GIT_CONFIG_VALUE_0: `AUTHORIZATION: basic ${Buffer.from(`x-access-token:${token}`).toString('base64')}`, GIT_TERMINAL_PROMPT: '0' };
};
export function fetchHeads(run: Run, mirror: string, repo: string, token: string, have: (p: string) => boolean): Head[] {
  if (!REPO.test(repo)) throw new Error('bad repo');
  if (!have(join(mirror, 'HEAD'))) { const i = run('git', ['init', '--bare', '--quiet', mirror]); if (i.code) throw new Error(`git init: ${safeLine(i.out)}`); }
  const f = run('git', ['-C', mirror, 'fetch', '--quiet', '--no-tags', '--prune', '--depth=1', `https://github.com/${repo}.git`, '+refs/heads/redemptor/*:refs/heads/redemptor/*'], { env: gitAuthEnv(token) });
  if (f.code) throw new Error(`git fetch: ${safeLine(f.out)}`);
  return parseHeads(run('git', ['-C', mirror, 'for-each-ref', '--format=%(refname:strip=2) %(objectname) %(committerdate:unix)', 'refs/heads/redemptor/']).out);
}
// lines "<branch> <sha> <unix time>"; anything else is dropped
export const HEAD_LINE = /^(\S+) ([0-9a-f]{40}) (\d{1,12})$/;
export function parseHeads(text: string): Head[] {
  const out: Head[] = [];
  for (const l of text.split(/\r?\n/)) { const m = HEAD_LINE.exec(l.trim()); if (m && branchOk(m[1])) out.push({ branch: m[1], sha: m[2], at: Number(m[3]) }); }
  return out.sort((a, b) => a.at - b.at || a.branch.localeCompare(b.branch));
}

// ---------- PR comment (its own token, outside the Sandbox) ----------
export type Post = (repo: string, pr: number, body: string, token: string) => Promise<{ ok: boolean; status: number }>;
export const postComment: Post = async (repo, pr, body, token) => {
  if (!REPO.test(repo) || !int(pr, 1, 1e7) || !TOKEN.test(token)) throw new Error('bad repo, PR or token');
  const res = await fetch(`https://api.github.com/repos/${repo}/issues/${pr}/comments`, {
    method: 'POST', headers: { authorization: `Bearer ${token}`, accept: 'application/vnd.github+json', 'x-github-api-version': '2022-11-28', 'user-agent': 'ts3-ci-poller' },
    body: JSON.stringify({ body: body.slice(0, 30000) }) });
  return { ok: res.ok, status: res.status };
};

// ---------- self-check ----------
export function selfCheck(): void {
  const sha = 'a'.repeat(40);
  // patterns: matching and non-matching cases
  assert.ok(SHA.test('de041d1da0000000000000000000000000000000') && !SHA.test('de041d1da') && !SHA.test('G'.repeat(40)));
  for (const b of ['redemptor/ci-build-1216', 'redemptor/stack-map-hooks-3', 'redemptor/a/b.c_d']) assert.ok(branchOk(b), b);
  for (const b of ['master', 'redemptor/', 'redemptor/../x', 'redemptor/a..b', 'redemptor/x.lock', 'redemptor/-x', 'redemptor/a b', 'redemptor/$(x)', 'feature/redemptor/x']) assert.ok(!branchOk(b), b);
  assert.ok(REPO.test('owner/sims3-modernization-dev') && !REPO.test('owner/x;rm') && !REPO.test('x'));
  for (const p of ['C:\\ci\\tools', 'D:\\SteamLibrary\\ref (1.67)\\', 'C:\\']) assert.ok(absPathOk(p, 'win32'), p);
  for (const p of ['C:\\a&b', 'C:\\a"b', 'relative\\x', 'C:\\x\\..\\y', 'C:\\%TEMP%', 'C:\\a;b', '\\\\server\\share']) assert.ok(!absPathOk(p, 'win32'), p);
  assert.ok(absPathOk('/tmp/ci', 'linux') && !absPathOk('/tmp/$x', 'linux') && !absPathOk('/tmp/../etc', 'linux'));
  assert.ok(TOKEN.test('github_pat_' + 'A1_'.repeat(10)) && TOKEN.test('ghp_' + 'x'.repeat(36)) && !TOKEN.test('ghp_short') && !TOKEN.test('github_pat_' + 'a'.repeat(30) + '\nX: y'));
  // config
  const cfg = { repo: 'o/r', pr: 3, steamRefDir: 'C:\\ci\\steam', eaRefDir: 'C:\\ci\\ea', toolsDir: 'C:\\ci\\tools', tokenFile: 'C:\\ci-secret\\token' };
  const c = parseConfig(JSON.stringify(cfg), 'win32');
  assert.equal(c.runsPerHour, 2); assert.equal(c.timeoutMin, 30);
  assert.throws(() => parseConfig(JSON.stringify({ ...cfg, timeoutMin: 45 }), 'win32'), /timeoutMin/);
  assert.throws(() => parseConfig(JSON.stringify({ ...cfg, steamRefDir: 'C:\\x & y' }), 'win32'), /steamRefDir/);
  assert.throws(() => parseConfig(JSON.stringify({ ...cfg, extra: 1 }), 'win32'), /unknown key/);
  assert.throws(() => parseConfig(JSON.stringify({ ...cfg, rea: { headless: 'C:\\g\\analyzeHeadless.bat', editions: { steam167: { project: 'C:\\p', name: 'TS3', program: 'TS3W.exe & x' } } } }), 'win32'), /plain file names/);
  // safeLine
  assert.equal(safeLine('a`b`c @user'), "a'b'c (at)user");
  assert.equal(safeLine('C:\\Users\\someone\\x.ts(1,2): error CS1002'), 'C:\\Users\\<user>\\x.ts(1,2): error CS1002');
  assert.equal(safeLine('dump ' + 'QUJD'.repeat(12)), 'dump <blob>');
  assert.equal(safeLine('ab '.repeat(100)).length, 200);
  assert.equal(safeLine('a\u0000b\nc\u00e9'), 'a b c?');
  assert.equal(safeLine('  NOT PASS FAIL tools/ci/mod-poller.ts'), 'NOT PASS FAIL tools/ci/mod-poller.ts');
  // result parser: good, then each refusal
  const good = { schema: RESULT_SCHEMA, sha, steam: { verdict: 'PASS', sha256: 'b'.repeat(64), seconds: 70 }, ea: { verdict: 'SKIP' }, selftest: { pass: 900, fail: 1, timeout: 0, skip: 12, ran: true }, failing: ['selftest: NOT PASS FAIL tools/x.ts', 'with `fence` @x'], durationS: 610 };
  const p = parseResult(JSON.stringify(good), sha);
  assert.ok(p.ok && p.r.selftest.pass === 900 && p.r.failing[1] === "with 'fence' (at)x");
  const refuse = (o: unknown, why: RegExp, raw?: string) => { const q = parseResult(raw ?? JSON.stringify(o), sha); assert.ok(!q.ok && why.test(q.why), `${why}: ${JSON.stringify(q)}`); };
  refuse(null, /cap/, JSON.stringify({ ...good, failing: [] }) + ' '.repeat(RESULT_MAX_BYTES));
  refuse(null, /not JSON/, '{"schema":');
  refuse([1], /not an object/);
  refuse({ ...good, run: 'cmd /c x' }, /unknown keys: run/);
  refuse({ ...good, schema: 'x' }, /schema/);
  refuse({ ...good, sha: 'b'.repeat(40) }, /sha/);
  refuse({ ...good, steam: { verdict: 'OK' } }, /build entry/);
  refuse({ ...good, ea: { verdict: 'PASS', sha256: 'zz' } }, /build entry/);
  refuse({ ...good, ea: { verdict: 'PASS', cmd: 'x' } }, /build entry/);
  refuse({ ...good, selftest: { ...good.selftest, pass: 100001 } }, /selftest/);
  refuse({ ...good, selftest: { ...good.selftest, fail: -1 } }, /selftest/);
  refuse({ ...good, selftest: { ...good.selftest, ran: 'yes' } }, /selftest/);
  refuse({ ...good, failing: Array(21).fill('x') }, /failing/);
  refuse({ ...good, failing: ['x'.repeat(401)] }, /failing/);
  refuse({ ...good, failing: [1] }, /failing/);
  refuse({ ...good, durationS: 7201 }, /durationS/);
  assert.ok(parseResult(JSON.stringify({ ...good, failing: Array(20).fill('x') }), sha).ok, '20 lines are fine');
  // comment
  const body = buildComment({ sha, branch: 'redemptor/x', parsed: p });
  assert.ok(body.startsWith('**From Alienware build**') && body.includes('ts3fixes Steam 1.67: PASS (70 s), package sha256 `bbbbbbbbbbbb`') && body.includes('900 PASS, 1 FAIL, 0 TIMEOUT, 12 SKIP') && body.includes("with 'fence' (at)x"));
  assert.equal((body.match(/```/g) ?? []).length, 2, 'one fence, closed');
  assert.ok(buildComment({ sha, branch: 'redemptor/x', problem: 'timeout after 30 min' }).includes('run: FAIL (timeout after 30 min)'));
  assert.ok(buildComment({ sha, branch: 'redemptor/x', parsed: parseResult('[]', sha) }).includes('result.json refused'));
  // busy guard
  // paths through join, so the same check passes on Windows (the build laptop runs selftest-all too)
  const M = join(sep, 'm'), Q = join(M, 'probe-out', 'queue'), files = new Set<string>();
  const env = (over: Partial<BusyEnv> = {}): BusyEnv => ({ queueDir: Q, mainRoot: M, ciDir: join(M, 'probe-out', 'ci'), procs: [], now: Date.UTC(2026, 11, 16, 3), exists: f => files.has(f), read: () => 'build @ 2026-12-16T03:00:00Z owner=/m', list: d => [...files].filter(f => f.startsWith(d + sep)).map(f => f.slice(d.length + 1)), harnessBusy: () => [], ...over });
  assert.deepEqual(busyNow(env()), []);
  assert.deepEqual(busyNow(env({ harnessBusy: () => ['job sb-1'] })), ['job sb-1']);
  files.add(join(Q, 'hold')); assert.match(busyNow(env())[0], /^hold \(build \(at\) 2026/); files.clear();
  files.add(join(Q, 'night-chain.lock')); assert.deepEqual(busyNow(env()), ['night-chain.lock']); files.clear();
  files.add(join(Q, 'backlog', '10-chain-x.sh')); files.add(join(Q, 'backlog', '10-chain-x.json')); assert.deepEqual(busyNow(env()), ['backlog: 1 chain(s) waiting to start']); files.clear();
  files.add(join(Q, 'backlog', 'notes.txt')); assert.deepEqual(busyNow(env()), [], 'only <NN>-<name>.sh counts'); files.clear();
  files.add(join(M, 'probe-out', 'apex', 'restore-pending.json')); assert.deepEqual(busyNow(env()), ['apex-run restore pending']); files.clear();
  files.add(join(M, 'probe-out', 'selftest', 'lock')); assert.deepEqual(busyNow(env()), ['selftest TIMING lock held']); files.clear();
  const pr = (name: string, cmd = '') => ({ pid: 7, ppid: 1, name, cmd });
  assert.deepEqual(busyNow(env({ procs: [pr('TS3.exe')] })), ['game TS3.exe pid 7']);
  assert.deepEqual(busyNow(env({ procs: [pr('Sims3Launcher.exe')] })), ['game Sims3Launcher.exe pid 7']);
  assert.deepEqual(busyNow(env({ procs: [pr('node.exe', 'node tools/harness/apex-run.ts --job x')] })), ['apex-run pid 7']);
  assert.deepEqual(busyNow(env({ procs: [pr('node.exe', 'node tools/harness/status.ts')] })), []);
  assert.deepEqual(busyNow(env({ procs: [pr('WindowsSandboxRemoteSession.exe')] })), ['a Windows Sandbox runs (WindowsSandboxRemoteSession.exe)']);
  assert.deepEqual(busyNow(env({ procs: [pr('WindowsSandboxRemoteSession.exe')], ignoreSandbox: true })), []);
  assert.ok(SANDBOX_PROC.test('WindowsSandbox.exe') && SANDBOX_PROC.test('WindowsSandboxServer.exe') && !SANDBOX_PROC.test('vmmem') && !SANDBOX_PROC.test('MyWindowsSandboxTool.exe'));
  assert.deepEqual(busyNow(env({ allowedUtcHours: [1, 2] })), ['outside allowedUtcHours']);
  assert.deepEqual(busyNow(env({ allowedUtcHours: [3] })), []);
  // heads
  const heads = parseHeads(`redemptor/b ${'b'.repeat(40)} 200\nredemptor/a ${'a'.repeat(40)} 100\nmaster ${'c'.repeat(40)} 50\nredemptor/x;y ${'d'.repeat(40)} 1\ngarbage\n`);
  assert.deepEqual(heads.map(h => h.branch), ['redemptor/a', 'redemptor/b']);
  assert.ok(HEAD_LINE.test(`redemptor/a ${sha} 1765850000`) && !HEAD_LINE.test(`redemptor/a ${sha.slice(1)} 1`));
  const calls: string[][] = [];
  const fake: Run = (cmd, args, o) => { calls.push([cmd, ...args, o?.env ? 'ENV' : '']); return { code: 0, out: args.includes('for-each-ref') ? `redemptor/a ${sha} 5\n` : '' }; };
  assert.deepEqual(fetchHeads(fake, join(M, 'probe-out', 'ci', 'mirror.git'), 'o/r', 'ghp_' + 'x'.repeat(36), () => false).map(h => h.sha), [sha]);
  assert.equal(calls[0][1], 'init'); assert.ok(calls[1].includes('--depth=1') && calls[1].at(-1) === 'ENV' && !calls[1].some(a => a.includes('ghp_')), 'token only in env');
  assert.match(gitAuthEnv('ghp_' + 'x'.repeat(36)).GIT_CONFIG_VALUE_0, /^AUTHORIZATION: basic [A-Za-z0-9+/=]+$/);
  assert.throws(() => gitAuthEnv('ghp_x\r\nHost: evil'), /unexpected form/);
  console.log('ci-common self-check ok');
}

if (process.argv[1] && fileURLToPath(import.meta.url) === process.argv[1]) {
  const { values } = parseArgs({ options: { 'self-check': { type: 'boolean' } } });
  if (values['self-check']) selfCheck();
  else console.log('library module: node tools/ci/ci-common.ts --self-check');
}
