// Pre-run check of a queue against the builds it pins (2026-12-04: ~65% of the day's FAIL/hollow jobs were harness bugs: required
// log regexes written from source that no longer matched how the pinned build words the line, and builds pinned before a fix).
// Deterministic, no game, no model review:
//   a. log rules: every extraAsi.logRequire (atlas.log) and job logRequire (ts3native.log) regex must be able to match one line the
//      pinned binaries can write. Sources: the build's log-formats.json manifest when present (next to the asi), else the asi's
//      ASCII/UTF-8 strings (printf formats) and the pinned packages' managed #US strings (C# literals, "{0}" formats, concatenation
//      fragments). Regex and line language are intersected as NFAs (regex-intersect.ts). Required rule with no match = FAIL; one
//      that matches only by running its words through a %s / {n} value = WARN; forbid rule with no possible match = WARN (a
//      silent no-op) unless listed in preflightGone (queue or job: regexes of messages expected to be gone).
//   b. pins: extraAsi.sha256 against the file, every modSet set.json files[].sha256 against the package; the asi's and the
//      package's build commits (version line "commit <sha>", Atlas >= 0.3.21+commit stamp) must agree.
//   c. atlasRequires (queue or job): Atlas commits the build must contain. Proof: the commit stamp in the asi / package /
//      manifest (git merge-base --is-ancestor in the Atlas repo), else commits named in the modSet set.json note; a build stamp
//      older than the commit's author date = FAIL; otherwise unproven = WARN.
// Exit 1 on FAIL. queue.ts (--dry-run and at start) and chain.ts (start, and before each queue it runs) call preflight().
//   node tools/harness/preflight.ts <queue.json> [--cwd <repo root>] [--all] [--json]
//   node tools/harness/preflight.ts --self-check
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { basename, dirname, join, resolve } from 'node:path';
import { parseArgs } from 'node:util';
import { csFormatToRegex, escapeRe, isCsFormat, lineNfa, literalWords, minWildLetters, printfToRegex, ruleAnchor, ruleLetters, ruleNfa, ruleWords, Unsupported, WILD } from './regex-intersect.ts';
import { s3saImages } from '../extract-assemblies.ts';

const HERE = import.meta.dirname, ROOT = resolve(HERE, '..', '..');
export type Level = 'OK' | 'WARN' | 'FAIL';
export type Row = { job: string; level: Level; what: string };
export const PREFLIGHT_EXIT = 4; // queue.ts exit code when preflight refuses the queue (chain.ts logs FAIL-preflight)

// ---- strings of a build ----
type Src = { file: string; kind: 'native' | 'managed'; strings: string[] };
const cache = new Map<string, Src>();
const sha = (f: string) => createHash('sha256').update(readFileSync(f)).digest('hex');
// printable runs (tab, 0x20-0x7E, UTF-8 bytes) of >= 4 chars, decoded as UTF-8 (ts3native / atlas write "§" as C2 A7)
export function nativeStrings(buf: Buffer): string[] {
  const out: string[] = []; let s = -1;
  for (let i = 0; i <= buf.length; i++) {
    const b = i < buf.length ? buf[i] : 0, ok = b === 9 || (b >= 0x20 && b !== 0x7f);
    if (ok && s < 0) s = i; else if (!ok && s >= 0) { if (i - s >= 4) out.push(buf.toString('utf8', s, i)); s = -1; }
  }
  return out;
}
// #US heap of a .NET image: every user string (C# literal; constants are folded by csc)
export function userStrings(img: Buffer): string[] {
  const pe = img.readUInt32LE(0x3c), nSec = img.readUInt16LE(pe + 6), opt = pe + 24, secs = opt + img.readUInt16LE(pe + 20);
  const off = (rva: number) => { for (let i = 0; i < nSec; i++) { const s = secs + i * 40, va = img.readUInt32LE(s + 12); if (rva >= va && rva < va + Math.max(img.readUInt32LE(s + 8), img.readUInt32LE(s + 16))) return rva - va + img.readUInt32LE(s + 20); } throw new Error(`rva 0x${rva.toString(16)} in no section`); };
  const md = off(img.readUInt32LE(off(img.readUInt32LE(opt + 96 + 14 * 8)) + 8));
  let p = md + 16 + img.readUInt32LE(md + 12) + 2; const n = img.readUInt16LE(p); p += 2;
  let us = 0, usLen = 0;
  for (let i = 0; i < n; i++) {
    const o = img.readUInt32LE(p), size = img.readUInt32LE(p + 4), e = img.indexOf(0, p + 8), name = img.toString('latin1', p + 8, e);
    if (name === '#US') { us = md + o; usLen = size; }
    p = p + 8 + ((e - (p + 8) + 4) & ~3);
  }
  const out: string[] = [];
  for (let q = us + 1; q < us + usLen;) {
    const b = img[q]; let len: number, hl: number;
    if (!(b & 0x80)) { len = b; hl = 1; } else if ((b & 0xc0) === 0x80) { len = ((b & 0x3f) << 8) | img[q + 1]; hl = 2; } else { len = ((b & 0x1f) << 24) | (img[q + 1] << 16) | (img[q + 2] << 8) | img[q + 3]; hl = 4; }
    if (!len) { q += hl; continue; }
    out.push(img.toString('utf16le', q + hl, q + hl + len - 1));
    q += hl + len;
  }
  return out;
}
function source(file: string, kind: 'native' | 'managed'): Src {
  const st = statSync(file), k = `${kind}:${file}:${st.size}:${st.mtimeMs}`; let s = cache.get(k);
  if (!s) {
    // managed lines reach atlas.log through IcAtlasLog, which writes every char outside 0x20-0x7E as '_'
    const strings = kind === 'native' ? nativeStrings(readFileSync(file)) : s3saImages(file).flatMap(i => i.img ? userStrings(i.img) : []).map(x => x.replace(/[^\x20-\x7e]/g, '_'));
    cache.set(k, s = { file, kind, strings });
  }
  return s;
}

// ---- line languages ----
// a format line: native = any prefix (module tag) + the printf format; managed = a String.Format string with any prefix/suffix
type Cand = { text: string; lineRe: string; managed: boolean };
function candidates(srcs: Src[], manifest: Manifest | null): Cand[] {
  if (manifest) return manifest.formats.map(f => {
    const body = f.regex ?? (f.kind === 'printf' || !f.kind ? printfToRegex(f.format) : isCsFormat(f.format) ? csFormatToRegex(f.format) : escapeRe(f.format));
    return { text: f.format, lineRe: (f.prefix ? escapeRe(f.prefix) : WILD + '*') + body, managed: !!f.partial || f.kind === 'concat' };
  });
  return srcs.flatMap(s => s.strings.map(t => s.kind === 'native' ? { text: t, lineRe: WILD + '*' + printfToRegex(t), managed: false }
    : { text: t, lineRe: isCsFormat(t) ? csFormatToRegex(t) : escapeRe(t), managed: true }));
}
const hasWord = (t: string, words: string[]) => !words.length || words.some(w => t.includes(w));
// value between concatenated managed fragments: a short token (number, name, id); WILD-marked so strict search never lets it
// stand for a word the fragments spell out
const VALUE = `${WILD}*`;
const COVER = 0.6, COVER_FAIL = 0.75; // share of the rule's letters a match may take from values ("none", a path, a set name): above COVER = WARN, above COVER_FAIL = FAIL
type Verdict = 'strict' | 'loose' | 'none' | 'unsupported';
const texts = new WeakMap<Cand[], string>(), textOf = (c: Cand[]) => { let t = texts.get(c); if (t === undefined) texts.set(c, t = c.map(x => x.text).join('\n')); return t; };
export function matchRule(re: string, cands: Cand[]): { v: Verdict; why?: string } {
  let r; try { r = ruleNfa(re); } catch (e) { return { v: 'unsupported', why: (e as Error).message }; }
  const words = ruleWords(re), pool = cands.filter(c => hasWord(c.text, words));
  // a lower-case rule word that no string of the build holds was removed or reworded ("Rd registry census"); CamelCase and
  // upper-case words may be runtime values (set, world, type names) and only lower the verdict to loose below
  const all = textOf(cands), gone = words.filter(w => !all.includes(w));
  if (gone.some(w => /^[a-z]+$/.test(w))) return { v: 'none', why: `no build string holds "${gone.filter(w => /^[a-z]+$/.test(w)).join('", "')}"` };
  // Coverage: the fewest rule-literal letters a common line must take from %s / {n} values (minWildLetters). A generic
  // "atlas:rebase %s" logger can spell any line; a real format spells most of the rule itself. The module tag in front
  // ("atlas:rebase ", written by the module's logger, not the format) is not counted.
  const tagLetters = (/^\^?(\w+:[\w-]+) /.exec(re)?.[1].match(/[A-Za-z]/g) ?? []).length;
  const total = Math.max(1, ruleLetters(re) - tagLetters);
  let best = Infinity;
  try {
    for (const c of pool.filter(c => !c.managed || isCsFormat(c.text))) {
      const k = minWildLetters(r, lineNfa(c.lineRe)); if (k < Infinity) best = Math.min(best, Math.max(0, k - tagLetters));
      if (best === 0) break;
    }
    // managed concatenation: (fragment | value)*, fragments = pool strings plus short glue (", ", ")", " "). Fragments in any
    // order can spell nearly anything, so the rule's longest run of literal words must sit inside one managed string.
    const anchor = ruleAnchor(re), mtext = cands.filter(c => c.managed);
    const frags = [...new Set([...pool, ...cands.filter(c => c.managed && c.text.length <= 3)].filter(c => c.managed).map(c => c.lineRe))];
    if (best > 0 && frags.length && (!anchor || mtext.some(c => c.text.includes(anchor)))) {
      const k = minWildLetters(r, lineNfa(`(?:${[...frags.map(f => `(?:${f})`), VALUE].join('|')})*`)); if (k < Infinity) best = Math.min(best, k);
    }
  } catch (e) { if (e instanceof Unsupported) return { v: 'unsupported', why: e.message }; throw e; }
  if (process.env.PREFLIGHT_DEBUG) console.error(`cover ${best}/${total} /${re}/`);
  const why = `${best} of ${total} rule letters only from %s/{n} values`;
  return best <= COVER * total ? { v: 'strict' } : best <= COVER_FAIL * total ? { v: 'loose', why } : { v: 'none', why: best < Infinity ? why : undefined };
}

// ---- manifest (boundless-atlas docs/handoff/log-formats-manifest-1204.md): log-formats.json next to atlas.asi ----
type Manifest = { commit?: string; built?: string; formats: { id?: string; file?: string; kind?: string; prefix?: string; format: string; regex?: string; partial?: boolean }[] };
function readManifest(asi: string): Manifest | null {
  const f = join(dirname(asi), 'log-formats.json');
  if (!existsSync(f)) return null;
  const m = JSON.parse(readFileSync(f, 'utf8'));
  if (!Array.isArray(m?.formats)) throw new Error(`${f}: no formats list`);
  return m;
}

// ---- commits ----
const COMMIT_RE = /\bcommit ([0-9a-f]{7,40})(-dirty)?\b/;
export const buildCommit = (strings: string[], first: RegExp) => { for (const s of strings) if (first.test(s)) { const m = COMMIT_RE.exec(s); if (m) return { sha: m[1], dirty: !!m[2] }; } return null; };
// "built Dec  4 2026 21:21:20" (__DATE__ __TIME__, local time of the build machine)
export const buildStamp = (strings: string[]) => { for (const s of strings) { const m = /^atlas \d+\.\d+\.\d+ .*built (\w{3} [ \d]\d \d{4}) (\d\d:\d\d:\d\d)/.exec(s); if (m) { const t = Date.parse(`${m[1].replace(/\s+/g, ' ')} ${m[2]}`); if (!isNaN(t)) return t; } } return null; };
function git(repo: string, args: string[]): string | null { try { return execFileSync('git', ['-C', repo, ...args], { windowsHide: true, encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'], timeout: 20000 }).trim(); } catch { return null; } }
const isAncestor = (repo: string, a: string, b: string) => { try { execFileSync('git', ['-C', repo, 'merge-base', '--is-ancestor', a, b], { windowsHide: true, stdio: 'ignore', timeout: 20000 }); return true; } catch { return false; } };

// ---- paths ----
const mainRoot = (() => { const c = git(ROOT, ['rev-parse', '--path-format=absolute', '--git-common-dir']); return c ? dirname(c) : ROOT; })();
const repoOf = (f: string) => { for (let d = dirname(resolve(f)); ; d = dirname(d)) { if (existsSync(join(d, '.git'))) return d; if (dirname(d) === d) return ROOT; } };
const pathIn = (root: string, p: string) => { const a = resolve(root, p); if (existsSync(a) || !/^game-copy[\\/]/.test(p)) return a; const b = resolve(mainRoot, p); return existsSync(b) ? b : a; };
export const atlasRepo = () => process.env.ATLAS_REPO ?? resolve(mainRoot, '..', 'boundless-atlas');

export type Opts = { cwd?: string; atlasRepo?: string };
export function preflight(queueFile: string, o: Opts = {}): Row[] {
  const q = JSON.parse(readFileSync(queueFile, 'utf8')), jobs: any[] = Array.isArray(q) ? q : q.jobs, top = Array.isArray(q) ? {} : q;
  const root = o.cwd ?? repoOf(queueFile), repo = o.atlasRepo ?? atlasRepo(), rows: Row[] = [];
  for (const j of jobs) {
    const add = (level: Level, what: string) => rows.push({ job: j.id, level, what });
    const gone: string[] = [...(top.preflightGone ?? []), ...(j.preflightGone ?? [])];
    // b. pins
    let atlasSrcs: Src[] = [], manifest: Manifest | null = null, asiStrings: string[] = [], pkgStrings: string[] = [];
    if (j.extraAsi?.asi) {
      const asi = pathIn(root, j.extraAsi.asi);
      if (!existsSync(asi)) add('FAIL', `pin: extraAsi ${j.extraAsi.asi} missing`);
      else {
        const h = sha(asi);
        if (j.extraAsi.sha256 && h !== j.extraAsi.sha256.toLowerCase()) add('FAIL', `pin: extraAsi ${j.extraAsi.asi} sha256 ${h.slice(0, 8)}, queue pins ${j.extraAsi.sha256.slice(0, 8)}`);
        else add('OK', `pin: extraAsi sha256 ${h.slice(0, 8)}${j.extraAsi.sha256 ? '' : ' (no pin in the queue)'}`);
        atlasSrcs.push(source(asi, 'native')); asiStrings = atlasSrcs[0].strings;
        try { manifest = readManifest(asi); } catch (e) { add('WARN', `manifest: ${(e as Error).message}`); }
      }
    }
    let setNote = '';
    if (j.modSet) {
      const dir = pathIn(root, j.modSet), sj = join(dir, 'set.json');
      if (!existsSync(sj)) add('FAIL', `pin: ${j.modSet}/set.json missing`);
      else {
        const s = JSON.parse(readFileSync(sj, 'utf8')); setNote = String(s.note ?? '');
        for (const f of s.files ?? []) {
          const p = join(dir, f.file);
          if (!existsSync(p)) { add('FAIL', `pin: ${j.modSet}/${f.file} missing`); continue; }
          const h = sha(p);
          if (f.sha256 && h !== String(f.sha256).toLowerCase()) add('FAIL', `pin: ${f.file} sha256 ${h.slice(0, 8)}, set.json pins ${String(f.sha256).slice(0, 8)}`);
          if (/\.package$/i.test(f.file) && (f.mod === 'atlas' || /atlas/i.test(f.file))) { const src = source(p, 'managed'); atlasSrcs.push(src); pkgStrings.push(...src.strings); }
        }
      }
    }
    // a. log rules
    const ruleSets: { log: string; req: Record<string, number>; forb: Record<string, number>; srcs: Src[]; manifest: Manifest | null }[] = [];
    if (j.extraAsi && atlasSrcs.length) ruleSets.push({ log: 'atlas.log', req: j.extraAsi.logRequire ?? {}, forb: j.extraAsi.logForbid ?? {}, srcs: atlasSrcs, manifest });
    if (j.logRequire || j.logForbid) {
      const ps = [j.asi, j.fixesPackage, j.agentPackage ?? top.agentPackage].filter((p: any) => typeof p === 'string' && p !== 'tested').map((p: string) => pathIn(root, p));
      const srcs = ps.filter(existsSync).map(p => source(p, /\.asi/i.test(basename(p)) ? 'native' : 'managed'));
      if (srcs.some(s => s.kind === 'native')) ruleSets.push({ log: 'ts3native.log', req: j.logRequire ?? {}, forb: j.logForbid ?? {}, srcs, manifest: null });
      else add('WARN', 'ts3native.log rules not checked (asi "tested" or missing)');
    }
    for (const rs of ruleSets) {
      const cands = candidates(rs.srcs, rs.manifest);
      for (const [re, min] of Object.entries(rs.req)) {
        if (min <= 0) continue;
        const m = matchRule(re, cands);
        if (m.v === 'strict') add('OK', `${rs.log} require /${re}/`);
        else if (m.v === 'loose') add('WARN', `${rs.log} require /${re}/ matches only through a %s/{n} value (moved or reworded string?)`);
        else if (m.v === 'unsupported') add('WARN', `${rs.log} require /${re}/ not checked (${m.why})`);
        else add('FAIL', `${rs.log} require /${re}/ matches no format in the pinned build${m.why ? ` (${m.why})` : ''}`);
      }
      for (const re of Object.keys(rs.forb)) {
        const m = matchRule(re, cands);
        if (m.v !== 'strict' && m.v !== 'unsupported' && !gone.includes(re)) add('WARN', `${rs.log} forbid /${re}/ ${m.v === 'none' ? 'matches no format in the build' : 'matches only through a %s/{n} value'}: likely a silent no-op (preflightGone lists expected ones)`);
        else if (m.v === 'unsupported') add('WARN', `${rs.log} forbid /${re}/ not checked (${m.why})`);
        else add('OK', `${rs.log} forbid /${re}/`);
      }
    }
    // b. asi and package built from the same commit
    const asiC = buildCommit(asiStrings, /^atlas \d+\.\d+/), pkgC = buildCommit(pkgStrings, /^atlas:script pkg=/), manC = manifest?.commit ? { sha: manifest.commit.replace(/-dirty$/, ''), dirty: /-dirty$/.test(manifest.commit) } : null;
    if (asiC && pkgC && !(asiC.sha.startsWith(pkgC.sha) || pkgC.sha.startsWith(asiC.sha))) add('FAIL', `pin: atlas.asi commit ${asiC.sha} but atlas.package commit ${pkgC.sha}`);
    for (const [w, c] of [['atlas.asi', asiC], ['atlas.package', pkgC]] as const) if (c?.dirty) add('WARN', `pin: ${w} built from a dirty tree (${c.sha}-dirty)`);
    // c. required commits
    const req: string[] = [...(top.atlasRequires ?? []), ...(j.atlasRequires ?? [])];
    if (req.length) {
      const stamped = [asiC, pkgC, manC].filter(Boolean).map(c => c!.sha), noted = [...new Set(setNote.match(/\b[0-9a-f]{7,40}\b/g) ?? [])], stamp = buildStamp(asiStrings);
      for (const r of req) {
        if (git(repo, ['cat-file', '-e', `${r}^{commit}`]) === null) { add('WARN', `atlasRequires ${r}: not in ${repo} (git fetch?)`); continue; }
        if (stamped.length) { const bad = stamped.filter(s => !isAncestor(repo, r, s)); add(bad.length ? 'FAIL' : 'OK', `atlasRequires ${r}: ${bad.length ? `NOT in the build commit ${bad.join(', ')}` : `in the build commit ${stamped[0]}`}`); continue; }
        const via = noted.find(n => isAncestor(repo, r, n));
        if (via) { add('OK', `atlasRequires ${r}: in ${via} (set.json note; build has no commit stamp)`); continue; }
        const at = Number(git(repo, ['log', '-1', '--format=%at', r])) * 1000;
        if (stamp && at && at > stamp) add('FAIL', `atlasRequires ${r}: authored ${new Date(at).toISOString()} after the asi build stamp ${new Date(stamp).toISOString()}`);
        else add('WARN', `atlasRequires ${r}: not provable (no commit stamp, set.json note names ${noted.join(', ') || 'no commit'})`);
      }
    }
  }
  return rows;
}

export function report(rows: Row[], all = false): string[] {
  const out: string[] = [], jobs = [...new Set(rows.map(r => r.job))];
  for (const j of jobs) {
    const rs = rows.filter(r => r.job === j), n = (l: Level) => rs.filter(r => r.level === l).length;
    out.push(`${j}: ${n('FAIL') ? 'FAIL' : n('WARN') ? 'WARN' : 'OK'} (${n('OK')} ok, ${n('WARN')} warn, ${n('FAIL')} fail)`);
    for (const r of rs) if (all || r.level !== 'OK') out.push(`  ${r.level.padEnd(4)} ${r.what}`);
  }
  return out;
}
export const failed = (rows: Row[]) => rows.some(r => r.level === 'FAIL');

// ---- self-check: fixtures for a stale regex, a moved string, a wrong sha, a missing commit, a forbid with no match ----
function selfCheck() {
  const d = mkdtempSync(join(tmpdir(), 'preflight-'));
  try {
    const asiBytes = Buffer.concat([Buffer.from([0, 1, 2]), Buffer.from('atlas 0.3.21 p1=%d built Dec  4 2026 10:00:00, %s link stamp 0x%08X, commit abc1234\0', 'latin1'),
      Buffer.from('atlas:rebase self-check: %s (%d checks, %d failed)\0x\0save bracket: SaveGame %s, travel start ok\0', 'latin1'),
      Buffer.from('precheck slide: dropped column items %d (parked objects\' items %d), unmapped holders %d%s%s\0', 'latin1'),
      Buffer.from('G map sites %d/%d\0Strip \xc2\xa78.8 ok\0', 'latin1')]);
    assert.ok(nativeStrings(asiBytes).includes('Strip §8.8 ok'), 'UTF-8 string');
    mkdirSync(join(d, 'b')); writeFileSync(join(d, 'b', 'atlas.asi'), asiBytes);
    const h = createHash('sha256').update(asiBytes).digest('hex');
    const job = (x: any) => ({ id: 'j', asi: 'tested', extraAsi: { asi: 'b/atlas.asi', sha256: h, ...x } });
    const run = (jobs: any[], top: any = {}) => preflight((writeFileSync(join(d, 'q.json'), JSON.stringify({ ...top, jobs })), join(d, 'q.json')), { cwd: d, atlasRepo: d });
    const lv = (rows: Row[], what: RegExp) => rows.find(r => what.test(r.what))?.level;
    const r1 = run([job({ logRequire: {
      '^atlas 0\\.3\\.21 p1=\\d+ built .*, TS3W\\.exe link stamp 0x[0-9A-F]{8}$': 1,   // stale: commit field appended
      '^atlas 0\\.3\\.21 p1=\\d+ built .*, TS3W\\.exe link stamp 0x[0-9A-F]{8}, commit ': 1,
      '^atlas:rebase self-check: PASS \\(\\d+ checks, 0 failed\\)$': 1,
      'save bracket: SaveGame ok$': 1,                                                   // stale: ", travel start ok" appended
      'items \\d+, unmapped holders': 1,                                                 // moved string (only via %s)
      'G map sites 5/5': 1, 'Strip §8\\.8 ok': 1, 'Rd registry census': 1,                // census line removed
      'a(?x)': 1 }, logForbid: { '^atlas:rebase RESULT FAIL ': 0, '^atlas:rebase self-check: FAIL': 0, '^gone line': 0 } })], { preflightGone: ['^gone line'] });
    assert.equal(lv(r1, /link stamp 0x\[0-9A-F\]\{8\}\$/), 'FAIL', 'stale $ anchor');
    assert.equal(lv(r1, /, commit /), 'OK');
    assert.equal(lv(r1, /self-check: PASS/), 'OK');
    assert.equal(lv(r1, /SaveGame ok\$/), 'FAIL', 'stale regex');
    assert.equal(lv(r1, /unmapped holders/), 'FAIL', 'moved string: only a %s could spell it');
    assert.equal(lv(r1, /G map sites/), 'OK'); assert.equal(lv(r1, /Strip/), 'OK');
    assert.equal(lv(r1, /census/), 'FAIL', 'removed line');
    assert.equal(lv(r1, /\(\?x\)/), 'WARN', 'unparsed rule not checked');
    assert.equal(lv(r1, /RESULT FAIL/), 'WARN', 'forbid with no match');
    assert.equal(lv(r1, /self-check: FAIL/), 'OK', 'forbid that can match');
    assert.equal(lv(r1, /gone line/), 'OK', 'preflightGone');
    assert.equal(lv(r1, /pin: extraAsi/), 'OK');
    const r2 = run([{ ...job({}), extraAsi: { asi: 'b/atlas.asi', sha256: '0'.repeat(64) } }]);
    assert.equal(lv(r2, /pin: extraAsi/), 'FAIL', 'wrong sha'); assert.ok(failed(r2));
    // managed: concatenated fragments, a "{0}" format, '_' for non-ASCII
    const cands = candidates([{ file: 'p', kind: 'managed', strings: ['hub: slide check: window x [', ', ', '), Sims in the dropped column ', ' (household scope ', '), position unreadable ', 'rings script ready (rings-7)', 'load {0} done in {1} ms', 'docs _8'] }], null);
    assert.equal(matchRule('Sims in the dropped column \\d+ \\(household scope 0\\), position unreadable 0', cands).v, 'strict');
    assert.equal(matchRule('Sims in the dropped column \\d+ \\(household scope 0\\), refused \\d+', cands).v, 'none', 'stale managed');
    assert.equal(matchRule('rings script ready \\(rings-7\\)', cands).v, 'strict');
    assert.equal(matchRule('rings script ready \\(rings-6\\)', cands).v, 'none');
    assert.equal(matchRule('^load \\w+ done in \\d+ ms$', cands).v, 'strict');
    // missing commit: a git repo with two commits, the build stamped with the first
    const g = join(d, 'atlas'); mkdirSync(g);
    const gx = (...a: string[]) => execFileSync('git', ['-C', g, '-c', 'user.name=t', '-c', 'user.email=t@t', ...a], { windowsHide: true, encoding: 'utf8' }).trim();
    gx('init', '-q'); writeFileSync(join(g, 'f'), '1'); gx('add', 'f'); gx('commit', '-qm', 'a'); const c1 = gx('rev-parse', '--short=7', 'HEAD');
    writeFileSync(join(g, 'f'), '2'); gx('commit', '-qam', 'b'); const c2 = gx('rev-parse', '--short=7', 'HEAD');
    writeFileSync(join(d, 'b', 'atlas.asi'), asiBytes.toString('latin1').replace('abc1234', c1), 'latin1');
    const h2 = sha(join(d, 'b', 'atlas.asi'));
    const r3 = preflight((writeFileSync(join(d, 'q.json'), JSON.stringify({ atlasRequires: [c2], jobs: [{ id: 'j', asi: 'tested', atlasRequires: [c1], extraAsi: { asi: 'b/atlas.asi', sha256: h2 } }] })), join(d, 'q.json')), { cwd: d, atlasRepo: g });
    assert.equal(lv(r3, new RegExp(`atlasRequires ${c2}`)), 'FAIL', 'missing commit');
    assert.equal(lv(r3, new RegExp(`atlasRequires ${c1}`)), 'OK', JSON.stringify(r3));
    assert.ok(report(r3).some(l => /^j: FAIL/.test(l)));
  } finally { rmSync(d, { recursive: true, force: true }); }
  console.log('preflight self-check: ok');
}

if (process.argv[1]?.endsWith('preflight.ts')) {
  const { values, positionals } = parseArgs({ allowPositionals: true, options: { cwd: { type: 'string' }, all: { type: 'boolean' }, json: { type: 'boolean' }, 'self-check': { type: 'boolean' } } });
  if (values['self-check']) selfCheck();
  else {
    if (!positionals.length) { console.error('usage: node tools/harness/preflight.ts <queue.json>... [--cwd <repo root>] [--all] [--json]'); process.exit(2); }
    let bad = false;
    for (const f of positionals) {
      const rows = preflight(resolve(f), { cwd: values.cwd });
      bad ||= failed(rows);
      if (values.json) console.log(JSON.stringify({ queue: f, rows }));
      else { console.log(`preflight ${f}: ${failed(rows) ? 'FAIL' : 'ok'}`); for (const l of report(rows, values.all)) console.log(l); }
    }
    process.exit(bad ? 1 : 0);
  }
}
