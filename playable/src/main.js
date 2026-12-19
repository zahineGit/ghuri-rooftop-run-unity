// GHURI – Rooftop Run, playable ad. A scripted ~25 second run over the rooftops of Old Dhaka at sunset,
// built from the Unity game's own art (Tripo models, Mixamo animations, textures, skyline painting) and
// matching its look: same lighting, fog, curved road, camera and HUD. Four tutorial moments pause the run
// until the player swipes (side, up, down, up over a gap); after that it plays for real, and the end card
// sends the player to the store.
import * as THREE from 'three';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import { MeshoptDecoder } from 'three/addons/libs/meshopt_decoder.module.js';
import { G, litMaterial, decalMaterial, flatMaterial, skyMaterial, backdropMaterial, blobMaterial } from './shaders.js';
import * as Kit from './kit.js';
import { whenReady, onPause, cta, gameEnd, NETWORK } from './ad.js';
import { Sound } from './sound.js';

import kidGlb from '../assets/models/kid.glb';
import animRun from '../assets/models/anim-run.glb';
import animJump from '../assets/models/anim-jump.glb';
import animSlide from '../assets/models/anim-slide.glb';
import animVault from '../assets/models/anim-vault.glb';
import animIdle from '../assets/models/anim-idle.glb';
import animStumble from '../assets/models/anim-stumble.glb';
import propCrates from '../assets/models/prop-crates.glb';
import propDrums from '../assets/models/prop-drums.glb';
import propTank from '../assets/models/prop-tank.glb';
import propPlant from '../assets/models/prop-plant.glb';
import propDish from '../assets/models/prop-dish.glb';
import propBuckets from '../assets/models/prop-buckets.glb';
import propAntenna from '../assets/models/prop-antenna.glb';
import propBench from '../assets/models/prop-bench.glb';
import texRoof from '../assets/tex/roof.webp';
import texTerracotta from '../assets/tex/terracotta.webp';
import texPlaster from '../assets/tex/plaster.webp';
import texBrick from '../assets/tex/brick.webp';
import texFacade from '../assets/tex/facade.webp';
import texFabric from '../assets/tex/fabric.webp';
import texGraffiti from '../assets/tex/graffiti.webp';
import texGrime from '../assets/tex/grime.webp';
import texSkyline from '../assets/tex/skyline.webp';

// ------------------------------------------------------------------ tuning (from the game's RunnerConfig)
const LANE = 2.2, HW = 3.9, LANE_TIME = 0.18;
const JUMP_H = 1.4, JUMP_T = 0.6, GRAV = 8 * JUMP_H / (JUMP_T * JUMP_T), JUMP_V = 4 * JUMP_H / JUMP_T;
const SLIDE_T = 0.7, KID_H = 1.45;
const START_Z = 4, FINISH_Z = 262;
const speedAt = (z) => 9 + 3 * Math.min(1, Math.max(0, z) / 200);

// ------------------------------------------------------------------ the scripted track (game z = metres run)
const ROOFS = [
  { z0: -30, z1: 70, floor: 'roof', left: 'plaster', right: 'plaster', hue: 0, sat: 1 },
  { z0: 71.6, z1: 135, floor: 'terracotta', left: 'brick', right: 'brick', hue: 0.38, sat: 0.7 },
  { z0: 139, z1: 200, floor: 'roof', left: 'railing', right: 'plaster', hue: 0.55, sat: 0.55 },
  { z0: 203.5, z1: 290, floor: 'terracotta', left: 'plaster', right: 'brick', hue: 0.1, sat: 0.45 },
  { z0: 291.6, z1: 380, floor: 'roof', left: 'brick', right: 'railing', hue: 0, sat: 1 },
];
const PLANKS = [[70, 71.6], [290, 291.6]];

// type: block (step aside or jump high), low (jump or vault), cloth (slide under)
const OBSTACLES = [
  { type: 'block', prop: 'crates', z: 52, lanes: [0], tut: true },
  { type: 'low', z: 88, lanes: [-1, 0, 1], tut: true },
  { type: 'cloth', z: 118, lanes: [-1, 0, 1], tut: true },
  { type: 'block', prop: 'drums', z: 160, lanes: [-1] },
  { type: 'block', prop: 'crates', z: 172, lanes: [1] },
  { type: 'low', z: 184, lanes: [0] },
  { type: 'cloth', z: 222, lanes: [-1, 0, 1] },
  { type: 'block', prop: 'drums', z: 238, lanes: [0] },
  { type: 'block', prop: 'crates', z: 250, lanes: [-1] },
];

// Tutorial moments: the run slows almost to a stop at z until the player makes the move.
const TUTORIAL = [
  { z: 44, need: 'side', text: 'SWIPE LEFT OR RIGHT', key: 'A / D or ARROW KEYS' },
  { z: 85, need: 'up', text: 'SWIPE UP TO VAULT', key: 'W, SPACE or UP ARROW' },
  { z: 115, need: 'down', text: 'SWIPE DOWN TO SLIDE', key: 'S or DOWN ARROW' },
  { z: 133.2, need: 'up', text: 'SWIPE UP TO LEAP THE GAP', key: 'W, SPACE or UP ARROW', gap: true },
];
const CALLOUTS = [{ z: 141, text: 'NICE!' }, { z: 194, text: 'JUMP!' }, { z: 205, text: 'AWESOME!' }];

function kiteRows() {
  const k = [];
  const row = (lane, z0, z1, step, y = 1.0) => { for (let z = z0; z <= z1 + 0.01; z += step) k.push({ x: lane * LANE, y, z }); };
  const arc = (lane, z0, len, n) => { for (let i = 0; i <= n; i++) { const f = i / n; k.push({ x: lane * LANE, y: 0.9 + JUMP_H * 4 * f * (1 - f) * 0.95, z: z0 + f * len }); } };
  row(0, 12, 36, 3);
  row(-1, 49, 60, 2.75); row(1, 49, 60, 2.75);
  arc(0, 85.3, 6, 5);
  row(0, 96, 110, 3.5);
  row(0, 116, 121, 1.7, 0.45);
  arc(0, 133.5, 6.5, 6);
  row(0, 145, 156, 2.75); row(1, 159, 165, 2); row(0, 168, 176, 2.5);
  row(-1, 180, 190, 2.5); arc(-1, 196.5, 6.5, 5);
  row(0, 208, 218, 2.5); row(0, 220, 224, 1.6, 0.45);
  row(1, 232, 244, 3); row(0, 246, 256, 2.5);
  return k;
}

// ------------------------------------------------------------------ renderer, scene, camera
const canvas = document.getElementById('c');
const renderer = new THREE.WebGLRenderer({ canvas, antialias: true, powerPreference: 'high-performance' });
// Resolution starts at up to 1.75x and steps down if the device can't hold 60 fps (like the game's Auto quality).
const quality = { ratio: Math.min(window.devicePixelRatio || 1, 1.75), frames: 0, slow: 0 };
renderer.setPixelRatio(quality.ratio);
renderer.outputColorSpace = THREE.SRGBColorSpace;   // the shaders write already-graded sRGB
renderer.setClearColor(0xc98654);
const scene = new THREE.Scene();
const camera = new THREE.PerspectiveCamera(58, 1, 0.1, 700);
const gz = (z) => -z;   // game z to three.js z

const loader = new GLTFLoader();
loader.setMeshoptDecoder(MeshoptDecoder);
const parseGlb = (u8) => new Promise((res, rej) => loader.parse(u8.buffer.slice(u8.byteOffset, u8.byteOffset + u8.byteLength), '', res, rej));
const texLoader = new THREE.TextureLoader();
async function tex(url, repeat = true, srgb = true) {
  const t = await texLoader.loadAsync(url);
  if (srgb) t.colorSpace = THREE.SRGBColorSpace;
  if (repeat) t.wrapS = t.wrapT = THREE.RepeatWrapping;
  t.anisotropy = Math.min(4, renderer.capabilities.getMaxAnisotropy());
  return t;
}

// ------------------------------------------------------------------ DOM
const $ = (id) => document.getElementById(id);
const ui = {
  score: $('score'), kites: $('kites'), hint: $('hint'), hintText: $('hintText'), hintKey: $('hintKey'), hand: $('hand'),
  start: $('start'), end: $('end'), endTitle: $('endTitle'), endScore: $('endScore'), endKites: $('endKites'),
  call: $('callout'), hud: $('hud'), mute: $('mute'), playMini: $('playMini'),
};
$('endLogo').src = document.querySelector('.logo').src;   // the logo is inlined once and shared
const isTouch = matchMedia('(pointer: coarse)').matches || 'ontouchstart' in window;
const showHand = (dir) => { ui.hand.style.display = ''; ui.hand.setAttribute('class', 'hand ' + dir); };
const hideHand = () => { ui.hand.style.display = 'none'; };
$('goText').textContent = isTouch ? 'SWIPE TO RUN' : 'CLICK OR PRESS SPACE';

// ------------------------------------------------------------------ game state
const S = {
  mode: 'load',        // load, intro, run, crash, win, end
  z: START_Z, x: 0, y: 0, vy: 0, lane: 0, laneFrom: 0, laneT: 1,
  grounded: true, slideT: 0, time: 0, timeScale: 1, tut: null, tutDone: 0,
  kites: 0, endTimer: 0, titleBlend: 1, falling: false, anim: 'idle', shake: 0, bendRun: 40,
  camPos: new THREE.Vector3(), camY: 0, roll: 0, curveRoll: 0, lateral: 0,
};

let kid, mixer, actions = {}, kidBlob, obstacles = [], kites = [], runaway;
const sound = new Sound();

async function build() {
  const [roofT, terraT, plasterT, brickT, facadeT, fabricT, graffT, grimeT, skyT] = await Promise.all([
    tex(texRoof), tex(texTerracotta), tex(texPlaster), tex(texBrick), tex(texFacade), tex(texFabric),
    tex(texGraffiti, false), tex(texGrime, false), tex(texSkyline, false),
  ]);
  skyT.wrapS = THREE.RepeatWrapping;

  // materials, named after the kit's groups
  const mats = {
    floorRoof: litMaterial({ map: roofT, macro: 0.6, spec: 0.1 }),
    floorTerra: litMaterial({ map: terraT, macro: 0.4, spec: 0.18, gloss: 24 }),
    wall: litMaterial({ map: plasterT, tint: '#F2E6D6' }),
    cap: litMaterial({ map: roofT, tint: '#E6D9C8', spec: 0.08 }),
    metal: litMaterial({ tint: '#4A4A55', spec: 0.35, gloss: 30, rim: 0.5 }),
    brick: litMaterial({ map: brickT, spec: 0.08 }),
    plank: litMaterial({ map: plasterT, tint: '#9B6B43', spec: 0.05 }),
    cloth: litMaterial({ map: fabricT, side: THREE.DoubleSide, sway: 1, rim: 0.6, spec: 0.02 }),
    rope: litMaterial({ tint: '#C9A27A', spec: 0.02 }),
  };
  const facade = (hue, sat) => litMaterial({ map: facadeT, hue, sat, spec: 0.06 });

  // sky dome and the painted skyline
  const sky = new THREE.Mesh(new THREE.SphereGeometry(400, 24, 12), skyMaterial());
  sky.renderOrder = -2; sky.frustumCulled = false;
  scene.add(sky);
  const arc = new THREE.BufferGeometry();
  {
    const R = 230, span = 130 * Math.PI / 180, H = R * span / (1493 / 640), seg = 32, pos = [], uv = [], idx = [];
    for (let i = 0; i <= seg; i++) {
      const u = i / seg, a = (u - 0.5) * span;
      pos.push(Math.sin(a) * R, 0, -Math.cos(a) * R, Math.sin(a) * R, H, -Math.cos(a) * R);
      uv.push(u, 0, u, 1);
      if (i < seg) { const b = i * 2; idx.push(b, b + 2, b + 1, b + 1, b + 2, b + 3); }
    }
    arc.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3));
    arc.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2));
    arc.setIndex(idx);
    arc.userData.h = H;
  }
  const backdrop = new THREE.Mesh(arc, backdropMaterial(skyT));
  backdrop.material.side = THREE.DoubleSide;
  backdrop.renderOrder = -1; backdrop.frustumCulled = false;
  scene.add(backdrop);
  S.sky = sky; S.backdrop = backdrop;

  // runnable rooftops
  for (const r of ROOFS) {
    const len = r.z1 - r.z0;
    const g = Kit.building(HW, len, -34, { left: r.left, right: r.right, floorTile: r.floor === 'roof' ? 4 : 2.4 });
    const m = new THREE.Mesh(g, [r.floor === 'roof' ? mats.floorRoof : mats.floorTerra, facade(r.hue, r.sat), mats.wall, mats.cap, mats.metal, mats.brick]);
    m.position.z = gz(r.z0);
    scene.add(m);
  }
  const plankG = Kit.plank();
  for (const [a, b] of PLANKS) for (const x of [-LANE, 0, LANE]) {
    const p = new THREE.Mesh(plankG, mats.plank);
    p.scale.set(1.3, 1, b - a + 0.6); p.position.set(x, 0, gz(a - 0.3));
    scene.add(p);
  }

  // neighbour buildings either side, baked into one mesh per facade colour
  const rnd = Kit.rng(1971);
  const HUES = [[0, 1], [0.38, 0.7], [0.55, 0.55], [0.1, 0.45], [0.8, 0.6]];
  const nGeo = HUES.map(() => new Kit.Geo(3));
  const nSpots = [];
  for (const side of [-1, 1]) {
    for (const ring of [0, 1]) {
      let z = -20;
      while (z < 430) {
        const w = 3 + rnd() * 3.5, l = 5 + rnd() * 7;
        const gap = ring === 0 ? 1.4 + rnd() * 3 : 12 + rnd() * 10;
        const top = ring === 0 ? -7 + rnd() * 9 : -4 + rnd() * 14;
        const x = side * (HW + gap + w + ring * 6);
        const k = nGeo[Math.floor(rnd() * HUES.length)];
        k.o = [x, top, z + l];
        Kit.neighbour(k, w, l, -40, rnd() < 0.5);
        if (ring === 0 && rnd() < 0.7) nSpots.push({ x: x - side * (w - 1.6), y: top, z: z + l + (rnd() - 0.5) * l, side });
        z += l * 2 + 0.8 + rnd() * 2.5;
      }
    }
  }
  nGeo.forEach((k, i) => {
    if (!k.p.length) return;
    scene.add(new THREE.Mesh(k.build(), [mats.floorRoof, facade(HUES[i][0], HUES[i][1]), mats.wall]));
  });

  // grime: moss by the walls, dirt and old stains on the open floor
  const grime = decalMaterial(grimeT, 0.85), stainMat = decalMaterial(grimeT, 0.4);
  const Q = { dirt: [0, 0.5, 0.5, 1], moss: [0, 0, 0.5, 0.5], stain: [0.5, 0, 1, 0.5] };
  for (const r of ROOFS) {
    for (let z = r.z0 + 3; z < r.z1 - 3; z += 3 + rnd() * 4) {
      const kind = rnd() < 0.55 ? 'moss' : rnd() < 0.6 ? 'dirt' : 'stain';
      const s = kind === 'moss' ? 1.2 + rnd() * 1.6 : 1.6 + rnd() * 2.2;
      const x = kind === 'moss' ? (rnd() < 0.5 ? -1 : 1) * (HW - Kit.WallW - s * 0.35) : (rnd() - 0.5) * 5;
      const d = new THREE.Mesh(Kit.floorDecal(s, s * (0.8 + rnd() * 0.5), Q[kind], 0.01 + rnd() * 0.004), kind === 'stain' ? stainMat : grime);
      d.position.set(x, 0, gz(z)); d.rotation.y = rnd() * Math.PI * 2;
      scene.add(d);
    }
  }

  // ---------------------------------------------------------------- the kid
  const kidG = await parseGlb(kidGlb);
  kid = new THREE.Group();
  const body = kidG.scene;
  body.traverse((o) => {
    if (o.isMesh) {
      o.material = litMaterial({ map: o.material.map, rim: 0.55, spec: 0.1, gloss: 20 });
      o.frustumCulled = false;
    }
  });
  kid.add(body);
  scene.add(kid);
  mixer = new THREE.AnimationMixer(body);
  const clips = {};
  const animFiles = { run: animRun, jump: animJump, slide: animSlide, vault: animVault, idle: animIdle, stumble: animStumble };
  await Promise.all(Object.entries(animFiles).map(async ([name, u8]) => {
    const g = await parseGlb(u8);
    const clip = g.animations[0];
    // keep the clips in place: the game moves the kid, not the animation
    for (const t of clip.tracks) {
      if (/Hips\.position$/.test(t.name)) {
        const v = t.values;
        for (let i = 0; i < v.length; i += 3) { v[i] = v[0]; v[i + 2] = v[2]; }
      }
    }
    clips[name] = clip;
  }));
  for (const [name, clip] of Object.entries(clips)) {
    const a = mixer.clipAction(clip);
    if (['jump', 'vault', 'stumble', 'slide'].includes(name)) { a.setLoop(THREE.LoopOnce); a.clampWhenFinished = true; }
    actions[name] = a;
  }
  actions.jump.setDuration(JUMP_T + 0.12);
  actions.vault.setDuration(JUMP_T + 0.12);
  actions.slide.setDuration(SLIDE_T + 0.1);
  actions.idle.play();
  mixer.update(0);
  body.updateMatrixWorld(true);
  const box = new THREE.Box3().setFromObject(body, true);
  const s = KID_H / Math.max(0.01, box.max.y - box.min.y);
  body.scale.setScalar(s);
  body.position.y = -box.min.y * s;
  body.rotation.y = Math.PI;   // face down the road (-z)

  const blobG = new THREE.PlaneGeometry(1, 1).rotateX(-Math.PI / 2);
  kidBlob = new THREE.Mesh(blobG, blobMaterial());
  kidBlob.scale.set(0.9, 1, 1.1);
  scene.add(kidBlob);

  // ---------------------------------------------------------------- props
  const props = {};
  const propFiles = { crates: [propCrates, 1.1], drums: [propDrums, 1.05], tank: [propTank, 1.7], plant: [propPlant, 0.75], dish: [propDish, 1.1], buckets: [propBuckets, 0.5], antenna: [propAntenna, 2.6], bench: [propBench, 0.8] };
  await Promise.all(Object.entries(propFiles).map(async ([name, [u8, h]]) => {
    const g = await parseGlb(u8);
    const root = g.scene;
    root.traverse((o) => { if (o.isMesh) o.material = litMaterial({ map: o.material.map, spec: 0.15, gloss: 22, rim: 0.4 }); });
    root.updateMatrixWorld(true);
    const b = new THREE.Box3().setFromObject(root);
    const size = b.getSize(new THREE.Vector3()), c = b.getCenter(new THREE.Vector3());
    const sc = h / Math.max(0.001, size.y);
    const wrap = new THREE.Group();
    root.position.set(-c.x * sc, -b.min.y * sc, -c.z * sc);
    root.scale.multiplyScalar(sc);
    wrap.add(root);
    wrap.userData.w = Math.max(size.x, size.z) * sc;
    props[name] = wrap;
  }));
  const blobMat = blobMaterial(); blobMat.uniforms.uOpacity.value = 0.45;
  const place = (name, x, y, z, yaw = 0, scale = 1, blob = true) => {
    const p = props[name].clone();
    p.position.set(x, y, gz(z)); p.rotation.y = yaw; p.scale.setScalar(scale);
    scene.add(p);
    if (blob) {
      const bl = new THREE.Mesh(blobG, blobMat);
      const w = props[name].userData.w * scale * 1.25;
      bl.scale.set(w, 1, w); bl.position.set(x, y + 0.015, gz(z));
      scene.add(bl);
    }
    return p;
  };

  // decor along the walls, never in the lanes
  const decor = ['plant', 'buckets', 'plant', 'drums', 'plant', 'buckets'];
  let di = 0;
  for (const r of ROOFS) {
    for (let z = r.z0 + 5; z < r.z1 - 4; z += 6 + rnd() * 6) {
      const side = rnd() < 0.5 ? -1 : 1, name = decor[di++ % decor.length];
      const sc = name === 'drums' ? 0.75 : 1;
      place(name, side * (HW - Kit.WallW - 0.45), 0, z, rnd() * 6.28, sc);
      if (rnd() < 0.35) place('plant', side * (HW - 0.13), Kit.CapTop, z + 2.5, rnd() * 6.28, 0.7, false);
    }
  }
  // tanks, dishes and antennas up on the neighbours' roofs
  const big = ['tank', 'dish', 'antenna', 'tank', 'bench'];
  nSpots.forEach((sp, i) => place(big[i % big.length], sp.x, sp.y, sp.z, sp.side > 0 ? Math.PI * 0.5 : -Math.PI * 0.5, 1));

  // ---------------------------------------------------------------- obstacles
  const parapetG = Kit.parapet();
  const graffiti = decalMaterial(graffT, 0.95);
  const laundryR = Kit.rng(5);
  for (const o of OBSTACLES) {
    const ob = { ...o, hit: false };
    if (o.type === 'block') {
      for (const lane of o.lanes) place(o.prop, lane * LANE, 0, o.z, (lane + 1) * 0.7, 1);
    } else if (o.type === 'low') {
      for (const lane of o.lanes) {
        const p = new THREE.Mesh(parapetG, [mats.cap, mats.wall]);
        p.position.set(lane * LANE, 0, gz(o.z));
        scene.add(p);
        const g = new THREE.Mesh(Kit.wallDecal(1.7, 0.6), graffiti);
        g.position.set(lane * LANE, 0.03, gz(o.z - 0.21));
        scene.add(g);
      }
    } else if (o.type === 'cloth') {
      const m = new THREE.Mesh(Kit.laundry(laundryR), [mats.cloth, mats.rope]);
      m.position.z = gz(o.z);
      scene.add(m);
    }
    obstacles.push(ob);
  }

  // ---------------------------------------------------------------- kites
  const KC = ['#FF4D6D', '#FFD23F', '#3BCEAC', '#4D96FF', '#FF8C42'];
  const kiteMat = flatMaterial({ glow: 1.35 });
  const kiteG = KC.map((c, i) => Kit.kiteGeometry(0.55, 0.7, c, KC[(i + 2) % KC.length]));
  kiteRows().forEach((p, i) => {
    const m = new THREE.Mesh(kiteG[i % kiteG.length], kiteMat);
    m.position.set(p.x, p.y, gz(p.z));
    m.userData = { base: p.y, phase: i * 0.7, got: false, t: 0 };
    scene.add(m);
    kites.push(m);
  });
  runaway = new THREE.Mesh(Kit.kiteGeometry(1.8, 2.3, '#FF3B5C', '#FFD23F'), flatMaterial({ glow: 1.2 }));
  scene.add(runaway);
}

// ------------------------------------------------------------------ input
const input = { sx: 0, sy: 0, down: false, used: false };
function onAction(dir) {
  if (S.mode === 'intro') { startRun(); if (dir === 'tap') return; }
  if (S.mode === 'end') { if (dir === 'tap') cta(); return; }
  if (S.mode !== 'run') return;
  if (S.tut) {
    const need = S.tut.need;
    const ok = need === dir || (need === 'side' && (dir === 'left' || dir === 'right'));
    if (!ok) return;
    S.tut.done = true; S.tut = null; S.tutDone++;
    ui.hint.classList.remove('show'); hideHand();
  }
  if (dir === 'left') changeLane(-1);
  else if (dir === 'right') changeLane(1);
  else if (dir === 'up') jump();
  else if (dir === 'down') slide();
}
window.addEventListener('pointerdown', (e) => {
  sound.unlock();
  if (e.target.closest && e.target.closest('button')) return;
  input.sx = e.clientX; input.sy = e.clientY; input.down = true; input.used = false;
});
window.addEventListener('pointermove', (e) => {
  if (!input.down || input.used) return;
  const dx = e.clientX - input.sx, dy = e.clientY - input.sy;
  const min = Math.max(24, Math.min(innerWidth, innerHeight) * 0.05);
  if (Math.hypot(dx, dy) < min) return;
  input.used = true;
  onAction(Math.abs(dx) > Math.abs(dy) ? (dx > 0 ? 'right' : 'left') : (dy > 0 ? 'down' : 'up'));
});
window.addEventListener('pointerup', () => { if (input.down && !input.used) onAction('tap'); input.down = false; });
window.addEventListener('keydown', (e) => {
  sound.unlock();
  const k = e.key.toLowerCase();
  const map = { arrowleft: 'left', a: 'left', arrowright: 'right', d: 'right', arrowup: 'up', w: 'up', ' ': 'up', arrowdown: 'down', s: 'down', enter: 'tap' };
  if (map[k]) { e.preventDefault(); onAction(map[k]); }
});
ui.mute.addEventListener('click', () => { sound.toggle(); ui.mute.classList.toggle('off', sound.muted); });
ui.playMini.addEventListener('click', () => cta());
$('cta').addEventListener('click', (e) => { e.stopPropagation(); cta(); });
$('replay').addEventListener('click', (e) => { e.stopPropagation(); location.reload(); });

// ------------------------------------------------------------------ moves
function changeLane(d) {
  const to = Math.max(-1, Math.min(1, S.lane + d));
  if (to === S.lane) return;
  S.laneFrom = S.x / LANE; S.lane = to; S.laneT = 0;
  sound.swish();
}
function jump() {
  // a jump pressed just before landing is kept and fires on touchdown (the game's input buffer)
  if (!S.grounded) { S.jumpBuffer = 0.18; return; }
  S.jumpBuffer = 0;
  S.grounded = false; S.vy = JUMP_V; S.slideT = 0;
  const low = obstacles.find((o) => o.type === 'low' && o.z > S.z && o.z - S.z < 5);
  play(low ? 'vault' : 'jump');
  sound.jump();
}
function slide() {
  if (!S.grounded) { S.vy = Math.min(S.vy, -20); return; }   // fast-fall into a slide
  S.slideT = SLIDE_T;
  play('slide');
  sound.swish();
}
function play(name, fade = 0.12) {
  const a = actions[name];
  if (!a) return;
  if (S.anim === name && name !== 'jump' && name !== 'vault' && name !== 'slide') return;
  const prev = actions[S.anim];
  a.reset(); a.setEffectiveWeight(1); a.play();
  if (prev && prev !== a) prev.crossFadeTo(a, fade, false);
  S.anim = name;
}

function startRun() {
  if (S.mode !== 'intro') return;
  S.mode = 'run';
  ui.start.classList.remove('show'); hideHand();
  ui.hud.classList.add('show');
  play('run', 0.25);
}

function crash(why) {
  if (S.mode !== 'run') return;
  S.mode = 'crash'; S.endTimer = 1.5; S.shake = 0.5;
  if (why !== 'fall') play('stumble', 0.08);
  sound.crash();
  ui.hint.classList.remove('show'); hideHand();
}

function showEnd(won) {
  S.mode = 'end';
  ui.hud.classList.remove('show');
  ui.hint.classList.remove('show');
  ui.endTitle.textContent = won ? 'YOU\u2019RE A NATURAL!' : 'SO CLOSE!';
  ui.endScore.textContent = String(score());
  ui.endKites.textContent = String(S.kites);
  ui.end.classList.add('show');
  gameEnd();
}

function score() { return Math.floor(Math.max(0, S.z - START_Z)) + S.kites * 10; }

let calloutTimer = 0;
function callout(text) {
  ui.call.textContent = text;
  ui.call.classList.remove('pop'); void ui.call.offsetWidth; ui.call.classList.add('pop');
  calloutTimer = 1.1;
}

// ------------------------------------------------------------------ frame
const tmp = new THREE.Vector3(), look = new THREE.Vector3();
let last = performance.now();

function update(realDt) {
  S.time += realDt;
  G.uTime.value = S.time;

  // tutorial pause: ease time almost to a stop while waiting for the swipe
  const want = S.tut ? 0.04 : 1;
  S.timeScale += (want - S.timeScale) * (1 - Math.exp(-(S.tut ? 10 : 6) * realDt));
  const dt = realDt * S.timeScale;

  if (S.mode === 'run' || S.mode === 'crash') {
    const run = S.mode === 'run';
    if (run) {
      const speed = speedAt(S.z);
      S.z += speed * dt;
      S.bendRun += speed * dt;
      actions.run.timeScale = speed / 9;

      // lane change, eased like the game
      S.laneT = Math.min(1, S.laneT + dt / LANE_TIME);
      const e = S.laneT * S.laneT * (3 - 2 * S.laneT);
      const nx = (S.laneFrom + (S.lane - S.laneFrom) * e) * LANE;
      S.lateral = (nx - S.x) / Math.max(dt, 1e-4);
      S.x = nx;

      // vertical: gravity, ground and the gaps between buildings
      const onRoof = ROOFS.some((r) => S.z > r.z0 - 0.1 && S.z < r.z1 + 0.25) || PLANKS.some(([a, b]) => S.z > a - 0.3 && S.z < b + 0.3);
      if (S.grounded && !onRoof) { S.grounded = false; S.vy = 0; S.falling = true; }
      if (!S.grounded) {
        S.vy -= GRAV * dt;
        S.y += S.vy * dt;
        if (S.y <= 0 && onRoof && S.y > -0.6) {
          S.y = 0; S.vy = 0; S.grounded = true; S.falling = false;
          if (S.slideT <= 0) play('run', 0.15);
          sound.land();
          if (S.jumpBuffer > 0) jump();
        }
        if (S.y < -1.2) crash('fall');
      }
      if (S.slideT > 0) { S.slideT -= dt; if (S.slideT <= 0 && S.grounded) play('run', 0.15); }
      if (S.jumpBuffer > 0) S.jumpBuffer -= dt;

      // obstacles (the three taught during the tutorial can't end the run)
      for (const o of obstacles) {
        if (o.hit || o.tut || Math.abs(o.z - S.z) > 0.35) continue;
        const inLane = o.lanes.some((l) => Math.abs(l * LANE - S.x) < 1.0 + 0.32 - 0.15);
        if (!inLane) continue;
        let hit = false;
        if (o.type === 'block') hit = S.y < 1.05;
        else if (o.type === 'low') hit = S.y < 0.62;
        else if (o.type === 'cloth') hit = S.slideT <= 0 || !S.grounded;
        if (hit) { o.hit = true; crash('hit'); break; }
      }

      // tutorial triggers and callouts
      // A pause only starts with the kid on the ground; if the player is already mid-jump at the gap,
      // they are doing the move themselves, so that one is skipped.
      for (const t of TUTORIAL) {
        if (!t.done && !t.shown && S.z >= t.z) {
          if (!S.grounded) { if (t.need === 'up' && t.gap) { t.shown = t.done = true; S.tutDone++; } continue; }
          t.shown = true; S.tut = t;
          ui.hintText.textContent = t.text;
          ui.hintKey.textContent = isTouch ? '' : t.key;
          showHand(t.need);
          ui.hint.classList.add('show');
        }
      }
      for (const c of CALLOUTS) if (!c.shown && S.z >= c.z) { c.shown = true; callout(c.text); }

      if (S.z >= FINISH_Z) { S.mode = 'win'; S.endTimer = 1.2; callout('AMAZING!'); sound.win(); }
    } else {
      // crash: stop dead, fall if over a gap
      if (!S.grounded || S.falling) { S.vy -= GRAV * dt; S.y = Math.max(-8, S.y + S.vy * dt); }
    }
  } else if (S.mode === 'win') {
    const speed = speedAt(S.z);
    S.z += speed * dt; S.bendRun += speed * dt;
  }
  if (S.mode === 'crash' || S.mode === 'win') {
    S.endTimer -= realDt;
    if (S.endTimer <= 0) showEnd(S.mode === 'win');
  }

  // kites
  for (const k of kites) {
    const d = k.userData;
    if (d.got) {
      // collected: a quick spin up and away, shrinking out
      d.t += realDt;
      const f = Math.min(1, d.t / 0.3);
      k.scale.setScalar(1 - f * f);
      k.position.y = d.gotY + f * 1.4;
      k.rotation.y += realDt * 18;
      k.visible = f < 1;
      continue;
    }
    k.rotation.y = S.time * 2.4 + d.phase;
    k.position.y = d.base + Math.sin(S.time * 3 + d.phase) * 0.08;
    if (S.mode === 'run' && Math.abs(-k.position.z - S.z) < 0.9 && Math.abs(k.position.x - S.x) < 0.95 && Math.abs(k.position.y - (S.y + (S.slideT > 0 ? 0.4 : 0.9))) < 1.0) {
      d.got = true; d.gotY = k.position.y; S.kites++;
      sound.kite(S.kites);
      ui.kites.textContent = String(S.kites);
      ui.kites.parentElement.classList.remove('bump'); void ui.kites.offsetWidth; ui.kites.parentElement.classList.add('bump');
    }
  }

  ui.score.textContent = String(score());
  if (calloutTimer > 0) { calloutTimer -= realDt; if (calloutTimer <= 0) ui.call.classList.remove('pop'); }

  // the kid
  if (kid) {
    kid.position.set(S.x, S.y, gz(S.z));
    kid.rotation.z = -(S.lateral || 0) * 0.012;
    mixer.update(dt);
    kidBlob.position.set(S.x, (S.y < -0.5 ? -40 : 0.02), gz(S.z));
    kidBlob.material.uniforms.uOpacity.value = 0.55 * Math.max(0, 1 - S.y / 3);
  }

  updateCamera(realDt, dt);
  updateWorld();
}

function updateCamera(realDt, dt) {
  const aspect = innerWidth / innerHeight;
  const pb = Math.min(1, Math.max(0, (1.25 - aspect) / 0.75));
  const tb = S.titleBlend += ((S.mode === 'intro' || S.mode === 'load') ? 1 - S.titleBlend : -S.titleBlend) * (1 - Math.exp(-3 * realDt));

  const yRate = S.grounded ? 14 : (S.y < S.camY - 0.3 ? 4.5 : 1.6);
  S.camY += (S.y - S.camY) * (1 - Math.exp(-yRate * Math.max(dt, realDt * 0.2)));
  if (S.y < S.camY - 0.6 && S.y > -2) S.camY = S.y + 0.6;

  const offRun = new THREE.Vector3(0, 2.05 + 0.55 * pb, -3.5 - 1.1 * pb);
  const offTitle = new THREE.Vector3(2.4 - 0.2 * pb, 1.3 + 0.1 * pb, -5.2 - 1.0 * pb);
  const off = offRun.lerp(offTitle, tb);
  const tx = S.x * (0.85 - 0.15 * pb) + off.x, ty = S.camY + off.y, tz = S.z + off.z;
  const k = 1 - Math.exp(-8 * realDt);
  S.camPos.x += (tx - S.camPos.x) * k;
  S.camPos.y += (ty - S.camPos.y) * (1 - Math.exp(-10 * realDt));
  S.camPos.z = tz;

  S.shake = Math.max(0, S.shake - realDt * 1.8);
  const sh = S.shake * 0.35;
  camera.position.set(S.camPos.x + (Math.random() - 0.5) * sh, S.camPos.y + (Math.random() - 0.5) * sh, gz(S.camPos.z));

  const lookY = Math.min(S.camY, S.y + 0.35) + 1.55;
  look.set(S.x * 0.9, lookY, S.z + 9).lerp(tmp.set(S.x - 0.4, S.y + 2.3, S.z + 6), tb);
  camera.lookAt(look.x, look.y, gz(look.z));
  S.roll += (-(S.lateral || 0) * 0.55 * Math.PI / 180 - S.roll) * (1 - Math.exp(-10 * realDt));
  camera.rotateZ(S.roll + S.curveRoll);
  camera.fov = (58 + 12 * pb) * (1 - tb) + (52 + 16 * pb) * tb + Math.min(1, (speedAt(S.z) - 9) / 13) * 8 * (1 - tb);
  camera.aspect = aspect;
  camera.updateProjectionMatrix();
}

function updateWorld() {
  // curved world, swinging slowly left and right with distance (Environment.cs)
  const r = S.bendRun;
  const s = 0.85 * Math.sin(r * 0.018) + 0.15 * Math.sin(r * 0.047 + 1.7);
  const swing = Math.sign(s) * Math.pow(Math.abs(s), 0.75);
  const side = 0.0021 * swing;
  G.uBend.value.set(side, -0.0004, 4);
  G.uBendOrigin.value.copy(camera.position);
  S.curveRoll = (S.curveRoll || 0) + (-swing * 2.2 * Math.PI / 180 - (S.curveRoll || 0)) * 0.03;

  // skyline: slides as the road turns and sits where the road is heading; the sun hangs over the road's end
  const roadDeg = Math.atan(side * 120) * 180 / Math.PI;
  S.heading = (S.heading || 0) + 2 * side * (S.z - (S.lastZ ?? S.z)) * (180 / Math.PI) / 130 * 0.55;
  S.lastZ = S.z;
  G.uPan.value = S.heading - 0.5 * roadDeg / 130;
  S.sky.position.copy(camera.position);
  const H = S.backdrop.geometry.userData.h;
  S.backdrop.position.set(camera.position.x * 0.97, camera.position.y - S.y * 0.35 - 0.5 * H, camera.position.z);
  S.backdrop.rotation.y = -roadDeg * Math.PI / 180 * 0.5;

  // the runaway kite, always ahead
  if (runaway) {
    runaway.position.set(3 + Math.sin(S.time * 0.7) * 1.5, S.y + 8.5 + Math.sin(S.time * 1.3) * 0.6, gz(S.z + 30));
    runaway.rotation.set(0.2, Math.PI + Math.sin(S.time * 0.9) * 0.3, Math.sin(S.time * 1.1) * 0.25);
  }
}

function resize() {
  const w = innerWidth, h = innerHeight;
  renderer.setSize(w, h, false);
  canvas.style.width = w + 'px'; canvas.style.height = h + 'px';
  document.body.classList.toggle('portrait', h > w);
}
window.addEventListener('resize', resize);

let paused = false;
onPause((p) => { paused = p; sound.setPaused(p); });

function frame(now) {
  if (paused) { last = now; requestAnimationFrame(frame); return; }   // off screen: hold the game still
  const raw = (now - last) / 1000;
  const dt = Math.min(1 / 20, Math.max(0, raw));
  last = now;
  // every 60 frames: if more than a third took longer than 20 ms, render at a lower resolution (not below 1x)
  if (document.visibilityState === 'visible' && quality.ratio > 1) {
    quality.frames++; if (raw > 0.02 && raw < 0.25) quality.slow++;
    if (quality.frames >= 60) {
      if (quality.slow > 20) { quality.ratio = Math.max(1, quality.ratio - 0.25); renderer.setPixelRatio(quality.ratio); resize(); }
      quality.frames = quality.slow = 0;
    }
  }
  update(dt);
  renderer.render(scene, camera);
  requestAnimationFrame(frame);
}

// ------------------------------------------------------------------ boot
resize();
build().then(() => {
  hideHand();
  S.camY = 0;
  update(0);
  renderer.compile(scene, camera);
  document.body.classList.add('ready');
  whenReady(() => {
    S.mode = 'intro';
    ui.start.classList.add('show'); showHand('up');
    ui.playMini.classList.toggle('show', true);
    last = performance.now();
    requestAnimationFrame(frame);
  });
}).catch((e) => {
  console.error(e);
  document.body.classList.add('ready');
  ui.end.classList.add('show');
});
window.__ghuri = { S, NETWORK, camera, act: (d) => onAction(d) };   // for automated testing
