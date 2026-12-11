// Offline self-check of the keep row's world-builder data ids (mods/ts3fixes/src/CloudedBorn.cs, docs/370 §213/§214).
// The mark runs at the end of the StartupComplete hook, after EA destroyed every data object: a live query there finds none
// (EA 1208w France foldfd: wbd=0 on every keep row, Nectary data-keyed readers objects=0). The ids must come from a snapshot
// taken before EA's body. Text checks on the source, then source mutants that must fail them.
//   node tools/selftest/keepwbd/run.ts [file]   (file: check another copy of CloudedBorn.cs, e.g. the pre-fix one: must FAIL)
import { readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const born = readFileSync(process.argv[2] ?? join(ROOT, 'mods', 'ts3fixes', 'src', 'CloudedBorn.cs'), 'utf8');

function body(src: string, head: RegExp): string {
  const m = head.exec(src);
  if (!m) return '';
  let i = src.indexOf('{', m.index), d = 0;
  for (let j = i; j < src.length; j++) { if (src[j] === '{') d++; else if (src[j] === '}' && --d === 0) return src.slice(i, j + 1); }
  return '';
}
function checks(b: string): [string, boolean][] {
  const hook = body(b, /public static void WbCompleteHook\(\)/), keep = body(b, /static List<ObjectGuid> CbKeepCloud\(/);
  const snap = hook.indexOf('CbWbdSnapTake();'), orig = hook.indexOf('WbCompleteOrig();'), mark = hook.indexOf('CbMark();');
  return [
    ['premise: the mark runs after EA StartupComplete', orig >= 0 && mark > orig],
    ['snapshot taken before EA StartupComplete', snap >= 0 && orig > snap],
    ['keep cloud list reads the snapshot', /foreach \(ulong\[\] w in sCbWbdSnap\)/.test(keep)],
    ['keep cloud list has no live data-object query', keep !== '' && !/GetObjects<[\w.]*WorldBuilderDataObject>/.test(keep)],
    ['snapshot is every live data object', /static void CbWbdSnapTake\(\)\s*\{\s*sCbWbdSnap\.Clear\(\);[^]{0,200}GetObjects<[\w.]*WorldBuilderDataObject>\(\)/.test(b)],
  ];
}
let bad = 0;
for (const [n, ok] of checks(born)) if (!ok) { console.log('FAIL keepwbd: ' + n); bad++; }
if (bad) process.exit(1);
if (process.argv[2]) { console.log('keepwbd ok on ' + process.argv[2]); process.exit(0); }

const mutants: [string, (b: string) => string][] = [
  ['snapshot after EA destroy (the foldfd bug)', b => b.replace(/(\n\s+try \{ if \(ShortcutOn\("cloudedborn"\)\) CbWbdSnapTake\(\);[^\n]*)(\n\s+WbCompleteOrig\(\);)/, '$2$1')],
  ['keep list back to the live query (§213 as built)', b => b.replace('foreach (ulong[] w in sCbWbdSnap)', 'foreach (WorldBuilderData.WorldBuilderDataObject w in Queries.GetObjects<WorldBuilderData.WorldBuilderDataObject>())')],
  ['snapshot dropped', b => b.replace(/\n\s+try \{ if \(ShortcutOn\("cloudedborn"\)\) CbWbdSnapTake\(\);[^\n]*/, '')],
];
for (const [name, m] of mutants) {
  const b2 = m(born);
  if (b2 === born) { console.log('FAIL keepwbd mutation anchor missing: ' + name); process.exit(1); }
  if (checks(b2).every(([, ok]) => ok)) { console.log('FAIL keepwbd mutant survived: ' + name); process.exit(1); }
}
console.log(`keepwbd source checks ok (${checks(born).length}), mutations killed ${mutants.length}/${mutants.length}`);
