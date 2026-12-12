// Offline self-check of the game-independent rules of the festival crowd
// (mods/ts3fixes/src/EventCrowdCore.cs, docs/handoff/event-crowds-1212.md section 5). Windows (.NET Framework csc), or TS3_CSC on Linux.
//   node tools/selftest/eventcrowd/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const exe = join(out, 'eventcrowd-test.exe');
const src = (name: string) => join(ROOT, 'mods', 'ts3fixes', 'src', name);
execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`,
  join(import.meta.dirname, 'EventCrowdTest.cs'), src('EventCrowdCore.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit' });

// game side, pinned by text (far-review-1212 M3): no candidate whose home would page in, asked in the one predicate all sources use
import { readFileSync } from 'node:fs';
import assert from 'node:assert/strict';
const ec = readFileSync(src('EventCrowd.cs'), 'utf8').replace(/\s+/g, ' ');
assert.ok(ec.includes('if (!EventCrowdCore.HomePagesIn(home != null, home != null && CbOut(home), home != null && CbIsProxy(home.LotId, CloudedReaderProxyCore.kPxVehicle))) return true; sEc.K[EventCrowdCore.EProxyHome]++; return false;'),
  'EcMay leaves out a Sim whose home is out as a vehicle proxy and counts it');
assert.equal(ec.split('EcMay(').length - 1, 4, 'EcMay: its definition and the three description sources of EcCands');
console.log('eventcrowd: source pins ok');
