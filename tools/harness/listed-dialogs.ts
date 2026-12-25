// The dialog title check of save-matrix.ts --new-game jobs, shared with cycle.ts --strict-dialogs (their reload loads).
// --new-game <file.world> (queue save "menu"): the only dialogs it answers, by exact title: the menu's Mod Scripts notice and the
// new game's phone notice (the one new-game dialog with a button in old EA logs). Any other dialog with a button fails the job.
export const NEW_GAME_DIALOGS = ['Mod Scripts Found', 'Check Out Your Smart Phone!'];
// The one title check of a --new-game job, start to end. pending_dialogs reads without clicking; auto_dialog only for a listed title.
export async function answerListed(io: { ag: (c: string, a?: object) => Promise<any>; log: (m: string) => void }): Promise<{ bad: string; clicked?: string }> {
  const d = (await io.ag('pending_dialogs')).result;
  const title = String(d?.dialog?.text?.[0] ?? ''), buttons: string[] = d?.dialog?.buttons ?? [];
  if (!d?.open || !buttons.length && !d.dialog?.picker_rows) return { bad: '' }; // "Loading..." has nothing to click
  if (!NEW_GAME_DIALOGS.includes(title)) return { bad: `unknown dialog "${title}" (buttons ${buttons.join(', ')}), not answered` };
  // auto_dialog takes no title, and dialog_expect {title} leaves every other dialog to the autopilot, so: no accept, no rules.
  // shortcut: a dialog that replaces this one between the two calls still gets its only button or safe word (the job then
  // fails naming it); closing that needs a title argument in ts3agent auto_dialog.
  const c = (await io.ag('auto_dialog', { rules: false })).result;
  io.log(`new-game: dialog "${title}" -> ${c?.clicked}`);
  if (c?.title != null && c.title !== title) return { bad: `unknown dialog "${c.title}" replaced "${title}", got ${c.clicked}` };
  return { bad: '', clicked: title };
}
// queue.ts: the flag for both reload loads of a --new-game matrix job; [] for every other job, so its commands do not change
export const strictArgs = (matrix: string[] = []) => matrix.some(a => a.startsWith('--new-game')) ? ['--strict-dialogs'] : [];
