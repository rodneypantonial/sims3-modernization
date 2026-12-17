// Read traces of the TIMING self-checks (docs/1015 §12, 2026-12-17): runs each TIMING check's self-check once with the preload
// tools/selftest-trace-hook.mjs, which records every repo path the check really reads (fs, module loads, git/csc arguments), and writes
// tools/selftest-inputs.json. selftest-cache.ts planInputs then lists those traced paths in place of a whole top-level dir (docs, tools,
// mods, native, ...) the check's import closure names, so a one-doc diff no longer reruns every TIMING check that imports a hub.
// Per check and top-level dir T named by its static inputs: the trace reads T itself (readdir/stat of the top) -> no entry (stays broad);
// else the traced paths under T/ (a path not in git -> its longest git prefix; prefix == T -> broad). Only a PASS run writes an entry.
// Fresh: each entry carries the unit hash (the script, or tools/selftest/<n>/ tree) at trace time; planInputs ignores an entry whose unit
// changed or whose listed path is gone (whole dir again, fail closed). `--stale` lists such entries; rerun this after a fold that edits
// harness hubs (ts3-merger), it takes the shared TIMING lock per check so it never overlaps a TIMING check of another run.
//   node tools/selftest-trace.ts [--only <check>...] [--stale] [--self-check]
import { execFileSync, spawnSync } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import { parseArgs } from 'node:util';
import { planInputs, treeIndex, unitOf, type TreeIdx } from './selftest-cache.ts';
import { acquireLock, classOf, loadClasses, sharedDir } from './selftest-lock.ts';

export type Inputs = Record<string, { unit: string; tops: Record<string, string[]> }>;
const HOOK = join(import.meta.dirname, 'selftest-trace-hook.mjs');

// narrowed lists per top-level dir of one check; a top missing from the result stays broad
export function narrow(tops: string[], traced: string[], ix: TreeIdx): Record<string, string[]> {
  const out: Record<string, string[]> = {};
  for (const t of tops) {
    if (traced.includes(t)) continue;   // the check lists or stats the top itself: arbitrary content, keep broad
    const s = new Set<string>(); let broad = false;
    for (const p of traced) {
      if (!p.startsWith(t + '/')) continue;
      const segs = p.split('/'); let k = segs.length;
      while (k > 1 && !ix.blob.has(segs.slice(0, k).join('/')) && !ix.trees.has(segs.slice(0, k).join('/'))) k--;
      if (k <= 1) { broad = true; break; }
      s.add(segs.slice(0, k).join('/'));
    }
    if (broad) continue;
    const l = [...s].sort();
    out[t] = l.filter(p => !l.some(q => q !== p && p.startsWith(q + '/')));   // a listed dir covers its files
  }
  return out;
}

// the TIMING set and each check's self-check args, from selftest-all.ts --list + the class file (TIMEOUT_S scripts are TIMING)
function timingChecks(root: string): Map<string, string[]> {
  const list = execFileSync(process.execPath, [join(root, 'tools/selftest-all.ts'), '--list'], { cwd: root, encoding: 'utf8', windowsHide: true, maxBuffer: 64 << 20, timeout: 300_000 });
  const all = readFileSync(join(root, 'tools/selftest-all.ts'), 'utf8'), i = all.indexOf('const TIMEOUT_S');
  const heavy = new Set([...all.slice(i, all.indexOf('\n};', i)).matchAll(/^\s*'([^']+)':/gm)].map(m => m[1]));
  const classes = loadClasses(join(root, 'tools/selftest-pure.txt')), out = new Map<string, string[]>();
  for (const l of list.split(/\r?\n/)) {
    const m = /^(\S+)\s+self-check: node (\S+)(.*)$/.exec(l);
    if (m && classOf(m[1], classes, { heavy: heavy.has(m[1]) }) === 'TIMING') out.set(m[1], m[3].trim() ? m[3].trim().split(/\s+/) : []);
  }
  return out;
}

const topsOf = (root: string, f: string, ix: TreeIdx) => planInputs(root, f, ix, undefined, false).inputs.map(([q]) => q).filter(q => !q.includes('/') && ix.trees.has(q));

async function generate(root: string, only: string[]) {
  const file = join(root, 'tools/selftest-inputs.json');
  let db: Inputs = {}; try { db = JSON.parse(readFileSync(file, 'utf8')); } catch { /* first run */ }
  const checks = timingChecks(root), ix = treeIndex(root), scratch = mkdtempSync(join(tmpdir(), 'selftest-trace-'));
  const todo = only.length ? only : [...checks.keys()];
  let n = 0;
  const save = () => writeFileSync(file, JSON.stringify(Object.fromEntries(Object.entries(db).sort()), null, 1) + '\n');   // after every check: a killed run keeps what it traced
  try {
    for (const c of todo) {
      const args = checks.get(c); if (!args) { console.log(`skip ${c}: not a TIMING self-check`); continue; }
      const tops = topsOf(root, c, ix);
      if (!tops.length) { delete db[c]; continue; }   // nothing broad to narrow
      const out = join(scratch, `${++n}.txt`); writeFileSync(out, '');
      const rel = await acquireLock({ file: join(sharedDir(root), 'lock'), worktree: root.replaceAll('\\', '/').split('/').pop()!, timeoutMs: 3_600_000, check: `selftest-trace ${c}` });
      let r;
      try {
        r = spawnSync(process.execPath, [join(root, c), ...args], { cwd: root, encoding: 'utf8', timeout: 600_000, maxBuffer: 256 << 20, windowsHide: true,
          env: { ...process.env, NODE_OPTIONS: `--import ${pathToFileURL(HOOK).href}`, TRACE_OUT: out, TRACE_ROOT: root } });
      } finally { rel(); }
      if (r.status !== 0) { delete db[c]; console.log(`FAIL ${c} (exit ${r.status ?? r.signal}): no entry, stays broad`); continue; }
      const traced = [...new Set(readFileSync(out, 'utf8').split(/\r?\n/).filter(Boolean))];
      const nt = narrow(tops, traced, ix);
      db[c] = { unit: ix.blob.get(unitOf(c)) ?? ix.trees.get(unitOf(c)) ?? '', tops: nt };
      console.log(`ok ${c}: narrowed ${Object.keys(nt).join(',') || '-'}; broad ${tops.filter(t => !nt[t]).join(',') || '-'}`);
      save();
    }
  } finally { rmSync(scratch, { recursive: true, force: true }); }
  save();
  console.log(`wrote ${file}: ${Object.keys(db).length} entries`);
}

function stale(root: string) {
  let db: Inputs = {}; try { db = JSON.parse(readFileSync(join(root, 'tools/selftest-inputs.json'), 'utf8')); } catch { /* none */ }
  const ix = treeIndex(root), bad = Object.entries(db).filter(([c, e]) => (ix.blob.get(unitOf(c)) ?? ix.trees.get(unitOf(c))) !== e.unit || Object.values(e.tops).flat().some(p => !ix.blob.has(p) && !ix.trees.has(p)));
  for (const [c] of bad) console.log(`STALE ${c}`);
  console.log(`${bad.length} of ${Object.keys(db).length} entries stale (rerun: node tools/selftest-trace.ts --only <check>)`);
}

// ---------------------------------------------------------------- self-check
async function selfCheck() {
  const ok = (c: boolean, w: string) => { if (!c) { console.error(`self-check FAILED: ${w}`); process.exit(1); } };
  const tmp = mkdtempSync(join(tmpdir(), 'selftest-trace-sc-'));
  try {
    const g = (...a: string[]) => execFileSync('git', ['-C', tmp, '-c', 'core.autocrlf=false', '-c', 'user.email=a@b', '-c', 'user.name=t', ...a], { encoding: 'utf8', windowsHide: true });
    const w = (p: string, s: string) => { mkdirSync(dirname(join(tmp, p)), { recursive: true }); writeFileSync(join(tmp, p), s); };
    g('init', '-q', '-b', 'main');
    for (const p of ['docs/a.md', 'docs/b.md', 'docs/sub/c.md', 'docs/sub/d.md', 'docs/p.md', 'docs/q.md', 'docs/gl/e.md', 'tools/lib.mjs']) w(p, '// x\n');
    w('tools/kid.mjs', "import fs from 'node:fs'; fs.readFileSync('docs/b.md');\n");
    w('tools/t.mjs', [
      "import fs from 'node:fs'; import { execFileSync } from 'node:child_process'; import './lib.mjs';",
      "fs.readFileSync('docs/a.md'); await fs.promises.readFile('docs/p.md'); fs.readdirSync('docs/sub');",
      "execFileSync('git', ['ls-files', 'docs/gl']); execFileSync('git', ['show', 'HEAD:docs/q.md']);",
      "execFileSync(process.execPath, ['tools/kid.mjs']);",
    ].join('\n'));
    g('add', '-A'); g('commit', '-q', '-m', 'one');
    const out = join(tmp, 'trace.out'); writeFileSync(out, '');
    const r = spawnSync(process.execPath, ['tools/t.mjs'], { cwd: tmp, encoding: 'utf8', windowsHide: true, timeout: 60_000, env: { ...process.env, NODE_OPTIONS: `--import ${pathToFileURL(HOOK).href}`, TRACE_OUT: out, TRACE_ROOT: tmp } });
    ok(r.status === 0, `traced script runs: ${r.stderr}`);
    const tr = new Set(readFileSync(out, 'utf8').split(/\r?\n/).filter(Boolean));
    for (const p of ['docs/a.md', 'docs/p.md', 'docs/sub', 'docs/gl', 'docs/q.md', 'tools/lib.mjs', 'tools/t.mjs', 'docs/b.md']) ok(tr.has(p), `hook records ${p} (sync, promises, readdir, git args, HEAD:path, module load, node child): ${[...tr].join(' ')}`);
    ok(!tr.has('docs/sub/d.md') && !tr.has('docs'), 'hook records nothing it did not read');
    const ix = treeIndex(tmp);
    const nw = narrow(['docs', 'tools'], ['docs/a.md', 'docs/sub', 'docs/sub/c.md', 'tools/t.mjs'], ix);
    ok(JSON.stringify(nw.docs) === JSON.stringify(['docs/a.md', 'docs/sub']) && JSON.stringify(nw.tools) === '["tools/t.mjs"]', `narrow: a listed dir covers its files, per top: ${JSON.stringify(nw)}`);
    ok(!('docs' in narrow(['docs'], ['docs/a.md', 'docs'], ix)), 'narrow: the top itself read -> broad');
    ok(!('docs' in narrow(['docs'], ['docs/zz.md'], ix)), 'narrow: a path whose git prefix is the top -> broad');
    ok(JSON.stringify(narrow(['docs'], ['docs/sub/zz.md', 'tools/t.mjs'], ix).docs) === '["docs/sub"]', 'narrow: a missing file maps to its git dir');
    ok(JSON.stringify(narrow(['docs'], ['docsx/q.md'], ix).docs) === '[]', 'narrow: a sibling dir with the same name prefix is not under the top');
    ok(JSON.stringify(narrow(['docs'], ['tools/t.mjs'], ix).docs) === '[]', 'narrow: nothing read under the top -> empty list');
  } finally { rmSync(tmp, { recursive: true, force: true }); }
  console.log('selftest-trace self-check ok');
}

if (import.meta.filename === resolve(process.argv[1] ?? '')) {
  const { values } = parseArgs({ options: { 'self-check': { type: 'boolean' }, stale: { type: 'boolean' }, only: { type: 'string', multiple: true }, root: { type: 'string' } } });
  const root = resolve(values.root ?? join(import.meta.dirname, '..'));
  if (values['self-check']) await selfCheck();
  else if (values.stale) stale(root);
  else if (!existsSync(HOOK)) { console.error(`missing ${HOOK}`); process.exit(1); }
  else await generate(root, values.only ?? []);
}
