// End-of-queue public sync, off the chain's critical path (Rodney 2026-12-04: the blocking publish kept the machine idle 10-20 min).
//   queue.ts at its end spawns `node tools/harness/publish-bg.ts --root <checkout> --queue <name>` detached and exits; the next queue starts at once.
//   node tools/harness/publish-bg.ts status        the state line track.ts status shows
//   node tools/harness/publish-bg.ts --self-check
// One publish at a time across all checkouts: publish.lock (mkdir, holder pid) in the shared QUEUE_DIR. A request that finds a live
// holder only drops publish-pending.json and exits; the holder runs again after its sync (publish-public.ts sync --if-behind decides
// by itself whether master moved), so N queued requests = at most one more sync. Result: publish-last.json (ok/FAILED + time),
// publish-failed (same file as before: reason of the latest failure, removed by the next success), log publish-bg.log.
// A failure never fails anything; track.ts status shows it.
import { execFileSync, spawn } from 'node:child_process';
import { closeSync, existsSync, mkdirSync, mkdtempSync, openSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { parseArgs } from 'node:util';
import { defaultBranch } from '../default-branch.ts';
import { MAIN_ROOT, QUEUE_DIR } from './hold.ts';

const HERE = import.meta.dirname, MARKER = join(MAIN_ROOT, 'probe-out', 'publish-public-last.json'); // same file as publish-public.ts MARKER (not imported: track.ts loads this module)
const alive = (pid: number) => { try { process.kill(pid, 0); return true; } catch (e: any) { return e.code === 'EPERM'; } };
const stamp = () => new Date().toISOString().replace('T', ' ').slice(0, 19);
const rd = (f: string): any => { try { return JSON.parse(readFileSync(f, 'utf8')); } catch { return null; } };
export const pubPaths = (dir = QUEUE_DIR) => ({ lock: join(dir, 'publish.lock'), pending: join(dir, 'publish-pending.json'), last: join(dir, 'publish-last.json'), failed: join(dir, 'publish-failed'), log: join(dir, 'publish-bg.log'), msg: join(dir, 'publish-message.txt') });

// End-of-queue public sync (Rodney 2026-11-08): publish-public.ts sync --if-behind pushes master to the public repo when it moved
// (it decides itself: marker probe-out/publish-public-last.json, min gap 60 min). Needs a token, off with --no-publish or
// TS3_NO_PUBLISH=1, never on a --dry-run.
export function publishPlan(env: Record<string, string | undefined>, noPublishFlag: boolean, dryRun: boolean): { run: boolean; why: string; token: string } {
  const token = env.PERSONAL_GITHUB_TOKEN || env.GH_TOKEN || '';
  if (dryRun) return { run: false, why: 'dry run', token };
  if (noPublishFlag || env.TS3_NO_PUBLISH === '1') return { run: false, why: 'opted out (--no-publish / TS3_NO_PUBLISH=1)', token };
  if (!token) return { run: false, why: 'no GH_TOKEN / PERSONAL_GITHUB_TOKEN', token };
  return { run: true, why: '', token };
}
export function publishMessage(sha: string, queueName: string, subjects: string[], cap = 30): string {
  const more = subjects.length - cap;
  return `\u{1F4DD} Sync: local master ${sha} after queue ${queueName}\n\n${subjects.slice(0, cap).map(x => `- ${x}`).join('\n')}${more > 0 ? `\n- ... and ${more} more` : ''}\n`;
}
// the cause is gh's/git's own stderr on the row after "Command failed: <cmd>" (2026-11-17: only that first row was kept)
export function publishReason(rows: string[]): string {
  const at = Math.max(rows.findIndex(l => /^publish-public:/.test(l)), 0);
  return (rows.slice(at, at + 2).join(' | ').replace(/^publish-public: /, '') || 'unknown').slice(0, 400);
}

// 'owner' = this process holds the lock and publishes; 'queued' = a live holder will run again for us
export function claim(p = pubPaths(), pid = process.pid, isAlive = alive, queue = '?'): 'owner' | 'queued' {
  mkdirSync(join(p.lock, '..'), { recursive: true });
  for (let i = 0; i < 3; i++) {
    try { mkdirSync(p.lock); writeFileSync(join(p.lock, 'pid'), String(pid)); return 'owner'; } catch (e: any) { if (e.code !== 'EEXIST') throw e; }
    const h = Number((() => { try { return readFileSync(join(p.lock, 'pid'), 'utf8'); } catch { return '0'; } })().trim());
    if (h && isAlive(h)) { writeFileSync(p.pending, JSON.stringify({ queue, at: stamp() })); return 'queued'; }
    rmSync(p.lock, { recursive: true, force: true }); // dead holder
  }
  return 'queued';
}
export const release = (p = pubPaths()) => rmSync(p.lock, { recursive: true, force: true });

function syncOnce(root: string, queue: string, p = pubPaths()): void {
  const plan = publishPlan(process.env, false, false);
  if (!plan.run) { console.log(`${stamp()} publish: skipped: ${plan.why}`); return; }
  try {
    const git = (...a: string[]) => execFileSync('git', a, { windowsHide: true, cwd: root, encoding: 'utf8', timeout: 30000 }).trim();
    const MAIN = defaultBranch(root), sha = git('rev-parse', '--short=8', MAIN);
    let subjects: string[] = [];
    try { const m = JSON.parse(readFileSync(MARKER, 'utf8')); subjects = git('log', '--format=%s', '-n', '200', `${m.sha}..${MAIN}`).split(/\r?\n/).filter(Boolean); }
    catch { subjects = git('log', '--format=%s', '-n', '20', MAIN).split(/\r?\n/).filter(Boolean); }
    writeFileSync(p.msg, publishMessage(sha, queue, subjects));
    const out = execFileSync(process.execPath, [join(root, 'tools', 'publish-public.ts'), 'sync', '--if-behind', '--yes', '--message-file', p.msg],
      { windowsHide: true, cwd: root, encoding: 'utf8', timeout: 15 * 60000, killSignal: 'SIGKILL', env: { ...process.env, GH_TOKEN: plan.token, GIT_TERMINAL_PROMPT: '0', GCM_INTERACTIVE: 'never' }, stdio: ['ignore', 'pipe', 'pipe'] });
    const lines = out.split(/\r?\n/).filter(Boolean), what = `${lines.find(l => /^publish-public: /.test(l))?.replace(/^publish-public: /, '') ?? lines.pop() ?? 'done'}${/^done$/m.test(out) ? ' (synced)' : ''}`;
    console.log(`${stamp()} publish: ${what}`);
    writeFileSync(p.last, JSON.stringify({ ok: true, at: stamp(), queue, what })); rmSync(p.failed, { force: true });
  } catch (e: any) {
    const text = `${e?.stderr ?? ''}\n${e?.message ?? e}`.split(plan.token).join('<token>'), reason = publishReason(text.split(/\r?\n/).filter(Boolean));
    console.log(`${stamp()} publish: FAILED: ${reason}`);
    try { writeFileSync(p.last, JSON.stringify({ ok: false, at: stamp(), queue, what: reason })); writeFileSync(p.failed, `${new Date().toISOString()} ${reason}\n`); } catch { /* best effort */ }
  }
}

// queue.ts calls this: detached child, output to publish-bg.log, the caller does not wait
export function spawnPublish(root: string, queue: string, p = pubPaths()): number | undefined {
  mkdirSync(QUEUE_DIR, { recursive: true });
  const out = openSync(p.log, 'a');
  const c = spawn(process.execPath, [join(HERE, 'publish-bg.ts'), '--root', root, '--queue', queue], { detached: true, stdio: ['ignore', out, out], cwd: root, windowsHide: true });
  c.unref(); closeSync(out); return c.pid;
}

// the line track.ts status prints: '' when never published; FAILED stays visible until a later success
export function statusLine(p = pubPaths(), isAlive = alive): string {
  const hp = (() => { try { return Number(readFileSync(join(p.lock, 'pid'), 'utf8').trim()); } catch { return 0; } })();
  const l = rd(p.last), run = hp && isAlive(hp) ? `running pid ${hp}${existsSync(p.pending) ? ' (another queued)' : ''}` : '';
  const last = l ? `last ${l.ok ? 'ok' : 'FAILED'} ${l.at} (${l.queue}): ${String(l.what).slice(0, 160)}` : '';
  return [run, last].filter(Boolean).join('; ') || '-';
}

if (import.meta.main) {
  const { values, positionals } = parseArgs({ allowPositionals: true, options: { root: { type: 'string' }, queue: { type: 'string' }, 'self-check': { type: 'boolean' } } });
  if (values['self-check']) {
    const assert = (await import('node:assert')).strict, d = mkdtempSync(join(tmpdir(), 'pubbg-'));
    try {
      const p = pubPaths(d);
      assert.equal(claim(p, 11, () => true, 'a'), 'owner'); assert.equal(statusLine(p, () => true), 'running pid 11');
      assert.equal(claim(p, 12, pid => pid === 11, 'b'), 'queued', 'no overlap: a live holder is not taken over'); assert.ok(existsSync(p.pending));
      assert.equal(statusLine(p, () => true), 'running pid 11 (another queued)');
      assert.equal(claim(p, 13, () => false, 'c'), 'owner', 'a dead holder is replaced'); assert.equal(readFileSync(join(p.lock, 'pid'), 'utf8'), '13');
      release(p); assert.equal(statusLine(p), '-');
      writeFileSync(p.last, JSON.stringify({ ok: false, at: '2026-12-04 10:00:00', queue: 'q', what: 'HTTP 401' })); assert.match(statusLine(p), /^last FAILED 2026-12-04 10:00:00 \(q\): HTTP 401$/);
      assert.equal(publishPlan({ PERSONAL_GITHUB_TOKEN: 't' }, false, false).run, true);
      { // detached child: spawnPublish returns at once, the child claims the lock, logs and releases it (TS3_NO_PUBLISH: no network)
        process.env.TS3_QUEUE_DIR = d; process.env.TS3_NO_PUBLISH = '1'; process.env.GH_TOKEN = 'x';
        const t0 = Date.now(), pid = spawnPublish(d, 'qq', p); assert.ok(pid && Date.now() - t0 < 3000, 'returns without waiting');
        const until = Date.now() + 20000; while (Date.now() < until && !(existsSync(p.log) && /publish: skipped/.test(readFileSync(p.log, 'utf8')) && !existsSync(p.lock))) await new Promise(r => setTimeout(r, 200));
        assert.match(readFileSync(p.log, 'utf8'), /publish: skipped: opted out/); assert.equal(existsSync(p.lock), false, 'lock released');
      }
    } finally { rmSync(d, { recursive: true, force: true, maxRetries: 30, retryDelay: 200 }); }
    console.log('publish-bg self-check: ok');
  } else if (positionals[0] === 'status') console.log(statusLine());
  else {
    const root = resolve(values.root ?? process.cwd()), queue = values.queue ?? '?', p = pubPaths();
    if (claim(p, process.pid, alive, queue) === 'queued') { console.log(`${stamp()} publish: queued behind a running publish (${queue})`); process.exit(0); }
    try {
      do { rmSync(p.pending, { force: true }); syncOnce(root, queue, p); } while (existsSync(p.pending));
    } finally { release(p); }
    if (existsSync(p.pending) && claim(p, process.pid, alive, queue) === 'owner') { try { rmSync(p.pending, { force: true }); syncOnce(root, queue, p); } finally { release(p); } }
  }
}
