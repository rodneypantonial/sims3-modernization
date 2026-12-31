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
  ["Instantiator.cs", "bool kCloudedOsSituations = false;"],
  ["CloudedOtherSimsSituationScope.cs", 'static bool OsSitOn() { return Instantiator.kCloudedOtherSims && ShortcutOn("cloudedossituations"); }'],
  // the acts (GoHere mark, NpcParty guest removal) are reached only past this gate, and the deferred removal asks again
  ["CloudedOtherSimsSituationScope.cs", "static bool OsSitMayGo(Situation root, Sim s)\r\n        {\r\n            if (!OsSitOn()) return false;"],
  ["CloudedOtherSimsSituationScope.cs", "if (OsSitOn() && !s.HasBeenDestroyed && !CqHousehold(s, out why)"],
];
const missing = pins.filter(([f, p]) => !readFileSync(join(src, f), "utf8").replace(/\r?\n/g, "\r\n").includes(p));
// one call each, all inside OsSitMayGo: a second caller or a second write would skip the gate
const scope = readFileSync(join(src, "CloudedOtherSimsSituationScope.cs"), "utf8");
for (const [name, n] of [["OsSitGoHere(", 2], ["OsSitNpcParty(", 2], [".RemoveGuest(", 1], ["done.Add(", 1]] as [string, number][])
  if (scope.split(name).length - 1 !== n) missing.push(["CloudedOtherSimsSituationScope.cs", `${n} of ${name}`]);
for (const [f, p] of missing) console.log(`FAIL ${f}: ${JSON.stringify(p)}`);
console.log(`othersims-off: ${pins.length + 4 - missing.length} pass, ${missing.length} FAIL`);
process.exit(missing.length ? 1 : 0);
