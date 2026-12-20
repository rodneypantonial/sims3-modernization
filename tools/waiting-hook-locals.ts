// Unsavable hook frames (docs/handoff/unsavable-frames-rc4-1220.md): a hook that sleeps (calls the replaced game method, which waits)
// sits on the Sim's script stack while the game saves. A local of our own class, a compiler closure, a delegate or an enumerator in
// that frame cannot be persisted: the Sim's whole save fails. This reads the built Ts3Fixes.dll (IL local signatures, compiler-made
// temporaries included) and fails for a listed waiting hook that has such a local.
// Usage: node tools/waiting-hook-locals.ts <Ts3Fixes.dll> [--list <waiting-hooks.txt>] [--discover]
//   list lines: <method id prefix>  (e.g. Ts3Fixes.Fixes+ScPushHook::PushHook(); # comment); allow lines: allow <method id prefix> <local type> # reason
//   --discover: every method that calls a *Orig method, with its flagged locals (to curate the list)
//   node tools/waiting-hook-locals.ts --self-check
import { existsSync, readFileSync } from 'node:fs';
import { decodeAll, loadStandalone, methodLocals, rva, tokenText, type Asm, type Method } from './managed-callgraph.ts';

const arg = (n: string, d: string) => { const i = process.argv.indexOf(n); return i > 0 ? process.argv[i + 1] : d; };

// A type that cannot be persisted on a sleeping frame: ours, a compiler closure, a delegate, an enumerator.
export function badLocal(t: string): boolean {
  return /(^|[<,])Ts3Fixes\./.test(t) || /<>c__DisplayClass|<>c__Iterator|CS\$<>8__locals|<>c\b/.test(t)
    || /(^|[<,.])(Predicate|Func|Action|Comparison|Converter|EventHandler|MulticastDelegate|Delegate)(`\d+)?(<|$|,)/.test(t) || /Enumerator/.test(t);
}
export type Row = { id: string; bad: string[] };
export function flagged(m: Method): string[] { return [...new Set(methodLocals(m).filter(badLocal))]; }
/** Methods whose IL calls a method named *Orig. */
export function callersOfOrig(a: Asm): Method[] {
  const out: Method[] = [];
  for (const m of a.methods) {
    if (!m.rva || (m.flags & 0x400)) continue;
    const b = a.buf, p0 = rva(a, m.rva); let start: number, len: number;
    if ((b[p0] & 3) === 2) { start = p0 + 1; len = b[p0] >> 2; } else { start = p0 + (b.readUInt16LE(p0) >> 12) * 4; len = b.readUInt32LE(p0 + 4); }
    const { ins } = decodeAll(b, start, len);
    if (ins.some((x) => (x.op === 0x28 || x.op === 0x6f) && /::[A-Za-z0-9_]*Orig\(/.test(tokenText(a, x.tok)))) out.push(m);
  }
  return out;
}
export function parseList(txt: string): { hooks: string[]; allow: { id: string; type: string }[] } {
  const hooks: string[] = [], allow: { id: string; type: string }[] = [];
  for (const raw of txt.split(/\r?\n/)) {
    const l = raw.replace(/#.*/, '').trim(); if (!l) continue;
    const m = /^allow\s+(\S+)\s+(\S+)$/.exec(l);
    if (m) allow.push({ id: m[1], type: m[2] }); else hooks.push(l);
  }
  return { hooks, allow };
}
/** Violations: a listed hook (prefix match) with a flagged local that is not allowed. A listed prefix that matches no method is a violation too. */
export function check(a: Asm, list: string): string[] {
  const { hooks, allow } = parseList(list); const v: string[] = [];
  for (const h of hooks) {
    const ms = a.methods.filter((m) => m.id.startsWith(h));
    if (!ms.length) { v.push(`${h}: no such method`); continue; }
    for (const m of ms) for (const t of flagged(m)) if (!allow.some((x) => m.id.startsWith(x.id) && x.type === t)) v.push(`${m.id}: local ${t}`);
  }
  return v;
}

if (process.argv[1]?.endsWith('waiting-hook-locals.ts')) {
  if (process.argv.includes('--self-check')) {
    const ok = (c: boolean, w: string) => { if (!c) { console.error('FAIL ' + w); process.exit(1); } };
    ok(badLocal('Ts3Fixes.Fixes+ScRun'), 'own class'); ok(badLocal('Ts3Fixes.Fixes+<>c__DisplayClass3'), 'closure');
    ok(badLocal('System.Predicate<Sims3.Gameplay.GameObject>'), 'delegate'); ok(badLocal('System.Collections.Generic.List<Sims3.Gameplay.Sim>+Enumerator'), 'enumerator');
    ok(!badLocal('Sims3.Gameplay.Sim') && !badLocal('bool') && !badLocal('Sims3.SimIFace.DateAndTime') && !badLocal('System.Collections.Generic.List<Sims3.Gameplay.Sim>'), 'plain types');
    const p = parseList('# c\nA::B  # x\nallow A::B T # why\n');
    ok(p.hooks.length === 1 && p.allow.length === 1 && p.allow[0].type === 'T', 'parse');
    console.log('waiting-hook-locals self-check ok'); process.exit(0);
  }
  const dll = process.argv[2];
  if (!dll || !existsSync(dll)) { console.error('usage: waiting-hook-locals.ts <Ts3Fixes.dll> [--list f] [--discover]'); process.exit(2); }
  const a = loadStandalone(dll, 'Ts3Fixes');
  if (process.argv.includes('--discover')) {
    for (const m of callersOfOrig(a)) { const f = flagged(m); console.log(`${f.length ? 'BAD ' : 'ok  '}${m.id}${f.length ? '  <- ' + f.join(' | ') : ''}`); }
  } else {
    const v = check(a, readFileSync(arg('--list', 'tools/selftest/waitinglocals/waiting-hooks.txt'), 'utf8'));
    for (const x of v) console.log('FAIL ' + x);
    console.log(v.length ? `${v.length} violation(s)` : 'ok'); process.exit(v.length ? 1 : 0);
  }
}
// mutant: ["own class allowed", "(^|[<,])Ts3Fixes\\.", "(^|[<,])Ts3FixesX\\."]
// mutant: ["delegate allowed", "(Predicate|Func|", "(PredicateX|Func|"]
// mutant: ["enumerator allowed", "/Enumerator/.test(t)", "/EnumeratorX/.test(t)"]
// mutant: ["allow lines dropped", "if (m) allow.push", "if (false) allow.push"]
// mutant: ["comments kept", "raw.replace(/#.*/, '')", "raw"]
