// Builds the MTS helper Chrome extension: ext/src/*.ts -> build/ext/*.js (types stripped with node:module, no
// bundler, no npm package) plus ext/manifest.json and ext/*.html. Chrome loads build/ext unpacked (README.md).
// build/ is git-ignored.
//   node tools/mts-helper/build.ts               build
//   node tools/mts-helper/build.ts --self-check  build into a temp dir, check the manifest's files exist, and scan the
//                                                sources for the hard rules (README "Rules"): content scripts never
//                                                submit, click, POST, read cookies or tokens; the worker and poller
//                                                only talk to 127.0.0.1; the manifest only reaches the MTS hosts.
// Node >= 22.18, zero dependencies.
import { copyFileSync, existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { stripTypeScriptTypes } from 'node:module';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';

process.removeAllListeners('warning'); // stripTypeScriptTypes is still tagged experimental
const HERE = import.meta.dirname;
const SRC = join(HERE, 'ext', 'src');
export const OUT = join(HERE, 'build', 'ext');

export function build(out = OUT): string[] {
  mkdirSync(out, { recursive: true });
  const written: string[] = [];
  for (const f of readdirSync(SRC).filter((f) => f.endsWith('.ts') && !f.endsWith('.d.ts'))) {
    const js = `// Generated from tools/mts-helper/ext/src/${f} by tools/mts-helper/build.ts; edit the .ts and rebuild.\n`
      + stripTypeScriptTypes(readFileSync(join(SRC, f), 'utf8').replace(/\r\n/g, '\n'), { mode: 'strip' });
    writeFileSync(join(out, f.replace(/\.ts$/, '.js')), js);
    written.push(f.replace(/\.ts$/, '.js'));
  }
  for (const f of readdirSync(join(HERE, 'ext')).filter((f) => /\.(json|html)$/.test(f))) { copyFileSync(join(HERE, 'ext', f), join(out, f)); written.push(f); }
  return written;
}

const code = (f: string) => readFileSync(join(SRC, f), 'utf8').replace(/^\s*\/\/.*$/gm, '').replace(/\/\/ .*$/gm, '');

/** Rule violations in the extension sources and manifest; [] = clean. */
export function audit(): string[] {
  const bad: string[] = [];
  const content = ['sel.ts', 'job.ts', 'wizard-main.ts'];
  for (const f of content) {
    const c = code(f);
    for (const [re, why] of [
      [/\.submit\s*\(|requestSubmit/, 'submits a form'],
      [/\.click\s*\(/, 'clicks an element'],
      [/method\s*:/, 'sends a non-GET request'],
      [/XMLHttpRequest|sendBeacon|WebSocket|EventSource/, 'uses another network API'],
      [/document\.cookie|securitytoken|localStorage|chrome\.storage/i, 'reads cookies, tokens or storage'],
      [/console\.(log|info|debug)/, 'logs page data'],
    ] as const) if (re.test(c)) bad.push(`${f}: ${why}`);
    // the only fetches allowed: job.ts get(path) (same-origin GET helper) and the wizard's own pack list (GET)
    const fetches = [...c.matchAll(/fetch\(([^,)]*)/g)].map((m) => m[1].trim());
    const allowed: Record<string, RegExp[]> = { 'sel.ts': [], 'job.ts': [/^path$/], 'wizard-main.ts': [/^`\/api\/epicons\.php\?game=/] };
    if (fetches.length !== allowed[f].length || fetches.some((x, i) => !allowed[f][i].test(x))) bad.push(`${f}: unexpected fetch ${JSON.stringify(fetches)}`);
  }
  for (const f of ['bg.ts', 'poll.ts', 'options.ts']) {
    const c = code(f);
    for (const m of c.matchAll(/https?:\/\/[^\s'"`/]+/g)) if (!/^http:\/\/127\.0\.0\.1(:|$)/.test(m[0])) bad.push(`${f}: talks to ${m[0]}`);
    if (/document\.cookie|chrome\.cookies|console\.(log|info|debug)/.test(c)) bad.push(`${f}: reads cookies or logs`);
  }
  const man = JSON.parse(readFileSync(join(HERE, 'ext', 'manifest.json'), 'utf8'));
  const perms = [...man.permissions, ...man.host_permissions];
  if (perms.some((p: string) => !['storage', 'offscreen', 'http://127.0.0.1/*'].includes(p))) bad.push(`manifest: extra permission in ${perms.join(', ')}`);
  for (const cs of man.content_scripts) for (const m of cs.matches) if (!/^https:\/\/(wizard\.)?modthesims\.info\/\*$/.test(m)) bad.push(`manifest: content script on ${m}`);
  if (man.externally_connectable || man.web_accessible_resources) bad.push('manifest: exposes the extension to web pages');
  return bad;
}

if (resolve(process.argv[1] ?? '') === import.meta.filename) {
  if (process.argv.includes('--self-check')) {
    const assert = (await import('node:assert')).strict;
    const dir = mkdtempSync(join(tmpdir(), 'mts-ext-'));
    try {
      build(dir);
      const man = JSON.parse(readFileSync(join(dir, 'manifest.json'), 'utf8'));
      const need = [man.background.service_worker, man.options_ui.page, 'poll.html', 'poll.js', 'options.js', ...man.content_scripts.flatMap((c: { js: string[] }) => c.js)];
      for (const f of need) assert.ok(existsSync(join(dir, f)), `build output misses ${f}`);
      const { Script } = await import('node:vm');
      for (const f of need.filter((f: string) => f.endsWith('.js'))) new Script(readFileSync(join(dir, f), 'utf8'), { filename: f }); // parses as a classic script
      assert.deepEqual(audit(), []);
    } finally { rmSync(dir, { recursive: true, force: true }); }
    console.log('build ok, rules ok');
  } else {
    const files = build();
    console.log(`built ${files.length} files into ${OUT}`);
  }
}
