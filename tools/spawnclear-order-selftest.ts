// A re-cloud that is refused, cancelled or fails destroys nothing: the spawn-gate clear runs only in the page-in check of a written row.
// Mutant: put SgClear back before the write in CloudedRecloud.cs -> FAIL.
import { readFileSync } from "node:fs";
import { join } from "node:path";

const read = (f: string) => readFileSync(join(import.meta.dirname, "..", "mods/ts3fixes/src", f), "utf8");
const rc = read("CloudedRecloud.cs"), sg = read("CloudedSpawnGate.cs");
const write = rc.indexOf("CloudedIc.OutWrite("), failed = rc.indexOf("fail write ", write), due = rc.indexOf("sSgDue[id] = ");
const checks: [string, boolean][] = [
  ["one SgClear call in the re-cloud code (the page-in check)", (rc.match(/\bSgClear\s*\(/g) || []).length === 1],
  ["clear is owed only after a successful write", write > 0 && failed > write && due > failed],
  ["only an owed lot is cleared, after the page-in compare and before the catch-up", (() => { const c = rc.indexOf('if (live && sSgDue.TryGetValue(k.Id, out owed) && sSgDue.Remove(k.Id)) SgClear(lot, null, "recloud", owed);'); return c > rc.indexOf("census=\" + (equal") && c > 0 && c < rc.indexOf("CxRecloud(lot, k.Id") && !sg.includes("sSgDue.Remove"); })()],
  ["world quit drops the owed list", sg.includes("sSgDue.Clear();")],
];
let bad = 0;
for (const [name, ok] of checks) { console.log((ok ? "PASS " : "FAIL ") + name); if (!ok) bad++; }
process.exit(bad ? 1 : 0);
