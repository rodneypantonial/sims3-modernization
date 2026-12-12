# 873. Amazon Ergo 1.0 (Bedrock) for function naming: baseline and v2 round

Goal: find out if a cheap hosted model can name TS3W.exe functions well enough to take load off Opus, with the docs/871 pilot set, packets and rubric. Runs 2026-12-03 in the private repo `rodneypantonial/ts3-re-naming` (GitHub Actions with OIDC, Bedrock us-east-1, application inference profile copied from `global.amazon.ergo-1.0`, tagged `project=ts3-re-naming`). Packets, prompts, answers and the true names stay in that repo's private S3 bucket and in `probe-out/local-re/` (ignored). This doc holds aggregates and a few example names only. Tags: [verified] = measured here, [inferred] = estimate.

**Verdict (2026-12-03): not adopted for naming.** v2 names 66 % of 100 new functions with the same meaning (86 % counting "close"), below the 90 % bar. Almost all of the gain over the baseline comes from not cutting off the model's reasoning. The richer context, few-shot examples, `medium` reasoning and 2-sample voting gave no gain we could measure.

## 1. Setup facts [verified]

- Model `amazon.ergo-1.0`, served only through inference profiles. Converse API, answer `{name, confidence}` only.
- You cannot turn reasoning off. `reasoning.effort` accepts only low, medium or high, and `low` still uses 400 to 32,000+ tokens. Reasoning tokens are counted in `outputTokens`, and the reasoning text comes back redacted and is not stored. Ergo rejects `temperature`. It caches the prompt automatically: the prompt shows up as cache-write or cache-read tokens, which we price at the $1/M input rate (output is $3/M). Cost Explorer has not confirmed this yet.
- Budget guard (added in this round): a running $ ledger in S3 across every call of the round. The runner refuses any call whose worst case (prompt characters / 3 at the input price, plus the full output cap at the output price) could push the total past the $10 cap. The account's MonthlyTotalBudget was raised to $15, with alerts at 70 % and 100 %.

## 2. Baseline: run `full-1203` (pilot arm A prompt, 200 functions) [verified]

Pass 1 capped output at 1024 tokens: 162 of 200 answers were cut off. Pass 2 reran those 162 with a 12,000 cap, and 29 were still cut off. The 67 pairs that were not scored automatically were judged by the agent (Claude) with the docs/871 criteria, calibrated on the qwen judgments for similar pairs.

| | all 200 | over the 170 answered |
|---|---|---|
| exact + near (automatic) | 103 (51.5 %) | 60.6 % |
| + judged same = name accuracy | 123 (61.5 %) | 72.4 % |
| incl. "close" | 153 (76.5 %) | 90.0 % |
| no answer (29 cut off + 1 invalid) | 30 (15 %) | |
| $ / function (both passes) | $0.0217 | |
| tokens / function in / out | 5,316 / 5,461 | |

For comparison, qwen3:30b-a3b arm A (docs/871) scored 49 % / 75.5 % on the same 200.

## 3. Held-out set and v2 inputs

- **Held-out 100** [verified]: `tools/local-re/prepV2.ts` reruns prep.ts's seeded round-robin (seed 871, 353 candidates, 48-1600 B, verified-decompiled rows of the symbols csv). It checks that the first 200 picks reproduce the pilot's truth set exactly, then takes picks 201-300: 100 functions from 41 name prefixes, median 182 B. The pool did not need to be widened. Packets are the existing PacketExport.java exports, so no new Ghidra run was needed.
- **A/B slice** [verified]: a seeded sample of 50 of the pilot 200, run with v2 for a same-function comparison with `full-1203`.

Levers ("applied" means used in v2 without its own A/B):

| Lever | What | Status |
|---|---|---|
| No cut-offs | `maxTokens` 32,000 in one call (a cap costs nothing unless the model uses it); the highest successful use seen was 23,739 tokens. 1 of 180 v2 answers at `low` still hit 32k (runaway reasoning). | measured (A/B, sect. 4) |
| Fuller code | full decompiled C as exported (PacketExport cap), then disassembly up to 12,000 characters of code in total, instead of the 1800-character disassembly cut | applied |
| Context | depth-1 callers and callees with one-line roles (`context-map.json`; OpenBarrio names not used), 4+4 named functions nearest by address, named globals and vtable classes referenced by the code (vtable to class only from verified non-test functions), area brief with all 300 test names removed | applied |
| Leak check | a context line is dropped if it contains the true name or the target address, or if any identifier in it shares more than 50 % of the true name's tokens (333 lines dropped over 150 packets). Neighbour names that leak are also masked as `FUN_` in the code (4 cases). This is stricter than the pilot, which kept its 2 % contamination. | applied |
| Naming style + few-shot | the project's `Prefix_Action` / `_ctor` / `_dtor` style, plus 15 verified names with their one-line role from 15 different prefixes, all outside both test sets, in the shared system text (prompt-cache prefix) | applied |
| Output constraint | JSON `{name, confidence}`, name in the project style | applied |
| Reasoning `medium` | 30 held-out functions | measured: no gain |
| 2-sample self-consistency | higher-confidence answer of two `low` runs on the same 30 | measured offline: no gain |

## 4. Results [verified, judged by the agent]

| | baseline full-1203 (200) | v2 held-out 100 | baseline, A/B 50 | v2, A/B 50 |
|---|---|---|---|---|
| name accuracy (exact + near + same) | 61.5 % | **66.0 %** | 52.0 % | **72.0 %** |
| incl. "close" | 76.5 % | **86.0 %** | 64.0 % | **88.0 %** |
| no answer (cut-off or invalid) | 15 % | 1 % | 22 % | 0 % |
| name accuracy over answered | 72.4 % | 66.7 % | 66.7 % (26/39) | 72.0 % |
| $ / function | $0.0217 | $0.0210 | $0.0252 | $0.0203 |
| tokens / function in / out | 5,316 / 5,461 | 4,542 / 5,471 | 5,016 / 6,735 | 3,985 / 5,432 |

Where the A/B gain comes from: on the 39 functions the baseline answered, v2 gets 27 same, 6 close and 6 wrong, against the baseline's 26 / 6 / 7. That is one function, inside the noise. On the 11 the baseline cut off, v2 gets 9 same and 2 close. **The gain comes from removing cut-offs. The context, code, style and few-shot levers together did not measurably change accuracy on answered functions.**

Slices on the first 30 held-out functions:

| | same | incl. close | $ |
|---|---|---|---|
| `low`, run 1 | 70.0 % | 93.3 % | 0.549 |
| `low`, run 2 (noise floor) | 73.3 % | 100 % | 0.492 |
| `medium` | 66.7 % | 93.3 % (1 cut off at 32k) | 0.559 |
| 2-sample, higher confidence | 70.0 % | 96.7 % | 2x |

The two `low` runs differ by about one function, and `medium` costs the same as `low` and is not better. When the two `low` runs agree (23 of 30), 78 % of the names are the same as the true name. That can flag answers for review, but it does not make them more accurate.

Failure modes are the same as qwen's: the right class with a neighbouring verb (`Renderable2D_BeginBatch` -> `UTFWinRC_AppendRenderState`, `Window_PaintIntoRC` -> `Window_RebuildVisuals`), and the wrong object when the code only shuffles fields (`LotQuadTree_FlushDeferred` -> `Footprint_Unregister`). Good answers include `Object_Destruct` -> `Object_dtor`, `ResourceMan_GetDatabaseList` -> `ResourceMan_CollectDatabases`, and `ClosestWaypoints_Find` -> `ClosestWaypoints_TryThreeCandidates`.

## 5. Cost

This round spent **$4.16** in total (ledger, 210 calls: 5 smoke + 95 held-out + 50 A/B + 30 medium + 30 low repeat), against the $10 cap. The `full-1203` baseline spent $4.34 the day before, plus about $0.3 of probes.

Projection for 20,000 functions at v2 settings: $0.021 x 20k = **about $420 on-demand**. With batch inference at the usual 50 % Bedrock discount it would be about $210 [inferred: Ergo batch support and its price are not verified]. Output, mostly reasoning that cannot be disabled, is about 78 % of the cost.

## 6. Recommendation

- Do not adopt Ergo for naming. Accuracy is 66-72 % same meaning and 86-88 % including close, against a 90 % bar, at about $0.02 per function.
- Keep from this round: the budget guard, `prepV2.ts` (held-out picks, leak check), and the finding that reasoning models need a high output cap because cut-offs were the largest single loss.
- Not tried: Opus-written area briefs; depth-2 context; passing a draft name to a second pass with the callers' code.

## 7. Files

`tools/local-re/prepV2.ts` (selftest: `--selftest`). Runner, guard and workflow: in the private repo `ts3-re-naming` (`src/run.ts`, `.github/workflows/naming-run.yml`). Ignored, local only: `probe-out/local-re/v2/` (truth-v2.json, work-held, work-ab, style.txt).
