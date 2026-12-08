// Offline self-check of the re-cloud alarm carry (mods/ts3fixes/src/CloudedAlarmCarry*.cs, docs/clouded-mutations-objtime.md §4).
// Windows (.NET Framework csc).
//   node tools/selftest/cloudedalarmcarry/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const exe = join(out, 'cloudedalarmcarry-test.exe');
execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`,
  join(import.meta.dirname, 'AlarmCarryTest.cs'), join(SRC, 'CloudedAlarmCarryCore.cs')], { stdio: 'inherit' });
let bad = 0;
try { process.stdout.write(execFileSync(exe, [], { encoding: 'utf8' })); } catch (e: any) { process.stdout.write(String(e.stdout ?? '')); bad++; }

const fail = (m: string) => { console.log('FAIL ' + m); bad++; };
const src = (f: string) => readFileSync(join(SRC, f), 'utf8');
const between = (s: string, a: string, b: string) => { const i = s.indexOf(a); return i < 0 ? '' : s.slice(i, s.indexOf(b, i + a.length)); };
// switch: default off, in the tuning XML, needs cloudedborn
if (!src('Instantiator.cs').includes('[Tunable] public static bool kCloudedAlarmCarry = false;')) fail('kCloudedAlarmCarry must exist, default off');
if (!readFileSync(join(ROOT, 'tools', 'setup', 'build-fixes.ts'), 'utf8').includes('<kCloudedAlarmCarry value="False" />')) fail('kCloudedAlarmCarry missing from TUNING_XML');
const ac = src('CloudedAlarmCarry.cs');
if (!ac.includes('Instantiator.kCloudedAlarmCarry && ShortcutOn("cloudedborn")')) fail('carry must need cloudedborn');
// household / unknown scope: both entries check the scope
if ((ac.match(/AcScopeOk\(lot\)/g) ?? []).length < 2) fail('capture and apply must both check the household / unknown scope');
if (!ac.includes('Household.ActiveHousehold != null')) fail('unknown scope (no active household) must refuse');
// order: capture before the drop, apply before the catch-up
const rc = src('CloudedRecloud.cs');
const cap = rc.indexOf('AcCapture(lot, id, vector);'), drop = rc.indexOf('RcSlice sl = new RcSlice();');
if (!(cap > 0 && cap < drop)) fail('RcOut: AcCapture must run before the drop');
const fin = between(rc, 'static void RcFinish(CbCheck k, Lot lot)', 'RcHullRebind();');
const ap = fin.indexOf('AcApply(lot, k.Id, r.OutT);'), cx = fin.indexOf('CxRecloud(lot, k.Id, r.OutT)');
if (!(ap > 0 && ap < cx)) fail('RcFinish: AcApply must run before CxRecloud');
if (!rc.includes('AcWorldReset();')) fail('world load / quit must drop captured alarms');
// no double fire: the startup check runs before any restore
if (!ac.includes('AcArmed(mgr, owner, r.Method)')) fail('apply must skip callbacks the startup already armed');
console.log(bad === 0 ? 'cloudedalarmcarry run: PASS' : `cloudedalarmcarry run: ${bad} FAIL`);
process.exit(bad === 0 ? 0 : 1);
