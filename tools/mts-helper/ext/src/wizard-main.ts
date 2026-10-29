// MTS helper, upload wizard (content script, page world, wizard.modthesims.info). job.ts posts { mtsWizardImport }
// after its job gate; this builds the wizard's own Save/Load JSON and loads it with the wizard's importData(), the same
// thing its "Import Data" button does. Local only: nothing is uploaded or submitted; the human attaches the files and
// presses Submit. Format read from the wizard page code (read-only) on 2026-10-29 [verified]: importData() reads the
// keys below from the textarea #importData, plus filesUpload / imagesUpload / keywords / ccincluded / ccrequired /
// meshes / searchparms component state and `objecttype ` (with a trailing space). Values we do not set are copied
// from the open wizard, so its session values (posthash, poststarttime, files already attached) stay as they are.
// A page script could post the same message itself; that gains it nothing it could not do on this page anyway.

type WizRow = { what: string; by: string; at: string; imadethis: boolean };
type Overlay = {
  game: string; title: string; description: string; keywords: string[]; packs: string[];
  credits: { included: WizRow[]; required: WizRow[]; meshes: WizRow[] };
  relateduploadtext?: string; custominstalltext?: string; multiposttext?: string;
};
type Pack = { id: number; name: string };

const WIZ_KEYS = ['title', 'description', 'multiposttext', 'custominstalltext', 'relateduploadtext', 'descriptionHTML', 'type', 'game',
  'threadid', 'poststarttime', 'posthash', 'showSelectGame', 'forumid', 'category', 'hasSelectedSection', 'requireCategory', 'parents',
  'qstatus', 'currentStatus', 'games', 'metadataHTML', 'epicons', 'showSubcategorySelector', 'completedPage', 'hasmrm'];

const copy = (v: unknown) => JSON.parse(JSON.stringify(v ?? null));

async function wizardLoad(o: Overlay) {
  const w = window as unknown as { app?: any; importData?: () => void };
  for (let i = 0; i < 60 && !w.app?.$refs?.keywords; i++) await new Promise((r) => setTimeout(r, 250));
  const app = w.app, area = document.getElementById('importData') as HTMLTextAreaElement | null;
  if (!app?.$refs?.keywords || typeof w.importData !== 'function' || !area) throw new Error('wizard page not ready or changed');
  const d = app.$data, r = app.$refs, data: Record<string, unknown> = {};
  for (const k of WIZ_KEYS) data[k] = copy(d[k]);
  data['objecttype '] = d.objecttype;
  for (const k of ['filesUpload', 'imagesUpload']) data[k] = { hasAllRequiredFiles: r[k].hasAllRequiredFiles, processed: copy(r[k].processed), slots: copy(r[k].slots) };
  data.searchparms = { loadedparms: copy(r.searchparms.loadedparms), searchparms: copy(r.searchparms.searchparms) };

  // Packs Required: names (or ids) -> the wizard's pack ids, from its own pack list for the game.
  const ep = await (await fetch(`/api/epicons.php?game=${encodeURIComponent(o.game)}`, { credentials: 'same-origin' })).json();
  const packs: Pack[] = ['basegame', 'eps', 'sps', 'gps', 'kits', 'store'].flatMap((k) => [ep?.[k] ?? []].flat());
  const ids: number[] = [], unknownPacks: string[] = [];
  for (const p of o.packs) {
    const hit = packs.find((x) => x.name.toLowerCase() === p.toLowerCase() || String(x.id) === p);
    if (hit) ids.push(hit.id); else unknownPacks.push(p);
  }

  Object.assign(data, {
    title: o.title, description: o.description, epicons: ep, games: ids,
    keywords: { keywords: o.keywords },
    ccincluded: { links: o.credits.included }, ccrequired: { links: o.credits.required }, meshes: { links: o.credits.meshes },
  });
  for (const k of ['relateduploadtext', 'custominstalltext', 'multiposttext'] as const) if (o[k]) data[k] = o[k];
  area.value = JSON.stringify(data);
  w.importData();
  return { ok: true, title: o.title, packs: ids.length, unknownPacks, keywords: o.keywords.length,
    credits: o.credits.included.length + o.credits.required.length + o.credits.meshes.length, sent: false };
}

addEventListener('message', async (e: MessageEvent) => {
  if (e.source !== window || e.origin !== location.origin || !e.data?.mtsWizardImport) return;
  let res: Record<string, unknown>;
  try { res = await wizardLoad(e.data.mtsWizardImport as Overlay); } catch (err) { res = { ok: false, error: String((err as Error)?.message ?? err) }; }
  window.postMessage({ mtsWizardDone: res }, location.origin);
});
