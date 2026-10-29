// Builds the MTS helper Chrome extension: ext/src/*.ts -> build/ext/*.js (types stripped with node:module, no
// bundler, no npm package) plus ext/manifest.json and ext/*.html. Chrome loads build/ext unpacked (README.md).
// build/ is git-ignored.
//   node tools/mts-helper/build.ts               build
//   node tools/mts-helper/build.ts --fetch-icon  also fetch MTS's site icon once into build/icon-cache (git-ignored:
//                                                their branding stays out of the repo) and use it as the extension icon
//   node tools/mts-helper/build.ts --self-check  build into a temp dir, check the manifest's files exist, and scan the
//                                                sources for the hard rules (README "Rules"): content scripts never
//                                                submit, click, POST, read cookies or tokens; the worker and poller
//                                                only talk to 127.0.0.1; the manifest only reaches the MTS hosts;
//                                                downloads only from bg.ts, only getfile links on MTS hosts.
// Node >= 22.18, zero dependencies.
import { copyFileSync, existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { stripTypeScriptTypes } from 'node:module';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import zlib from 'node:zlib';

process.removeAllListeners('warning'); // stripTypeScriptTypes is still tagged experimental
const HERE = import.meta.dirname;
const SRC = join(HERE, 'ext', 'src');
export const OUT = join(HERE, 'build', 'ext');

export function build(out = OUT): string[] {
  mkdirSync(out, { recursive: true });
  const written: string[] = [];
  for (const f of readdirSync(SRC).filter((f) => f.endsWith('.ts') && !f.endsWith('.d.ts'))) {
    const js = `// Generated from tools/mts-helper/ext/src/${f} by tools/mts-helper/build.ts; edit the .ts and rebuild.\n`
      + stripTypeScriptTypes(readFileSync(join(SRC, f), 'utf8').replace(/\r\n/g, '\n'), { mode: 'strip' });
    writeFileSync(join(out, f.replace(/\.ts$/, '.js')), js);
    written.push(f.replace(/\.ts$/, '.js'));
  }
  for (const f of readdirSync(join(HERE, 'ext')).filter((f) => /\.(json|html)$/.test(f))) { copyFileSync(join(HERE, 'ext', f), join(out, f)); written.push(f); }
  // MTS's own site icon (their branding: fetched into the git-ignored cache by --fetch-icon, never committed)
  if (existsSync(ICON_CACHE)) {
    const pngs = icoToPngs(readFileSync(ICON_CACHE));
    if (pngs.size) {
      mkdirSync(join(out, 'icons'), { recursive: true });
      const icons: Record<string, string> = {};
      for (const [size, png] of pngs) { writeFileSync(join(out, 'icons', `${size}.png`), png); icons[size] = `icons/${size}.png`; written.push(icons[size]); }
      const man = JSON.parse(readFileSync(join(out, 'manifest.json'), 'utf8'));
      man.icons = icons;
      man.action = { default_icon: icons, default_title: 'MTS helper' };
      writeFileSync(join(out, 'manifest.json'), JSON.stringify(man, null, 2) + '\n');
    }
  }
  return written;
}

const ICON_CACHE = join(HERE, 'build', 'icon-cache', 'favicon.ico');
const ICON_URL = 'https://modthesims.info/favicon.ico';

/** ICO (PNG or BMP entries, 32/24/8/4/1 bpp) -> PNG per square size; no dependencies. */
export function icoToPngs(ico: Buffer): Map<number, Buffer> {
  const out = new Map<number, Buffer>();
  if (ico.length < 6 || ico.readUInt16LE(2) !== 1) return out;
  for (let i = 0; i < ico.readUInt16LE(4); i++) {
    const e = 6 + 16 * i;
    const size = ico.readUInt32LE(e + 8), off = ico.readUInt32LE(e + 12);
    const data = ico.subarray(off, off + size);
    if (data.subarray(0, 4).toString('hex') === '89504e47') { out.set(ico[e] || 256, Buffer.from(data)); continue; }
    const w = data.readInt32LE(4), h = data.readInt32LE(8) / 2, bpp = data.readUInt16LE(14);
    const pal = bpp <= 8 ? data.subarray(data.readUInt32LE(0), data.readUInt32LE(0) + 4 * (data.readUInt32LE(32) || 1 << bpp)) : null;
    const pix = data.readUInt32LE(0) + (pal ? pal.length : 0);
    const stride = Math.ceil((w * bpp) / 32) * 4, mStride = Math.ceil(w / 32) * 4, mask = pix + stride * h;
    const rgba = Buffer.alloc(w * h * 4);
    for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
      const row = pix + (h - 1 - y) * stride, o = (y * w + x) * 4;
      let b: number, g: number, r: number, a = 255;
      if (bpp === 32) { const p = row + x * 4; [b, g, r, a] = [data[p], data[p + 1], data[p + 2], data[p + 3]]; }
      else if (bpp === 24) { const p = row + x * 3; [b, g, r] = [data[p], data[p + 1], data[p + 2]]; }
      else { const bit = x * bpp, idx = (data[row + (bit >> 3)] >> (8 - bpp - (bit & 7))) & ((1 << bpp) - 1); [b, g, r] = [pal![idx * 4], pal![idx * 4 + 1], pal![idx * 4 + 2]]; }
      if (bpp !== 32 && (data[mask + (h - 1 - y) * mStride + (x >> 3)] >> (7 - (x & 7))) & 1) a = 0;
      rgba.set([r, g, b, a], o);
    }
    out.set(w, png(w, h, rgba));
  }
  return out;
}

function png(w: number, h: number, rgba: Buffer): Buffer {
  const raw = Buffer.alloc((w * 4 + 1) * h);
  for (let y = 0; y < h; y++) rgba.copy(raw, y * (w * 4 + 1) + 1, y * w * 4, (y + 1) * w * 4);
  const chunk = (type: string, body: Buffer) => {
    const len = Buffer.alloc(4); len.writeUInt32BE(body.length);
    const tb = Buffer.concat([Buffer.from(type, 'ascii'), body]);
    const crc = Buffer.alloc(4); crc.writeUInt32BE(zlib.crc32(tb) >>> 0);
    return Buffer.concat([len, tb, crc]);
  };
  const ihdr = Buffer.alloc(13); ihdr.writeUInt32BE(w); ihdr.writeUInt32BE(h, 4); ihdr.set([8, 6, 0, 0, 0], 8);
  return Buffer.concat([Buffer.from('89504e470d0a1a0a', 'hex'), chunk('IHDR', ihdr), chunk('IDAT', zlib.deflateSync(raw)), chunk('IEND', Buffer.alloc(0))]);
}

const code = (f: string) => readFileSync(join(SRC, f), 'utf8').replace(/^\s*\/\/.*$/gm, '').replace(/\/\/ .*$/gm, '');

/** Rule violations in the extension sources and manifest; [] = clean. */
export function audit(): string[] {
  const bad: string[] = [];
  const content = ['sel.ts', 'job.ts', 'wizard-main.ts'];
  for (const f of content) {
    const c = code(f);
    for (const [re, why] of [
      [/\.submit\s*\(|requestSubmit/, 'submits a form'],
      [/\.click\s*\(/, 'clicks an element'],
      [/method\s*:/, 'sends a non-GET request'],
      [/XMLHttpRequest|sendBeacon|WebSocket|EventSource/, 'uses another network API'],
      [/document\.cookie|securitytoken|localStorage|chrome\.storage/i, 'reads cookies, tokens or storage'],
      [/console\.(log|info|debug)/, 'logs page data'],
    ] as const) if (re.test(c)) bad.push(`${f}: ${why}`);
    // the only fetches allowed: job.ts get(path) (same-origin GET helper) and the wizard's own pack list (GET)
    const fetches = [...c.matchAll(/fetch\(([^,)]*)/g)].map((m) => m[1].trim());
    const allowed: Record<string, RegExp[]> = { 'sel.ts': [], 'job.ts': [/^path$/], 'wizard-main.ts': [/^`\/api\/epicons\.php\?game=/] };
    if (fetches.length !== allowed[f].length || fetches.some((x, i) => !allowed[f][i].test(x))) bad.push(`${f}: unexpected fetch ${JSON.stringify(fetches)}`);
  }
  for (const f of ['bg.ts', 'poll.ts', 'options.ts']) {
    const c = code(f);
    for (const m of c.matchAll(/https?:\/\/[^\s'"`/]+/g)) if (!/^http:\/\/127\.0\.0\.1(:|$)/.test(m[0])) bad.push(`${f}: talks to ${m[0]}`);
    if (/document\.cookie|chrome\.cookies|console\.(log|info|debug)/.test(c)) bad.push(`${f}: reads cookies or logs`);
  }
  const man = JSON.parse(readFileSync(join(HERE, 'ext', 'manifest.json'), 'utf8'));
  const perms = [...man.permissions, ...man.host_permissions];
  if (perms.some((p: string) => !['storage', 'offscreen', 'downloads', 'http://127.0.0.1/*'].includes(p))) bad.push(`manifest: extra permission in ${perms.join(', ')}`);
  // downloads: only bg.ts, one chrome.downloads.download call, no prompt, behind the getfile-on-MTS-hosts check and a live job
  for (const f of ['sel.ts', 'job.ts', 'wizard-main.ts', 'poll.ts', 'options.ts']) if (/chrome\.downloads/.test(code(f))) bad.push(`${f}: uses chrome.downloads`);
  const bg = code('bg.ts'), calls = [...bg.matchAll(/chrome\.downloads\.download\(/g)].length;
  if (calls > 1) bad.push(`bg.ts: ${calls} chrome.downloads.download calls (1 allowed)`);
  if (calls && !(/saveAs: false/.test(bg) && /if \(!isGetfile\(m\.url\)\) return/.test(bg) && /job\.cmd !== 'download-files'/.test(bg)
    && /FILE_HOSTS = \['modthesims\.info', 'chii\.modthesims\.info'\]/.test(bg) && /pathname === '\/getfile\.php'/.test(bg)))
    bad.push('bg.ts: chrome.downloads.download without the getfile/MTS host/live job checks or with a save prompt');
  for (const cs of man.content_scripts) for (const m of cs.matches) if (!/^https:\/\/(wizard\.)?modthesims\.info\/\*$/.test(m)) bad.push(`manifest: content script on ${m}`);
  if (man.externally_connectable || man.web_accessible_resources) bad.push('manifest: exposes the extension to web pages');
  return bad;
}

if (resolve(process.argv[1] ?? '') === import.meta.filename) {
  if (process.argv.includes('--self-check')) {
    const assert = (await import('node:assert')).strict;
    const dir = mkdtempSync(join(tmpdir(), 'mts-ext-'));
    try {
      build(dir);
      const man = JSON.parse(readFileSync(join(dir, 'manifest.json'), 'utf8'));
      const need = [man.background.service_worker, man.options_ui.page, 'poll.html', 'poll.js', 'options.js', ...man.content_scripts.flatMap((c: { js: string[] }) => c.js)];
      for (const f of need) assert.ok(existsSync(join(dir, f)), `build output misses ${f}`);
      const { Script } = await import('node:vm');
      for (const f of need.filter((f: string) => f.endsWith('.js'))) new Script(readFileSync(join(dir, f), 'utf8'), { filename: f }); // parses as a classic script
      assert.deepEqual(audit(), []);
      // icon converter: a 2x2 32 bpp BMP entry -> a PNG of size 2 with the same pixels
      const bmp = Buffer.alloc(40 + 16 + 4); bmp.writeUInt32LE(40); bmp.writeInt32LE(2, 4); bmp.writeInt32LE(4, 8); bmp.writeUInt16LE(32, 14);
      bmp.set([0, 0, 255, 255, 0, 255, 0, 255, 255, 0, 0, 255, 255, 255, 255, 128], 40);
      const ico = Buffer.alloc(22); ico.writeUInt16LE(1, 2); ico.writeUInt16LE(1, 4); ico[6] = 2; ico[7] = 2; ico.writeUInt32LE(bmp.length, 14); ico.writeUInt32LE(22, 18);
      const p = icoToPngs(Buffer.concat([ico, bmp])).get(2)!;
      assert.equal(p.subarray(1, 4).toString(), 'PNG');
      const px = zlib.inflateSync(p.subarray(41, 41 + p.readUInt32BE(33)));
      assert.deepEqual([...px.subarray(1, 9)], [0, 0, 255, 255, 255, 255, 255, 128]); // top row = last BMP row, BGRA -> RGBA
    } finally { rmSync(dir, { recursive: true, force: true }); }
    console.log('build ok, rules ok');
  } else {
    if (process.argv.includes('--fetch-icon')) {
      const r = await fetch(ICON_URL);
      if (!r.ok) throw new Error(`icon fetch ${r.status}`);
      mkdirSync(dirname(ICON_CACHE), { recursive: true });
      writeFileSync(ICON_CACHE, Buffer.from(await r.arrayBuffer()));
    }
    const files = build();
    console.log(`built ${files.length} files into ${OUT}`);
  }
}
