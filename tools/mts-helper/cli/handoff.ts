// CLI side of the MTS helper hand-over. A 127.0.0.1-only server on a random port with a random one-time token path:
//   GET  /<token>  the extension's job gate: answers the job (JSON) = "yes, this CLI opened that tab"
//   POST /<token>  the job result (JSON text); the server closes after it, so the token is dead once the job is done
// Every other path or method gets 404. The server is unref'd: it never keeps the CLI alive.
//   const h = await handoff(job);   open `${url}?${h.cb}`;   const json = await h.result;
// Node >= 22.18, zero dependencies.
import { randomBytes } from 'node:crypto';
import { createServer } from 'node:http';
import type { AddressInfo } from 'node:net';
import { resolve } from 'node:path';

const MAX_BYTES = 8 * 1024 * 1024;

export type Handoff = { cb: string; gated: () => boolean; result: Promise<string>; close: () => void };

export async function handoff(job: unknown): Promise<Handoff> {
  const token = randomBytes(16).toString('hex'), body = JSON.stringify(job);
  let gated = false, done: (s: string) => void = () => {};
  const result = new Promise<string>((ok) => { done = ok; });
  const server = createServer((req, res) => {
    if (req.url !== `/${token}`) return void res.writeHead(404).end();
    if (req.method === 'GET') { gated = true; return void res.writeHead(200, { 'content-type': 'application/json' }).end(body); }
    if (req.method !== 'POST') return void res.writeHead(404).end();
    const chunks: Buffer[] = [];
    let size = 0;
    req.on('data', (c: Buffer) => { size += c.length; if (size > MAX_BYTES) { res.writeHead(413).end(); req.destroy(); } else chunks.push(c); });
    req.on('end', () => {
      const text = Buffer.concat(chunks).toString('utf8');
      try { JSON.parse(text); } catch { return void res.writeHead(400).end(); }
      res.writeHead(204).end();
      server.close();
      done(text);
    });
  });
  await new Promise<void>((ok) => server.listen(0, '127.0.0.1', ok));
  server.unref();
  return { cb: `mts-cb=${(server.address() as AddressInfo).port}.${token}`, gated: () => gated, result, close: () => server.close() };
}

if (resolve(process.argv[1] ?? '') === import.meta.filename && process.argv.includes('--self-check')) {
  const assert = (await import('node:assert')).strict;
  const h = await handoff({ cmd: 'whoami', args: {} });
  assert.match(h.cb, /^mts-cb=\d{2,5}\.[0-9a-f]{32}$/);
  const [port, tok] = h.cb.slice(7).split('.');
  const at = (p: string, init?: RequestInit) => fetch(`http://127.0.0.1:${port}/${p}`, init);
  assert.equal((await at('0'.repeat(32))).status, 404, 'wrong token');
  assert.equal(h.gated(), false);
  const g = await at(tok);
  assert.equal(g.status, 200);
  assert.deepEqual(await g.json(), { cmd: 'whoami', args: {} });
  assert.equal(h.gated(), true);
  assert.equal((await at(tok, { method: 'PUT' })).status, 404);
  assert.equal((await at(tok, { method: 'POST', body: 'not json' })).status, 400);
  assert.equal((await at(tok, { method: 'POST', body: '{"ok":true}' })).status, 204);
  assert.equal(await h.result, '{"ok":true}');
  await assert.rejects(at(tok), 'closed after the result');
  console.log('handoff ok');
}
