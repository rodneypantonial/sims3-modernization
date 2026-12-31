// Removes the whole copies bad merges left in PLAN.md (docs/12399). Sections (`## X`, and every `# Plan` with the dated
// bullets above it) with the same heading in different copies become one. Inside a section whole blocks (paragraph, list
// entry, table row, fenced code, sub-heading) are merged as a common supersequence: both copies keep their order, repeats
// inside one copy stay, and the two versions of an edited entry end up next to each other. No line is lost: the set of
// distinct lines (CR ignored) is checked before writing. Output is LF.
//   node tools/plan-dedupe.ts <PLAN.md> [--write]     node tools/plan-dedupe.ts --self-check
import assert from 'node:assert/strict';
import { readFileSync, writeFileSync } from 'node:fs';

const HEAD = /^(# Plan$|## )/, DATED = /^- \d{4}-\d\d-\d\d\b/, FENCE = /^\s*(`{3,}|~{3,})[^`]*$/;
const SEP = /^\s*\|[\s:|-]+\|\s*$/, ITEM = /^\s*(([-*+]|\d+\.) |\*\*)/; // a `**Title ...` line is an entry of its own

type Section = { key: string; head: string; pre: string[]; body: string[] };
type Block = { kind: 'gap' | 'fence' | 'head' | 'thead' | 'row' | 'item' | 'para'; text: string; after: string[]; copy: number };

function parse(L: string[]) {
  const secs: Section[] = [{ key: '', head: '', pre: [], body: [] }];
  const top = new Set(L.slice(0, L.indexOf('# Plan') + 1).filter(l => DATED.test(l)));
  const seen = new Map<string, number>(); // the nth `## X` of one copy joins only the nth `## X` of another
  let fence = '';
  for (const l of L) {
    const f = l.match(FENCE)?.[1];
    if (fence && l !== '# Plan') { if (f?.startsWith(fence)) fence = ''; secs.at(-1)!.body.push(l); continue; }
    fence = f ?? '';
    if (!HEAD.test(l)) { secs.at(-1)!.body.push(l); continue; }
    // the dated bullets above `# Plan` are that copy's top, not the end of the section before
    const pre: string[] = [], prev = secs.at(-1)!.body;
    // (some of its entries are hard-wrapped: start at the first bullet the file's own top has too, then take newer bullets above)
    if (l === '# Plan') {
      const k = prev.findIndex(x => top.has(x));
      if (k >= 0) pre.push(...prev.splice(k));
      while (prev.length && (!prev.at(-1) || DATED.test(prev.at(-1)!))) pre.unshift(prev.pop()!);
      while (pre.length && !pre[0]) prev.push(pre.shift()!); // the blank before them stays with the section
      seen.clear();
    }
    const n = (seen.get(l) ?? 0) + 1;
    seen.set(l, n);
    secs.push({ key: `${n} ${l}`, head: l, pre, body: [] });
  }
  return secs;
}

function blocks(L: string[], copy: number) {
  const out: Block[] = [];
  const add = (kind: Block['kind'], lines: string[]) => out.push({ kind, text: lines.join('\n'), after: [], copy });
  const starts = (l: string) => FENCE.test(l) || /^\s*(\||#{1,6} )/.test(l) || ITEM.test(l);
  for (let i = 0; i < L.length;) {
    const l = L[i];
    let j = i + 1;
    if (!l.trim()) { if (!out.length) add('gap', []); out.at(-1)!.after.push(l); i = j; continue; }
    const fence = l.match(FENCE)?.[1];
    if (fence) {
      while (j < L.length && !L[j].match(FENCE)?.[1].startsWith(fence)) j++;
      add('fence', L.slice(i, ++j));
    } else if (/^\s*#{1,6} /.test(l)) add('head', [l]);
    else if (/^\s*\|/.test(l)) {
      const h = SEP.test(L[j] ?? '');
      if (h) j++;
      add(h ? 'thead' : 'row', L.slice(i, j));
    } else {
      const item = ITEM.test(l);
      // a list entry keeps its indented continuation, also across blank lines
      for (;;) {
        while (j < L.length && L[j].trim() && !starts(L[j])) j++;
        let k = j;
        while (k < L.length && !L[k].trim()) k++;
        if (item && k > j && /^\s/.test(L[k] ?? '') && !starts(L[k])) j = k;
        else break;
      }
      add(item ? 'item' : 'para', L.slice(i, j));
    }
    i = j;
  }
  return out;
}

/** Shortest common supersequence of two block lists: `a` first where they differ. */
function merge(a: Block[], b: Block[], room: Map<string, number>) {
  const w = b.length + 1, len = new Int32Array((a.length + 1) * w);
  for (let i = a.length - 1; i >= 0; i--)
    for (let j = b.length - 1; j >= 0; j--)
      len[i * w + j] = a[i].text === b[j].text ? len[(i + 1) * w + j + 1] + 1 : Math.max(len[(i + 1) * w + j], len[i * w + j + 1]);
  const steps: [Block, 'a' | 'b' | 'both'][] = [];
  for (let i = 0, j = 0; i < a.length || j < b.length;) {
    if (i < a.length && j < b.length && a[i].text === b[j].text) { steps.push([a[i++], 'both']); j++; }
    else if (j >= b.length || (i < a.length && len[(i + 1) * w + j] >= len[i * w + j + 1])) steps.push([a[i++], 'a']);
    else steps.push([b[j++], 'b']);
  }
  // a long block is added only as often as the later copy has it more than the section does (else it only moved).
  // Short rows and table headers repeat by nature: always kept.
  const out: Block[] = [];
  let added = 0;
  for (const [x, from] of steps) {
    if (from === 'b') {
      if (x.text.length >= 60 && x.kind !== 'thead') {
        const n = room.get(x.text) ?? 0;
        if (n <= 0) continue;
        room.set(x.text, n - 1);
      }
      added += x.text ? x.text.split('\n').length : 0;
    }
    out.push({ ...x, after: [...x.after] });
  }
  // a blank that ended a list or table ends it after the appended entries, not in the middle
  let carried = false;
  for (let i = 1; i < out.length; i++) {
    const p = out[i - 1], x = out[i], list = p.kind === x.kind && (x.kind === 'row' || x.kind === 'item');
    if (p.copy === x.copy && !carried) continue;
    carried = list && p.after.length > 0;
    if (carried) { const b = p.after.splice(0); if (!x.after.length) x.after = b; }
    else if (p.copy !== x.copy && x.kind === 'para' && p.kind !== 'head' && p.kind !== 'gap' && !p.after.length) p.after.push('');
  }
  return { out, added };
}

const count = (B: Block[]) => B.reduce((m, x) => m.set(x.text, (m.get(x.text) ?? 0) + 1), new Map<string, number>());

const unblock = (B: Block[]) => B.flatMap(x => [...(x.text ? x.text.split('\n') : []), ...x.after]);

export function dedupe(text: string) {
  const L = text.replace(/\r\n/g, '\n').split('\n'), secs = parse(L);
  const out: Section[] = [], by = new Map<string, Section>();
  let last = 0, merged = 0, added = 0, copy = 0;
  for (const s of secs) {
    const t = by.get(s.key);
    if (!t) { out.splice(last + (out.length ? 1 : 0), 0, s); by.set(s.key, s); last = out.indexOf(s); continue; }
    merged++;
    last = out.indexOf(t);
    copy++;
    // the larger of the two parts, not their sum: an entry above `# Plan` in one copy can be below it in another
    const most = (x: Section, n: number) => {
      const m = count(blocks(x.pre, n));
      for (const [k, v] of count(blocks(x.body, n))) m.set(k, Math.max(v, m.get(k) ?? 0));
      return m;
    };
    const have = most(t, 0), room = most(s, copy);
    for (const [k, n] of room) room.set(k, n - (have.get(k) ?? 0));
    for (const part of ['pre', 'body'] as const) {
      const r = merge(blocks(t[part], 0), blocks(s[part], copy), room);
      t[part] = unblock(r.out);
      added += r.added;
    }
  }
  const lines = out.flatMap(s => s.key ? [...s.pre, s.head, ...s.body] : s.body);
  const after = new Set(lines), lost = [...new Set(L)].filter(l => l.trim() && !after.has(l)); // blank lines carry nothing
  if (lost.length) throw new Error(`plan-dedupe: ${lost.length} line(s) would be lost, first: ${lost[0].slice(0, 120)}`);
  const had = new Set(L), made = [...after].filter(l => l && !had.has(l));
  if (made.length) throw new Error('plan-dedupe: output has a line the input does not');
  return { text: lines.join('\n').replace(/\n*$/, '\n'), stats: { linesBefore: L.length, linesAfter: lines.length, distinct: after.size, sectionsMerged: merged, fromLaterCopies: added } };
}

function selfCheck() {
  const a = ['- 2026-01-02 new', '# Plan', '', 'intro', '## S', '| h |', '|---|', '| 1 |', '| 3 |', '## T', 't', ''];
  const b = ['- 2026-01-02 new', '- 2026-01-03 only theirs', '# Plan', '', 'intro', '## S', '| h |', '|---|', '| 1 |', '| 2 |', '| 3 |', '## U', 'u', '## T', 't', ''];
  const r = dedupe([...a, ...b].join('\r\n'));
  assert.equal(r.text, ['- 2026-01-02 new', '- 2026-01-03 only theirs', '# Plan', '', 'intro', '## S', '| h |', '|---|', '| 1 |', '| 2 |', '| 3 |', '## U', 'u', '## T', 't', ''].join('\n'));
  assert.equal(r.stats.fromLaterCopies, 2);
  assert.equal(dedupe(r.text).text, r.text);
  assert.equal(dedupe(a.join('\n')).text, a.join('\n'));
  // a hard-wrapped entry at the second copy's top stays out of the last section of the first
  const w = ['- 2026-01-02 new', 'wrapped tail', '# Plan', '## S', 's', ''];
  assert.equal(dedupe([...w, ...w].join('\n')).text, w.join('\n'));
  // two copies merged: the second run changes nothing
  const both = (x: string[], y: string[]) => {
    const t = dedupe(['# Plan', '## S', ...x, '# Plan', '## S', ...y, ''].join('\n')).text;
    assert.equal(dedupe(t).text, t);
    return `${t}\n`.split('\n').slice(2, -1);
  };
  // an added fenced block and table keep their fences and separator, after the blocks they followed
  const code = ['```', 'x = 1', '', '## not a heading', '```'], code2 = ['```', 'y = 2', '```'], tab = ['| h |', '|---|', '| 1 |'];
  assert.deepEqual(both([...code, '', ...tab, ''], [...code, '', ...tab, '', ...code2, '', '| g |', '|---|', '| 1 |', '']),
    [...code, '', ...tab, '', ...code2, '', '| g |', '|---|', '| 1 |', '']);
  // repeats inside one copy stay
  const rep = ['- same', '- same', '- same', '- same', ''];
  assert.deepEqual(both(rep, rep), rep);
  assert.deepEqual(both(['- same', ''], rep), rep);
  const twice = ['# Plan', '## S', 'x', '## S', 'x', ''].join('\n');
  assert.equal(dedupe(twice).text, twice);
  // both versions of an edited entry, next to each other, both orders kept
  assert.deepEqual(both(['- a', '- b old', '  tail', '- c', ''], ['- a', '- b new', '  tail', '- c', '']), ['- a', '- b old', '  tail', '- b new', '  tail', '- c', '']);
  assert.deepEqual(both(['one', 'two', ''], ['one', 'three', '']), ['one', 'two', '', 'one', 'three', '']);
  // a long entry that only moved is not doubled
  const long = '- ' + 'm'.repeat(70);
  assert.deepEqual(both([long, '- k', ''], ['- k', long, '']), [long, '- k', '']);
  const top = `- 2026-01-01 ${long}`;
  assert.equal(dedupe([top, '# Plan', '## S', 's', '# Plan', '', top, '## S', 's', ''].join('\n')).text.split(top).length, 2);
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
