// Serves dist/ on http://127.0.0.1:8090 for testing the ad in a browser.
import { createServer } from 'node:http';
import { readFile } from 'node:fs/promises';
import { join, normalize } from 'node:path';

const root = new URL('../dist/', import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1');
createServer(async (req, res) => {
  const path = normalize(decodeURIComponent(new URL(req.url, 'http://x').pathname)).replace(/^([\\/])+/, '');
  if (path.includes('..')) { res.writeHead(403).end(); return; }
  try {
    const body = await readFile(join(root, path || 'ghuri-playable-preview.html'));
    res.writeHead(200, { 'content-type': path.endsWith('.html') || !path ? 'text/html; charset=utf-8' : 'application/octet-stream', 'cache-control': 'no-store' });
    res.end(body);
  } catch { res.writeHead(404).end('not found'); }
}).listen(8090, '127.0.0.1', () => console.log('serving dist on http://127.0.0.1:8090'));
