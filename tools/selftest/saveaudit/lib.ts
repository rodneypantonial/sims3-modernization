// Shared by run.ts: cut one method out of a shipped source file, compile it against stubs, run it; mutants must fail.
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

export const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const OUT = join(ROOT, 'build', 'selftest', 'saveaudit');
mkdirSync(OUT, { recursive: true });
export const src = (f: string) => readFileSync(join(ROOT, f), 'utf8').replace(/\r\n/g, '\n');
export const fix = (f: string) => src('mods/ts3fixes/src/' + f);
let bad = 0;
export const check = (ok: boolean, what: string) => { console.log((ok ? 'PASS ' : 'FAIL ') + what); if (!ok) bad++; };
export const failures = () => bad;

// from the signature to its matching closing brace (no unbalanced braces in string literals of the methods used here)
export function method(s: string, sig: string): string {
  const i = s.indexOf(sig);
  if (i < 0) throw new Error('method not found: ' + sig);
  // braces in strings, chars and comments (mutant lines) do not count; same length, so the index holds
  const m = s.replace(/\/\/.*|\/\*[\s\S]*?\*\/|@"(?:[^"]|"")*"|"(?:[^"\\\r\n]|\\.)*"|'(?:[^'\\\r\n]|\\.)*'/g, (x) => ' '.repeat(x.length));
  let d = 0, j = m.indexOf('{', i);
  for (; j < m.length; j++) { if (m[j] === '{') d++; else if (m[j] === '}' && --d === 0) break; }
  return s.slice(i, j + 1);
}
export function swap(s: string, a: string, b: string): string {
  if (!s.includes(a)) throw new Error('mutant anchor missing: ' + a);
  return s.replace(a, () => b);
}
export function csharp(tag: string, code: string): boolean {
  const c = join(OUT, tag + '.cs'), exe = join(OUT, tag + '.exe');
  writeFileSync(c, code);
  execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', '/nowarn:0649,0414', `/out:${exe}`, c], { stdio: 'inherit' });
  try { execFileSync(exe, [], { stdio: 'ignore' }); return true; } catch { return false; }
}
// the real code passes, every mutant of it fails
export function behaviour(name: string, build: (m: string) => string, real: string, mutants: [string, string][]) {
  check(csharp(name, build(real)), name + ': shipped code');
  for (const [tag, m] of mutants) check(!csharp(`${name}-${tag}`, build(m)), `${name}: mutant ${tag} killed`);
}
// wiring rules over a set of sources: none broken on the real ones, at least one on every mutant
export function wiring<T>(name: string, rules: (s: T) => string[], real: T, mutants: [string, T][]) {
  const e = rules(real);
  for (const m of e) console.log('  ' + m);
  check(e.length === 0, name + ': wiring');
  for (const [tag, s] of mutants) check(rules(s).length > 0, `${name}: mutant ${tag} killed`);
}
