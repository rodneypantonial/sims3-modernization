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
//   d. pack (docs/906 §5): a job with "pack" must be a short independent fix-check (spool.ts packRefusals); a forbidden kind = FAIL.
// Exit 1 on FAIL. queue.ts (--dry-run and at start) and chain.ts (start, and before each queue it runs) call preflight().
//   node tools/harness/preflight.ts <queue.json> [--cwd <repo root>] [--all] [--json]
//   node tools/harness/preflight.ts --self-check
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { tmpdir } from 'node:os';
import { basename, dirname, join, resolve } from 'node:path';
import { parseArgs } from 'node:util';
import { csFormatToRegex, escapeRe, isCsFormat, lineNfa, literalWords, minWildLetters, printfToRegex, ruleAnchor, ruleLetters, ruleNfa, rulePairs, ruleWords, Unsupported, WILD } from './regex-intersect.ts';
import { s3saImages } from '../extract-assemblies.ts';
import { packRefusals } from './spool.ts';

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
    // boundless-atlas regex is the whole line (^...$, prefix included): prefix + regex doubled the prefix, so no rule matched a
    // manifest format and every rule fell back to "joined at run time" WARN (2026-12-04). Lazy holes (.*?) read as greedy.
    if (f.regex) return { text: f.format, lineRe: f.regex.replace(/^\^/, '').replace(/(?<!\\)\$$/, '').replace(/\*\?/g, '*'), managed: !!f.partial || f.kind === 'concat' };
    const body = f.kind === 'printf' || !f.kind ? printfToRegex(f.format) : isCsFormat(f.format) ? csFormatToRegex(f.format) : escapeRe(f.format);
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
// relaxed: concatenation without the one-string anchor gate (a line joined at run time from pieces, "p1: RESULT " + "PASS drop " + n);
// used only to lower a FAIL to WARN, never to pass a rule
export function matchRule(re: string, cands: Cand[], relaxed = false): { v: Verdict; why?: string } {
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
    if (best > 0 && frags.length && (relaxed || !anchor || mtext.some(c => c.text.includes(anchor)))) {
      const k = minWildLetters(r, lineNfa(`(?:${[...frags.map(f => `(?:${f})`), VALUE].join('|')})*`)); if (k < Infinity) best = Math.min(best, Math.max(0, k - tagLetters));   // the module tag comes from the logger here too
    }
  } catch (e) { if (e instanceof Unsupported) return { v: 'unsupported', why: e.message }; throw e; }
  if (process.env.PREFLIGHT_DEBUG) console.error(`cover ${best}/${total} /${re}/`);
  const why = `${best} of ${total} rule letters only from %s/{n} values`;
  return best <= COVER * total ? { v: 'strict' } : best <= COVER_FAIL * total ? { v: 'loose', why } : { v: 'none', why: best < Infinity ? why : undefined };
}

// ---- required rule verdict ----
// strict = OK; a %s/{n}-only match = WARN. No match in the line formats: a line built at run time (a manifest `partial` format, or
// managed pieces joined in code: "p1: RESULT " + r, "Fog tile " + name + ": stage " + StageName(s)) cannot be checked = WARN,
// but only when every lower-case rule word is in the build's own strings; a word no string holds ("Rd registry census") = FAIL.
export type Partial = { where: string; segs: unknown[] };
export function requireLevel(re: string, cands: Cand[], bin: Cand[], partials: Partial[] = [], lf: LF | null = null): { level: Level; why: string } {
  const m = matchRule(re, cands);
  if (m.v === 'strict') return { level: 'OK', why: '' };
  if (m.v === 'loose') return { level: 'WARN', why: 'matches only through a %s/{n} value (moved or reworded string?)' };
  if (m.v === 'unsupported') return { level: 'WARN', why: `not checked (${m.why})` };
  const fail = { level: 'FAIL' as Level, why: `matches no format in the pinned build${m.why ? ` (${m.why})` : ''}` };
  const r = matchRule(re, bin, true);
  if (r.v === 'none' && r.why?.startsWith('no build string')) return { ...fail, why: `matches no format in the pinned build (${r.why})` };
  const p = lf ? partials.find(x => { try { return lf.ruleMatches(re, x.segs); } catch { return false; } }) : undefined;
  if (p) return { level: 'WARN', why: `matches only a run-time-built (partial) format ${p.where}: not checkable` };
  if ((r.v === 'strict' || r.v === 'loose') && pieceCover(re, bin) >= PIECE_COVER) return { level: 'WARN', why: 'matches no whole format, only string pieces the build joins at run time: not checkable' };
  return fail;
}
// share of the rule's adjacent word pairs a joined line explains: one build string holds the pair as written ("PASS drop"), or the
// pair sits on a join: a build string that is a piece of the rule's own text ends at the first word and another starts at the
// second, one of them 2+ words ("atlas:save bracket SaveGame " + "ok"; "p1: RESULT " + "PASS drop "). Generic one-word fragments
// ("registry ", "census", "types") can spell a dead line word by word but explain few pairs ("Rd registry census: N root types
// with positions": 1 of 8). Fog tile x,z: stage general = 1 of 2 ("Fog tile" held; ": stage " + "general" both one word).
const PIECE_COVER = 0.5;
const WORD = /[A-Za-z0-9]*[A-Za-z][A-Za-z0-9]*/g, nWords = (s: string) => (s.match(WORD) ?? []).length;
const textSets = new WeakMap<Cand[], string[]>();
// offsets in run where piece s occurs with its last word ending at a (end) or its first word starting at b (start)
function pieceAt(run: string, s: string, at: number, end: boolean): boolean {
  const ws = [...s.matchAll(WORD)]; if (!ws.length) return false;
  const off = end ? ws[ws.length - 1].index + ws[ws.length - 1][0].length : ws[0].index;
  const i = at - off; return i >= 0 && run.startsWith(s, i);
}
export function pieceCover(re: string, bin: Cand[]): number {
  const pairs = rulePairs(re);
  if (!pairs.length) return 1;
  let texts = textSets.get(bin); if (!texts) textSets.set(bin, texts = [...new Set(bin.map(c => c.text))].filter(t => /[A-Za-z]/.test(t)));
  const all = textOf(bin), byRun = new Map<string, string[]>();
  const ok = pairs.filter(p => {
    if (all.includes(p.text)) return true;
    let ps = byRun.get(p.run); if (!ps) byRun.set(p.run, ps = texts!.filter(t => p.run.includes(t)));
    const l = ps.filter(s => pieceAt(p.run, s, p.a, true)), r = ps.filter(s => pieceAt(p.run, s, p.b, false));
    return l.length > 0 && r.length > 0 && [...l, ...r].some(s => nWords(s) >= 2);
  });
  if (process.env.PREFLIGHT_DEBUG) console.error(`pieces ${ok.length}/${pairs.length} /${re}/ missing ${pairs.filter(p => !ok.includes(p)).map(p => JSON.stringify(p.text)).join(' ')}`);
  return ok.length / pairs.length;
}

// ---- Atlas manifest matcher: boundless-atlas tools/log-formats.ts (ruleMatches, segsOf), reused, not re-implemented ----
type LF = { ruleMatches(rule: string, segs: unknown[]): boolean; segsOf(e: unknown): unknown[] };
const lfCache = new Map<string, LF | null>();
export function atlasMatcher(repo: string, ref?: string): LF | null {
  const k = `${repo}|${ref ?? ''}`; if (lfCache.has(k)) return lfCache.get(k)!;
  let mod: LF | null = null;
  try {
    // the working-tree copy, else the file at the manifest's commit / origin/main (an older checkout); copied as .mts so Node
    // loads it as ESM without a package.json
    const wt = join(repo, 'tools', 'log-formats.ts');
    let src = existsSync(wt) ? readFileSync(wt, 'utf8') : null;
    for (const r of [ref, 'origin/main', 'main']) if (!src && r) src = git(repo, ['show', `${r}:tools/log-formats.ts`]);
    if (src && /export function ruleMatches/.test(src)) {
      const f = join(tmpdir(), `preflight-log-formats-${createHash('sha256').update(src).digest('hex').slice(0, 12)}.mts`);
      if (!existsSync(f)) writeFileSync(f, src);
      mod = createRequire(import.meta.url)(f);
    }
  } catch { mod = null; }
  lfCache.set(k, mod); return mod;
}

// ---- manifest (boundless-atlas docs/handoff/log-formats-manifest-1204.md): log-formats.json next to atlas.asi ----
type Manifest = { commit?: string; built?: string; formats: { id?: string; file?: string; kind?: string; prefix?: string; format: string; regex?: string; partial?: boolean; gate?: string[]; fn?: string[] }[] };
function readManifest(asi: string): Manifest | null {
  const f = join(dirname(asi), 'log-formats.json');
  if (!existsSync(f)) return null;
  const m = JSON.parse(readFileSync(f, 'utf8'));
  if (!Array.isArray(m?.formats)) throw new Error(`${f}: no formats list`);
  return m;
}

// ---- commits ----
const COMMIT_RE = /\bcommit ([0-9a-f]{7,40})([-+]dirty)?\b/;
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

// ---- switch gates (boundless-atlas PR #83: log-formats.json `gate` per native format + `switches`) ----
// A required rule whose every matching format is gated off by the job's ini can never pass (2026-12-04: UH-5/6/7 lines required
// with [Rebase] SceneMaps/Effects/RoutePaths=0). A manifest without gates (built before PR #83) gets them by running the newest
// boundless-atlas tools/log-formats.ts over the manifest's commit (cached in tmpdir). Unknown conditions are WARN, never FAIL.
export type Switch = { section: string; key: string; def: number; ini: 'atlas' | 'ts3native'; cmp?: string; selfCalls?: string[] };
export type Gates = { switches: Record<string, Switch>; byId: Map<string, { gate: string[]; fn: string[] }>; note: string };
function gateTool(repo: string): { extract(src: unknown): Manifest & { switches?: Record<string, Switch> }; gitSrc(root: string, ref: string): unknown; hash: string } | null {
  const wt = join(repo, 'tools', 'log-formats.ts');
  let src = existsSync(wt) ? readFileSync(wt, 'utf8') : null;
  if (!src || !/export function gateOf/.test(src)) src = git(repo, ['show', 'origin/main:tools/log-formats.ts']);
  if (!src || !/export function gateOf/.test(src)) return null;
  const hash = createHash('sha256').update(src).digest('hex').slice(0, 12), f = join(tmpdir(), `preflight-log-formats-${hash}.mts`);
  if (!existsSync(f)) writeFileSync(f, src);
  try { return { ...createRequire(import.meta.url)(f), hash }; } catch { return null; }
}
const gateCache = new Map<string, Gates | string>();
export function gatesOf(manifest: Manifest, repo: string): Gates | string {   // string = why not known
  const own = manifest as Manifest & { switches?: Record<string, Switch> };
  if (own.switches) return { switches: own.switches, byId: new Map(manifest.formats.filter(f => f.id && f.gate).map(f => [f.id!, { gate: f.gate!, fn: f.fn ?? [] }])), note: '' };
  const c = manifest.commit?.replace(/[-+]dirty$/, '');
  if (!c) return 'manifest has no gates and no commit';
  const k = `${repo}|${c}`; if (gateCache.has(k)) return gateCache.get(k)!;
  let r: Gates | string;
  const t = gateTool(repo), disk = t && join(tmpdir(), `preflight-gates-${c}-${t.hash}.json`);   // keyed by tool too: a newer tool re-derives
  try {
    if (disk && existsSync(disk)) { const j = JSON.parse(readFileSync(disk, 'utf8')); r = { switches: j.switches, byId: new Map(j.byId), note: ' (gates from source at the build commit)' }; }
    else {
      if (!t || !disk) r = 'no boundless-atlas tools/log-formats.ts with gates (git fetch the Atlas repo?)';
      else if (git(repo, ['cat-file', '-e', `${c}^{commit}`]) === null) r = `build commit ${c} not in ${repo}`;
      else {
        const m = t.extract(t.gitSrc(repo, c));
        r = { switches: m.switches ?? {}, byId: new Map(m.formats.filter(f => f.id && f.gate).map(f => [f.id!, { gate: f.gate!, fn: f.fn ?? [] }])), note: ' (gates from source at the build commit)' };
        writeFileSync(disk, JSON.stringify({ switches: r.switches, byId: [...r.byId] }));
      }
    }
  } catch (e) { r = `gates not computed: ${(e as Error).message}`; }
  if (typeof r !== 'string' && manifest.commit && /dirty$/.test(manifest.commit)) r.note += ' (dirty build: gates of the commit)';
  gateCache.set(k, r); return r;
}
// slide kinds a job runs: "rebase slide|slidecheck dx dz" = one-way, "rebase dx dz" = round trip (Atlas.Rebase.Start args in run / repro steps)
export function slideModes(job: any, repros: any[] = []): { oneWay: boolean; roundTrip: boolean } | null {
  const ids = [job.run?.repro, ...(job.run?.repros ?? [])].filter(Boolean), strs: string[] = [];
  const walk = (x: any): void => { if (typeof x === 'string') { if (/^rebase /.test(x)) strs.push(x); } else if (x && typeof x === 'object') for (const [k, v] of Object.entries(x)) if (k !== 'note') walk(v); };
  walk(job.run); for (const r of repros) if (ids.includes(r.id)) walk(r.steps);
  const oneWay = strs.some(s => /^rebase (slide|slidecheck) -?\d+ -?\d+/.test(s)), roundTrip = strs.some(s => /^rebase -?\d+ -?\d+/.test(s));
  return oneWay || roundTrip ? { oneWay, roundTrip } : null;
}
const CMP: Record<string, (a: number, b: number) => boolean> = { '==': (a, b) => a === b, '!=': (a, b) => a !== b, '>=': (a, b) => a >= b, '<=': (a, b) => a <= b, '>': (a, b) => a > b, '<': (a, b) => a < b };
// a required rule with a bare d+ / s+ / w+ (no backslash: "Rd registry check: equal (registry d+ objects"): it can only match a literal letter d, never the real line
export const BARE_CLASS_RE = /(?<![\\\w])[dsw][+*]/;
export const COND_RE = /^(!?)(g_\w+)(?:(==|!=|>=|<=|>|<)(-?\d+))?$/, ONEWAY_RE = /^(!?)(?:[\w.]+\.)?oneWay$/;
// one format's gate under a job: off = why it can never run, unknown = switch-like conditions not evaluated
export function gateState(gate: string[], fn: string[], g: Gates, atlasIni: Record<string, unknown>, nativeIni: Record<string, unknown>, mode: { oneWay: boolean; roundTrip: boolean } | null, selfLine = false): { off: string[]; unknown: string[] } {
  const off: string[] = [], unknown: string[] = [];
  for (const c of gate) {
    const m = COND_RE.exec(c), w = ONEWAY_RE.exec(c);
    if (m) {
      const s = g.switches[m[2]];
      if (!s) { unknown.push(c); continue; }
      const k = `${s.section}.${s.key}`, ini = s.ini === 'atlas' ? atlasIni : nativeIni;
      const raw = ini[k] ?? (s.ini === 'atlas' ? s.def : undefined), v = Number(raw);
      if (raw === undefined || !Number.isFinite(v)) { unknown.push(c); continue; }
      const cm = s.cmp && /^(==|!=|>=|<=|>|<)(-?\d+)$/.exec(s.cmp), val = cm ? Number(CMP[cm[1]](v, Number(cm[2]))) : v;
      const truth = m[3] ? CMP[m[3]](val, Number(m[4])) : !!val;
      if ((m[1] === '!') !== truth) continue;
      const self = fn.filter(x => s.selfCalls?.includes(x));
      // Log() returns early under g_quiet unless the format starts with "self-check", and the boot self-check runs quiet (rebase.cpp): only a self-check line can come from it
      if (self.length && selfLine) unknown.push(`${c} (off by the ini, but the boot self-check sets it and calls ${self.join(', ')}: a line from the self-check would pass the rule)`);
      else off.push(`[${s.section}] ${s.key}=${raw}${ini[k] === undefined ? ' (default)' : ''} (${c})`);
    } else if (w && mode) {
      if (!w[1] && !mode.oneWay) off.push(`one-way only (${c}), the job runs only round trips`);
      if (w[1] && !mode.roundTrip) off.push(`round trip only (${c}), the job runs only one-way slides`);
    }
  }
  return { off, unknown };
}
// required rule -> FAIL when every matching manifest format is gated off, WARN when the rest are unknown
export function gateLevel(re: string, manifest: Manifest, g: Gates, atlasIni: Record<string, unknown>, nativeIni: Record<string, unknown>, mode: { oneWay: boolean; roundTrip: boolean } | null): { level: Level; why: string } | null {
  const fs = manifest.formats.filter(f => { const v = matchRule(re, candidates([], { formats: [f] })).v; return v === 'strict' || v === 'loose'; });
  if (!fs.length) return null;
  const st = fs.map(f => { const b = g.byId.get(f.id ?? ''); return gateState(b?.gate ?? f.gate ?? [], b?.fn ?? f.fn ?? [], g, atlasIni, nativeIni, mode, /self-check/i.test(f.regex ?? f.format ?? '')); });
  const offs = st.filter(s => s.off.length), selfs = st.filter(s => !s.off.length && s.unknown.some(u => /boot self-check/.test(u)));
  if (!offs.length && selfs.length === st.length) return { level: 'WARN', why: `gated off in this job but reachable from the boot self-check: ${[...new Set(selfs.flatMap(s => s.unknown))].join('; ')}${g.note}` };
  if (!offs.length) return null;
  const why = [...new Set(offs.flatMap(s => s.off))].join('; ');
  if (offs.length === st.length) return { level: 'FAIL', why: `gated off in this job: every matching format (${fs.length}) needs ${why}${g.note}` };
  if (st.every(s => s.off.length || s.unknown.length)) return { level: 'WARN', why: `${offs.length}/${fs.length} matching formats gated off (${why}), the rest behind unknown conditions ${[...new Set(st.flatMap(s => s.unknown))].join(', ')}${g.note}` };
  return null;
}

// "native version 28" in a rule (escaped or not, no \d): the literal the RB_VERSION read-back must equal
export const VERSION_RE = /native version (\d+)(?!\d|\\[dw]|[.[*+?{])/;
export const parseRbVersion = (src: string | null) => { const m = src && /^#define RB_VERSION (\d+)\b/m.exec(src); return m ? Number(m[1]) : null; };
const rbCache = new Map<string, number | null>();
export function rbVersion(repo: string, commit: string): number | null {
  const k = `${repo}|${commit}`;
  if (!rbCache.has(k)) rbCache.set(k, parseRbVersion(git(repo, ['show', `${commit}:native/atlas/rebase.cpp`])));
  return rbCache.get(k)!;
}

export type Opts = { cwd?: string; atlasRepo?: string };
// files queue.ts copies from the repo: the job's asi (not "tested"), iniBase, fixesPackage, agentPackage (job or queue top)
export function copySources(j: any, top: any = {}): [string, string][] {
  return ([['asi', j.asi], ['iniBase', j.iniBase], ['fixesPackage', j.fixesPackage], ['agentPackage', j.agentPackage ?? top.agentPackage]] as [string, unknown][])
    .filter((e): e is [string, string] => typeof e[1] === 'string' && !!e[1] && e[1] !== 'tested');
}
export function preflight(queueFile: string, o: Opts = {}): Row[] {
  const q = JSON.parse(readFileSync(queueFile, 'utf8')), jobs: any[] = Array.isArray(q) ? q : q.jobs, top = Array.isArray(q) ? {} : q;
  const root = o.cwd ?? repoOf(queueFile), repo = o.atlasRepo ?? atlasRepo(), rows: Row[] = [];
  let repros: any[] = []; try { repros = JSON.parse(readFileSync(join(root, 'tools', 'harness', 'repros.json'), 'utf8')); } catch { /* no repros: slide mode from run only */ }
  for (const j of jobs) {
    const add = (level: Level, what: string) => rows.push({ job: j.id, level, what });
    const gone: string[] = [...(top.preflightGone ?? []), ...(j.preflightGone ?? [])];
    // d. pack (docs/906 §5): only short independent fix-check jobs share a load; a forbidden kind fails the queue
    if (j.pack !== undefined) { const why = packRefusals(j, () => repros); add(why.length ? 'FAIL' : 'OK', why.length ? `pack ${j.pack}: refused: ${why.join('; ')}` : `pack ${j.pack}: allowed kind`); }
    // b0. every file the job copies into the game or the build folder must exist (queue.ts refuses these too, but only at its start)
    for (const [k, v] of copySources(j, top)) if (!existsSync(pathIn(root, v))) add('FAIL', `pin: ${k} ${v} missing`);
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
    const mode = slideModes(j, repros);
    for (const rs of ruleSets) {
      const cands = candidates(rs.srcs, rs.manifest), bin = rs.manifest ? candidates(rs.srcs, null) : cands;
      const gates = !Object.values(rs.req).some(n => n > 0) ? null : rs.manifest ? gatesOf(rs.manifest, repo) : rs.log === 'atlas.log' ? 'no log-formats.json next to the asi' : 'no log-format manifest for ts3native.log';
      if (typeof gates === 'string') add('WARN', `${rs.log} switch gates not checked: ${gates}`);
      const lf = rs.manifest?.formats.some(f => f.partial) ? (atlasMatcher(repo, rs.manifest.commit?.replace(/[-+]dirty$/, '')) ?? atlasMatcher(atlasRepo())) : null;
      const partials: Partial[] = lf ? rs.manifest!.formats.filter(f => f.partial).map(f => ({ where: `${f.file ?? '?'}:${(f as any).line ?? '?'}`, segs: lf.segsOf(f) })) : [];
      for (const [re, min] of Object.entries(rs.req)) {
        if (min <= 0) continue;
        if (BARE_CLASS_RE.test(re)) { add('FAIL', `${rs.log} require /${re}/ has a bare ${BARE_CLASS_RE.exec(re)![0]} without a backslash: it never matches the real line (\\d+ or \\s+?)`); continue; }
        let v = requireLevel(re, cands, bin, partials, lf);
        if (v.level !== 'FAIL' && gates && typeof gates !== 'string') { const gl = gateLevel(re, rs.manifest!, gates, j.extraAsi?.ini ?? {}, j.ini ?? {}, mode); if (gl && (gl.level === 'FAIL' || v.level === 'OK')) v = gl; }
        add(v.level, `${rs.log} require /${re}/${v.why ? ' ' + v.why : ''}`);
      }
      for (const re of Object.keys(rs.forb)) {
        const m = matchRule(re, cands), joined = m.v === 'none' && /run-time|joins at run time/.test(requireLevel(re, cands, bin, partials, lf).why);
        if (joined) add('OK', `${rs.log} forbid /${re}/ (can match a run-time-built line)`);
        else if (m.v !== 'strict' && m.v !== 'unsupported' && !gone.includes(re)) add('WARN', `${rs.log} forbid /${re}/ ${m.v === 'none' ? 'matches no format in the build' : 'matches only through a %s/{n} value'}: likely a silent no-op (preflightGone lists expected ones)`);
        else if (m.v === 'unsupported') add('WARN', `${rs.log} forbid /${re}/ not checked (${m.why})`);
        else add('OK', `${rs.log} forbid /${re}/`);
      }
    }
    // b. asi and package built from the same commit
    const asiC = buildCommit(asiStrings, /^atlas \d+\.\d+/), pkgC = buildCommit(pkgStrings, /^atlas:script pkg=/), manC = manifest?.commit ? { sha: manifest.commit.replace(/[-+]dirty$/, ''), dirty: /[-+]dirty$/.test(manifest.commit) } : null;
    if (asiC && pkgC && !(asiC.sha.startsWith(pkgC.sha) || pkgC.sha.startsWith(asiC.sha))) add('FAIL', `pin: atlas.asi commit ${asiC.sha} but atlas.package commit ${pkgC.sha}`);
    for (const [w, c] of [['atlas.asi', asiC], ['atlas.package', pkgC]] as const) if (c?.dirty) add('WARN', `pin: ${w} built from a dirty tree (${c.sha}-dirty)`);
    // d. read-back numbers: a rule's literal "native version N" vs the build's RB_VERSION (2026-12-04 R0 smoke: a repin left
    // "native version 26", the build logs 28; the manifest's %d let it through)
    const verRules = Object.entries(j.extraAsi?.logRequire ?? {}).filter(([re, n]) => n > 0 && VERSION_RE.test(re));
    if (verRules.length) {
      const bc = (manC ?? asiC ?? pkgC)?.sha, rb = bc ? rbVersion(repo, bc) : null;
      for (const [re] of verRules) {
        const want = Number(VERSION_RE.exec(re)![1]);
        if (rb === null) add('WARN', `atlas.log require /${re}/: native version not checked (build commit ${bc ?? 'unknown'}, no RB_VERSION in ${repo})`);
        else add(rb === want ? 'OK' : 'FAIL', `atlas.log require /${re}/: native version ${want}${rb === want ? '' : `, but the build (${bc}) has RB_VERSION ${rb}`}`);
      }
    }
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
    // Atlas PR #74 stamps: "+dirty" (and the older "-dirty"), none on older builds
    assert.deepEqual(buildCommit(['atlas:script pkg=3919ffa6 (script half loadA-5), commit 32596e6+dirty'], /^atlas:script pkg=/), { sha: '32596e6', dirty: true });
    assert.deepEqual(buildCommit(['atlas 0.3.21 p1=1 built x, TS3W.exe link stamp 0x4A5B6C7D, commit 19eb1df'], /^atlas \d/), { sha: '19eb1df', dirty: false });
    assert.equal(buildCommit(['atlas 0.3.21 p1=1 built x, TS3W.exe link stamp 0x4A5B6C7D'], /^atlas \d/), null);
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
    // run-time-built lines: pieces joined in code = WARN, a word no build string holds = FAIL (2026-12-04 false FAILs)
    const pieces = candidates([{ file: 'p', kind: 'managed', strings: ['p1: RESULT ', 'PASS drop ', 'FAIL drop left ', 'Fog tile ', ': stage ', 'general', ' (lots pending '] }], null);
    assert.equal(requireLevel(String.raw`^p1: RESULT PASS drop [1-9]\d*$`, pieces, pieces).level, 'WARN', 'joined p1 RESULT line');
    assert.equal(requireLevel(String.raw`Fog tile -?\d+,-?\d+: stage general`, pieces, pieces).level, 'WARN', 'joined Fog tile line');
    assert.equal(requireLevel(String.raw`^atlas:rebase Rd registry census: \d+ root types with positions`, pieces, pieces).level, 'FAIL', 'dead census rule');
    assert.equal(requireLevel(String.raw`^p1: RESULT PASS drop [1-9]\d* refused$`, pieces, pieces).level, 'FAIL', 'word in no string');
    // values between pieces ("ok") and generic one-word fragments: joins explain the first, not the second
    const frag = candidates([{ file: 'p', kind: 'managed', strings: ['atlas:save bracket SaveGame ', ', SaveTravel ', ', travel start ', 'ok',
      'Rd registry: type index ', 'registry ', 'census', 'root', ' types', 'with', 'positions', ', depth ', 'seen', ': ', ', ', 'atlas:rebase hub: '] }], null);
    assert.equal(requireLevel(String.raw`^atlas:save bracket SaveGame ok, SaveTravel ok, travel start ok$`, frag, frag).level, 'WARN', 'joined save bracket line');
    assert.equal(requireLevel(String.raw`^atlas:rebase Rd registry census: \d+ root types with positions, depth \d+, root types seen \d+, `, frag, frag).level, 'FAIL', 'dead census line from generic fragments');
    // manifest partial formats through boundless-atlas tools/log-formats.ts ruleMatches (skipped when that repo is absent)
    const lf = atlasMatcher(atlasRepo());
    if (!lf) console.log('preflight self-check: boundless-atlas tools/log-formats.ts not found, manifest partial cases skipped');
    else {
      const man = { commit: 'abc1234', formats: [
        { kind: 'managed', file: 'SaveBracket.cs', line: 84, format: 'atlas:save bracket SaveGame {sSaveGame}, SaveTravel {sSaveTravel}, travel start {sBoard}', partial: true },
        { kind: 'managed', file: 'Rebase.cs', line: 9, format: 'atlas:rebase {what}: {n} root types with positions, depth {d}', partial: true },   // shares the dead rule's tail
        { kind: 'printf', file: 'x.cpp', line: 1, format: 'G map sites %d/%d' }] };
      writeFileSync(join(d, 'b', 'log-formats.json'), JSON.stringify(man));
      const r4 = run([job({ logRequire: { '^atlas:save bracket SaveGame ok, SaveTravel ok, travel start ok$': 1, 'G map sites 5/5': 1, [String.raw`^atlas:rebase Rd registry census: \d+ root types with positions, depth \d+`]: 1 } })]);
      assert.equal(lv(r4, /save bracket SaveGame ok, SaveTravel/), 'WARN', 'partial-only rule: ' + JSON.stringify(r4));
      assert.match(r4.find(r => /SaveTravel/.test(r.what))!.what, /partial\) format SaveBracket\.cs:84/);
      assert.equal(lv(r4, /G map sites/), 'OK');
      assert.equal(lv(r4, /census/), 'FAIL', 'dead rule stays FAIL on a manifest build');
      rmSync(join(d, 'b', 'log-formats.json'));
    }
    // switch gates (2026-12-04: UH-5/6/7 lines required with their switches off; one-way lines in round-trip jobs)
    { const man: Manifest = { formats: [
        { id: 'a#1', kind: 'native', prefix: 'atlas:rebase UH-5 dir ', format: 'atlas:rebase UH-5 dir %d: fog %d', regex: '^atlas:rebase UH-5 dir -?\\d+: fog -?\\d+$', gate: ['d==0', 'g_scene'], fn: ['Pass'] },
        { id: 'a#2', kind: 'native', prefix: 'atlas:rebase R-9 plan ', format: 'atlas:rebase R-9 plan %d', regex: '^atlas:rebase R-9 plan -?\\d+$', gate: ['r.oneWay'], fn: ['Plan'] },
        { id: 'a#3', kind: 'native', prefix: 'atlas:rebase task locals ', format: 'atlas:rebase task locals %d', regex: '^atlas:rebase task locals -?\\d+$', gate: ['g_tl'], fn: ['TlCommit'] },
        { id: 'a#5', kind: 'native', prefix: 'atlas:rebase self-check: tl ', format: 'atlas:rebase self-check: tl %d', regex: '^atlas:rebase self-check: tl -?\\d+$', gate: ['g_tl'], fn: ['TlCommit'] },
        { id: 'a#4', kind: 'native', prefix: 'atlas:rebase odd ', format: 'atlas:rebase odd %d', regex: '^atlas:rebase odd -?\\d+$', gate: ['g_mystery'], fn: ['F'] }] };
      const g: Gates = { note: '', byId: new Map(), switches: { g_scene: { section: 'Rebase', key: 'SceneMaps', def: 0, ini: 'atlas', cmp: '==1' }, g_tl: { section: 'Rebase', key: 'TaskLocals', def: 0, ini: 'atlas', cmp: '==1', selfCalls: ['TlCommit'] } } };
      const lvl = (re: string, ini: Record<string, unknown>, mode: { oneWay: boolean; roundTrip: boolean } | null = null) => gateLevel(re, man, g, ini, {}, mode)?.level ?? 'OK';
      assert.equal(lvl('^atlas:rebase UH-5 dir \\d+: fog \\d+', { 'Rebase.SceneMaps': 0 }), 'FAIL', 'switch off in the job ini');
      assert.equal(lvl('^atlas:rebase UH-5 dir \\d+: fog \\d+', {}), 'FAIL', 'switch absent: code default 0');
      assert.equal(lvl('^atlas:rebase UH-5 dir \\d+: fog \\d+', { 'Rebase.SceneMaps': 1 }), 'OK');
      assert.equal(lvl('^atlas:rebase UH-5 dir \\d+: fog \\d+', { 'Rebase.SceneMaps': 2 }), 'FAIL', '== 1 comparison');
      assert.equal(lvl('^atlas:rebase R-9 plan \\d+', {}, { oneWay: false, roundTrip: true }), 'FAIL', 'one-way line in a round-trip-only job');
      assert.equal(lvl('^atlas:rebase R-9 plan \\d+', {}, { oneWay: true, roundTrip: true }), 'OK');
      assert.equal(lvl('^atlas:rebase R-9 plan \\d+', {}, null), 'OK', 'slide mode unknown: no check');
      assert.equal(lvl('^atlas:rebase task locals \\d+', {}), 'FAIL', 'only the quiet boot self-check reaches it: Log() returns early under g_quiet, no line (R1 1204s)');
      assert.equal(lvl('^atlas:rebase self-check: tl \\d+', {}), 'WARN', 'a self-check-format line does log under g_quiet: WARN, never FAIL');
      assert.equal(lvl('^atlas:rebase odd \\d+', {}), 'OK', 'unknown switch alone: OK');
      assert.equal(lvl('^atlas:rebase (UH-5 dir \\d+: fog \\d+|odd \\d+)', {}), 'WARN', 'one format off, the other unknown: WARN');
      assert.deepEqual(slideModes({ run: { repro: 'r' } }, [{ id: 'r', steps: [{ cmd: 'reflect_call', args: { args: ['rebase -32 0'] }, note: 'rebase slide 1 1' }] }]), { oneWay: false, roundTrip: true });
      assert.deepEqual(slideModes({ run: { steps: [{ args: ['rebase slide -256 0'] }, { args: ['rebase slidecheck 1 2'] }] } }), { oneWay: true, roundTrip: false });
      assert.equal(slideModes({ run: { repro: 'x' } }, []), null);
      // regex cases for BARE_CLASS_RE (missing backslash, 2026-12-04 Rd registry rules)
      assert.deepEqual(['Rd registry check: equal (registry d+ objects, full d+)', 'Rd leaves .*(registry): d+', '^x \\d+ y', '^x \\s+y \\w*', 'abcd+', '^x [ds]+', 'x\\\\d+'].map(r => BARE_CLASS_RE.test(r)), [true, true, false, false, false, false, false]);
      // regex cases for COND_RE / ONEWAY_RE
      assert.deepEqual(['g_scene', '!g_split', 'g_x==1', 'g_y>=2', 'g_x&&g_y', 'r.dir==0', 'g_a.b'].map(c => COND_RE.test(c)), [true, true, true, true, false, false, false]);
      assert.deepEqual(['oneWay', 'r.oneWay', '!g_r.oneWay', 'oneWay==2', 'notoneWay'].map(c => ONEWAY_RE.test(c)), [true, true, true, false, false]);
      // manifest regex is the whole line: prefix + regex must not double the prefix (the 2026-12-04 all-WARN bug)
      assert.equal(matchRule('^atlas:rebase UH-5 dir \\d+: fog \\d+$', candidates([], man)).v, 'strict'); }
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
    // read-back number: "native version 26" required, the build commit has RB_VERSION 28 (the 2026-12-04 R0 smoke)
    assert.deepEqual(['native version 26$', 'native version 26\\)', 'native version \\d+', 'native version 2\\d', 'native version 28 '].map(r => VERSION_RE.exec(r)?.[1] ?? null), ['26', '26', null, null, '28']);
    assert.equal(parseRbVersion('x\n#define RB_VERSION 28   // 28: G-693\n'), 28); assert.equal(parseRbVersion('#define RB_VERSIONS 3'), null);
    mkdirSync(join(g, 'native', 'atlas'), { recursive: true }); writeFileSync(join(g, 'native', 'atlas', 'rebase.cpp'), '#define RB_VERSION 28   // x\n');
    gx('add', '.'); gx('commit', '-qm', 'c'); const c3 = gx('rev-parse', '--short=7', 'HEAD');
    writeFileSync(join(d, 'b', 'atlas.asi'), asiBytes.toString('latin1').replace('abc1234', c3), 'latin1');
    const rv = (n: number) => preflight((writeFileSync(join(d, 'q.json'), JSON.stringify({ jobs: [{ id: 'j', asi: 'tested', extraAsi: { asi: 'b/atlas.asi', logRequire: { [`script half ready \\(rebase-5\\), native version ${n}$`]: 1 } } }] })), join(d, 'q.json')), { cwd: d, atlasRepo: g });
    { // a copied source file that is missing: FAIL (the 12-04 ts3agent.package case); present or "tested" = no row
      const mq = (x: any) => run([{ id: 'j', asi: 'tested', ...x }]);
      assert.ok(mq({ agentPackage: 'build/none.package' }).some(r => r.level === 'FAIL' && /agentPackage build\/none\.package missing/.test(r.what)), 'missing agentPackage');
      assert.ok(mq({ fixesPackage: 'build/f.package' }).some(r => r.level === 'FAIL' && /fixesPackage/.test(r.what)));
      assert.ok(!mq({}).some(r => r.level === 'FAIL'), 'tested asi, no sources: no FAIL');
      writeFileSync(join(d, 'b', 'a.package'), 'x'); assert.ok(!mq({ agentPackage: 'b/a.package' }).some(r => r.level === 'FAIL'));
      assert.deepEqual(copySources({ asi: 'tested' }, { agentPackage: 'q' }), [['agentPackage', 'q']]);
      assert.equal(lv(run([job({ logRequire: { '^atlas:rebase Rd leaves .*(registry): d+': 1 } })]), /bare d\+/), 'FAIL', 'required rule with a bare d+ (no backslash)');
    }
    assert.equal(lv(rv(26), /RB_VERSION|native version 2[68]$/), 'FAIL', 'stale read-back number: ' + JSON.stringify(rv(26))); assert.equal(lv(rv(28), /RB_VERSION|native version 2[68]$/), 'OK');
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
