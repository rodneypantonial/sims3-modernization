// RecordSkip player-path gates: the pure core (cases + mutants) and the hook wiring by text. Windows (.NET Framework csc).
//   node tools/selftest/recskipensure/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const rd = (f: string) => readFileSync(join(SRC, f), 'latin1').replace(/\r\n/g, '\n');
const core = rd('RecSkipEnsureCore.cs');

function run(tag: string, text?: string): boolean {
  let src = join(SRC, 'RecSkipEnsureCore.cs');
  if (text !== undefined) writeFileSync(src = join(out, `recskipensure-${tag}.cs`), text, 'latin1');
  const exe = join(out, `recskipensure-${tag}.exe`);
  const io = text === undefined ? 'inherit' : 'ignore';
  execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'Test.cs'), src], { stdio: 'inherit' });
  try { execFileSync(exe, [], { stdio: io, timeout: 30000 }); return true; } catch { return false; }
}

let bad = 0;
const fail = (m: string) => { console.log('FAIL ' + m); bad++; };
if (!run('real')) fail('behaviour cases');

const MUTANTS: [string, string][] = [
  ['return lot != 0 && sWaitLot', 'return true || lot != 0 && sWaitLot'],
  ['lot != 0 && sWaitLot != 0 && ', 'sWaitLot != 0 && '],
  ['sWaitLot != 0 && lot', 'lot'],
  ['lot != sWaitLot && ', ''],
  ['&& peek() == 0;', ';'],
  ['now - sWaitAt < 2 * TimeoutMs', 'now - sWaitAt < 2000 * TimeoutMs'],
  ['rc == Busy && canYield()', 'rc == Busy'],
  ['&& clockMs() - start < TimeoutMs', ''],
  ['if (cancelled()) return false;', ''],
  ['if (rc != 0) return false;', 'if (rc > 0) return false;'],
  ['if (rc != 0) return false;', ''],
  ['if (pagedIn() == before) return true;', ''],
  ['if (!canYield()) return false;', 'if (!canYield()) return true;'],
  ['return !cancelled();', 'return true;'],
  ['catch (Exception) { return false; }', 'catch (Exception) { return true; }'],
  ['finally { sWaitAt = -1; }', 'finally { }'],
  ['sWaitAt = start; sWaitLot = lot;\n                    yield();', 'yield();'],
];
let killed = 0;
MUTANTS.forEach(([a, b], i) => {
  if (!core.includes(a)) return fail('mutant anchor gone: ' + a);
  if (run('m' + i, core.replace(a, () => b))) fail(`mutant survived: ${a} -> ${b}`); else killed++;
});

const player = rd('CloudedRecSkipPlayer.cs'), sk = rd('CloudedRecSkip.cs'), born = rd('CloudedBorn.cs');
// every gated path: [what, the hook text that must be there, a mutant of it that lets EA run past a failed page-in]
const G = (lot: string, what: string) => `RsGateId(${lot}, "${what}", false)`;
const PATHS: [string, string, string][] = [
  ...['Build:build:BuildOrig()', 'BuildLot:build:BuildLotOrig(lot, a)', 'Buy:buy:BuyOrig()', 'BuyLot:buy:BuyLotOrig(lot, a)', 'Blueprint:blueprint:BlueprintOrig(lot, buy)'].map((x): [string, string, string] => {
    const [n, what, call] = x.split(':'), head = `if (RsGate(${n.endsWith('Lot') || n === 'Blueprint' ? 'lot' : 'RsModeLot()'}, "${what}")) `;
    return [n, head + call, call];
  }),
  ['bulldoze, Edit Town', 'if (RsGateId(lotId, "bulldoze", false)) EtBulldozeOrig(lotId);', 'EtBulldozeOrig(lotId);'],
  ['bulldoze this lot', 'return (lot == null || RsGate(lot, "bulldoze")) && ThisLotOrig();', 'return ThisLotOrig();'],
  ['venue purchase', 'return forFree || RsGate(lot, "purchase") ? VenueBuyOrig(lot, forFree) : null;', 'return VenueBuyOrig(lot, forFree);'],
  ['bulldoze', 'if (RsGate((Lot)(object)this, "bulldoze")) BulldozeOrig(', 'BulldozeOrig('],
  ['place from library', `${G('lotId', 'place')} && PlaceOrig(info, lotId, out rot)`, 'PlaceOrig(info, lotId, out rot)'],
  ['place from library, new game', `${G('lotId', 'place')} && NewPlaceOrig(c, lotId, out rot)`, 'NewPlaceOrig(c, lotId, out rot)'],
  ['move / rotate: source', `(info == null || ${G('info.LotId', 'move')}) && `, ''],
  ['move / rotate: target', `${G('lotId', 'move')} && MoveRotateOrig(`, 'MoveRotateOrig('],
  ['save to library / export', `${G('lotId', 'store')} ? StoreOrig(c, lotId) : 0;`, 'StoreOrig(c, lotId);'],
  ['place household, game bin', `${G('lotId', 'household')} ? GameBinOrig(info, lotId, a) : PlaceResult.ContentFailure;`, 'GameBinOrig(info, lotId, a);'],
  ['place household, export bin', `${G('lotId', 'household')} ? ExportBinOrig(info, lotId, a, confirm) : PlaceResult.ContentFailure;`, 'ExportBinOrig(info, lotId, a, confirm);'],
  ['place household, new game', 'RsGate(lot, "household") ? BinPlaceOrig(c, lot, a, furnished, ref active) : PlaceResult.ContentFailure;', 'BinPlaceOrig(c, lot, a, furnished, ref active);'],
  ['change lot type', `${G('info.LotId', 'lot-type')}) LotTypeOrig(o);`, 'true) LotTypeOrig(o);'],
  ['resort purchase', 'if (RsGate(null, "resort")) ResortOwnerOrig(sim);', 'ResortOwnerOrig(sim);'],
  ['convert to resort', 'if (RsGate(lot, "resort")) ResortConvertOrig(lot);', 'ResortConvertOrig(lot);'],
  ['forced venue placement', `${G('((EditTownPlaceTool.ForcedPlaceLotInfo)o).TargetLot.LotId', 'venue')}) VenueOrig(o);\n                else RsVenueBlocked(this);`, 'true) VenueOrig(o);'],
];
const pins = (p: string, b: string): [string, boolean][] => [
  ...PATHS.map(([what, pin]): [string, boolean] => [`${what}: EA runs only when the gate allows`, p.includes(pin)]),
  ['twenty gates are patched', (p.match(/ok &?= Patch\(/g) ?? []).length === 20],
  ['no refresh while a gate waits', p.includes('if (RecSkipEnsureCore.Waiting(DateTime.UtcNow.Ticks / 10000)) return;')],
  ['a completed lot is refreshed', p.includes('else if (n == 0 && sRsOutLots.Remove(id)) { l.UpdateCachedValues(true);')],
  ['the gate refreshes before the nothing-out answer', /RsRefreshPaged\(\);[^\n]*\n\s+if \(RecSkipNative\.Stat\(2\) == 0\) return true;/.test(p)],
  ['the gate refreshes after its page-in', p.includes('if (allow) RsRefreshPaged();')],
  ['the drain refreshes', sk.includes('RsRefreshPaged();   // ahead')],
  ['the gate passes its lot to the core', p.includes('id, delegate { return RsOutOf(id); });')],
  ['a skip has no household filter', sk.includes('if (!RsLotOk(l)) continue;')],
  ['the gates are applied with the cloudedborn patches', b.includes('ApplyRecSkipPlayer();')],
  ['move-in pages in before EA', /if \(!bOnLoad\) RsMoveIn\(\(Lot\)\(object\)this\);\s+MoveInOrig\(household, bOnLoad\);/.test(b)],
  ['move-in is quiet and ignores the answer', /static void RsMoveIn\(Lot lot\) \{ RsGateId\([^;]*, "move-in", true\); \}/.test(p)],
  ['no player list without every gate', sk.includes('if (sRsGates && sRsEp != sCbEpoch) { sRsEp = sCbEpoch; RsWritePlayer(); }')],
  ['the move-in patch result is kept', b.includes('sRsMoveInGate = Patch(typeof(Lot), "MoveIn",')],
  ['the move-in gate counts as a gate', p.includes('bool ok = sRsMoveInGate;')],
  ['the gate state is reported after patching', p.includes('sRsGates = ok;') && p.includes('RsReportGates();   // now')],
  ['the stamp is nonzero only with every gate', p.includes('ViewerSend(39, sRsGates ? ') && p.includes('Substring(0, 8), 16) | 1u : 0u);')],
  ['the report is retried', /RsReportGates\(\);\r?\n\s+RsRefreshPaged/.test(sk)],
  ['code 39 reaches recskip', rd('../../../native/ts3native/unseen.cpp').includes('if (code == 39) return RkGatesMsg(lo);')],
  ['nothing out: allowed without a page-in', p.includes('if (RecSkipNative.Stat(2) == 0) return true;')],
  ['a block tells the player', /if \(!allow && !quiet\) try \{ StyledNotification\.Show\(/.test(p)],
  ['the gate step is op 17', p.includes('return RecSkipNative.Pick(17, Lo(id), Hi(id), 0, 0); },')],
];
const shape = pins(player, born);
for (const [what, ok] of shape) if (!ok) fail(what);

const WIRING: [string, string][] = [...PATHS.map(([, pin, m]): [string, string] => [pin, m]),
  ['"move-in", true', '"move-in", false'], ['sRsGates ? Convert', 'true ? Convert'], ['RsReportGates();   // now', '// now'], ['!allow && !quiet', '!allow'], ['bool ok = sRsMoveInGate;', 'bool ok = true;'],
  ['sRsOutLots.Remove(id)) { l.UpdateCachedValues(true);', 'sRsOutLots.Remove(id)) {'], ['if (allow) RsRefreshPaged();', ''], ['if (RecSkipEnsureCore.Waiting(DateTime.UtcNow.Ticks / 10000)) return;', ''], ['id, delegate { return RsOutOf(id); });', ');']];
let wired = 0;
for (const [a, b] of WIRING) {
  if (!player.includes(a)) { fail('wiring anchor gone: ' + a); continue; }
  if (pins(player.replace(a, () => b), born).every(([, ok]) => ok)) fail(`wiring mutant survived: ${a} -> ${b}`); else wired++;
}

if (pins(player, born.replace('sRsMoveInGate = ', '')).every(([, ok]) => ok)) fail('wiring mutant survived: move-in patch result dropped'); else wired++;

console.log(bad ? `recskipensure FAILED (${bad})` : `recskipensure ok (mutants ${killed}/${MUTANTS.length}, wiring ${wired}/${WIRING.length + 1}, shape ${shape.length})`);
process.exit(bad ? 1 : 0);
