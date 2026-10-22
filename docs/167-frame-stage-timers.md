# 167. Main-loop stage timers per presented frame

Gap #1 of docs/162: a slow presented frame (camera stutter) had a length but no cause. `tools/harness/frame-times.js` now times every main-loop stage of docs/41 §3 inside the frame interval it already records, with no thread suspended, so each frame > 50 / 100 / 300 ms gets a lead stage. Built and dummy-tested 2026-10-22; **not run in game**.

## 1. What is measured

Per presented frame (`Frame_RenderAndPresent 0xEC9F00` with present = 1, the existing record), the interval from the previous presented frame's start to this one's start (`frameMs`) is split into:

| Column | Stage | Hook | Accepted when |
|---|---|---|---|
| `loadMs` | load-state tick | `LoadState_Update 0xEC6C30` | return address `0xECA9B9` (MainLoop call at `0xECA9B4`) |
| `idleMs` | inactive `Sleep(10)` | `App_IdleIfNotForeground 0x5887A0` | return `0xECA9ED` |
| `svcMs` | engine services main slot `+0x1C` | `ServiceList_Update` thunk `0x588E00` (-> `0x59ED20`) | return `0xECAA55` |
| `consumeMs` | sim-to-render consume (inside `svcMs`) | `FrameDb_ConsumeAndInterpolate 0x693780` | main thread |
| `captureMs` | video capture frame | `VideoCapture_RenderFrame 0x9DE140` | return `0xECAADC` |
| `rcbMs` | render callback, present = 0 (inside `captureMs`) | `Frame_RenderCallback 0xECA030` (called through `call [ebp+8]` at `0x9DE2E7`) | main thread |
| `beginMs` | `Renderer_BeginFrame 0x6EBB70` | entry | return `0xECAAEE` |
| `drawMs` | frame entry to Present entry (BeginScene, UI tree + 3D scene, capture grab) | computed | - |
| `presentMs` | `Device_EndSceneAndPresent 0x611760` (vsync, DXVK cap and queue, GPU) | entry | return `0xEC9FBA` |
| `postMs` | Present return to frame return: **S3SS Precise limiter** (its 9-byte patch at `0xEC9FBA`-`0xEC9FC2` runs there) and the inactive `SleepEx(30)` at `0xEC9FD1` | computed | - |
| `endMs` | `Renderer_EndFrame 0x6E8810` (`JobManager_Wait` on the frame jobs) | entry | return `0xECAB0C` |
| `otherMs` | `frameMs` minus the top-level stages: `GameClock_FrameTick`, `Canvas_ApplyPendingMode`, `0xC0FD60`, the loading-cap spin (iterations that skip rendering), and any stage left unhooked | computed | - |
| `consumes`, `tryFail`, `notReady` | consume calls; of them returned before `FrameDb_GetReadPair 0x593440` (TryEnter on `+0x48` failed, or `+0xF8` set: `0x6937B5` branch) and read a pair but never drained (newest frame not ready, `0x6937D9` branch) | `0x593440` counted inside the consume | main thread |
| `drains`, `msgs` | `FrameDb_DrainEvents 0x5937B0` calls and render messages run (its return value: the message counter at `[esp+0x10]` goes to eax at `0x5938FA`, markers not counted) | entry + return value | main thread |

All addresses, call sites and prologue bytes [verified, Steam 1.67 disassembly 2026-10-22]. Stage columns are inclusive as hooked; `freeze-report.ts` turns them exclusive (services minus consume, capture minus render callback). The top-level stages plus `otherMs` add up to `frameMs` exactly (dummy check). `presentMs` + `postMs` of frame N's call land in frame N+1's interval, which is the interval they lengthen.

## 2. Hook safety

- One CModule (`stage_enter` / `stage_leave`, stage id as listener data) next to the existing frame hook: no JS on the main thread, no thread suspended, no lock taken [verified, code].
- The call-site filter (return address) keeps each function's other callers out (`0x588E00`, `0x6EBB70`, `0x6E8810` have callers outside MainLoop; the scene window `0x7EB6D0` also calls Begin/EndFrame, docs/41 §2.1). Nested consume / drain / read pair / render callback are taken on the main thread only.
- A stage call that straddles a frame start (a present = 1 frame from the window-message path `0xECA2A0` nested in services) is clipped at that start, so a frame never gets more stage time than its interval.
- Every prologue is compared with the expected bytes before attaching. A mismatch (ts3native `[Verify]` `fdbConsume` detours `0x693780` when its `VF_COSTS` flag is on, docs/68 line `[Verify]`; any S3SS/S3PP or other session's detour) leaves that stage unhooked, logs `stage NOT hooked ...`, and writes `na` in its column; the frame hook itself still refuses the whole script on a mismatch as before. None of the 12 sites is patched by S3SS 1.6.3, S3PP or another ts3native section (docs/68 grep 2026-10-22); DXVK patches nothing in `TS3W.exe`. `hook-sites.ts --check` stays clean (it scans ts3native sources; this is a Frida harness script).
- Dummy test `tools/probe/frame-stages-test.py` (32-bit ping.exe, never the game; stubs with the game's shapes: thiscall `ret 4` frame, `ret 0x14` drain returning the count, nested present = 0 frame in the render callback, a second call site of the load stub, a second thread calling consume): **PASS** 2026-10-22 [verified]. Every column within its sleep +0.3..+3 ms, sum = `frameMs`, nesting, the second call site and the other thread ignored, consume counters for normal / TryEnter failed / not ready, refused stage `na` + logged, and unload while the main thread sleeps 2 s inside services (dummy alive, both threads looping).

## 3. Cost

Dummy loop with no sleeps, hooks on vs off: **~4.8 us per frame** for 13 hooked calls + the frame hook (17 ns -> 4.8 us per iteration) [verified, dummy]. At 30-60 FPS that is 0.01-0.03% of the main thread. In game the frame has the same 12-13 hooked calls (services, consume, read pair 1-3x, drain, begin, present, end, load, idle; capture only while capturing) [inferred: count from the code paths].

## 4. Output and report

- `<tag>-<secs>-frames.csv` gains `loadMs,idleMs,svcMs,consumeMs,captureMs,rcbMs,beginMs,drawMs,presentMs,postMs,endMs,otherMs,consumes,tryFail,notReady,drains,msgs` after the old five columns. Readers that map by header name (`tests-be.ts`, `hitch-ab.ts`, `freeze-report.ts`) are unaffected.
- `freeze-report.ts`: section **Slow frames by stage**: per exclusive stage, the number of real frames > 50 / 100 / 300 ms it leads, its ms in frames >= 100 ms (share) and its median per frame; frames >= 100 ms with consume skipped (TryEnter failed), no ready sim frame, or no consume call; then the worst frames >= 100 ms with lead stage, the next two stages and the consume counters. Same real/excluded split as the frame stats (`exclusion()` of `worst-hitches.ts`: first minute, profiler edge, repro steps, samplers, agent calls drop the frame). Older frames.csv files print "no stage columns". Exports `STAGES`, `frameStages`, `leadStage`; existing exports unchanged.

## 5. How to read it

| Lead stage | Points to | Next step |
|---|---|---|
| present | GPU, vsync, DXVK frame queue / cap | DXVK HUD frametimes, GPU load; not a main-thread CPU problem |
| after present | S3SS Precise limiter (or unfocused `SleepEx(30)`; check `fg`) | S3SS FPS cap settings |
| end-frame job wait | frame jobs not done: on `JobThread0` or the sim thread's unbudgeted pump (docs/41 P3) | sim stack at that QPC time: is the sim thread inside a render job |
| services / consume | main-slot services (job pump, world, scene update) / message drain under `+0x48` (docs/41 P2: `msgs` per frame) | `--mainstack` samples split by docs/41 §7 buckets |
| draw / begin frame | scene and UI draw, pre-passes | docs/46-48 render jobs, culling |
| other | loading cap (10 FPS gate, docs/41 P5) or an unhooked stage | check the log for `stage NOT hooked` |

`tryFail` > 0 in a slow frame = the sim held `+0x48` at that moment (a publish or triple-buffer sync, docs/41 S1); the main thread skipped the consume, it did not wait [verified, code: `TryEnterCriticalSection`].

## 6. Open

- Game run: one `bp-freeze-pan` style job with the profiler on, then `freeze-report.ts <tag>` (ledger §262).
- Frames from the window-message path (`0xECA2A0`) are recorded like any presented frame; their stage split covers only what ran since the previous frame start.
