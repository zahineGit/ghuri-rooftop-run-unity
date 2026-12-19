// Builds the playable ad: one self-contained HTML file per ad network, with every model, texture and line
// of code inlined (no outside requests apart from the network's own required script).
// Usage: node build.mjs            -> dist/*.html, dist/google.zip
//        node build.mjs preview    -> dist/preview.html only (quick testing)
import * as esbuild from 'esbuild';
import { readFileSync, writeFileSync, mkdirSync, statSync, createWriteStream } from 'node:fs';
import { deflateRawSync, crc32 } from 'node:zlib';
import { runInNewContext } from 'node:vm';

const config = JSON.parse(readFileSync('ad.config.json', 'utf8'));
const template = readFileSync('src/index.html', 'utf8');
const logo = 'data:image/webp;base64,' + readFileSync('assets/tex/logo.webp').toString('base64');

// The bundle is DEFLATE-compressed and base64'd into the page, then unpacked by src/inflate.js on load.
// Most of it is three.js and the meshopt models, which compress well, so the file comes out about a third smaller.
const inflateSrc = (await esbuild.transform(readFileSync('src/inflate.js', 'utf8'), { minify: true, target: 'es2015' })).code;
const inflateFn = runInNewContext(inflateSrc + ';inflate');
function pack(js) {
  const raw = Buffer.from(js, 'utf8'), z = deflateRawSync(raw, { level: 9 });
  // check the decoder round-trips this exact bundle before shipping it
  if (!Buffer.from(inflateFn(new Uint8Array(z), raw.length)).equals(raw)) throw new Error('inflate self-check failed');
  return '<script id=\x22gz\x22 type=\x22text/plain\x22>' + z.toString('base64') + '</script>\n<script>(function(){' + inflateSrc
    + 'var s=atob(document.getElementById(\x22gz\x22).textContent),a=new Uint8Array(s.length);for(var i=0;i<s.length;i++)a[i]=s.charCodeAt(i);'
    + 'var e=document.createElement(\x22script\x22);e.textContent=new TextDecoder().decode(inflate(a,' + raw.length + '));document.body.appendChild(e)})()</script>';
}

// What each network needs in <head>. Size limits are the ones to check before uploading.
const NETWORKS = {
  preview: { head: '', limitMB: 5 },
  mraid: { head: '<script src="mraid.js"></script>', limitMB: 5 },   // AppLovin, Unity Ads, ironSource, Liftoff, Moloco...
  google: {
    head: '<meta name="ad.size" content="width=320,height=480">\n<meta name="ad.orientation" content="portrait,landscape">\n'
      + '<script type="text/javascript" src="https://tpc.googlesyndication.com/pagead/gadgets/html5/api/exitapi.js"></script>',
    limitMB: 5,
  },
  meta: { head: '', limitMB: 2 },
  mintegral: { head: '', limitMB: 5 },
  tiktok: { head: '', limitMB: 5 },
};

const only = process.argv[2];
mkdirSync('dist', { recursive: true });

for (const [net, info] of Object.entries(NETWORKS)) {
  if (only && net !== only) continue;
  const out = await esbuild.build({
    entryPoints: ['src/main.js'],
    bundle: true,
    minify: true,
    format: 'iife',
    target: ['es2020', 'safari15', 'chrome90'],
    write: false,
    legalComments: 'none',
    loader: { '.glb': 'binary', '.webp': 'dataurl' },
    define: { __NETWORK__: JSON.stringify(net), __STORE__: JSON.stringify(config.store) },
  });
  const js = out.outputFiles[0].text;
  const html = template
    .replace('<!--NETWORK_HEAD-->', () => info.head)
    .replaceAll('__LOGO__', () => logo)
;
  const page = html.replace('<script>/*BUNDLE*/</script>', () => pack(js));
  const file = `dist/ghuri-playable-${net}.html`;
  writeFileSync(file, page);
  const mb = statSync(file).size / (1024 * 1024);
  console.log(`${net.padEnd(10)} ${mb.toFixed(2)} MB ${mb > info.limitMB ? '  OVER the ' + info.limitMB + ' MB limit' : ''}`);
  if (net === 'google') writeZip('dist/ghuri-playable-google.zip', [['index.html', Buffer.from(page)]]);
}

// Minimal zip writer (Google Ads takes HTML5 ads as a zip with index.html at the top).
function writeZip(path, files) {
  const parts = [], central = [];
  let offset = 0;
  for (const [name, data] of files) {
    const comp = deflateRawSync(data, { level: 9 }), crc = crc32(data), nameB = Buffer.from(name);
    const local = Buffer.alloc(30);
    local.writeUInt32LE(0x04034b50, 0); local.writeUInt16LE(20, 4); local.writeUInt16LE(0, 6); local.writeUInt16LE(8, 8);
    local.writeUInt32LE(0, 10); local.writeUInt32LE(crc >>> 0, 14); local.writeUInt32LE(comp.length, 18); local.writeUInt32LE(data.length, 22);
    local.writeUInt16LE(nameB.length, 26); local.writeUInt16LE(0, 28);
    parts.push(local, nameB, comp);
    const c = Buffer.alloc(46);
    c.writeUInt32LE(0x02014b50, 0); c.writeUInt16LE(20, 4); c.writeUInt16LE(20, 6); c.writeUInt16LE(0, 8); c.writeUInt16LE(8, 10);
    c.writeUInt32LE(0, 12); c.writeUInt32LE(crc >>> 0, 16); c.writeUInt32LE(comp.length, 20); c.writeUInt32LE(data.length, 24);
    c.writeUInt16LE(nameB.length, 28); c.writeUInt32LE(offset, 42);
    central.push(c, nameB);
    offset += 30 + nameB.length + comp.length;
  }
  const cd = Buffer.concat(central), end = Buffer.alloc(22);
  end.writeUInt32LE(0x06054b50, 0); end.writeUInt16LE(files.length, 8); end.writeUInt16LE(files.length, 10);
  end.writeUInt32LE(cd.length, 12); end.writeUInt32LE(offset, 16);
  writeFileSync(path, Buffer.concat([...parts, cd, end]));
}
