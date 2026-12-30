// Save-safety test matrix: proves the save-path fixes write the same save as the game, in one load, before a release.
//   node tools/harness/save-matrix.ts [--cases control,identical,...] [--travel] [--to france|university|future] [--direct] [--case-timeout 900]
//   --direct: university / future skip the queued trip interaction (agent `direct: true`; future: out and back); default the real queued trip
//   --stay: travel case only goes out and stays (no save away, no trip back) and leaves the save fixes as they are; for
//     profile-world.ts --travel, which runs a repro in the destination world after this exits (docs/117 §2.11)
//     A vacation trip is then 5 days, not 2: a 2-day trip ended during the 10 min ep-wa-tomb repro at x3 (2026-11-15 fr/cn/eg:
//     EA's trip-end timer sent the household home to Bridgeport mid-repro and the destination world's Sims, spawn_sims ones too, unloaded)
//   --trips N: travel case repeats the round trip (out, save away, back, save home) N times (default 1)
//   --clear-recovery: vacation trip 1 also sends clear_recovery (for callers that run one trip per call after an earlier vacation)
//   --mem-marks: travel case brackets the trips with [MemDiag] samples (agent mem_mark / mem_gc, docs/191; repro
//     leak-travel-roundtrip-x3): base + mem_gc before trip 1, then per trip marks away / home and a mem_gc at home; same tags
//     every trip, so node tools/mem-report.ts report shows per-trip deltas (gc-after = per trip after GC)
//   node tools/harness/save-matrix.ts --list            cases and what each checks
//   node tools/harness/save-matrix.ts --reload-check    second half of case `reload`, after loading its ON save (printed commands)
//   node tools/harness/save-matrix.ts --reload-check --off   same for its OFF save in a second load; the later check compares both
//   --script-on savestackmap[,name]   turns ts3fixes switches on before the first case and reads them back there and at the end: a
//     default-off save fix gets its matrix before it ships on. Exit 1 when one does not answer true.
//   node tools/harness/save-matrix.ts --self-check      log parsing and diff filtering, no game
//   --refuse-first (with --recloud-first --cases reload, no --lot; docs/370 §106.2): spawner spawn and AshPile on a lot, its re-cloud
//     held past the old clear point and refused by a save; the seeded objects stay; then that lot goes out in the reload case
//   --lot 0x<16 hex>: with --recloud-first, cloud that lot only; fails if it cannot be clouded
//   --recloud-first: before the first case, one re-cloud through recloud-free.ts (NPC visits and tied queues that refuse it are
//     cleared first, non-household Sims only; household and unknown scope never touched) until a lot is out (objects>=1), so the
//     cases save with a lot out (save-matrix-recloud-slot 2026-12-19: no lot out, every save-report carried=0). None out = "FAIL:
//     hollow repro: ..." and exit 1 before any case, never a PASS.
//   --new-game <file.world>: the job starts at the main menu (queue save "menu") and makes a new game on that world first; only the
//     NEW_GAME_DIALOGS titles are clicked there, any other dialog with a button fails the job and is named.
//     --strict-dialogs (set by queue.ts on both reload loads of such a job, also cycle.ts --save): the same title check, no new game.
//   --fixes shipped: release mode (queue job key "saveMatrix": {"fixes": "shipped"}). The save fixes stay as the shipped ini and
//     ts3fixes defaults set them (never switched); "fixes" in every case = the shipped routing features [RouteAsync]
//     (/native?routeasync) and [Discourage] (counters +0x1074): "all on" = both on, "all off" = both off. [RouteGate] has no
//     runtime switch: on in both sides (its gates only wait while an async job runs, so with routeasync 0 the off side
//     never waits on them [inferred, ini notes]); reported as info. Every other check is unchanged. The queue runs the
//     reload case's two loads itself in this mode.
// Needs the probe server and a world in live mode (cycle.ts --save <save>). Never loads, launches or closes the game.
// Fixes under test, switched at runtime: ts3fixes `fastreftable` and `cachedreflection` (agent patches), ts3native footprint index
// (export ts3native_footprintMode), save compress (ts3native_counters +0x150, Verify +0x154) and save flush (+0x180).
// Every save is a new Matrix-<world>-<label>-<n> (Baseline-* refused); overwrites only hit the current Matrix-* save.
// Output: probe-out/save-matrix/<date>.jsonl (one row per case) and docs/data/results/<date>-save-matrix.md (one table per run).
// Windows-only by nature (game paths); times UTC.
import { menuReload } from './repro-loop.ts';
import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { appendFileSync, cpSync, existsSync, mkdirSync, readdirSync, readFileSync, rmSync, statSync, writeFileSync, openSync, readSync, closeSync } from 'node:fs';
import { homedir } from 'node:os';
import { join, resolve } from 'node:path';
import { tmpdir } from 'node:os';
import { parseArgs } from 'node:util';
import { readIndex, refpack } from '../extract-assemblies.ts';
import { GUARD_MS, stallGuard } from './game-alive.ts';
import { matchKnown } from './known-script-errors.ts';
import { BIN } from './game-exe.ts';
import { vanilla } from './vanilla.ts';
import { recloudFree, type FreeIO, TRANSIENT } from './recloud-free.ts';
import { answerListed, NEW_GAME_DIALOGS, strictArgs } from './listed-dialogs.ts';
export { answerListed, NEW_GAME_DIALOGS };

const { values } = parseArgs({ options: {
  cases: { type: 'string' }, list: { type: 'boolean' }, 'self-check': { type: 'boolean' }, travel: { type: 'boolean' },
  to: { type: 'string', default: 'france' }, direct: { type: 'boolean' }, stay: { type: 'boolean' }, 'reload-check': { type: 'boolean' }, off: { type: 'boolean' }, 'case-timeout': { type: 'string', default: '900' },
  trips: { type: 'string', default: '1' }, 'mem-marks': { type: 'boolean' }, port: { type: 'string', default: '47891' }, 'clear-recovery': { type: 'boolean' }, fixes: { type: 'string', default: 'all' }, 'script-on': { type: 'string', default: '' },
  'recloud-first': { type: 'boolean' },
  lot: { type: 'string' }, // with --recloud-first: cloud this lot only, never another
  'setup-repro': { type: 'string' }, // repros.json id run first in the loaded game (repro.ts run --no-load), before the world check
  'refuse-first': { type: 'boolean' }, // with --recloud-first --cases reload: seed a lot and have its clouding refused before the case
  'new-game': { type: 'string' }, 'strict-dialogs': { type: 'boolean' },
} });
if (values['refuse-first'] && (!values['recloud-first'] || values.lot !== undefined || values.cases !== 'reload')) { console.error('--refuse-first needs --recloud-first --cases reload and no --lot'); process.exit(2); }
if (values.lot !== undefined && (!values['recloud-first'] || !/^0x[0-9a-f]{16}$/i.test(values.lot))) { console.error(`--lot needs --recloud-first and 0x plus 16 hex digits, not ${values.lot}`); process.exit(2); }
let LOT = values.lot && '0x' + values.lot.slice(2).toUpperCase(); // --refuse-first sets it to the seeded lot
if (!['all', 'shipped'].includes(values.fixes!)) { console.error(`--fixes must be all or shipped, not ${values.fixes}`); process.exit(2); }
const SHIPPED = values.fixes === 'shipped';
const TRIPS = Number(values.trips);
if (!(Number.isInteger(TRIPS) && TRIPS >= 1 && TRIPS <= 10) || (TRIPS > 1 && values.stay)) { console.error(`--trips must be 1..10 and not with --stay, not ${values.trips}`); process.exit(2); }
const ROOT = resolve(import.meta.dirname, '..', '..');
const USER_DIR = process.env.TS3_USER ?? join(homedir(), 'Documents', 'Electronic Arts', 'The Sims 3');
const SAVES = join(USER_DIR, 'Saves');
const LOG = join(BIN, 'ts3native.log');
const OUT = join(ROOT, 'probe-out', 'save-matrix');
const RES = join(ROOT, 'docs', 'data', 'results');
const PENDING = join(OUT, 'reload-pending.json');
const date = new Date().toISOString().slice(0, 10);
const base = `http://127.0.0.1:${values.port}`;
const sleep = (ms: number) => new Promise(r => setTimeout(r, ms));
const stamp = () => new Date().toISOString().slice(11, 19);
const log = (m: string) => console.log(`${stamp()} ${m}`);

// ---------------------------------------------------------------- pure parts (covered by --self-check)

// null = in the new game in live mode, else what did not happen.
export async function newGame(file: string, io: { ag: (c: string, a?: object) => Promise<any>; sleep: (ms: number) => Promise<unknown>; now: () => number; log: (m: string) => void }): Promise<string | null> {
  let bad = '', menu = false, silent = ''; // silent: the newest reply was missing or slow
  const ag = async (c: string, a?: object) => {
    const t0 = io.now(), r = await io.ag(c, a), s = Math.round((io.now() - t0) / 1000);
    silent = r?.ok === false ? `no answer from ${c}: ${r.error}` : s >= 10 ? `late answer: ${c} took ${s} s` : '';
    return r;
  };
  const fail = (what: string) => bad || (silent ? `${what} (${silent})` : what);
  const answer = async () => {
    const r = await answerListed({ ag, log: io.log });
    bad = r.bad;
    if (r.clicked === NEW_GAME_DIALOGS[0]) menu = true;
  };
  const until = async (what: string, maxS: number, probe: () => Promise<boolean>) => {
    for (const t0 = io.now(); io.now() - t0 < maxS * 1000; await io.sleep(5000)) {
      await ag('dialog_expect', { seconds: 900 }); // no accept: the in-game autopilot leaves every dialog to this loop
      await answer();
      if (bad) return false;
      if (await probe()) { io.log(`new-game: ${what}`); return true; }
    }
    return false;
  };
  const picker = async (...keys: string[]) => { const r = (await ag('picker_state')).result; return keys.every(k => r?.[k] === true); };
  await ag('autopilot', { dialogs: false }); // the in-game autopilot clicks unknown dialogs: off for the whole job
  if (!await until('menu', 330, async () => menu)) return fail('no main menu');
  await ag('load_world', { file, state: 'PlayFlow' }); // the answer can be lost to the load: the picker state decides
  if (!await until('family picker', 600, () => picker('controller', 'model_ready'))) return fail(`no family picker for ${file}`);
  await ag('picker_play');
  if (!await until('live', 300, () => picker('live', 'target_active'))) return fail('picker_play did not reach live mode');
  await ag('dialog_expect', { seconds: 0 });
  return null;
}

const SAVE_FIXES = ['fastreftable', 'cachedreflection', 'footprint', 'compress', 'flush'] as const;
const ROUTE_FIXES = ['routeasync', 'discourage'] as const; // --fixes shipped
type Fix = typeof SAVE_FIXES[number] | typeof ROUTE_FIXES[number];
// the --script-on switches that the agent's `patches` answer does not show as on
export const scriptNotOn = (names: string[], p: any) => names.filter(n => p?.[n] !== true);
// --recloud-first: the verdict line; a lot out with objects>=1 is the only PASS
export const RECLOUD_ACCEPT = '^recloud: recloud out lot=0x[0-9A-F]{16} objects=[1-9][0-9]* ';
export const RECLOUD_MORE = 4; // further lots asked after the pick is refused
export async function recloudFirst(io: FreeIO, lot?: string): Promise<string> {
  // mutant: ["the chosen lot is ignored","lot ? `recloud:${lot}` : 'recloud'","'recloud'"]
  const op = lot ? `recloud:${lot}` : 'recloud', accept = lot ? RECLOUD_ACCEPT.replace('0x[0-9A-F]{16}', lot) : RECLOUD_ACCEPT;
  const path = 'Ts3Fixes.Fixes.CloudedBornCheck', ask = (op: string) => recloudFree({ path, op, accept: RECLOUD_ACCEPT, maxS: 600 }, io);
  // 600: a slow re-cloud is not a refusal
  let r = await recloudFree({ path, op, accept, maxS: 600 }, io);
  const refused: string[] = [], picked = [...io.log().matchAll(/recloud pick lot=(0x[0-9A-F]{16})/g)].at(-1)?.[1];
  let lots: any[] | null = null;
  // the next lot the product may let out: homes recloud-would accepts first, then community lots (RcOut's own refusals still apply)
  const next = async (): Promise<string | undefined> => {
    if (!lots) { const l = (await io.ag('list_lots', { args: [] }))?.result; lots = Array.isArray(l) ? [...l.filter(x => x.household), ...l.filter(x => !x.household && String(x.type).startsWith('community'))] : []; }
    for (let x = lots.shift(); x; x = lots.shift()) {
      const id = '0x' + BigInt(x.id).toString(16).toUpperCase().padStart(16, '0');
      // mutant: ["the refused pick is asked again", "if (id === picked) continue;", ""]
      if (id === picked) continue;
      if (x.household && !/ accept$/.test(String((await io.ag('reflect_call', { path, args: [`recloud-would:${id}`] }))?.result))) continue;
      return id;
    }
  };
  while (!r.ok) {
    // a job still running is no refusal: one job slot, and asking another lot would lose its late success
    // mutant: ["a running job counts as refused","if (/running recloud/.test(String(r.error)))","if (false)"]
    if (/running recloud/.test(String(r.error))) return `FAIL: recloud-first: job still running after 600 s: ${[...refused, String(r.error).replace(/^hollow: /, '')].join('; ')}`;
    refused.push(String(r.error).replace(/^hollow: /, ''));
    io.out(`recloud-first: refused (${refused.length}): ${refused.at(-1)}`);
    // mutant: ["a refused re-cloud ends the case", "refused.length > RECLOUD_MORE", "true"]
    // a chosen lot is the case: no other lot stands in for it
    const id = lot || refused.length > RECLOUD_MORE ? undefined : await next();
    if (!id) break;
    r = await ask(`recloud:${id}`);
  }
  // mutant: ["a refused re-cloud passes", "r.ok ?", "true ?"]
  return r.ok ? `recloud-first: PASS ${r.result}` : `FAIL: hollow repro: recloud-first: ${lot ? `chosen lot ${lot} not clouded: ` : ''}${refused.join('; ')}`;
}
// mutant: ["a switch that stayed off passes","names.filter(n => p?.[n] !== true)","names.filter(n => false)"]
export function fixSet(shipped: boolean): readonly Fix[] { return shipped ? ROUTE_FIXES : SAVE_FIXES; }

// Why a save fix is not in this game, from ts3native.log (rewritten per game start) and ts3fixes.applied. `broken` = it
// was meant to install and did not (SKIP/FAIL line, cachedreflection probe not ok, fastreftable missing): fix-on cases
// still fail on it. Everything else (ini Enabled=0 = the release default for footprint/compress/flush, Apex stand-down,
// [SaveFlush] without [SaveWrite], cachedreflection off as shipped or its methods compiled before ts3fixes patched them)
// is dropped from the fix-on cases with a skip line.
const NOT_LOADED: Record<'footprint' | 'compress' | 'flush', RegExp> = {
  footprint: /^(?:footprint index disabled|compat: stood down for Apex \w+: \[FootprintIndex\]|(?:SKIP|FAIL) footprint index)[^\r\n]*/m,
  compress: /^(?:save compress off|compat: stood down for Apex \w+: \[SaveCompress\]|(?:SKIP|FAIL) save compress)[^\r\n]*/m,
  flush: /^(?:save flush off|(?:SKIP|FAIL) save flush)[^\r\n]*/m,
};
export function notLoadedWhy(nativeLog: string, applied: string[]): { why: Partial<Record<Fix, string>>; broken: Fix[] } {
  const why: Partial<Record<Fix, string>> = {}, broken: Fix[] = [];
  for (const [f, re] of Object.entries(NOT_LOADED) as [Fix, RegExp][]) {
    const line = nativeLog.match(re)?.[0];
    why[f] = line ?? 'no start line in ts3native.log';
    if (!line || (/^(SKIP|FAIL) /.test(line) && !/needs the \[SaveWrite\]/.test(line))) broken.push(f);
  }
  if (applied.some(s => /^CachedReflection probe /.test(s) && !/: ok$/.test(s))) broken.push('cachedreflection');
  return { why, broken };
}

// world names as travel_state reports them (GameUtils.GetCurrentWorld); case and punctuation never decide a trip
function sameWorld(a: unknown, b: unknown): boolean {
  const norm = (x: unknown) => String(x ?? '').replace(/[^A-Za-z0-9]/g, '').toLowerCase();
  return norm(a) !== '' && norm(a) === norm(b);
}

// No-progress rule for a trip (Rodney 2026-10-16): world loaded, in_travel, no save running, and still in the start world
// or in another world with no active household. Lasting over STALL_S = the switch hangs (2026-10-16 University: arrived,
// no household for 20 min; future: in_travel, never left Bridgeport). Also world loaded, no switch running and no active
// household in any world (2026-10-18 University: the trip home removed the student, nothing switched for 8 min).
// '' = progress or a load in between.
export const STALL_S = 90;
export function tripStall(s: { loaded: boolean; inTravel: boolean; saving: boolean; world: unknown; household: unknown }, from: string): string {
  if (!s.loaded || s.saving) return '';
  if (!s.inTravel) return s.household ? '' : `in ${s.world}, no world switch running and no active household`;
  if (sameWorld(s.world, from)) return `in_travel but still in ${from}`;
  return s.household ? '' : `in_travel in ${s.world} with no active household`;
}
// Second no-progress rule: the trip status line (travel_state + queue, see statusLine) unchanged for STALE_S while the
// world is loaded. Feed it a line every ~10 s; '' resets (loading screen, travel save, University arrival grace).
export const STALE_S = 120;
export function staleClock(limitS = STALE_S) {
  let line = '', since = 0;
  return (l: string, now: number): string => {
    if (!l || l !== line) { line = l; since = now; return ''; }
    return now - since > limitS * 1000 ? `no progress: trip status unchanged for ${Math.round((now - since) / 1000)} s: ${l}` : '';
  };
}

type Check = { name: string; status: 'pass' | 'fail' | 'info' | 'skip'; why: string };
export type SaveEv = { result: number; travel: string; totalMs: number; backup: string; deferred: number;
  footprint?: { verify: string; mismatches: number; mode: number; fallbacks: number }; compressMismatches?: number;
  mismatchLines: number; flush?: { calls: number; files: number; fails: number; ms: number } };

// ts3native.log lines of the saves since an offset. footprint and compress lines come during the save, before its
// `save:` line; the flush worker logs after it.
export function parseLog(text: string): SaveEv[] {
  const evs: SaveEv[] = [];
  let fp: SaveEv['footprint'], cm: number | undefined, mm = 0, m: RegExpMatchArray | null;
  for (const line of text.split(/\r?\n/)) {
    if ((m = line.match(/^footprint: .* verify (off|ok|mismatches (\d+)) \(mode (\d+) fallbacks (\d+)/)))
      fp = { verify: m[1].split(' ')[0], mismatches: Number(m[2] ?? 0), mode: Number(m[3]), fallbacks: Number(m[4]) };
    else if (/^save compress MISMATCH/.test(line)) mm++;
    else if ((m = line.match(/^save compress: \d+ records.* mismatches (\d+)/))) cm = Number(m[1]);
    else if ((m = line.match(/^save: result (\d+) travel (\d+\/\d+) total (\d+) ms: .*backup (?:\d+|not measured) \(([^,]+),(?:.*flushes deferred (\d+))?/))) {
      evs.push({ result: Number(m[1]), travel: m[2], totalMs: Number(m[3]), backup: m[4], deferred: Number(m[5] ?? 0), footprint: fp, compressMismatches: cm, mismatchLines: mm });
      fp = undefined; cm = undefined; mm = 0;
    } else if ((m = line.match(/^save flush: (\d+) calls, (\d+) files flushed on the worker, (\d+) fails, (\d+) ms/)) && evs.length)
      evs.at(-1)!.flush = { calls: Number(m[1]), files: Number(m[2]), fails: Number(m[3]), ms: Number(m[4]) };
  }
  return evs;
}

// file -> resource key (type:group:instance, or 'raw' for a non-package file) -> sha1 of the uncompressed bytes
export type Snap = Map<string, Map<string, string>>;
// resource types (or raw:<file>) with any changed, missing or extra resource
export function differingTypes(a: Snap, b: Snap): Map<string, string> {
  const out = new Map<string, string>();
  for (const f of new Set([...a.keys(), ...b.keys()])) {
    const x = a.get(f) ?? new Map(), y = b.get(f) ?? new Map();
    for (const k of new Set([...x.keys(), ...y.keys()])) {
      const t = k === 'raw' ? `raw:${f}` : k.split(':')[0];
      const why = !x.has(k) ? 'only in B' : !y.has(k) ? 'only in A' : x.get(k) !== y.get(k) ? 'changed' : '';
      if (why) out.set(t, `${out.has(t) ? out.get(t)! + ', ' : ''}${f.slice(-24)} ${k} ${why}`.slice(0, 300));
    }
  }
  return out;
}
export function judgeDiff(diff: Map<string, string>, unstable: Set<string>) {
  const bad = [...diff.keys()].filter(t => !unstable.has(t)), ignored = [...diff.keys()].filter(t => unstable.has(t));
  return { ok: bad.length === 0, bad: bad.map(t => `${t} (${diff.get(t)})`), ignored };
}
// per-fix with a closing off save E (v0.3.3 gate 2026-12-03: an EA image 00b2d882 first written ~2.5 min into live mode sat
// in every later save, all-off ones too, and failed per-fix): a type counts only if B differs from both off saves A and E
export function judgeBracket(a: Snap, e: Snap, b: Snap, unstable: Set<string>) {
  const ja = judgeDiff(differingTypes(a, b), unstable), late = new Set(differingTypes(e, b).keys());
  const bad = ja.bad.filter(x => late.has(x.split(' ')[0])), drift = ja.bad.filter(x => !late.has(x.split(' ')[0])).map(x => x.split(' ')[0]);
  return { ok: bad.length === 0, bad, ignored: ja.ignored, drift };
}
// [SaveWrite] Enabled=0 (apex-ab-saveprep, docs/148 §10) logs no `save:` line: a save is done when its folder exists and the
// game says no save in progress (exists = folder changed since the save call), after it was seen saving or after one idle guard period (a save shorter than one poll)
export function savedWithoutLine(exists: boolean, inProgress: unknown, seenBusy: boolean, idle: number): boolean {
  return exists && inProgress === false && (seenBusy || idle >= 1);
}
export function assertSafeName(n: string) {
  if (/^baseline-/i.test(n)) throw new Error(`refusing to write save ${n}: Baseline-* saves are read-only`);
  if (!n.startsWith('Matrix-')) throw new Error(`refusing to write save ${n}: matrix saves start with Matrix-`);
}

// ScriptError_*.xml -> signature: the error text before the assembly list, numbers/addresses masked (ids differ per load)
export function errSig(xml: string): string {
  const body = (xml.match(/<Content>([\s\S]*?)(?:Loaded Assemblies:|<\/Content>)/)?.[1] ?? xml).replace(/0x[0-9a-f]+/gi, '#').replace(/\d+/g, '#');
  return body.split(/\r?\n/).map(l => l.trim()).filter(Boolean).slice(0, 8).join(' | ');
}
// reload verdict: an error that also appears after loading the OFF save is the game's, not ours (2026-10-14 ReadBook)
// known: ids of known EA errors (known-script-errors.json) found on this side; their files are left out of sigs
export type ReloadSide = { save: string; households: string[]; files: string[]; sigs: string[]; known?: string[]; expected?: string[] };
// what a load changed against the households at its own save (the game runs between the two saves with --recloud-first)
const without = (a: string[], b: string[]) => { const c = [...b]; return a.filter(x => { const i = c.indexOf(x); if (i < 0) return true; c.splice(i, 1); return false; }); };
const hhDelta = (s: ReloadSide) => s.expected ? [...without(s.expected, s.households).map(h => `-${h}`), ...without(s.households, s.expected).map(h => `+${h}`)] : s.households;
// NRaas ErrorTrap also writes its cleanup report ("-- Correction Logs --": out-of-world or destroyed objects it fixed) as a
// ScriptError file. What it lists changes from load to load, so one side having it is no new error (2026-11-04 #208 matrix:
// a CarHatchback out of world after the ON load, compaction not run)
// The same report can open with "-- Dereferencing --" (what still holds a destroyed object): also a cleanup report, but only
// without stack frames (2026-11-06 ip-wf-matrix: a Paparazzi SocialJigOnePerson report on the ON load only, EA chance).
const CORRECTION_LOG = /--\s*(?:Correction Logs|Dereferencing)\s*--/;
export const isCorrectionReport = (x: string): boolean => CORRECTION_LOG.test(x) && !/^\s*#\d+:\s*0x[0-9a-f]+/im.test(x);
export function reloadErrors(xmls: string[]): { sigs: string[]; known: string[] } {
  const sigs: string[] = [], known: string[] = [];
  for (const x of xmls) { const k = isCorrectionReport(x) ? { id: 'nraas-errortrap-correction-log' } : matchKnown(x); if (k) known.push(k.id); else sigs.push(errSig(x)); }
  return { sigs, known };
}
// ErrorTrap writes a report some ms to seconds after the row it belongs to (2026-11-06 ip-wf-matrix: the OFF report landed 250 ms after
// the listing): poll the list until two polls in a row agree (at least minMs, at most maxMs), then use the last list
export async function settledList(list: () => string[], sleepFn: (ms: number) => Promise<void> = ms => new Promise(r => setTimeout(r, ms)), stepMs = 1000, minMs = 3000, maxMs = 10000): Promise<string[]> {
  let prev = list(), waited = 0, same = 0;
  while (waited < maxMs) {
    await sleepFn(stepMs); waited += stepMs;
    const cur = list();
    same = cur.join('|') === prev.join('|') ? same + 1 : 0;
    prev = cur;
    if (waited >= minMs && same >= 2) break;
  }
  return prev;
}
const countIds = (ids: string[]) => [...new Set(ids)].map(id => `${id} x${ids.filter(x => x === id).length}`).join(', ');
export function compareReload(on: ReloadSide, off: ReloadSide): Check[] {
  const offSigs = new Set(off.sigs), fresh = [...new Set(on.sigs.filter(x => !offSigs.has(x)))];
  const dOn = hhDelta(on), dOff = hhDelta(off), same = JSON.stringify(dOn) === JSON.stringify(dOff);
  return [
    { name: 'ON and OFF households', status: same ? 'pass' : 'fail', why: same ? `ON ${on.households.length}, OFF ${off.households.length} households, same load changes` : `ON only ${without(dOn, dOff).join(', ') || '-'}; OFF only ${without(dOff, dOn).join(', ') || '-'}` },
    { name: 'ScriptError files per save', status: 'info', why: `ON ${on.files.length}, OFF ${off.files.length}` },
    ...(on.known?.length || off.known?.length ? [{ name: 'known EA errors', status: 'info' as const, why: `known EA error ${countIds([...(on.known ?? []), ...(off.known ?? [])])} (ignored): ON ${on.known?.length ?? 0}, OFF ${off.known?.length ?? 0}` }] : []),
    { name: 'new errors with fixes on', status: fresh.length ? 'fail' : 'pass', why: fresh.length ? `${fresh.length} not seen with OFF: ${fresh.map(x => x.slice(0, 150)).join('; ')}` : `0 (ON ${new Set(on.sigs).size} distinct, all also with OFF)` },
  ];
}

// reload census (v0.3.6 rc4 matrix): what the world held before the save against what it holds after the load.
// Lots and objects are the ids on the lot the save was made on; objects that come and go (cars, food, carried items) are left out.
// Resets (Sims that start over, ObjectStackLoadFailed) are a known limit: counted, never a FAIL; an unarmed counter is a FAIL (a false 0).
// mutant: ["lost lot not judged","lost.length ? 'fail' : 'pass', why: lost.length ? `${lost.length} lot","false ? 'fail' : 'pass', why: lost.length ? `${lost.length} lot"]
// mutant: ["unarmed reset count accepted","if (!c?.resets_armed)","if (false)"]
// agentArm sim_gone_load keeps delegates of the agent on the household Sims until 60 s after the load, and a save writes
// them with the Sims: a save inside that window and one after it differ in the script state with no fix involved
export const simWatchOver = (r: any): boolean => !!r && (!r.sim_gone_load_armed || r.sim_gone_load_done === true);
export type Census = { lots: string[]; objects: string[]; simsHh: string[]; simsOther: string[] };
export const MOVING_OBJECT = /Sim$|Vehicle|Car|Food|Meal|Plate|Dish|Snack|Drink|Cup|Mug|Bottle|Book|Newspaper|Letter|Bill|Trash|Garbage|Fish|Bug|Insect|Gem|Metal|Fruit|Vegetable|Seed|Pet|Cat|Dog|Horse|Baby|Toddler|Fetus|Coin|Flower|Bouquet|Cake|Pizza|Serving/i;
export const stableObjects = (rows: { id: string; type: string }[]): string[] => rows.filter(r => !MOVING_OBJECT.test(r.type)).map(r => String(r.id)).sort();
export function censusChecks(before: Census, after: Census, c: { resets_armed?: boolean; reset_household?: number; reset_other?: number } | null | undefined): Check[] {
  const miss = (a: string[], b: string[]) => a.filter(x => !b.includes(x)), out: Check[] = [];
  if (!c?.resets_armed) out.push({ name: 'Sims reset at load', status: 'fail', why: 'save_census gave no armed counter (agentArm sim_gone_load missing or no answer): a 0 would be false' });
  else out.push({ name: 'Sims reset at load', status: 'info', why: `household ${c.reset_household ?? 0}, others ${c.reset_other ?? 0} (known limit, not a FAIL)` });
  const hh = miss(before.simsHh, after.simsHh), oth = miss(before.simsOther, after.simsOther);
  out.push({ name: 'lost household Sims', status: hh.length ? 'fail' : 'pass', why: hh.length ? `gone after load: ${hh.join(', ')}` : `${before.simsHh.length} household Sims all present` });
  out.push({ name: 'lost other Sims', status: 'info', why: `${oth.length} of ${before.simsOther.length} not in the world after load (NPCs come and go)${oth.length ? ': ' + oth.slice(0, 8).join(', ') : ''}` });
  const lost = miss(before.lots, after.lots);
  out.push({ name: 'lost lots', status: lost.length ? 'fail' : 'pass', why: lost.length ? `${lost.length} lot ids gone: ${lost.slice(0, 8).join(', ')}` : `${before.lots.length} lots all present` });
  const objs = miss(before.objects, after.objects);
  out.push({ name: 'missing objects', status: objs.length ? 'fail' : 'pass', why: objs.length ? `${objs.length} of ${before.objects.length} stable objects gone: ${objs.slice(0, 8).join(', ')}` : `${before.objects.length} stable objects all present` });
  return out;
}
// the clouded lot, object by object (the lot census above reads the selected Sim's lot). before: taken with the lot in, before it
// was put out; after: right after loading the ON save. Same tolerance as above: MOVING_OBJECT types may go, come or double (a new
// id of any other class is a FAIL, EA-spawned ones too). Ids as list_objects gives them: InWorld objects only, no inventories.
export type LotObj = { id: string; type: string };
export const lotRecloudOut = (log: string, lot: string): boolean =>
  [...log.matchAll(new RegExp(`recloud (out|in) lot=${lot} `, 'g'))].at(-1)?.[1] === 'out';
// a save load can born-defer the compared lot again ([Clouded] SaveLoad=1): list_objects then gives 0 with nothing lost.
// undefined = the lot is in; else why it is not. Same as in the trip lane, but a lot that is already in keeps the game paused.
export async function lotIn(io: Pick<FreeIO, 'ag' | 'sleep' | 'now' | 'out'>, lot: string, maxS = 120): Promise<string | undefined> {
  const call = async (op: string): Promise<string> => String((await io.ag('reflect_call', { path: 'Ts3Fixes.Fixes.CloudedBornCheck', args: [`${op}:${lot}`] }))?.result);
  const end = io.now() + maxS * 1000;
  // mutant: ["a half loaded lot is compared","/ clouded=0 .* loading=0 check=none /.test(s)","/ clouded=0 /.test(s)"]
  const whole = (s: string) => / clouded=0 .* loading=0 check=none /.test(s);
  let state = await call('recloud-instate'), asked = '';
  io.out(`lot state before compare: ${state}`);
  if (whole(state)) return undefined;
  await io.ag('set_speed', { speed: 'normal' }); // the page-in needs the clock
  // mutant: ["a clouded lot is compared","!whole(state) && io.now() < end","false"]
  while (!whole(state) && io.now() < end) {
    if (/ clouded=1 /.test(state)) asked = await call('recloud-in'); // asked again each round: a one-shot ask can be refused
    await io.sleep(5000); // selftest-pure-ok: injected clock, the self-check passes a fake one
    state = await call('recloud-instate');
  }
  await io.ag('set_speed', { speed: 'pause' });
  io.out(`lot state after recloud-in: ${state}`);
  return whole(state) ? undefined : `lot ${lot} did not come in (${maxS} s): ${state}${asked ? `; ${asked}` : ''}`;
}
// the lot brought in and listed, or why that says nothing about lost objects. log: this load's. spawns: the caller compares spawned
// objects by id or count; a born mark at load clears those by design (via=born), so nothing can be said about them.
export async function lotRows(io: Pick<FreeIO, 'ag' | 'sleep' | 'now' | 'out' | 'log'>, lot: string, spawns: boolean): Promise<{ rows?: LotObj[]; hollow?: string }> {
  const notIn = await lotIn(io, lot);
  if (notIn) return { hollow: `hollow repro: not compared: ${notIn}` };
  // mutant: ["a born clear reads as a loss","spawns && gone.sum > 0","false"]
  const gone = clearedOn(io.log(), lot);
  if (spawns && gone.sum > 0) return { hollow: `hollow repro: not compared: since the load the spawn gate cleared ${gone.sum} spawned objects on lot ${lot} (via=${gone.via.join(',')})` };
  const r = (await io.ag('list_objects', { lot: String(BigInt(lot)), limit: 100000, include_sims: false }))?.result;
  if (!Array.isArray(r)) return { hollow: `hollow repro: not compared: list_objects gave no list for lot ${lot}` };
  return { rows: r.map((o: any) => ({ id: String(o.id), type: String(o.type) })) };
}
export const lotHex = (id: string): string => '0x' + BigInt(id).toString(16).toUpperCase().padStart(16, '0');
// spawn gate clears (CloudedSpawnGateCore.ClearedLine): the objects our own mod destroys at page-in
const CLEARED = /spawngate cleared \d+ oneshot \d+ native-drop=\d+ lot=(0x[0-9A-F]{16}) via=(\S+) kept=\d+ hh=\d+ sum=(\d+)/;
// the ids of one clear (CloudedSpawnGateCore.IdLines); round = the product's clear number
const CLEARED_IDS = /spawngate ids lot=(0x[0-9A-F]{16}) round=(\d+) total=(\d+) ids=([0-9,]*)/g;
export type Cleared = { sum: number; via: string[]; ids: string[]; cut: string };
export const NOTHING_CLEARED: Cleared = { sum: 0, via: [], ids: [], cut: '' };
export function clearedOn(log: string, lot: string): Cleared {
  const hits = [...log.matchAll(new RegExp(CLEARED, 'g'))].filter(m => m[1] === lot && +m[3] > 0);
  const rounds = new Map<string, { total: number; ids: Set<string> }>();
  for (const m of log.matchAll(CLEARED_IDS)) {
    if (m[1] !== lot) continue;
    const r = rounds.get(m[2]) ?? { total: +m[3], ids: new Set<string>() };
    for (const id of m[4].split(',')) if (id) r.ids.add(id);
    rounds.set(m[2], r);
  }
  const short = [...rounds].filter(([, r]) => r.ids.size < r.total).map(([n, r]) => `round ${n} has ${r.ids.size} of ${r.total} ids`);
  if (rounds.size < hits.length) short.push(`${hits.length} clears, ${rounds.size} id lists`);
  // total= counts only ids seen destroyed, so the lists are also held against cleared + oneshot
  const sum = hits.reduce((n, m) => n + +m[3], 0), got = [...rounds.values()].reduce((n, r) => n + r.ids.size, 0);
  if (got < sum) short.push(`${got} ids for ${sum} cleared`);
  if (/ts3fixes: cloudedborn lines capped at \d+/.test(log)) short.push('cloudedborn lines capped');
  return { sum, via: [...new Set(hits.map(m => m[2]))], ids: [...rounds.values()].flatMap(r => [...r.ids]), cut: short.join(', ') };
}
// space rocks stay on the lot. Asked before the MOVING_OBJECT filter: a rock class can carry Gem or Metal in its name
const ROCK = /(^|[.+])\w*Rock$/;
// A clear of a lot that had a re-cloud attempt must follow that round's `recloud in ... census=equal`; none between
// `recloud begun` and that lot's commit or refusal. shortcut: an attempt's lot is read from its op, pick or end line; an attempt
// that logs none of them is not seen.
export function clearOrderCheck(log: string): Check {
  const name = 'spawngate clear order', state = new Map<string, string>(), bad: string[] = [];
  let open: { lot: string; line: string }[] | null = null;
  const attempted = (lot: string, how: string) => {
    state.set(lot, how);
    // mutant: ["a clear inside an attempt passes","c.lot === lot","false"]
    for (const c of open ?? []) if (c.lot === lot) bad.push(`inside an attempt: ${c.line}`);
  };
  for (const line of log.split(/\r?\n/)) {
    let m: RegExpExecArray | null;
    if (line.includes('recloud: world quit with ')) { state.clear(); open = null; }
    else if ((m = /recloud begun (?:recloud:(0x[0-9A-F]{16}))?/.exec(line))) { open = []; if (m[1]) state.set(m[1], 'attempt'); }
    else if ((m = /recloud pick lot=(0x[0-9A-F]{16})/.exec(line))) state.set(m[1], 'attempt');
    else if ((m = /recloud-commit: lot=(0x[0-9A-F]{16})|recloud refused lot=(0x[0-9A-F]{16})|recloud: out lot=(0x[0-9A-F]{16}) (?:FAIL|fail|refused)/.exec(line))) { attempted(m[1] ?? m[2] ?? m[3], m[1] ? 'out' : 'refused'); open = null; }
    else if ((m = /recloud in lot=(0x[0-9A-F]{16}) .*?census=(\w+)/.exec(line))) state.set(m[1], m[2] === 'equal' ? 'in' : 'in census differs');
    else if ((m = CLEARED.exec(line)) && +m[3] > 0) {
      const was = state.get(m[1]);
      open?.push({ lot: m[1], line }); // judged at this attempt's end, when its lot is known
      // mutant: ["a clear before the page-in passes","was && was !== 'in'","false"]
      if (was && was !== 'in') bad.push(`before census=equal (${was}): ${line}`);
    }
  }
  return { name, status: bad.length ? 'fail' : 'pass', why: bad.length ? bad.slice(0, 5).join(' | ') : 'no clear before the page-in of its round' };
}
// A failed lot compare of the fix-ON load is kept in the pending file, so the OFF load that runs next cannot hide it.
export function carryLotFail(p: { lotFail?: string }, off: boolean, c?: Check): Check[] {
  if (!off) p.lotFail = c?.status === 'fail' ? c.why : undefined;
  // mutant: ["the OFF load hides an ON fail","off && p.lotFail","false"]
  return off && p.lotFail ? [{ name: 'clouded lot objects (ON load)', status: 'fail', why: p.lotFail }] : c ? [c] : [];
}
export function lotObjectCheck(lot: string, before: LotObj[] | undefined, after: LotObj[] | undefined, out = false, cleared: Cleared = NOTHING_CLEARED): Check {
  const name = 'clouded lot objects', kept = (rows: LotObj[] = []) => rows.filter(r => !MOVING_OBJECT.test(r.type));
  const b = kept(before), a = kept(after);
  // mutant: ["an empty census passes","!b.length || !a.length || out","false"]
  if (!b.length || !a.length || out) return { name, status: 'fail', why: `not compared: lot ${lot || '-'} ${out ? 'is still out at the second census' : `has ${b.length} objects before, ${a.length} after`}` };
  const count = (rows: LotObj[]) => rows.reduce((m, r) => m.set(r.id, (m.get(r.id) ?? 0) + 1), new Map<string, number>());
  const bn = count(b), an = count(a), type = new Map([...b, ...a].map(r => [r.id, r.type]));
  // mutant: ["a doubled object passes","n > was","false"]
  const diffs = [...new Set([...bn.keys(), ...an.keys()])].flatMap(id => {
    const was = bn.get(id) ?? 0, n = an.get(id) ?? 0;
    const what = !n ? 'missing' : !was ? 'extra' : n > was ? 'doubled' : '';
    return what ? [`${what} ${type.get(id)} ${id}`] : [];
  });
  const here = new Set((after ?? []).map(r => r.id)), rocks = (before ?? []).filter(r => ROCK.test(r.type) && !here.has(r.id));
  // only an id the product logged as destroyed on this lot may be missing
  const listed = new Set(cleared.ids), logged = (d: string) => listed.has(d.slice(d.lastIndexOf(' ') + 1));
  // mutant: ["an unlisted missing object passes","&& logged(d)",""]
  const excused = (d: string) => d.startsWith('missing ') && logged(d);
  const ok = diffs.filter(excused).length, left = diffs.filter(d => !excused(d));
  // mutant: ["a missing Rock passes","...rocks.map","...[].map"]
  const all = [...new Set([...left, ...rocks.map(r => `missing ${r.type} ${r.id}`)])];
  // moving types are not judged here (they come and go in play), but a loss is never silent
  const moved = (before ?? []).filter(r => MOVING_OBJECT.test(r.type) && !ROCK.test(r.type) && !here.has(r.id) && !listed.has(r.id));
  const note = (ok ? `; ${ok} missing accepted: ids logged by spawngate via=${cleared.via.join(',')}` : cleared.sum ? `; spawngate cleared sum=${cleared.sum}, no missing stable id listed` : '')
    + (moved.length ? `; ${moved.length} moving-type objects gone, not judged: ${moved.slice(0, 5).map(r => `${r.type} ${r.id}`).join(', ')}` : '');
  // mutant: ["a cut id list passes","|| cleared.cut","|| ''"]
  const bad = all.length || cleared.cut;
  return { name, status: bad ? 'fail' : 'pass', why: (all.length ? `lot ${lot}: ${all.length} differences: ${all.slice(0, 10).join(', ')}` : `lot ${lot}: ${b.length - ok} stable objects equal`) + (cleared.cut ? `; cleared list cut: ${cleared.cut}` : '') + note };
}
// --setup-repro: '' = done, else the hollow line (repro.ts exits non-zero on a failed step).
export function setupRepro(id: string, run: (file: string, args: string[], o: object) => unknown = execFileSync): string {
  try { run(process.execPath, [join(import.meta.dirname, 'repro.ts'), 'run', id, '--no-load'], { stdio: 'inherit' }); return ''; }
  // mutant: ["a failed setup repro passes","return `FAIL: hollow repro: setup repro","return '' && `"]
  catch (e: any) { return `FAIL: hollow repro: setup repro ${id} failed (exit ${e?.status ?? e?.message})`; }
}
// a seed FAIL "no community lot" remembers no lot and destroys its AshPile (CloudedSpawnGateCheck "seed"), so it is asked again
// later in the game day; a spawner spawn may stay on a rejected lot, a later try reuses it
export const SEED_TRIES = 5, SEED_WAIT_MS = 60_000;
export const SEED_RETRY = /spawngate check seed FAIL no community lot /;

// --refuse-first (docs/370 §106.2): a refused clouding destroys nothing. recloud-askhold holds the job past the point the old code
// cleared the spawns at; a save cancels it there. Verdicts: "refuse-first: PASS", "FAIL: refuse-first:", "FAIL: hollow repro: refuse-first:".
export type SeedObj = LotObj & { pos?: { x: number; y: number; z: number } };
const ASH = /AshPile/, HOLLOW_R = 'FAIL: hollow repro: refuse-first: ', CANDIDATES = 40;
export const REFUSED_SAVE = /^recloud: REFUSED frozen lot cancelled \(save\)$/;
export function refusedUnchanged(a: SeedObj[], b: SeedObj[], seeded: string[]): string {
  // mutant: ["a lot without the AshPile passes","!a.some(r => ASH.test(r.type))","false"]
  if (!a.some(r => ASH.test(r.type))) return `${HOLLOW_R}no AshPile on the lot before the refusal`;
  // mutant: ["a seeded object without a position passes","a.some(r => seeded.includes(r.id) && !r.pos)","false"]
  if (a.some(r => seeded.includes(r.id) && !r.pos)) return `${HOLLOW_R}a seeded object has no position`;
  // mutant: ["a seeded object of a moving type is filtered","seeded.includes(r.id) ||","false ||"]
  // mutant: ["a rock of a moving type is filtered","ROCK.test(r.type) ||","false ||"]
  const kept = (rows: SeedObj[]) => rows.filter(r => seeded.includes(r.id) || ROCK.test(r.type) || !MOVING_OBJECT.test(r.type));
  const bad: string[] = [], rest = [...kept(b)];
  for (const r of kept(a)) {
    const i = rest.findIndex(x => x.id === r.id);
    if (i < 0) { bad.push(`missing ${r.type} ${r.id}`); continue; }
    const [now] = rest.splice(i, 1), p = r.pos, q = now.pos;
    // mutant: ["a moved object passes","> 0.05","> 1e9"]
    if (p && (!q || Math.hypot(p.x - q.x, p.y - q.y, p.z - q.z) > 0.05)) bad.push(`moved ${r.type} ${r.id}`);
  }
  // a refused clouding destroys nothing, so a lost seed or gem counts too; moving types may still come and move
  const there = new Set(b.map(r => r.id));
  // mutant: ["a lost seed passes after a refusal","!there.has(r.id)","false"]
  bad.push(...a.filter(r => !kept([r]).length && !there.has(r.id)).map(r => `missing ${r.type} ${r.id}`));
  // mutant: ["an extra object passes","...rest.map","...[].map"]
  bad.push(...rest.map(r => `extra ${r.type} ${r.id}`));
  return bad.length ? `FAIL: refuse-first: ${bad.length} differences after the refusal: ${bad.slice(0, 10).join(', ')}` : `refuse-first: PASS ${kept(a).length} objects equal, ${seeded.length} seeded at their position`;
}
export async function refuseFirst(io: FreeIO, save: () => Promise<boolean>): Promise<{ lot: string; ash: string[]; v: string }> {
  let lot = '', ash: string[] = [];
  const end = (v: string) => ({ lot, ash, v }), hollow = (why: string) => end(HOLLOW_R + why);
  const call = async (op: string, check = 'CloudedBornCheck', timeoutS?: number) => { const r = await io.ag('reflect_call', { path: `Ts3Fixes.Fixes.${check}`, args: [op] }, timeoutS); return String(r?.result ?? r?.error ?? 'no answer'); };
  let pre: Record<string, LotObj[]>, seed = '', tries = 0;
  // one sim-thread call over every spawner, a house walk (about 0.5 s on Bridgeport) per lot it rejects: past the 8 s default. A call with no reply is never repeated (it could seed twice)
  const SEED_OK = /spawngate check seed ok lot=(0x[0-9A-F]{16}) spawns=[1-9]\d* oneshot=1 /;
  for (;;) {
    pre = await takeLotCensus(io.ag); // the seed picks the lot, so every lot is read first
    // mutant: ["the seed gets the 8 s default","'CloudedSpawnGateCheck', 120)","'CloudedSpawnGateCheck')"]
    seed = await call('seed', 'CloudedSpawnGateCheck', 120);
    // mutant: ["the seed is asked without a bound","++tries >= SEED_TRIES","++tries > SEED_TRIES"]
    if (++tries >= SEED_TRIES || !SEED_RETRY.test(seed)) break;
    io.out(`refuse-first: seed found no usable lot (try ${tries}/${SEED_TRIES}), running ${SEED_WAIT_MS / 1000} s at ultra: ${seed}`);
    await io.ag('set_speed', { speed: 'ultra' });
    await io.sleep(SEED_WAIT_MS); // selftest-pure-ok: injected clock, the self-check passes a fake one
    await io.ag('set_speed', { speed: 'normal' });
  }
  const m = SEED_OK.exec(seed);
  if (!m) return hollow(`seed, ${tries} tries: ${seed}`);
  lot = m[1];
  io.out(`refuse-first: ${seed}`);
  let seeded: string[] | undefined;
  const census = async (): Promise<SeedObj[]> => {
    const rows: SeedObj[] = ((await io.ag('list_objects', { lot: String(BigInt(lot)), limit: 100000, include_sims: false })).result ?? []).map((o: any) => ({ id: String(o.id), type: String(o.type) }));
    const was = new Set((pre[lot] ?? []).map(r => r.id));
    seeded ??= rows.filter(r => !was.has(r.id) || ASH.test(r.type)).map(r => r.id);
    for (const r of rows) if (seeded.includes(r.id)) r.pos = (await io.ag('object_details', { target: r.id })).result?.position;
    return rows;
  };
  // the seed takes the same first spawner lot each call and no lot argument. That lot can be refused at the job start (never at the old
  // clear point) or be the known-difference lot, so the seeded AshPile (class B) and a spawn (class A: it stays in its spawner's set, the
  // clear takes it where it stands) are moved to the next lot with the existing move_object
  const spawned = (r: LotObj) => COLLECTIBLE.test(r.type) && !ROCK.test(r.type);
  const rows = await census();
  const pile = rows.find(r => ASH.test(r.type))?.id;
  if (!pile) return hollow(`no AshPile on the seeded lot ${lot}`);
  // the forced spawn (new on the seed lot), else one already there
  const was = new Set((pre![lot] ?? []).map(r => r.id));
  const spawn = (rows.find(r => spawned(r) && !was.has(r.id)) ?? rows.find(spawned))?.id;
  // another lot than the seeded one proves something only with a spawned object of its own
  // never the lot with known round-trip differences: its compare after a load fails for another reason
  const seedLot = lot, lots = [lot, ...Object.keys(pre!).filter(l => l !== lot).sort((x, y) => pre[y].length - pre[x].length)].filter(l => l !== KNOWN_DIFF_LOT && (l === seedLot || !!spawn || pre![l].some(spawned))).slice(0, CANDIDATES);
  await io.ag('set_speed', { speed: 'normal' });
  const until = io.now() + 900_000;
  const refusals = new Set<string>();
  let a: SeedObj[] = [], held = false;
  for (const next of lots) {
    if (io.now() >= until) break;
    if (next !== seedLot) {
      let there = true;
      for (const id of spawn ? [pile, spawn] : [pile]) {
        const r = await io.ag('move_object', { target: id, near: String(BigInt(next)) });
        // mutant: ["a lot the AshPile did not reach is tried","BigInt(r.result?.lot ?? 0) !== BigInt(next)","false"]
        if (BigInt(r.result?.lot ?? 0) !== BigInt(next)) { io.out(`refuse-first: object ${id} not moved to lot ${next}: ${r.error ?? r.result?.lot}`); there = false; break; }
      }
      if (!there) continue;
    }
    lot = next;
    seeded = undefined;
    a = await census();
    ash = a.filter(r => ASH.test(r.type)).map(r => r.id);
    await io.ag('set_speed', { speed: 'normal' });
    while (!held) {
      // a background re-cloud (the WeatherStone lot's, at world load) runs once the clock does: it would take the hold meant for this lot
      // mutant: ["the hold is asked under another job","while (/^recloud: running /.test(await call('recloud-poll')) &&","while (false &&"]
      while (/^recloud: running /.test(await call('recloud-poll')) && io.now() < until) await io.sleep(1000); // selftest-pure-ok: injected clock, the self-check passes a fake one
      await call('recloud-askhold');
      let last = await call(`recloud:${lot}`);
      if (/recloud: begun /.test(last)) do {
        await io.sleep(1000); // selftest-pure-ok: injected clock, the self-check passes a fake one
        // mutant: ["a refusal before the hold counts","/state=holding$/.test(","/state=/.test("]
        held = /state=holding$/.test(await call('recloud-askstate'));
        if (!held) last = await call('recloud-poll');
      } while (!held && /^recloud: running /.test(last) && io.now() < until);
      if (held) break;
      // shortcut: a tied or routing Sim is waited out, never cancelled; use recloudFree's handling if the live run stays hollow on it
      refusals.add(last);
      // mutant: ["a page-in check in flight is final","|page-in check in flight$/","/"]
      const again = TRANSIENT.test(last) || /\(retry\)$|REFUSED busy |page-in check in flight$/.test(last);
      if (again && io.now() < until) { await io.sleep(3000); continue; } // selftest-pure-ok: injected clock, the self-check passes a fake one
      const task = /\(id (\d+)\) runs a script task/.exec(last);
      if (task) io.out(`refuse-first: task object ${task[1]} on lot ${lot}: ${JSON.stringify((await io.ag('object_details', { target: task[1] })).result).slice(0, 300)}`);
      io.out(`refuse-first: refused before the old clear point, lot ${lot}: ${last}`);
      // an answer that is no refusal (the lot went out unheld, the job never ended) stops the whole step
      // mutant: ["a lot that went out unheld is passed over","!/refused/i.test(last)","false"]
      if (!/refused/i.test(last) || io.now() >= until) return hollow(`refused before the old clear point, lot ${lot}: ${[...refusals].join(' | ')}`);
      break;
    }
    if (held) break;
  }
  // mutant: ["only the last refusal is named","every lot tried: ${[...refusals].join(' | ')}","every lot tried: ${[...refusals].pop()}"]
  if (!held) return hollow(`refused before the old clear point on every lot tried: ${[...refusals].join(' | ')}`);
  if (lot !== seedLot && !a.some(r => spawn ? r.id === spawn : spawned(r))) return hollow(`no spawned object on lot ${lot}, only the moved AshPile`);
  io.out(`refuse-first: lot ${lot} held past the old clear point, ${seeded!.length} seeded objects; saving`);
  if (!await save()) return hollow('the cancelling save failed');
  let last = await call('recloud-poll');
  for (const t = io.now() + 60_000; /^recloud: running /.test(last) && io.now() < t; last = await call('recloud-poll')) await io.sleep(1000); // selftest-pure-ok: injected clock, the self-check passes a fake one
  // mutant: ["no refusal line passes","!REFUSED_SAVE.test(last)","false"]
  if (!REFUSED_SAVE.test(last)) return hollow(`no refusal line: ${last}`);
  // mutant: ["a clear before the refusal passes","clearedOn(io.log(), lot).sum > 0","false"]
  if (clearedOn(io.log(), lot).sum > 0) return end(`FAIL: refuse-first: lot ${lot} had a spawn gate clear without a page-in`);
  return end(refusedUnchanged(a, await census(), seeded!));
}
// Butterfly Esplanade's known round-trip differences (docs/370 §106.2): named on a row of their own; the lot check is not loosened.
export const KNOWN_DIFF_LOT = '0x6C1100342B1C14A0', KNOWN_DIFF = /MinorPetBirdLarge|TreePalmDate|WorldBuilderData/g;
export function knownDiffRow(lot: string, lotCheck: Check): Check[] {
  const hit = lot === KNOWN_DIFF_LOT && lotCheck.status === 'fail' ? [...new Set(lotCheck.why.match(KNOWN_DIFF))] : [];
  return hit.length ? [{ name: 'known BP round-trip difference (docs/370)', status: 'info', why: `${hit.join(', ')} on lot ${lot}; the clouded lot objects row stays FAIL` }] : [];
}
// load_file is the loaded path; save_name can still name the save just written, so it is not read. No load_file: hollow, never the right save.
export function wrongSave(state: any, target: string): string {
  const f = String(state?.load_file ?? '').split(/[\\/]/).pop()!.replace(/\.sims3$/, '');
  // mutant: ["no load_file passes","if (!f) return","if (false) return"]
  if (!f) return `hollow repro: game_state gave no load_file, expected ${target}`;
  return f !== target ? `loaded ${f}, expected ${target}` : '';
}
// A load of a save made with every object on the lot: stable ids equal, the AshPile ids still there, and per class no fewer
// collectibles. Their ids are not trusted across a load; a paused save and load has no play that could take one.
const COLLECTIBLE = /Insect|Bug|Gem|Metal|Fish|Seed/;
export function loadedLotChecks(label: string, lot: string, before: LotObj[] | undefined, after: LotObj[] | undefined, ash: string[]): Check[] {
  const c = lotObjectCheck(lot, before, after), here = new Set((after ?? []).map(r => r.id));
  const count = (rows: LotObj[] = []) => rows.filter(r => COLLECTIBLE.test(r.type) && !ROCK.test(r.type)).reduce((m, r) => m.set(r.type, (m.get(r.type) ?? 0) + 1), new Map<string, number>());
  const now = count(after), was = count(before);
  // mutant: ["a lost collectible passes","(now.get(t) ?? 0) < n","false"]
  const fewer = [...was].filter(([t, n]) => (now.get(t) ?? 0) < n).map(([t, n]) => `${t} ${n} then ${now.get(t) ?? 0}`);
  // mutant: ["a lost AshPile passes","!here.has(id)","false"]
  const gone = ash.filter(id => !here.has(id));
  return [{ ...c, name: `${c.name} (${label})` },
    { name: `seeded AshPile kept (${label})`, status: gone.length || !ash.length ? 'fail' : 'pass', why: gone.length ? `missing ${gone.join(', ')}` : ash.length ? `${ash.length} present` : 'no seeded id recorded' },
    { name: `collectibles per class (${label})`, status: fewer.length ? 'fail' : 'pass', why: fewer.length ? fewer.join(', ') : `no class has fewer; ${[...was.values()].reduce((a, b) => a + b, 0)} counted` }];
}
// The AshPile is one-time: the clear after the page-in takes it, and the reload must not bring it back.
export function ashCheck(ash: string[], after: LotObj[]): Check {
  // mutant: ["a surviving AshPile passes","ash.includes(r.id)","false"]
  const left = after.filter(r => ash.includes(r.id));
  return { name: 'seeded AshPile cleared after page-in', status: left.length || !ash.length ? 'fail' : 'pass', why: left.length ? `still on the lot: ${left.map(r => r.id).join(', ')}` : ash.length ? `${ash.length} gone` : 'no seeded id recorded' };
}
// reads the census through the agent: list_lots, list_objects on the lot given (or the selected Sim's), sims_activity
async function takeCensus(agent: (cmd: string, args?: object) => Promise<any>, lot?: string): Promise<Census & { lot: string }> {
  const lots: any[] = (await agent('list_lots')).result ?? [];
  const where = lot ?? ''; // '' = the selected Sim's lot, the same Sim at save and after load
  const objs: any[] = (await agent('list_objects', { ...(where ? { lot: where } : {}), limit: 100000, include_sims: false })).result ?? [];
  const sims: any[] = (await agent('sims_activity')).result ?? [];
  return { lot: where, lots: lots.map(l => String(l.id)).sort(), objects: stableObjects(objs.map(o => ({ id: String(o.id), type: String(o.type) }))),
    simsHh: sims.filter(s => s.active_household).map(s => String(s.name)).sort(), simsOther: sims.filter(s => !s.active_household).map(s => String(s.name)).sort() };
}

// every lot's objects: which lot goes out is known only after the pick
async function takeLotCensus(agent: (cmd: string, args?: object) => Promise<any>): Promise<Record<string, LotObj[]>> {
  const all: Record<string, LotObj[]> = {};
  for (const l of (await agent('list_lots')).result ?? []) all[lotHex(l.id)] = ((await agent('list_objects', { lot: String(l.id), limit: 100000, include_sims: false })).result ?? []).map((o: any) => ({ id: String(o.id), type: String(o.type) }));
  return all;
}

const probeDone = (r: any) => r?.sim_gone_load_done === true;
const CORE_NEEDS = ['Hunger', 'Bladder', 'Energy', 'Social', 'Hygiene', 'Fun'];
if (values['self-check']) {
  const lw = lowNeeds({ Tiara: { Hygiene: 60.4, Hunger: 95, Mood: 10 } });
  if (lw.join() !== 'Tiara Hygiene 60.4') throw new Error(`lowNeeds ${lw}`);
  const assert = (await import('node:assert')).strict;
  assert.equal(probeDone({ sim_gone_load_armed: true, sim_gone_load_done: false }), false, 'probe still running');
  assert.equal(probeDone({ sim_gone_load_done: true }), true);
  const text = [
    'OK   footprint index: 0x00666488, 0x0082C940, 0x00AAC320 (Mode=1 Verify=0)',
    'footprint: levels 120 entries 5000 matched 5000 calls 40 ms 12 verify ok (mode 1 fallbacks 0 worldSave ms 900)',
    'save compress MISMATCH: len 10 flags 0x0 game 1 ours 2',
    'save compress: 900 records, 40 jobs (12 MB), hits 880, misses 20, run here 0, mismatches 1, commit 300 ms, wait 2 ms, peak 8 MB',
    'save: result 0 travel 0/0 total 4100 ms: info 10, write 3000, backup 200 (worker copy, worker 150, wait 0), copy 5, final 2 ms, flushes deferred 2',
    'save flush: 2 calls, 31 files flushed on the worker, 0 fails, 410 ms',
    'save: result 5 travel 1/1 total 9000 ms: info 10, write 3000, backup 0 (game, worker 0, wait 0), copy 5, final 2 ms, flushes deferred 0',
  ].join('\r\n');
  const e = parseLog(text);
  assert.equal(e.length, 2);
  assert.deepEqual(e[0].footprint, { verify: 'ok', mismatches: 0, mode: 1, fallbacks: 0 });
  assert.equal(e[0].compressMismatches, 1); assert.equal(e[0].mismatchLines, 1); assert.equal(e[0].backup, 'worker copy');
  assert.deepEqual(e[0].flush, { calls: 2, files: 31, fails: 0, ms: 410 });
  // docs/25 §10: write method marks and 'not measured' phases
  assert.equal(parseLog('save: result 0 travel 0/0 total 18000 ms: info 10, write ~15000 (gate span), backup not measured (game, worker 0, wait 0), copy 5, final 2 ms, flushes deferred 1')[0].deferred, 1);
  assert.equal(e[1].result, 5); assert.equal(e[1].travel, '1/1'); assert.equal(e[1].footprint, undefined); assert.equal(e[1].flush, undefined);
  assert.equal(parseLog('footprint: levels 1 entries 1 matched 0 calls 1 ms 0 verify mismatches 3 (mode 1 fallbacks 2 worldSave ms 1)\nsave: result 0 travel 0/0 total 1 ms: info 0, write 0, backup 0 (game, worker 0, wait 0), copy 0, final 0 ms, flushes deferred 0')[0].footprint!.mismatches, 3);
  const snap = (o: Record<string, Record<string, string>>): Snap => new Map(Object.entries(o).map(([f, r]) => [f, new Map(Object.entries(r))]));
  const A = snap({ 'w.nhd': { 'd84e7fc6:0:1': 'a', '0166038c:0:1': 'x', '0166038c:0:2': 'y' }, 'thumb.jpg': { raw: 'p' } });
  const B = snap({ 'w.nhd': { 'd84e7fc6:0:1': 'b', '0166038c:0:1': 'x', '025ed6f4:0:9': 'z' }, 'thumb.jpg': { raw: 'q' } });
  const d = differingTypes(A, B);
  assert.deepEqual([...d.keys()].sort(), ['0166038c', '025ed6f4', 'd84e7fc6', 'raw:thumb.jpg']);
  const j = judgeDiff(d, new Set(['d84e7fc6', 'raw:thumb.jpg']));
  assert.equal(j.ok, false); assert.deepEqual(j.ignored.sort(), ['d84e7fc6', 'raw:thumb.jpg']); assert.equal(j.bad.length, 2);
  assert.equal(judgeDiff(differingTypes(A, A), new Set()).ok, true);
  { // per-fix bracket: an image that appears between the off saves (in E and B) is drift; one only in B fails
    const img = (x: Record<string, string>) => snap({ 'w.nhd': { '0166038c:0:1': 'x', ...x } });
    const a = img({}), e = img({ '00b2d882:1:7000000000000': 'i' });
    const jb = judgeBracket(a, e, img({ '00b2d882:1:7000000000000': 'i' }), new Set());
    assert.equal(jb.ok, true); assert.deepEqual(jb.drift, ['00b2d882']);
    assert.equal(judgeBracket(a, a, img({ '00b2d882:1:7000000000000': 'i' }), new Set()).ok, false, 'only in the fix save: FAIL');
    assert.equal(judgeBracket(a, e, img({ '00b2d882:1:7000000000000': 'j' }), new Set()).ok, false, 'differs from both off saves: FAIL');
  }
  const xe = (t: string) => `<NRaas.ErrorTrap>\n<Content>\n\n${t}\n\nLoaded Assemblies:\n Ts3Fixes\n</Content>`;
  assert.equal(errSig(xe('Destroyed Object Found: Glass 0x1A2B id 42')), errSig(xe('Destroyed Object Found: Glass 0xFFFF id 7')));
  { const b: Census = { lots: ['1','2','3'], objects: ['10','11'], simsHh: ['A B'], simsOther: ['C D'] }, armed = { resets_armed: true, reset_household: 0, reset_other: 2 };
    const st = (cs: Check[], n: string) => cs.find(x => x.name === n)?.status;
    const good = censusChecks(b, { ...b, simsOther: [] }, armed);
    assert.ok(!good.some(x => x.status === 'fail'), 'good load: no FAIL, resets and NPCs only info');
    assert.match(good[0].why, /others 2/);
    assert.equal(st(censusChecks(b, { ...b, lots: ['1','3'] }, armed), 'lost lots'), 'fail', 'lost lot');
    assert.equal(st(censusChecks(b, { ...b, objects: ['10'] }, armed), 'missing objects'), 'fail', 'missing object');
    assert.equal(st(censusChecks(b, { ...b, simsHh: [] }, armed), 'lost household Sims'), 'fail', 'lost household Sim');
    assert.equal(st(censusChecks(b, b, armed), 'Sims reset at load'), 'info', 'a reset is no FAIL');
    assert.equal(st(censusChecks(b, b, { resets_armed: false }), 'Sims reset at load'), 'fail', 'unarmed counter');
    assert.equal(st(censusChecks(b, b, null), 'Sims reset at load'), 'fail', 'no answer');
    assert.deepEqual([undefined, {}, { sim_gone_load_armed: true, sim_gone_load_done: false }, { sim_gone_load_armed: true, sim_gone_load_done: true }].map(simWatchOver), [false, true, false, true], 'saves wait for the load watch to end');
    assert.deepEqual(stableObjects([{ id: '1', type: 'Sofa' }, { id: '2', type: 'CarHatchback' }, { id: '3', type: 'FoodPlate' }]), ['1'], 'moving types left out'); }
  const side = (sigs: string[], hh = ['A:2']) => ({ save: 's', households: hh, files: sigs.map((_, i) => `f${i}`), sigs });
  const book = errSig(xe('ReadBook: no carry state machine')), ours = errSig(xe('NullReferenceException at Ts3Fixes.X'));
  const v = (c: Check[], n: string) => c.find(x => x.name === n)!.status;
  assert.equal(v(compareReload(side([book]), side([book, book])), 'new errors with fixes on'), 'pass');
  assert.equal(v(compareReload(side([book, ours]), side([book])), 'new errors with fixes on'), 'fail');
  assert.equal(v(compareReload(side([]), side([], ['B:1'])), 'ON and OFF households'), 'fail');
  { const born = { ...side([], ['A:2']), expected: ['A:2'] }, later = { ...side([], ['A:2', 'H:1']), expected: ['A:2', 'H:1'] };
    assert.equal(v(compareReload(later, born), 'ON and OFF households'), 'pass', 'born between the saves');
    assert.equal(v(compareReload(later, { ...born, households: [] }), 'ON and OFF households'), 'fail', 'OFF load lost one');
    assert.equal(v(compareReload({ ...later, households: ['A:2'] }, born), 'ON and OFF households'), 'fail', 'ON load lost the new one'); }
  // known EA error (wedding NRE, all-EA stack): ignored and reported; same stack with a ts3fixes frame stays new
  const wedFrames = ['Sims3.Gameplay.Situations.Sims3.Gameplay.Situations.WeddingCeremony:CleanUp', 'Sims3.Gameplay.Autonomy.Sims3.Gameplay.Autonomy.Situation:Exit', 'Sims3.Gameplay.Situations.Sims3.Gameplay.Situations.WeddingCeremony+RouteToWeddingArch:OnRouteFailed', 'ScriptCore.ScriptCore.ScriptProxy:Simulate'];
  const wed = (fr: string[]) => xe(`System.NullReferenceException: A null value was found\n${fr.map((f, i) => `#${i}: 0x00031 callvirt   in ${f} () ()`).join('\n')}`);
  const kn = reloadErrors([wed(wedFrames)]), mod = reloadErrors([wed([...wedFrames.slice(0, 3), 'Ts3Fixes.Ts3Fixes.X:Y', wedFrames[3]])]);
  assert.deepEqual(kn, { sigs: [], known: ['ea-wedding-cleanup-nre'] }); assert.equal(mod.known.length, 0); assert.equal(mod.sigs.length, 1);
  const kc = compareReload({ ...side([book]), known: kn.known }, side([book]));
  assert.equal(v(kc, 'new errors with fixes on'), 'pass'); assert.match(kc.find(x => x.name === 'known EA errors')!.why, /known EA error ea-wedding-cleanup-nre x1 \(ignored\): ON 1, OFF 0/);
  assert.equal(v(compareReload({ ...side([book]), ...mod }, side([book])), 'new errors with fixes on'), 'fail');
  const corr = reloadErrors([xe('-- Correction Logs --\nOut of World Object Found 1: Sims3.Gameplay.Objects.Vehicles.CarHatchback')]);
  assert.deepEqual(corr, { sigs: [], known: ['nraas-errortrap-correction-log'] }, 'ErrorTrap correction report: known, not new');
  assert.ok(sameWorld('NewDowntownWorld', 'newdowntownworld')); assert.ok(!sameWorld('NewDowntownWorld', 'University'));
  assert.ok(!sameWorld(undefined, undefined)); assert.ok(!sameWorld('NewDowntownWorld', undefined));
  { // Dereferencing report without stack frames is a cleanup report, with a stack frame it still counts; a late report is seen
    const deref = '-- Dereferencing --\nPotential Object Found: Sims3.Gameplay.Core.SocialJigOnePerson (ID=0x38b400f517b0bac0, W=False, I=False)\nReference Continue: Sims3.Gameplay.Roles.RolePaparazzi+FollowCelebrity mJig';
    assert.deepEqual(reloadErrors([xe(deref)]), { sigs: [], known: ['nraas-errortrap-correction-log'] }, 'Dereferencing without a stack frame: known');
    assert.equal(reloadErrors([xe(`${deref}\n#0: 0x00031 callvirt   in Ts3Fixes.Ts3Fixes.X:Y () ()`)]).sigs.length, 1, 'Dereferencing with a stack frame still counts');
    let calls = 0; const slept: number[] = [];
    const late = await settledList(() => (++calls >= 3 ? ['a.xml', 'late.xml'] : ['a.xml']), async ms => { slept.push(ms); }, 1000, 3000, 10000);
    assert.deepEqual(late, ['a.xml', 'late.xml'], 'a report landing after the first poll is seen');
    assert.ok(slept.length >= 3 && slept.length <= 10, 'bounded wait');
    assert.deepEqual(await settledList(() => ['x.xml'], async () => {}, 1000, 3000, 10000), ['x.xml']);
    let n = 0; await settledList(() => [`f${n++}`], async () => {}, 1000, 3000, 10000); assert.ok(n <= 12, 'never waits past maxMs on a list that keeps changing');
  }
  const ts = (o: object) => ({ loaded: true, inTravel: true, saving: false, world: 'NewDowntownWorld', household: 'H', ...o });
  assert.match(tripStall(ts({}), 'NewDowntownWorld'), /still in/); // future 2026-10-16
  assert.equal(tripStall(ts({ saving: true }), 'NewDowntownWorld'), ''); // the travel save runs here
  assert.equal(tripStall(ts({ loaded: false }), 'NewDowntownWorld'), ''); // loading screen
  assert.match(tripStall(ts({ world: 'University', household: null }), 'NewDowntownWorld'), /no active household/); // University 2026-10-16
  assert.equal(tripStall(ts({ world: 'University' }), 'NewDowntownWorld'), '');
  assert.match(tripStall(ts({ inTravel: false, household: null, world: 'University' }), 'University'), /no active household/); // trip home 2026-10-18
  assert.equal(tripStall(ts({ inTravel: false, household: null, loaded: false }), 'NewDowntownWorld'), '');
  assert.equal(tripStall(ts({ inTravel: false, world: 'University' }), 'University'), ''); // walking to the van
  const clk = staleClock(120), line = 'loaded true in_travel false world University dest University away true; queue no active household';
  assert.equal(clk(line, 0), ''); assert.equal(clk(line, 60000), ''); assert.equal(clk(line, 120000), '');
  assert.match(clk(line, 130000), /unchanged for 130 s: .*no active household/);
  assert.equal(clk('', 131000), ''); assert.equal(clk(line, 140000), ''); // reset (load, travel save, grace)
  assert.equal(clk(line.replace('false', 'true'), 300000), ''); // a changed line restarts the clock
  const old = '1:00 travel_future direct -> error: Exception: old';
  assert.deepEqual(tripErrors([old], [old, '1:01 auto_dialog #3 -> error: x', '1:02 travel_university -> ok',
    '1:03 travel_future direct -> error: TargetInvocationException: y > inner NullReferenceException: z']), ['1:03 travel_future direct -> error: TargetInvocationException: y > inner NullReferenceException: z']);
  assert.equal(tripErrors([], ['1:04 uni_move_in 12 -> error: E: q']).length, 1);
  assert.throws(() => assertSafeName('Baseline-BP')); assert.throws(() => assertSafeName('MySave')); assertSafeName('Matrix-BP-off-1');
  { const L = '0x08F2B21DABEA34F0', M = '0x6C11001BA64BDAF0', o = (l = L) => `ts3fixes: recloud out lot=${l} objects=4 \n`, i = (l = L) => `ts3fixes: recloud in lot=${l} census=equal \n`;
    const S = (n = 1) => `save: start #${n}, travel 0\n`, run = (log: string, off = 0, end = log.length) => lotsInCheck('s', log, off, end);
    assert.match(run(o() + S()).why, new RegExp(`save #1 started with lot ${L} out`));
    assert.equal(run(o() + S()).status, 'fail');
    const good = run(o() + i() + S()); assert.equal(good.status, 'pass'); assert.ok(good.why.includes(`save #1: ${L} out before it, back in`));
    assert.equal(run(i() + o() + S()).status, 'fail');
    assert.equal(run(o() + `ts3fixes: recloud in-why lot=${L} why=x\n` + S()).status, 'fail', 'in-why is not in');
    const two = run(o() + o(M) + i(M) + S()); assert.equal(two.status, 'fail'); assert.ok(two.why.includes(L) && !two.why.includes(M));
    const first = o() + i() + S(1), log = first + o(M) + S(2);
    assert.equal(run(log, 0, first.length).status, 'pass'); assert.equal(run(first + S(2), first.length).status, 'skip', 'nothing out since the save before'); assert.match(run(log, first.length).why, new RegExp(`save #2 .*${M}`));
    assert.equal(run(o() + i() + S(2), 0, o().length).status, 'fail', 'no start line of its own, a later save has one');
    assert.equal(run(i()).status, 'skip', 'no lot out is no proof'); assert.equal(run(o() + i()).status, 'fail');
    const d = `ts3fixes: recloud in lot=${L} census=differs objects=97/98 \n`, N = '0x0000000000000001', q = 'ts3fixes: recloud: world quit with 1 re-clouded lots (x)\n';
    const one = run(o() + d + S()); assert.equal(one.status, 'fail'); assert.ok(one.why.includes(L) && one.why.includes('census=differs objects=97/98'));
    assert.equal(run(o() + o(M) + o(N) + d + i(M) + i(N) + S()).status, 'fail');
    assert.equal(run(o() + `ts3fixes: recloud in lot=${L} objects=4 \n` + S()).status, 'fail', 'no census');
    assert.equal(run(o() + q + S()).status, 'skip'); assert.equal(run(o() + q + o(M) + S()).status, 'fail'); }
  assert.ok(savedWithoutLine(true, false, true, 0)); assert.ok(savedWithoutLine(true, false, false, 1));
  assert.ok(!savedWithoutLine(false, false, true, 2)); assert.ok(!savedWithoutLine(true, true, true, 0)); assert.ok(!savedWithoutLine(true, undefined, true, 0));
  assert.ok(!savedWithoutLine(true, false, false, 0)); // folder of an earlier attempt, save not started yet
  assert.deepEqual(fixSet(true), ['routeasync', 'discourage']); assert.ok(fixSet(false).includes('cachedreflection') && !fixSet(true).includes('cachedreflection'));
  // apex-save-matrix 2026-10-22: release ini (all three Enabled=0) + cachedreflection compiled before ts3fixes = skips, not fails
  const nl = notLoadedWhy('save flush off (Enabled=0)\r\nsave compress off (Enabled=0)\r\nfootprint index disabled (Enabled=0)\r\n',
    ['PersistedClass.Init: already compiled', 'CachedReflection: not patched, off']);
  assert.deepEqual(nl.broken, []); assert.equal(nl.why.compress, 'save compress off (Enabled=0)');
  assert.deepEqual(notLoadedWhy('compat: stood down for Apex FastCacheCompression: [SaveCompress] not installed (x)\nSKIP save flush: needs the [SaveWrite] hooks (Enabled=1)\nSKIP footprint index: bytes differ\n', []).broken, ['footprint']);
  assert.deepEqual(notLoadedWhy('', ['CachedReflection probe 12 objects: bytes differ']).broken, ['footprint', 'compress', 'flush', 'cachedreflection']);
  { const a = { Tiara: { Hygiene: 68.4, Hunger: 80 }, Bob: { Hunger: 70 } }, b = { Tiara: { Hygiene: 68.4, Hunger: 85 }, Bob: { Hunger: 70 } };
    assert.deepEqual(frozenNeeds(a, b), ['Tiara Hygiene 68.4', 'Bob Hunger 70']);
    assert.deepEqual(frozenNeeds({ Bob: { Hunger: 60 } }, { Bob: { Hunger: 70 } }), []);
    assert.ok(!frozenNeeds(a, { ...b, Tiara: { Hygiene: 70, Hunger: 85 } }).includes('Tiara Hygiene 70')); } // changed value is not frozen
  { const io = (answer: string, members = [{ name: 'Nick Alto' }]): FreeIO => { let t = 0;
      return { now: () => t, sleep: async ms => { t += ms; }, out: () => {}, log: () => '', ag: async (cmd, a: any) => cmd === 'household_where' ? { ok: true, result: { members } }
        : cmd === 'cancel_interactions' ? assert.fail('household or unknown Sim cancelled') : a.args[0] === 'recloud-poll' ? { ok: true, result: answer } : { ok: true, result: 'recloud: begun recloud' } }; };
    const L = 'lot=0x6C11001BA64BDAF0';
    assert.match(await recloudFirst(io(`recloud: recloud out ${L} objects=4 `)), /^recloud-first: PASS /);
    assert.match(await recloudFirst(io(`recloud: recloud out ${L} objects=0 `)), /^FAIL: hollow repro: recloud-first: /, 'an empty lot out is no lot out');
    assert.match(await recloudFirst(io(`recloud: recloud refused ${L}: household`)), /^FAIL: hollow repro: /);
    const tied = `recloud: recloud refused ${L}: a tied Sim routes to the lot: sim=Ann Bo route=near (retry)`;
    for (const m of [[{ name: 'Ann Bo' }], []]) assert.match(await recloudFirst(io(tied, m)), /^FAIL: hollow repro: .*not cancelled/, 'household or unknown scope: hollow, untouched'); }
  { // a household cancel on the pick: the next lot that may go out is asked, the refusal is logged
    let op = ''; const out: string[] = [], ops: string[] = [], P = '0x6C11001BA64BDAF0', Q = '0x6C11001BA64BDAF1';
    const io = (good: string): FreeIO => ({ now: () => 0, sleep: async () => {}, out: l => out.push(l), log: () => `recloud pick lot=${P} `, ag: async (cmd, a: any) => {
      if (cmd === 'list_lots') return { ok: true, result: [P, Q].map(id => ({ id: BigInt(id).toString(), type: 'community:x' })) };
      if (a.args[0] !== 'recloud-poll') { op = a.args[0]; ops.push(op); return { ok: true, result: 'recloud: begun recloud' }; }
      return { ok: true, result: op === good ? `recloud: recloud out lot=${Q} objects=4 ` : 'recloud: REFUSED frozen lot cancelled (household)' }; } });
    assert.match(await recloudFirst(io(`recloud:${Q}`)), /^recloud-first: PASS /); assert.deepEqual(ops, ['recloud', `recloud:${Q}`]); assert.match(out.join(), /refused \(1\): .*household/);
    ops.length = 0; assert.match(await recloudFirst(io('none')), /^FAIL: hollow repro: recloud-first: .*household.*; .*household/); assert.equal(ops.length, 2, 'each lot once'); }
  { // a job still running is waited for past 180 s; one that never ends fails and no other lot is asked
    const io = (doneMs: number, ops: string[]): FreeIO => { let t = 0; return { now: () => t, sleep: async ms => { t += ms; }, out: () => {}, log: () => '', ag: async (_c, a: any) => {
      if (a.args[0] !== 'recloud-poll') { ops.push(a.args[0]); return { ok: true, result: 'recloud: begun recloud' }; }
      return { ok: true, result: t > doneMs ? 'recloud: recloud out lot=0x6C11001BA64BDAF0 objects=179 ' : 'recloud: running recloud' }; } }; };
    const ops: string[] = [];
    assert.match(await recloudFirst(io(200_000, ops)), /^recloud-first: PASS /);
    assert.match(await recloudFirst(io(Infinity, ops)), /^FAIL: recloud-first: job still running after 600 s: /);
    assert.deepEqual(ops, ['recloud', 'recloud']); }
  assert.deepEqual(scriptNotOn(['a', 'b', 'c'], { a: true, b: false }), ['b', 'c']); assert.deepEqual(scriptNotOn(['a'], undefined), ['a']); assert.deepEqual(scriptNotOn(['a'], { a: true }), []);
  { // keepSaves copies the folder where save-diff.ts looks under TS3_USER; a missing save is skipped
    const d = join(tmpdir(), `sm-keep-${process.pid}`), src = join(d, 'src');
    mkdirSync(join(src, 'Matrix-X-off-1.sims3'), { recursive: true }); writeFileSync(join(src, 'Matrix-X-off-1.sims3', 'w.nhd'), 'x');
    keepSaves(['Matrix-X-off-1', 'Matrix-X-none-1'], join(d, 'out'), src);
    assert.equal(readFileSync(join(d, 'out', 'Saves', 'Matrix-X-off-1.sims3', 'w.nhd'), 'utf8'), 'x');
    rmSync(d, { recursive: true, force: true });
  }
  { const L = '0x08F3005501B73BF0', o = (id: string, type = 'Chair') => ({ id, type }), b = [o('1'), o('2', 'Bed'), o('3', 'Plate')];
    const run = (after?: LotObj[], out = false, before: LotObj[] | undefined = b) => lotObjectCheck(L, before, after, out);
    assert.equal(run(b).status, 'pass', 'equal');
    assert.match(run([o('1'), o('3', 'Plate')]).why, /0x08F3005501B73BF0: 1 differences: missing Bed 2$/);
    assert.match(run([...b, o('4', 'Sink')]).why, /extra Sink 4/);
    assert.match(run([...b, o('2', 'Bed')]).why, /doubled Bed 2/);
    assert.equal(run([o('1'), o('2', 'Bed'), o('9', 'Plate'), o('9', 'Plate')]).status, 'pass', 'moving types come, go and double');
    const many = run([...b, ...Array.from({ length: 12 }, (_, i) => o(String(100 + i)))]);
    assert.ok(many.why.includes('12 differences') && many.why.split('extra ').length === 11, 'at most 10 named');
    for (const c of [run(undefined), run([]), run(b, true), run(b, false, []), lotObjectCheck(L, undefined, b)]) { assert.equal(c.status, 'fail'); assert.match(c.why, /^not compared/); }
    assert.equal(lotHex('644859536745118704'), L);
    assert.ok(lotRecloudOut(`recloud in lot=${L} x\nrecloud out lot=${L} objects=4 `, L));
    assert.ok(!lotRecloudOut(`recloud out lot=${L} objects=4 \nrecloud in lot=${L} census=equal `, L)); }
  { const L = '0x08F3005501B73BF0', o = (id: string, type = 'Chair') => ({ id, type }), rock = 'Sims3.Gameplay.Objects.SpaceRock';
    const cl = (n: number, l = L) => `cloudedborn: spawngate cleared ${n} oneshot 0 native-drop=${n} lot=${l} via=recloud kept=0 hh=0 sum=${n}\n`;
    const il = (ids: string, total = ids.split(',').length, round = 1) => `cloudedborn: spawngate ids lot=${L} round=${round} total=${total} ids=${ids}\n`;
    assert.deepEqual(clearedOn(cl(1) + il('2') + cl(1) + il('3', 1, 2) + cl(9, '0x0000000000000001'), L), { sum: 2, via: ['recloud'], ids: ['2', '3'], cut: '' });
    const b = [o('1'), o('2'), o('3'), o('4', rock)], two = clearedOn(cl(2) + il('2,3'), L), run = (after: LotObj[]) => lotObjectCheck(L, b, after, false, two);
    assert.equal(run([b[0], b[3]]).status, 'pass'); assert.match(run([b[0], b[3]]).why, /2 missing accepted: ids logged by spawngate via=recloud/);
    assert.equal(run([b[3]]).status, 'fail', 'one more than listed');
    assert.match(run([b[1], b[3]]).why, /missing Chair 1/, 'same count as listed, an unlisted id gone'); assert.equal(run([b[1], b[3]]).status, 'fail');
    const cut = clearedOn(cl(2) + il('2', 2), L);
    assert.match(lotObjectCheck(L, b, b, false, cut).why, /cleared list cut: round 1 has 1 of 2 ids/); assert.equal(lotObjectCheck(L, b, b, false, cut).status, 'fail');
    assert.match(clearedOn(cl(2), L).cut, /1 clears, 0 id lists/);
    assert.match(clearedOn(cl(2) + il('2', 1), L).cut, /1 ids for 2 cleared/, 'a short list with a matching total=');
    { const rows = [o('1'), o('2', 'X.Gem'), o('9', 'AshPile')], run = (after: LotObj[]) => loadedLotChecks('t', L, rows, after, ['9']).map(c => c.status).join();
      assert.equal(run(rows), 'pass,pass,pass');
      assert.equal(run([rows[0], o('7', 'X.Gem'), rows[2]]), 'pass,pass,pass', 'a new id of the same class');
      assert.equal(run([rows[0], rows[2]]), 'pass,pass,fail', 'a gem lost');
      assert.equal(run([rows[0], rows[1]]), 'fail,fail,pass', 'the AshPile lost'); }
    assert.match(clearedOn('ts3fixes: cloudedborn lines capped at 400\n', L).cut, /capped/);
    assert.equal(lotObjectCheck(L, b, [b[0], b[3]], false, clearedOn(cl(2).replace('via=recloud', 'via=born') + il('8,9'), L)).status, 'fail', 'born clear of other ids');
    assert.match(lotObjectCheck(L, [...b, o('6', 'Seed')], b).why, /1 moving-type objects gone, not judged: Seed 6/);
    assert.match(run([b[0], b[1], b[2]]).why, /missing .*SpaceRock 4/);
    assert.equal(lotObjectCheck(L, [o('1'), o('5', 'X.MetalRock')], [o('1')], false, two).status, 'fail', 'a rock filtered as moving');
    const begun = 'recloud begun recloud\n', commit = `recloud-commit: lot=${L} ms\n`, no = `recloud refused lot=${L}: household\n`, inn = `recloud in lot=${L} census=equal objects=1/1\n`;
    const st = (x: string) => clearOrderCheck(x).status;
    assert.match(clearOrderCheck(begun + cl(1) + commit).why, /inside an attempt: cloudedborn: spawngate cleared 1 /);
    assert.equal(st(begun + cl(1) + no), 'fail'); assert.equal(st(begun + no + cl(1)), 'fail'); assert.equal(st(begun + commit + cl(1) + inn), 'fail');
    assert.equal(st(begun + commit + inn + cl(1)), 'pass'); assert.equal(st(cl(1) + begun + cl(1, '0x0000000000000001') + commit + inn), 'pass'); assert.equal(st(begun + commit + cl(0) + inn), 'pass');
    const p: { lotFail?: string } = {};
    assert.equal(carryLotFail(p, false, run([b[3]]))[0].status, 'fail');
    assert.equal(carryLotFail(p, true)[0].status, 'fail', 'ON fail then OFF pass');
    carryLotFail(p, false, run(b)); assert.deepEqual(carryLotFail(p, true), []); }
  { const L = '0x08F3005501B73BF0', ops: string[] = [];
    const io = (answer: string): FreeIO => ({ now: () => 0, sleep: async () => {}, out: () => {}, log: () => '', ag: async (_c, a: any) => {
      if (a.args[0] !== 'recloud-poll') { ops.push(a.args[0]); return { ok: true, result: 'recloud: begun recloud' }; }
      return { ok: true, result: answer }; } });
    assert.match(await recloudFirst(io(`recloud: recloud out lot=${L} objects=4 `), L), /^recloud-first: PASS /);
    assert.match(await recloudFirst(io(`recloud: REFUSED lot ${L} not found`), L), /^FAIL: .*chosen lot 0x08F3005501B73BF0 not clouded/);
    assert.match(await recloudFirst(io('recloud: recloud out lot=0x0000000000000001 objects=4 '), L), /^FAIL: /, 'another lot');
    assert.deepEqual(ops, Array(3).fill(`recloud:${L}`)); }
  { const L = '0x00000000000000AA', at = { x: 1, y: 0, z: 1 }, o = (id: string, type = 'Chair', pos?: typeof at) => ({ id, type, pos });
    const a = [o('1'), o('2', 'AshPile', at), o('3', 'GemRock', at), o('4', 'MetalRock'), o('5', 'Gem')], seeded = ['2', '3'];
    const v = (b: SeedObj[], was: SeedObj[] = a) => refusedUnchanged(was, b, seeded);
    assert.match(v(a), /^refuse-first: PASS /);
    assert.match(v(a.filter(r => r.id !== '2')), /^FAIL: refuse-first: .*missing AshPile 2/, 'the old behaviour: B lacks the AshPile');
    assert.match(v(a.filter(r => r.id !== '3')), /missing GemRock 3/);
    assert.match(v(a.filter(r => r.id !== '4')), /missing MetalRock 4/);
    assert.match(v(a.filter(r => r.id !== '5')), /^FAIL: refuse-first: .*missing Gem 5/, 'an unseeded moving object is still a loss after a refusal');
    assert.match(v(a, [...a, o('7', 'Seed')]), /missing Seed 7/);
    assert.match(refusedUnchanged(a.map(r => r.id === '5' ? o('5', 'Gem', at) : r), a.filter(r => r.id !== '5'), ['5']), /missing Gem 5/);
    assert.match(v(a.map(r => r.id === '2' ? o('2', 'AshPile', { ...at, x: 2 }) : r)), /moved AshPile 2/);
    assert.match(v([...a, o('9')]), /extra Chair 9/);
    assert.match(v(a, a.filter(r => r.id !== '2')), /hollow repro: .*no AshPile/);
    assert.match(v(a, a.map(r => r.id === '2' ? o('2', 'AshPile') : r)), /hollow repro: .*no position/);
    assert.equal(ashCheck(['2'], [o('1')]).status, 'pass');
    assert.equal(ashCheck(['2'], a).status, 'fail');
    assert.equal(ashCheck([], []).status, 'fail');
    const fake = (p: { seed?: string; poll?: string; hold?: boolean; after?: SeedObj[]; log?: string; saved?: boolean; busy?: number; first?: string[] }) => {
      let saved = false, t = 0, seededNow = false, busy = p.busy ?? 0;
      return refuseFirst({ sleep: async () => {}, now: () => t += 1000, out: () => {}, log: () => p.log ?? '', ag: async (cmd: string, args: any, timeoutS?: number) => {
        if (cmd === 'list_lots') return { result: [{ id: '170' }] };
        if (cmd === 'list_objects') return { result: !seededNow ? [o('1')] : saved && p.after ? p.after : [o('1'), o('2', 'AshPile')] };
        if (cmd === 'object_details') return { result: { position: at } };
        if (cmd !== 'reflect_call') return { ok: true };
        const op = args.args[0];
        if (op === 'seed') { assert.equal(timeoutS, 120); seededNow = true; return { result: p.seed ?? `cloudedborn: spawngate check seed ok lot=${L} spawns=1 oneshot=1 spawner=S` }; }
        if (op === 'recloud-askhold') assert.equal(busy, 0, 'no hold asked while another job runs');
        if (op === 'recloud-poll' && busy) { busy--; return { result: 'recloud: running recloud:0x1 (waits: paused)' }; }
        if (op === 'recloud-askstate') return { result: `recloud: askstate armed=0 state=${p.hold === false ? 'none' : 'holding'}` };
        if (op === 'recloud-poll') return { result: p.poll ?? 'recloud: REFUSED frozen lot cancelled (save)' };
        return { result: (op.startsWith('recloud:') && p.first?.shift()) || 'recloud: begun x' };
      } }, async () => { saved = true; return p.saved ?? true; });
    };
    const flight = `recloud: recloud refused lot=${L}: page-in check in flight`, held = `recloud: recloud refused lot=${L}: objects not started (ensure held)`;
    assert.match((await fake({ first: [flight] })).v, /^refuse-first: PASS /, 'a passing refusal before the hold is asked again');
    assert.match((await fake({ first: [flight, held], hold: false })).v, /hollow repro: .*page-in check in flight \| .*ensure held/, 'every refusal is named');
    let asked = 0;
    const retry = async (fails: number, why = 'cloudedborn: spawngate check seed FAIL no community lot with a spawner that RecloudDecide accepts') => {
      asked = 0; const speeds: string[] = [];
      const r = await refuseFirst({ sleep: async () => {}, now: (() => { let t = 0; return () => t += 1_000_000; })(), out: () => {}, log: () => '', ag: async (cmd: string, args: any) => {
        if (cmd === 'set_speed') speeds.push(args.speed);
        if (cmd === 'list_lots' || cmd === 'list_objects') return { result: [] };
        if (cmd !== 'reflect_call' || args.args[0] !== 'seed') return { result: 'recloud: recloud refused' };
        return { result: ++asked > fails ? `cloudedborn: spawngate check seed ok lot=${L} spawns=1 oneshot=1 spawner=S` : why };
      } }, async () => true);
      return { r, speeds };
    };
    const late = await retry(2); assert.equal(asked, 3); assert.equal(late.r.lot, L); assert.deepEqual(late.speeds.slice(0, 4), ['ultra', 'normal', 'ultra', 'normal']);
    assert.match((await retry(99)).r.v, new RegExp(`hollow repro: .*seed, ${SEED_TRIES} tries: .*no community lot`)); assert.equal(asked, SEED_TRIES);
    await retry(99, 'no answer'); assert.equal(asked, 1, 'a call with no reply is not repeated');
    assert.equal(setupRepro('x', (_f, a) => { assert.deepEqual(a.slice(1), ['run', 'x', '--no-load']); }), '');
    assert.match(setupRepro('x', () => { throw Object.assign(new Error('boom'), { status: 1 }); }), /^FAIL: hollow repro: setup repro x failed \(exit 1\)/);
    const bird: Check = { name: 'clouded lot objects', status: 'fail', why: 'lot x: 1 differences: missing MinorPetBirdLarge 9' };
    assert.equal(knownDiffRow(KNOWN_DIFF_LOT, bird)[0].status, 'info');
    assert.deepEqual(knownDiffRow(L, bird), []);
    assert.deepEqual(knownDiffRow(KNOWN_DIFF_LOT, { ...bird, status: 'pass' }), []);
    const ok = await fake({});
    assert.match(ok.v, /^refuse-first: PASS /);
    assert.deepEqual([ok.lot, ok.ash], [L, ['2']]);
    assert.match((await fake({ busy: 3 })).v, /^refuse-first: PASS /);
    assert.match((await fake({ after: [o('1')] })).v, /^FAIL: refuse-first: .*missing AshPile 2/);
    assert.match((await fake({ seed: 'cloudedborn: spawngate check seed FAIL no community lot' })).v, /hollow repro: .*seed, 1 tries: .*no community lot/);
    assert.match((await fake({ hold: false, poll: `recloud: recloud refused lot=${L}: a role refers to the lot` })).v, /hollow repro: .*before the old clear point/);
    assert.match((await fake({ hold: false, poll: `recloud: recloud out lot=${L} objects=2 ` })).v, /hollow repro: .*before the old clear point/);
    assert.match((await fake({ poll: 'recloud: idle' })).v, /hollow repro: .*no refusal line/);
    // two lots: the seeded one (L) is refused for a task, the AshPile moves to the next one
    const L2 = '0x00000000000000BB';
    const two = async (p: { moved?: string; second?: string; first?: string; bare?: boolean; gone?: boolean; seed?: string; stuck?: boolean }) => {
      const S = p.seed ?? L; let on = S, spawnOn = S, asked = ''; const out: string[] = [];
      const r = await refuseFirst({ sleep: async () => {}, now: (() => { let t = 0; return () => t += 1000; })(), out: l => out.push(l), log: () => '', ag: async (cmd: string, args: any) => {
        if (cmd === 'list_lots') return { result: [{ id: '170' }, { id: '187' }] };
        if (cmd === 'list_objects') { const l = BigInt(args.lot) === BigInt(S) ? S : L2; const gem = l === L2 && !p.bare && !(p.gone && asked) ? [o('3', 'Gem')] : []; return { result: [o('1'), ...gem, ...(l === on && asked ? [o('2', 'AshPile')] : []), ...(p.seed && l === spawnOn && asked ? [o('4', 'Gem')] : [])] }; }
        if (cmd === 'move_object') { if (args.target === '4') { if (p.stuck) return { error: 'no free spot found there' }; spawnOn = L2; } else if (!p.moved) on = L2; return { result: { lot: String(BigInt(p.moved ?? L2)) } }; }
        if (cmd === 'object_details') return { result: { position: at, type: 'T' } };
        if (cmd !== 'reflect_call') return { ok: true };
        const op = args.args[0];
        if (op === 'seed') { asked = 'seed'; return { result: `cloudedborn: spawngate check seed ok lot=${S} spawns=1 oneshot=1 spawner=S` }; }
        if (op.startsWith('recloud:')) { asked = op.slice(8); return { result: asked === S && !p.seed ? p.first ?? `recloud: recloud refused lot=${L}: object X (id 9) runs a script task the save would end` : p.second ?? 'recloud: begun x' }; }
        if (op === 'recloud-askstate') return { result: 'recloud: askstate armed=0 state=holding' };
        return { result: 'recloud: REFUSED frozen lot cancelled (save)' };
      } }, async () => true);
      return { ...r, out: out.join('\n') };
    };
    const next = await two({});
    assert.match(next.v, /^refuse-first: PASS /); assert.deepEqual([next.lot, next.ash], [L2, ['2']]);
    assert.match(next.out, /task object 9 on lot .*"type":"T"/);
    const bare = await two({ bare: true });
    assert.match(bare.v, /hollow repro: .*every lot tried: /, 'a next lot without a spawned object is not tried'); assert.equal(bare.lot, L);
    assert.match((await two({ gone: true })).v, /hollow repro: .*no spawned object on lot /);
    assert.equal(wrongSave({ load_file: 'C:\\Saves\\Matrix-A-refuse-1.sims3' }, 'Matrix-A-refuse-1'), '');
    assert.match(wrongSave({ load_file: 'C:/Saves/Other.sims3' }, 'Matrix-A-refuse-1'), /^loaded Other, expected /);
    for (const none of [undefined, {}, { load_file: null }, { load_file: '', save_name: 'Matrix-A-refuse-1' }]) assert.match(wrongSave(none, 'Matrix-A-refuse-1'), /^hollow repro: .*no load_file/);
    // a lot deferred by the load is brought in before it is listed; one that stays out, or lost its spawns to the born mark, is hollow
    { const A = '0x0000000000000001', ops: string[] = []; let t = 0, comes = true, inn = false, half = false, log = '', list: any = [{ id: 7, type: 'X.Chair' }];
      const io = { now: () => t, sleep: async (ms: number) => { t += ms; }, out: () => {}, log: () => log, ag: async (cmd: string, a: any) => {
        if (cmd === 'set_speed') { ops.push(a.speed); return { ok: true }; }
        if (cmd === 'list_objects') { ops.push('list'); return { ok: true, result: list }; }
        const op = a.args[0].split(':')[0]; ops.push(op);
        if (op === 'recloud-in') { inn = comes; return { ok: true, result: 'recloud: in asked 1 started 1' }; }
        return { ok: true, result: `recloud: instate lot=${A} clouded=${inn || half ? 0 : 1} sliced=1 queued=0 flight=0 queue=0 loading=${half ? 1 : 0} check=none checks=0` }; } };
      assert.deepEqual(await lotRows(io, A, true), { rows: [{ id: '7', type: 'X.Chair' }] });
      assert.deepEqual(ops, ['recloud-instate', 'normal', 'recloud-in', 'recloud-instate', 'pause', 'list']);
      ops.length = 0; await lotRows(io, A, true); assert.deepEqual(ops, ['recloud-instate', 'list'], 'a lot that is in: the game stays paused');
      log = `ts3fixes: spawngate cleared 2 oneshot 1 native-drop=3 lot=${A} via=born kept=0 hh=0 sum=3 \n`;
      assert.match((await lotRows(io, A, true)).hollow!, /^hollow repro: .*cleared 3 spawned objects .*via=born/); assert.ok((await lotRows(io, A, false)).rows);
      log = ''; list = undefined; assert.match((await lotRows(io, A, true)).hollow!, /^hollow repro: .*no list/);
      ops.length = 0; inn = comes = false; assert.match((await lotRows(io, A, true)).hollow!, /^hollow repro: .*did not come in .*clouded=1/); assert.ok(!ops.includes('list'));
      half = true; assert.match((await lotRows(io, A, true)).hollow!, /did not come in .*loading=1/, 'clouded=0 alone is not in'); }
    const known = await two({ seed: KNOWN_DIFF_LOT });
    assert.match(known.v, /^refuse-first: PASS /, 'a seed on the known-difference lot: AshPile and spawn move on'); assert.equal(known.lot, L2);
    assert.match((await two({ seed: KNOWN_DIFF_LOT, stuck: true })).v, /hollow repro: .*every lot tried/, 'a spawn that cannot move: no lot is refused without it');
    assert.match((await two({ moved: L })).v, /hollow repro: .*every lot tried: .*runs a script task/);
    assert.match((await two({ second: `recloud: recloud refused lot=${L2}: home` })).v, /every lot tried: .*script task.* \| .*: home$/);
    const out = await two({ first: `recloud: recloud out lot=${L} objects=2 ` });
    assert.match(out.v, /hollow repro: .*recloud out/); assert.equal(out.lot, L);
    assert.match((await fake({ saved: false })).v, /hollow repro: .*save failed/);
    assert.match((await fake({ log: `spawngate cleared 1 oneshot 0 native-drop=1 lot=${L} via=recloud kept=0 hh=0 sum=1` })).v, /^FAIL: refuse-first: .*without a page-in/); }
  { const game = async (title: string, buttons = ['OK'], at = 'pending_dialogs') => { // --new-game: what gets a click
      let t = 0; const clicks: string[] = [], cmds: string[] = []; let shown = '';
      const e = await newGame('X.world', { now: () => t, sleep: async ms => { t += ms; }, log: () => {}, ag: async (c, a: any) => {
        cmds.push(c);
        if (c === 'load_world') shown = 'load';
        if (c === 'auto_dialog') clicks.push(shown === 'load' ? title : 'Mod Scripts Found');
        if (c === 'dialog_expect') assert.ok(!a.accept && !a.accept_all, 'nothing in the game may accept a dialog');
        if (c === at) return { result: shown !== 'load' ? { open: true, dialog: { text: ['Mod Scripts Found'], buttons: ['OK'] } }
          : { open: !clicks.includes(title), dialog: { text: [title], buttons } } };
        return { result: { controller: true, model_ready: true, live: true, target_active: true } };
      } });
      return { e, clicks, cmds };
    };
    const no = await game('Delete save?');
    assert.equal(no.e, 'unknown dialog "Delete save?" (buttons OK), not answered');
    assert.deepEqual(no.clicks, ['Mod Scripts Found'], 'an unknown dialog gets no click');
    assert.ok(!no.cmds.includes('picker_play'), 'and the job stops there');
    const yes = await game('Check Out Your Smart Phone!');
    assert.equal(yes.e, null);
    assert.deepEqual(yes.clicks, ['Mod Scripts Found', 'Check Out Your Smart Phone!'], 'a listed dialog is clicked once');
    const loading = await game('Loading...', []);
    assert.equal(loading.e, null, 'no buttons: not an unknown dialog');
    assert.deepEqual(loading.clicks, ['Mod Scripts Found'], 'no buttons: nothing to click');
    const stuck = async (ms: number, reply: object) => { let t = 0; return newGame('X.world', { now: () => t, sleep: async d => { t += d; }, log: () => {}, ag: async c => { if (c === 'pending_dialogs') t += ms; return c === 'pending_dialogs' ? reply : { result: {} }; } }); };
    assert.equal(await stuck(0, { ok: false, error: 'timeout' }), 'no main menu (no answer from pending_dialogs: timeout)');
    assert.equal(await stuck(400_000, { ok: true, result: { open: false } }), 'no main menu (late answer: pending_dialogs took 400 s)');
    let t = 0; const seen: string[] = [];
    assert.match((await newGame('X.world', { now: () => t, sleep: async ms => { t += ms; }, log: () => {}, ag: async c => { seen.push(c); return { result: { open: true, dialog: { text: ['Delete save?'], buttons: ['Yes'] } } }; } }))!, /^unknown dialog "Delete save\?"/, 'at the menu too');
    assert.ok(!seen.includes('auto_dialog') && !seen.includes('load_world'), 'unknown menu dialog: no click, no load');
    assert.ok(yes.cmds.indexOf('autopilot') === 0, 'autopilot dialogs off before anything else');
    const src = readFileSync(import.meta.filename, 'utf8');
    assert.ok(!/ag\('autopilot'[^)]*dialogs: true/.test(src), 'no step turns autopilot dialogs back on in a --new-game job');
    assert.match(src, /async function dialogs\(accept = false\) \{ if \(strict\) return newGameDialogs\(\);/, 'late dialogs go through the title check');
    assert.match(src, /if \(newGameBad\) record\(/, 'an unlisted dialog fails the job');
    const late: string[] = [];
    assert.match((await answerListed({ log: () => {}, ag: async c => { late.push(c); return { result: { open: true, dialog: { text: ['Delete save?'], buttons: ['Yes'] } } }; } })).bad, /"Delete save\?"/);
    assert.deepEqual(late, ['pending_dialogs'], 'late unknown dialog: read, not clicked');
    const sent: any[] = [];
    const swap = await answerListed({ log: () => {}, ag: async (c, a) => c === 'pending_dialogs' ? { result: { open: true, dialog: { text: ['Mod Scripts Found'], buttons: ['OK'] } } }
      : (sent.push(a), { result: { open: true, title: 'Delete save?', clicked: '#1 ok (only button)' } }) });
    assert.deepEqual(sent, [{ rules: false }], 'the click never asks to accept');
    assert.match(swap.bad, /^unknown dialog "Delete save\?" replaced "Mod Scripts Found"/, 'a swapped dialog fails the job by name');
    assert.match(readFileSync(join(ROOT, 'mods', 'ts3agent', 'src', 'plugin', 'Handlers', 'ControlHandlers.cs'), 'utf8'), /Register\("pending_dialogs"[\s\S]*d\["text"\] = texts;[\s\S]*d\["buttons"\] = buttons;/, 'the fields newGame reads');
    // the reload case's two loads of a --new-game job (queue.ts): the same title check, every other job as before
    assert.deepEqual(strictArgs(['--cases', 'reload', '--new-game', 'X.world']), ['--strict-dialogs']);
    assert.deepEqual(strictArgs(['--cases', 'reload']), []);
    const q = readFileSync(join(ROOT, 'tools', 'harness', 'queue.ts'), 'utf8'), c = readFileSync(join(ROOT, 'tools', 'harness', 'cycle.ts'), 'utf8');
    assert.match(q, /H\('cycle\.ts'\), '--save', saveFile\(name\), \.\.\.strictArgs\(j\.run\.matrix\)/, 'reload load');
    assert.match(q, /'--reload-check', [^\n]*\.\.\.strictArgs\(j\.run\.matrix\)\]/, 'reload check');
    assert.equal(c.match(/agent\('auto_dialog'/g)!.length, c.match(/(strict \?|else \{|^ {8})[^\n]*agent\('auto_dialog'/gm)!.length, 'no auto_dialog of a strict load skips the title check');
    assert.match(c, /dialogs: !strict \}/, 'autopilot dialogs off in a strict load');
    assert.match(src, /if \(strict\) \{ const r = await answerListed[^\n]*'only listed dialogs'/, 'reload check names a waiting dialog');
  }
  console.log('self-check ok');
  process.exit(0);
}

// ---------------------------------------------------------------- game access

let deadline = Infinity; // per case; every wait checks it
async function get(path: string, timeoutMs = 30000): Promise<any> {
  return (await fetch(`${base}/${path}`, { signal: AbortSignal.timeout(timeoutMs) })).json();
}
async function ag(cmd: string, args?: object, timeoutS = 8): Promise<any> {
  const q = new URLSearchParams({ cmd, timeout: String(timeoutS * 1000) });
  if (args) q.set('args', JSON.stringify(args));
  try { return await get(`agent?${q}`, Math.max(20000, timeoutS * 1000 + 5000)); } catch (e) { return { ok: false, error: String(e) }; }
}
// guard: fail-fast check (game-alive.ts stallGuard or a wait's own), run outside check() so its verdict is not swallowed.
// Default: progress checked every 30 s, two misses fail, instead of only the case timeout (docs/236 #18).
async function until(what: string, limitS: number, check: () => Promise<boolean>, everyMs = 500, guard: () => Promise<string> = stallGuard(what, { port: Number(values.port) })): Promise<number> {
  const t0 = Date.now();
  while (!(await check().catch(() => false))) {
    if (Date.now() - t0 > limitS * 1000) throw new Error(`${what}: not reached within ${limitS} s`);
    if (Date.now() > deadline) throw new Error(`case timeout while waiting for ${what}`);
    const why = await guard?.();
    if (why) throw new Error(why);
    await sleep(everyMs);
  }
  return Date.now() - t0;
}
const logSize = () => existsSync(LOG) ? statSync(LOG).size : 0;
function logFrom(off: number): string {
  if (!existsSync(LOG)) return '';
  const fd = openSync(LOG, 'r'), n = statSync(LOG).size - off;
  try { if (n <= 0) return ''; const b = Buffer.alloc(n); readSync(fd, b, 0, n, off); return b.toString('latin1'); } finally { closeSync(fd); }
}
const NATIVE_KEYS = ['saveCount', 'saveFallbacks', 'compressReady', 'compressMode', 'compressVerify', 'compressJobs', 'compressHits',
  'compressMisses', 'compressMismatches', 'flushReady', 'flushMode', 'flushJobs', 'flushWaits', 'flushFails'];
async function counters() {
  const n = await get('native').catch(() => null);
  const p = (await ag('patches')).result ?? {};
  const fp = await get('nativeexport?name=ts3native_footprintMode').catch(() => null);
  return { native: n ? Object.fromEntries(NATIVE_KEYS.map(k => [k, n[k]])) : null, footprintMode: fp?.value ?? null,
    fastreftable: p.fastreftable ?? null, reftable_converted: p.reftable_converted ?? null, reftable_max_entries: p.reftable_max_entries ?? null,
    reftable_grows: p.reftable_grows ?? null, cachedreflection: p.cachedreflection ?? null, typecache_started: p.typecache_started ?? null,
    typecache_hits: p.typecache_hits ?? null, typecache_stored: p.typecache_stored ?? null };
}
type Counters = Awaited<ReturnType<typeof counters>>;
const delta = (a: Counters, b: Counters, k: string) => (b.native?.[k] ?? 0) - (a.native?.[k] ?? 0);

// ---------------------------------------------------------------- fixes

const FIXES = fixSet(SHIPPED);
const ready: Record<Fix, boolean> = { fastreftable: false, cachedreflection: false, footprint: false, compress: false, flush: false, routeasync: false, discourage: false };
// release mode: [RouteGate] is part of the shipped set but cannot be switched at runtime
const ROUTEGATE_NA: Check[] = SHIPPED ? [{ name: 'routegate', status: 'info', why: 'N/A: no runtime switch, installed on both sides; its gates wait only while an async job runs (none with routeasync 0)' }] : [];
const notReady: Partial<Record<Fix, string>> = {}; // reason when known
const broken = new Set<Fix>(); // not ready although meant to install (notLoadedWhy): fix-on cases fail on these
async function probeReady() {
  const p = await ag('patches');
  ready.fastreftable = p.ok && typeof p.result?.fastreftable === 'boolean' && !!p.result?.applied;
  // the mod's startup probe (byte-identical test serialization with the cache off and on) must have passed
  ready.cachedreflection = p.ok && typeof p.result?.cachedreflection === 'boolean'
    && (p.result?.applied ?? []).some((s: unknown) => /^CachedReflection probe .*: ok$/.test(String(s)));
  // why not: its three patch lines and the probe line from ts3fixes.applied (none = Fixes.Apply stopped before it)
  const cr = (p.result?.applied ?? []).map(String).filter((s: string) => /^(CachedReflection|PersistedClass(DB)?\.|Persist\.)/.test(s));
  notReady.cachedreflection = ready.cachedreflection ? '' : !p.ok ? `patches: ${p.error}` : cr.length ? cr.join('; ').slice(0, 400) : 'no CachedReflection line in ts3fixes.applied';
  // the export exists whenever ts3native loads; only the OK line says the hooks are in (log is rewritten per game start)
  ready.footprint = (await get('nativeexport?name=ts3native_footprintMode').catch(() => null)) != null && /^OK +footprint index/m.test(logFrom(0));
  const n = await get('native').catch(() => null);
  ready.compress = n?.compressReady === 1;
  ready.flush = n?.flushReady === 1;
  const nl = notLoadedWhy(logFrom(0), (p.result?.applied ?? []).map(String));
  for (const f of ['footprint', 'compress', 'flush'] as Fix[]) notReady[f] = ready[f] ? '' : nl.why[f];
  for (const f of nl.broken) if (!ready[f]) broken.add(f);
  if (!ready.fastreftable) { broken.add('fastreftable'); notReady.fastreftable = p.ok ? 'not in ts3fixes patches (shipped on)' : `patches: ${p.error}`; }
  if (vanilla()) { broken.clear(); for (const f of FIXES) notReady[f] = 'N/A: vanilla (TS3_VANILLA=1, no ts3native or ts3fixes)'; } // docs/236: fix arms run as plain saves
  // shipped routing features: installed, and on at start (= the shipped ini turned them on)
  ready.routeasync = n?.asyncReady === 1 && n?.asyncMode === 1;
  ready.discourage = n?.discReady === 1 && n?.discMode === 1;
  notReady.routeasync = ready.routeasync ? '' : `asyncReady ${n?.asyncReady ?? '-'}, asyncMode ${n?.asyncMode ?? '-'} at start (shipped ini: [RouteAsync] Enabled=1 Mode=1, needs [RouteGate] Enabled/Sites/Enforce=1)`;
  notReady.discourage = ready.discourage ? '' : `discReady ${n?.discReady ?? '-'}, discMode ${n?.discMode ?? '-'} at start (shipped ini: [Discourage] Enabled=1)`;
}
const nx = (q: string) => get(`nativeexport?${q}`).catch(() => null);
async function setFix(f: Fix, on: boolean): Promise<boolean | null> {
  if (!ready[f]) return null;
  const v = on ? 1 : 0;
  if (f === 'fastreftable') return (await ag('patches', { fastreftable: on })).result?.fastreftable ?? null;
  if (f === 'cachedreflection') return (await ag('patches', { cachedreflection: on })).result?.cachedreflection ?? null;
  if (f === 'routeasync') { const n = await get(`native?routeasync=${v}`).catch(() => null); return n?.asyncMode == null ? null : n.asyncMode === 1; }
  if (f === 'discourage') { const r = await nx(`name=ts3native_counters&offset=0x1074&value=${v}`); return r ? r.value === 1 : null; }
  const r = f === 'footprint' ? await nx(`name=ts3native_footprintMode&value=${v}`)
    : await nx(`name=ts3native_counters&offset=${f === 'compress' ? '0x150' : '0x180'}&value=${v}`);
  return r ? r.value === 1 : null;
}
async function setFixes(on: Partial<Record<Fix, boolean>>) {
  const got: Record<string, boolean | null> = {};
  for (const f of FIXES) got[f] = await setFix(f, on[f] ?? false);
  return got;
}
const allOn = Object.fromEntries(FIXES.map(f => [f, true])) as Record<Fix, boolean>;

// ---------------------------------------------------------------- saves

type SaveRec = { name: string; ok: boolean; error?: string; wallMs: number; ev?: SaveEv; before: Counters; after: Counters; off: number; end?: number };
let world = '';
function nextName(label: string): string {
  let n = 1;
  while (existsSync(join(SAVES, `Matrix-${world}-${label}-${n}.sims3`))) n++;
  const name = `Matrix-${world}-${label}-${n}`;
  assertSafeName(name);
  return name;
}
// accept: a dialog this step opened itself (trip confirm, PlayFlow venue prompt); else the agent's safe button (docs/236 #3)
// accept also arms the in-game accept-on-match for 60 s (dialog_expect accept:true, ts3agent 413f985: the agent clicks it the frame it opens,
// kDialogRules still apply); older agents ignore accept and leave the dialog to this call (03e2bfe)
// --new-game, or a reload load of such a job: no default accept anywhere
const strict = !!(values['new-game'] || values['strict-dialogs']);
let newGameBad = '';
async function newGameDialogs() { const r = await answerListed({ ag, log }); if (r.bad) throw new Error(newGameBad = r.bad); }
async function dialogs(accept = false) { if (strict) return newGameDialogs(); if (accept) await ag('dialog_expect', { seconds: 60, accept: true }); const d = await ag('auto_dialog', accept ? { accept: true } : {}); if (d.ok && d.result?.open) log(`dialog "${String(d.result.title ?? '').slice(0, 60)}" -> ${d.result.clicked}`); }
async function pause() { await ag('set_speed', { speed: 'pause' }); }

// label: new save Matrix-<world>-<label>-<n>; overwrite: that existing Matrix-* name again. Always by name: a nameless
// save goes to the game's current file, which may still be the save you loaded.
async function save(label: string, o: { overwrite?: string; keepSpeed?: boolean; flushWait?: boolean } = {}): Promise<SaveRec> {
  const name = o.overwrite ?? nextName(label);
  assertSafeName(name);
  if (!o.keepSpeed) await pause();
  await dialogs();
  const before = await counters(), off = logSize(), t0 = Date.now();
  let r: any;
  try {
    await until('save accepted', 30, async () => {
      r = await ag('save_game', { name });
      return r.ok || !/in progress|cannot save|dialog/.test(String(r.error)); // previous save still finishing: retry
    }, 250);
  } catch { /* still refused after 30 s: reported below with the game's last answer */ }
  if (!r.ok) { log(`save ${name}: refused: ${r.error}`); return { name, ok: false, error: String(r.error), wallMs: 0, before, after: before, off }; }
  let ev: SaveEv | undefined, fileDone = false;
  const lineless = vanilla() || /^save write disabled/m.test(logFrom(0)); // [SaveWrite] Enabled=0 or vanilla (no ts3native): no `save:` line will come
  try {
    // fail fast: the agent answers, no save in progress and no save line in ts3native.log, twice ~30 s apart = the save
    // never ran (the heartbeat moves while paused, so only this sees it); the 600 s limit stays for slow saves
    let idle = 0, idleAt = Date.now() + GUARD_MS, seenBusy = false;
    await until(`save ${name}`, 600, async () => {
      ev = parseLog(logFrom(off))[0];
      const gs = await ag('game_state');
      if (gs.result?.save_in_progress === true) seenBusy = true;
      if (!ev && Date.now() >= idleAt) { idleAt = Date.now() + GUARD_MS; idle = gs.ok && gs.result?.save_in_progress === false ? idle + 1 : 0; }
      if (lineless) return fileDone = savedWithoutLine(newestMtime(dirOf(name)) >= t0 - 2000, gs.result?.save_in_progress, seenBusy, idle);
      return !!ev && gs.result?.save_in_progress === false;
    }, 500, async () => idle >= 2 ? `save ${name}: not in progress and no save line in ts3native.log for ~${2 * GUARD_MS / 1000} s (fail-fast guard)` : '');
    if (ev && ev.deferred > 0 && o.flushWait !== false)
      await until(`save flush ${name}`, 60, async () => !!(ev = parseLog(logFrom(off))[0])?.flush).catch(() => {});
  } catch (e) { log(`save ${name}: ${e}`); }
  const wallMs = Date.now() - t0, after = await counters();
  log(`saved ${name}: ${ev ? `result ${ev.result} travel ${ev.travel} total ${ev.totalMs} ms, backup ${ev.backup}, flush ${ev.flush ? `${ev.flush.fails} fails` : ev.deferred ? 'pending' : 'none'}` : fileDone ? 'save folder written, no save line ([SaveWrite] off), result not logged' : 'NO save line in ts3native.log'} (${(wallMs / 1000).toFixed(1)} s)`);
  return { name, ok: ev ? ev.result === 0 : fileDone, ev, wallMs, before, after, off, end: logSize() };
}

// checks every save gets; strict also fails fallbacks (backup copied by the game, footprint index not used)
// per save: every lot that went out is back in before the save starts. An end-of-job count of page-ins cannot say that: a Sim
// going home brings the lot back early. log: the whole ts3native.log; off..end: this save's own part of it.
export function lotsInCheck(save: string, log: string, off: number, end: number): Check {
  const name = `${save} lots in at save`, ev = /recloud (out|in) lot=(0x[0-9A-F]{16}) ([^\r\n]*)/g;
  const starts = [...log.matchAll(/^save: start #(\d+)/gm)], mine = starts.filter(m => m.index >= off && m.index < end);
  if (!mine.length) return /recloud out lot=0x[0-9A-F]{16} /.test(log)
    ? { name, status: 'fail', why: 'a lot was put out, but this save has no `save: start #` line: not provable' } : { name, status: 'skip', why: 'no lot was ever out: not proof of a page-in' };
  const bad: string[] = [], seen: string[] = [];
  let proof = false;   // a save with no lot out before it proves nothing: skip, never pass
  for (const m of mine) {
    const before = log.slice(0, m.index), since = starts.filter(x => x.index < m.index).at(-1)?.index ?? 0;
    const quit = Math.max(0, before.lastIndexOf('recloud: world quit with '));   // the quit world's lots are gone
    const last = new Map([...before.slice(quit).matchAll(ev)].map(x => [x[2], x]));
    const out = [...last].filter(([, x]) => x[1] === 'out').map(([lot]) => lot);
    if (out.length) bad.push(`save #${m[1]} started with lot ${out.join(', ')} out`);
    for (const [lot, x] of last) if (x[1] === 'in' && !/(^| )census=equal( |$)/.test(x[3])) bad.push(`save #${m[1]}: lot ${lot} page-in census not equal: ${x[0].trim()}`);
    const back = new Set([...before.slice(Math.max(since, quit)).matchAll(ev)].filter(x => x[1] === 'out').map(x => x[2]));
    proof ||= back.size > 0;
    seen.push(`save #${m[1]}: ${back.size ? `${[...back].join(', ')} out before it, back in` : 'no lot out since the save before'}`);
  }
  return bad.length ? { name, status: 'fail', why: bad.join('; ') } : { name, status: proof ? 'pass' : 'skip', why: seen.join('; ') };
}
function saveChecks(s: SaveRec, strict = false): Check[] {
  const c: Check[] = [];
  const ev = s.ev;
  c.push({ name: `${s.name} result 0`, status: s.ok ? 'pass' : 'fail', why: s.error ?? (ev ? `result ${ev.result}` : s.ok ? (vanilla() ? 'save folder written, agent save_in_progress went false (vanilla: no ts3native save line, no result code)' : 'save folder written; [SaveWrite] off, so no save line and no result code') : 'no save line in ts3native.log') });
  // vanilla (docs/236): compress, flush, footprint and the save fallback counters are ts3native's; N/A, never PASS
  if (vanilla()) { c.push({ name: `${s.name} compress/flush/footprint/fallback checks`, status: 'skip', why: 'N/A: vanilla (no ts3native log or counters)' }); return c; }
  c.push(lotsInCheck(s.name, logFrom(0), s.off, s.end ?? logSize()), clearOrderCheck(logFrom(0)));
  const cm = delta(s.before, s.after, 'compressMismatches') + (ev?.compressMismatches ?? 0) + (ev?.mismatchLines ?? 0);
  c.push({ name: `${s.name} compress mismatches`, status: cm ? 'fail' : 'pass', why: `counter +${delta(s.before, s.after, 'compressMismatches')}, log ${ev?.compressMismatches ?? '-'} / ${ev?.mismatchLines ?? 0} lines` });
  const ff = delta(s.before, s.after, 'flushFails') + (ev?.flush?.fails ?? 0);
  c.push({ name: `${s.name} flush fails`, status: ff ? 'fail' : ev?.deferred && !ev.flush ? 'fail' : 'pass',
    why: ev?.deferred && !ev.flush ? `${ev.deferred} flushes deferred, no flush line within 60 s` : `counter +${delta(s.before, s.after, 'flushFails')}, log ${ev?.flush?.fails ?? '-'}` });
  if (ev?.footprint) c.push({ name: `${s.name} footprint verify`, status: ev.footprint.verify === 'mismatches' ? 'fail' : 'pass', why: `verify ${ev.footprint.verify}${ev.footprint.mismatches ? ' ' + ev.footprint.mismatches : ''}` });
  const fb = (ev?.footprint?.fallbacks ?? 0), sf = delta(s.before, s.after, 'saveFallbacks');
  c.push({ name: `${s.name} fallbacks`, status: fb || sf || ev?.backup === 'fallback' ? (strict ? 'fail' : 'info') : 'pass', why: `footprint ${fb}, save backup ${ev?.backup ?? '-'} (counter +${sf})` });
  return c;
}

const dirOf = (n: string) => join(SAVES, `${n}.sims3`);
// an overwrite rewrites files in place: the folder's own mtime may not move, so the newest file counts too
const newestMtime = (d: string) => existsSync(d) ? Math.max(statSync(d).mtimeMs, ...readdirSync(d).map(f => statSync(join(d, f)).mtimeMs)) : 0;
function snapshot(dir: string): Snap {
  const out: Snap = new Map();
  for (const f of readdirSync(dir)) {
    const pkg = readFileSync(join(dir, f)), m = new Map<string, string>();
    if (pkg.toString('latin1', 0, 4) !== 'DBPF') m.set('raw', createHash('sha1').update(pkg).digest('hex'));
    else for (const e of readIndex(pkg)) { // same resource keys and decompression as save-diff.ts
      const raw = pkg.subarray(e.offset, e.offset + e.fileSize);
      const hex = (n: number) => n.toString(16).padStart(8, '0');
      m.set(`${hex(e.type)}:${hex(e.group)}:${e.inst.toString(16).padStart(16, '0')}`, createHash('sha1').update(e.compressed === 0xffff ? refpack(raw) : raw).digest('hex'));
    }
    out.set(f, m);
  }
  return out;
}
const fileHashes = (dir: string) => existsSync(dir) ? Object.fromEntries(readdirSync(dir).sort().map(f => [f, createHash('sha1').update(readFileSync(join(dir, f))).digest('hex')])) : null;

// a failed identical keeps its save folders (the next job's cleanup deletes Matrix-*): TS3_USER=<dest> node tools/harness/save-diff.ts A B
export function keepSaves(names: string[], dest: string, saves = SAVES): void {
  for (const n of names) if (existsSync(join(saves, `${n}.sims3`))) cpSync(join(saves, `${n}.sims3`), join(dest, 'Saves', `${n}.sims3`), { recursive: true });
}

let unstable: Set<string> | null = null;
const snaps = new Map<string, Snap>(); // per-fix compares one off save four times
const snap = (n: string) => snaps.get(n) ?? snaps.set(n, snapshot(dirOf(n))).get(n)!;
function diffCheck(a: SaveRec, b: SaveRec, what: string, e?: SaveRec): Check {
  if (!a.ok || !b.ok || (e && !e.ok)) return { name: `${what} identical`, status: 'fail', why: 'a save failed, nothing to compare' };
  const j = e ? judgeBracket(snap(a.name), snap(e.name), snap(b.name), unstable ?? new Set()) : { ...judgeDiff(differingTypes(snap(a.name), snap(b.name)), unstable ?? new Set()), drift: [] as string[] };
  return { name: `${what} identical`, status: j.ok ? 'pass' : 'fail',
    why: `${j.ok ? 'all stable resources identical' : 'differs: ' + j.bad.join('; ')}${j.ignored.length ? `; ignored (unstable in control): ${j.ignored.join(', ')}` : ''}${j.drift.length ? `; ignored (same in the closing off save): ${j.drift.join(', ')}` : ''}` };
}
function missingCheck(fixes: Record<string, boolean | null>, want: Fix[]): Check[] {
  const miss = want.filter(f => fixes[f] !== true);
  const why = miss.filter(f => notReady[f]).map(f => `; ${f}: ${notReady[f]}`).join('');
  return miss.length ? [{ name: 'fixes switched on', status: 'fail', why: `not available or did not switch: ${miss.join(', ')} (check ts3native.ini Enabled=1 and ts3fixes)${why}` }] : [];
}
// fix-on cases switch only the fixes this build and ini installed: a fix not in this game by config (ini Enabled=0,
// Apex stand-down, ts3fixes probe/compile refusal) is dropped with a skip line naming why (2026-10-20/22 identical FAILs
// were only that); one that is available and does not switch, or was meant to install and did not (`broken`), still
// fails. strict (release mode, --fixes shipped): every shipped routing feature must switch.
function availableCheck(fixes: Record<string, boolean | null>, strict = SHIPPED): Check[] {
  const off = FIXES.filter(f => !strict && !ready[f] && !broken.has(f));
  return [...missingCheck(fixes, FIXES.filter(f => !off.includes(f))),
    ...(off.length ? [{ name: 'fixes skipped (not in this build/ini)', status: 'skip' as const, why: off.map(f => `${f}${notReady[f] ? ` (${notReady[f]})` : ''}`).join(', ') }] : [])];
}

// ---------------------------------------------------------------- cases

type Result = { fixes: Record<string, unknown>; saves: SaveRec[]; checks: Check[]; pending?: boolean };
type Case = { id: string; desc: string; optIn?: boolean; timeoutS?: number; run: () => Promise<Result> };

// one line a minute while a trip is pending, so a stalled trip shows where it stopped (2026-10-16 bp-future-travel-2:
// 20 min with no arrival and nothing in the log to tell "never left" from "never arrived")
let lastTrip = 0;
async function queueNow(): Promise<string> {
  const q = await ag('queues').catch(() => null);
  return q?.ok ? q.result.map((i: any) => `${i.sim}:${i.name ?? i.type}`).join(', ') || 'empty' : q?.error ?? '?';
}
// what the game shows when a trip leg fails: the interaction that replaced the trip, the destination it still holds
async function tripContext(): Promise<string> {
  const ts = await ag('travel_state').catch(() => null), t = ts?.ok ? ts.result : {};
  const gs = await ag('game_state').catch(() => null);
  return `world ${t.world} dest ${t.destination} in_travel ${t.in_travel} household ${t.household ?? '-'} state ${gs?.result?.sub_state ?? '?'}; queue ${await queueNow()}; travel_state ${ts?.ok ? JSON.stringify(t) : ts?.error ?? '?'}`;
}
async function statusLine(): Promise<string> {
  const st = await get('agentstatus', 5000).catch(() => null);
  const ts = await ag('travel_state').catch(() => null), t = ts?.ok ? ts.result : {};
  return `loaded ${st?.worldLoaded} in_travel ${t.in_travel} world ${t.world} dest ${t.destination} away ${t.away}; queue ${await queueNow()}`;
}
async function tripStatus(): Promise<void> {
  if (Date.now() - lastTrip < 60000) return;
  lastTrip = Date.now();
  log(`trip status: ${await statusLine()}`);
}

// every shown need of every household Sim to max, then check the six core needs (occult/pet motives have other ranges)
// end every household Sim's current and queued actions (wakes a sleeping Sim); set_motive also maxes every need and
// lists the household's Sims by full name
async function cancelAll(): Promise<string[]> {
  const mo = await ag('set_motive', { sim: 'household' });
  if (!mo.ok) throw new Error(`set_motive household: ${mo.error}`);
  for (const sim of Object.keys(mo.result)) {
    const c = await ag('cancel_interactions', { sim });
    if (!c.ok) log(`cancel_interactions ${sim}: ${c.error}`);
  }
  return Object.keys(mo.result);
}

// Autonomy off for the travellers until arrival. The agent tracks what it switched off (AppDomain data) and takes back only
// that; restoreAutonomy runs after arrival, on every trip failure and at exit, so no Sim stays disabled.
let autonomyOff = false;
async function restoreAutonomy(always = false): Promise<void> {
  if (!autonomyOff && !always) return;
  const r = await ag('autonomy', { enabled: true });
  if (!r.ok) { log(`autonomy restore: ${r.error}`); return; } // world loading or an older agent: the next restore retries
  if (r.result.changed.length || r.result.tracked.length) log(`autonomy back on: ${r.result.changed.join(', ') || '-'}${r.result.tracked.length ? `; still off (not in this world): ${r.result.tracked.join(', ')}` : ''}`);
  autonomyOff = r.result.tracked.length > 0;
}

// Clean-repro order before a trip (Rodney 2026-10-16, option A): paused, end every household Sim's actions and max needs;
// ~3 s at normal speed so the cancels finish (they run on the Sims' ticks); pause; autonomy off for the travellers (who:
// agent sim arg) and a second cancel for what autonomy queued in those 3 s. The caller queues the trip, then unpauses.
async function prepTrip(who: string): Promise<void> {
  await pause();
  const sims = await cancelAll();
  await ag('set_speed', { speed: 'normal' });
  await sleep(3000);
  await pause();
  const au = await ag('autonomy', { sim: who, enabled: false });
  if (!au.ok) throw new Error(`autonomy off (${who}): ${au.error}`);
  autonomyOff = true;
  await cancelAll();
  log(`actions ended: ${sims.join(', ')}; autonomy off: ${au.result.changed.join(', ') || '(already off)'}`);
}

export function lowNeeds(r: Record<string, Record<string, number>>): string[] {
  return Object.entries(r).flatMap(([sim, m]) => Object.entries(m).filter(([k, v]) => CORE_NEEDS.includes(k) && v < 90).map(([k, v]) => `${sim} ${k} ${v}`));
}

// low needs ("sim Motive value", as lowNeeds prints) whose value is identical in both set_motive results: frozen motives (Motive.SetValue ignores writes)
export function frozenNeeds(a: Record<string, Record<string, number>>, b: Record<string, Record<string, number>>): string[] {
  return lowNeeds(b).filter(s => { const [sim, k] = s.split(' '); return a[sim]?.[k] === b[sim]?.[k]; });
}

async function maxNeeds(): Promise<void> {
  const setAll = async () => {
    const mo = await ag('set_motive', { sim: 'household' });
    if (!mo.ok) throw new Error(`set_motive household: ${mo.error}`);
    const r = mo.result as Record<string, Record<string, number>>;
    return { mo, low: lowNeeds(r) };
  };
  let { mo, low } = await setAll();
  if (low.length) { // a motive frozen by a cancelled interaction (pool Hygiene pause) ignores set_motive while paused: tick once, retry
    log(`needs low (${low.join(', ')}): one normal-speed tick, then set again`);
    const first = mo.result as Record<string, Record<string, number>>;
    await ag('set_speed', { speed: 'normal' }); await sleep(2000); await pause();
    ({ mo, low } = await setAll());
    const frozen = frozenNeeds(first, mo.result as Record<string, Record<string, number>>);
    for (const f of low.filter(l => frozen.includes(l))) log(`WARN need frozen (value unchanged across both set_motive attempts), trip proceeds: ${f}`);
    low = low.filter(l => !frozen.includes(l));
  }
  if (low.length) throw new Error(`needs not at max before the trip: ${low.join(', ')}`);
  log(`needs at max: ${Object.keys(mo.result).join(', ')}`);
}

// travel saves seen during the current trip leg, logged as they appear (kept when the leg fails later)
let tripEvs: SaveEv[] = [];
function watchTravelSaves(off: number): boolean {
  const evs = parseLog(logFrom(off)).filter(e => e.travel.startsWith('1/'));
  for (const e of evs.slice(tripEvs.length)) log(`travel save seen: result ${e.result} travel ${e.travel} total ${e.totalMs} ms, backup ${e.backup}`);
  const fresh = evs.length > tripEvs.length;
  tripEvs = evs;
  return fresh; // a finished travel save is progress
}

// Trip work that runs on a game task (direct trips, the University enrolment, uni_move_in) reports its exception only
// in the agent's async_log ("<time> <label> -> error: <type: message > inner ...> | stack: ..."), docs/77 §4.1.
export function tripErrors(before: string[], now: string[]): string[] {
  const seen = new Set(before);
  return now.filter(e => !seen.has(e) && /\b(travel_\w+|uni_move_in)\b.* -> error/.test(e));
}
async function asyncLog(): Promise<string[]> {
  const r = await ag('async_log');
  return r.ok && Array.isArray(r.result) ? r.result : [];
}

// who: the travellers for the autonomy switch (agent sim arg: active | household)
async function enterWorld(cmd: string, args: object, from: string, who: string): Promise<{ world: string; travelEvs: SaveEv[] }> {
  const off = logSize();
  tripEvs = []; travelSaveSeen = false;
  const before = await asyncLog();
  try { return await enterWorldInner(cmd, args, from, who, off, before); }
  catch (e) {
    // the game-task exception is the cause; the wait that noticed it only says "dropped" or "no progress"
    const errs = tripErrors(before, await asyncLog());
    const msg = String(e).replace(/^Error: /, '');
    const why = errs.length && !msg.includes(errs[0]) ? `${msg}; async_log: ${errs.join(' || ')}` : msg;
    // the game's own state at the failure, so a verdict names what replaced the trip (2026-10-16 runs: "trip aborted" alone)
    throw new Error(`${why}; at failure: ${await tripContext()}`);
  }
  finally { await restoreAutonomy(); } // after arrival, and on every failure (no-op when nothing is tracked)
}
async function enterWorldInner(cmd: string, args: object, from: string, who: string, off: number, before: string[]): Promise<{ world: string; travelEvs: SaveEv[] }> {
  // A tired Sim drops a queued trip for "Sleep Until Fully Rested" (2026-10-16 university and future runs): every
  // household need at max before the trip, checked. Test-only cheat; the trip's travel saves are what is under test.
  await prepTrip(who);
  await maxNeeds();
  const r = await ag(cmd, args);
  if (!r.ok) throw new Error(`${cmd}: ${r.error}`);
  log(`${cmd} ${JSON.stringify(r.result)}`);
  // the agent answers queued:false when the trip cannot start (e.g. time portal not active): fail now, not after 20 min
  if (r.result?.queued === false) throw new Error(`${cmd}: trip not queued (${JSON.stringify(r.result)})`);
  // the trip is a queued interaction: it never starts while the clock is paused (save() pauses; 2026-10-15 IP run)
  await ag('set_speed', { speed: 'fast' });
  // Fail fast (Rodney 2026-10-16): every 30 s check the trip is still alive; two misses in a row (~1 min) end the case
  // instead of the 15/20 min waits. `until` swallows errors from its check, so a dead trip is flagged and thrown after.
  let n = 0, w = '', dead = '', misses = 0;
  const tripQueued = async (): Promise<boolean | null> => {
    const q = await ag('queues');
    return q.ok ? q.result.some((i: any) => /travel|moving ?van|portal/i.test(`${i.type} ${i.name}`)) : null;
  };
  // `from` must be a travel_state world name: undefined (a failed read) would make the left check pass at once
  if (!from) throw new Error(`${cmd}: start world unknown (travel_state failed before the trip)`);
  // no-progress clock (tripStall), shared by both waits: in_travel without a world switch or an arrival for STALL_S fails
  let stallSince = 0, inTravelSeen = false;
  const stale = staleClock();
  // second rule (staleClock): every ~10 s compare the status line; reset wherever stallSince is reset for progress
  const staleNow = async (): Promise<string> => n % 10 === 0 ? stale(Date.now() < uniGrace ? '' : await statusLine(), Date.now()) : '';
  const gameTaskError = (now: string[]): string => {
    const errs = tripErrors(before, now);
    return errs.length ? `${cmd} failed on its game task: ${errs.join(' || ')}` : '';
  };
  // University arrival (docs/77 §2.1): the game waits in the play-flow lot picker; uni_move_in moves the household into a
  // dorm. The fly-through and the move-in mini load count as progress for the stall rule (grace 300 s / 180 s).
  const uni = cmd === 'travel_university';
  let moveIn = '', uniGrace = 0;
  const uniMoveIn = async (t: any): Promise<string> => {
    if (moveIn !== 'started' && (await ag('game_state')).result?.sub_state === 'PlayFlowState') {
      await dialogs(true); // the required-venue prompt PlayFlow may open
      const m = await ag('uni_move_in');
      if (!m.ok) return `uni_move_in: ${m.error}`;
      if (m.result.started || m.result.started_before) {
        moveIn = 'started'; uniGrace = Date.now() + 180000;
        log(`uni_move_in: ${m.result.household ?? ''} -> ${m.result.lot_name ?? '(started before)'} lot ${m.result.lot ?? '-'}`);
      } else if (m.result.waiting) {
        uniGrace ||= Date.now() + 300000;
        if (m.result.waiting !== moveIn) log(`uni_move_in waiting: ${m.result.waiting} (${t.world})`);
        moveIn = m.result.waiting;
      }
    }
    if (Date.now() < uniGrace) stallSince = 0;
    return '';
  };
  const stalled = async (loaded: boolean, t: any): Promise<string> => {
    const saving = !!t && t.in_travel === true && (await ag('game_state')).result?.save_in_progress === true;
    if (saving) travelSaveSeen = true;
    const why = t ? tripStall({ loaded, inTravel: t.in_travel === true, world: t.world, household: t.household, saving }, from) : '';
    if (!why) { stallSince = 0; return ''; }
    stallSince ||= Date.now();
    return Date.now() - stallSince > STALL_S * 1000 ? `no progress: ${why} for ${STALL_S} s (loaded, no save running)` : '';
  };
  let leftBy = '';
  // left = the start world unloaded or another world answers; in_travel alone is not enough (2026-10-16 future: in_travel
  // set, Bridgeport never unloaded): the stall rule covers that phase
  await ag('dialog_expect', { seconds: 60, accept: true }); // the trip confirm: the agent accepts it, the autopilot must not cancel it first
  await until(`left ${from}`, 900, async () => {
    if (++n % 3 === 0) await dialogs(true); // trip confirm
    if (n % 5 === 0 && (dead = gameTaskError(await asyncLog()))) return true;
    if (n % 60 === 0) await maxNeeds().catch(e => log(String(e))); // keep needs full while the Sim walks to the trip
    await tripStatus();
    if (watchTravelSaves(off)) { stallSince = 0; stale('', Date.now()); }
    if ((await get('agentstatus', 5000)).worldLoaded === false) { leftBy = 'world unloaded'; return true; }
    const ts = await ag('travel_state');
    if (ts.ok && !sameWorld(ts.result.world, from)) { leftBy = `world ${ts.result.world}`; return true; }
    if (ts.ok && ts.result.in_travel === true && !inTravelSeen) { inTravelSeen = true; log(`in_travel set, still in ${from}`); }
    if ((dead = await stalled(true, ts.ok ? ts.result : null))) return true;
    if ((dead = await staleNow())) return true;
    if (n % 30 === 0 && !(ts.ok && ts.result.in_travel)) { // a trip in progress has left the queue
      misses = (await tripQueued()) === false ? misses + 1 : 0;
      if (misses >= 2) { dead = `trip dropped: no travel interaction in the household queue and no world switch for ~1 min (still in ${from}; direct trips: see async_log)`; return true; }
    }
    return false;
  }, 1000);
  if (dead) throw new Error(dead);
  log(`left ${from}: ${leftBy}`); // which signal ended the wait (2026-10-16 future run: passed within ~30 s, cause not logged)
  misses = 0;
  await ag('dialog_expect', { seconds: 60, accept: true });
  await until('arrived in live mode', 1200, async () => {
    await tripStatus();
    if (watchTravelSaves(off)) { stallSince = 0; stale('', Date.now()); }
    if ((await get('agentstatus', 5000)).worldLoaded !== true) { misses = 0; stallSince = 0; stale('', Date.now()); return false; }
    if (++n % 10 === 0) await dialogs(true);
    if (n % 5 === 0 && (dead = gameTaskError(await asyncLog()))) return true;
    const ts = await ag('travel_state');
    if (uni && ts.ok && ts.result.in_travel && sameWorld(ts.result.world, 'University') && (dead = await uniMoveIn(ts.result))) return true;
    if ((dead = await stalled(true, ts.ok ? ts.result : null))) return true;
    if ((dead = await staleNow())) return true;
    if (!ts.ok || ts.result.in_travel) { misses = 0; return false; }
    if (sameWorld(ts.result.world, from)) { // loaded, not travelling, still the start world: the switch was called off
      if (n % 30 === 0 && ++misses >= 2) { dead = `trip aborted: back in live mode in ${from} for ~1 min without travelling`; return true; }
      return false;
    }
    w = ts.result.world;
    // arrival = live mode with an active household (University: after uni_move_in)
    return (await ag('game_state')).result?.sub_state === 'LiveModeState' && !!ts.result.household;
  }, 1000, stallGuard('trip world load', { port: Number(values.port) })); // loading screen: process, probe and some counter moving
  if (dead) throw new Error(dead);
  log(`arrived in ${w}`);
  watchTravelSaves(off); // final read: the flush line of the last travel save may have come since
  return { world: w, travelEvs: tripEvs };
}
// vanilla: no `save: ... travel 1/1` line; the agent's save_in_progress seen during in_travel (stalled(), polled every ~1 s) is the only signal
let travelSaveSeen = false;
function travelSaveChecks(what: string, evs: SaveEv[]): Check[] {
  if (vanilla()) return [{ name: `${what} travel save`, status: travelSaveSeen ? 'pass' : 'skip',
    why: travelSaveSeen ? 'agent game_state save_in_progress true while in_travel (vanilla: no ts3native result line, so no result code)' : 'N/A: vanilla, save_in_progress not seen true during the leg (polled ~1 s; the leg itself is judged by the world switches)' }];
  if (!evs.length) return [{ name: `${what} travel save`, status: 'fail', why: 'no `save: ... travel 1/1` line during the trip' }];
  return evs.map((e, i) => ({ name: `${what} travel save ${i + 1}`, status: e.result === 0 && !(e.flush?.fails) && !e.compressMismatches && !e.mismatchLines && e.footprint?.verify !== 'mismatches' ? 'pass' : 'fail',
    why: `result ${e.result} travel ${e.travel} total ${e.totalMs} ms, flush fails ${e.flush?.fails ?? '-'}, compress mismatches ${e.compressMismatches ?? '-'}` }));
}
async function householdsNow() {
  const h = (await ag('list_households')).result ?? [];
  return { households: h.map((x: any) => `${x.name}:${x.members}`).sort(), sims_in_world: (await ag('travel_state')).result?.sims_in_world ?? null };
}

function printReload(name: string, flag: string) {
  const s = strict ? ' --strict-dialogs' : '';
  console.log(`\nreload: run these yourself (restart closes the game):\n  node tools/harness/cycle.ts --restart\n  python tools/probe/ts3probe.py serve --launch\n  node tools/harness/cycle.ts --save ${name}.sims3${s}\n  node tools/harness/save-matrix.ts --reload-check${flag}${s}\n`);
}

const CASES: Case[] = [
  { id: 'control', desc: 'two saves with all fixes off; the resource types that differ are naturally unstable in this world (identical/per-fix ignore exactly those)', run: async () => {
    const fixes = await setFixes({});
    const a = await save('off'), b = await save('off');
    const checks = [...saveChecks(a), ...saveChecks(b)];
    if (a.ok && b.ok) {
      const d = differingTypes(snapshot(dirOf(a.name)), snapshot(dirOf(b.name)));
      unstable = new Set(d.keys());
      checks.push({ name: 'unstable types', status: 'info', why: unstable.size ? [...d].map(([t, w]) => `${t} (${w.slice(0, 120)})`).join('; ') : 'none' });
      if (!unstable.has('d84e7fc6')) checks.push({ name: 'known per-save type d84e7fc6', status: 'info', why: 'did not differ in this world' });
    } else checks.push({ name: 'unstable types', status: 'fail', why: 'control saves failed; identical/per-fix cannot run' });
    return { fixes, saves: [a, b], checks };
  } },
  { id: 'identical', desc: 'paused: save all fixes off, then all on; every stable resource byte-identical after decompression', run: async () => {
    await setFixes({});
    const a = await save('off');
    const fixes = await setFixes(allOn);
    const b = await save('on');
    const diff = diffCheck(a, b, 'off vs on'), checks = [...availableCheck(fixes), ...ROUTEGATE_NA, ...saveChecks(a), ...saveChecks(b), diff];
    const saves = [a, b];
    // a failure gets a closing off save: equal to the on save = the state moved by itself, equal to the first off save = the fixes did it
    if (diff.status === 'fail' && a.ok && b.ok) {
      await setFixes({});
      const e = await save('off');
      saves.push(e); checks.push(...saveChecks(e));
      const dest = join(OUT, 'kept', String(Date.now()));
      keepSaves(saves.map(x => x.name), dest);
      const vs = (x: SaveRec) => [...differingTypes(snap(x.name), snap(e.name)).keys()].join(', ') || 'none';
      checks.push({ name: 'identical evidence', status: 'info', why: `${e.ok ? `closing off save differs from the on save in: ${vs(b)}; from the first off save in: ${vs(a)}` : 'closing off save failed'}; saves kept in ${dest}` });
    }
    return { fixes, saves, checks };
  } },
  { id: 'per-fix', desc: 'each fix alone on vs all off (an off save before and after), identical check: a type fails only if the fix save differs from both off saves; names the fix that changes a save', run: async () => {
    await setFixes({});
    const a = await save('pf-off');
    const saves = [a], checks = [...ROUTEGATE_NA, ...saveChecks(a)], fixes: Record<string, unknown> = {};
    for (const f of FIXES) {
      const got = await setFixes({ [f]: true });
      fixes[f] = got[f];
      if (got[f] !== true) { checks.push({ name: `${f} alone`, status: SHIPPED || ready[f] || broken.has(f) ? 'fail' : 'skip', why: `fix not available or did not switch: ${notReady[f] || 'no reason logged'}` }); continue; }
      saves.push(await save(`pf-${f}`));
    }
    await setFixes({});
    const e = await save('pf-off');  // closing off save: a type that changed in both off saves is the world's drift, not the fix
    checks.push(...saveChecks(e));
    for (const b of saves.slice(1)) checks.push(...saveChecks(b), diffCheck(a, b, `${b.name.replace(/^.*-pf-|-\d+$/g, '')} alone vs off`, e));
    saves.push(e);
    return { fixes, saves, checks };
  } },
  { id: 'overwrite', desc: 'fixes on: new save, then save over it twice; result 0, .backup equals the previous save byte for byte, no mismatches/fails/fallbacks', run: async () => {
    const fixes = await setFixes(allOn);
    const s1 = await save('ow');
    const saves = [s1], checks = [...availableCheck(fixes), ...saveChecks(s1, true)];
    let prev = fileHashes(dirOf(s1.name));
    for (let i = 2; i <= 3; i++) {
      const s = await save('ow', { overwrite: s1.name });
      saves.push(s); checks.push(...saveChecks(s, true));
      const bak = fileHashes(`${dirOf(s.name)}.backup`);
      const same = !!bak && !!prev && JSON.stringify(bak) === JSON.stringify(prev);
      const why = !bak ? `${s.name}.sims3.backup missing` : same ? `${Object.keys(bak).length} files equal the previous save`
        : `differs: ${Object.keys({ ...bak, ...prev }).filter(f => bak[f] !== prev?.[f]).join(', ')}`;
      checks.push({ name: `overwrite ${i - 1} backup = previous save`, status: same ? 'pass' : 'fail', why });
      prev = fileHashes(dirOf(s.name));
    }
    return { fixes, saves, checks };
  } },
  { id: 'back-to-back', desc: 'fixes on: second save right after the first returns (flush worker wait path); result 0 both, no fails', run: async () => {
    const fixes = await setFixes(allOn);
    const a = await save('b2b', { flushWait: false }), b = await save('b2b');
    a.ev = parseLog(logFrom(a.off))[0] ?? a.ev; // the first save's flush line came while the second waited
    const fw = delta(a.before, b.after, 'flushWaits');
    return { fixes, saves: [a, b], checks: [...availableCheck(fixes), ...saveChecks(a), ...saveChecks(b),
      { name: 'flush waits', status: vanilla() ? 'skip' : 'info', why: vanilla() ? 'N/A: vanilla (no ts3native counters)' : `+${fw} (0 means the worker had finished before the second save)` }] };
  } },
  { id: 'unpaused', desc: 'fixes on: save while the game runs at speed 3 (normal player behaviour)', run: async () => {
    const fixes = await setFixes(allOn);
    await ag('set_speed', { speed: 'ultra' });
    await sleep(5000);
    const sp = (await ag('time')).result?.speed;
    const s = await save('run', { keepSpeed: true });
    await pause();
    return { fixes, saves: [s], checks: [...availableCheck(fixes), { name: 'running at save', status: sp === 'Triple' ? 'pass' : 'fail', why: `speed ${sp}` }, ...saveChecks(s)] };
  } },
  { id: 'build-mode', desc: 'fixes on: save in build mode (agent build_mode)', run: async () => {
    const fixes = await setFixes(allOn);
    await pause();
    const r = await ag('build_mode', { on: true });
    if (!r.ok) return { fixes, saves: [], checks: [{ name: 'enter build mode', status: 'fail', why: String(r.error) }] };
    let st = '';
    await until('build mode', 120, async () => /Build/.test(st = (await ag('game_state')).result?.sub_state ?? ''));
    let s: SaveRec;
    try { s = await save('build', { keepSpeed: true }); }
    finally {
      await ag('build_mode', { on: false });
      await until('live mode', 120, async () => { await dialogs(); return (await ag('game_state')).result?.sub_state === 'LiveModeState'; });
    }
    // the game itself refuses saves in build mode (CanSaveGame false): nothing of ours to test there
    if (!s.ok && /cannot save/.test(s.error ?? ''))
      return { fixes, saves: [s], checks: [{ name: 'save in build mode', status: 'skip', why: `game refuses: ${s.error}` }] };
    return { fixes, saves: [s], checks: [...availableCheck(fixes), { name: 'in build mode at save', status: 'pass', why: st }, ...saveChecks(s)] };
  } },
  { id: 'verify-counters', desc: 'fixes on with compress Verify (+0x154, runtime) on: game compressor runs too, mismatches 0; footprint verify if the ini has it', run: async () => {
    const fixes = await setFixes(allOn);
    const checks = availableCheck(fixes);
    const vOk = ready.compress && (!SHIPPED || fix0.native?.compressMode === 1); // release mode: only when shipped on
    const prev = vOk ? (await nx('name=ts3native_counters&offset=0x154'))?.value : null;
    if (vOk) await nx('name=ts3native_counters&offset=0x154&value=1');
    const s = await save('verify');
    if (prev === 0 || prev === 1) await nx(`name=ts3native_counters&offset=0x154&value=${prev}`);
    checks.push(...saveChecks(s));
    // 0.10.1: parallel compression has no batch path in a real save (records compress on close, docs/15 Phase 10), so the
    // compress line only measures; verify has nothing to compare unless a batch ran
    checks.push(vOk && s.ev?.compressMismatches !== undefined ? { name: 'compress verify ran', status: s.ev.compressMismatches === 0 && !s.ev.mismatchLines ? 'pass' : 'fail', why: `log mismatches ${s.ev.compressMismatches}` }
      : { name: 'compress verify ran', status: 'skip', why: vOk ? 'no batched compression in a save (measurement only)' : SHIPPED && ready.compress ? 'save compress off as shipped' : 'save compress not loaded' });
    const fv = s.ev?.footprint?.verify;
    checks.push(fv === 'ok' ? { name: 'footprint verify ran', status: 'pass', why: 'verify ok' }
      : fv === 'mismatches' ? { name: 'footprint verify ran', status: 'fail', why: `${s.ev!.footprint!.mismatches} mismatches` }
      : { name: 'footprint verify ran', status: 'skip', why: 'verify off: set [FootprintIndex] Verify=1 in ts3native.ini (read at game start only)' });
    return { fixes, saves: [s], checks };
  } },
  { id: 'reload', desc: 'paused: save all off, then all on; load each (two restarts): households match, 60 s at speed 3, game alive; FAIL only on ScriptErrors with ON that OFF does not have', run: async () => {
    await setFixes({});
    const a = await save('reload-off');
    // the OFF load is judged against the world at the OFF save: the re-cloud below runs the game (a household born there is no loss)
    // --refuse-first: the seeded lot by id too, so the OFF load is compared with it
    const off = { save: a.name, expected: (await householdsNow()), census: await takeCensus(ag), ...(values['refuse-first'] ? { objects: (await takeLotCensus(ag))[LOT!] } : {}) };
    const fixes = await setFixes(allOn);
    // the save before paged the re-clouded lot in: put one out again, or this save holds no clouded lot
    let cloud: { lot: string; objects?: LotObj[]; cleared?: Cleared; ash?: string[] } | undefined, from = 0;
    if (values['recloud-first']) {
      from = logSize();
      const lots = await takeLotCensus(ag); // the save before left every lot in
      const v = await putOut(); log(v); if (!v.startsWith('recloud-first: PASS')) throw new Error(v);
      const lot = /recloud out lot=(0x[0-9A-F]{16}) /.exec(v)![1];
      cloud = { lot, objects: lots[lot] };
    }
    const s = await save('reload-on');
    if (cloud) cloud.cleared = clearedOn(logFrom(from).slice(0, (s.end ?? logSize()) - from), cloud.lot);
    if (cloud && values['refuse-first']) {
      cloud.ash = seededAsh;
      if (!cloud.cleared!.sum) throw new Error(`hollow repro: refuse-first: the successful re-cloud of ${cloud.lot} cleared 0 objects`);
    }
    const exp = await householdsNow();
    writeFileSync(PENDING, JSON.stringify({ world, save: s.name, t: Date.now(), expected: exp, census: await takeCensus(ag), cloud, on: { save: s.name }, off }, null, 1));
    printReload(s.name, '');
    return { fixes, saves: [a, s], checks: [...availableCheck(fixes), ...ROUTEGATE_NA, ...saveChecks(a), ...saveChecks(s)], pending: true };
  } },
  { id: 'travel', optIn: true, timeoutS: 3600, desc: 'fixes on: vacation (travel save), save in the vacation world, travel home (travel save), save at home', run: async () => {
    const fixes = values.stay ? {} : await setFixes(allOn); // --stay: the trip is a means, fixes as the job's ini set them
    // the travel saves go to the game's current file; the loaded save may still be it, so never travel from a Baseline-*
    const start = String(st.result.save_name ?? '');
    if (/^baseline-/i.test(start)) return { fixes, saves: [], checks: [{ name: 'start save', status: 'fail', why: `${start} is a Baseline-* save: the travel saves could overwrite it; load a copy (e.g. a Matrix-* save) first` }] };
    const startDir = join(SAVES, `${start.replace(/.sims3$/, '')}.sims3`), startM = existsSync(startDir) ? statSync(startDir).mtimeMs : 0;
    const s0 = await save('travel-start'); // save-as: makes a Matrix-* save the current one
    // only fixes this game has: a fix its startup probe refused (cachedreflection, 2026-10-16) is listed, not failed
    const checks = [...(values.stay ? [] : availableCheck(fixes, false)), ...saveChecks(s0)];
    if (!s0.ok) return { fixes, saves: [s0], checks };
    const home = (await ag('travel_state')).result?.world;
    await ag('autopilot', { enabled: true, speed: 'none', dialogs: !strict });
    // --to university | future use their own trip actions (same save function, different data); anything else is a vacation world.
    // Default the real queued trip (moving van / portal Travel) after prepTrip; --direct skips the interaction (agent direct: true)
    const uni = values.to === 'university', fut = values.to === 'future', direct = !!values.direct && (uni || fut);
    const trip = uni ? ['travel_university', { days: 2, direct }] as const
      : fut ? ['travel_future', { prepare: true, direct }] as const : ['travel_vacation', { world: values.to, days: values.stay ? 5 : 2 }] as const;
    const route = direct ? 'direct (no interaction)' : uni ? 'queued moving van' : fut ? 'queued portal Travel' : 'queued car on the world lot';
    log(`trip route: ${trip[0]} ${route}`);
    checks.push({ name: 'trip route', status: 'info', why: `${trip[0]}: ${route}` });
    const saves = [s0];
    let leg = 'trip out';
    // --mem-marks: a failed mark or GC fails the case (the samples are the point of the run)
    const mark = async (tag: string) => { const r = await ag('mem_mark', { tag }); if (!r.ok || !r.result?.accepted) throw new Error(`mem_mark ${tag}: ${r.error ?? 'not accepted ([MemDiag] / [UserDiag] off?)'}`); };
    // at normal speed: each GC round sleeps 2 sim ticks for the finalizer drain; save() leaves the game paused
    const memGc = async () => {
      await ag('set_speed', { speed: 'normal' });
      const r = await ag('mem_gc', { rounds: 2 });
      if (!r.ok) throw new Error(`mem_gc: ${r.error}`);
      let g: any;
      await until('mem_gc done', 60, async () => (g = await ag('mem_gc', { result: true })).result?.done === true, 3000);
      await pause();
      if (g.result.error) throw new Error(`mem_gc: ${g.result.error}`);
    };
    try {
      if (values['mem-marks']) { leg = 'mem baseline'; await mark('base'); await memGc(); }
      for (let t = 1; t <= TRIPS; t++) {
        const nth = TRIPS > 1 ? ` ${t}` : '';
        leg = `trip out${nth}`;
        // autonomy off for the travellers only: University / future take the active Sim alone, a vacation the household
        // trip 2+ to a vacation world: the game refuses Sims back from a vacation ("still recovering", WentToLocation buff);
        // clear_recovery drops that buff (STRESS shortcut, not a player flow; alloc-sites 2026-10-26 trip 2 failed on it)
        const again = (t > 1 || values['clear-recovery']) && trip[0] === 'travel_vacation';
        if (again && (t === 2 || (t === 1 && values['clear-recovery']))) checks.push({ name: 'vacation cooldown', status: 'info', why: 'trips 2+ clear the WentToLocation buff (stress shortcut)' });
        const out = await enterWorld(trip[0], again ? { ...trip[1], clear_recovery: true } : trip[1], home, uni || fut ? 'active' : 'household');
        checks.push(...travelSaveChecks(leg, out.travelEvs));
        if (values.stay) { checks.push({ name: 'stay', status: 'info', why: `staying in ${out.world} (--stay)` }); return { fixes, saves, checks }; }
        if (values['mem-marks']) await mark('away');
        const s1 = await save('travel-away'); saves.push(s1); checks.push(...saveChecks(s1));
        leg = `trip back${nth}`;
        // away, the household is the travellers; --direct future also returns without the portal interaction (agent direct: true)
        const back = await enterWorld('travel_home', fut && direct ? { direct } : {}, out.world, 'household');
        checks.push(...travelSaveChecks(leg, back.travelEvs), { name: `back home${nth}`, status: sameWorld(back.world, home) ? 'pass' : 'fail', why: `${back.world} (home ${home})` });
        if (values['mem-marks']) await mark('home');
        const s2 = await save('travel-home'); saves.push(s2); checks.push(...saveChecks(s2));
        if (values['mem-marks']) { leg = `mem gc${nth}`; await memGc(); } // gc-before / gc-after marks (agent)
      }
    } catch (e) {
      // keep the travel saves seen before the failure (they are the evidence; ts3native.log goes with the next game start)
      if (tripEvs.length) checks.push(...travelSaveChecks(`${leg} (before the failure)`, tripEvs));
      checks.push({ name: leg, status: 'fail', why: String(e) });
      return { fixes, saves, checks };
    }
    const nowM = existsSync(startDir) ? statSync(startDir).mtimeMs : 0;
    checks.push({ name: 'travel saves target', status: 'info', why: nowM === startM ? `${start} untouched (travel saves went to the Matrix save)` : `${start} was rewritten by the travel saves (its .backup has the previous version)` });
    return { fixes, saves, checks };
  } },
];

if (values.list) {
  for (const c of CASES) console.log(`${c.id.padEnd(16)}${c.optIn ? '(--travel) ' : ''}${c.desc}`);
  process.exit(0);
}

// ---------------------------------------------------------------- run

mkdirSync(OUT, { recursive: true }); mkdirSync(RES, { recursive: true });
const jsonl = join(OUT, `${date}.jsonl`), md = join(RES, `${date}-save-matrix.md`);
let build = '';
try { build = execFileSync('git', ['-C', ROOT, 'rev-parse', '--short', 'HEAD'], { windowsHide: true }).toString().trim() + (execFileSync('git', ['-C', ROOT, 'status', '--porcelain', '-uno'], { windowsHide: true }).toString().trim() ? '+dirty' : ''); } catch { build = '?'; }
const rows: { id: string; pass: boolean; pending?: boolean; failed: string[] }[] = [];
const mdRows: string[] = [];
function record(c: { id: string; desc: string }, r: Result | null, err: string | null, before: Counters | null, after: Counters | null) {
  const checks = r?.checks ?? [];
  if (err) checks.push({ name: 'case ran', status: 'fail', why: err });
  const failed = checks.filter(x => x.status === 'fail').map(x => `${x.name}: ${x.why}`);
  const pass = !failed.length && !r?.pending;
  rows.push({ id: c.id, pass, pending: r?.pending, failed });
  appendFileSync(jsonl, JSON.stringify({ time: new Date().toISOString(), world, build, case: c.id, desc: c.desc, pass, pending: !!r?.pending, fixes: r?.fixes ?? null,
    saves: (r?.saves ?? []).map(s => ({ name: s.name, ok: s.ok, error: s.error, wallMs: s.wallMs, ev: s.ev })), counters: { before, after }, checks }) + '\n');
  const saves = r?.saves ?? [];
  mdRows.push(`| ${stamp()} | ${c.id} | ${r?.pending ? 'pending' : pass ? 'PASS' : '**FAIL**'} | ${saves.map(s => s.name).join(', ')} | ${saves.map(s => s.ev?.totalMs ?? '-').join(', ')} | ${(failed.length ? failed : checks.filter(x => x.status !== 'pass').map(x => `${x.status} ${x.name}: ${x.why}`)).join('<br>').replace(/\|/g, '/').slice(0, 900) || 'all checks pass'} |`);
  log(`${c.id}: ${r?.pending ? 'PENDING (reload commands above)' : pass ? 'PASS' : 'FAIL'}${failed.length ? '\n    ' + failed.join('\n    ') : ''}`);
}
function writeMd(title: string) {
  const head = existsSync(md) ? '' : `# Save matrix ${date}\n\nTool: \`tools/harness/save-matrix.ts\` (docs/TESTING.md). Times UTC. Save ms = ts3native \`save:\` total per save.\n`;
  const n = rows.filter(r => !r.pending).length, p = rows.filter(r => r.pass).length, f = rows.filter(r => !r.pass && !r.pending);
  const summary = `${n} cases, ${p} passed, ${f.length} failed${f.length ? ` (${f.map(r => r.id).join(', ')})` : ''}${rows.some(r => r.pending) ? `, pending: ${rows.filter(r => r.pending).map(r => r.id).join(', ')}` : ''}`;
  appendFileSync(md, `${head}\n## ${title}\n\n| time | case | result | saves | save ms | failed checks / notes |\n|---|---|---|---|---|---|\n${mdRows.join('\n')}\n\n${summary}\n`);
  log(`summary: ${summary}`);
  log(`results: ${jsonl}, ${md}`);
  return f.length;
}

const { watchGame } = await import('./game-alive.ts');
if (values['new-game']) {
  const e = await newGame(values['new-game'], { ag, sleep, now: Date.now, log });
  if (e) { console.error(`new-game: ${e}`); process.exit(2); }
}
if (values['setup-repro']) { const why = setupRepro(values['setup-repro']); if (why) { console.log(why); process.exit(1); } }
const st = await ag('game_state');
if (!st.ok || !st.result?.in_world) { console.error(`not in a world: ${JSON.stringify(st)}`); process.exit(2); }
world = String((await ag('travel_state')).result?.world ?? 'World').replace(/[^A-Za-z0-9]/g, '');
if (!vanilla() && !existsSync(LOG)) { console.error(`no ts3native.log at ${LOG} (set TS3_BIN)`); process.exit(2); }

if (values['reload-check']) {
  await pause(); // Insects can leave between the load and the lot list
  const p = existsSync(PENDING) ? JSON.parse(readFileSync(PENDING, 'utf8')) : null;
  if (!p) { console.error(`no ${PENDING}: run case reload first`); process.exit(2); }
  const alive = watchGame(() => { record({ id: 'reload', desc: 'reload check' }, null, 'game died', null, null); writeMd(`${new Date().toISOString().slice(0, 16)} ${world} reload check, build ${build}`); });
  const side = values.off ? 'off' : 'on', other = values.off ? 'on' : 'off';
  p.on ??= { save: p.save }; // pending file from before the OFF save existed
  const target: string = p[side]?.save;
  if (!target) { console.error(`no ${side} save in ${PENDING}: run case reload again`); process.exit(2); }
  const checks: Check[] = [];
  // save_name stays null after load_save until the first save; load_file is the loaded path
  const name = st.result.save_name ?? String(st.result.load_file ?? '').split(/[\\/]/).pop()?.replace(/\.sims3$/, '');
  checks.push({ name: 'loaded the reload save', status: name === target ? 'pass' : 'fail', why: `loaded ${name}, expected ${target}` });
  const now = await householdsNow();
  const at = { expected: p[side]?.expected ?? p.expected, census: p[side]?.census ?? p.census }; // the world when this side's save was written
  const miss = at.expected.households.filter((h: string) => !now.households.includes(h)), extra = now.households.filter((h: string) => !at.expected.households.includes(h));
  checks.push({ name: 'households and members', status: miss.length || extra.length ? 'fail' : 'pass', why: miss.length || extra.length ? `missing ${miss.join(', ') || '-'}; new ${extra.join(', ') || '-'}` : `${now.households.length} households match` });
  checks.push({ name: 'sims in world', status: 'info', why: `${at.expected.sims_in_world} before save, ${now.sims_in_world} after load (NPCs come and go)` });
  { const c = (await ag('save_census')).result; // right after the load, before the 60 s play
    if (at.census) checks.push(...censusChecks(at.census, await takeCensus(ag, at.census.lot), c)); else checks.push({ name: 'reload census', status: 'fail', why: 'pending file has no census (saved by an older tool): run case reload again' }); }
  let lotCheck: Check | undefined;
  const loadIo = { ag, sleep, now: Date.now, out: (l: string) => log(l), log: () => logFrom(0) }; // the log starts anew with this game
  if (!values.off) {
    if (!p.cloud) lotCheck = { name: 'clouded lot objects', status: 'skip', why: 'not compared: the reload case ran without --recloud-first, no lot put out' };
    else {
      const { rows: after, hollow } = await lotRows(loadIo, p.cloud.lot, false);
      lotCheck = hollow ? { name: 'clouded lot objects', status: 'fail', why: hollow } : lotObjectCheck(p.cloud.lot, p.cloud.objects, after, lotRecloudOut(logFrom(Math.max(0, logSize() - (1 << 24))), p.cloud.lot), p.cloud.cleared);
      checks.push(...knownDiffRow(p.cloud.lot, lotCheck));
      lotCheck.why += '; on this load a lost Insect, Gem, Fish or Seed is not judged (they come and go in play)';
      if (p.cloud.ash && after) checks.push(ashCheck(p.cloud.ash, after));
    }
  }
  if (values.off && p.off.objects) {
    const { rows: after, hollow } = await lotRows(loadIo, p.cloud.lot, true);
    checks.push(...hollow ? [{ name: 'clouded lot objects (OFF load)', status: 'fail' as const, why: hollow }] : loadedLotChecks('OFF load', p.cloud.lot, p.off.objects, after, p.cloud.ash ?? []));
  }
  checks.push(...carryLotFail(p, !!values.off, lotCheck), clearOrderCheck(logFrom(0)));
  writeFileSync(PENDING, JSON.stringify(p, null, 1)); // now: a game that dies in the 60 s play keeps the fail
  const before = await counters();
  log('running 60 s at speed 3');
  await ag('autopilot', { enabled: true, speed: 'ultra', dialogs: !strict });
  await sleep(60000);
  const t = (await ag('time')).result;
  await ag('autopilot', { enabled: false }); await pause();
  if (strict) { const r = await answerListed({ ag, log }); checks.push({ name: 'only listed dialogs', status: r.bad ? 'fail' : 'pass', why: r.bad || 'no unknown dialog open' }); }
  checks.push({ name: 'sim clock runs', status: t?.minutes_total ? 'pass' : 'fail', why: t ? `day ${t.day_number} ${t.clock}` : 'time: no answer' });
  // files since the save, minus those the other load already counted (both loads come after the save)
  const errs = await settledList(() => readdirSync(USER_DIR).filter(f => /^ScriptError_.*\.xml$/i.test(f) && statSync(join(USER_DIR, f)).mtimeMs > p.t && !(p[other]?.files ?? []).includes(f)).sort());
  checks.push({ name: `ScriptError files (${side.toUpperCase()})`, status: 'info', why: errs.length ? errs.join(', ') : `none since the save at ${new Date(p.t).toISOString().slice(11, 19)}` });
  await alive.check();
  checks.push({ name: 'game alive', status: (await ag('game_state')).ok ? 'pass' : 'fail', why: 'agent answers' });
  p[side] = { ...p[side], save: target, expected: at.expected.households, households: now.households, files: errs, ...reloadErrors(errs.map(f => readFileSync(join(USER_DIR, f), 'utf8'))) };
  writeFileSync(PENDING, JSON.stringify(p, null, 1));
  const done = !!p[other]?.sigs;
  if (done) checks.push(...compareReload(p.on, p.off));
  else if (p[other]?.save) printReload(p[other].save, values.off ? '' : ' --off');
  record({ id: 'reload', desc: `reload check of ${target}` }, { fixes: {}, saves: [], checks, pending: !done }, null, before, await counters());
  process.exit(writeMd(`${new Date().toISOString().slice(0, 16)} ${world} reload check of ${target} (${side.toUpperCase()}), build ${build}`) ? 1 : 0);
}

let want = values.cases ? values.cases.split(',').map(s => s.trim()) : CASES.filter(c => !c.optIn || values.travel).map(c => c.id);
if (values.travel && !want.includes('travel')) want.push('travel');
const unknown = want.filter(id => !CASES.some(c => c.id === id));
if (unknown.length) { console.error(`unknown cases: ${unknown.join(', ')} (--list)`); process.exit(2); }
if (want.some(id => id === 'identical' || id === 'per-fix') && !want.includes('control')) want = ['control', ...want]; // learns the unstable types
want = CASES.map(c => c.id).filter(id => want.includes(id)); // fixed order: control first, travel last

await probeReady();
const SCRIPT_ON = values['script-on']!.split(',').filter(Boolean);
const scriptOn = async (when: string, set: boolean) => {
  if (!SCRIPT_ON.length) return;
  const off = scriptNotOn(SCRIPT_ON, (await ag('patches', set ? Object.fromEntries(SCRIPT_ON.map(n => [n, true])) : undefined)).result);
  log(`script switches ${when}: ${off.length ? `NOT ON: ${off.join(', ')}` : `${SCRIPT_ON.join(', ')} on`}`);
  if (off.length) process.exit(1);
};
await scriptOn('at start', true);
const ap0 = (await ag('autopilot')).result, speed0 = (await ag('time')).result?.speed, fix0 = await counters();
if (SHIPPED) log(`release mode (--fixes shipped): save fixes as shipped, not switched: fastreftable ${fix0.fastreftable}, cachedreflection ${fix0.cachedreflection}, footprint mode ${fix0.footprintMode}, compress mode ${fix0.native?.compressMode ?? '-'}, flush mode ${fix0.native?.flushMode ?? '-'}; switched: ${FIXES.join(', ')}; routegate: no runtime switch (on in both sides)`);
log(`${world}, save ${st.result.save_name}, build ${build}; fixes ${values.fixes}; available: ${FIXES.map(f => `${f} ${ready[f] ? 'yes' : 'NO'}`).join(', ')}; speed ${speed0}`);
for (const [f, why] of Object.entries(notReady)) if (why) log(`${f} not available: ${why}`);
log(`cases: ${want.join(', ')}`);
// a killed earlier run (queue timeout) can leave Sims with autonomy off in this game: take back what the agent tracked
await restoreAutonomy(true);
await until('sim_gone_load watch over', 120, async () => simWatchOver((await ag('sim_gone_load')).result));
// autopilot clears dialogs (a modal blocks save_game) but must not hold a speed
await ag('autopilot', { enabled: true, speed: 'none', dialogs: !strict });
async function putOut(): Promise<string> {
  await ag('set_speed', { speed: 'normal' }); // the visits that refuse it end and their Sims route away only while the clock runs
  return recloudFirst({ ag, sleep, now: Date.now, out: l => log(l), log: () => logFrom(Math.max(0, logSize() - (1 << 24))) }, LOT);
}
let seededAsh: string[] = [];
if (values['refuse-first']) {
  const from = logSize();
  deadline = Date.now() + 1_800_000; // seed retries (720 s), the hold (600 s), the refusing save
  let refuseName = '';
  const p = await refuseFirst({ ag, sleep, now: Date.now, out: l => log(l), log: () => logFrom(from) }, async () => { const r = await save('refuse'); refuseName = r.name; return r.ok; });
  deadline = Infinity;
  log(p.v);
  let ok = p.v.startsWith('refuse-first: PASS');
  // the save that cancelled the clouding is loaded and compared by id with the lot as it is now
  if (ok) {
    await pause();
    const rows = async (): Promise<LotObj[]> => ((await ag('list_objects', { lot: String(BigInt(p.lot)), limit: 100000, include_sims: false })).result ?? []).map((o: any) => ({ id: String(o.id), type: String(o.type) }));
    const before = await rows();
    const m = await menuReload(ag, 'load_save', { file: `${refuseName}.sims3`, reload: true }, { sleep, now: Date.now, log });
    if (m.why) throw new Error(`refuse save load: ${m.why}`);
    const loadAt = logSize();
    const r = await ag('load_save', m.args);
    if (!r.ok && !/still pending|no reply/.test(String(r.error))) throw new Error(`refuse save load: ${r.error}`);
    await until('refuse save load', 600, async () => (await ag('game_state')).result?.sub_state === 'LiveModeState' && !!(await ag('time')).result?.household, 1000);
    await pause(); // spawns that move can leave the lot before it is listed
    await dialogs(); await pause();
    const wrong = wrongSave((await ag('game_state')).result, refuseName);
    const now = wrong ? {} : await lotRows({ ag, sleep, now: Date.now, out: l => log(l), log: () => logFrom(loadAt) }, p.lot, true);
    const bad = wrong || now.hollow ? [{ name: 'loaded the refusing save', why: wrong || now.hollow! }] : loadedLotChecks('refuse save load', p.lot, before, now.rows, p.ash).filter(c => c.status === 'fail');
    for (const c of bad) p.v = c.why.startsWith('hollow repro: ') ? `FAIL: hollow repro: refuse-first: ${c.name}: ${c.why.slice(14)}` : `FAIL: refuse-first: ${c.name}: ${c.why}`;
    ok = !bad.length;
    log(ok ? `refuse-first: ${refuseName} loaded, lot ${p.lot} equal by id` : p.v);
  }
  record({ id: 'refuse-first', desc: 'a refused clouding keeps the seeded objects' }, ok ? { fixes: {}, saves: [], checks: [{ name: 'seeded objects', status: 'pass', why: p.v }] } : null, ok ? null : p.v, null, null);
  if (ok) { LOT = p.lot; seededAsh = p.ash; } else want = [];
} else if (values['recloud-first']) { // with --refuse-first the first re-cloud is the reload case's own: an earlier one would take the AshPile
  const v = await putOut();
  log(v);
  // no case runs: the job is hollow, a FAIL row (writeMd exit 1), never a PASS; the restore block below still runs (--script-on off, autopilot, speed)
  if (!v.startsWith('recloud-first: PASS')) { record({ id: 'recloud-first', desc: 'a lot out before the first case' }, null, v, null, null); want = []; }
}
const alive = watchGame(() => { record({ id: 'run', desc: 'game alive' }, null, 'game died', null, null); writeMd(`${new Date().toISOString().slice(0, 16)} ${world}, build ${build} (game died)`); });
const started = new Date().toISOString().slice(0, 16);

// sim_gone_load drops its delegates on household Sims 60 s after world load: a save before and one after differ, so no case starts before it is done
{ const armed = async () => (await ag('sim_gone_load')).result;
  if ((await armed())?.sim_gone_load_armed) await until('sim_gone_load probe to finish (no save before it does)', 180, async () => probeDone(await armed()), 5000); }
for (const id of want) {
  const c = CASES.find(x => x.id === id)!;
  if ((id === 'identical' || id === 'per-fix') && !unstable) { record(c, null, 'control did not produce a baseline', null, null); continue; }
  log(`== ${c.id}: ${c.desc}`);
  deadline = Date.now() + (c.timeoutS ?? Number(values['case-timeout'])) * 1000;
  const before = await counters();
  let r: Result | null = null, err: string | null = null;
  try { r = await c.run(); } catch (e) { err = String(e); }
  deadline = Infinity;
  record(c, r, err, before, await counters());
  if (err && /case timeout/.test(err)) { log('case timed out: stopping, game state unknown'); break; }
  if (newGameBad) break;
}
// a dialog no step polled, or a throw a case swallowed: the job still fails and names the title
if (strict) {
  await newGameDialogs().catch(() => {});
  if (newGameBad) record({ id: 'dialog', desc: 'only listed dialogs' }, null, newGameBad, null, null);
}

await scriptOn('at the end', false);
// leave the game as found: fixes, build mode, speed, autopilot
try {
  if (/Build|Buy/.test((await ag('game_state')).result?.sub_state ?? '')) await ag('build_mode', { on: false });
  if (ready.fastreftable && typeof fix0.fastreftable === 'boolean') await ag('patches', { fastreftable: fix0.fastreftable });
  if (ready.cachedreflection && typeof fix0.cachedreflection === 'boolean') await ag('patches', { cachedreflection: fix0.cachedreflection });
  if (ready.footprint && fix0.footprintMode != null) await nx(`name=ts3native_footprintMode&value=${fix0.footprintMode}`);
  if (ready.compress && fix0.native) await nx(`name=ts3native_counters&offset=0x150&value=${fix0.native.compressMode}`);
  if (ready.flush && fix0.native) await nx(`name=ts3native_counters&offset=0x180&value=${fix0.native.flushMode}`);
  if (ready.routeasync) await get('native?routeasync=1').catch(() => null); // ready = on at start
  if (ready.discourage) await nx('name=ts3native_counters&offset=0x1074&value=1');
  await restoreAutonomy(true);
  if (ap0) await ag('autopilot', { enabled: ap0.enabled, speed: ap0.speed, dialogs: !strict && ap0.dialogs });
  const sp: Record<string, string> = { Normal: 'normal', Double: 'fast', Triple: 'ultra' };
  await ag('set_speed', { speed: sp[speed0] ?? 'pause' });
} catch (e) { log(`restore: ${e}`); }
await alive.check();
process.exit(writeMd(`${started} UTC ${world}, start save ${st.result.save_name}, build ${build}`) ? 1 : 0);
