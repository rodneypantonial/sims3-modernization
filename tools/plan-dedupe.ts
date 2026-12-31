// Removes the whole copies bad merges left in PLAN.md (docs/12399). Sections (`## X`, and every `# Plan` with the dated
// bullets above it) with the same heading become one; a later copy adds only the lines the section does not have yet, after the
// line they followed there. No line is lost: the set of distinct lines (CR ignored) is checked before writing. Output is LF.
//   node tools/plan-dedupe.ts <PLAN.md> [--write]     node tools/plan-dedupe.ts --self-check
import assert from 'node:assert/strict';
import { readFileSync, writeFileSync } from 'node:fs';

const HEAD = /^(# Plan$|## )/, DATED = /^- \d{4}-\d\d-\d\d\b/;

type Section = { key: string; pre: string[]; body: string[] };

function parse(L: string[]) {
  const secs: Section[] = [{ key: '', pre: [], body: [] }];
  const top = new Set(L.slice(0, L.indexOf('# Plan') + 1).filter(l => DATED.test(l)));
  for (const l of L) {
    if (!HEAD.test(l)) { secs.at(-1)!.body.push(l); continue; }
    // the dated bullets above `# Plan` are that copy's top, not the end of the section before
    const pre: string[] = [], prev = secs.at(-1)!.body;
    // (some of its entries are hard-wrapped: start at the first bullet the file's own top has too, then take newer bullets above)
    if (l === '# Plan') {
      const k = prev.findIndex(x => top.has(x));
      if (k >= 0) pre.push(...prev.splice(k));
      while (prev.length && (!prev.at(-1) || DATED.test(prev.at(-1)!))) pre.unshift(prev.pop()!);
    }
    secs.push({ key: l, pre, body: [] });
  }
  return secs;
}

/** Inserts into `into` the lines of `from` it lacks, each run after the last shared line before it. */
function addNew(into: string[], from: string[], have: Set<string>) {
  let anchor = '', run: string[] = [], added = 0;
  const flush = () => {
    while (run.length && !run.at(-1)) run.pop();
    if (run.length) into.splice(anchor ? into.indexOf(anchor) + 1 : 0, 0, ...run);
    if (run.length) anchor = run.at(-1)!;
    run = [];
  };
  for (const l of from) {
    if (l && !have.has(l)) { run.push(l); have.add(l); added++; }
    else if (!l && run.length) run.push(l);
    else if (l) { flush(); anchor = l; }
  }
  flush();
  return added;
}

export function dedupe(text: string) {
  const L = text.replace(/\r\n/g, '\n').split('\n'), secs = parse(L);
  const out: Section[] = [], by = new Map<string, Section>();
  let last = 0, merged = 0, added = 0;
  for (const s of secs) {
    const t = by.get(s.key);
    if (!t) { out.splice(last + (out.length ? 1 : 0), 0, s); by.set(s.key, s); last = out.indexOf(s); continue; }
    merged++;
    last = out.indexOf(t);
    const have = new Set([...t.pre, ...t.body]);
    added += addNew(t.pre, s.pre, have) + addNew(t.body, s.body, have);
  }
  const lines = out.flatMap(s => s.key ? [...s.pre, s.key, ...s.body] : s.body);
  const after = new Set(lines), lost = [...new Set(L)].filter(l => l && !after.has(l)); // blank lines carry nothing
  if (lost.length) throw new Error(`plan-dedupe: ${lost.length} line(s) would be lost, first: ${lost[0].slice(0, 120)}`);
  const had = new Set(L), made = [...after].filter(l => !had.has(l));
  if (made.length) throw new Error('plan-dedupe: output has a line the input does not');
  return { text: lines.join('\n').replace(/\n*$/, '\n'), stats: { linesBefore: L.length, linesAfter: lines.length, distinct: after.size, sectionsMerged: merged, fromLaterCopies: added } };
}

function selfCheck() {
  const a = ['- 2026-01-02 new', '# Plan', '', 'intro', '## S', '| h |', '|---|', 'row 1', 'row 3', '## T', 't', ''];
  const b = ['- 2026-01-02 new', '- 2026-01-03 only theirs', '# Plan', '', 'intro', '## S', '| h |', '|---|', 'row 1', 'row 2', 'row 3', '## U', 'u', '## T', 't', ''];
  const r = dedupe([...a, ...b].join('\r\n'));
  assert.equal(r.text, ['- 2026-01-02 new', '- 2026-01-03 only theirs', '# Plan', '', 'intro', '## S', '| h |', '|---|', 'row 1', 'row 2', 'row 3', '## U', 'u', '## T', 't', ''].join('\n'));
  assert.equal(r.stats.fromLaterCopies, 2);
  assert.equal(dedupe(r.text).text, r.text);
  assert.equal(dedupe(a.join('\n')).text, a.join('\n'));
  // a hard-wrapped entry at the second copy's top stays out of the last section of the first
  const w = ['- 2026-01-02 new', 'wrapped tail', '# Plan', '## S', 's', ''];
  assert.equal(dedupe([...w, ...w].join('\n')).text, w.join('\n'));
  console.log('plan-dedupe self-check ok');
}

if (import.meta.main ?? process.argv[1]?.replaceAll('\\', '/').endsWith('tools/plan-dedupe.ts')) {
  const [file] = process.argv.slice(2).filter(a => !a.startsWith('--'));
  if (process.argv.includes('--self-check')) selfCheck();
  else if (!file) { console.error('usage: node tools/plan-dedupe.ts <PLAN.md> [--write] | --self-check'); process.exit(2); }
  else {
    const r = dedupe(readFileSync(file, 'utf8'));
    if (process.argv.includes('--write')) writeFileSync(file, r.text);
    console.log(JSON.stringify({ ...r.stats, size: r.text.length, written: process.argv.includes('--write') }));
  }
}
