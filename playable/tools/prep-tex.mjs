// Shrinks the Unity game's textures into small WebP files for the playable ad.
// Usage: node tools/prep-tex.mjs
import sharp from 'sharp';
import { mkdirSync, statSync } from 'node:fs';

const SRC = '../GHURI-Rooftop-Run/Assets/_Project/Art';
const OUT = 'assets/tex';
mkdirSync(OUT, { recursive: true });

// [source, output name, size, quality]
const jobs = [
  ['Textures/roof_concrete_tile.png', 'roof', 512, 72],
  ['Textures/floor_terracotta_tile.png', 'terracotta', 512, 72],
  ['Textures/plaster_tile.png', 'plaster', 512, 72],
  ['Textures/wall_brick_tile.png', 'brick', 512, 60],
  ['Textures/facade.png', 'facade', 512, 75],
  ['Textures/fabric.png', 'fabric', 256, 72],
  ['Textures/graffiti_ghuri.png', 'graffiti', 256, 80],
  ['Textures/grime_atlas.png', 'grime', 512, 72],
  ['Textures/skyline_backdrop.jpg', 'skyline', 1493, 80],
  ['logo.png', 'logo', 512, 85],
];

for (const [src, name, size, q] of jobs) {
  const out = `${OUT}/${name}.webp`;
  const img = sharp(`${SRC}/${src}`);
  const meta = await img.metadata();
  // the skyline is wide: limit its width, keep its aspect
  const resize = meta.width > meta.height ? { width: size } : { width: size, height: size, fit: 'inside' };
  await img.resize(resize).webp({ quality: q, alphaQuality: 80, effort: 6 }).toFile(out);
  console.log(name.padEnd(12), `${meta.width}x${meta.height}`.padEnd(10), '->', (statSync(out).size / 1024).toFixed(1), 'KB');
}
