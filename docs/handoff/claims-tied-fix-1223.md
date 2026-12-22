# claims-tied r15 (2026-12-23)
## Verified (native log order + code)
Thornton Wolff, home 0x6C11001ADE9027C0: `sliced-pagein: begin` / `done` (born row gone) -> `far-wake-home` -> golive -> `clouded-arrive: loading ... action=far-next-tick` -> `far-take reason=6` (CloudedArrive kCaFarReason: arrival on a not-yet-loaded lot) -> `sliced-pagein: activated` -> `recloud in` (census equal) -> `far-held`. No later `recloud out`. Home was IN at the check: mod fault.
Cause: unloaddesimhomewake (FarSimT4.cs) tested only CbIndex, which reads "in" while the sliced page-in still runs. Retaken from own home: no sUhFrom, home never goes out again, held for good.
## Fix
FarSimT4.cs: home wake and refusal-release wake use `UnloadDesimCore.HomeNotIn(CbIndex >= 0, SpiLoading)`. Offline cases in UnloadDesimTest.cs. Same switches. No new counter.
## Not done
- Ledger diff line (home out / no placeholder / hold reason / age): needs a mod read-back + npc-ledger.ts. No acceptance change wanted (home was in).
- Rerun queue: copy far-claims-tied-rerun16-1222.json as rerun17, new fixesPackage build of this branch + its version pins, dry-run, test-audit.
- Audit only partial. Record makers: UhHoldAtLoad, UhTick held, DirectSave kHoldFar, FarSimT4 placeholder-to-take and orphan-placeholder. Inferred gaps, not proven: (a) DirectSave kHoldFar or placeholder takes where the home stays in, or a visitor's home stays in (no sUhFrom): only an approach wakes them; (b) any other arrival take from a paging-in own home that is loaded before the take confirms (sUhHomeOut never set; a take-time flag is forbidden by the rerun12 source-shape check). Destroy sites (FadeOut/Destroy) not walked one by one.
- Mod not built. In-game unproven.
