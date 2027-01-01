// Offline check of cloudedlotevents (#1096, docs/2014) and cloudedmodbought (#1097, docs/2015): the events run for real against
// stubs; the kBoughtObject replay needs game types, so its wiring and guards are source checks. Windows (.NET Framework csc).
//   node tools/selftest/cloudedmodevents/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..'), SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest', 'cloudedmodevents');
mkdirSync(out, { recursive: true });
const src = (f: string) => readFileSync(join(SRC, f), 'utf8').replace(/\r\n/g, '\n');
const need = (s: string, a: string, b: string) => { if (s.split(a).length !== 2) throw new Error(`mutant anchor not found once: ${a}`); return s.replace(a, () => b); };
let killed = 0;
const kill = (name: string, dead: boolean) => { if (!dead) { console.log('FAIL mutant survived: ' + name); process.exitCode = 1; } else killed++; };

const runs = (code: string, tag: string) => {
  const cs = join(out, tag + '.cs'), exe = join(out, tag + '.exe');
  writeFileSync(cs, code);
  execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'ModEventsTest.cs'), cs], { stdio: 'inherit' });
  try { execFileSync(exe, [], { encoding: 'utf8' }); return ''; } catch (e) { return String((e as { stdout?: string }).stdout ?? e) || 'failed'; }
};
const le = src('CloudedLotEvents.cs');
const r = runs(le, 'real');
if (r) { console.log(r); process.exit(1); }
kill('throw passed on', !!runs(need(le, 'throws++;', 'throws++; throw;'), 'm1'));
kill('raised twice', !!runs(need(le, 'sLeQueue.ToArray();\n            sLeQueue.Clear();', 'sLeQueue.ToArray();'), 'm2'));
kill('in and out swapped', !!runs(need(le, 'pagedIn ? LotPagedIn : LotPagedOut', 'pagedIn ? LotPagedOut : LotPagedIn'), 'm3'));
kill('off still queues', !!runs(need(le, 'if (!LeOn()) return;', ''), 'm4'));

// both queues after CbFinish and MpQueue at all three finish sites; the dropped ids are read before CbFinish forgets them
const cb = src('CloudedBorn.cs'), rc = src('CloudedRecloud.cs'), mb = src('CloudedModBought.cs');
const wired = (b: string, c: string) =>
  /CmbNote\(k\.Id\);[^\n]*\n(?:\s*int csf = CsBegin\(\);\n)?\s*(?:sCbFinishing = k\.Id; )?try \{ judged = CbFinish\(k, lot\); \}/.test(b)
  && (b.match(/MpQueue\(k\.Id, lot\);[^\n]*\n\s*CmbQueue\(k\.Id, lot\);[^\n]*\n\s*if \(lot != null\) LeQueue\(k\.Id, true\);/g) ?? []).length === 2
  && /LeReset\(\);[^\n]*\n\s*CmbReset\(\);/.test(b) && b.includes(' LeStep();') && b.includes(' CmbStep();')
  && /CmbNote\(k\.Id\); (?:sCbFinishing = k\.Id; )?try \{ CbFinish\(k, lot\); \}.*MpQueue\(k\.Id, lot\); CmbQueue\(k\.Id, lot\); if \(lot != null\) LeQueue\(k\.Id, true\);/.test(c)
  && /return "recloud: FAIL drop " \+ line;\n\s*\}\n\s*LeQueue\(id, false\);/.test(c);
if (!wired(cb, rc)) { console.log('FAIL page-in / page-out sites not wired'); process.exit(1); }
kill('no note before the finish', !wired(need(cb, 'CmbNote(k.Id);', ''), rc));
kill('no step', !wired(need(cb, ' CmbStep();', ''), rc));
kill('save path without the queue', !wired(cb, need(rc, 'CmbQueue(k.Id, lot);', '')));
kill('no page-out event', !wired(cb, need(rc, 'LeQueue(id, false);', '')));

const guards = (m: string) => m.includes('e != sCmbTest && !CloudedModPlacedCore.IsModSubscriber(CmbAsm(e), ours)) continue;')   // EA's listeners never hear it
  && m.includes('if (actor == null) return;') && m.includes('dropped != null && !dropped.ContainsKey(g.ObjectId.Value)') && m.includes('q.Muted.Add(e);') && !m.includes('EventTracker.SendEvent(');
if (!guards(mb)) { console.log('FAIL cloudedmodbought guards'); process.exit(1); }
kill('EA listeners called', !guards(need(mb, '!CloudedModPlacedCore.IsModSubscriber(CmbAsm(e), ours)', 'false')));
kill('kept objects shown again', !guards(need(mb, 'dropped != null && !dropped.ContainsKey(g.ObjectId.Value)', 'false')));

const ins = src('Instantiator.cs'), xml = readFileSync(join(ROOT, 'tools', 'setup', 'build-fixes.ts'), 'utf8');
for (const k of ['kCloudedLotEvents', 'kCloudedModBought'])
  if (!ins.includes(`public static bool ${k} = true;`) || !xml.includes(`<${k} value="True" />`)) { console.log(`FAIL ${k} must be on by default and in the tuning XML`); process.exit(1); }
if (!process.exitCode) console.log(`cloudedmodevents: ok, ${killed} mutants killed`);
