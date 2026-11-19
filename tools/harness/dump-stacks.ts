// Triage extraction for a minidump: writes <name>-stacks.txt next to <name>.dmp (non-empty = triage done, cleanup.ts may then delete the .dmp).
//   node tools/harness/dump-stacks.ts <file.dmp>     exit 0 written/already there, 3 unreadable
//   node tools/harness/dump-stacks.ts --self-check
// Content: tools/dump-locks.ts (waiting threads, critical-section owners, deadlock verdict). Called right after capture by game-alive.ts
// (hang capture, kill dump) and by cleanup.ts for dumps that have no stacks file yet (docs/283).
import { spawnSync } from 'node:child_process';
import { existsSync, mkdtempSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

export const stacksPath = (dmp: string) => dmp.replace(/\.dmp$/i, '') + '-stacks.txt';
export const hasStacks = (dmp: string) => { try { return statSync(stacksPath(dmp)).size > 0; } catch { return false; } };

export function extractStacks(dmp: string, tool = join(import.meta.dirname, '..', 'dump-locks.ts')): boolean {
  if (hasStacks(dmp)) return true;
  const r = spawnSync(process.execPath, [tool, dmp], { encoding: 'utf8', timeout: 300e3, windowsHide: true });
  const out = `${r.stdout ?? ''}`.trim();
  if (r.status !== 0 || !out) return false;
  writeFileSync(stacksPath(dmp), `# triage extraction of ${dmp.split(/[\/]/).at(-1)} (tools/dump-locks.ts), ${new Date().toISOString()}\n${out}\n`);
  return true;
}

if (import.meta.main) {
  const a = process.argv[2];
  if (a === '--self-check') {
    const d = mkdtempSync(join(tmpdir(), 'dump-stacks-')), f = join(d, 'x.dmp'), t = join(d, 'fake-tool.ts');
    try {
      writeFileSync(f, 'junk'); writeFileSync(t, "console.log('thread 1 waits on cs 0x10 owned by thread 2');");
      if (extractStacks(f, join(d, 'missing.ts'))) throw new Error('missing tool must fail');
      if (hasStacks(f)) throw new Error('no file expected');
      if (!extractStacks(f, t) || !hasStacks(f)) throw new Error('fake tool output must become the stacks file');
      if (!existsSync(join(d, 'x-stacks.txt'))) throw new Error('stacks path');
      console.log('ok   dump-stacks self-check');
    } finally { rmSync(d, { recursive: true, force: true }); }
  } else if (a) process.exit(extractStacks(a) ? 0 : 3);
  else { console.error('usage: node tools/harness/dump-stacks.ts <file.dmp>'); process.exit(2); }
}
