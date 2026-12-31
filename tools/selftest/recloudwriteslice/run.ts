// Offline self-check of the sliced lot write core (RecloudWriteSliceCore.cs and RecloudWriteSliceRecords.cs, not connected to the
// game yet). Windows (.NET Framework csc).
//   node tools/selftest/recloudwriteslice/run.ts            rules
//   node tools/selftest/recloudwriteslice/run.ts --mutate   each mutation must FAIL (prints which survived)
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });

function run(core: string, tag: string, records = adapter): boolean {
  const r = join(out, `recloudwriteslice-records${tag}.cs`), c = join(out, `recloudwriteslice-core${tag}.cs`), exe = join(out, `recloudwriteslice-test${tag}.exe`);
  writeFileSync(c, core);
  writeFileSync(r, records);
  try {
    execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', `/out:${exe}`, join(import.meta.dirname, 'SliceTest.cs'), join(import.meta.dirname, 'AdapterTest.cs'), c, r], { stdio: tag ? 'ignore' : 'inherit' });
    execFileSync(exe, [], { stdio: tag ? 'ignore' : 'inherit' });
    return true;
  } catch { return false; }
}

const adapter = readFileSync(join(SRC, 'RecloudWriteSliceRecords.cs'), 'utf8').replace(/\r\n/g, '\n');
const core = readFileSync(join(SRC, 'RecloudWriteSliceCore.cs'), 'utf8').replace(/\r\n/g, '\n');
if (!process.argv.includes('--mutate')) process.exit(run(core, '') ? 0 : 1);

const coreMutants: [string, string][] = [
  ['if (state != kIdle) return false;', ''],
  ['now - t0 < budgetUs', 'now - t0 <= budgetUs'],
  ['(now == t0 || now - t0 < budgetUs)', '(now - t0 < budgetUs)'],
  ['state = kAborted;                   // until complete', ''],
  ['stale == null || stale() ||', 'stale != null && stale() ||'],
  [' || !Unchanged()', ''],
  ['if (blind) return false;', ''],
  ['if (!read) return false;', ''],
  ['r.Hashes(first, h)', 'r.Hashes(0, h)'],
  ['HashUs += hashed - now;', ''],
  ['now = hashed;', ''],
  ['now[i] != written[i]', 'now[i] != now[i]'],
  ['else blind = true;', ';'],
  ['if (r.Written != r.Count) return false;', ''],
  ['catch (Exception) { r.Rewind(pos); r.SaveNull(next); }', 'catch (Exception) { r.SaveNull(next); }'],
  ['if (why == null || state != kRecords) return null;', 'if (why == null) return null;'],
  ['on && hooked && !worldLot', 'hooked && !worldLot'],
  ['on && hooked && !worldLot', 'on && !worldLot'],
  ['on && hooked && !worldLot', 'on && hooked'],
  ['if (depth > 1) depth = 1;', ''],
  ['open = true;', 'open = false;'],
  ['if (open) return false;\n', '\n'],
  ['released = false;\n', '\n'],
  ['why == null || !open || ending', 'why == null || ending'],
  ['why == null || !open || ending', 'why == null || !open'],
  ['finally { End(); ending = false; }', 'finally { ending = false; }'],
  ['finally { End(); ending = false; }', 'finally { End(); }'],
  ['try { cancel(); }', 'try { }'],
  ['catch (Exception x) { why += " cancel-threw " + x.GetType().Name; }', ''],
  ['(flags & (1 << i)) != 0', '(flags & (1 << i)) == 0'],
  ['handle != 0 && !released', '!released'],
  ['handle != 0 && !released', 'handle != 0'],
  ['released = true;', ''],
  ['try { release(handle); } catch (Exception) { }', 'release(handle);'],
  ['try { release(handle); } catch (Exception) { }', ''],
  ['if (depth++ > 0) return;', 'depth++;'],
  ['--depth > 0) return;', 'depth-- < 0) return;'],
  ['depth == 0 || ', ''],
  ['set(i, ours[i]);', 'set(i, theirs[i]);'],
  ['ours[i] = get(i); ', ''],
  ['set(i, theirs[i]); ', ''],
  ['Array.Clear(ours, 0, kCount);\n            open = false', 'open = false'],
  ['open = false;', 'open = true;'],
  ['!open || ', ''],
  ['kind != RecloudWriteSliceCore.kEndAbort', 'kind == RecloudWriteSliceCore.kEndNormal'],
  ['i == 0 ? null : ', ''],
  ['set(i, null);', ''],
  ['try { d.Dispose(); } catch (Exception) { }', 'd.Dispose();'],
  ['finally { Leave(); }', 'finally { }'],
  ['return true;\n        }\n    }', 'return false;\n        }\n    }'],
];
let survived = 0, i = 0;
for (const [a, b] of coreMutants) {
  if (!core.includes(a)) { console.log(`NOMATCH core: ${a}`); survived++; continue; }
  if (run(core.replace(a, b), `-m${i++}`)) { console.log(`SURVIVED core: ${a} => ${b}`); survived++; }
}
const recordMutants: [string, string][] = [
  ['if (status[i] != 0) { Unreadable++; return false; }', ''],
  ['Marshaled++; MarshaledType = o == null ? "null" : o.GetType().Name; return false;', ''],
  ['&& !token', ''],
  ['into[slot[i]] = (ulong)hashes[i];', ''],
  [' || seed.Count != now.Count', ''],
  [' || name(now[e.Key]) != name(e.Value)', ''],
];
for (const [a, b] of recordMutants) {
  if (!adapter.includes(a)) { console.log(`NOMATCH records: ${a}`); survived++; continue; }
  if (run(core, `-m${i++}`, adapter.replace(a, b))) { console.log(`SURVIVED records: ${a} => ${b}`); survived++; }
}
console.log(`mutants: ${coreMutants.length + recordMutants.length - survived} killed, ${survived} survived`);
process.exit(survived ? 1 : 0);
