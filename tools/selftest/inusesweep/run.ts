// Offline self-check of the game-independent rules of inusesweep
// (mods/ts3fixes/src/InUseSweepCore.cs, docs/961). Windows (.NET Framework csc), or TS3_CSC on Linux.
//   node tools/selftest/inusesweep/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const exe = join(out, 'inusesweep-test.exe');
const src = (name: string) => join(ROOT, 'mods', 'ts3fixes', 'src', name);
execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`,
  join(import.meta.dirname, 'InUseSweepTest.cs'), src('InUseSweepCore.cs'), src('InUseDirectCore.cs'), src('HhSharedCore.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit' });
// game side: a continuation keeps its GroupId, so the mark must hold that and never Id
const game = readFileSync(src('InUseSweep.cs'), 'utf8');
if (!game.includes('head.GroupId') || /head\.Id\b/.test(game) || !game.includes('InUseSweepCore.Retaken(headId, old.Ver, ver)'))
  throw new Error('inusesweep: the sweep must compare the head GroupId and the use list version');
