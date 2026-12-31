// For each file: report CRLF counts per stage; with --fix, redo the 3-way merge on LF text and write in ours' line ending.
const cp = require('child_process'); const fs = require('fs'); const os = require('os'); const path = require('path');
const fix = process.argv.includes('--fix');
for (const f of process.argv.slice(2).filter(a => a !== '--fix')) {
  const v = [1, 2, 3].map(s => cp.execFileSync('git', ['show', `:${s}:${f}`], { encoding: 'utf8', maxBuffer: 1 << 29 }));
  const cr = v.map(t => (t.match(/\r\n/g) || []).length + '/' + (t.split('\n').length - 1));
  console.log(f, 'base', cr[0], 'ours', cr[1], 'theirs', cr[2]);
  const mixed = new Set(v.map(t => t.includes('\r\n'))).size > 1;
  if (!fix || !mixed) continue;
  const d = fs.mkdtempSync(path.join(os.tmpdir(), 'm3-'));
  const p = v.map((t, i) => { const q = path.join(d, ['base', 'ours', 'theirs'][i]); fs.writeFileSync(q, t.replace(/\r\n/g, '\n')); return q; });
  const r = cp.spawnSync('git', ['merge-file', '-p', '--diff3', p[1], p[0], p[2]], { encoding: 'utf8', maxBuffer: 1 << 29 });
  if (r.status < 0 || r.status === null) throw new Error(r.stderr);
  fs.writeFileSync(f, v[1].includes('\r\n') ? r.stdout.replace(/\n/g, '\r\n') : r.stdout);
  console.log('  remerged, conflicts', r.status);
}
