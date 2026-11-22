// MTS helper CLI: runs one job in the user's own logged-in Chrome through the MTS helper extension and prints its
// JSON result. Reads on demand only, one job at a time, >= 3 s between site requests. Draft commands fill the site's
// own form in a visible tab and stop: there is no send command, and the extension cannot submit (build.ts audit).
//   node tools/mts-helper/cli/mts.ts whoami [--name]
//   node tools/mts-helper/cli/mts.ts search downloads --query <text> [--tag <tag>] [--game ts2|ts3|ts4] [--page n]
//   node tools/mts-helper/cli/mts.ts search forums [--query <text>] [--user <name>]
//   node tools/mts-helper/cli/mts.ts download <url|id> [--page n] [--pages n<=5]
//   node tools/mts-helper/cli/mts.ts my-uploads [--page n]
//   node tools/mts-helper/cli/mts.ts inbox [--page n]
//   node tools/mts-helper/cli/mts.ts pm <id>
//   node tools/mts-helper/cli/mts.ts draft comment <download url|id> --file text.txt
//   node tools/mts-helper/cli/mts.ts draft reply <thread or post url|thread id> --file text.txt
//   node tools/mts-helper/cli/mts.ts draft pm --to <name> --title <title> --file text.txt
//   node tools/mts-helper/cli/mts.ts draft contact --subject <subject> --file text.txt
//   node tools/mts-helper/cli/mts.ts upload-draft --from listing.json [--print]
//   node tools/mts-helper/cli/mts.ts download-files <url|id> [--only <name part>[,<name part>...]] [--downloads <dir>]
//   node tools/mts-helper/cli/mts.ts top-mods [--game ts3] [--category gamemods] [--page start] [--pages n<=20] [--out list.json]
//   node tools/mts-helper/cli/mts.ts download-list --from list.json [--only ...] [--downloads <dir>]
// download-files saves the page's getfile links with Chrome into <Downloads>/mts-compat/<id>/ (one file at a time, >= 30 s
// apart, stop at the first error); download-list runs it per list item, >= 60 s between items, skipping items already done.
// Options: --profile <Chrome profile dir> (default $MTS_CHROME_PROFILE, else the profile that has the helper loaded, else Default), --timeout <s>, --self-check.
// Exit 0 = result printed, 1 = error (job or usage), 3 = no result in time (Chrome/extension/login needs the user).
// Node >= 22.18, zero dependencies.
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, rmSync, statSync, unlinkSync, writeFileSync } from 'node:fs';
import { homedir, tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { parseArgs } from 'node:util';
import { openJob, profileDir } from './chrome.ts';
import { handoff } from './handoff.ts';

const SITE = 'https://modthesims.info', WIZARD = 'https://wizard.modthesims.info';
const GAP_MS = 3000;
const sleep = (ms: number) => new Promise((r) => setTimeout(r, ms));
const enc = encodeURIComponent;
const GAMES: Record<string, number> = { all: 0, ts2: 1, ts3: 2, ts4: 4 }; // downloads.php gs bits [verified: search form radios]
// Most Downloaded listing: /downloads/<game>/<category id>/page/<n>/?csort=7 [verified 2026-10-29 for ts3 game mods = 414]
const TOP_CATEGORIES: Record<string, Record<string, number>> = { ts3: { gamemods: 414 } };
const ITEM_GAP_MS = 60000;
const DONE = '.mts-files.json'; // written by download-list into an item's folder once its files are saved

export type Job = { cmd: string; args: Record<string, unknown>; url: string; draft?: boolean };
type Opts = Partial<Record<'query' | 'tag' | 'game' | 'user' | 'page' | 'pages' | 'file' | 'to' | 'title' | 'subject' | 'from' | 'only' | 'category', string>> & { name?: boolean; skip?: string[] };

const fail = (msg: string): never => { throw new Error(msg); };
const posInt = (v: string | undefined, d: number) => { if (v === undefined) return d; const n = Number(v); return Number.isInteger(n) && n > 0 ? n : fail(`not a positive number: ${v}`); };
/** Download id from /d/<id>/..., download.php?t=<id>, showthread.php?t=<id> or a bare number. */
export const downloadId = (s: string) => Number(/\/d\/(\d+)/.exec(s)?.[1] ?? /[?&]t=(\d+)/.exec(s)?.[1] ?? (/^\d+$/.test(s) ? s : fail(`not a download url or id: ${s}`)));
/** Reply target: a post (p=<id>) or a thread (t=<id>, /t/<id>, bare number). */
export function replyTarget(s: string): { t?: number; p?: number } {
  const p = /[?&]p=(\d+)/.exec(s)?.[1];
  if (p) return { p: Number(p) };
  const t = /[?&]t=(\d+)/.exec(s)?.[1] ?? /\/t\/(\d+)/.exec(s)?.[1] ?? (/^\d+$/.test(s) ? s : undefined);
  return t ? { t: Number(t) } : fail(`not a thread/post url or thread id: ${s}`);
}
const readText = (f: string | undefined) => {
  if (!f) fail('--file <text file> is required');
  const t = readFileSync(f!, 'utf8').replace(/\r\n/g, '\n').trim();
  if (!t) fail(`${f} is empty`);
  if (t.length > 10000) fail(`${f}: over 10000 characters`);
  return t;
};

type Row = { what: string; by: string; at: string; imadethis: boolean };
/** listing.json (see listing.example.json) -> the fields the wizard import takes; the rest comes from the open wizard. */
export function wizardOverlay(l: any, readFile: (rel: string) => string = () => fail('no file reader')) {
  if (typeof l !== 'object' || l === null) fail('listing: not a JSON object');
  const s = (k: string, req = false) => { const v = l[k]; if (v === undefined && !req) return undefined; if (typeof v !== 'string' || (req && !v.trim())) fail(`listing.${k}: text required`); return v as string; };
  const list = (k: string) => { const v = l[k] ?? []; if (!Array.isArray(v) || v.some((x) => typeof x !== 'string')) fail(`listing.${k}: list of text`); return [...new Set((v as string[]).map((x) => x.trim()).filter(Boolean))]; };
  const game = (s('game') ?? 'TS3').toUpperCase();
  if (!['TS2', 'TS3', 'TS4'].includes(game)) fail('listing.game: TS2, TS3 or TS4');
  const title = s('title', true)!.trim();
  if (title.length > 100) fail('listing.title: over 100 characters');
  const description = l.descriptionFile !== undefined ? readFile(s('descriptionFile', true)!) : s('description', true)!;
  const rows = (k: string): Row[] => {
    const v = l.credits?.[k] ?? [];
    if (!Array.isArray(v)) fail(`listing.credits.${k}: list`);
    return v.map((c: any, i: number) => {
      if (typeof c?.what !== 'string' || typeof c?.by !== 'string' || typeof c?.url !== 'string' || !/^https?:\/\/\S+$/.test(c.url)) fail(`listing.credits.${k}[${i}]: { what, by, url } with an http(s) url`);
      return { what: c.what.trim(), by: c.by.trim(), at: c.url.trim(), imadethis: false };
    });
  };
  return {
    game, title, description: description.replace(/\r\n/g, '\n').trim(), keywords: list('keywords'), packs: list('packs'),
    credits: { included: rows('included'), required: rows('required'), meshes: rows('meshes') },
    ...(s('relatedUploads') ? { relateduploadtext: s('relatedUploads') } : {}),
    ...(s('customInstall') ? { custominstalltext: s('customInstall') } : {}),
    ...(s('multipost') ? { multiposttext: s('multipost') } : {}),
  };
}

/** Command line -> job: what the extension runs and the page its tab opens on (the only place URLs are built). */
export function makeJob(pos: string[], o: Opts): Job {
  const [cmd, sub, arg] = pos;
  const page = posInt(o.page, 1);
  switch (cmd) {
    case 'whoami': return { cmd, args: { name: !!o.name }, url: `${SITE}/` };
    case 'search':
      if (sub === 'downloads') {
        const query = o.query ?? o.tag ?? fail('search downloads: --query or --tag'); // the site's download search is by tag text
        const gs = GAMES[(o.game ?? 'all').toLowerCase()] ?? fail('--game: ts2, ts3, ts4 or all');
        return { cmd: 'search-downloads', args: { query, gs, page }, url: `${SITE}/downloads.php?showType=1&gs=${gs}&p=${page}&tag=${enc(query)}` };
      }
      if (sub === 'forums') {
        if (!o.query && !o.user) fail('search forums: --query and/or --user');
        const q = ['do=process', `query=${enc(o.query ?? '')}`, 'showposts=1', ...(o.user ? [`searchuser=${enc(o.user)}`, 'exactname=1'] : [])];
        return { cmd: 'search-forums', args: {}, url: `${SITE}/search.php?${q.join('&')}` };
      }
      return fail('search downloads|forums');
    case 'download': {
      const id = downloadId(sub ?? fail('download <url|id>'));
      return { cmd, args: { id, page, pages: Math.min(posInt(o.pages, 1), 5) }, url: `${SITE}/download.php?t=${id}` };
    }
    case 'download-files': {
      const id = downloadId(sub ?? fail('download-files <url|id>'));
      const only = (o.only ?? '').split(',').map((x) => x.trim()).filter(Boolean);
      return { cmd, args: { id, only, skip: o.skip ?? [] }, url: `${SITE}/download.php?t=${id}` };
    }
    case 'top-mods': {
      const game = (o.game ?? 'ts3').toLowerCase(), cat = (o.category ?? 'gamemods').toLowerCase();
      const c = TOP_CATEGORIES[game]?.[cat] ?? fail(`top-mods: only ${Object.entries(TOP_CATEGORIES).map(([g, cs]) => Object.keys(cs).map((k) => `--game ${g} --category ${k}`)).join(', ')}`);
      return { cmd, args: { page }, url: `${SITE}/downloads/${game}/${c}/page/${page}/?csort=7` };
    }
    case 'my-uploads': return { cmd, args: { page }, url: `${SITE}/` };
    case 'inbox': return { cmd, args: { page }, url: `${SITE}/private.php${page > 1 ? `?folderid=0&page=${page}` : ''}` };
    case 'pm': {
      const id = posInt(sub ?? fail('pm <id>'), 0);
      return { cmd, args: { id }, url: `${SITE}/private.php?do=showpm&pmid=${id}` };
    }
    case 'draft': {
      const text = readText(o.file);
      if (sub === 'comment') { const id = downloadId(arg ?? fail('draft comment <download>')); return { cmd: 'draft-comment', args: { text }, url: `${SITE}/download.php?t=${id}`, draft: true }; }
      if (sub === 'reply') {
        const r = replyTarget(arg ?? fail('draft reply <thread/post>'));
        return { cmd: 'draft-reply', args: { text }, url: `${SITE}/newreply.php?do=newreply&noquote=1&${r.p ? `p=${r.p}` : `t=${r.t}`}`, draft: true };
      }
      if (sub === 'pm') return { cmd: 'draft-pm', args: { to: o.to ?? fail('--to'), title: o.title ?? fail('--title'), text }, url: `${SITE}/private.php?do=newpm`, draft: true };
      if (sub === 'contact') return { cmd: 'draft-contact', args: { subject: o.subject ?? fail('--subject'), text }, url: `${SITE}/sendmessage.php`, draft: true };
      return fail('draft comment|reply|pm|contact');
    }
    case 'upload-draft': {
      const f = o.from ?? fail('upload-draft --from listing.json');
      const listing = wizardOverlay(JSON.parse(readFileSync(f, 'utf8')), (rel) => readFileSync(resolve(dirname(f), rel), 'utf8'));
      return { cmd, args: { listing }, url: `${WIZARD}/`, draft: true };
    }
  }
  return fail(`unknown command ${cmd ?? ''}: see the header of tools/mts-helper/cli/mts.ts`);
}

const pidAlive = (pid: number) => { try { process.kill(pid, 0); return true; } catch (e: any) { return e?.code === 'EPERM'; } };
/** A lock is stale when the PID it records is dead (a killed run); one without a PID only after 10 min. */
export function staleLock(text: string, mtimeMs: number, now: number, alive: (pid: number) => boolean): boolean {
  const pid = Number(text.trim());
  return Number.isInteger(pid) && pid > 0 ? !alive(pid) : now - mtimeMs > 600_000;
}
/** Most Downloaded rank of card i (0-based) on page p: 20 cards per page [verified: top-mods.json, 50 pages = 1000]. */
export const topRank = (p: number, i: number) => (p - 1) * 20 + i + 1;

/** One job at a time across CLI processes, and >= 3 s after the previous job ended. */
async function lock(): Promise<() => void> {
  const f = join(tmpdir(), 'mts-helper.lock'), last = join(tmpdir(), 'mts-helper.last');
  for (const t0 = Date.now(); ;) {
    try { writeFileSync(f, String(process.pid), { flag: 'wx' }); break; } catch { /* held */ }
    try { if (staleLock(readFileSync(f, 'utf8'), statSync(f).mtimeMs, Date.now(), pidAlive)) { unlinkSync(f); continue; } } catch { continue; }
    if (Date.now() - t0 > 300_000) fail(`another MTS helper job still runs (delete ${f} if not)`);
    await sleep(1000);
  }
  try { const wait = Number(readFileSync(last, 'utf8')) + GAP_MS - Date.now(); if (wait > 0) await sleep(wait); } catch { /* first job */ }
  return () => { try { writeFileSync(last, String(Date.now())); unlinkSync(f); } catch { /* already gone */ } };
}

/** Runs one job in Chrome; the parsed result, or null when none came in time (exit code 3 set). */
async function runJob(job: Job, v: Record<string, unknown>): Promise<any> {
  const timeoutS = posInt(v.timeout as string | undefined, job.cmd === 'download-files' ? 3600 : job.draft ? 60 : 120), profile = profileDir(v.profile as string | undefined);
  const release = await lock();
  try {
    const h = await handoff({ cmd: job.cmd, args: job.args, draft: !!job.draft });
    const url = `${job.url}${job.url.includes('?') ? '&' : '?'}${h.cb}`;
    const opened = async () => { for (let i = 0; i < 40 && !h.gated(); i++) await sleep(250); return h.gated(); };
    await openJob(url, { profile, active: !!job.draft, opened });
    let timer: NodeJS.Timeout | undefined; // cleared below: a pending timeout must not keep the CLI alive, nor be unref'd (the handoff server is)
    const out = await Promise.race([h.result, new Promise<null>((r) => { timer = setTimeout(r, timeoutS * 1000, null); })]);
    clearTimeout(timer);
    h.close();
    if (out === null) {
      console.error(`no result after ${timeoutS}s: check Chrome profile "${profile}" has the MTS helper loaded (tools/mts-helper/README.md) and is logged in to modthesims.info, then rerun`);
      process.exitCode = 3;
      return null;
    }
    const r = JSON.parse(out);
    if (r.ok === false) process.exitCode = 1;
    return r;
  } finally { release(); }
}

/** download-list input: an array of items or { items }, each a download id, url or { id | url }. */
export function listIds(l: any): number[] {
  const items: any[] = Array.isArray(l) ? l : Array.isArray(l?.items) ? l.items : fail('list: an array or { items: [...] }');
  return [...new Set(items.map((x) => downloadId(String(typeof x === 'object' && x !== null ? x.id ?? x.url ?? '' : x))))];
}
/** File names already saved in an item's folder (lower case), and whether download-list finished that item. */
export function present(dir: string): { names: string[]; done: boolean } {
  if (!existsSync(dir)) return { names: [], done: false };
  const all = readdirSync(dir);
  return { names: all.filter((f) => f !== DONE && !/\.(crdownload|tmp)$/i.test(f)).map((f) => f.toLowerCase()), done: all.includes(DONE) };
}

async function main(argv: string[]) {
  const { values: v, positionals } = parseArgs({ args: argv, allowPositionals: true, options: Object.fromEntries([
    ...['query', 'tag', 'game', 'user', 'page', 'pages', 'file', 'to', 'title', 'subject', 'from', 'profile', 'timeout', 'only', 'category', 'out', 'downloads']
      .map((k) => [k, { type: 'string' }]),
    ['name', { type: 'boolean' }], ['print', { type: 'boolean' }], ['self-check', { type: 'boolean' }],
  ]) as any });
  if (v['self-check']) return selfCheck();
  const root = join((v.downloads as string | undefined) ?? join(homedir(), 'Downloads'), 'mts-compat'); // Chrome's default folder
  const cmd = positionals[0];
  if (cmd === 'top-mods') {
    const pages = Math.min(posInt(v.pages as string | undefined, 1), 20), p0 = posInt(v.page as string | undefined, 1), items: unknown[] = [];
    for (let p = p0; p < p0 + pages; p++) {
      const r = await runJob(makeJob(['top-mods'], { ...(v as Opts), page: String(p) }), v);
      if (!r?.ok) { console.error(`page ${p}: ${r?.error ?? 'no result'}`); break; }
      if (!r.results.length) break;
      items.push(...r.results.map((x: any, i: number) => ({ rank: topRank(p, i), page: p, ...x })));
    }
    const out = (v.out as string | undefined) ?? 'mts-top-mods.json';
    writeFileSync(out, JSON.stringify({ source: makeJob(['top-mods'], v as Opts).url, items }, null, 2) + '\n');
    console.log(`${items.length} downloads -> ${out}`);
    return;
  }
  if (cmd === 'download-list') {
    const ids = listIds(JSON.parse(readFileSync((v.from as string | undefined) ?? fail('download-list --from list.json'), 'utf8')));
    let hit = false, n = 0;
    for (const id of ids) {
      const dir = join(root, String(id)), have = present(dir);
      if (have.done) { console.log(`${id}: done before, skipped`); continue; }
      if (hit) await sleep(ITEM_GAP_MS + Math.random() * 15000);
      hit = true;
      const r = await runJob(makeJob(['download-files', String(id)], { ...(v as Opts), skip: have.names }), v);
      if (!r?.ok) { console.error(`${id}: ${r?.error ?? 'no result'}; stopped (rerun to resume)`); process.exitCode ||= 1; return; }
      mkdirSync(dir, { recursive: true });
      writeFileSync(join(dir, DONE), JSON.stringify({ id, files: r.files, skipped: r.skipped }, null, 2) + '\n');
      console.log(`${id}: ${r.files.length} saved, ${r.skipped.length} already there (${r.listed} listed)`);
      n++;
    }
    console.log(`${n} of ${ids.length} items downloaded now`);
    return;
  }
  const skip = cmd === 'download-files' && positionals[1] ? present(join(root, String(downloadId(positionals[1])))).names : undefined;
  const job = makeJob(positionals, { ...(v as Opts), skip });
  if (v.print) { console.log(JSON.stringify(job.args, null, 2)); return; } // upload-draft dry run: the overlay only
  const r = await runJob(job, v);
  if (r) console.log(JSON.stringify(r, null, 2));
}

async function selfCheck() {
  const assert = (await import('node:assert')).strict;
  await import('../ext/src/sel.ts');
  const S = (globalThis as any).mtsSel;
  // Fixtures: synthetic markup in the live pages' structure (names and text made up).
  const card = `<li data-component="" class="smol-card-component"><div class="thumbnailwrapper"><a href='/d/123/some-mod.html'><img/></a></div>
    <div class="downloadDetails"><p class="downloadtitle clamped"><a href='/d/123/some-mod.html' title="">Some &amp; Mod</a></p>
    <p class="downloadcreator" >by <span class="downloadcreatorname"><strong><a href="/m/42">Creator</a></strong></span>
    27th&nbsp;Aug&nbsp;2026 at 11:46am <!--  --></p><div class="downloadCardFooter"><span><img class="image is-inline epicon" src="x.gif" title="Sims 3" /></span>
    <span><i class="fa-light fa-comments" title="Comments"></i> 5 <i class="fa-light fa-eye fa-lg" title="Views"></i> 1.1k
    <i class="fa-light fa-heart" title="Favourited"></i> 2</span></div><p class="forumtitles"><a href="/x">Mods</a> &raquo; <a href="/y">Gameplay</a></p></div></li>`;
  assert.deepEqual(S.cards(`<ul>${card}${card.replaceAll('123', '124')}</ul>`)[0], {
    id: '123', url: 'https://modthesims.info/d/123/some-mod.html', title: 'Some & Mod', creator: 'Creator', date: '27th Aug 2026 at 11:46am',
    game: 'Sims 3', comments: 5, views: 1100, favourited: 2, category: 'Mods > Gameplay' });
  assert.equal(S.cards(`${card}${card}`).length, 2);
  assert.equal(S.cards(card.replaceAll("'", '"'))[0]?.id, '123'); // rendered DOM (outerHTML) uses double quotes
  const dl = `<section id="scroll_title"><h1> <img src="x"/> Bike speeds! *6 flavors*</h1></section><div id="statistics_bar"><span>Downloaded <span class="bold">5,837</span> times</span>
    <span><span id="numthanksf" class="bold">525</span> Thanks</span><span><span class="bold">53</span> Favourited</span><span><span class="bold">38,231</span> Views</span></div>
    <script>iframe.src = '/showthread.php?t=355834&chat=1&goto=newpost&fromdownload=1';</script>`;
  assert.deepEqual(S.download(dl), { title: 'Bike speeds! *6 flavors*', downloads: 5837, thanks: 525, favourited: 53, views: 38231, threadId: '355834' });
  const post = (id: number, who: string, msg: string) => `<article id="post${id}" class="chat-box chat-left "><div class="chat-messagebox-inner"><strong><a href="/m/7" target="_blank">${who}</a></strong>
    <div class="column mr-0"><i class="fa-regular fa-clock"></i> <span class="hidden-phone">21st&nbsp;Jul&nbsp;2009 at 12:40&nbsp;AM &#8211; </span> 17 years ago</div>
    <div class="chat-message"> ${msg} </div><div class="columns chat-message-footer"><span>Read</span></div></div></article>`;
  const th = `<span>23 total comments (20 feedback, 3 thanks)</span>${post(1, 'Alice', 'Which one?<br />\n<br />\nThanks <b>a lot</b> &lt;3')}${post(2, 'Bob', '<div class="quote">q</div>ok')}<a href="showthread.php?t=9&amp;page=2">2</a>`;
  const c = S.comments(th);
  assert.equal(c.total, 23);
  assert.equal(c.pages, 2);
  assert.deepEqual(c.items[0], { postId: '1', author: 'Alice', date: '21st Jul 2009 at 12:40 AM', text: 'Which one?\n\nThanks a lot <3' });
  assert.equal(c.items[1].text, 'q\nok');
  assert.equal(S.loggedIn('<input id="vb_login_username" type="text" name="vb_login_username" />'), false);
  assert.equal(S.loggedIn('<a href="/login.php?do=logout&amp;logouthash=x">Log out</a>'), true);
  assert.deepEqual(S.selfUser('<a href="/m/42">Me</a> <a href="/private.php">PMs</a> <a href="/login.php?do=logout">Log out</a>'), { id: '42', name: 'Me' });
  assert.equal(S.selfUser('<a href="/m/42">Me</a>'), null);
  assert.deepEqual(S.selfUser('<a href="/member.php?u=42">My Profile</a><a href="/profile.php?do=editprofile">Edit Profile</a><a href="/login.php?do=logout&amp;logouthash=x">Logout</a>'), { id: '42', name: '' });
  const res = S.forumResults(`<a href="/showthread.php?t=590143">Guidelines</a><div id="searchresults"><a href="showthread.php?p=77#post77">Re: Bike &amp; speed</a>
    <a href="showthread.php?t=55" id="thread_title_55">Bike speed</a><a href="showthread.php?t=55">Bike speed</a></div>`);
  assert.deepEqual(res.map((r: any) => `${r.kind}:${r.id}:${r.title}`), ['post:77:Re: Bike & speed', 'thread:55:Bike speed']);
  const inbox = S.inbox(`<tr><td class="alt2"><img src="images/statusicon/pm_new.gif" /></td><td class="alt1Active" id="m901">
    <div><span style="float:right" class="smallfont">Today</span><a href="private.php?do=showpm&amp;pmid=901">Hello</a></div>
    <div class="smallfont"><span style="float:right">10:00 AM</span>Sender</div></td></tr>
    <tr><td class="alt2"><img src="images/statusicon/pm_old.gif" /></td><td class="alt1Active" id="m900"><div><span style="float:right" class="smallfont">Yesterday</span><a href="private.php?do=showpm&amp;pmid=900">Old</a></div>
    <div class="smallfont"><span style="float:right">9:00 AM</span>Other</div></td></tr>`);
  assert.deepEqual(inbox.map((m: any) => [m.id, m.title, m.sender, m.unread]), [['901', 'Hello', 'Sender', true], ['900', 'Old', 'Other', false]]);
  assert.equal(inbox[0].date, 'Today 10:00 AM');
  assert.deepEqual(S.pm(`<title>Hi there</title><a class="bigusername" href="member.php?u=1">Sender</a><div id="post_message_5">Line 1<br />Line 2</div> <!-- / message -->`),
    { title: 'Hi there', from: 'Sender', date: '', text: 'Line 1\nLine 2' });
  assert.equal(S.num('2.3m'), 2300000);

  // Commands -> jobs (URLs) and input checks.
  const j = (s: string, o: Opts = {}) => makeJob(s.split(' '), o);
  assert.equal(j('search downloads', { query: 'bike speed', game: 'ts3' }).url, `${SITE}/downloads.php?showType=1&gs=2&p=1&tag=bike%20speed`);
  assert.equal(j('search forums', { user: 'A B' }).url, `${SITE}/search.php?do=process&query=&showposts=1&searchuser=A%20B&exactname=1`);
  assert.deepEqual(j('download https://modthesims.info/d/355834/x.html', { pages: '9' }).args, { id: 355834, page: 1, pages: 5 });
  assert.equal(downloadId('https://modthesims.info/download.php?t=700522'), 700522);
  assert.throws(() => downloadId('https://evil.example/'), /not a download/);
  assert.deepEqual(replyTarget('https://modthesims.info/showthread.php?p=77#post77'), { p: 77 });
  assert.deepEqual(replyTarget('https://modthesims.info/t/517758'), { t: 517758 });
  assert.equal(j('pm 12').url, `${SITE}/private.php?do=showpm&pmid=12`);
  assert.throws(() => j('pm x'), /positive number/);
  assert.throws(() => j('send pm'), /unknown command/);
  assert.equal(j('whoami').args.name, false);
  assert.deepEqual(j('download-files https://modthesims.info/d/123/x.html', { only: 'a.zip, B ' }).args, { id: 123, only: ['a.zip', 'B'], skip: [] });
  assert.equal(j('top-mods', { page: '3' }).url, `${SITE}/downloads/ts3/414/page/3/?csort=7`);
  assert.equal(topRank(1, 0), 1); assert.equal(topRank(6, 0), 101); assert.equal(topRank(25, 19), 500);
  assert.equal(staleLock(String(process.pid), Date.now(), Date.now(), pidAlive), false); // live holder keeps it
  assert.equal(staleLock('4242', Date.now(), Date.now(), () => false), true); // killed run: dead PID = stale at once
  assert.equal(staleLock('4242', 0, Date.now(), () => true), false); // long live job is never stolen
  assert.equal(staleLock('', Date.now() - 700_000, Date.now(), () => true), true); // no PID: old age rule
  assert.throws(() => j('top-mods', { category: 'cc' }), /only --game ts3 --category gamemods/);
  assert.deepEqual(listIds({ items: [{ id: '5', url: 'x' }, { url: 'https://modthesims.info/d/7/y.html' }, 9, '5'] }), [5, 7, 9]);
  assert.throws(() => listIds({}), /array/);
  const tmp = mkdtempSync(join(tmpdir(), 'mts-dl-'));
  try {
    assert.deepEqual(present(join(tmp, 'none')), { names: [], done: false });
    writeFileSync(join(tmp, 'Mod.ZIP'), ''); writeFileSync(join(tmp, 'b.package.crdownload'), '');
    assert.deepEqual(present(tmp), { names: ['mod.zip'], done: false });
    writeFileSync(join(tmp, DONE), '{}');
    assert.equal(present(tmp).done, true);
  } finally { rmSync(tmp, { recursive: true, force: true }); }
  const files = S.getfiles(`<a href="/getfile.php?file=111">Mod_A.zip</a> <a href="https://chii.modthesims.info/getfile.php?file=112&amp;x=1"><b>Mod B</b>.package</a>
    <a href="/getfile.php?file=111">Mod_A.zip</a><a href="https://evil.example/getfile.php?file=1">x</a><a href="/download.php?t=1">page</a>`);
  assert.deepEqual(files, [{ file: '111', name: 'Mod_A.zip', url: 'https://modthesims.info/getfile.php?file=111' },
    { file: '112', name: 'Mod B.package', url: 'https://chii.modthesims.info/getfile.php?file=112&x=1' }]);

  const ov = wizardOverlay({ title: ' My mod ', description: '[b]Hi[/b]\r\n', packs: ['World Adventures', 'World Adventures'], keywords: ['a', ' ', 'b'],
    credits: { required: [{ what: 'Tool', by: 'Someone', url: 'https://example.com/t' }] }, relatedUploads: 'x' });
  assert.deepEqual(ov, { game: 'TS3', title: 'My mod', description: '[b]Hi[/b]', keywords: ['a', 'b'], packs: ['World Adventures'],
    credits: { included: [], required: [{ what: 'Tool', by: 'Someone', at: 'https://example.com/t', imadethis: false }], meshes: [] }, relateduploadtext: 'x' });
  assert.throws(() => wizardOverlay({ title: 'x', description: 'y', credits: { meshes: [{ what: 'a', by: 'b', url: 'javascript:x' }] } }), /http\(s\) url/);
  assert.throws(() => wizardOverlay({ title: 'x' }), /description/);
  assert.equal(wizardOverlay({ title: 'x', descriptionFile: 'd.bbcode' }, () => 'from file').description, 'from file');
  const example = join(import.meta.dirname, '..', 'listing.example.json');
  assert.equal(wizardOverlay(JSON.parse(readFileSync(example, 'utf8')), (rel) => readFileSync(resolve(dirname(example), rel), 'utf8')).game, 'TS3');
  console.log('mts ok');
}

if (resolve(process.argv[1] ?? '') === import.meta.filename) {
  main(process.argv.slice(2)).catch((e) => { console.error(String(e?.message ?? e)); process.exitCode = 1; });
}
