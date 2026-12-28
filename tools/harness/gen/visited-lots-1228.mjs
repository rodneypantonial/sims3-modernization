// Writes the visited-lots repros (appended to tools/harness/repros.json, or replaced there) and queues A and B (docs/12387).
// Run from the worktree root: node tools/harness/gen/visited-lots-1228.mjs
import { readFileSync, writeFileSync } from 'node:fs';
const RP = 'tools/harness/repros.json', text = readFileSync(RP, 'utf8'), all = JSON.parse(text);
const call = (path, args = []) => ({ cmd: 'reflect_call', args: { path: `Ts3Fixes.Fixes.${path}`, args } });
const op = o => call('CloudedBornCheck', [o]);
const cases = {
  '^true$': [['true'], ['false']], '^[0-9]{10,20}$': [['7787005354166349920'], ['0', '']],
  '^visitorclear mark: sim=.+ id=[0-9]+ beds=[1-9][0-9]* relationships=[1-9][0-9]* moodlets=[1-9]': [['visitorclear mark: sim=A B id=12 beds=1 relationships=4 moodlets=2 (memory only)'], ['visitorclear mark: REFUSED the put Sim is household scope now', 'visitorclear mark: sim=A B id=12 beds=0 relationships=4 moodlets=2 (memory only)']],
  '^recloud-auto: now asked$': [['recloud-auto: now asked'], ['recloud-auto: off']],
  '^visitorclear check: OK marks=1 loads-since-mark=0 ': [['visitorclear check: OK marks=1 loads-since-mark=0 identities=1 beds=1 relationships=4 moodlets=2 bad=0'], ['visitorclear check: FAIL marks=1 loads-since-mark=0 identities=1 beds=1 relationships=4 moodlets=2 bad=1']],
  '^log_match: (?!none)': [['log_match: ts3fixes: visitor-clear: lot-out lot=0x0908001F397A8970 sims=1'], ['log_match: none']],
  '^ts3fixes: recloud': [['ts3fixes: recloud-auto: start lot=0x0908001F397A8970 d-m=812'], ['ts3fixes: cloudedborn: pagein ok']],
  '^visitor-census: OK lots=[1-9][0-9]* clouded=[1-9][0-9]* born=[0-9]+ kept=[0-9]+ no-reason=0$': [['visitor-census: OK lots=90 clouded=60 born=55 kept=30 no-reason=0'], ['visitor-census: FAIL lots=90 clouded=60 born=55 kept=30 no-reason=2']],
  '^recloud-auto: on=1 scans=[1-9][0-9]* .* outs=[1-9].* hh-out=0 ': [['recloud-auto: on=1 scans=90 starts=9 outs=7 refused=2 hh-out=0 last x'], ['recloud-auto: on=1 scans=90 starts=0 outs=0 refused=2 hh-out=0 last x']],
};
const H = '0x0908001F397A8970', H2 = '0x0908001F397A8971';
const put = k => `^visitorclear put: ${k} sim=.+ lot=0x[0-9A-F]{16}$`;
// one Sim and one lot tie the put, the leave and the page-out together
const left = (k, via) => `visitorclear put: ${k} sim=([^\\n]+) lot=(0x[0-9A-F]{16})[^]*visitor-clear: leave lot=\\2 sim=\\1 via=${via}[^]*visitor-clear: lot-out lot=\\2 [^\\n]*`;
for (const [k, via] of [['townie', '[a-z-]+'], ['child', 'fade']]) {
  const log = (v, l) => `ts3fixes: visitorclear put: ${k} sim=A B lot=${H}\nts3fixes: visitor-clear: leave lot=${H} sim=A B via=${v}\nts3fixes: visitor-clear: lot-out lot=${l} sims=1`;
  cases[put(k)] = [[`visitorclear put: ${k} sim=A B lot=${H}`], [`visitorclear put: REFUSED no NPC of kind ${k} skipped none`]];
  cases[left(k, via)] = [[log('fade', H)], [log('fade', H2), ...(via === 'fade' ? [log('far', H)] : [])]];
}
const strings = (o, k = '') => typeof o === 'string' ? (['mustMatch', 'matches', 'match'].includes(k) ? [o] : []) : o && typeof o === 'object' ? Object.entries(o).flatMap(([n, v]) => strings(v, n)) : [];
const repro = (id, note, expect, steps) => ({ id, memory: true, save: 'menu', bug: 'docs/12387: far lots stayed loaded only because of visitors on them', fix: 'ts3fixes switch cloudedvisitorclear', note: `NOT RUN. ${note}`, expect,
  steps, regexCases: Object.fromEntries([...new Set(strings(steps))].map(r => { if (!cases[r]) throw new Error(`no regex cases: ${r}`); return [r, { match: cases[r][0], noMatch: cases[r][1] }]; })) });
const lotIs = (v, want, maxS, extra, note) => ({ ...call('RcIsOut', [v]), until: { ...call('RcIsOut', [v]), all: [{ path: '', equals: want }], everyS: 10, maxS, ...extra }, note });
const clock = { progress: { cmd: 'time', path: 'minutes_total', maxS: 120 } };
cases['"cloudedvisitorclear":true'] = [['{"unlisted":{"cloudedvisitorclear":true}}'], ['{"unlisted":{"cloudedvisitorclear":false}}']];
const vcOn = { ...call('VcOn'), mustMatch: '^true$', note: 'switch read back: visitor clear' };
const start = all.find(r => r.id === 'recloud-auto-homes-sv').steps.slice(0, 4);
const live = [{ cmd: 'set_speed', args: { speed: 'normal' }, waitS: 10 },
  { ...call('RtOn'), mustMatch: '^true$', note: 'switch read back: re-cloud trigger' }, { ...call('RtHomesOn'), mustMatch: '^true$', note: 'switch read back: NPC homes' },
  // ships OFF: turned on here (read every round, no load-time read), then read back from the game with the four switches it needs
  { cmd: 'patches', args: { cloudedvisitorclear: true }, mustMatch: '"cloudedvisitorclear":true', note: 'switch on' }, vcOn];
const smoke = (k, via) => [...start, ...live,
  { ...op(`visitorclear put ${k}`), mustMatch: put(k), hollow: 'no NPC with a loaded home, a bed and a relationship', note: 'first game of the world: every lot is loaded, so no home needs a page-in before this step' },
  { ...op('visitorclear mark'), mustMatch: '^visitorclear mark: sim=.+ id=[0-9]+ beds=[1-9][0-9]* relationships=[1-9][0-9]* moodlets=[1-9]' },
  { ...call('sVcPut[0].Key.ToString'), mustMatch: '^[0-9]{10,20}$', keep: { lot: '' }, note: 'the visited lot, as text (a JSON number loses digits)' },
  { ...call('sVcMarks[0].Key.ToString'), mustMatch: '^[0-9]{10,20}$', keep: { sim: '' } },
  { ...call('sVcMarks[0].Value.Home.ToString'), mustMatch: '^[0-9]{10,20}$', keep: { home: '' }, note: 'the home lot of the Sim' },
  { cmd: 'autonomy', args: { sim: '{{sim}}', enabled: false }, waitS: 1, note: 'the visitor must not walk off before the trigger takes the lot' },
  { ...op('recloud-auto:now'), mustMatch: '^recloud-auto: now asked$', note: 'one scan now, later scans run on their own' },
  lotIs('{{lot}}', true, 1500, { progress: { cmd: 'native_log', args: { match: '^ts3fixes: recloud' }, maxS: 600 }, hollow: 'the visited lot never went out (its last answer is in the recloud-auto lines)' }, 'the visited lot clouds'),
  { cmd: 'log_match', args: { match: left(k, via) }, mustMatch: '^log_match: (?!none)', note: `this Sim left this lot (via=${via}) and then this lot went out; without it the job fails` },
  { cmd: 'camera', args: { lot: 'lot:{{lot}}' }, waitS: 5, note: 'the player looks at the clouded lot' },
  lotIs('{{lot}}', false, 300, clock, 'the visited lot is back'),
  { cmd: 'camera', args: { lot: 'lot:{{home}}' }, waitS: 5, note: 'the home must be loaded: a faded Sim returns there and its bed is read there' },
  lotIs('{{home}}', false, 300, clock, 'the home is loaded'),
  { ...op('visitorclear check'), until: { ...op('visitorclear check'), all: [{ path: '', matches: '^visitorclear check: OK marks=1 loads-since-mark=0 ' }], everyS: 15, maxS: 600, ...clock }, note: 'same Sim, new body, bed, relationships and moodlets equal' }];
const census = [...all.find(r => r.id === 'visitor-count-bp').steps.filter(s => !['patches', 'set_speed', 'log_match'].includes(s.cmd)), ...live,
  { cmd: 'set_speed', args: { speed: 'normal' }, waitS: 1920, note: '32 min idle: the trigger runs on unpaused frames only' },
  { ...op('recloud-auto:sum'), max: 1500, note: 'answers of the trigger, information only' },
  { ...op('visitorclear census'), max: 1500, mustMatch: '^visitor-census: OK lots=[1-9][0-9]* clouded=[1-9][0-9]* born=[0-9]+ kept=[0-9]+ no-reason=0$', note: 'the totals; the table is one visitor-census: line per lot in ts3native.log' },
  { ...op('recloud-auto:status'), max: 1500, mustMatch: '^recloud-auto: on=1 scans=[1-9][0-9]* .* outs=[1-9].* hh-out=0 ', note: 'the trigger scanned, took a lot out in play (born lots do not count) and holds no household lot out' }];
// queue B. HH: Sunset Valley suburban park, 501 m from the Alto home (gen/recloud-auto-visits-1212.mjs)
const HH = 0x090800218A79BDF0n, HHX = '0x090800218A79BDF0', KEPT = `^ts3fixes: visitor-census: lot=${HHX} name="[^"\\n]*" state=kept reason=household\\s*$`;
const kept = (l, s) => `ts3fixes: visitor-census: lot=${l} name="Park" state=${s}`;
cases['"queued":true'] = [['{"queued":true,"lot":"Park"}'], ['{"queued":false,"test":"Def_TestFailed"}']];
cases['^false$'] = [['false'], ['true']];
cases['^0$'] = [['0'], ['1', '10']];
cases[KEPT] = [[kept(HHX, 'kept reason=household')], [kept(HHX, 'kept reason=near'), kept(HHX, 'clouded'), kept(H, 'kept reason=household')]];
const untilOut = smoke('townie', '[a-z-]+').slice(start.length + live.length, -5);   // put ... the lot is out, by this Sim's leave
if (untilOut.at(-1).cmd !== 'log_match') throw new Error('smoke changed: untilOut must end at the leave and lot-out line');
// JSON numbers lose the last digits of a lot id; both sides are parsed to the same double, so equals still holds
const onH = (maxS, extra) => ({ cmd: 'reflect_get', args: { path: '@sim.LotCurrent.LotId' }, all: [{ path: '', equals: Number(HH) }], everyS: 2, maxS, ...extra });
const isOnH = note => ({ cmd: 'reflect_get', args: { path: '@sim.LotCurrent.LotId' }, until: onH(6), note });
const household = [...start, ...live,
  { cmd: 'autonomy', args: { sim: 'household', enabled: false }, waitS: 1, note: 'the visitor stays where it is sent' },
  { cmd: 'sim_visit_lot', args: { sim: 'active', lot: `lot:${HH}`, autonomous: false }, mustMatch: '"queued":true', waitS: 5,
    until: onH(420, { everyS: 5, progress: { cmd: 'sim_where', args: { sim: 'active' }, maxS: 180 } }), note: "the selected Sim travels to the park by the game's own visit, no teleport" },
  { cmd: 'camera', args: { lot: 'home' }, waitS: 5, note: 'the camera must not be what holds the park' },
  ...untilOut,
  { cmd: 'set_speed', args: { speed: 'normal' }, waitS: 30, note: 'a few more scans, so the reason of the park is fresh' },
  isOnH('the household Sim is on the park when the census starts'),
  { ...call('RcIsOut', [String(HH)]), mustMatch: '^false$', note: 'the park is loaded' },
  { ...op('visitorclear census'), max: 1500, waitS: 3, mustMatch: '^visitor-census: OK lots=[1-9][0-9]* clouded=[1-9][0-9]* born=[0-9]+ kept=[0-9]+ no-reason=0$' },
  { cmd: 'log_match', args: { match: KEPT }, mustMatch: '^log_match: (?!none)', note: 'the park is kept, and the reason is the household' },
  isOnH('the household Sim is still on the park after the census'),
  { ...call('RcIsOut', ['{{lot}}']), mustMatch: '^true$', note: 'at the same time the lot of the townie is out' },
  { ...call('RtHhOut'), mustMatch: '^0$', note: 'no household lot is out' }];
const SAVE = 'Repro-VLots', MARKS = '^visitorclear check: (OK|FAIL) marks=1 loads-since-mark=1 ', AFTER = '^visitorclear check: OK marks=1 loads-since-mark=1 ';
const chk = (r, n) => `visitorclear check: ${r} marks=1 loads-since-mark=${n} identities=1 beds=1 relationships=4 moodlets=2 bad=0`, LOST = 'visitorclear check: FAIL no marks (memory only: none made, or lost with the process)';
cases[MARKS] = [[chk('OK', 1), chk('FAIL', 1)], [LOST, chk('OK', 0)]];
cases[AFTER] = [[chk('OK', 1)], [LOST, chk('OK', 0), chk('FAIL', 1)]];
cases['cloudedsaveload: npc-digest marked homes [1-9][0-9]*$'] = [['cloudedsaveload: npc-digest marked homes 12'], ['cloudedsaveload: npc-digest marked homes 0']];
cases['cloudedsaveload: npc-digest homes ([1-9][0-9]*) equal \\1 differs 0$'] = [['cloudedsaveload: npc-digest homes 12 equal 12 differs 0'], ['cloudedsaveload: npc-digest homes 12 equal 11 differs 1']];
const old = all.find(r => r.id === 'recloud-auto-homes-sv').steps, menu = old.find(s => s.cmd === 'main_menu'), load = old.find(s => s.cmd === 'load_save');
const saved = { cmd: 'save_result' }, pause = { cmd: 'set_speed', args: { speed: 'pause' }, waitS: 2 };
const reload = [{ cmd: 'delete_scratch', args: { saves: [SAVE] }, note: 'an old file must not be what loads' }, ...start, ...live, ...untilOut, pause,
  { ...call('RcIsOut', ['{{lot}}']), mustMatch: '^true$', note: 'the lot is out before the save' },
  { ...op('npc-digest-mark'), mustMatch: 'cloudedsaveload: npc-digest marked homes [1-9][0-9]*$', note: 'household data of every NPC home, paused' },
  { cmd: 'save_game', args: { name: SAVE }, waitS: 5, until: { ...saved, all: [{ path: 'state', equals: 'ok' }], everyS: 3, maxS: 600 }, note: 'a refused save also fails the job by its log line' },
  { ...start[1], note: 'the first 1800 s can be over by now' }, menu, { ...load, args: { file: `${SAVE}.sims3` } }, pause, vcOn,
  { ...op('visitorclear check'), mustMatch: MARKS, note: 'only: the mark outlived one reload. "FAIL no marks" fails here; the items are judged below' },
  { ...op('npc-digest-check'), mustMatch: 'cloudedsaveload: npc-digest homes ([1-9][0-9]*) equal \\1 differs 0$', note: 'paused since the mark' },
  { cmd: 'set_speed', args: { speed: 'normal' }, waitS: 5 },
  { cmd: 'camera', args: { lot: 'lot:{{home}}' }, waitS: 5, note: 'the bed is read in the loaded home; until then the check says that the home is out' },
  { ...op('visitorclear check'), until: { ...op('visitorclear check'), all: [{ path: '', matches: AFTER }], everyS: 15, maxS: 600, ...clock }, note: 'same Sim, one body, bed, relationships and moodlets equal after the reload' }];
const made = [
  repro('visited-lots-townie-sv', 'Sunset Valley, first game.', 'the visited lot clouds, both lots return, check OK', smoke('townie', '[a-z-]+')),
  repro('visited-lots-child-sv', 'Sunset Valley, first game. A child must leave by the fade [inferred: the far take refuses the age].', 'via=fade, the visited lot clouds, both lots return, check OK', smoke('child', 'fade')),
  repro('visited-lots-census-bp', 'Bridgeport, second game (born clouded), 32 min idle.', 'every kept lot has a reason; the numbers are the result, no limit on them', census),
  repro('visited-lots-household-sv', 'Sunset Valley, first game. The selected Sim visits the suburban park, a townie is put on another far lot.', 'the lot of the townie clouds, the park stays loaded with reason=household', household),
  repro('visited-lots-reload-sv', 'Sunset Valley, first game. A townie with a home; the lost-Sim list is not read.', 'the visited lot is out, the save is written, after the reload check OK with loads-since-mark=1', reload)];
const NL = text.includes('\r\n') ? '\r\n' : '\n';
let out = text.replace(/\r\n/g, '\n').trimEnd();
const at = out.indexOf('\n' + ' '.repeat(1) + JSON.stringify(made[0], null, 1).split('\n').slice(0, 2).join('\n '));
if (at > 0) out = out.slice(0, at).replace(/,\s*$/, '') + '\n]';   // shortcut: a rerun drops entries added after these three, reorder first if any
out = out.replace(/\s*\]$/, '') + ',\n' + made.map(r => JSON.stringify(r, null, 1).replace(/^/gm, ' ')).join(',\n') + '\n]\n';
JSON.parse(out); writeFileSync(RP, out.replace(/\n/g, NL));

const q = JSON.parse(readFileSync('tools/harness/queues/clouded-lot-visitors-1227.json', 'utf8')), B = 'clouded-visited-lots-1228b';
const LEAVE = '^ts3fixes: visitor-clear: leave lot=0x[0-9A-F]{16} ', OUT = '^ts3fixes: visitor-clear: lot-out lot=0x[0-9A-F]{16} ', SW = '^ts3fixes: visitor-clear: switch=True';
q.note = 'docs/12387 queue A, NOT RUN: a visited far lot clouds and its visitor returns whole (2 jobs), then the Bridgeport census. THE ANSWER to "do most lots cloud now" is the visitor-census: OK line of the census job plus its visitor-census: lot= lines (reason per kept lot); numbers only, no limit. A job without a visitor leave and a lot-out line fails.';
q.gateBranch = 'feature/clouded-visited-lots-1228';
for (const k of Object.keys(q.regexCases)) if (k.includes('visitor-count')) delete q.regexCases[k];
Object.assign(q.regexCases, {
  [SW]: { match: ['ts3fixes: visitor-clear: switch=True'], noMatch: ['ts3fixes: visitor-clear: switch=False'] },
  [LEAVE]: { match: [`ts3fixes: visitor-clear: leave lot=${H} sim=A B via=fade`], noMatch: [`ts3fixes: visitor-clear: pick-refused x lot=${H}`] },
  [OUT]: { match: [`ts3fixes: visitor-clear: lot-out lot=${H} sims=1`], noMatch: [`ts3fixes: visitor-clear: leave lot=${H} sim=A B via=fade`] } });
const base = q.jobs[1], job = (id, run, timeoutMin, note) => ({ ...base, id, note, timeoutMin, run: { repro: run },
  asi: `game-copy/ts3native.asi.${B}`, iniBase: `game-copy/ts3native.ini.${B}`, fixesPackage: `game-copy/ts3fixes.package.${B}`,
  logRequire: { [SW]: 1, [LEAVE]: 1, [OUT]: 1, '^ts3native 0[.]36[.]376-followfold1224b ': 1 }, logForbid: Object.fromEntries(Object.entries(base.logForbid).filter(([k]) => !k.includes('visitor-count'))) });
q.jobs = [job('cvl-townie-1228', 'visited-lots-townie-sv', 60, 'CORRECTNESS: townie put on a far lot, the lot clouds, both lots return, check OK'),
  job('cvl-child-1228', 'visited-lots-child-sv', 60, 'CORRECTNESS: the same with a child, which must leave by the fade (via=fade)'),
  job('cvl-census-bp-1228', 'visited-lots-census-bp', 100, 'MEASUREMENT: every lot of Bridgeport, clouded or kept with its reason, after 32 min idle')];
writeFileSync('tools/harness/queues/clouded-visited-lots-1228a.json', JSON.stringify(q, null, 1) + '\n');

const b = structuredClone(q), KEPTQ = KEPT.replace('\\n', '');
b.note = 'docs/12387 queue B, NOT RUN, after queue A: a lot with a household Sim on it stays loaded while a visited lot of the same world clouds; then a visited lot is out over a save and reload. A job without a visitor leave and a lot-out line fails.';
b.regexCases[KEPTQ] = { match: cases[KEPT][0], noMatch: cases[KEPT][1] };
const hh = job('cvl-household-1228', 'visited-lots-household-sv', 60, 'CORRECTNESS: a townie lot clouds, the lot the selected Sim visits stays loaded, reason=household');
const REFUSED = '[Ss]ave (refused|REFUSED)', sv = job('cvl-reload-1228', 'visited-lots-reload-sv', 75, 'CORRECTNESS: the lot is out before the save, the save is written, the townie is whole after the reload');
b.regexCases[REFUSED] = { match: ['clouded: save REFUSED, its born manifest cannot be written', 'ts3fixes: x: save refused, the old file stays'], noMatch: ['ts3fixes: cloudedsaveload: saved'] };
b.jobs = [{ ...hh, logRequire: { ...hh.logRequire, [KEPTQ]: 1 } }, { ...sv, logForbid: { ...sv.logForbid, [REFUSED]: 0 } }];
writeFileSync('tools/harness/queues/clouded-visited-lots-1228b.json', JSON.stringify(b, null, 1) + '\n');
