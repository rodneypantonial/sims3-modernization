// Source pins: with the other-Sims switches off the opportunity and genie sites answer as before the port.
import { readFileSync } from "node:fs";
import { join } from "node:path";

const src = join(import.meta.dirname, "..", "..", "..", "mods", "ts3fixes", "src");
const pins: [string, string][] = [
  ["FarSimSearch.cs", 'static bool OppFixOn() { return Instantiator.kCloudedOtherSims || ShortcutOn("clouddesimopp"); }'],
  ["FarSimSearch.cs", "if (!OppFixOn())\r\n                {"],
  ["FarSimSearch.cs", "if (!OppFixOn() || d == null"],
  ["FarSimSearch.cs", "if (s == null || !OppFixOn()) return;"],
  ["FarSimRebuild.cs", "if (!OppFixOn()) return UdTieWhy(s) != 0;"],
  ["CloudedRecloudNpcCancel.cs", "(OppFixOn() && FqOppTie(hh, s))"],
  ["DirectSave.cs", "(Instantiator.kCloudedOtherSims && d.IsGenie)"],
  ["CloudedOppTarget.cs", "!sOppHooks || !OppNarrow()"],
  ["Instantiator.cs", "bool kCloudedOtherSims = false;"],
  ["Instantiator.cs", "bool kCloudedOtherSimsOwnPass = false;"],
  ["Instantiator.cs", "bool kCloudedOsVisitors = false;"],
];
const missing = pins.filter(([f, p]) => !readFileSync(join(src, f), "utf8").replace(/\r?\n/g, "\r\n").includes(p));
for (const [f, p] of missing) console.log(`FAIL ${f}: ${JSON.stringify(p)}`);
console.log(`othersims-off: ${pins.length - missing.length} pass, ${missing.length} FAIL`);
process.exit(missing.length ? 1 : 0);
