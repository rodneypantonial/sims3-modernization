# Handoff: gnome state difference on re-cloud (hhaway mv), 2026-12-22

Branch `bugfix/cl-gnome-state-1222` from 799ebf9a3f. NOT BUILT, NOT RUN in game.

## Finding
- [verified, log] Job mv of `clouded-sweep-venues-hhaway-rerun2-1220`, lot 0x08F3004CBB58CD90, `recloud in` line in its ts3native.log:
  `census=equal objects=235/235 ... pose=equal state=differs fields=2297 n=4 [MagicGnomeBase.mCanKick x2, MagicGnomeBase.mCurrentModelName x2]`. That is the full list; the sweep row was cut at 160 characters.
- [verified, decompile] `MagicGnome.OnStartup` calls `ChangePose(GetRandomMagicGnomePose())`; `ChangePose` sets exactly these two fields. `GameObject.Init` calls `OnStartup` for `postLoad` too, so a vanilla save and load picks a new pose as well.
- [inferred] The two objects are `MagicGnome` or a subclass: the log names the declaring class, not the object class. Of the classes read, only this one changes the pose at startup.
- A gnome on a clouded lot can therefore stand in another pose after each re-cloud, not only after a load. No save data beyond the pose changes. Not restored, same rule as docs/370 §186.

## Build used by the job
- Pinned `ts3fixes.package.cl-recloud-keepnear-1220b-steam167` (registry sha256 = file on disk, built at 0aa9d3d09c). `mods/ts3fixes/src` is identical at 0aa9d3d09c and 799ebf9a3f, so STALE-PIN hid no fix of this lane. No separate read-back of the loaded ts3fixes package was found.
- No commit on any ref changes `mCanKick` or `mCurrentModelName` handling in `mods` or `tools`.

## Queue PASS against verdict MISMATCH
- `recloudInOk` (clouded-sweep.ts) checks census and pose only, not `state=`. `verdict.ts` `misLine` flags `state=differs`. The verdict is right that a difference exists; the pass stands because the difference is EA's random pose.
- Open: a real `state=differs` still passes the sweep; only verdict.ts shows it.

## Change
- `RecloudCore.RerolledAtStartup`: the two fields are not captured on `MagicGnome` and its subclasses. Other magic gnomes and all other gnome fields still count.
- The sweep row keeps 400 characters instead of 160.
- Ran: RecloudTest compiled and run once, the 2 new mutants, clouded-sweep self-check. Full selftest and gate: not run.

## Next
1. After the clouding fold: `node tools/selftest-all.ts` and the gate on this branch.
2. Build and register ts3fixes (`--lineage cl-recloud-keepnear`), rerun mv only; expect `state=equal` on this lot. No rerun queue is written: it needs the build name.
3. `propagate.ts add` not run. The fix needs a fold: no queued branch has it.
