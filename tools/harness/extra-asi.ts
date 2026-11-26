// queue.ts job key extraAsi (another ASI module in Bin for one job) and the on-disk backup of a job's Default.ini change.
// Both leave a record on disk BEFORE the game folder is touched, so a queue that is killed mid-job is cleaned up by the
// next queue start, by the queue's exit handler (game closed) and by the Bin restore of tools/turbo-compat.ts:
//   <repo>/probe-out/queue/extra-asi.json   { files: ["<name>.asi", "<name>.ini"] }  the Bin files a queue put there
//   Bin/Default.ini.queue-bak               the Default.ini found before a defaultIni job wrote its keys
// A record goes away only after its files are gone / the original is back and read back.
// Every function takes the Bin dir (and the marker path), so --self-check runs them in a temp dir without the game.
//
// Usage: node tools/harness/extra-asi.ts --self-check
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { copyFileSync, existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { basename, dirname, join, resolve } from 'node:path';

export const EXTRA_MARKER = resolve(import.meta.dirname, '..', '..', 'probe-out', 'queue', 'extra-asi.json');
export const INI_BAK = '.queue-bak';
export const extraIni = (asi: string) => asi.replace(/\.asi$/i, '.ini'), extraLog = (asi: string) => asi.replace(/\.asi$/i, '.log');
const sha256 = (p: string) => createHash('sha256').update(readFileSync(p)).digest('hex');

// the Bin file names a marker owns; anything that is not a plain <name>.asi / <name>.ini is dropped (the list is used for deletes)
export function extraOwned(marker: string): string[] {
  try { const f = JSON.parse(readFileSync(marker, 'utf8')).files; return Array.isArray(f) ? f.filter((x: unknown): x is string => typeof x === 'string' && /^[\w-]+\.(asi|ini)$/i.test(x) && !/^ts3native\./i.test(x)) : []; }
  catch { return []; }
}

// Copies src to bin/<name>.asi with a fresh bin/<name>.ini (iniText) and no old log. Refused, before anything is written,
// when src is missing, its sha256 is not the pin, or bin/<name>.asi or bin/<name>.ini is there and no marker owns it.
export function extraAsiInstall(bin: string, marker: string, src: string, iniText: string, pin?: string): string {
  const name = basename(src), files = [name, extraIni(name)], owned = extraOwned(marker);
  if (!existsSync(src)) throw new Error(`extraAsi: ${src} missing`);
  const have = sha256(src);
  if (pin && have !== pin.toLowerCase()) throw new Error(`extraAsi: ${name} sha256 ${have} is not the pinned ${pin}`);
  for (const f of files) if (existsSync(join(bin, f)) && !owned.includes(f)) throw new Error(`extraAsi: Bin/${f} is already there (not put there by a queue): remove it or pick another name`);
  mkdirSync(dirname(marker), { recursive: true });
  writeFileSync(marker, JSON.stringify({ files: [...new Set([...owned, ...files])] })); // before the copy: a kill from here on is recoverable
  copyFileSync(src, join(bin, name)); writeFileSync(join(bin, files[1]), iniText); rmSync(join(bin, extraLog(name)), { force: true });
  if (sha256(join(bin, name)) !== have) throw new Error(`extraAsi: Bin/${name} read-back differs`);
  return have;
}

// Removes what the marker names (with logs: each module's log too). '' = nothing pending or all gone (marker removed);
// otherwise the reason, and the marker stays for the next try.
export function extraAsiRemove(bin: string, marker: string, logs = false): string {
  if (!existsSync(marker)) return '';
  const owned = extraOwned(marker);
  try { for (const f of owned) { rmSync(join(bin, f), { force: true }); if (logs && /\.asi$/i.test(f)) rmSync(join(bin, extraLog(f)), { force: true }); } }
  catch (e) { return String((e as Error).message ?? e); }
  const left = owned.filter(f => existsSync(join(bin, f)));
  if (left.length) return `still there: ${left.join(', ')}`;
  rmSync(marker, { force: true });
  return '';
}

// Writes text to file after saving the original next to it; returns the original. Refused while an earlier backup is pending.
export function iniBackupWrite(file: string, text: string): string {
  const bak = file + INI_BAK;
  if (existsSync(bak)) throw new Error(`${basename(bak)} exists: the ${basename(file)} of an earlier job is not put back yet`);
  const orig = readFileSync(file);
  writeFileSync(bak, orig); writeFileSync(file, text);
  return orig.toString('utf8');
}
// Puts the saved original back, reads it back, then drops the backup. '' = nothing pending or done; otherwise the reason (backup kept).
export function iniBackupRestore(file: string): string {
  const bak = file + INI_BAK;
  if (!existsSync(bak)) return '';
  try {
    const orig = readFileSync(bak); writeFileSync(file, orig);
    if (!readFileSync(file).equals(orig)) return `${basename(file)} read-back differs from ${basename(bak)}`;
    rmSync(bak); return '';
  } catch (e) { return String((e as Error).message ?? e); }
}
// the "key=value" line of Section.Key as the file holds it ('' when absent): read-back of a merged ini
export function iniLine(text: string, sectionKey: string): string {
  const dot = sectionKey.lastIndexOf('.'), sec = sectionKey.slice(0, dot).toLowerCase(), key = sectionKey.slice(dot + 1).toLowerCase();
  let cur = '';
  for (const l of text.split(/\r?\n/)) {
    const t = l.trim();
    if (t.startsWith('[')) cur = t.slice(1, t.indexOf(']')).toLowerCase();
    else if (cur === sec && t.slice(0, t.indexOf('=')).trim().toLowerCase() === key && t.includes('=')) return t;
  }
  return '';
}

export function selfCheck(): void {
  const d = mkdtempSync(join(tmpdir(), 'extra-asi-')), bin = join(d, 'Bin'), marker = join(d, 'q', 'extra-asi.json'), src = join(d, 'src', 'atlas.asi');
  try {
    mkdirSync(bin); mkdirSync(dirname(src)); writeFileSync(src, 'MZ1');
    const pin = sha256(src);
    assert.throws(() => extraAsiInstall(bin, marker, join(d, 'none.asi'), ''), /missing/);
    assert.throws(() => extraAsiInstall(bin, marker, src, '', 'ab'.repeat(32)), /not the pinned/);
    assert.ok(!existsSync(marker) && !existsSync(join(bin, 'atlas.asi')), 'a refused install writes nothing');
    writeFileSync(join(bin, 'atlas.ini'), 'theirs'); // an ini that is not ours: refused, left alone
    assert.throws(() => extraAsiInstall(bin, marker, src, ''), /atlas\.ini is already there/);
    assert.equal(readFileSync(join(bin, 'atlas.ini'), 'utf8'), 'theirs'); rmSync(join(bin, 'atlas.ini'));
    writeFileSync(join(bin, 'atlas.asi'), 'theirs');
    assert.throws(() => extraAsiInstall(bin, marker, src, ''), /atlas\.asi is already there/); rmSync(join(bin, 'atlas.asi'));
    writeFileSync(join(bin, 'atlas.log'), 'old');
    assert.equal(extraAsiInstall(bin, marker, src, '[WorldSize]\nPhysicsRootM=0\n', pin.toUpperCase()), pin);
    assert.deepEqual(extraOwned(marker), ['atlas.asi', 'atlas.ini']);
    assert.ok(existsSync(join(bin, 'atlas.asi')) && readFileSync(join(bin, 'atlas.ini'), 'utf8').includes('PhysicsRootM=0') && !existsSync(join(bin, 'atlas.log')));
    assert.equal(extraAsiInstall(bin, marker, src, 'x'), pin, 'files the marker owns are ours to replace (killed queue, next job)');
    writeFileSync(join(bin, 'atlas.log'), 'new'); writeFileSync(join(bin, 'other.asi'), 'theirs');
    assert.equal(extraAsiRemove(bin, marker), ''); // the sweep: asi + ini gone, the log and other modules stay
    assert.ok(!existsSync(join(bin, 'atlas.asi')) && !existsSync(join(bin, 'atlas.ini')) && existsSync(join(bin, 'atlas.log')) && existsSync(join(bin, 'other.asi')) && !existsSync(marker));
    extraAsiInstall(bin, marker, src, ''); writeFileSync(join(bin, 'atlas.log'), 'new');
    assert.equal(extraAsiRemove(bin, marker, true), ''); assert.ok(!existsSync(join(bin, 'atlas.log')));
    assert.equal(extraAsiRemove(bin, marker), '', 'nothing pending');
    mkdirSync(dirname(marker), { recursive: true }); writeFileSync(marker, JSON.stringify({ files: ['../x.asi', 'TS3W.exe', 'ts3native.asi', 'a.ini', 7] }));
    assert.deepEqual(extraOwned(marker), ['a.ini'], 'a marker can only name plain asi / ini files, never ours');
    mkdirSync(join(bin, 'a.ini')); writeFileSync(join(bin, 'a.ini', 'x'), ''); // cannot be removed as a file: the marker stays
    assert.notEqual(extraAsiRemove(bin, marker), ''); assert.ok(existsSync(marker));
    rmSync(join(bin, 'a.ini'), { recursive: true }); assert.equal(extraAsiRemove(bin, marker), ''); assert.ok(!existsSync(marker));
    writeFileSync(marker, 'not json'); assert.deepEqual(extraOwned(marker), []);
    // Default.ini backup
    const ini = join(bin, 'Default.ini'); writeFileSync(ini, '[Config]\r\nA=1\r\n');
    assert.equal(iniBackupRestore(ini), '');
    assert.equal(iniBackupWrite(ini, '[Config]\r\nA=1\r\nSceneQuadTree=4096,512,7\r\n'), '[Config]\r\nA=1\r\n');
    assert.ok(existsSync(ini + INI_BAK));
    assert.throws(() => iniBackupWrite(ini, 'x'), /not put back yet/);
    assert.equal(iniLine(readFileSync(ini, 'utf8'), 'Config.SceneQuadTree'), 'SceneQuadTree=4096,512,7');
    assert.equal(iniLine('[Other]\nSceneQuadTree=1\n[config]\n scenequadtree = 8192,512,8 \n', 'Config.SceneQuadTree'), 'scenequadtree = 8192,512,8');
    assert.equal(iniLine('[Other]\nSceneQuadTree=1\n', 'Config.SceneQuadTree'), '');
    assert.equal(iniBackupRestore(ini), ''); assert.equal(readFileSync(ini, 'utf8'), '[Config]\r\nA=1\r\n'); assert.ok(!existsSync(ini + INI_BAK));
  } finally { rmSync(d, { recursive: true, force: true }); }
}

if (process.argv[1] && resolve(process.argv[1]) === resolve(import.meta.filename)) {
  if (!process.argv.includes('--self-check')) { console.error('usage: node tools/harness/extra-asi.ts --self-check'); process.exit(2); }
  selfCheck(); console.log('extra-asi self-check ok');
}
