//   node tools/selftest/othersims-off/run.ts [--mutate]   (--mutate: each ungated source must FAIL)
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
  ["CloudedRecloudNpcCancel.cs", "opp = OppFixOn() && FqOppTie(hh, s)"],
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
const failures = (read: (f: string) => string): [string, string][] => {
const missing = pins.filter(([f, p]) => !read(f).replace(/\r?\n/g, "\r\n").includes(p));
// one call each, all inside OsSitMayGo: a second caller or a second write would skip the gate
const scope = read("CloudedOtherSimsSituationScope.cs");
for (const [name, n] of [["OsSitGoHere(", 2], ["OsSitNpcParty(", 2], [".RemoveGuest(", 1], ["done.Add(", 1]] as [string, number][])
  if (scope.split(name).length - 1 !== n) missing.push(["CloudedOtherSimsSituationScope.cs", `${n} of ${name}`]);
return missing;
};
const rd = (f: string) => readFileSync(join(src, f), "utf8").replace(/\r\n/g, "\n");
const missing = failures(rd);
for (const [f, p] of missing) console.log(`FAIL ${f}: ${JSON.stringify(p)}`);
console.log(`othersims-off: ${pins.length + 4 - missing.length} pass, ${missing.length} FAIL`);
let survived = 0;
if (process.argv.includes("--mutate")) {
  // the switches-off sites of 41f6755ded, each opened to act with the switches off
  const mutants: [string, string, string][] = [
    ["CloudedOppTarget.cs", "!sOppHooks || !OppNarrow()", "!sOppHooks"],
    ["CloudedRecloudNpcCancel.cs", "opp = OppFixOn() && FqOppTie(hh, s)", "opp = FqOppTie(hh, s)"],
    ["DirectSave.cs", "(Instantiator.kCloudedOtherSims && d.IsGenie)", "d.IsGenie"],
    ["FarSimRebuild.cs", "if (!OppFixOn()) return UdTieWhy(s) != 0;", ""],
    ["FarSimSearch.cs", "return Instantiator.kCloudedOtherSims || ShortcutOn(\"clouddesimopp\");", "return true;"],
    ["FarSimSearch.cs", "if (!OppFixOn())\n                {", "if (false)\n                {"],
    ["FarSimSearch.cs", "if (!OppFixOn() || d == null", "if (d == null"],
    ["FarSimSearch.cs", "if (s == null || !OppFixOn()) return;", "if (s == null) return;"],
  ];
  for (const [f, a, b] of mutants)
    if (!rd(f).includes(a) || !failures(n => n === f ? rd(f).replace(a, () => b) : rd(n)).length) { survived++; console.log(`SURVIVED ${f}: ${JSON.stringify(a)}`); }
  console.log(`othersims-off mutants: ${mutants.length - survived}/${mutants.length} killed`);
}
process.exit(missing.length || survived ? 1 : 0);
