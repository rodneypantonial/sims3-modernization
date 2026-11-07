---
name: ts3-repro-gif
description: Show how a repro works as a low-quality GIF stitched from screenshots of a correctness repro job (queue key recordGif), or stitch an existing frames folder. Use for "GIF of the repro", "record the repro", "stitch the frames".
---
# Repro GIF

Frames come from the probe's `screenshot` command (the game's own key C posted to the window; never focuses it). Queue job key, correctness jobs only (`noiseCheck: false`, no `profile.repros`; refused on timing jobs):

```
"recordGif": { "everySec": 2, "label": "(stove-wall: .*)$" }   # label regex group 1 = last matching ts3native.log line, burnt into each frame
```

queue.ts writes `probe-out/queue/<queue>-<date>-<job>-frames/NNNN.jpg` and `<queue>-<date>-<job>.gif` (git-ignored; never commit). Stitch by hand (ffmpeg on PATH, ~480 px, 8-15 s, < 15 MB):

```
node tools/harness/repro-gif.ts <frames dir> <out.gif>
node tools/harness/repro-gif.ts --self-check
```

A failed frame or ffmpeg run logs a line and never fails the job. Do not start the game or cycle.ts to try it.
