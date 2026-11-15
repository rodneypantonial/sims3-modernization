# Pull request draft for loinyx/Sims3-ApexRadiance

Not opened. Branch: `feature/bridge-rewind` in the local clone (`game-copy/rewind-bridge-1115/apex-repo`), one commit on
release 4.0.1. Fill the Validation section from the `rewind-bridge-1115` results before opening it as a draft PR.
The text below follows Apex's public text policy (third person, no tool names, no clock times).

---

**Title:** `tools: add rewind mode to the RTX Remix bridge`

## What it does

Adds a rewind mode to the bridge for test harnesses. A test host snapshots the game process after a world load and later
puts its memory back, so one load serves many test runs that start from the same state. The game then holds the D3D9
state of the snapshot again; with this patch the bridge server returns to that state too.

- **Client:** at the end of a `Present` it checks a cooperation block (`Local\rewind-coop-<pid>`). On request it sends
  one synchronous `Bridge_Rewind` command, which leaves both command queues empty, and parks until the host is done.
- **Server:** on a snapshot it remembers its handle tables, the device state and the data queue positions. While the
  snapshot is held it defers destroys of the objects alive at it and keeps the old contents of a vertex buffer, index
  buffer or surface before the first upload. On a rewind it puts contents back, releases objects made since, and restores
  tables, render targets, device state and queue positions.
- **Protocol:** one new command, `Bridge_Rewind`, added at the end of the command list so existing numbers stay.

## The flag

`rewindMode = True` in both copies of `bridge.conf`. Default: not set, off. With it off the client makes no cooperation
block and the server never holds a snapshot, so every added code path returns at its first test. The shipped
`bridge.conf` only gains a commented line.

## Files

- `native/remix-bridge/patches/0015-bridge-rewind-mode.patch` (new `util_rewind.h`; changes in `server/main.cpp`,
  `client/d3d9_swapchain.cpp`, `util_commands.h`, `util_circularqueue.h`)
- `native/remix-bridge/README.md`, `native/remix-bridge/conf/bridge.conf`, `docs/features/rtx-remix-bridge.md`

## How to test

1. `native\remix-bridge\build.cmd` from a fresh `src\`: all 15 patches apply, x86 and x64 build.
2. Play with the built pair and the shipped `bridge.conf`: nothing changes.
3. Add `rewindMode = True` to both `bridge.conf` copies and play: nothing changes until a host asks; the server log
   (`rtx-remix\logs\bridge64.log`) shows `[Rewind]` lines only after a request.
4. With the host tool from sims-3-modernization (`tools/harness/rewind`): snapshot in a loaded world, play 20 s, rewind.
   The game returns to the snapshot moment and plays on; the tool's row shows `bridgeRewound 1` and `hashEqual 1`.

## Validation

- Built x86 and x64 with `build.cmd` from a fresh fetch; `tools/public_text_check.py` passes.
- The host tool's side of the protocol passes its test with a stand-in for the bridge client (93 checks).
- In game: TODO from `rewind-bridge-1115` (tested commit, census with the mode on and idle, plan numbers, one rewind).

## Not verified, limits

- Render target contents are not put back: a rewind is exact only for what the game redraws each frame.
- `UpdateSurface`, `UpdateTexture`, `StretchRect`, `ColorFill`, `GetDC`, `GenerateMipSubLevels` and volume uploads after
  the snapshot are counted, not undone. A device reset after the snapshot makes the server refuse the rewind.
- The shared heap (`useSharedHeap`, off) is not covered. The server side has no offline test.

## What it is for

- Crash-triage and live-check runs: many checks from one world load instead of one load per check.
- Renderer regression checks: two builds or settings drawn from the same snapshot and compared by screenshot.
- Shader and material A/B from identical states.
