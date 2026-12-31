const fs = require('fs');
const d = 'mods/ts3fixes/src/';
// each resolver gets (ours, base, theirs) line arrays for hunk i and returns the resolved lines
function res(f, fns) {
  const L = fs.readFileSync(f, 'utf8').split('\n');
  const out = []; let s = null, cur, i = 0;
  for (const l of L) {
    if (l.startsWith('<<<<<<< ')) { cur = { o: [], b: [], t: [] }; s = 'o'; continue; }
    if (s && l.startsWith('||||||| ')) { s = 'b'; continue; }
    if (s && l === '=======') { s = 't'; continue; }
    if (s && l.startsWith('>>>>>>> ')) { out.push(...fns[i++](cur.o, cur.b, cur.t)); s = null; continue; }
    if (s) cur[s].push(l); else out.push(l);
  }
  if (i !== fns.length) throw new Error(f + ' hunks ' + i);
  fs.writeFileSync(f, out.join('\n'));
  console.log('ok', f);
}
const sub = (lines, from, to) => {
  let n = 0;
  const r = lines.map(l => (l.includes(from) ? (n++, l.split(from).join(to)) : l));
  if (!n) throw new Error('missing ' + from);
  return r;
};
const after = (lines, mark, add) => {
  const i = lines.findIndex(l => l.includes(mark));
  if (i < 0) throw new Error('missing ' + mark);
  return [...lines.slice(0, i + 1), add, ...lines.slice(i + 1)];
};
res(d + 'CloudedRecloud.cs', [
  o => sub(o, 'public List<ulong> Dropped;', 'public List<ulong> Dropped; public int SeasonOut = -1;'),
  (o, b, t) => after(o, '!RtCrosses(x.S, lot)) continue;', t.find(l => l.includes('if (EtSimGone(x.S)) continue;'))),
]);
res(d + 'DesimSave.cs', [
  o => {
    const i = o.findIndex(l => l.includes('HeldSaveEnd();'));
    return [...o.slice(0, i), '            if (names.Length == 0 || travel || sCnGo) RiStateSettle();   // desimstatecarry (ReinstState.cs): the bodies just made carry their state into the file', ...o.slice(i)];
  },
]);
res(d + 'DirectSave.cs', [o => sub(o, 'sHeldNeeded.ContainsKey(id) ||', 'sHeldNeeded.ContainsKey(id) || RiHolds(id) ||')]);
res(d + 'FarSimRebuild.cs', [o => sub(o, 's = d.Instantiate(at);', 's = RiMake(d, at);')]);
res(d + 'FarTake.cs', [o => sub(o, 'Sim s = d.Instantiate(lot.EntryPoint());', 'Sim s = RiMake(d, lot.EntryPoint());')]);
res(d + 'UnloadDesim.cs', [
  o => sub(o, 'd.Instantiate(', 'RiMake(d, '),
  (o, b, t) => [...o, ...t],
  o => sub(o, 'FrbReset(); FcReset();', 'FrbReset(); FcReset(); RiReset();'),
]);
res(d + 'RecloudCore.cs', [(o, b, t) => [...o, ...t]]);
res(d + 'FarBuff.cs', [
  () => [
    '            return FbTake(s, -1);',
    '        }',
    '',
    '        // held >= 0: only the state buffs desimbuffcarry keeps (ReinstStateCore.Carry, docs/1042); held = records kept now',
    '        static List<FbRec> FbTake(Sim s, int held) { return FbRead(s, false, held); }',
    '',
    '        // plainOnly: only what FarBuffCore.One lets be put back',
    '        static List<FbRec> FbRead(Sim s, bool plainOnly) { return FbRead(s, plainOnly, -1); }',
    '',
    '        static List<FbRec> FbRead(Sim s, bool plainOnly, int held)',
    '        {',
  ],
  (o, b, t) => [...o, t.find(l => l.includes('if (held >= 0'))],
  () => [
    "                    bool endless = r.Endless || r.B.mTimeoutCount == -1f;   // no minutes to take off; r.Endless: ReinstState.cs's Singed record",
    '                    float left = r.Endless ? r.Left : endless ? -1f : FB.LeftAtBack(r.Left, now - r.At);',
    '                    if (!endless && left <= 0f) { k[kFb + 4]++; continue; }',
  ],
]);
// an endless state record is still written (timeout kept, pause cleared), as the fix did
let f = fs.readFileSync(d + 'FarBuff.cs', 'utf8');
const w = 'if (!endless) { r.B.mTimeoutCount = left;';
if (!f.includes(w)) throw new Error('write line');
fs.writeFileSync(d + 'FarBuff.cs', f.replace(w, 'if (!endless || r.Endless) { r.B.mTimeoutCount = left;'));
