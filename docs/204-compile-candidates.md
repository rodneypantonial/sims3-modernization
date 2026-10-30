# 204. Compile candidates: never-yielding managed time

Written 2026-10-30. Static, from existing runs: no build, no game run, no queue. Question (Rodney): how much sim-thread interpreter time is spent in managed methods that can never pause a script task, directly or through any callee? That is the ceiling for an ahead-of-time or at-load compiler of non-yielding methods (docs/29 option d). Tool: `tools/compile-candidates.ts` (`--self-check`). Data: `docs/data/compile-candidates.csv`.

Tags: **[measured]** = counted from existing managed samples; **[verified]** = from the call-graph index of the Steam 1.67 script assemblies (docs/78); **[inferred]** = reasoning, not yet measured.

## 1. Method

- **Samples.** Managed sampler stacks (`probe-out/profile/<tag>-managed.jsonl`, leaf first) of the v0.2.x release builds, two 10-minute runs per world pooled: `sim-budget-v024-2026-10-29-<w>-simbudget-v024` (docs/160 queue) and `release-validate-2026-10-28-<w>-rel-play`. BP 2,050 samples, IP 1,772, SV 1,771.
- **Interpreter self time.** A sample counts when its leaf is a managed method. Leaves that are internal calls (native, the docs/160 "ICs" bucket) and `ScriptCore.Route.*` leaves (route sync plans) are left out, as in docs/160. Counted: BP 780, IP 606, SV 668. The counted share of all samples (BP 38%) matches the docs/160 split of the BP sim-budget run (329 Mono of 886, 37%) [measured].
- **Yield closure.** Every method of the docs/78 index gets one class [verified]:
  - **Y** (can yield): the method yields itself (`Simulator.Sleep`/`Yield*`, `SACS_AcquireDriverImpl`, `StateMachineClient.RequestState`, the docs/78 `YIELD` rules), or any callee can. Virtual, interface and constrained calls count every game override (class hierarchy, as docs/127 `virtualTargets`).
  - **D**: no yield except possibly through a delegate `Invoke`, whose target is unknown.
  - **N**: never yields.
  - **IC**: native binding.
  - **?**: the frame is not in the index (mods, our own ts3fixes hooks).
  A sample frame name has no parameter list, so it maps to every overload, and the worst class wins.
- **ms/s.** Shares are applied to docs/160's v0.2.4 "Mono script" bucket: BP 334.3, IP 335.7, SV 358.0 ms/s (`probe-out/queue/simbudget-v024-report.txt`). At speed-up s, the gain is share × Mono × (1 − 1/s) [inferred].
- **Region root.** For each N or D leaf, the tool walks outward while the frames stay N or D. The outermost such frame is where a compiled region would be entered (CSV rows of kind `root`).

## 2. Result per world

| World | Managed-leaf samples | N | D | Y | ? (mods) | N+D ms/s | Gain at 2x | Gain at 3x |
|---|---|---|---|---|---|---|---|---|
| BP | 780 | 71.4% | 2.4% | 20.0% | 6.2% | 246.9 | 123 | 165 |
| IP | 606 | 72.3% | 3.3% | 20.3% | 4.1% | 253.7 | 127 | 169 |
| SV | 668 | 71.9% | 3.3% | 19.2% | 5.7% | 269.0 | 134 | 179 |

The shares are [measured]. The ms/s values are shares times the docs/160 bucket. The gains are [inferred] upper bounds (see §5). Counting N only, without the D share, the gain is BP 119 / 159, IP 121 / 162 and SV 129 / 172 ms/s at 2x / 3x.

About **72% of interpreter self time is in methods that can never yield**, the same in all three worlds [measured]. The remaining ~20% is self time inside yielding methods: the simulate loops and interaction bodies. Its share is small because those methods mostly call out and spend little time in their own bodies.

## 3. Top never-yielding methods (mean ms/s over the three worlds, self time)

| # | Method | Assembly | IL bytes | ms/s | IL features |
|---|---|---|---|---|---|
| 1 | `Dictionary`2.GetPrev` | mscorlib | 106 | 12.9 | callvirt, newobj, box, throw, generic |
| 2 | `Enum.Equals` | mscorlib | 8 | 9.8 | call (reflection-backed, see §5) |
| 3 | `RuntimeTypeHandle.get_Value` | mscorlib | 7 | 7.4 | none |
| 4 | `Enumerator.MoveNext` (all collection enumerators) | mscorlib + game | 1,603 total | 5.7 | generic, box, switch |
| 5 | `Enumerator.get_Current` | mscorlib + game | 937 total | 5.5 | generic |
| 6 | `Array.Resize` | mscorlib | 76 | 4.8 | newarr, generic |
| 7 | `Dictionary`2.TryGetValue` | mscorlib | 46 | 4.6 | generic |
| 8 | `GameObject.GetComponent` | Sims3GameplaySystems | 88 | 4.5 | callvirt, unbox, cast, generic |
| 9 | `InteractionObjectPair.Equals` | Sims3GameplaySystems | 48 | 3.7 | callvirt, cast |
| 10 | `Dictionary`2.GetSlot` | mscorlib | 29 | 3.5 | generic |
| 11 | `Array.Copy` | mscorlib | 755 (overloads) | 3.1 | try, throw |
| 12 | `CASUtils.CASAGSAvailabilityFlagsFromCASAgeGenderFlags` | SimIFace | 977 | 3.0 | none (bit tests) |
| 13 | `GameObject.GetObject` | Sims3GameplaySystems | 54 | 3.0 | unbox, cast, generic |
| 14 | `Type.GetTypeFromHandle` | mscorlib | 13 | 2.8 | call |
| 15 | `DefaultComparer.Equals` | mscorlib | 38 | 2.8 | box, generic |
| 16 | `SimClock.ElapsedTimeInMinutes` | Sims3GameplaySystems | 17 | 2.7 | call |
| 17 | `List`1.GetEnumerator` | mscorlib | 7 | 2.3 | newobj, generic |
| 18 | `GameObject.get_Parent` | Sims3GameplaySystems | 19 | 2.2 | call |
| 19 | `IEquatableOfTEqualityComparer`1.GetHashCode` | mscorlib | 14 | 2.0 | generic |
| 20 | `List`1.Add` | mscorlib | 51 | 1.8 | generic |
| 21 | `List`1.get_Item` | mscorlib | 33 | 1.8 | throw, generic |
| 22 | `ScriptObject.get_ObjectId` | Sims3GameplaySystems | 23 | 1.7 | callvirt, ldsfld |
| 23 | `List`1.GrowIfNeeded` | mscorlib | 47 | 1.6 | generic |
| 24 | `UInt64.GetHashCode` | mscorlib | 14 | 1.5 | none |
| 25 | `ObjectGuid.op_Inequality` | SimIFace | 20 | 1.5 | none |
| 26 | `GameObject.get_LotCurrent` | Sims3GameplaySystems | 55 | 1.5 | callvirt, cast |
| 27 | `Enum.GetHashCode` | mscorlib | 14 | 1.4 | callvirt |
| 28 | `Members.GetActorsOfType` | Sims3GameplaySystems | 85 | 1.3 | try, newobj |
| 29 | `Array.IndexOf` | mscorlib | 320 (overloads) | 1.3 | generic, throw |
| 30 | `Slots.GetParentId` | SimIFace | 12 | 1.2 | callvirt, ldsfld |

IL sizes and features come from the IL bodies [verified]. The ms/s values carry ±20-40% Poisson error at 10-80 hits per row [measured]. Call counts are not available, because the sampler records stacks, not calls. Mint superinstructions (docs/130, `0x1AB`-`0x1C0`) are an interpreter-time fusion and do not show in IL.

**Profile of the candidates.** The top 30 are almost all tiny (median ~40 IL bytes). Two thirds are BCL generics: collections, comparers and enum/type helpers. The rest are game accessors. The **region roots** are small too: `Household.get_AllActors`, `Dictionary.TryGetValue`, `GameObject.get_LotCurrent`, `RuntimeTypeHandle.get_Value`, and the native event delegate `OnNativeEventDelegate.Invoke`. Each region is one accessor plus the BCL calls under it, entered straight from yielding interpreted code.

## 4. What stays interpreted (top Y, self time, mean ms/s)

| Method | IL bytes | ms/s | First yield path |
|---|---|---|---|
| `SimUpdate.Simulate` | 1,817 | 9.2 | `Simulator.Sleep`, 1 hop |
| `Lot.Simulate` | 214 | 5.3 | `Sleep`, 1 hop |
| `Sim.DoInteraction` | 737 | 2.9 | `Sleep`, 1 hop |
| `Motive.UpdateMotiveWithDecay` | 5,132 | 2.1 | `RequestState`, 8 hops |
| `Motive.UpdateMotiveBuffs` | 1,566 | 2.0 | `Sleep`, 6 hops |
| `InteractionDefinitionUtilities.CommonTests` | 926 | 1.8 | through a game override |
| `Sim.WaitForExitReason` | 69 | 1.6 | `Sleep`, 1 hop |
| `Lot.UpdateReactions` | 209 | 1.6 | `RequestState`, 10 hops |
| `InteractionDefinition`3.Test` | 518 | 1.4 | `RequestState` |
| `IdleManager.DistressIdle` | 246 | 1.4 | `RequestState`, 3 hops |

Several of these are Y only through deep or virtual paths: the motive updates, `CommonTests` and `Test`. With per-call-site receiver typing (docs/127), or a guard that falls back to the interpreter when a yield is reached, some of them could join the compilable set [inferred]. That is worth up to the ~20% Y share, mostly spread thin.

## 5. Why the gain is a ceiling, and blind spots

- **Small methods.** The compiled set is dominated by 7-100 byte methods. docs/130 puts ~43% of interpreter self time into call/return. A compiler that compiles only leaves, while callers stay interpreted, keeps one interpreted-to-compiled transition per call, so 2-3x on these bodies is optimistic. A realistic first estimate is the 2x row or below, unless whole regions, inlining or a compiled-to-compiled calling convention cut the transitions [inferred].
- **Runtime helpers inside self time.** `Enum.Equals`, `RuntimeTypeHandle.get_Value`, `Type.GetTypeFromHandle`, `box` and `newobj` call into the Mono runtime (type lookups, boxing, allocation). Compiled code still calls those helpers, so part of their self time does not shrink [inferred]. `Enum.Equals` plus the type-handle helpers alone are ~20 ms/s, and a cheaper option for them is a fast path in the runtime (docs/139) or a script change that avoids boxing an enum.
- **Over-approximation.** Every game override of a virtual counts as a possible yield (CHA), so N is a lower bound for "truly never yields". Delegate invokes are put in D (2-3%). BCL virtual targets are not expanded (docs/127). A game type that overrides a BCL virtual and yields, such as an iterator `MoveNext`, would be missed. None is known [inferred].
- **Name matching.** Frames have no parameter list and print nested types without their outer type, so `Enumerator.MoveNext` merges every collection enumerator. The worst class across overloads wins.
- **Mods.** 4-6% of self time is in mod or ts3fixes frames that are not in the index (NRaas ErrorTrap, our hooks): class `?`, left out of N. The index is the game-only build of 2026-10-16. Mod overrides of game virtuals are not in the yield closure (docs/128).
- **Sampler.** About 1,800-2,000 samples per world, from two runs of one release family. The sampler sees the managed stack only, so the leaf is the innermost managed frame and time in runtime helpers below it is booked to that frame. No call counts.

## 6. Answer

About **72% of sim-thread interpreter self time (~245-270 ms/s of the ~335-358 ms/s Mono bucket)** is in methods that can never yield [measured share, docs/160 scale]. Compiling all of it would save **~120-135 ms/s at 2x and ~165-180 ms/s at 3x** [inferred upper bound]. The time is spread over many tiny BCL generics and accessors, so the reachable part depends on removing per-call transitions, not just on speeding up method bodies. Next step if pursued: measure the interpreted-to-compiled transition cost with a monohost prototype that compiles the top 30 (docs/139 bench), before any in-game build.
