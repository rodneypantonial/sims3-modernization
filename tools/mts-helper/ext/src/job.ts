// MTS helper job runner (content script, isolated world, modthesims.info + wizard.modthesims.info).
// A job runs only in a tab the CLI opened: the tab URL carries ?mts-cb=<port>.<token>; bg.ts asks the CLI's
// 127.0.0.1 server for that token and gets the job back (cli/handoff.ts). Any other link has no live token: nothing runs.
// Reads: same-origin GETs only, through get() (one request at a time, >= 3 s apart). Drafts: fill the site's own form
// in this visible tab and stop; this file never submits a form, clicks a button or sends a POST.
// download-files: asks bg.ts to save this page's getfile links (chrome.downloads, MTS hosts only), one file at a time,
// >= 30 s apart, stopping at the first error.
// The token leaves the address bar at once and is dropped once the result is delivered.

declare const mtsSel: any; // sel.ts, loaded first in the same world

const MTS_CB = 'mts-cb';
const GAP_MS = 3000;
let lastRequest = Date.now(); // the page load itself counts as a request

const sleep = (ms: number) => new Promise((r) => setTimeout(r, ms));

/** The only network call of the content scripts: GET a same-origin path, paced like a person clicking. */
async function get(path: string): Promise<string> {
  if (!/^\/[^/\\]/.test(path)) throw new Error('get: same-origin path only');
  const wait = lastRequest + GAP_MS + Math.random() * 1500 - Date.now();
  if (wait > 0) await sleep(wait);
  const r = await fetch(path, { credentials: 'same-origin', cache: 'no-store' });
  lastRequest = Date.now();
  if (!r.ok) throw new Error(`HTTP ${r.status} on ${path.split('?')[0]}`);
  return r.text();
}

type Job = { cmd: string; args: Record<string, unknown>; draft?: boolean };
const str = (v: unknown) => (typeof v === 'string' ? v : '');
const int = (v: unknown, d: number) => (Number.isInteger(v) && (v as number) > 0 ? (v as number) : d);
const page = () => document.documentElement.outerHTML;
const FILE_GAP_MS = 30000;
const words = (v: unknown) => (Array.isArray(v) ? v : []).filter((x): x is string => typeof x === 'string' && x !== '').map((x) => x.toLowerCase());
const needLogin = () => { if (!mtsSel.loggedIn(page())) throw new Error('not logged in: log in to modthesims.info in this Chrome profile, then rerun'); };

function banner(msg: string) {
  const d = document.createElement('div');
  d.textContent = msg;
  d.style.cssText = 'position:fixed;top:0;left:0;right:0;z-index:2147483647;background:#fd5;color:#000;font:bold 14px sans-serif;padding:8px;text-align:center';
  document.documentElement.appendChild(d);
}

/** Put text into one form field of this page (no submit). Returns the selector that was filled. */
function fill(sel: string, value: string): string {
  const el = document.querySelector(sel) as HTMLInputElement | HTMLTextAreaElement | HTMLSelectElement | null;
  if (!el) throw new Error(`form field not found: ${sel} (page layout changed or not logged in)`);
  if (el instanceof HTMLSelectElement) {
    const opts = [...el.options];
    const o = opts.find((x) => x.text.trim().toLowerCase() === value.toLowerCase()) ?? opts.find((x) => x.text.toLowerCase().includes(value.toLowerCase()));
    if (!o) throw new Error(`no option "${value}" in ${sel}`);
    el.value = o.value;
  } else el.value = value;
  el.dispatchEvent(new Event('input', { bubbles: true }));
  el.dispatchEvent(new Event('change', { bubbles: true }));
  el.style.outline = '3px solid #f90';
  el.scrollIntoView({ block: 'center' });
  return sel;
}

async function run(job: Job, cb: string): Promise<Record<string, unknown>> {
  const a = job.args, F = mtsSel.FORM;
  switch (job.cmd) {
    case 'whoami': {
      const loggedIn = mtsSel.loggedIn(page());
      return { loggedIn, ...(a.name && loggedIn ? { name: mtsSel.selfUser(page())?.name ?? null } : {}) };
    }
    // Read jobs: the CLI opened this tab on the page to read (cli/mts.ts jobUrl), so page 1 costs no extra request.
    case 'top-mods': return { page: int(a.page, 1), results: mtsSel.cards(page()) };
    case 'search-downloads': return { page: int(a.page, 1), results: mtsSel.cards(page()) };
    case 'search-forums': needLogin(); return { results: mtsSel.forumResults(page()) }; // guest search answers 401 [verified]
    case 'download': {
      const info = mtsSel.download(page());
      const tid = info.threadId ?? String(a.id);
      const from = int(a.page, 1), to = from + Math.min(int(a.pages, 1), 5) - 1;
      const items: unknown[] = [];
      let total = null, pages = 1;
      for (let p = from; p <= to; p++) {
        const c = mtsSel.comments(await get(`/showthread.php?t=${tid}&chat=1&fromdownload=1${p > 1 ? `&page=${p}` : ''}`));
        total = c.total; pages = c.pages; items.push(...c.items);
        if (p >= pages) break;
      }
      return { id: String(a.id), url: `https://modthesims.info/download.php?t=${a.id}`, ...info, comments: { total, pages, from, items } };
    }
    case 'download-files': {
      const listed = mtsSel.getfiles(page());
      if (!listed.length) throw new Error('no getfile links on this page (not logged in, or the file table changed: sel.ts getfiles)');
      const only = words(a.only), skip = new Set(words(a.skip));
      const want = listed.filter((f: { name: string }) => !only.length || only.some((o) => f.name.toLowerCase().includes(o)));
      const files: unknown[] = [], skipped: string[] = [];
      for (const f of want) {
        if (skip.has(f.name.toLowerCase())) { skipped.push(f.name); continue; }
        if (files.length) await sleep(FILE_GAP_MS + Math.random() * 5000);
        const r = await chrome.runtime.sendMessage({ mtsDownload: { cb, url: f.url, name: f.name } }).catch(() => null);
        if (!r?.ok) return { ok: false, error: `${f.name}: ${r?.error ?? 'no answer from the extension'}`, id: String(a.id), files, skipped, listed: listed.length };
        let st: any = null;
        for (let t0 = Date.now(); Date.now() - t0 < 900000; await sleep(2000)) {
          st = await chrome.runtime.sendMessage({ mtsDownloadState: r.downloadId }).catch(() => null);
          if (!st || st.state !== 'in_progress') break;
        }
        if (st?.state !== 'complete') return { ok: false, error: `${f.name}: ${st?.error ?? st?.state ?? 'no state'}`, id: String(a.id), files, skipped, listed: listed.length };
        files.push({ name: f.name, saved: st.filename, bytes: st.bytes });
      }
      return { id: String(a.id), files, skipped, listed: listed.length, matched: want.length };
    }
    case 'my-uploads': {
      needLogin();
      const me = mtsSel.selfUser(page());
      if (!me) throw new Error('own member link not found (selector selfUser in sel.ts needs a live check)');
      const p = int(a.page, 1);
      return { page: p, uploads: mtsSel.cards(await get(`/downloads/all/?u=${me.id}${p > 1 ? `&p=${p}` : ''}`)) };
    }
    case 'inbox': needLogin(); return { page: int(a.page, 1), messages: mtsSel.inbox(page()) };
    case 'pm': needLogin(); return { id: String(a.id), ...mtsSel.pm(page()) };
    case 'draft-comment': needLogin(); return done([fill(F.comment, str(a.text))]);
    case 'draft-reply': needLogin(); return done([fill(F.reply, str(a.text))]);
    case 'draft-pm': needLogin(); return done([fill(F.pmTo, str(a.to)), fill(F.pmTitle, str(a.title)), fill(F.pmMessage, str(a.text))]);
    case 'draft-contact': {
      needLogin();
      const filled: string[] = [];
      try { filled.push(fill(F.contactSubject, str(a.subject))); } catch { filled.push(fill(F.contactSubject, 'other'), fill(F.contactOther, str(a.subject))); }
      filled.push(fill(F.contactMessage, str(a.text)));
      return done(filled);
    }
    case 'upload-draft': {
      // The wizard's Vue app and importData() live in the page world: wizard-main.ts does the load there.
      const res = new Promise<Record<string, unknown>>((ok, fail) => {
        const t = setTimeout(() => fail(new Error('wizard did not answer in 30 s (not logged in, or the page changed)')), 30000);
        addEventListener('message', function l(e: MessageEvent) {
          if (e.source !== window || e.origin !== location.origin || !e.data?.mtsWizardDone) return;
          clearTimeout(t); removeEventListener('message', l); ok(e.data.mtsWizardDone);
        });
      });
      window.postMessage({ mtsWizardImport: a.listing }, location.origin);
      const r = await res;
      if (!r.ok) throw new Error(String(r.error));
      banner('MTS helper loaded the draft. Attach the files, check every step and the preview, then press Submit yourself.');
      return r;
    }
  }
  throw new Error(`unknown job ${job.cmd}`);
}

function done(filled: string[]) {
  banner("MTS helper filled this form. Check it, then press the site's button yourself (nothing was sent).");
  return { filled, sent: false };
}

(async () => {
  const fromUrl = new URLSearchParams(location.search).get(MTS_CB);
  if (fromUrl) {
    sessionStorage.setItem(MTS_CB, fromUrl);
    const u = new URL(location.href);
    u.searchParams.delete(MTS_CB);
    try { history.replaceState(history.state, '', u.href); } catch { /* keep going */ }
  }
  const cb = sessionStorage.getItem(MTS_CB);
  if (!cb) return;
  const job = (await chrome.runtime.sendMessage({ mtsVerify: cb }).catch(() => null)) as Job | null;
  if (!job || typeof job.cmd !== 'string') { sessionStorage.removeItem(MTS_CB); return; }
  let out: Record<string, unknown>;
  try { out = { ok: true, cmd: job.cmd, ...(await run({ ...job, args: job.args ?? {} }, cb)) }; }
  catch (e) { out = { ok: false, cmd: job.cmd, error: String((e as Error)?.message ?? e) }; }
  const sent = await chrome.runtime.sendMessage({ mtsSave: { cb, json: JSON.stringify(out) } }).catch(() => false);
  sessionStorage.removeItem(MTS_CB);
  if (sent && !job.draft) chrome.runtime.sendMessage('mts-done'); // read job: bg.ts closes the tab it opened
})();
