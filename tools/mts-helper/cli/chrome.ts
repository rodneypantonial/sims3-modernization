// Opening MTS helper job tabs in the user's own Chrome profile.
// A job URL (with ?mts-cb=) is first offered to the extension: one POST /job on 127.0.0.1:JOB_PORT, answered once and
// only when Host is that address and Origin is the MTS helper's own chrome-extension:// origin (web pages, other
// extensions and DNS rebinding get 404). The answer is signed with the key paired with the extension (HMAC-SHA256 over
// "<ts>\n<active>\n<url>"). Not picked up in time (Chrome closed, extension new or unpaired): launch Chrome with the
// pairing page plus the job URL. Port 47831 and the mts-* names differ from the TI helper's, so the two never collide.
// Node >= 22.18, zero dependencies.
import { spawn } from 'node:child_process';
import { createHmac, randomBytes } from 'node:crypto';
import { chmodSync, existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { createServer } from 'node:http';
import { homedir, platform } from 'node:os';
import { join, resolve } from 'node:path';

export const JOB_PORT = 47831;
const OFFER_MS = 4000;
const CONFIG = join(homedir(), '.config', 'sims3-mts-helper');
const chromeRoot = () => platform() === 'win32' ? join(process.env.LOCALAPPDATA ?? '', 'Google/Chrome/User Data')
  : platform() === 'darwin' ? join(homedir(), 'Library/Application Support/Google/Chrome') : join(homedir(), '.config/google-chrome');

/** The profile directory that has the helper loaded, most recently used first; null when none has it. */
export function findProfile(root = chromeRoot()): string | null {
  try {
    const info = (JSON.parse(readFileSync(join(root, 'Local State'), 'utf8')) as { profile?: { info_cache?: Record<string, { active_time?: number }> } }).profile?.info_cache ?? {};
    const used = (p: string) => info[p].active_time ?? 0;
    return Object.keys(info).filter((p) => extensionId(p, root)).sort((a, b) => used(b) - used(a))[0] ?? null;
  } catch { return null; }
}
export const profileDir = (p?: string) => p || process.env.MTS_CHROME_PROFILE || findProfile() || 'Default';

/** Launch Chrome on the URLs in the given profile directory (this focuses its window). */
export function openChrome(urls: string[], profile: string) {
  const args = [`--profile-directory=${profile}`, ...urls];
  if (platform() === 'win32') {
    const exe = [process.env.PROGRAMFILES, process.env['PROGRAMFILES(X86)'], process.env.LOCALAPPDATA]
      .map((d) => d && join(d, 'Google/Chrome/Application/chrome.exe')).find((f) => f && existsSync(f));
    if (!exe) throw new Error('chrome.exe not found');
    spawn(exe, args, { detached: true, stdio: 'ignore', windowsHide: false }).unref(); // windowsHide false: Chrome is a GUI app, SW_HIDE would hide its window (hide-spawns.ts preload default is true)
  } else if (platform() === 'darwin') spawn('open', ['-na', 'Google Chrome', '--args', ...args], { detached: true, stdio: 'ignore', windowsHide: false }).unref();
  else spawn('google-chrome', args, { detached: true, stdio: 'ignore', windowsHide: false }).unref();
}

/** The key shared with the extension (64 hex), created on first use, readable by this user only. */
export function jobKey(dir = CONFIG): string {
  const f = join(dir, 'ext-key');
  try { const k = readFileSync(f, 'utf8').trim(); if (/^[0-9a-f]{64}$/.test(k)) return k; } catch { /* first use */ }
  mkdirSync(dir, { recursive: true });
  try { writeFileSync(f, randomBytes(32).toString('hex'), { mode: 0o600, flag: 'wx' }); } catch { /* another process made it */ }
  try { chmodSync(f, 0o600); } catch { /* Windows: the profile folder is already private */ }
  const k = readFileSync(f, 'utf8').trim();
  if (!/^[0-9a-f]{64}$/.test(k)) throw new Error(`bad key in ${f}: delete it, the next job pairs a new one`);
  return k;
}
export const signJob = (key: string, ts: number, active: boolean, url: string) => createHmac('sha256', Buffer.from(key, 'hex')).update(`${ts}\n${active}\n${url}`).digest('hex');

/** The unpacked MTS helper's id in this Chrome profile, from Chrome's (Secure) Preferences; null when not loaded. */
export function extensionId(profile: string, root = chromeRoot()): string | null {
  for (const f of ['Secure Preferences', 'Preferences']) {
    try {
      const s = (JSON.parse(readFileSync(join(root, profile, f), 'utf8')) as { extensions?: { settings?: Record<string, { path?: string }> } }).extensions?.settings ?? {};
      const id = Object.keys(s).find((k) => /[\\/]mts-helper[\\/]build[\\/]ext[\\/]?$/.test(s[k].path ?? ''));
      if (id) return id;
    } catch { /* no such file */ }
  }
  return null;
}

/** Offers one job URL to the extension; true once it was handed out. Waits while another offer holds the port. */
export function offerJob(url: string, active: boolean, id: string, key: string, waitMs = OFFER_MS, port = JOB_PORT): Promise<boolean> {
  const end = Date.now() + waitMs;
  return new Promise((done) => {
    let finished = false;
    const finish = (ok: boolean) => { if (finished) return; finished = true; clearTimeout(timer); server.close(() => {}); done(ok); };
    const server = createServer((req, res) => {
      if (finished || req.method !== 'POST' || req.url !== '/job' || req.headers.host !== `127.0.0.1:${port}` || req.headers.origin !== `chrome-extension://${id}`) return void res.writeHead(404).end();
      const ts = Date.now();
      res.writeHead(200, { 'content-type': 'application/json', connection: 'close' }).end(JSON.stringify({ url, active, ts, sig: signJob(key, ts, active, url) }));
      finish(true);
    });
    server.on('error', () => { if (!finished && Date.now() < end) setTimeout(() => { if (!finished) server.listen(port, '127.0.0.1'); }, 100); });
    const timer = setTimeout(() => finish(false), waitMs);
    server.listen(port, '127.0.0.1');
  });
}

/** Opens a job URL through the extension; if it is not picked up or the tab never asks the gate, pair and launch. */
export async function openJob(url: string, o: { profile: string; active: boolean; opened: () => Promise<boolean>; id?: string | null; key?: string; offer?: typeof offerJob; launch?: typeof openChrome }) {
  const id = o.id !== undefined ? o.id : extensionId(o.profile);
  const key = o.key ?? jobKey(), offer = o.offer ?? offerJob, launch = o.launch ?? openChrome;
  if (id && (await offer(url, o.active, id, key)) && (await o.opened())) return;
  // Web pages cannot open extension pages, so only this command line (or the user) can set the key.
  launch([...(id ? [`chrome-extension://${id}/options.html#pair=${key}`] : []), url], o.profile);
}

if (resolve(process.argv[1] ?? '') === import.meta.filename && process.argv.includes('--self-check')) {
  const assert = (await import('node:assert')).strict;
  const { mkdtempSync } = await import('node:fs');
  const { tmpdir } = await import('node:os');
  const { request } = await import('node:http');
  const keyDir = mkdtempSync(join(tmpdir(), 'mts-key-'));
  // A free port from the OS: a fixed random range can sit inside a Windows excluded port range (Hyper-V / WinNAT), where listen gets EACCES.
  const port = await new Promise<number>((ok) => { const s = createServer(); s.listen(0, '127.0.0.1', () => { const p = (s.address() as { port: number }).port; s.close(() => ok(p)); }); });
  const key = jobKey(keyDir), id = 'a'.repeat(32);
  assert.match(key, /^[0-9a-f]{64}$/);
  assert.equal(jobKey(keyDir), key, 'second call reads the same key');
  // node:http, not fetch: fetch never sends a custom Host header.
  const ask = (origin: string, host = `127.0.0.1:${port}`) => new Promise<{ status: number; body: any }>((ok, fail) => {
    const rq = request({ host: '127.0.0.1', port, path: '/job', method: 'POST', headers: { origin, host } }, (r) => {
      let t = ''; r.on('data', (c) => (t += c)); r.on('end', () => ok({ status: r.statusCode ?? 0, body: r.statusCode === 200 ? JSON.parse(t) : null }));
    });
    rq.on('error', fail); rq.end();
  });
  const url = 'https://modthesims.info/?mts-cb=1234.' + '0'.repeat(32);
  const offered = offerJob(url, false, id, key, 3000, port);
  await new Promise((r) => setTimeout(r, 100));
  assert.equal((await ask('https://evil.example')).status, 404, 'web page origin');
  assert.equal((await ask(`chrome-extension://${'b'.repeat(32)}`)).status, 404, 'another extension');
  assert.equal((await ask(`chrome-extension://${id}`, `evil.example:${port}`)).status, 404, 'DNS rebinding host');
  const got = await ask(`chrome-extension://${id}`);
  assert.equal(got.status, 200);
  assert.equal(got.body.url, url);
  assert.equal(got.body.sig, signJob(key, got.body.ts, false, url));
  assert.notEqual(got.body.sig, signJob(key, got.body.ts, true, url), 'active flag is signed');
  assert.equal(await offered, true);
  await assert.rejects(ask(`chrome-extension://${id}`), 'one-shot');
  assert.equal(await offerJob(url, false, id, key, 300, port), false, 'nobody asked');
  const launched: string[][] = [];
  const launch = (u: string[]) => void launched.push(u);
  await openJob('u1', { profile: 'Default', active: true, id, key, offer: async () => true, opened: async () => true, launch });
  assert.equal(launched.length, 0, 'picked up: no launch');
  await openJob('u1', { profile: 'Default', active: true, id, key, offer: async () => true, opened: async () => false, launch });
  assert.deepEqual(launched.pop(), [`chrome-extension://${id}/options.html#pair=${key}`, 'u1'], 'handed out but no gate: pair + launch');
  await openJob('u1', { profile: 'Default', active: true, id: null, key, opened: async () => false, launch });
  assert.deepEqual(launched.pop(), ['u1'], 'extension not found: plain launch');
  const root = mkdtempSync(join(tmpdir(), 'mts-root-'));
  assert.equal(findProfile(root), null, 'no Local State');
  const prefs = (p: string, ext: boolean) => { mkdirSync(join(root, p)); writeFileSync(join(root, p, 'Preferences'), JSON.stringify({ extensions: { settings: ext ? { [id]: { path: 'C:/r/tools/mts-helper/build/ext' } } : {} } })); };
  prefs('Default', false); prefs('Profile 1', true); prefs('Profile 2', true);
  writeFileSync(join(root, 'Local State'), JSON.stringify({ profile: { info_cache: { Default: { active_time: 9 }, 'Profile 1': { active_time: 3 }, 'Profile 2': { active_time: 2 } } } }));
  assert.equal(findProfile(root), 'Profile 1', 'loaded and most recent, not Default');
  console.log('chrome ok');
}
