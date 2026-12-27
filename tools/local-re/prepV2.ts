// v2 inputs for the Ergo naming round (docs/873): held-out set + richer, leak-checked context. No model calls.
//   node tools/local-re/prepV2.ts --pilot <probe-out/local-re> [--held 100] [--ab 50] [--code-cap 12000]
// Reproduces prep.ts's seeded round-robin pick (seed 871) and takes the next --held functions after the pilot's 200 as the
// held-out set; --ab picks a seeded slice of the pilot 200 for a same-function A/B. Writes into <pilot>/v2/ (ignored, EA data):
// truth-v2.json (pilot 200 + held-out), work-held/*.json, work-ab/*.json, style.txt (naming rules + few-shot, shared system text).
// Context per packet (every line leak-checked against the target's verified name and address, see leaks()):
//   depth-1 callers/callees with one-line roles (context-map.json, OpenBarrio names NOT used), named neighbours by address,
//   named globals / vtable classes referenced by the code, area brief with all 300 test names removed.
// Code: full decompiled C as exported, then disassembly filling up to --code-cap chars (decompiled C wins when both don't fit).
// Few-shot names come only from verified functions outside both test sets.
import { readFileSync, writeFileSync, mkdirSync, readdirSync } from "node:fs";
import { join } from "node:path";

const argv = process.argv.slice(2);
const val = (k: string, d: string) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : d; };
const PILOT = val("--pilot", "probe-out/local-re"), PK = join(PILOT, "packets"), OUT = join(PILOT, "v2");
const HELD = Number(val("--held", "100")), AB = Number(val("--ab", "50")), CODE_CAP = Number(val("--code-cap", "12000"));

export const words = (s: string): string[] => s.replace(/([a-z0-9])([A-Z])/g, "$1 $2").toLowerCase().split(/[^a-z0-9]+/).filter(Boolean);
const norm = (a: string) => "0x" + a.toLowerCase().replace(/^0x0*/, "");
const area = (n: string) => n.match(/^([A-Za-z0-9]+?)(?:_|$)/)?.[1] ?? "misc";
/** true when an identifier shares more than half of the truth name's tokens (or equals it) */
export function nameLeaks(ident: string, truth: string): boolean {
  const t = new Set(words(truth)), c = new Set(words(ident));
  if (!t.size) return false;
  return [...t].filter((w) => c.has(w)).length / t.size > 0.5;
}
/** a context line leaks if it contains the truth name, the target address, or an identifier with >50 % of the truth tokens */
export function leaks(line: string, truth: string, addr: string): boolean {
  const l = line.toLowerCase();
  if (l.includes(truth.toLowerCase())) return true;
  const a = addr.toLowerCase().replace(/^0x0*/, "");
  for (const m of l.matchAll(/(?:0x|_)0*([0-9a-f]{5,8})\b/g)) if (m[1] === a) return true;
  return [...line.matchAll(/[A-Za-z][A-Za-z0-9]*(?:_[A-Za-z0-9]+)+/g)].some((m) => nameLeaks(m[0], truth));
}
if (argv.includes("--selftest")) {
  const T: [boolean, boolean][] = [
    [leaks("- 0x62ec00 LotXformB_XY: pure read", "LotXformB_XYZ", "0x62eb40"), true],
    [leaks("- 0x62ec00 LotTable_GetOrInsert: lookup", "LotTable_MarkDirty", "0x631aa0"), false],
    [leaks("see FUN_00631aa0", "LotTable_MarkDirty", "0x631aa0"), true],
    [leaks("Window_Init", "Window_ctor", "0x515c80"), false],
    [leaks("Renderable2D_dtor", "Renderable2D_ctor", "0x506550"), true],
  ];
  const bad = T.filter(([a, b]) => a !== b).length; console.log(bad ? `prepV2 selftest FAILED ${bad}` : "prepV2 selftest ok"); process.exit(bad);
}

function csv(line: string) {
  const o: string[] = []; let c = "", q = false;
  for (let i = 0; i < line.length; i++) { const ch = line[i];
    if (q) { if (ch === '"' && line[i + 1] === '"') { c += '"'; i++; } else if (ch === '"') q = false; else c += ch; }
    else if (ch === '"') q = true; else if (ch === ",") { o.push(c); c = ""; } else c += ch; }
  o.push(c); return o;
}
type Row = { addr: string; name: string; type: string; comment: string };
const rows: Row[] = readFileSync("tools/ghidra/symbols/ts3w-1.67.symbols.csv", "utf8").split(/\r?\n/).slice(1).filter(Boolean)
  .map(csv).map((p) => ({ addr: norm(p[0]), name: p[1], type: p[2], comment: p[3] ?? "" }));
const fnRows = rows.filter((r) => r.type === "function");
const byAddr = new Map(fnRows.map((r) => [r.addr, r]));

// --- 1. prep.ts pick, verbatim logic (seed 871), extended to 200 + HELD
let seed = 871; const rnd = () => (seed = (seed * 1664525 + 1013904223) >>> 0) / 2 ** 32;
const cands: { row: Row; file: string; size: number; area: string }[] = [];
for (const f of readdirSync(PK)) {
  const m = f.match(/^0x0*([0-9A-Fa-f]+)\.json$/); if (!m) continue;
  const row = byAddr.get("0x" + m[1].toLowerCase());
  if (!row || !/verified: decompil/.test(row.comment)) continue;
  const pk = JSON.parse(readFileSync(join(PK, f), "utf8"));
  if (pk.size < 48 || pk.size > 1600 || row.name.length < 6) continue;
  cands.push({ row, file: f, size: pk.size, area: area(row.name) });
}
const byArea = new Map<string, typeof cands>();
for (const c of cands.sort(() => rnd() - 0.5)) (byArea.get(c.area) ?? byArea.set(c.area, []).get(c.area)!).push(c);
const pick: typeof cands = [];
while (pick.length < 200 + HELD && [...byArea.values()].some((v) => v.length)) for (const v of byArea.values()) { const x = v.pop(); if (x && pick.length < 200 + HELD) pick.push(x); }
const pilotTruth = JSON.parse(readFileSync(join(PILOT, "truth.json"), "utf8"));
const first200 = pick.slice(0, 200);
const same = first200.every((p) => pilotTruth[p.row.addr]) && Object.keys(pilotTruth).length === 200;
if (!same) throw new Error("pick order does not reproduce the pilot 200 (packets dir changed?): widen by hand");
const held = pick.slice(200);
if (held.length < HELD) console.log(`only ${held.length} unused candidates qualify (asked ${HELD})`);
const pilotList = Object.keys(pilotTruth).sort();
const ab: string[] = []; { const pool = [...pilotList]; while (ab.length < AB && pool.length) ab.push(pool.splice(Math.floor(rnd() * pool.length), 1)[0]); }

const test = new Map<string, string>(); // addr -> truth name, all 300
for (const a of pilotList) test.set(a, pilotTruth[a].name);
for (const p of held) test.set(p.row.addr, p.row.name);
const testNames = new Set([...test.values()].map((n) => n.toLowerCase()));
const testAddrs = new Set([...test.keys()].map((a) => a.slice(2)));
const mentionsTest = (s: string) => { const l = s.toLowerCase();
  for (const n of testNames) if (l.includes(n)) return true;
  for (const m of l.matchAll(/(?:0x|_)0*([0-9a-f]{5,8})\b/g)) if (testAddrs.has(m[1])) return true; return false; };

// --- 2. name sources (our symbols, main-thread list and doc lines via context-map.json; OpenBarrio field ignored)
const cmap: Record<string, { name?: string; role?: string; status?: string }> = JSON.parse(readFileSync(join(PILOT, "context-map.json"), "utf8"));
const goodName = (n?: string) => !!n && !/__h\d|^FUN_|^sub_|^thunk_/i.test(n);
const roleOf = (a: string) => { const r = cmap[a]?.role; return r && !/^\[?unverified: placeholder/.test(r) ? r.replace(/\s+/g, " ").slice(0, 140) : undefined; };
const named = Object.entries(cmap).filter(([, e]) => goodName(e.name)).map(([a, e]) => ({ a: parseInt(a, 16), addr: a, name: e.name! })).sort((x, y) => x.a - y.a);
// globals and vtable classes: data/label rows by address; vtables named by verified non-test functions' comments ("vtable 0x...")
const dataName = new Map(rows.filter((r) => r.type === "data" || r.type === "label").map((r) => [r.addr, r.name]));
const vtClass = new Map<string, string>();
for (const r of fnRows) if (!test.has(r.addr) && /\[verified/.test(r.comment)) for (const m of r.comment.matchAll(/vtables?\s+(?:0x)?([0-9A-Fa-f]{6,7})\b/g)) if (!vtClass.has(norm(m[1]))) vtClass.set(norm(m[1]), `${area(r.name)} (vtable stored by ${r.name})`);

// --- 3. briefs (prep.ts logic, all 300 test names removed)
const docFile = (n: string) => { const d = readdirSync("docs").find((x) => x.startsWith(n.padStart(2, "0") + "-") && x.endsWith(".md")); return d ? join("docs", d) : null; };
const briefCache = new Map<string, string>();
function brief(a: string) {
  if (briefCache.has(a)) return briefCache.get(a)!;
  const members = fnRows.filter((r) => area(r.name) === a && !testNames.has(r.name.toLowerCase()));
  const refs = new Set<string>();
  for (const r of fnRows.filter((r) => area(r.name) === a)) for (const m of r.comment.matchAll(/docs\/(\d+)/g)) refs.add(m[1]);
  let b = `# Area brief: ${a}\n(MECHANICAL brief built from our docs, not written by Opus. Lines naming test functions are dropped.)\n\n`;
  b += `Known function names in this area: ${members.slice(0, 30).map((r) => r.name).join(", ") || "(none besides the test ones)"}\n\n`;
  for (const n of [...refs].slice(0, 3)) {
    const f = docFile(n); if (!f) continue;
    const lines = readFileSync(f, "utf8").split(/\r?\n/).filter((l) => l.trim() && !mentionsTest(l));
    b += `## ${f.split(/[\\/]/).pop()}\n${lines.slice(0, 9).map((l) => l.slice(0, 220)).join("\n")}\n\n`;
  }
  briefCache.set(a, b.slice(0, 4800)); return briefCache.get(a)!;
}

// --- 4. naming style + few-shot (verified, outside both test sets, one per area, seeded)
const clean = (c: string) => c.replace(/^\[[^\]]*\]\s*/, "").replace(/\s*<docs\/[^>]*>\s*$/, "").replace(/\s+/g, " ").slice(0, 120);
const shotPool = fnRows.filter((r) => !test.has(r.addr) && /\[verified/.test(r.comment) && !/inferred/.test(r.comment) && clean(r.comment).length >= 25
  && !mentionsTest(r.comment) && r.name.length >= 8 && !/__h\d/.test(r.name));
const shotAreas = new Map<string, Row>(); for (const r of shotPool.sort(() => rnd() - 0.5)) if (!shotAreas.has(area(r.name))) shotAreas.set(area(r.name), r);
const shots = [...shotAreas.values()].slice(0, 15);
const ctorN = fnRows.filter((r) => /_ctor$/.test(r.name)).length, dtorN = fnRows.filter((r) => /_dtor$/.test(r.name)).length;
const style = `NAMING STYLE of this project (${fnRows.length} named functions): Prefix_Action. Prefix = the subsystem or class in PascalCase (EA class or our subsystem name, e.g. the area in the brief or of neighbours); Action = PascalCase verb phrase, specific to what the code does (Get/Set/Find/Insert/Remove/Update/Load/Resize/Transform...). Constructors are Class_ctor (${ctorN} in the project), destructors Class_dtor (${dtorN}). Prefer an existing prefix seen in the brief, the callers/callees or the address neighbours when the code belongs to that class. No snake_case words, no generic names like Helper or Process.
EXAMPLES of verified names with their one-line role (other functions, not the one you are naming):
${shots.map((r) => `- ${r.name}: ${clean(r.comment)}`).join("\n")}`;

// --- 5. per-target work files
mkdirSync(join(OUT, "work-held"), { recursive: true }); mkdirSync(join(OUT, "work-ab"), { recursive: true });
const stats = { lines_dropped_leak: 0, names_masked_in_code: 0, with_roles: 0, with_globals: 0, with_vtable: 0, code_chars: 0, ctx_chars: 0, n: 0 };
function build(addr: string, file: string, truthName: string, ar: string) {
  const p = JSON.parse(readFileSync(join(PK, file), "utf8"));
  const ok = (l: string) => { if (leaks(l, truthName, addr)) { stats.lines_dropped_leak++; return false; } return true; };
  const nb = (x: any) => { const a = norm(x.addr); const nm = x.name ?? (goodName(cmap[a]?.name) ? cmap[a].name : null); const r = roleOf(a);
    return `- ${x.addr} ${nm ?? "(unnamed)"}${r ? `: ${r}` : ""}`; };
  const callers = p.callers.map(nb).filter(ok), callees = p.callees.map(nb).filter(ok);
  if ([...callers, ...callees].some((l: string) => /: /.test(l))) stats.with_roles++;
  const ai = parseInt(addr, 16); const idx = named.findIndex((x) => x.a >= ai);
  const near = [...named.slice(Math.max(0, idx - 4), idx), ...named.slice(idx, idx + 5)].filter((x) => x.a !== ai)
    .map((x) => `- ${"0x" + x.a.toString(16).toUpperCase().padStart(6, "0")} ${x.name}`).filter(ok);
  // code: mask leaking neighbour names in the code (stricter than the pilot, which left the 2 % contamination in)
  let dec: string = p.decompiled, dis: string = p.disassembly;
  for (const x of [...p.callers, ...p.callees]) if (x.name && nameLeaks(x.name, truthName)) {
    const fn = "FUN_" + norm(x.addr).slice(2).padStart(8, "0"); const re = new RegExp(`\\b${x.name.replace(/[^\w]/g, "\\$&")}\\b`, "g");
    dec = dec.replace(re, fn); dis = dis.replace(re, fn); stats.names_masked_in_code++; }
  const glob: string[] = []; const seen = new Set<string>();
  for (const m of (dec + "\n" + dis).matchAll(/(?:DAT_|PTR_\w*?_|0x)0*([0-9a-fA-F]{6,7})\b/g)) {
    const a = norm(m[1]); if (seen.has(a)) continue; seen.add(a);
    const g = dataName.get(a) ?? (goodName(cmap[a]?.name) && a !== norm(addr) ? cmap[a].name : undefined);
    if (vtClass.has(a)) glob.push(`- ${a} vtable of class ${vtClass.get(a)}`); else if (g && dataName.has(a)) glob.push(`- ${a} global ${g}`);
  }
  const globals = glob.filter(ok).slice(0, 10);
  if (globals.some((l) => l.includes("global"))) stats.with_globals++; if (globals.some((l) => l.includes("vtable"))) stats.with_vtable++;
  const sec = (t: string, ls: string[]) => `${t}\n${ls.join("\n") || "(none)"}`;
  const context = [sec("CALLERS (depth 1, one-line role when known):", callers), sec("CALLEES (depth 1, one-line role when known):", callees),
    sec("NAMED FUNCTIONS NEAREST BY ADDRESS (same compilation unit tends to be contiguous; names only):", near),
    sec("NAMED GLOBALS / VTABLE CLASSES REFERENCED BY THE CODE:", globals)].join("\n\n");
  const room = Math.max(0, CODE_CAP - dec.length);
  const code = { decompiled: dec.slice(0, CODE_CAP), disassembly: dis.slice(0, room), disasm_cut: dis.length > room };
  const br = brief(ar).split("\n").filter((l) => !leaks(l, truthName, addr) || l.startsWith("Known function names")).join("\n");
  const brClean = br.replace(/^(Known function names in this area: )(.*)$/m, (_, h, list) => h + list.split(", ").filter((n: string) => !nameLeaks(n, truthName)).join(", "));
  stats.code_chars += code.decompiled.length + code.disassembly.length; stats.ctx_chars += context.length; stats.n++;
  return { addr: p.addr, size: p.size, insn_count: p.insn_count, truncated: p.truncated, strings: p.strings, struct_offsets: p.struct_offsets, ...code, area: ar, brief: brClean, context, v2: true };
}
const truthV2: Record<string, any> = { ...pilotTruth };
for (const p of held) { truthV2[p.row.addr] = { name: p.row.name, comment: p.row.comment, area: p.area, set: "held" };
  writeFileSync(join(OUT, "work-held", p.file), JSON.stringify(build(p.row.addr, p.file, p.row.name, p.area))); }
const fileOf = new Map(cands.map((c) => [c.row.addr, c.file]));
for (const a of ab) writeFileSync(join(OUT, "work-ab", fileOf.get(a)!), JSON.stringify(build(a, fileOf.get(a)!, pilotTruth[a].name, pilotTruth[a].area)));
writeFileSync(join(OUT, "truth-v2.json"), JSON.stringify(truthV2, null, 1));
writeFileSync(join(OUT, "style.txt"), style);
const sz = held.map((p) => p.size).sort((a, b) => a - b);
console.log(JSON.stringify({ candidates: cands.length, pilot_reproduced: same, held: held.length, held_areas: new Set(held.map((p) => p.area)).size,
  held_median_size: sz[sz.length >> 1], ab: ab.length, shots: shots.length, style_chars: style.length,
  ...stats, code_chars: Math.round(stats.code_chars / stats.n), ctx_chars: Math.round(stats.ctx_chars / stats.n) }));
