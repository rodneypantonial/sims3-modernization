// A re-cloud that is refused, cancelled or fails destroys nothing: the spawn-gate clear runs only after the page-in of a written row.
// Mutant: put SgClear back before the write in CloudedRecloud.cs -> FAIL.
import { readFileSync } from "node:fs";
import { join } from "node:path";

const read = (f: string) => readFileSync(join(import.meta.dirname, "..", "mods/ts3fixes/src", f), "utf8");
const rc = read("CloudedRecloud.cs"), sg = read("CloudedSpawnGate.cs");
const write = rc.indexOf("CloudedIc.OutWrite("), failed = rc.indexOf("fail write ", write), due = rc.indexOf("sSgDue[id] = true");
const checks: [string, boolean][] = [
  ["no SgClear call in the re-cloud", !/\bSgClear\s*\(/.test(rc)],
  ["clear is owed only after a successful write", write > 0 && failed > write && due > failed],
  ["page-in clears only an owed lot", sg.includes('if (sSgDue.Remove(id)) SgClear(LotManager.GetLot(id), null, "recloud");')],
  ["world quit drops the owed list", sg.includes("sSgDue.Clear();")],
];
let bad = 0;
for (const [name, ok] of checks) { console.log((ok ? "PASS " : "FAIL ") + name); if (!ok) bad++; }
process.exit(bad ? 1 : 0);
