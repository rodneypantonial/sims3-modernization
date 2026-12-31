// The game's mscorlib casts the target array in Dictionary KeyCollection / ValueCollection CopyTo, so new ArrayList(d.Keys)
// and new ArrayList(d.Values) throw InvalidCastException in game (desktop .NET does not, so no csc test can show it).
// Fails on that pattern in our mod sources. Enumerate the collection, or copy it by hand.
//   node tools/selftest/arraylistkeys/run.ts
import assert from 'node:assert/strict';
import { readdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const BAD = /new\s+ArrayList\s*\(\s*[\w.\[\]]+\.(Keys|Values)\b/;
assert(BAD.test('foreach (object k in new ArrayList(m.Keys))') && BAD.test('new ArrayList(a.b.Values)'));
assert(!BAD.test('new ArrayList(hs)') && !BAD.test('new ArrayList(m.Count)'));

const mods = join(resolve(import.meta.dirname, '..', '..', '..'), 'mods');
const hits: string[] = [];
let files = 0;
for (const f of readdirSync(mods, { recursive: true, encoding: 'utf8' })) {
  if (!f.endsWith('.cs')) continue;
  files++;
  readFileSync(join(mods, f), 'utf8').split('\n').forEach((l, i) => { if (BAD.test(l.split('//')[0])) hits.push(`${f}:${i + 1}`); });
}
assert(files > 100, `only ${files} .cs files scanned`);
assert.deepEqual(hits, [], 'new ArrayList(Keys|Values) throws in the game');
console.log(`arraylistkeys: ${files} files, 0 hits`);
