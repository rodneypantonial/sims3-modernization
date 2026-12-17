// Watch PR #3 of the private dev repo for comments aimed at the Lenovo/EA side.
// Usage: node tools/ci/pr3-watch.ts [--once] [--interval-min 30] [--since <ISO>] [--self-check]
// State: probe-out/ci/pr3-watch-state.json. First run without state seeds to the newest comment, prints nothing.
// --since <ISO> prints matches from that time on and leaves the state file alone.
import { execFileSync } from "node:child_process";
import { appendFileSync, existsSync, mkdirSync, readFileSync, writeFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import assert from "node:assert/strict";

const REPO = "rodneypantonial/sims3-modernization-dev";
const PR = 3;
let STATE = join(dirname(fileURLToPath(import.meta.url)), "..", "..", "probe-out", "ci", "pr3-watch-state.json");

const RELEVANT = /lenovo|\bEA\b|ea169|-ea\b|to-lenovo|rc1219/i;

export function isOwnPost(body: string): boolean {
  const b = body.trimStart();
  if (/^<!-- ts3ci-(claim|release)\b/.test(b) && /host=lenovo\b/i.test(b.split("-->")[0])) return true;
  return /^From lenovo build/i.test(b);
}
export function isRelevant(body: string): boolean {
  return !isOwnPost(body) && RELEVANT.test(body);
}
export function formatLine(c: { created_at: string; user?: { login?: string }; html_url: string; body: string }): string {
  const text = c.body.replace(/\s+/g, " ").trim().slice(0, 160);
  return `PR3 ${c.created_at} ${c.user?.login ?? "?"} ${c.html_url} :: ${text}`;
}

function selfCheck(): void {
  assert.ok(isRelevant("Lenovo please rerun"));
  assert.ok(isRelevant("the EA laptop is free"));
  assert.ok(isRelevant("build ea169 ready"));
  assert.ok(isRelevant("kit v0.3.3-ea done"));
  assert.ok(isRelevant("rc1219 lane kit gate reply"));
  assert.ok(isRelevant("to-lenovo: take lane 2"));
  assert.ok(!isRelevant("clean build, great"));      // "ea" inside words must not match
  assert.ok(!isRelevant("please read the area map"));
  assert.ok(!isRelevant("-eagle"));
  assert.ok(!isRelevant("<!-- ts3ci-claim lane=3 host=lenovo -->\nlenovo claims lane 3"));
  assert.ok(!isRelevant("<!-- ts3ci-release lane=3 host=lenovo -->\nEA"));
  assert.ok(isRelevant("<!-- ts3ci-claim lane=3 host=alienware -->\nlenovo should skip"));
  assert.ok(!isRelevant("From lenovo build 123 done"));
  assert.equal(
    formatLine({ created_at: "2026-12-17T01:02:03Z", user: { login: "x" }, html_url: "u", body: "a\n\nb  " + "z".repeat(300) }).split(" :: ")[1].length,
    160,
  );
  console.log("self-check ok");
}

type Comment = { id: number; created_at: string; user?: { login?: string }; html_url: string; body: string };

function fetchComments(): Comment[] {
  const env = { ...process.env };
  if (process.env.PERSONAL_GITHUB_TOKEN) env.GH_TOKEN = process.env.PERSONAL_GITHUB_TOKEN;
  const out = execFileSync("gh", ["api", `repos/${REPO}/issues/${PR}/comments`, "--paginate", "--slurp"], {
    env, encoding: "utf8", timeout: 60000, maxBuffer: 64 * 1024 * 1024, stdio: ["ignore", "pipe", "pipe"],
  });
  return (JSON.parse(out) as Comment[][]).flat();
}

let LOG = "";
let TOAST = false;

// Print a result line; with --log also append it with a timestamp, with --toast show a Windows toast.
function emit(line: string): void {
  console.log(line);
  if (LOG) { mkdirSync(dirname(LOG), { recursive: true }); appendFileSync(LOG, `${new Date().toISOString()} ${line}\n`); }
  if (TOAST && line.startsWith("PR3 ")) {
    const msg = line.split(" :: ")[1] ?? "";
    const ps = `$t=[Windows.UI.Notifications.ToastNotificationManager,Windows.UI.Notifications,ContentType=WindowsRuntime]::GetTemplateContent(1);$n=$t.GetElementsByTagName("text");$n.Item(0).AppendChild($t.CreateTextNode($env:PR3_MSG))|Out-Null;[Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier("PR3 watch").Show([Windows.UI.Notifications.ToastNotification]::new($t))`;
    try { execFileSync("powershell.exe", ["-NoProfile", "-WindowStyle", "Hidden", "-Command", ps], { env: { ...process.env, PR3_MSG: "PR3: " + msg }, timeout: 20000, stdio: "ignore" }); } catch { /* toast is best effort */ }
  }
}

// Inbox for the Claude Code hook (.claude/hooks/pr3-news.ts): one JSON line per relevant comment, next to the log.
function inbox(c: Comment): void {
  if (!LOG) return;
  appendFileSync(join(dirname(LOG), "pr3-inbox.jsonl"), JSON.stringify({ id: c.id, created_at: c.created_at, author: c.user?.login ?? "?", url: c.html_url, snippet: c.body.replace(/\s+/g, " ").trim().slice(0, 160) }) + "\n");
}

function check(since?: string): void {
  let all: Comment[];
  try {
    all = fetchComments();
  } catch (e) {
    const err = e as { stderr?: string; message?: string };
    emit(`PR3-ERROR ${(err.stderr || err.message || "gh failed").toString().replace(/\s+/g, " ").trim().slice(0, 200)}`);
    return;
  }
  all.sort((a, b) => a.id - b.id);
  const newest = all.at(-1);
  if (since) {
    const t = Date.parse(since);
    for (const c of all) if (Date.parse(c.created_at) >= t && isRelevant(c.body)) emit(formatLine(c));
    return;
  }
  const state: { id: number; created_at: string } | null = existsSync(STATE) ? JSON.parse(readFileSync(STATE, "utf8")) : null;
  const save = (c: Comment) => {
    mkdirSync(dirname(STATE), { recursive: true });
    writeFileSync(STATE, JSON.stringify({ id: c.id, created_at: c.created_at }) + "\n");
  };
  if (!state) { if (newest) save(newest); return; }
  const fresh = all.filter((c) => c.id > state.id);
  for (const c of fresh) if (isRelevant(c.body)) { emit(formatLine(c)); inbox(c); }
  if (fresh.length) save(fresh.at(-1)!);
}

const args = process.argv.slice(2);
const opt = (n: string) => { const i = args.indexOf(n); return i >= 0 ? args[i + 1] : undefined; };
STATE = opt("--state") ?? STATE;
LOG = opt("--log") ?? "";
TOAST = args.includes("--toast");
if (args.includes("--self-check")) selfCheck();
else if (args.includes("--once")) check(opt("--since"));
else {
  const ms = Number(opt("--interval-min") ?? 30) * 60000;
  const loop = () => { check(opt("--since")); setTimeout(loop, ms); };
  loop();
}
