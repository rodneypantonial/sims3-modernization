// Options page: pairing state. The CLI opens options.html#pair=<key> from the command line (web pages cannot open
// extension pages); the key signs job offers (bg.ts openJob). The key leaves the address bar, then the tab closes.
const pair = /^#pair=([0-9a-f]{64})$/.exec(location.hash)?.[1];
if (pair) {
  history.replaceState(null, '', location.pathname);
  chrome.storage.local.set({ jobKey: pair }, () => chrome.tabs.getCurrent((t) => { if (t?.id) chrome.tabs.remove(t.id); }));
}
chrome.storage.local.get('jobKey', ({ jobKey }) => {
  (document.getElementById('status') as HTMLElement).textContent = jobKey ? 'Paired with the MTS helper CLI.' : 'Not paired yet: the first CLI command pairs it.';
});
(document.getElementById('unpair') as HTMLElement).onclick = () => chrome.storage.local.remove('jobKey', () => location.reload());
