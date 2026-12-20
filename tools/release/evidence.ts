// WIP (docs/handoff/release-evidence-1220.md): lists the switches whose shipped default changed between two releases.
// Not built yet: evidence data, --check, --write-notes, author/PR. Nothing may rely on this as a release gate.
//   node tools/release/evidence.ts --list <previous tag> <release commit>
//   node tools/release/evidence.ts --self-test
// Source: the <kX value="..."/> defaults in tools/setup/build-fixes.ts and the keys of native/ts3native/ts3native.ini at both commits.
// Cannot see: a code change behind a switch whose default did not change (PR #1178), and changes without a switch.
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';

const show = (ref: string, file: string) => execFileSync('git', ['show', `${ref}:${file}`], { cwd: import.meta.dirname, encoding: 'utf8', maxBuffer: 1 << 28, timeout: 30000, windowsHide: true });
export const tunables = (src: string) => Object.fromEntries([...src.matchAll(/<(k\w+) value="([^"]*)"/g)].map(m => [m[1], m[2]]));
export function iniKeys(src: string): Record<string, string> {
  const out: Record<string, string> = {};
  let section = '';
  for (const l of src.split(/\r?\n/)) {
    const s = /^\[(.+)\]/.exec(l), k = /^(\w+)\s*=\s*([^;]*)/.exec(l);
    if (s) section = s[1]; else if (k) out[`[${section}] ${k[1]}`] = k[2].trim();
  }
  return out;
}
// new switches that ship off change nothing for a player, so they are left out
export const changed = (a: Record<string, string>, b: Record<string, string>) => [...new Set([...Object.keys(a), ...Object.keys(b)])]
  .filter(k => a[k] !== b[k] && !(a[k] === undefined && /^(False|0)$/.test(b[k]))).map(k => ({ id: k, from: a[k] ?? null, to: b[k] ?? null }));

const [cmd, prev, rel] = process.argv.slice(2);
if (cmd === '--self-test') {
  assert.deepEqual(changed(tunables('<kA value="False" /><kC value="1" />'), tunables('<kA value="True" /><kB value="True" /><kD value="False" /><kC value="1" />')),
    [{ id: 'kA', from: 'False', to: 'True' }, { id: 'kB', from: null, to: 'True' }], 'flipped and new-on listed; new-off and equal not');
  assert.deepEqual(changed({ kA: 'True' }, {}), [{ id: 'kA', from: 'True', to: null }], 'removed switch listed');
  assert.deepEqual(iniKeys('[S]\nA=1 ; note\n;B=2'), { '[S] A': '1' });
  console.log('evidence self-test ok');
} else if (cmd === '--list' && prev && rel) {
  const rows = ([['tools/setup/build-fixes.ts', tunables], ['native/ts3native/ts3native.ini', iniKeys]] as const).flatMap(([f, p]) => changed(p(show(prev, f)), p(show(rel, f))));
  for (const r of rows) console.log(`${r.id}\t${r.from ?? 'new'}\t${r.to ?? 'removed'}`);
  console.log(`${rows.length} switches`);
} else { console.error('usage: evidence.ts --list <prev> <release> | --self-test'); process.exit(2); }
