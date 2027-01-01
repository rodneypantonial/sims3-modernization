// Repacks local EA lot pages with our own page writer (selftest --pwrepack) and compares each record by record.
// Usage: node tools/pw-repack.ts <selftest.exe> <scratch dir> <page folder>... [--count N]
// Originals are only read; the copies and repacked pages hold EA bytes, so the scratch dir stays outside git and is deleted at the end.
import fs from 'node:fs';
import path from 'node:path';
import zlib from 'node:zlib';
import { spawnSync } from 'node:child_process';
import { openPackage } from './save-merge-reader.ts';

const args = process.argv.slice(2);
const at = args.indexOf('--count');
const count = at < 0 ? 12 : Number(args.splice(at, 2)[1]);
const [exe, scratch, ...roots] = args;
if (!exe || !scratch || !roots.length || !(count >= 2)) throw new Error('usage: see the header of tools/pw-repack.ts');
const NAME = /^page\.([0-9a-f]{16})\.[0-9a-f]{8}\.pkg$/i;

const pages: { file: string; size: number }[] = [];
const walk = (d: string) => {
  for (const e of fs.readdirSync(d, { withFileTypes: true })) {
    const p = path.join(d, e.name);
    if (e.isDirectory()) walk(p);
    else if (NAME.test(e.name)) pages.push({ file: p, size: fs.statSync(p).size });
  }
};
roots.forEach(walk);
pages.sort((a, b) => a.size - b.size);
const sizes = pages.filter((p, i) => !i || p.size !== pages[i - 1]!.size);
const picked = sizes.length <= count ? sizes : Array.from({ length: count }, (_, i) => sizes[Math.round(i * (sizes.length - 1) / (count - 1))]!);
console.log(`found ${pages.length} pages, ${sizes.length} different sizes, repacking ${picked.length}`);

let same = 0;
const work = path.join(scratch, 'pw-wp2-repack');
for (const [n, { file, size }] of picked.entries()) {
  const dir = path.join(work, String(n)), out = path.join(dir, 'out');
  fs.mkdirSync(out, { recursive: true });
  const lot = NAME.exec(path.basename(file))![1]!;
  let say = `${n} ${size} B`;
  try {
    const copy = path.join(dir, 'in.pkg');
    fs.copyFileSync(file, copy);
    const src = openPackage(copy).map((r, i) => ({ ...r, bytes: r.read(), from: path.join(dir, `${i}.res`) }));
    const argv = ['--pwrepack', out, lot];
    for (const r of src) {
      fs.writeFileSync(r.from, r.bytes);
      argv.push(r.type.toString(16), r.group.toString(16), r.inst.toString(16), r.from);
    }
    const run = spawnSync(exe, argv, { encoding: 'utf8', windowsHide: true, timeout: 120000 });
    if (run.status !== 0) throw new Error(`packer exit ${run.status}: ${(run.stdout + run.stderr).trim().slice(-200)}`);
    const made = fs.readdirSync(out).filter(f => NAME.test(f));
    if (made.length !== 1) throw new Error(`${made.length} pages written`);
    const got = openPackage(path.join(out, made[0]!));
    const bad: string[] = got.length === src.length ? [] : [`${got.length} records, not ${src.length}`];
    for (const r of src) {
      const g = got.find(x => x.type === r.type && x.group === r.group && x.inst === r.inst);
      const id = `${r.type.toString(16)}/${r.group.toString(16)}/${r.inst.toString(16)}`;
      if (!g) { bad.push(`${id} missing`); continue; }
      const b = g.read();
      if (b.length !== r.bytes.length || g.mem !== r.mem) bad.push(`${id} size ${b.length}, not ${r.bytes.length}`);
      else if (!b.equals(r.bytes) || zlib.crc32(b) !== zlib.crc32(r.bytes)) bad.push(`${id} bytes differ`);
    }
    say += `, ${src.length} records, ${src.reduce((s, r) => s + r.mem, 0)} B unpacked: ${bad.length ? 'DIFFERENT ' + bad.join('; ') : 'same'}`;
    if (!bad.length) same++;
  } catch (e) {
    say += `: FAILED ${(e as Error).message}`;
  }
  console.log(say);
}
fs.rmSync(work, { recursive: true, force: true });
console.log(`total ${same}/${picked.length} same`);
process.exit(same === picked.length && picked.length ? 0 : 1);
