// Offscreen page kept by bg.ts: asks the MTS helper CLI on 127.0.0.1:47831 (cli/chrome.ts offerJob) for a job once
// a second and hands it to bg.ts, which checks signature, age and host before it opens a tab. Local only: it never
// contacts modthesims.info. No CLI waiting = connection refused at once. POST, so Chrome sends the Origin header the
// CLI checks.
const poll = async () => {
  let got = false;
  try {
    const r = await fetch('http://127.0.0.1:47831/job', { method: 'POST', cache: 'no-store', signal: AbortSignal.timeout(2000) });
    if (r.status === 200) { got = true; chrome.runtime.sendMessage({ mtsOffer: await r.json() }); }
  } catch { /* no CLI job waiting */ }
  setTimeout(poll, got ? 150 : 1000);
};
void poll();
