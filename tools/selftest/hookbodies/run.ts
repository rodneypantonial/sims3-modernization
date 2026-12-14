// Hook methods that can sleep on a saved Sim stack keep their source as in the last release (docs/1016 §14.2, EA request
// 2026-12-14): the game matches a saved frame by the method's IL checksum (docs/242 §2), so a changed body restarts every Sim
// asleep in it once, on the first load after the update. No game files needed: the source at HEAD against `git show <base>:<path>`.
// Source equality is a proxy for IL equality (same compiler and options); a body that only changes whitespace or comments passes.
//   node tools/selftest/hookbodies/run.ts [--base=<ref>] [--self-check] [--verbose]   (--verbose: the new methods and the names without a body)   (default base origin/release/v035-final-3)
// Methods: every hook entry method the patch table names (`typeof(Hook), "Method", "Stub")` in mods/ts3fixes/src, the stub
// included), and every method of the hooks that can sleep on a stack: Fixes.sSmAllowed in SaveStackHooks.cs plus EXTRA below.
// A changed method FAILs unless allow.txt lists it (`Class.Method  reason`). A method new since the base passes. A missing base
// ref FAILs, except with CI set (a shallow clone): then one SKIP line. Mutants: marker lines below, default check.
import { execFileSync } from 'node:child_process';
import { readdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = 'mods/ts3fixes/src';
const ALLOW = join(import.meta.dirname, 'allow.txt');
const DEFAULT_BASE = 'origin/release/v035-final-3';
// hooks that can sleep on a stack but are not on sSmAllowed (docs/1016 §14.3, the EA request of 2026-12-14)
export const EXTRA = ['GoHomeHook', 'VirtualHomeHook', 'RouteBackoffHook', 'BuRouteHook'];

// mutant: ["comments kept", "out += ' '.repeat(j - i); i = j; continue;  // line comment", "out += s.slice(i, j); i = j; continue;"]
// mutant: ["strings blanked", "out += keepStrings ? s.slice(i, e) : ' '.repeat(e - i);", "out += ' '.repeat(e - i);"]
// mutant: ["whitespace kept", "out += ' '; i = j;", "out += s.slice(i, j); i = j;"]
// mutant: ["string spaces collapsed", "if (e > 0) { out += s.slice(i, e); i = e; continue; }", ""]
// mutant: ["nested member taken", "if (c.depth[m.index] !== inner) continue;", ""]
// mutant: ["a call taken for a declaration", "if (code[k] !== '{') continue;", ""]
// mutant: ["changed body passes", "if (now !== was) {", "if (false) {"]
// mutant: ["allow list ignored", "const why = allow.get(key);", "const why = undefined;"]
// mutant: ["new method fails", "if (was == null) { out.added.push(key); continue; }", "if (was == null) { out.changed.push(key); continue; }"]
// mutant: ["only entry methods", "for (const c of sleepers) for (const n of methodNames(classes.get(c)!)) want(c, n);", ""]
// mutant: ["modifiers not compared", "let st = m.index; while (st > 0 && !';{}'.includes(code[st - 1])) st--;", "let st = m.index;"]
// mutant: ["stub not compared", "if (m[3]) want(m[1], m[3]);", ""]
// mutant: ["sSmAllowed not read", "for (const t of allowed[1].matchAll(/typeof\\((\\w+)\\)/g)) sleepers.add(t[1]);", ";"]

// The end of a string or char literal that starts at i, else -1.
function literalEnd(s: string, i: number): number {
  const c = s[i];
  if (c === '@' && s[i + 1] === '"') {
    let j = i + 2;
    while (j < s.length) { if (s[j] === '"') { if (s[j + 1] === '"') { j += 2; continue; } return j + 1; } j++; }
    return j;
  }
  if (c !== '"' && c !== "'") return -1;
  let j = i + 1;
  while (j < s.length) { if (s[j] === '\\') { j += 2; continue; } if (s[j] === c || s[j] === '\n') return j + 1; j++; }
  return j;
}

// Comments blanked (same length, line breaks kept); with keepStrings false also string and char literals, for structure.
export function mask(s: string, keepStrings: boolean): string {
  let out = '', i = 0;
  while (i < s.length) {
    const c = s[i], d = s[i + 1];
    if (c === '/' && d === '/') { let j = s.indexOf('\n', i); if (j < 0) j = s.length; out += ' '.repeat(j - i); i = j; continue;  // line comment
    }
    if (c === '/' && d === '*') { let j = s.indexOf('*/', i + 2); j = j < 0 ? s.length : j + 2; out += s.slice(i, j).replace(/[^\n]/g, ' '); i = j; continue; }
    const e = literalEnd(s, i);
    if (e > 0) { out += keepStrings ? s.slice(i, e) : ' '.repeat(e - i); i = e; continue; }
    out += c; i++;
  }
  return out;
}

function depths(code: string): Int32Array {
  const d = new Int32Array(code.length + 1);
  let n = 0;
  for (let i = 0; i < code.length; i++) { d[i] = n; if (code[i] === '{') n++; else if (code[i] === '}') n--; }
  d[code.length] = n;
  return d;
}
function close(code: string, open: number): number { let d = 0; for (let i = open; i < code.length; i++) { if (code[i] === '{') d++; else if (code[i] === '}' && --d === 0) return i; } return -1; }

// Text with comments blanked: whitespace runs to one space, none next to punctuation; string literals stay as they are.
export function normalize(s: string): string {
  let out = '', i = 0;
  while (i < s.length) {
    const e = literalEnd(s, i);
    if (e > 0) { out += s.slice(i, e); i = e; continue; }
    if (/\s/.test(s[i])) {
      let j = i; while (j < s.length && /\s/.test(s[j])) j++;
      const prev = out[out.length - 1], next = s[j];
      if (prev !== undefined && next !== undefined && /\w/.test(prev) && /\w/.test(next)) { out += ' '; i = j; }
      else i = j;
      continue;
    }
    out += s[i]; i++;
  }
  return out;
}

// A source file's classes: name -> [{ code (comments and strings blanked), text (comments blanked), depth, open, end }]
type Cls = { code: string; text: string; depth: Int32Array; open: number; end: number };
export function classesOf(src: string, into = new Map<string, Cls[]>()): Map<string, Cls[]> {
  const text = mask(src, true), code = mask(src, false), depth = depths(code);
  for (const m of code.matchAll(/\b(?:class|struct)\s+(\w+)[^{;()]*\{/g)) {
    const open = m.index! + m[0].length - 1, end = close(code, open);
    if (end < 0) continue;
    if (!into.has(m[1])) into.set(m[1], []);
    into.get(m[1])!.push({ code, text, depth, open, end });
  }
  return into;
}

// The member declarations named `name` directly in the class (not in a nested one), modifiers through body, normalized.
export function methodText(cs: Cls[] | undefined, name: string): string | null {
  if (!cs) return null;
  const found: string[] = [];
  for (const c of cs) {
    const { code } = c, inner = c.depth[c.open] + 1;
    const re = new RegExp(`(?<![\\w.])${name}\\s*\\(`, 'g');
    re.lastIndex = c.open;
    for (let m = re.exec(code); m && m.index < c.end; m = re.exec(code)) {
      if (c.depth[m.index] !== inner) continue;
      let k = m.index + m[0].length, p = 1;
      while (k < code.length && p > 0) { if (code[k] === '(') p++; else if (code[k] === ')') p--; k++; }
      while (k < code.length && /\s/.test(code[k])) k++;
      if (code[k] !== '{') continue;
      let st = m.index; while (st > 0 && !';{}'.includes(code[st - 1])) st--;  // modifiers, return type and attributes too
      found.push(normalize(c.text.slice(st, close(code, k) + 1)));
    }
  }
  return found.length ? found.join('\n') : null;
}

// Every method declared directly in the class.
export function methodNames(cs: Cls[]): string[] {
  const names = new Set<string>();
  for (const c of cs) {
    const inner = c.depth[c.open] + 1, re = /(?<![\w.])(\w+)\s*\([^()]*(?:\([^()]*\)[^()]*)*\)\s*\{/g;
    re.lastIndex = c.open;
    for (let m = re.exec(c.code); m && m.index < c.end; m = re.exec(c.code)) {
      if (c.depth[m.index] !== inner) continue;
      if (!/^(if|for|foreach|while|switch|catch|using|lock|fixed|return|new|base|this|get|set)$/.test(m[1])) names.add(m[1]);
    }
  }
  return [...names];
}

// The methods to compare: [class, method] pairs, from the sources at HEAD.
export function targets(files: string[], classes: Map<string, Cls[]>, extra: string[] = EXTRA): [string, string][] {
  const out: [string, string][] = [], seen = new Set<string>();
  const want = (c: string, n: string) => { const k = c + '.' + n; if (!seen.has(k)) { seen.add(k); out.push([c, n]); } };
  const sleepers = new Set(extra);
  for (const f of files) {
    const code = mask(f, true);
    for (const m of code.matchAll(/typeof\((\w+)\)\s*,\s*"(\w+)"\s*,\s*(?:"(\w+)"|null)\s*\)/g)) {
      want(m[1], m[2]);
      if (m[3]) want(m[1], m[3]);
    }
    const allowed = /static readonly Type\[\] sSmAllowed =\s*\{([\s\S]*?)\};/.exec(code);
    if (allowed) for (const t of allowed[1].matchAll(/typeof\((\w+)\)/g)) sleepers.add(t[1]);
  }
  for (const c of [...sleepers].sort()) if (!classes.has(c)) throw new Error(`hook class not found at HEAD: ${c}`);
  for (const c of sleepers) for (const n of methodNames(classes.get(c)!)) want(c, n);
  return out;
}

export type Verdict = { changed: string[]; allowed: string[]; added: string[]; missing: string[]; compared: number };
export function compare(list: [string, string][], head: Map<string, Cls[]>, base: Map<string, Cls[]>, allow: Map<string, string>): Verdict {
  const out: Verdict = { changed: [], allowed: [], added: [], missing: [], compared: 0 };
  for (const [c, n] of list) {
    const key = c + '.' + n;
    const now = methodText(head.get(c), n), was = methodText(base.get(c), n);
    if (now == null) { out.missing.push(key); continue; }  // named by the table, no body here (an indirect hook name)
    if (was == null) { out.added.push(key); continue; }
    out.compared++;
    if (now !== was) {
      const why = allow.get(key);
      if (why) out.allowed.push(`${key} (${why})`); else out.changed.push(key);
    }
  }
  return out;
}

export function parseAllow(text: string): Map<string, string> {
  const m = new Map<string, string>();
  for (const line of text.split(/\r?\n/)) {
    const l = line.trim();
    if (!l || l.startsWith('#')) continue;
    const r = /^(\w+\.\w+)\s+(\S.*)$/.exec(l);
    if (!r) throw new Error(`allow.txt: need "Class.Method  reason": ${l}`);
    m.set(r[1], r[2]);
  }
  return m;
}

function git(args: string[], input?: string): string {
  return execFileSync('git', args, { cwd: ROOT, encoding: 'utf8', input, maxBuffer: 512 * 1024 * 1024, stdio: ['pipe', 'pipe', 'pipe'] });
}

function baseSources(ref: string): string[] {
  const paths = git(['ls-tree', '-r', '--name-only', ref, '--', SRC]).split('\n').filter(p => p.endsWith('.cs'));
  const raw = git(['cat-file', '--batch'], paths.map(p => `${ref}:${p}`).join('\n') + '\n');
  const out: string[] = [];
  let i = 0;
  const buf = Buffer.from(raw, 'utf8');  // [guess] the blobs are UTF-8 (the repo's .cs files are)
  // header "<sha> blob <size>\n", then size bytes, then "\n"
  let pos = 0;
  while (pos < buf.length && i < paths.length) {
    const nl = buf.indexOf(10, pos), head = buf.subarray(pos, nl).toString().split(' ');
    const size = Number(head[2]);
    out.push(buf.subarray(nl + 1, nl + 1 + size).toString('utf8'));
    pos = nl + 1 + size + 1; i++;
  }
  return out;
}

function selfCheck(): void {
  let n = 0;
  const ok = (c: boolean, what: string) => { n++; if (!c) throw new Error('self-check: ' + what); };
  const base = `namespace N { public static partial class Fixes {
    public class AHook : X {
      public bool Hook(int r) { if (r > 0) { return Orig(r); } return Say("}{ // not a comment"); } // tail
      public bool Orig(int r) { return false; }
      static readonly object sProbe = Orig(1);
      class Inner { bool Hook(int q) { return true; } }
    }
    public class BHook : Y { public void Hook() { int a = 1; } public void Orig() { } }
    public class CHook : Z { public void Hook() { } public void Orig() { int b = 0; } public void Other() { } }
    static void Install() { Patch(typeof(T), "M", null, typeof(AHook), "Hook", "Orig"); Patch(typeof(T), "N",
       typeof(BHook), "Hook", null); Patch(typeof(T), "O", null, typeof(CHook), "Hook", "Orig"); }
    static readonly Type[] sSmAllowed = { typeof(AHook) };
  } }`;
  const cls = (s: string) => classesOf(s);
  const same = (a: string, b: string) => methodText(cls(a).get('AHook'), 'Hook') === methodText(cls(b).get('AHook'), 'Hook');
  ok(mask('a // b\nc', false) === 'a     \nc', 'line comment blanked');
  ok(mask('x = "a//b";', true) === 'x = "a//b";', 'string kept');
  ok(mask('x = @"a""}"; y', false) === 'x =        ; y', 'verbatim string blanked');
  ok(mask('a /* b\n c */ d', false) === 'a     \n      d', 'block comment blanked');
  ok(methodText(cls(base).get('AHook'), 'Hook')!.includes('"}{ // not a comment"'), 'braces in a string');
  ok(!methodText(cls(base).get('AHook'), 'Hook')!.includes('\n'), 'nested class member not taken');
  ok(same(base, base.replace('if (r > 0) {', 'if(r>0)\n        {  /* why */')), 'whitespace and comments ignored');
  ok(!same(base, base.replace('not a comment', 'not a comment!')), 'string change seen');
  ok(!same(base, base.replace('return Orig(r); }', 'Log(); return Orig(r); }')), 'added line seen');
  ok(!same(base, base.replace('if (r > 0)', 'if (r >= 0)')), 'operator change seen');
  ok(normalize('return  a ;') === 'return a;', 'normalize');
  ok(normalize('int  x = "a  b" ;') === 'int x="a  b";', 'normalize keeps string spaces');
  ok(normalize('a\n\t b') === 'a b', 'normalize keeps word breaks');
  const keys = targets([base], cls(base), []).map(([c, m]) => c + '.' + m).sort().join(',');
  ok(keys === 'AHook.Hook,AHook.Orig,BHook.Hook,CHook.Hook,CHook.Orig', 'targets: ' + keys);
  ok(methodText(cls(base).get('AHook'), 'Orig') === 'public bool Orig(int r){return false;}', 'a call is no declaration: ' + methodText(cls(base).get('AHook'), 'Orig'));
  ok(targets([base], cls(base), ['BHook']).map(([c, m]) => c + '.' + m).sort().join(',') === 'AHook.Hook,AHook.Orig,BHook.Hook,BHook.Orig,CHook.Hook,CHook.Orig', 'extra hook: every method');
  let threw = false; try { targets([base], cls(base), ['NoHook']); } catch { threw = true; }
  ok(threw, 'a listed hook class that is not found fails');
  const both = (a: string, b: string, allow = new Map<string, string>()) => compare(targets([a], cls(a), []), cls(a), cls(b), allow);
  let v = both(base, base);
  ok(v.changed.length === 0 && v.compared === 5, 'unchanged: ' + JSON.stringify(v));
  v = both(base.replace('int a = 1;', 'int a = 2;'), base);
  ok(v.changed.join() === 'BHook.Hook', 'entry change: ' + v.changed);
  v = both(base.replace('int a = 1;', 'int a = 2;'), base, new Map([['BHook.Hook', 'reviewed']]));
  ok(v.changed.length === 0 && v.allowed.length === 1, 'allow list');
  v = both(base.replace('public bool Orig(int r) { return false; }', 'public bool Orig(int r) { return true; }'), base);
  ok(v.changed.join() === 'AHook.Orig', 'stub change');
  ok(both(base.replace('public bool Orig(int r)', 'public virtual bool Orig(int r)'), base).changed.join() === 'AHook.Orig', 'modifier change');
  v = both(base.replace('int b = 0;', 'int b = 1;'), base);
  ok(v.changed.join() === 'CHook.Orig', 'stub of an unlisted hook: ' + v.changed);
  const helper = base.replace('public bool Orig(int r)', 'int Rule(int r) { return 1; }\n      public bool Orig(int r)');
  v = both(helper.replace('return 1;', 'return 2;'), helper);
  ok(v.changed.join() === 'AHook.Rule', 'helper of a sleeping hook: ' + v.changed);
  v = both(helper, base);
  ok(v.changed.length === 0 && v.added.join() === 'AHook.Rule', 'new method passes');
  ok(parseAllow('# c\n\nA.B  why not\n').get('A.B') === 'why not', 'allow parse');
  console.log(`hookbodies self-check: ${n} cases PASS`);
}

const args = process.argv.slice(2);
const baseArg = args.find(a => a.startsWith('--base='));
const ref = baseArg ? baseArg.slice(7) : DEFAULT_BASE;
selfCheck();
if (!args.includes('--self-check')) {
  try { git(['rev-parse', '--verify', '--quiet', ref + '^{commit}']); }
  catch {
    if (process.env.CI) { console.log(`hookbodies: SKIP, base ${ref} not in this clone (CI)`); process.exit(0); }
    console.log(`hookbodies: FAIL, base ${ref} not found (fetch it, or give --base=<ref>)`); process.exit(1);
  }
  const files = readdirSync(join(ROOT, SRC)).filter(f => f.endsWith('.cs')).sort().map(f => readFileSync(join(ROOT, SRC, f), 'utf8'));
  const now = new Map<string, Cls[]>(); for (const f of files) classesOf(f, now);
  const was = new Map<string, Cls[]>(); for (const f of baseSources(ref)) classesOf(f, was);
  const list = targets(files, now);
  const v = compare(list, now, was, parseAllow(readFileSync(ALLOW, 'utf8')));
  // a base that is not an ancestor: a method HEAD still has as at the merge base changed on the base's side only (merge it first)
  let fork: Map<string, Cls[]> | null = null;
  if (v.changed.length) {
    let ancestor = true;
    try { git(['merge-base', '--is-ancestor', ref, 'HEAD']); } catch { ancestor = false; }
    if (!ancestor) { fork = new Map(); for (const f of baseSources(git(['merge-base', ref, 'HEAD']).trim())) classesOf(f, fork); }
  }
  for (const k of v.allowed) console.log(`hookbodies: changed, allowed: ${k}`);
  for (const k of v.changed) {
    const [c, n] = k.split('.');
    const side = fork && methodText(fork.get(c), n) === methodText(now.get(c), n) ? ' (changed on the base side only: HEAD is as at the merge base; merging the base fixes it)' : '';
    console.log(`hookbodies: FAIL ${k}: body differs from ${ref} (a Sim asleep in it restarts once on load)${side}`);
  }
  if (args.includes('--verbose')) console.log(`hookbodies: new: ${v.added.join(', ') || 'none'}; named without a body: ${v.missing.join(', ') || 'none'}`);
  console.log(`hookbodies: ${v.changed.length ? 'FAIL' : 'PASS'}, ${v.compared} methods compared with ${ref}, ${v.changed.length} changed, ${v.allowed.length} allowed, ${v.added.length} new, ${v.missing.length} named without a body here`);
  if (v.changed.length) process.exit(1);
}
