// Offline self-check of tools/pw-page-compare.ts on made-up pages.
//   node tools/selftest/pwpagecompare/run.ts            rules
//   node tools/selftest/pwpagecompare/run.ts --mutate   each mutant must load, start and fail a check; else "survived" or "not proven"
import { execFileSync } from 'node:child_process';
import { mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const tool = resolve(import.meta.dirname, '..', '..', 'pw-page-compare.ts');

if (process.argv.includes('--mutate')) {
  const src = readFileSync(tool, 'utf8').replace(/\r\n/g, '\n').replace("'./save-objs.ts'", `'${pathToFileURL(resolve(tool, '..', 'save-objs.ts'))}'`);
  const dir = mkdtempSync(join(tmpdir(), 'pwcmp-'));
  const run = (text: string, n: number): string => {
    const file = join(dir, `m${n}.ts`); writeFileSync(file, text);
    try { execFileSync(process.execPath, [import.meta.filename], { env: { ...process.env, PWCMP: file }, stdio: 'pipe', windowsHide: true, timeout: 30000 }); return 'pass'; }
    catch (e: any) { return /^FAIL /m.test(String(e.stdout)) ? 'failed' : `no FAIL line, exit ${e.status ?? e.code}`; }
  };
  if (run(src, 0) !== 'pass') { console.log('unmutated test does not pass: no mutant proves anything'); process.exit(1); }
  const mutants: [string, string][] = [
    ['!diffs.length && !unknown.length', '!diffs.length'],
    ['!diffs.length && !unknown.length', '!unknown.length'],
    ['catch (e) { unknown.push(page(-1, `unreadable', 'catch (e) { void (page(-1, `unreadable'],
    ['if (endsB.length !== B.n)', 'if (false)'],
    ['B.end = i => endsB[i];', ''],
    ['if (!(roots > 0 && roots <= A.n && roots <= B.n))', 'if (false)'],
    ["diffs.push(page(-1, `${k}", "void (page(-1, `${k}"],
    ['else if (JSON.stringify(la[k]) !== JSON.stringify(lb[k])) note(cause);', ''],
    ["if (dead > 0) note('dead-bytes', dead);", ''],
    ['differ(pa + n, \'value differs\'); if (ea - pa !== eb - pb) break;', 'differ(pa + n, \'value differs\'); break;'],
    ["if (i !== j) note('record-order');", ''],
    ['unknown.push({ record: i, type: \'?\'', 'void ({ record: i, type: \'?\''],
    ['x.marks.filter(m => m.f && m.at <= at).at(-1)?.f ?? ', ''],
    ['if (x.marks.some(m => m.guess))', 'if (false)'],
    ["differ(pa + n, 'value differs'); if", 'if'],
    ["if (s || t) differ(ea, 'another shape'); ", ''],
    ["differ(ea, `${s.kind} and ${t.kind}`); ", ''],
    ['cls(A, s.v) !== cls(B, t.v)', 's.v !== t.v'],
    ['cls(A, s.v) !== cls(B, t.v)', 'false'],
    ['key(A, s.v) !== key(B, t.v)', 's.v !== t.v'],
    ['key(A, s.v) !== key(B, t.v)', 'false'],
    ["differ(ea, 'protected marker differs')", '0'],
    ["if (s.v !== t.v) differ(ea, 'null on one side');", ''],
    ["if (to.get(s.v - 1) !== t.v - 1) differ(ea, 'points at another object');", ''],
    ['|| from.has(t.v - 1)', ''],
    ['else pair(s.v - 1, t.v - 1);', ''],
    ['if (!to.has(i)) unknown.push', 'if (false) unknown.push'],
    ['if (!from.has(j)) unknown.push', 'if (false) unknown.push'],
    ["diffs.length || unknown.length || harmless['record-order']", "harmless['record-order']"],
    ["|| harmless['record-order'] ", ''],
    ["|| harmless['class-order'] ", ''],
    ["|| harmless['key-order']", ''],
  ];
  let survived = 0, unproven = 0;
  mutants.forEach(([a, b], i) => {
    if (!src.includes(a)) { console.log(`NOMATCH: ${a}`); survived++; return; }
    const got = run(src.replace(a, b), i + 1);
    if (got === 'pass') { console.log(`SURVIVED: ${a} => ${b}`); survived++; }
    else if (got !== 'failed') { console.log(`NOT PROVEN: ${a} => ${b} (${got})`); unproven++; }
  });
  console.log(`mutants: ${mutants.length - survived - unproven} killed, ${unproven} not proven, ${survived} survived`);
  process.exit(survived || unproven ? 1 : 0);
}

const { compare } = await import(pathToFileURL(process.env.PWCMP ?? tool).href) as typeof import('../../pw-page-compare.ts');

// made-up pages: classes, keys, records. A record is bytes; the helpers below write them.
const i32 = (v: number) => { const b = Buffer.alloc(4); b.writeInt32LE(v); return b; };
const str = (s: string) => Buffer.concat([Buffer.from([s.length]), Buffer.from(s)]);
const cl = (name: string, ...fields: [string, number][]) => Buffer.concat([Buffer.from([0]), str(name), Buffer.from([fields.length]), ...fields.flatMap(([f, c]) => [str(f), Buffer.from([c])])]);
const NODE = cl('Node', ['value', 9], ['next', 1], ['key', 25]), LEAF = cl('Leaf', ['value', 9]), OTHER = cl('Else', ['value', 9]), DEL = cl('Del');
const node = (c: number, v: number, next: number, key = 0) => Buffer.concat([Buffer.from([16]), i32(c), i32(v), i32(next), i32(key)]);
const leaf = (c: number, v: number) => Buffer.concat([Buffer.from([16]), i32(c), i32(v)]);
const del = (c: number, target: number) => Buffer.concat([Buffer.from([16]), i32(c), Buffer.from([1]), i32(target), i32(0)]);
function page(records: Buffer[], classes = [NODE, LEAF], keys = [1, 2], dead: Record<number, number> = {}) {
  let p = 28; const offs: number[] = [], ends: number[] = [];
  const body = records.map((r, i) => { offs.push(p); p += r.length; ends.push(p); const pad = Buffer.alloc(dead[i] ?? 0, 9); p += pad.length; return Buffer.concat([r, pad]); });
  const tab = p, ct = tab + 4 * records.length, kt = ct + classes.reduce((n, c) => n + c.length, 0);
  const head = [i32(1280), Buffer.from('OBJS'), i32(classes.length), i32(records.length), i32(ct), i32(tab), i32(kt)];
  const keyb = keys.map(k => Buffer.concat([i32(k), i32(0), i32(0), i32(0)]));
  return { b: Buffer.concat([...head, ...body, ...offs.map(i32), ...classes, i32(keys.length), ...keyb]), ends };
}
let fails = 0;
const check = (name: string, ok: boolean) => { if (!ok) { fails++; console.log('FAIL ' + name); } };
const has = (rows: { record: number; field: string; what: string }[], record: number, field: string, what: RegExp) => rows.some(d => d.record === record && d.field === field && what.test(d.what));

// root 0 -> 1 -> 2
const base = () => [node(0, 5, 2), node(0, 6, 3, 1), leaf(1, 7)];
const ea = page(base()).b;
const cmp = (records: Buffer[], classes?: Buffer[], keys?: number[]) => compare(ea, page(records, classes, keys).b, 1);
let r = cmp(base());
check('equal', r.equal && !r.diffs.length && !r.unknown.length && !Object.keys(r.harmless).length);
r = cmp([node(0, 5, 2), node(0, 8, 3, 1), leaf(1, 7)]);
check('one field changed', !r.equal && r.diffs.length === 1 && has(r.diffs, 1, 'value', /value differs/) && r.diffs[0].type === 'Node');
r = cmp([node(0, 5, 3), leaf(1, 7), node(0, 6, 2, 1)]);
check('records in another order', r.equal && r.harmless['record-order'] === 2);
r = compare(ea, page([node(1, 5, 2, 1), node(1, 6, 3, 0), leaf(0, 7)], [LEAF, NODE], [2, 1]).b, 1);
check('classes and keys in another order', r.equal && r.harmless['class-order'] === 1 && r.harmless['key-order'] === 1);
check('another resource key', has(cmp([node(0, 5, 2), node(0, 6, 3, 0), leaf(1, 7)]).diffs, 1, 'key', /resource key/));
check('a key only in ours', cmp(base(), undefined, [1, 3]).diffs.some(d => /keys differ/.test(d.what)));
check('another class', has(cmp([node(0, 5, 2), node(0, 6, 3, 1), leaf(1, 7)], [NODE, OTHER]).diffs, 2, 'byte 1', /class Leaf and Else/));
const two = page([node(0, 5, 2), node(0, 6, 3), node(0, 1, 1)]).b;
check('index points at another object', has(compare(two, page([node(0, 5, 2), node(0, 6, 2), node(0, 1, 1)]).b, 1).diffs, 1, 'next', /another object/));
check('two objects on one of ours', has(compare(page([node(0, 5, 2), node(0, 6, 3), leaf(1, 7)]).b, page([node(0, 5, 2), node(0, 6, 1), leaf(1, 7)]).b, 1).diffs, 1, 'next', /another object/));
check('null on one side', has(cmp([node(0, 5, 2), node(0, 6, 0, 1), leaf(1, 7)]).diffs, 1, 'next', /null on one side/));
r = cmp([node(0, 5, 2), node(0, 6, 0, 1)]);
check('missing record', !r.equal && r.unknown.some(d => d.record === 2 && d.type === 'EA'));
r = cmp([...base(), leaf(1, 7)]);
check('extra record', !r.equal && r.unknown.some(d => d.record === 3 && d.type === 'ours'));
r = compare(ea, ea.subarray(0, ea.length - 3), 1);
check('truncated page', !r.equal && /unreadable page/.test(r.unknown[0]?.what));
r = cmp([node(0, 5, 2), node(0, 6, 3, 1), leaf(1, 7).subarray(0, 7)]);
check('cut record is unknown', !r.equal && r.unknown.some(d => d.record === 2 && /cannot read/.test(d.what)));
check('no roots, nothing compared', [0, 4].every(n => /^roots/.test(compare(ea, ea, n).unknown[0]?.what)));
const bare = (...b: number[]) => page([Buffer.from(b)], [DEL]).b;
check('another kind of index', has(compare(bare(1, 0, 0, 0, 0), bare(25, 0, 0, 0, 0), 1).diffs, 0, 'byte 1', /ref and key/));
check('another protected marker', has(compare(bare(22, 0x8f, 0xff, 0xff, 0xff, 0x7f), bare(22, 0x88, 0x80, 0x80, 0x80, 0), 1).diffs, 0, 'byte 1', /protected marker/));
const pairs = (n: number) => page([Buffer.concat([Buffer.from([16]), i32(0), Buffer.from([n]), ...Array.from({ length: n * 2 }, () => i32(0))])], [DEL]).b;
check('one index more', compare(pairs(1), pairs(2), 1).diffs.some(d => /another shape/.test(d.what)));
check('another tag', has(compare(page([leaf(0, 1)], [LEAF]).b, page([Buffer.concat([Buffer.from([9]), i32(1)])], [LEAF]).b, 1).diffs, 0, 'byte 0', /value differs/));

const moved = page(base(), undefined, undefined, { 0: 6 });
r = compare(ea, moved.b, 1, moved.ends);
check('dead bytes with our end list', r.equal && r.harmless['dead-bytes'] === 6);
check('dead bytes without it are unknown', !compare(ea, moved.b, 1).equal);
check('an end list of another length', [moved.ends.slice(1), [...moved.ends, 0]].every(e => /end list/.test(compare(ea, moved.b, 1, e).unknown[0]?.what)));

// a body read as a delegate only because it fits
const g = () => [node(0, 5, 2), del(1, 3), leaf(2, 7)], gc = [NODE, DEL, LEAF];
const gp = page(g(), gc).b;
check('guessed body, pages identical', compare(gp, gp, 1).equal);
const guessed = (x: ReturnType<typeof compare>) => !x.equal && x.unknown.some(d => d.record === 1 && /guessed/.test(d.what));
check('guessed body, a value changed elsewhere', guessed(compare(gp, page([node(0, 4, 2), del(1, 3), leaf(2, 7)], gc).b, 1)));
check('guessed body, records moved', guessed(compare(gp, page([node(0, 5, 3), leaf(2, 7), del(1, 2)], gc).b, 1)));
check('guessed body, other bytes', guessed(compare(gp, page([node(0, 5, 2), del(1, 0), leaf(2, 7)], gc).b, 1)));
check('guessed body, classes moved', guessed(compare(gp, page([node(1, 5, 2), del(0, 3), leaf(2, 7)], [DEL, NODE, LEAF]).b, 1)));
const gk = (keys: number[], k: number) => page([node(0, 5, 2, k), del(1, 3), leaf(2, 7)], gc, keys).b;
check('guessed body, keys moved', guessed(compare(gk([1, 2], 0), gk([2, 1], 1), 1)));

console.log(fails ? `${fails} failed` : 'ok');
process.exit(fails ? 1 : 0);
