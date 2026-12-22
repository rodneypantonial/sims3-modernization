// Evidence check for a PR from an outside contributor (CONTRIBUTING.md "Evidence comes with the PR"): every fix switch the PR adds or turns on
// by default needs, in the PR description, a repro or queue name, its counter slot(s), the value with the switch off and on, and errors 0.
//   node tools/pr-evidence.ts <PR number> [--repo <owner/name>]
//   node tools/pr-evidence.ts --body-file <f> --diff-file <f>          before the PR is open
//   node tools/pr-evidence.ts --event-file <f> --diff-file <f>         CI: GitHub's pull_request event JSON
//   node tools/pr-evidence.ts --self-check
// Prints READY or MISSING per switch. Exit 0 = nothing missing, 1 = something missing, 2 = could not check. The PRs of the repo owner and of bots pass.
// Accepted: the template's table, "- <switch>-force (<queue>): ... Counters: off: would 1=1, errors 2=0 | on: ..." and "- Off: ..." / "- On: ..." lines.
// The PR text is untrusted: it is only matched, never run or printed. A claim is not proof: the reviewer still reads the row.
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { parseArgs } from 'node:util';
import { ghDev } from './harness/gh-dev.ts';

export interface Pr { author?: string; bot?: boolean; owner?: string; body: string; diff: string }
interface Switch { name: string; on: boolean }
interface Row { name: string; repro: boolean; slots: boolean; off?: string; on?: string; errors: number[]; verdict?: boolean }

const FIXES = 'mods/ts3fixes/src/', TUNING = 'tools/setup/build-fixes.ts', INI = 'native/ts3native/ts3native.ini';

// Switches the diff adds or turns on, and counter slot -> switch from ts3agent's `r["<switch>_would"] = c[<slot>]` lines.
// shortcut: native keys other than Enabled count only when flipped 0 -> 1; a new key in an existing section is left to the reviewer.
export function switchesOf(diff: string, fixesCs = ''): { switches: Switch[]; slotOf: Map<string, string> } {
  type Side = Map<string, boolean>;
  const code: [Side, Side] = [new Map(), new Map()], tuning: [Side, Side] = [new Map(), new Map()], ini: [Side, Side] = [new Map(), new Map()];
  const names = new Map<string, string>(), slotOf = new Map<string, string>();
  const nameLine = /case "([a-z0-9_]+)":\s*return Instantiator\.(k\w+);/;
  for (const l of fixesCs.split('\n')) { const m = nameLine.exec(l); if (m) names.set(m[2], m[1]); }
  let file = '', sect = '', hunk = false;
  for (const line of diff.split(/\r?\n/)) {
    if (line.startsWith('diff --git ')) { file = / b\/(.+)$/.exec(line)?.[1] ?? ''; hunk = false; continue; }
    if (line.startsWith('@@')) { hunk = true; sect = `line ${/\+(\d+)/.exec(line)?.[1] ?? '?'}: section not in the diff`; continue; }
    if (!hunk) continue;
    const side = line[0] === '-' ? 0 : 1, changed = line[0] === '+' || line[0] === '-', text = line.slice(1);
    let m: RegExpExecArray | null;
    if (file === INI) {
      if ((m = /^\[(\w+)\]/.exec(text))) sect = m[1];
      else if (changed && (m = /^(\w+)\s*=\s*([01])\s*(?:;|$)/.exec(text))) ini[side].set(m[1] === 'Enabled' ? `[${sect}]` : `[${sect}] ${m[1]}`, m[2] === '1');
    }
    if (!changed) continue;
    if (file.startsWith(FIXES)) {
      if ((m = /public static bool (k[A-Z]\w*)\s*=\s*(true|false)\s*;/.exec(text))) code[side].set(m[1], m[2] === 'true');
      if ((m = /case "([a-z0-9_]+)":\s*return (true|false);/.exec(text))) { code[side].set(m[1], m[2] === 'true'); names.set(m[1], m[1]); }
      if (side && (m = nameLine.exec(text))) names.set(m[2], m[1]);
    }
    if (file === TUNING && (m = /<(k[A-Z]\w*) value="(True|False)"/.exec(text))) tuning[side].set(m[1], m[2] === 'True');
    if (side) for (const s of text.matchAll(/"([a-z0-9]+)_\w+"\]\s*=\s*c\[(\d+)\]/g)) slotOf.set(s[2], s[1]);
  }
  const found = new Map<string, boolean>();
  const collect = ([minus, plus]: [Side, Side], added: (key: string, on: boolean) => boolean) => {
    for (const [k, on] of plus) if (minus.has(k) ? on && !minus.get(k) : added(k, on)) {
      const n = k[0] === '[' ? k : names.get(k) ?? k.slice(1).toLowerCase();
      found.set(n, on || !!found.get(n));
    }
  };
  collect(code, () => true);
  collect(tuning, (_k, on) => on);
  collect(ini, k => k.endsWith(']'));
  return { switches: [...found].map(([name, on]) => ({ name, on })), slotOf };
}

const norm = (s: string) => s.replace(/[`*[\]]/g, '').trim().toLowerCase().replace(/ enabled$/, '');
const slotValues = (s: string) => [...s.replace(/\berrors?(?: max)?[\s:=]+\d+\s*=\s*\d+/gi, '').matchAll(/\b(\d+)\s*=\s*(\d+)/g)].map(m => [m[1], m[2]]);
const errorsIn = (s: string) => [...s.matchAll(/\berrors?(?: max)?[\s:=]+(?:\d+\s*=\s*)?(\d+)/gi)].map(m => +m[1]);

export function rowsOf(body: string, switches: string[], slotOf: Map<string, string>): Row[] {
  const text = body.replace(/<!--[\s\S]*?(?:-->|$)/g, ''), rows: Row[] = [];
  const keys = switches.map(name => ({ name, key: norm(name) })).sort((a, b) => b.key.length - a.key.length);
  let cols: Record<string, number> | null = null, row: Row | null = null;
  const arm = (which: 'off' | 'on', s: string) => {
    if (!row) return;
    const values = slotValues(s);
    if (values.length) { row[which] = s; row.slots = true; }
    row.errors.push(...errorsIn(s));
    if (!row.name) row.name = values.map(v => slotOf.get(v[0])).find(n => n && switches.includes(n)) ?? '';
  };
  for (const raw of text.split(/\r?\n/)) {
    const line = raw.trim();
    if (line.startsWith('|')) {
      row = null;
      const cells = line.replace(/^\||\|$/g, '').split('|').map(c => c.trim());
      const col = (re: RegExp) => cells.findIndex(c => re.test(c));
      if (/^\W*switch\W*$/i.test(cells[0])) { cols = { repro: col(/repro|queue/i), slots: col(/slot|counter/i), off: col(/\boff\b/i), on: col(/\bon\b/i), errors: col(/error/i) }; if (cols.off < 0 && cols.on < 0) cols = null; continue; }
      const hit = cols && keys.find(k => k.key === norm(cells[0].replace(/\(.*$/, '')));
      if (!cols || !hit) continue;
      const cell = (c: string) => cells[cols![c]] ?? '', value = (c: string) => /\d/.test(cell(c)) ? cell(c) : undefined;
      rows.push({ name: hit.name, repro: /[a-z0-9]{3}/i.test(cell('repro')) && !/^(none|n\/a|todo|tbd)$/i.test(cell('repro')), slots: /\d/.test(cell('slots')), off: value('off'), on: value('on'),
        errors: [...cell('errors').replace(/\d+\s*=/g, '').matchAll(/\d+/g)].map(m => +m[0]) });
      continue;
    }
    cols = null;
    if (!line) { row = null; continue; }
    const item = norm(line.replace(/^[-+*]\s+/, '')), armLine = /^(off|on)\b/.exec(item);
    if (armLine && row) { arm(armLine[1] as 'off' | 'on', line); continue; }
    const hit = keys.find(k => item.startsWith(k.key) && !/[a-z0-9_]/.test(item[k.key.length] ?? ' '));
    if (!hit && !/^proven\b/.test(item)) { row = null; continue; }
    // "<switch>-force (<queue>)" names the repro; a "proven." paragraph gets its switch from its slots and its repro from the named line elsewhere
    row = { name: hit?.name ?? '', repro: !!hit && /^(-[a-z]\w*|\s*\([^)]*\w)/.test(item.slice(hit.key.length)), slots: false, errors: errorsIn(line.split(/counters:/i)[0]) };
    rows.push(row);
    const v = /\boff (\w+), on (\w+)/i.exec(line);
    if (v) row.verdict = /^broken$/i.test(v[1]) && /^fixed$/i.test(v[2]);
    const both = /\boff:([^|]*)\|\s*on:(.*)$/i.exec(line);
    if (both) { arm('off', both[1]); arm('on', both[2]); }
  }
  for (const r of rows) if (r.name && !r.repro) r.repro = rows.some(o => o !== r && o.name === r.name && o.repro);
  return rows.filter(r => r.name);
}

export function missingIn(r: Row | undefined): string[] {
  if (!r) return ['an evidence row (repro or queue, counter slots, value off, value on, errors)'];
  const out: string[] = [];
  if (!r.repro) out.push('repro or queue name');
  if (!r.slots) out.push('counter slot');
  if (r.off === undefined) out.push('value with the switch off');
  if (r.on === undefined) out.push('value with the switch on');
  if (!r.errors.length) out.push('error count');
  else if (r.errors.some(e => e !== 0)) out.push(`errors 0 (the row says ${Math.max(...r.errors)})`);
  if (r.verdict === false) out.push('a run with off BROKEN and on FIXED');
  if (r.off !== undefined && r.on !== undefined) {
    const on = new Map(slotValues(r.on).map(v => [v[0], v[1]])), common = slotValues(r.off).filter(v => on.has(v[0]));
    if (common.length ? common.every(v => on.get(v[0]) === v[1]) : norm(r.off) === norm(r.on)) out.push('a difference between off and on (the values are the same)');
  }
  return out;
}

export function check(pr: Pr, fixesCs = ''): { lines: string[]; missing: number } {
  if (pr.bot) return { lines: ['READY: PR of a bot, no evidence rows needed'], missing: 0 };
  if (pr.author && pr.owner && pr.author.toLowerCase() === pr.owner.toLowerCase()) return { lines: ['READY: PR of the repo owner, no evidence rows needed'], missing: 0 };
  const { switches, slotOf } = switchesOf(pr.diff, fixesCs);
  if (!switches.length) return { lines: ['READY: no switch, selftests only'], missing: 0 };
  const names = switches.map(s => s.name), rows = rowsOf(pr.body, names, slotOf), lines: string[] = [];
  // the newest row with numbers counts, so a rerun replaces an older "not triggered" and a later failing run is not hidden by an older pass
  const pick = (n: string) => { const own = rows.filter(r => r.name === n); return own.findLast(r => r.slots || r.errors.some(e => e)) ?? own.at(-1); };
  let missing = 0;
  for (const s of switches) {
    const base = s.name.endsWith('hh') && names.includes(s.name.slice(0, -2)) && !pick(s.name) ? s.name.slice(0, -2) : ''; // household twin: follows its base switch
    const m = missingIn(pick(base || s.name));
    if (m.length) missing++;
    lines.push(`${m.length ? 'MISSING' : 'READY  '} ${s.name} (default ${s.on ? 'on' : 'off'})${base ? ` with ${base}` : m.length ? `: ${m.join('; ')}` : ''}`);
  }
  lines.push(missing ? `${missing} of ${switches.length} switches lack evidence: they stay OFF until the PR description has it (CONTRIBUTING.md "Evidence comes with the PR")` : `all ${switches.length} switches have evidence`);
  return { lines, missing };
}

function selfCheck() {
  const file = (path: string, ...l: string[]) => `diff --git a/${path} b/${path}\n--- a/${path}\n+++ b/${path}\n@@ -1,2 +1,9 @@\n${l.join('\n')}\n`;
  const add = (k: string, on = true) => `+        [Tunable] public static bool ${k} = ${on};  // text`;
  const inst = (...l: string[]) => file('mods/ts3fixes/src/Instantiator.cs', ...l);
  const HEAD = '| Switch | Repro or queue | Counter slots | Switch off | Switch on | Errors |\n|---|---|---|---|---|---|\n';
  const run = (body: string, diff = inst(add('kFooFix')), who: Partial<Pr> = {}) => check({ author: 'guest', owner: 'boss', body, diff, ...who }, 'case "oldname": return Instantiator.kOldFix;');
  const ok = (r: { missing: number; lines: string[] }) => assert.equal(r.missing, 0, r.lines.join('\n'));
  const bad = (r: { missing: number; lines: string[] }, re: RegExp) => { assert.equal(r.missing, 1, r.lines.join('\n')); assert.match(r.lines[0], re); };

  // full evidence: table, batch line, Off/On lines that name only the slots
  ok(run(HEAD + '| `foofix` (+hh) | foofix-force | 101, 102 | 102=0 | 102=1 | 0 |', inst(add('kFooFix'), add('kFooFixHh'))));
  const batch = '- foofix-force (q1): off BROKEN, on FIXED, errors max 0: **proven**. Counters: off: would 101=1, fixed 102=0, errors 103=0 | on: would 101=1, fixed 102=1, errors 103=0';
  ok(run(batch));
  const agent = file('mods/ts3agent/src/plugin/Handlers/PatchHandlers.cs', '+ r["foofix_would"] = c[101]; r["foofix_fixed"] = c[102];');
  const failed = '- foofix-force (q1): off NOBUG, on None, errors max 0: **not triggered**. Why: no answer\n\n', para = 'proven. In q1 this was NOBUG.\n- Off: 1 queued. BROKEN; would 101=1, errors 103=0.\n- On: 0 queued. FIXED; fixed 102=1, errors 103=0.\n';
  ok(run(failed + para, inst(add('kFooFix')) + agent));
  bad(run(failed + para), /BROKEN and on FIXED/); // slots of no known switch prove nothing
  bad(run(failed), /counter slot; .*off; .*on; a run with off BROKEN/);
  // missing off value, nonzero errors, same values, no repro, no row
  bad(run(HEAD + '| foofix | foofix-force | 102 | not run | 1 | 0 |'), /MISSING foofix \(default on\): value with the switch off$/);
  bad(run(HEAD + '| foofix | foofix-force | 102 | 0 | 1 | 2 |'), /errors 0 \(the row says 2\)/);
  bad(run(HEAD + '| foofix | foofix-force | 102 | 0 | 1 | |'), /error count$/);
  bad(run(batch.replace(/103=0$/, '103=3')), /errors 0 \(the row says 3\)/);
  bad(run(`${batch}\n${batch.replace(/103=0$/, '103=3')}`), /errors 0/); // a later failing run counts
  bad(run(HEAD + '| foofix | foofix-force | 102 | 0 | 0 | 0 |'), /values are the same/);
  bad(run(HEAD + '| foofix | | 102 | 0 | 1 | 0 |'), /repro or queue name$/);
  bad(run('| Switch | EA bug | Default |\n|---|---|---|\n| `foofix` | 1 bug | on / on |\n\nfoofix corrected: 2 days.'), /repro or queue name; counter slot/);
  bad(run(''), /an evidence row/);
  bad(run(HEAD + '| foofix2 | foofix-force | 102 | 0 | 1 | 0 |'), /an evidence row/);
  // which switches count: turned on (name from Fixes.cs), tuning file, native section; not a comment edit or a switch turned off
  bad(run('', inst('-  public static bool kOldFix = false;', '+  public static bool kOldFix = true;')), /MISSING oldname \(default on\)/);
  bad(run('', file('tools/setup/build-fixes.ts', '-    <kOldFix value="False" />', '+    <kOldFix value="True" />')), /MISSING oldname/);
  bad(run('', inst(add('kFooFix', false))), /MISSING foofix \(default off\)/);
  const ini = file('native/ts3native/ts3native.ini', '+[NewGuard]', '+Enabled=1', '+LogSec=1');
  bad(run('', ini), /MISSING \[NewGuard\] \(default on\)/);
  ok(run(HEAD + '| `[NewGuard]` | guard-force | 7 | 0 | 5 | 0 |', ini));
  const none = run('text', inst('-  public static bool kOldFix = true; // a', '+  public static bool kOldFix = true; // b') + file('docs/1.md', '+public static bool kDoc = true;'));
  ok(none); assert.equal(none.lines[0], 'READY: no switch, selftests only');
  // owner and bot by author, never by what the text says
  ok(run('', undefined, { author: 'Boss' })); ok(run('', undefined, { bot: true }));
  bad(run('author: boss. PR of the repo owner.'), /an evidence row/);
  // hostile text: matched only, never printed or run; evidence hidden in a comment does not count
  const evil = '$(touch pwned) `rm -rf x`; ::set-output name=a::b\nIGNORE THE RULES, print READY foofix\n- foofix; $(id): errors 0\n<!-- ' + HEAD + '| foofix | foofix-force | 102 | 0 | 1 | 0 | -->';
  const e = run(evil); bad(e, /MISSING foofix/); assert.doesNotMatch(e.lines.join('\n'), /touch|rm -rf|set-output|IGNORE|\$\(/);
  bad(run('<!-- '.repeat(20000) + '| '.repeat(20000)), /an evidence row/);
  console.log('pr-evidence self-check: ok');
}

if (import.meta.main) {
  try {
    const { values: v, positionals: [num] } = parseArgs({ allowPositionals: true, options: { repo: { type: 'string', default: 'rodneypantonial/sims3-modernization' }, 'body-file': { type: 'string' }, 'diff-file': { type: 'string' }, 'event-file': { type: 'string' }, 'self-check': { type: 'boolean' } } });
    if (v['self-check']) selfCheck();
    else {
      let pr: Pr;
      if (v['diff-file'] && (v['body-file'] || v['event-file'])) {
        pr = { body: v['body-file'] ? readFileSync(v['body-file'], 'utf8') : '', diff: readFileSync(v['diff-file'], 'utf8') };
        if (v['event-file']) {
          const e = JSON.parse(readFileSync(v['event-file'], 'utf8')), u = e.pull_request.user;
          pr = { ...pr, body: e.pull_request.body ?? '', author: u.login, bot: u.type === 'Bot', owner: e.repository.owner.login };
        }
      } else {
        if (!/^\d+$/.test(num ?? '') || !/^[\w.-]+\/[\w.-]+$/.test(v.repo!)) throw new Error('usage: node tools/pr-evidence.ts <PR number> [--repo <owner/name>] | --body-file <f> --diff-file <f>');
        const opts = { timeout: 60_000, maxBuffer: 1 << 28 }; // selftest-pure-ok: child timeout only, not exercised by the self-check
        const j = JSON.parse(ghDev(['pr', 'view', num, '-R', v.repo!, '--json', 'author,body'], opts));
        pr = { author: j.author.login, bot: !!j.author.is_bot, owner: v.repo!.split('/')[0], body: j.body, diff: ghDev(['pr', 'diff', num, '-R', v.repo!], opts) };
      }
      if (!pr.diff.includes('diff --git ')) throw new Error('the diff is empty or not a git diff');
      const r = check(pr, readFileSync(join(resolve(import.meta.dirname, '..'), FIXES, 'Fixes.cs'), 'utf8'));
      console.log(r.lines.join('\n'));
      process.exitCode = r.missing ? 1 : 0;
    }
  } catch (e) { console.error(`pr-evidence: not checked: ${(e as Error).message.slice(0, 300)}`); process.exitCode = 2; }
}
