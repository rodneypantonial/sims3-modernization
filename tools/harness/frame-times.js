// Frame-time recorder for TS3W.exe (Steam build, SHA-256 10b2423e...0609), loaded by tools/harness/tests-be.ts (tests B, C)
// and profile-world.ts (docs/162).
// Hooks FUN_00ec9f00(bool present) (0xEC9F00-0xEC9FDE, __thiscall, RET 4), verified in Ghidra 2026-10-13 (docs/04 F19):
//   - BeginScene (0x611620, device vtable +0xA4), scene render, StreamHost flush, then with present != 0 EndScene + Present
//     (0x611760 -> 0x611680, vtable +0xA8 / +0x44), then the inactive-window ~30 FPS sleep at 0xEC9FBA (S3SS Smooth Patch
//     anchor: S3SS jumps out there and back; the prologue stays intact). No tail calls, no other exits.
//   - Callers: the main loop FUN_00eca960 (entry -> __tmainCRTStartup -> 0xECBE30 -> 0xECBD00 -> 0xECA960, so the main/render
//     thread, not the sim thread) calls it with present = 1 once per loop iteration at 0xECAAFC; the window-message path
//     0xECA2A0 also with 1; the callback 0xECA030 (run by 0x9DE140 earlier in the same iteration) with present = 0, which
//     renders without presenting. Only present = 1 calls are frames; present = 0 calls are counted, not recorded.
// Stage timers (docs/167): entry hooks on the MainLoop callees of docs/41 §3, each accepted only from its MainLoop call site
// (return address, so the same function called from elsewhere is not counted) or, for the nested ones, only on the main
// thread. Every prologue is checked byte for byte; a mismatch (detoured by ts3native [Verify], S3SS, another session) leaves
// that stage unhooked, logged, and its column `na`. Byte and call-site addresses verified in the Steam 1.67 disassembly
// 2026-10-22 (docs/167 §2). Stage times are summed per frame interval [previous presented frame's start, this one's start],
// so they explain frameMs; a stage call that straddles a frame start (a nested present from the window path) is clipped.
// The hook is a CModule: the main thread never takes Frida's JS lock, so the probe's samplers (which suspend the sim thread,
// possibly while it holds that lock in stutter-profile.js) cannot stall a frame or deadlock with it. No thread is suspended.
// Output <out>: CSV per presented frame: epochMs,qpcMs,frameMs,workMs,fg, then the stage columns (STAGE_COLS below).
// qpcMs = QueryPerformanceCounter in ms at the call (the clock stutter-profile.js stamps sim hitches with), frameMs = time
// since the previous frame started, workMs = time inside the call (render + Present, incl. DXVK's frame cap and S3SS's
// limiter), fg = 1 when the game window had focus (unfocused, the game caps itself at ~30 FPS, so B numbers only count with
// fg = 1). Stage ms are inclusive (svcMs contains consumeMs, captureMs contains rcbMs); otherMs = frameMs minus the top-level
// stages (clock tick, mode apply, loading-cap spin, 0xC0FD60 and every unhooked stage). consumes / tryFail / notReady =
// FrameDb_ConsumeAndInterpolate calls, of them skipped before reading a pair (TryEnterCriticalSection(+0x48) failed or
// +0xF8 set) and skipped with no ready frame (sim late); drains / msgs = FrameDb_DrainEvents calls and render messages run.
'use strict';

const FRAME = [0xec9f00, '83 ec 20 56 e8 b7 43 74']; // sub esp,20h; push esi; call 0x60E2C0 (graphics device)
const N = 8192; // ring slots: ~2 min at 60 FPS, drained every 250 ms
// [column, function, expected first bytes, MainLoop return address (0 = any caller, main thread only)]; index = C stage id.
// draw / post have no hook: draw = frame entry -> Present entry, post = Present return -> frame return (S3SS Precise limiter
// at 0xEC9FBA and the inactive SleepEx(30)).
const STAGES = [
  ['load', 0xec6c30, '56 8b f1 8b 4e 04', 0xeca9b9],              // LoadState_Update, call at 0xECA9B4
  ['idle', 0x5887a0, '51 ff 15 f8 58 f9 00', 0xeca9ed],           // App_IdleIfNotForeground (Sleep(10)), call at 0xECA9E8
  ['svc', 0x588e00, 'd9 44 24 08 8b 0d f4 e3', 0xecaa55],         // ServiceList_Update thunk -> 0x59ED20, call at 0xECAA50
  ['consume', 0x693780, '83 ec 54 53 57', 0],                     // FrameDb_ConsumeAndInterpolate (from 0x6E3653); [Verify] fdbConsume may own it
  ['capture', 0x9de140, '55 8b ec 83 e4 f0', 0xecaadc],           // VideoCapture_RenderFrame, call at 0xECAAD7
  ['rcb', 0xeca030, '57 8b 7c 24 08', 0],                         // Frame_RenderCallback (present = 0), via call [ebp+8] at 0x9DE2E7
  ['begin', 0x6ebb70, '51 56 8b f1 80 be 90 02', 0xecaaee],       // Renderer_BeginFrame, call at 0xECAAE9
  ['draw', 0, '', 0],
  ['present', 0x611760, '6a 00 6a 00 6a 00', 0xec9fba],           // Device_EndSceneAndPresent, call at 0xEC9FB5
  ['post', 0, '', 0],
  ['end', 0x6e8810, '53 56 8b f1 e8 f7 ca 2f', 0xecab0c],         // Renderer_EndFrame (JobManager_Wait), call at 0xECAB07
  ['readpair', 0x593440, '56 57 8b 79 68', 0],                    // FrameDb_GetReadPair: first call after a successful TryEnter
  ['drain', 0x5937b0, '51 53 55 8b 2d 2c 51 f9', 0],              // FrameDb_DrainEvents, returns the message count (eax at 0x5938FA)
];
const NS = 11; // timed stages (0..10); 11, 12 only count
const TOP = ['load', 'idle', 'svc', 'capture', 'begin', 'draw', 'present', 'post', 'end']; // not nested in another stage
const STAGE_COLS = 'loadMs,idleMs,svcMs,consumeMs,captureMs,rcbMs,beginMs,drawMs,presentMs,postMs,endMs,otherMs,consumes,tryFail,notReady,drains,msgs';
const REC = 72; // sizeof(Rec)

const k32 = Process.getModuleByName('kernel32.dll');
const QPC = k32.getExportByName('QueryPerformanceCounter');
const qpc = new NativeFunction(QPC, 'int', ['pointer']);
const qpf = new NativeFunction(k32.getExportByName('QueryPerformanceFrequency'), 'int', ['pointer']);
const qbuf = Memory.alloc(8);
qpf(qbuf);
const ticksPerMs = Number(qbuf.readS64()) / 1000;
const nowMs = () => { qpc(qbuf); return Number(qbuf.readS64()) / ticksPerMs; };
const epoch0 = Date.now(), q0 = nowMs();

const u32 = Process.getModuleByName('user32.dll');
const getFg = new NativeFunction(u32.getExportByName('GetForegroundWindow'), 'pointer', []);
const getPid = new NativeFunction(u32.getExportByName('GetWindowThreadProcessId'), 'uint32', ['pointer', 'pointer']);
const pidBuf = Memory.alloc(4);
function foreground() { const h = getFg(); if (h.isNull()) return 0; getPid(h, pidBuf); return pidBuf.readU32() === Process.id ? 1 : 0; }

const C = `
#include <gum/guminterceptor.h>
#define N ${N}
#define NS ${NS}
enum { S_LOAD, S_IDLE, S_SVC, S_CONS, S_CAP, S_RCB, S_BEGIN, S_DRAW, S_PRES, S_POST, S_END, X_READPAIR, X_DRAIN };
typedef struct { gint64 start, end; guint32 st[NS]; guint32 msgs, cnt, pad; } Rec; /* 72 bytes */
/* main thread only after main_tid is set; JS reads the first 4 words and writes ret[] */
typedef struct {
  guint32 head, main_tid, other_thread, no_present;
  guint32 ret[16];
  guint32 acc[NS], msgs, cnt;   /* since the last presented frame's start */
  guint32 snap[NS], snap_msgs, snap_cnt;
  guint32 rp, dr, cons_rp, cons_dr;
  gint64 frame_t, pres_in, pres_out;
} G;
extern int __attribute__((stdcall)) QueryPerformanceCounter (gint64 * t);
/* in JS-allocated memory: CModule's own data is not writable on Windows (dummy run, 2026-10-13) */
extern volatile G g;
extern Rec recs[N];

/* cnt bytes: consumes, tryFail, notReady, drains (saturating) */
static void bump (int shift) { if (((g.cnt >> shift) & 0xff) != 0xff) g.cnt += 1u << shift; }

void onEnter (GumInvocationContext * ic) {
  gint64 * s = GUM_IC_GET_INVOCATION_DATA (ic, gint64);
  guint32 tid = gum_invocation_context_get_thread_id (ic);
  int i;
  *s = 0;
  if (g.main_tid == 0) g.main_tid = tid;
  if (tid != g.main_tid) { g.other_thread++; return; }
  if (gum_invocation_context_get_nth_argument (ic, 0) == NULL) { g.no_present++; return; }
  QueryPerformanceCounter (s);
  for (i = 0; i < NS; i++) { g.snap[i] = g.acc[i]; g.acc[i] = 0; }
  g.snap_msgs = g.msgs; g.snap_cnt = g.cnt; g.msgs = 0; g.cnt = 0;
  g.frame_t = *s; g.pres_in = 0; g.pres_out = 0;
}

void onLeave (GumInvocationContext * ic) {
  gint64 * s = GUM_IC_GET_INVOCATION_DATA (ic, gint64);
  gint64 end;
  guint32 h;
  int i;
  if (*s == 0) return;
  QueryPerformanceCounter (&end);
  h = g.head % N;
  recs[h].start = *s;
  recs[h].end = end;
  for (i = 0; i < NS; i++) recs[h].st[i] = g.snap[i];
  recs[h].msgs = g.snap_msgs;
  recs[h].cnt = g.snap_cnt;
  g.head++; /* x86 keeps store order: the record is written before head moves */
  /* this call's draw / Present / after-Present parts belong to the next frame interval */
  if (g.pres_out > *s && g.pres_in >= *s) {
    g.acc[S_DRAW] += (guint32) (g.pres_in - *s);
    g.acc[S_PRES] += (guint32) (g.pres_out - g.pres_in);
    g.acc[S_POST] += (guint32) (end - g.pres_out);
  } else g.acc[S_DRAW] += (guint32) (end - *s);
}

void stage_enter (GumInvocationContext * ic) {
  guint32 i = GPOINTER_TO_UINT (gum_invocation_context_get_listener_function_data (ic));
  gint64 * s = GUM_IC_GET_INVOCATION_DATA (ic, gint64);
  *s = 0;
  if (g.ret[i] != 0 && GPOINTER_TO_UINT (gum_invocation_context_get_return_address (ic)) != g.ret[i]) return;
  if (g.main_tid == 0 || gum_invocation_context_get_thread_id (ic) != g.main_tid) return;
  if (i == X_READPAIR) { g.rp++; return; }
  if (i == X_DRAIN) { *s = 1; return; }
  QueryPerformanceCounter (s);
  if (i == S_PRES) g.pres_in = *s;
  else if (i == S_CONS) { g.cons_rp = g.rp; g.cons_dr = g.dr; }
}

void stage_leave (GumInvocationContext * ic) {
  guint32 i = GPOINTER_TO_UINT (gum_invocation_context_get_listener_function_data (ic));
  gint64 * s = GUM_IC_GET_INVOCATION_DATA (ic, gint64);
  gint64 end;
  if (*s == 0) return;
  if (i == X_DRAIN) { g.dr++; bump (24); g.msgs += GPOINTER_TO_UINT (gum_invocation_context_get_return_value (ic)); return; }
  QueryPerformanceCounter (&end);
  if (i == S_PRES) { g.pres_out = end; return; }
  g.acc[i] += (guint32) (end - (*s > g.frame_t ? *s : g.frame_t));
  if (i == S_CONS) {
    bump (0);
    if (g.rp == g.cons_rp) bump (8);        /* returned before FrameDb_GetReadPair: TryEnter failed or +0xF8 set */
    else if (g.dr == g.cons_dr) bump (16);  /* pair read, no drain: newest frame not ready */
  }
}
`;

const gmem = Memory.alloc(512), recs = Memory.alloc(N * REC); // zeroed
const ST = i => gmem.add(4 * i).readU32();
let cm = null, file = null, listener = null, timer = null, read = 0, frames = 0, lost = 0, last = 0, fg = 1, lastFg = 0;
const stageListeners = [], hooked = new Set();
const r2 = x => Math.round(x * 100) / 100;
const hexAt = (p, n) => Array.from(new Uint8Array(p.readByteArray(n))).map(b => b.toString(16).padStart(2, '0')).join(' ');

function stageCols(rec, frameMs) {
  const v = STAGES.slice(0, NS).map(([name], i) => {
    if (name === 'draw' ? false : name === 'post' ? !hooked.has('present') : !hooked.has(name)) return NaN;
    return rec.add(16 + 4 * i).readU32() / ticksPerMs;
  });
  const top = TOP.reduce((s, name) => { const x = v[STAGES.findIndex(st => st[0] === name)]; return Number.isNaN(x) ? s : s + x; }, 0);
  const cnt = rec.add(64).readU32();
  const cons = hooked.has('consume');
  return [...v.map(x => Number.isNaN(x) ? 'na' : r2(x)), r2(Math.max(0, frameMs - top)),
    cons ? cnt & 0xff : 'na', cons && hooked.has('readpair') ? (cnt >>> 8) & 0xff : 'na', cons && hooked.has('readpair') && hooked.has('drain') ? (cnt >>> 16) & 0xff : 'na',
    hooked.has('drain') ? cnt >>> 24 : 'na', hooked.has('drain') ? rec.add(60).readU32() : 'na'].join(',');
}

function drain() {
  const head = ST(0);
  if (head - read > N) { lost += head - read - N; read = head - N; last = 0; } // overwritten: restart the frame chain
  const out = [];
  for (; read !== head; read++) {
    const rec = recs.add((read % N) * REC);
    const t = Number(rec.readS64()) / ticksPerMs, end = Number(rec.add(8).readS64()) / ticksPerMs;
    if (last) { out.push(`${Math.round(epoch0 + t - q0)},${r2(t)},${r2(t - last)},${r2(end - t)},${fg},${stageCols(rec, t - last)}\n`); frames++; }
    last = t;
  }
  if (out.length) { file.write(out.join('')); file.flush(); }
  const n = nowMs();
  if (n - lastFg >= 1000) { fg = foreground(); lastFg = n; }
}

// addrs (dummy test only, never for the game): { frame: [addr, bytes], <stage>: [addr, bytes, ret] } replaces the table
function install(out, addrs) {
  if (!addrs && !Process.getModuleByName('TS3W.exe').base.equals(ptr(0x400000))) throw new Error('TS3W.exe not at 0x400000');
  const frame = addrs?.frame ?? FRAME;
  const p = ptr(frame[0]);
  const got = hexAt(p, 8);
  if (!got.startsWith(frame[1])) throw new Error(`frame fn @ ${p}: bytes ${got}, expected ${frame[1]} (hooked by another session, detoured, or a different build)`);
  cm = new CModule(C, { QueryPerformanceCounter: QPC, g: gmem, recs });
  file = new File(out, 'w');
  file.write(`epochMs,qpcMs,frameMs,workMs,fg,${STAGE_COLS}\n`);
  fg = foreground();
  // stage hooks first: a frame without its stages would read as all 'other'
  const refused = [];
  STAGES.forEach(([name, fn, bytes, ret], i) => {
    const [a, b, r] = addrs ? (addrs[name] ?? [0]) : [fn, bytes, ret];
    if (!a) return;
    const sp = ptr(a), have = hexAt(sp, 8);
    if (!have.startsWith(b)) { refused.push(`${name} @ ${sp}: bytes ${have}, expected ${b}`); return; }
    gmem.add(16 + 4 * i).writeU32(r);
    stageListeners.push(Interceptor.attach(sp, { onEnter: cm.stage_enter, onLeave: cm.stage_leave }, ptr(i)));
    hooked.add(name);
  });
  listener = Interceptor.attach(p, cm);
  timer = setInterval(drain, 250);
  console.log(`[frames] hooked ${p} (CModule) -> ${out}; window ${fg ? 'focused' : 'NOT focused'}; stages ${[...hooked].join(' ')}`);
  for (const x of refused) console.log(`[frames] stage NOT hooked (prologue changed: detour of ours, S3SS or another session): ${x}`);
  // crash triage (freeze-pan 2026-10-22, eip 0x409205EA in no module): name where our code lives so a fault eip can be matched
  const syms = Object.entries(cm).filter(([, v]) => v instanceof NativePointer).map(([k, v]) => `${k}=${v}`).join(' ');
  const frida = Process.enumerateModules().filter(m => /frida/i.test(m.name)).map(m => `${m.name} ${m.base}+0x${m.size.toString(16)}`).join(', ');
  console.log(`[frames] cmodule ${syms}; frida modules: ${frida || 'none listed'}`);
}

rpc.exports = {
  init(stage, parameters) { install(parameters.out, parameters.addrs); }, // throws on a frame prologue mismatch: nothing gets hooked
  dispose() {
    if (!listener) return;
    clearInterval(timer);
    for (const l of stageListeners) l.detach();
    listener.detach();
    Interceptor.flush();
    // Cheap guard: the render thread may still be inside the CModule hook. The end-of-B crashes (bp-cur, 2026-10-13) were
    // not this: they were two frida-agents unloading in load order (FIFO); tests-be.ts now detaches the profiler first.
    Thread.sleep(0.5);
    drain();
    file.close();
    console.log(`[frames] ${frames} frames on thread ${ST(1)}, ${ST(3)} render calls without present, ` +
      `${ST(2)} calls from other threads, ${lost} lost`);
  },
};
