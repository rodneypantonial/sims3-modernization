# 367. Atlas world-view pan stutter: measure first (2026-11-28, built + run once per arm, one sample each)

Report (Rodney, 2026-11-28): zoomed out on the stitched 4096 m world `AtlasCawStitchedWN*_4096`, panning the camera stutters a bit. Mouse input or real frame stutter? No fix before the numbers.

## 1. What was built
- Agent command `camera_line {x0,z0,x1,z1,speed?,height?,pitchDeg?,seconds?}` (ts3agent, `CameraLineHandlers.cs`; also `{status:true}` / `{stop:true}`). No mouse: the camera target ping-pongs on a line at `speed` m/s (default 200) by wall clock, camera 600 m up at 60 deg, 60 s, with 5 s still before and after. It moves only the camera (`SetPositionAndTarget`); no Sim, lot or save is touched, so no household exemption applies.
- Status gives the three segments in the `camera_sweep` shape (so `camera-sweep-report.ts` and `profile-world.ts` split `frames.csv` and Apex `FrameTimeline.csv` by segment), plus `stats`: per set `dt` (sim-thread ms between camera sets) p50/p99/max, step in metres p50/p99/max, and the gap between the position set and the position read back (the game clamping the camera).
- Verdict rule: real stutter = a frame over 2x the median (Apex rule column `apexDefHitches`, also >25/50/100 ms counts) or uneven steps (`dt` p99 or step p99 over 2x p50) during `pan`. Otherwise it is input or mouse smoothing. Camera steps are wall-clock exact, so uneven steps mean the sim thread stalled between sets; the render side is the frame series.
- Repros `atlas-pan-line-4096` (z=2048, x 200..3900) and `atlas-pan-line-sv` (control, vanilla Sunset Valley, 150..900 on z=512; the SV extent is [inferred]). Queue `atlas-pan-stutter-1128.json`: control first, then stitched. Both are `run.profile` with `loadWorld`, 4 min, correctness + measurement, one sample each, needs a quiet machine. Dry-run OK.
- Build `ts3agent.package.pan1128`. Harness change on this branch: `profile-world.ts` and `camera-sweep-report.ts` accept `camera_line` (merge only between game runs). No native counters were added: existing frame series, Apex timeline and the agent stats are used. Cause correlation per frame (lot streaming `0xC6C290`, imposter and texture loads, GC) is the follow-up if a hitch shows: use `frame-lead.ts` and the `[Atlas]` / stream lines of the same window.
- Not built: synthetic mouse-drag arm (no SendInput helper in the harness [verified by grep of tools/harness]); Atlas on/off arm on 2048.


## 1b. Result (2026-11-28, one 60 s pan per arm, not a quiet-machine timing, queue atlas-pan-stutter-1128, both PASS)
| arm | pan frames | p50 ms | p99 | p99.9 | max | > 50 ms | > 100 ms | camera dt max (sim thread) |
|---|---|---|---|---|---|---|---|---|
| Sunset Valley (control) | 3309 | 16.8 | 37.3 | 78.7 | 424 | 10 | 1 | 94 ms |
| stitched WN 4096 | 3098 | 16.7 | 37.1 | 94.8 | 2611 | 22 | 3 | 4547 ms |
- Verdict: REAL stutter on the stitched world, not only input [verified, measured]. Median and p99 equal the control; the tail is worse: two render freezes of 2.4 to 2.6 s (at 4.2 s and 56 s into the pan), 22 frames over 50 ms (control 10). Camera steps stay even by wall clock; the sim-thread camera task saw a 4.5 s gap, and the sim hitch log shows 2.9 to 4.5 s Sim / RoleMan script ticks (`threaded`, `locomotion`) at 28, 38, 42, 52 s that are NOT the render freezes (different times).
- Top cause: not decided [inferred]. Sim script ticks stall the sim thread but not the render frames; the two render freezes (4.2 s, 56 s) match no counter in this run (no GC mark, no route wait). Candidates left: lot streaming / imposter loads at the pan start and far end, or the Remix bridge present. Needs the next run with `WorldManager_ScoreAndStreamLots` (0xC6C290) and texture-load counters per frame (not built; new counters go behind an off-by-default switch).
- Caveat [verified]: the game clamps the camera. Set-read gap is 558 to 582 m: the requested 600 m height is not reached (distEnd 400 m SV, 110 m stitched), so this is not the player's far world view. The stitched arm ran at 110 m camera distance, which streams more than a far view. Next run: use the `camera` command's far view pose or a clamp-aware height.

## 2. Plan if real (nothing built; [inferred] until the numbers)
1. Lot streaming: spread `WorldManager_ScoreAndStreamLots` (`0xC6C290`) work over frames with a per-frame budget; prefetch lots and imposters ahead of the pan direction.
2. Move stream decode and texture upload work off the sim/render thread (our lane; docs/278 stream priority).
3. GC timing: schedule collections off camera motion where the counters show GC in the hitch frames.
4. Renderer-side (Apex area, proposal only): present-time spikes in the RTX Remix bridge, imposter texture uploads.

## 3. NVIDIA Smooth Motion
- Driver-level frame generation (AI, no game integration), works with DirectX 11/12 and Vulkan [verified from secondary reports, [Tom's Hardware](https://www.tomshardware.com/pc-components/gpus/nvidia-adds-vulkan-compatibility-to-smooth-motion-frame-generation-complete-with-a-boost-for-emulators), [Vulkan.org](https://vulkan.org/news/auto-23676-574fc4d693c51106906cc0287881e870)].
- GPU support: RTX 40 and RTX 50 only; the RTX 30 series is not supported, so Rodney's laptop GPU cannot use it [community-reported by several sources, no official NVIDIA support page found].
- With the RTX Remix bridge: the bridge is a Vulkan path, so it would be eligible on an RTX 40/50 [inferred, untested]. It would not hide sim-thread stutter anyway (generated frames repeat the sim state).
