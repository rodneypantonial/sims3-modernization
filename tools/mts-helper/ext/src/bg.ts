// MTS helper service worker. Talks only to the CLI on 127.0.0.1; never to modthesims.info (the content scripts do
// that, in the tab), never anywhere else. Holds no cookies, passwords or site tokens.
//   job gate    content script -> { mtsVerify: cb } -> GET 127.0.0.1:<port>/<token> -> the job, or null
//   result      content script -> { mtsSave: { cb, json } } -> POST 127.0.0.1:<port>/<token>
//   job offer   poll.ts -> { mtsOffer } signed with the paired key (HMAC-SHA256) -> open the job tab
//   'mts-done'  a read job finished -> close the tab if this worker opened it

const HOSTS = ['modthesims.info', 'wizard.modthesims.info'];
const CB = /^(\d{2,5})\.([0-9a-f]{32})$/;
const local = (cb: unknown) => { const m = CB.exec(typeof cb === 'string' ? cb : ''); return m ? `http://127.0.0.1:${m[1]}/${m[2]}` : null; };
const fromSite = (s: chrome.runtime.MessageSender) => { try { return !!s.tab && HOSTS.includes(new URL(s.url ?? '').hostname); } catch { return false; } };
const isObj = (m: unknown): m is Record<string, any> => typeof m === 'object' && m !== null;

async function askJob(cb: unknown): Promise<unknown> {
  const u = local(cb);
  if (!u) return null;
  try { const r = await fetch(u, { cache: 'no-store', signal: AbortSignal.timeout(3000) }); return r.status === 200 ? await r.json() : null; } catch { return null; }
}
async function deliver(cb: unknown, json: unknown): Promise<boolean> {
  const u = local(cb);
  if (!u || typeof json !== 'string') return false;
  try { return (await fetch(u, { method: 'POST', body: json, signal: AbortSignal.timeout(10000) })).ok; } catch { return false; }
}

// Job tabs this worker opened (closed again after a read job).
const tabs = async () => ((await chrome.storage.session.get('jobTabs')).jobTabs ?? []) as number[];
const hex = (s: string) => new Uint8Array((s.match(/../g) ?? []).map((b) => parseInt(b, 16)));
const seen = new Set<string>();
// Offer = { url, active, ts, sig }: at most 60 s old, not seen before, https on an MTS host with an mts-cb token, signed
// with the key paired through options.html#pair (only the CLI command line can open that page). The job gate in the tab
// still asks the CLI for the token, so a replayed or forged URL runs nothing.
async function openJob(j: unknown) {
  if (!isObj(j)) return;
  const { url, active, ts, sig } = j;
  if (typeof url !== 'string' || typeof active !== 'boolean' || typeof ts !== 'number' || typeof sig !== 'string' || !/^[0-9a-f]{64}$/.test(sig)) return;
  if (Math.abs(Date.now() - ts) > 60000 || seen.has(sig)) return;
  let u: URL;
  try { u = new URL(url); } catch { return; }
  if (u.protocol !== 'https:' || !HOSTS.includes(u.hostname) || !CB.test(u.searchParams.get('mts-cb') ?? '')) return;
  const { jobKey } = await chrome.storage.local.get('jobKey');
  if (typeof jobKey !== 'string') return;
  const key = await crypto.subtle.importKey('raw', hex(jobKey), { name: 'HMAC', hash: 'SHA-256' }, false, ['verify']);
  if (!(await crypto.subtle.verify('HMAC', key, hex(sig), new TextEncoder().encode(`${ts}\n${active}\n${url}`)))) return;
  seen.add(sig);
  const t = await chrome.tabs.create({ url, active });
  if (t.id !== undefined) await chrome.storage.session.set({ jobTabs: [...(await tabs()).slice(-20), t.id] });
}

chrome.runtime.onMessage.addListener((m: unknown, s: chrome.runtime.MessageSender, reply: (v: unknown) => void) => {
  if (isObj(m) && 'mtsVerify' in m) {
    if (!fromSite(s)) return void reply(null);
    askJob(m.mtsVerify).then(reply);
    return true; // reply comes later
  }
  if (isObj(m) && 'mtsSave' in m) {
    if (!fromSite(s) || !isObj(m.mtsSave)) return void reply(false);
    deliver(m.mtsSave.cb, m.mtsSave.json).then(reply);
    return true;
  }
  if (m === 'mts-done' && fromSite(s)) {
    const id = s.tab?.id;
    void tabs().then((ts) => { if (id !== undefined && ts.includes(id)) chrome.tabs.remove(id); });
  }
  // Only from our own offscreen page (no tab), never from a web page or content script.
  if (isObj(m) && 'mtsOffer' in m && !s.tab && s.url === chrome.runtime.getURL('poll.html')) void openJob(m.mtsOffer);
});

const ensurePoller = async () => {
  if (!chrome.offscreen || (await chrome.offscreen.hasDocument())) return;
  try { await chrome.offscreen.createDocument({ url: 'poll.html', reasons: ['WORKERS'], justification: 'Ask the local MTS helper CLI for jobs' }); } catch { /* another wake-up created it */ }
};
void ensurePoller();
chrome.runtime.onStartup.addListener(() => void ensurePoller());
