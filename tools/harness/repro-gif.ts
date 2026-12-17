// Repro GIF: a low-quality GIF stitched from screenshots taken during a correctness repro job (Rodney 2026-11-07: stitched screenshots are fine).
//   node tools/harness/repro-gif.ts <frames dir> <out.gif>   stitch NNNN.jpg (+ NNNN.txt label) with ffmpeg (on PATH): ~480 px wide,
//                                                            8-15 s playback, palette-optimised, < 15 MB. Fail-soft: prints a line, exit 0.
//   node tools/harness/repro-gif.ts --self-check             fake frames from ffmpeg testsrc, temp dir only
// queue.ts job key (correctness jobs only: noiseCheck false + run.profile, no profile.repros): recordGif: { everySec: 2, label?: "<regex, group 1>" }
// takes a frame every everySec s during the job through the probe's `screenshot` agent command (ts3probe.py: posts the game's own
// screenshot key C to the game window, never focuses it; the jpg moves to probe-out/queue/<queue>-<date>-<job>-frames/NNNN.jpg),
// the label (last ts3native.log / child line matching `label`, default "<id>: arm N ...") goes to NNNN.txt, the GIF to <job>.gif beside it.
// A frame or ffmpeg failure logs one line and never fails the job. Frames and GIFs stay under probe-out (git-ignored), never commit them.
import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, renameSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';

export type RecordGif = { everySec: number; label?: string };
export const DEFAULT_LABEL = String.raw`\b([\w-]+: arm \d.*)$`;
const MAX_FRAMES = 150, MIN_S = 8, MAX_S = 15, MAX_MB = 15;

// schema check for queue.ts parseQueue; timing = the job would be a timing job (isTimingJob), repros = profile.repros windows
export function checkRecordGif(g: any, at: string, o: { correctnessOnly: boolean; hasProfile: boolean }) {
  if (!g || typeof g !== 'object' || Array.isArray(g)) throw new Error(`${at}: recordGif must be an object { everySec, label? }`);
  for (const k of Object.keys(g)) if (k !== 'everySec' && k !== 'label') throw new Error(`${at}: unknown recordGif key "${k}"`);
  if (!(typeof g.everySec === 'number' && g.everySec >= 2 && g.everySec <= 60)) throw new Error(`${at}: recordGif.everySec must be a number 2..60 (a frame costs the game a ~3 MB jpg write)`);
  if (g.label !== undefined) { try { new RegExp(g.label); } catch { throw new Error(`${at}: recordGif.label is not a valid regex`); } }
  if (!o.hasProfile || !o.correctnessOnly) throw new Error(`${at}: recordGif is for correctness-only profile jobs (noiseCheck false, no profile.repros): frames add load, never on a timing queue`);
}

export const slug = (s: string) => s.replace(/\s+/g, ' ').trim().slice(0, 140);

// evenly spaced picks, at most `max`, first and last always in
export function pick<T>(xs: T[], max = MAX_FRAMES): T[] {
  if (xs.length <= max) return xs;
  return Array.from({ length: max }, (_, i) => xs[Math.round(i * (xs.length - 1) / (max - 1))]);
}
export const playbackFps = (n: number) => n / Math.min(MAX_S, Math.max(MIN_S, n * 0.25)); // 0.25 s per frame, clamped to 8..15 s

const FONT = process.platform === 'win32' ? 'C\\:/Windows/Fonts/arial.ttf' : process.platform === 'darwin' ? '/System/Library/Fonts/Supplemental/Arial.ttf' : '/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf';
const fontOk = () => existsSync(FONT.replace(/\\:/, ':'));

// Stitch dir/NNNN.jpg (+ NNNN.txt) into out. Returns a one-line result; never throws.
export function stitch(dir: string, out: string, ffmpeg = 'ffmpeg'): string {
  try {
    const all = readdirSync(dir).filter(f => /^\d{4}\.jpg$/.test(f)).sort();
    if (!all.length) return 'no frames, no GIF';
    const frames = pick(all), tmp = join(dir, '_lbl');
    rmSync(tmp, { recursive: true, force: true }); mkdirSync(tmp);
    const labels = fontOk();
    const run = (args: string[]) => execFileSync(ffmpeg, ['-hide_banner', '-loglevel', 'error', '-y', ...args], { windowsHide: true, cwd: dir, stdio: ['ignore', 'pipe', 'pipe'], timeout: 120000 });
    frames.forEach((f, i) => {
      const n = f.slice(0, 4), vf = (w: number) => `scale=${w}:-2:flags=bilinear` + (labels && existsSync(join(dir, `${n}.txt`))
        ? `,drawtext=fontfile='${FONT}':textfile=${n}.txt:x=6:y=h-th-6:fontsize=13:fontcolor=white:box=1:boxcolor=black@0.6:boxborderw=3` : '');
      run(['-i', f, '-vf', vf(640), '-frames:v', '1', `_lbl/${String(i + 1).padStart(4, '0')}.png`]);
    });
    const fps = playbackFps(frames.length).toFixed(3);
    let size = 0, tries = [[256, 'sierra2_4a'], [64, 'bayer:bayer_scale=5']] as const, how = '';
    for (const [colors, dither] of tries) {
      run(['-framerate', fps, '-i', '_lbl/%04d.png', '-vf', `split[a][b];[a]palettegen=max_colors=${colors}:stats_mode=diff[p];[b][p]paletteuse=dither=${dither}`, '-loop', '0', resolve(out)]);
      size = statSync(out).size; how = `${colors} colors`;
      if (size <= MAX_MB * 1048576) break;
    }
    rmSync(tmp, { recursive: true, force: true });
    return `${out}: ${frames.length}/${all.length} frames, ${(frames.length / +fps).toFixed(1)} s, ${(size / 1048576).toFixed(1)} MB, ${how}${labels ? '' : ', no labels (font missing)'}${size > MAX_MB * 1048576 ? ' WARN: over 15 MB' : ''}`;
  } catch (e: any) {
    return `GIF failed: ${String(e.stderr || e.message || e).split('\n').filter(Boolean)[0]}`;
  }
}

// Recorder used by queue.ts around the job's child: frame every everySec s, sequential (a slow screenshot never overlaps).
// shot() returns the screenshot's path or a failure reason; feed(line) offers log lines for the label.
export function startRecorder(o: { dir: string; cfg: RecordGif; shot: () => Promise<{ file?: string; err?: string }>; log: (m: string) => void }) {
  const re = new RegExp(o.cfg.label ?? DEFAULT_LABEL), t0 = Date.now();
  let label = '', stop = false, n = 0, fails = 0;
  mkdirSync(o.dir, { recursive: true });
  const loop = (async () => {
    while (!stop) {
      const next = t0 + (n + fails + 1) * o.cfg.everySec * 1000;
      while (!stop && Date.now() < next) await new Promise(r => setTimeout(r, 250));
      if (stop) break;
      try {
        const r = await o.shot();
        if (!r.file || !existsSync(r.file)) throw new Error(r.err || 'no file');
        n++;
        const id = String(n).padStart(4, '0'), s = Math.round((Date.now() - t0) / 1000);
        renameSync(r.file, join(o.dir, `${id}.jpg`));
        writeFileSync(join(o.dir, `${id}.txt`), `${id} ${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')} ${slug(label)}`.replace(' -> ', '\n-> ')); // the result sentence on its own line
      } catch (e: any) {
        if (++fails <= 3) o.log(`recordGif: frame failed (${String(e.message ?? e).split('\n')[0]})${fails === 3 ? '; more failures not logged' : ''}`);
      }
    }
  })();
  return {
    feed(line: string) { const m = re.exec(line); if (m) label = m[1] ?? m[0]; },
    async finish(out: string): Promise<string> { stop = true; await loop; return `recordGif: ${n} frames, ${fails} failed; ${n ? stitch(o.dir, out) : 'no GIF'}`; },
  };
}

function selfCheck() {
  const assert = (c: unknown, m: string) => { if (!c) throw new Error(`self-check failed: ${m}`); };
  assert(pick([...Array(400).keys()]).length === MAX_FRAMES && pick([1, 2, 3]).length === 3, 'pick');
  assert(pick([...Array(400).keys()]).at(-1) === 399, 'pick keeps last');
  assert(playbackFps(10) === 10 / 8 && playbackFps(150) === 10 && playbackFps(400) === 400 / 15, 'fps clamp');
  const ok = { correctnessOnly: true, hasProfile: true };
  checkRecordGif({ everySec: 2 }, 'j', ok);
  for (const [g, o] of [[{ everySec: 1 }, ok], [{ everySec: 2, x: 1 }, ok], [{ everySec: 2 }, { ...ok, correctnessOnly: false }], [{ everySec: 2 }, { ...ok, hasProfile: false }], [{ everySec: 2, label: '(' }, ok], [null, ok]] as const) {
    let threw = false; try { checkRecordGif(g, 'j', o); } catch { threw = true; }
    assert(threw, `refuses ${JSON.stringify(g)}`);
  }
  const re = new RegExp(DEFAULT_LABEL);
  assert(re.exec('12:00:00 stove-wall: arm 1 bin 1 route FAILED')?.[1] === 'stove-wall: arm 1 bin 1 route FAILED', 'default label');
  // No ffmpeg on GitHub's ubuntu runner (CI set): the soft failures still checked, the recorder + GIF part needs ffmpeg and is
  // skipped there. On a dev machine a missing ffmpeg stays a failure: repro GIFs need it.
  // mutant: ["ffmpeg never found", "try { execFileSync('ffmpeg', ['-version'], { windowsHide: true, stdio: 'ignore' }); return true; } catch { return false; }", "return false;"]
  const hasFfmpeg = (() => { try { execFileSync('ffmpeg', ['-version'], { windowsHide: true, stdio: 'ignore' }); return true; } catch { return false; } })();
  if (!hasFfmpeg) {
    assert(process.env.CI, 'ffmpeg not on PATH (repro GIFs need it; only CI skips this part)');
    const e = mkdtempSync(join(tmpdir(), 'repro-gif-'));
    try {
      assert(stitch(join(e, 'empty-none'), join(e, 'x.gif')).startsWith('GIF failed'), 'missing dir fails soft');
      assert(stitch(e, join(e, 'x.gif')) === 'no frames, no GIF', 'empty dir: no GIF');
      writeFileSync(join(e, '0001.jpg'), 'not a jpg'); writeFileSync(join(e, '0001.txt'), 'label');
      assert(stitch(e, join(e, 'x.gif'), 'no-such-ffmpeg').startsWith('GIF failed'), 'missing ffmpeg fails soft');
    } finally { rmSync(e, { recursive: true, force: true }); }
    console.log('repro-gif self-check: OK (recorder + GIF part skipped: ffmpeg not on PATH)');
    return Promise.resolve();
  }
  const d = mkdtempSync(join(tmpdir(), 'repro-gif-'));
  try {
    // fake game: recorder takes 5 frames from ffmpeg testsrc jpgs, labels follow the fed lines, stitch makes a GIF
    let k = 0;
    const shot = async () => { const f = join(d, `_src${++k}.jpg`); execFileSync('ffmpeg', ['-hide_banner', '-loglevel', 'error', '-y', '-f', 'lavfi', '-i', `testsrc=size=1280x720:rate=1`, '-frames:v', '1', f], { windowsHide: true, stdio: 'ignore' }); return k === 3 ? { err: 'fake failure' } : { file: f }; };
    const rec = startRecorder({ dir: join(d, 'frames'), cfg: { everySec: 2 }, shot, log: m => console.log('  ' + m) });
    const feeds = ['stove-wall: arm 0 bin 0 route ok', 'stove-wall: arm 1 bin 1 route FAILED'];
    rec.feed(feeds[0]);
    setTimeout(() => rec.feed(feeds[1]), 5000);
    return new Promise<void>(res => setTimeout(async () => {
      const line = await rec.finish(join(d, 'out.gif'));
      console.log('  ' + line);
      assert(/^recordGif: [4-6] frames, 1 failed; /.test(line), 'frame counts (one fake failure logged, job goes on)');
      assert(existsSync(join(d, 'out.gif')) && statSync(join(d, 'out.gif')).size > 1000, 'gif written');
      assert(readFileSync(join(d, 'out.gif')).subarray(0, 3).toString() === 'GIF', 'GIF magic');
      assert(/arm 0 bin 0/.test(readFileSync(join(d, 'frames', '0001.txt'), 'utf8')), 'first label');
      assert(/arm 1 bin 1 route FAILED/.test(readFileSync(join(d, 'frames', `${String(readdirSync(join(d, 'frames')).filter(f => f.endsWith('.txt')).length).padStart(4, '0')}.txt`), 'utf8')), 'later label');
      assert(stitch(join(d, 'empty-none'), join(d, 'x.gif')).startsWith('GIF failed'), 'missing dir fails soft');
      assert(stitch(join(d, 'frames'), join(d, 'x.gif'), 'no-such-ffmpeg').startsWith('GIF failed'), 'missing ffmpeg fails soft');
      rmSync(d, { recursive: true, force: true });
      console.log('repro-gif self-check: OK'); res();
    }, 13000));
  } catch (e) { rmSync(d, { recursive: true, force: true }); throw e; }
}

if (import.meta.filename === process.argv[1]) {
  if (process.argv[2] === '--self-check') await selfCheck();
  else if (process.argv[3]) console.log(stitch(process.argv[2], process.argv[3]));
  else { console.log('usage: node tools/harness/repro-gif.ts <frames dir> <out.gif> | --self-check'); process.exit(2); }
}
