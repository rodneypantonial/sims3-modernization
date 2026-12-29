// Offline self-check of the sites whose household exemption was dropped (docs/289, mods/ts3fixes/src/HhAuditCore.cs):
// woohootywait, serviceshowalarm, exitcbsweep. Household-scope Sims take the fixed path; the guards that stay still hold.
// Windows (.NET Framework csc).
//   node tools/selftest/hhaudit/run.ts
// mutant: ["quitsimreset takes travel states","state >= 5 && state <= 7","state >= 5 && state <= 11"]
// mutant: ["quitsimreset drops LeaveInWorld","state >= 5 && state <= 7","state >= 6 && state <= 7"]
// mutant: ["quitsimreset skips during a save",": !on() ? \"off\" : saving();",": !on() ? \"off\" : null;"]
// mutant: ["quitsimreset ignores the save flag","if (saveFlag) return","if (false) return"]
// mutant: ["quitsimreset ignores pending tasks","if (tasks > 0)","if (false)"]
// mutant: ["quitsimreset ignores the Passport forced name","!string.IsNullOrEmpty(forced) ||",""]
// mutant: ["quitsimreset ignores the live forced name","|| !string.IsNullOrEmpty(liveForced)",""]
// mutant: ["quitsimreset ignores a Passport upload","if (upload) return","if (false) return"]
// mutant: ["quitsimreset save places nothing","try { place(sims[i], home[i]); placed++; }","try { placed++; }"]
// mutant: ["quitsimreset places a Sim twice","            QsrForget();\n            int placed","            int placed"]
// mutant: ["quitsimreset keeps the old world's Sims","sQsrLeft.Clear(); sQsrHome.Clear();",""]
// mutant: ["quitsimreset loses sendHome","place(sims[i], home[i])","place(sims[i], false)"]
// mutant: ["quitsimreset logs live play","return state >= 5 && state <= 13;","return state >= 4 && state <= 13;"]
// mutant: ["quitsimreset skips on a throw","\"error:\" + e.GetType().Name; return false;","\"error:\" + e.GetType().Name; return true;"]
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
// QsrSaving needs the game DLLs, so its reads are checked in the source: dropping one fails here.
const qsr = /static string QsrSaving\(\)[\s\S]*?static object QsrField/.exec(readFileSync(join(ROOT, 'mods', 'ts3fixes', 'src', 'HiddenRoomSpawn.cs'), 'utf8'))?.[0] ?? '';
for (const read of ['SaveGameInProgress,', 'UIManager.TaskCount,', 'Passport.mForcedSaveFilename,', 'live.mForcedSaveFilename,', 'GetField("mUploadSim", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null) != null)'])
  if (!qsr.includes(read)) throw new Error(`hhaudit: FAIL QsrSaving no longer reads ${read}`);
const exe = join(out, 'hhaudit-test.exe');
execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`,
  join(import.meta.dirname, 'HhAuditTest.cs'), join(ROOT, 'mods', 'ts3fixes', 'src', 'HhAuditCore.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit' });
