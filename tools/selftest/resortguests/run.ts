// VIP rooms, assigned towers and missed days of a resort that is out (docs/handoff/resort-guests-1230.md): rules and wiring.
//   node tools/selftest/resortguests/run.ts            rules + wiring
//   node tools/selftest/resortguests/run.ts --mutate   each mutation of a scratch copy (core or wiring) must FAIL
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { testPasses, once, killed as isKilled } from '../mutant.ts';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src'), OUT = join(ROOT, 'build', 'selftest');
mkdirSync(OUT, { recursive: true });
const rd = (f: string) => readFileSync(join(SRC, f), 'utf8').replace(/\r\n/g, '\n');
const core = rd('ResortGuestCore.cs');

function run(src: string, tag: string): boolean {
  const c = join(OUT, `resortguests-core${tag}.cs`), exe = join(OUT, `resortguests${tag}.exe`);
  writeFileSync(c, src);
  // a mutant that does not compile throws here: it must not count as killed
  execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'ResortGuestTest.cs'), join(SRC, 'ResortStaffCore.cs'), c], { stdio: tag ? 'ignore' : 'inherit' });
  return testPasses(exe, tag, 60000);
}

// one row = file, text that must be there once; its mutant is the file without that text
const WIRE: [string, string, string][] = [
  ['hooks applied', 'CloudedResort.cs', 'ApplyCloudedResortGuests();'],
  ['door removal asks for our drop by id', 'CloudedResortGuests.cs', 'if (!ResortGuestCore.KeepDoor(RgOn(), sRsf.KeepOnDispose(doorId.Value))) { RemoveOrig(doorId); return; }'],
  ['refresh asks before EA\'s body and before viproomrefresh', 'VipRoomRefresh.cs', 'try { if (RgSkipRefresh(rm)) return; }'],
  ['refresh reads the switch and the lot', 'CloudedResortGuests.cs', 'if (!ResortGuestCore.SkipRefresh(RgOn(), CbOut(lot))) return false;'],
];
const MUT: [string, string, string][] = [
  ['every removal held back', 'on && ourDrop', 'on'],
  ['switch off still keeps doors', 'on && ourDrop', 'ourDrop'],
  ['refresh never runs', 'on && lotOut', 'on'],
  ['switch off still skips the refresh', 'on && lotOut', 'lotOut'],
];

let bad = 0;
if (!run(core, '')) bad++;
const files: Record<string, string> = Object.fromEntries([...new Set(WIRE.map(w => w[1]))].map(f => [f, rd(f)]));
const wired = (f: Record<string, string>) => WIRE.filter(([, file, text]) => f[file].split(text).length !== 2);
for (const [n] of wired(files)) { bad++; console.log(`FAIL wiring: ${n}`); }
if (process.argv.includes('--mutate')) {
  let killed = 0;
  MUT.forEach(([n, a, b], i) => { if (isKilled(n, () => run(once(core, a, b), `-m${i}`))) killed++; else bad++; });
  for (const [n, f, text] of WIRE) if (wired({ ...files, [f]: files[f].replace(text, '') }).length) killed++; else { bad++; console.log(`SURVIVED ${n}`); }
  console.log(`mutants killed ${killed} of ${MUT.length + WIRE.length}`);
}
console.log(bad ? `FAIL resortguests ${bad}` : 'PASS resortguests');
process.exit(bad ? 1 : 0);
