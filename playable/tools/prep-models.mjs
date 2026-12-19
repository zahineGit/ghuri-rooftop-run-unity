// Converts the Unity project's FBX models to small glTF files for the playable ad.
// Usage: node tools/prep-models.mjs
// The kid and its animations come from Mixamo and are not in the repository (see ../docs/MIXAMO_SETUP.md);
// without them only the props are rebuilt.
import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, rmSync, statSync } from 'node:fs';

const ART = '../GHURI-Rooftop-Run/Assets/_Project/Art';
const FBX2GLTF = 'node_modules/fbx2gltf/bin/Windows_NT/FBX2glTF.exe';
mkdirSync('build/raw', { recursive: true });
mkdirSync('assets/models', { recursive: true });

// [source fbx, output name, gltf-transform options]
const jobs = [
  ['Kid/ghuri-kid.fbx', 'kid', ['--texture-size', '1024', '--simplify', 'false']],
  ...['run', 'jump', 'slide', 'vault', 'idle', 'stumble'].map((a) => [`Kid/kid@${a}.fbx`, `anim-${a}`, ['--simplify', 'false']]),
  // obstacles the camera gets close to keep more detail; background props go down to 256 px textures
  ['Props/prop-crates.fbx', 'prop-crates', ['--texture-size', '384', '--simplify-ratio', '0.4']],
  ['Props/prop-drums.fbx', 'prop-drums', ['--texture-size', '512', '--simplify-ratio', '0.5']],
  ...['antenna', 'bench', 'buckets', 'dish', 'plant', 'tank'].map((p) => [`Props/prop-${p}.fbx`, `prop-${p}`, ['--texture-size', '256', '--simplify-ratio', '0.35']]),
];

for (const [src, name, opts] of jobs) {
  const fbx = `${ART}/${src}`;
  if (!existsSync(fbx)) { console.log(name.padEnd(14), 'skipped (no', src + ')'); continue; }
  execFileSync(FBX2GLTF, ['-b', '-i', fbx, '-o', `build/raw/${name}`], { stdio: 'ignore' });
  // FBX2glTF unpacks embedded textures into a .fbm folder next to the source; don't leave it in the Unity project
  rmSync(fbx.replace(/\.fbx$/, '.fbm'), { recursive: true, force: true });
  const out = `assets/models/${name}.glb`;
  execFileSync(process.execPath, ['node_modules/@gltf-transform/cli/bin/cli.js', 'optimize', `build/raw/${name}.glb`, out, '--compress', 'meshopt', '--texture-compress', 'webp', ...opts],
    { stdio: 'ignore' });
  console.log(name.padEnd(14), (statSync(out).size / 1024).toFixed(0), 'KB');
}
