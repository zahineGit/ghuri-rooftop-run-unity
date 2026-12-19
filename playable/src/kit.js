// The modular rooftop kit, ported from the Unity game's Kit.cs. Geometry is written in the game's
// coordinates (x right, y up, z forward) and flipped to three.js (z towards the camera) in build():
// the triangle order is reversed there too, since three.js wants counter-clockwise front faces.
// UVs are in metres over tile size; the "ao" attribute is the baked corner darkness and "sway"
// weights the laundry cloth movement, as uv2 does in the game.
import * as THREE from 'three';

export const SubFloor = 0, SubFacade = 1, SubWall = 2, SubCap = 3, SubMetal = 4, SubBrick = 5;
export const WallW = 0.26, WallH = 0.92, CapTop = 0.99;
const FacadeW = 4.4, FacadeH = 3.6, TrimTile = 2.4, BrickTile = 1.6;

export const F = { Top: 1, Bottom: 2, Left: 4, Right: 8, Front: 16, Back: 32, All: 63, Sides: 60 };

export class Geo {
  constructor(groups) {
    this.p = []; this.n = []; this.uv = []; this.ao = []; this.sway = [];
    this.idx = Array.from({ length: groups }, () => []);
    this.o = [0, 0, 0];   // offset added to every point, for baking many pieces into one mesh
  }

  // The curved-world bend moves vertices, not pixels, so a long face must have vertices along its length:
  // a 100 m wall with corners only at its ends would slide sideways as one straight piece and drift off its
  // lanes near the camera. Faces longer than MaxSeg along z are cut into strips across their long edges.
  quad(g, p0, p1, p2, p3, t0, t1, t2, t3, sw0 = 0, sw1 = 0, d = null) {
    const MaxSeg = 3;
    const span01 = Math.abs(p1[2] - p0[2]), span12 = Math.abs(p2[2] - p1[2]);
    const span = Math.max(span01, span12);
    if (span <= MaxSeg) { this.emit(g, p0, p1, p2, p3, t0, t1, t2, t3, sw0, sw1, d); return; }
    const n = Math.ceil(span / MaxSeg);
    const L = (a, b, f) => a.map((v, i) => v + (b[i] - v) * f);
    const dk = d || [0, 0, 0, 0];
    const lf = (a, b, f) => a + (b - a) * f;
    if (span01 >= span12) {
      // long edges p0->p1 and p3->p2
      for (let s = 0; s < n; s++) {
        const f0 = s / n, f1 = (s + 1) / n;
        this.emit(g, L(p0, p1, f0), L(p0, p1, f1), L(p3, p2, f1), L(p3, p2, f0), L(t0, t1, f0), L(t0, t1, f1), L(t3, t2, f1), L(t3, t2, f0),
          sw0, sw1, [lf(dk[0], dk[1], f0), lf(dk[0], dk[1], f1), lf(dk[3], dk[2], f1), lf(dk[3], dk[2], f0)]);
      }
    } else {
      // long edges p1->p2 and p0->p3
      for (let s = 0; s < n; s++) {
        const f0 = s / n, f1 = (s + 1) / n;
        this.emit(g, L(p0, p3, f0), L(p1, p2, f0), L(p1, p2, f1), L(p0, p3, f1), L(t0, t3, f0), L(t1, t2, f0), L(t1, t2, f1), L(t0, t3, f1),
          sw0, sw1, [lf(dk[0], dk[3], f0), lf(dk[1], dk[2], f0), lf(dk[1], dk[2], f1), lf(dk[0], dk[3], f1)]);
      }
    }
  }

  emit(g, p0, p1, p2, p3, t0, t1, t2, t3, sw0 = 0, sw1 = 0, d = null) {
    const ax = p1[0] - p0[0], ay = p1[1] - p0[1], az = p1[2] - p0[2];
    const bx = p2[0] - p0[0], by = p2[1] - p0[1], bz = p2[2] - p0[2];
    let nx = ay * bz - az * by, ny = az * bx - ax * bz, nz = ax * by - ay * bx;
    const l = Math.hypot(nx, ny, nz) || 1; nx /= l; ny /= l; nz /= l;
    const i = this.p.length / 3;
    const o = this.o;
    for (const p of [p0, p1, p2, p3]) { this.p.push(p[0] + o[0], p[1] + o[1], -(p[2] + o[2])); this.n.push(nx, ny, -nz); }
    for (const t of [t0, t1, t2, t3]) this.uv.push(t[0], t[1]);
    const dk = d || [0, 0, 0, 0];
    this.ao.push(dk[0], dk[1], dk[2], dk[3]);
    this.sway.push(sw0, sw1, sw1, sw0);
    // Unity's clockwise front faces stay clockwise on screen after the z flip, so reverse them for three.js
    this.idx[g].push(i, i + 2, i + 1, i, i + 3, i + 2);
  }

  box(g, mn, mx, tile, faces = F.All, vOff = 0, darkBottom = 0) {
    const [x0, y0, z0] = mn, [x1, y1, z1] = mx;
    const tx = Array.isArray(tile) ? tile[0] : tile, ty = Array.isArray(tile) ? tile[1] : tile;
    const uvT = (a, b) => [a / tx, b / tx], uvS = (a, b) => [a / tx, b / ty];
    const sd = [darkBottom, 0, 0, darkBottom];
    if (faces & F.Top) this.quad(g, [x0, y1, z0], [x0, y1, z1], [x1, y1, z1], [x1, y1, z0], uvT(x0, z0), uvT(x0, z1), uvT(x1, z1), uvT(x1, z0));
    if (faces & F.Bottom) this.quad(g, [x0, y0, z0], [x1, y0, z0], [x1, y0, z1], [x0, y0, z1], uvT(x0, z0), uvT(x1, z0), uvT(x1, z1), uvT(x0, z1));
    if (faces & F.Left) this.quad(g, [x0, y0, z1], [x0, y1, z1], [x0, y1, z0], [x0, y0, z0], uvS(-z1, y0 + vOff), uvS(-z1, y1 + vOff), uvS(-z0, y1 + vOff), uvS(-z0, y0 + vOff), 0, 0, sd);
    if (faces & F.Right) this.quad(g, [x1, y0, z0], [x1, y1, z0], [x1, y1, z1], [x1, y0, z1], uvS(z0, y0 + vOff), uvS(z0, y1 + vOff), uvS(z1, y1 + vOff), uvS(z1, y0 + vOff), 0, 0, sd);
    if (faces & F.Front) this.quad(g, [x0, y0, z0], [x0, y1, z0], [x1, y1, z0], [x1, y0, z0], uvS(x0, y0 + vOff), uvS(x0, y1 + vOff), uvS(x1, y1 + vOff), uvS(x1, y0 + vOff), 0, 0, sd);
    if (faces & F.Back) this.quad(g, [x1, y0, z1], [x1, y1, z1], [x0, y1, z1], [x0, y0, z1], uvS(-x1, y0 + vOff), uvS(-x1, y1 + vOff), uvS(-x0, y1 + vOff), uvS(-x0, y0 + vOff), 0, 0, sd);
  }

  floorStrip(g, x0, x1, y, z0, z1, tile, d0, d1) {
    const uv = (a, b) => [a / tile, b / tile];
    this.quad(g, [x0, y, z0], [x0, y, z1], [x1, y, z1], [x1, y, z0], uv(x0, z0), uv(x0, z1), uv(x1, z1), uv(x1, z0), 0, 0, [d0, d0, d1, d1]);
  }

  build() {
    const geo = new THREE.BufferGeometry();
    geo.setAttribute('position', new THREE.Float32BufferAttribute(this.p, 3));
    geo.setAttribute('normal', new THREE.Float32BufferAttribute(this.n, 3));
    geo.setAttribute('uv', new THREE.Float32BufferAttribute(this.uv, 2));
    geo.setAttribute('ao', new THREE.Float32BufferAttribute(this.ao, 1));
    geo.setAttribute('sway', new THREE.Float32BufferAttribute(this.sway, 1));
    const all = [];
    this.idx.forEach((list, g) => { geo.addGroup(all.length, list.length, g); for (const i of list) all.push(i); });
    geo.setIndex(all);
    geo.computeBoundingSphere();
    return geo;
  }
}

/**
 * A runnable rooftop from z = 0 to length, floor at y = 0, facade down to depth, a wall or railing on each
 * edge and a cornice band. Groups: floor, facade, wall, cap, metal, brick.
 */
export function building(hw, length, depth, s) {
  const k = new Geo(6);
  const xl = -hw, xr = hw, tile = s.floorTile || 4;
  const fade = 0.85, dark = 0.75, il = xl + WallW, ir = xr - WallW;
  k.floorStrip(SubFloor, xl, il, 0, 0, length, tile, dark, dark);
  k.floorStrip(SubFloor, il, il + fade, 0, 0, length, tile, dark, 0);
  k.floorStrip(SubFloor, il + fade, ir - fade, 0, 0, length, tile, 0, 0);
  k.floorStrip(SubFloor, ir - fade, ir, 0, 0, length, tile, 0, dark);
  k.floorStrip(SubFloor, ir, xr, 0, 0, length, tile, dark, dark);
  k.box(SubCap, [xl, -0.3, 0], [xr, 0, length], TrimTile, F.Front | F.Back);
  // facade, v = 1 at the roof line so the top row of windows sits under the cornice
  k.box(SubFacade, [xl, depth, 0], [xr, -0.3, length], [FacadeW, FacadeH], F.Left | F.Right | F.Front, FacadeH);
  edgeWall(k, s.left, xl, xl + WallW, length);
  edgeWall(k, s.right, xr - WallW, xr, length);
  const co = 0.14;
  k.box(SubCap, [xl - co, -0.62, -co], [xl, -0.3, length], TrimTile, F.Top | F.Bottom | F.Left | F.Front);
  k.box(SubCap, [xr, -0.62, -co], [xr + co, -0.3, length], TrimTile, F.Top | F.Bottom | F.Right | F.Front);
  k.box(SubCap, [xl, -0.62, -co], [xr, -0.3, 0], TrimTile, F.Top | F.Bottom | F.Front);
  return k.build();
}

function cap(k, x0, x1, length) {
  k.box(SubCap, [x0 - 0.04, WallH, -0.02], [x1 + 0.04, CapTop, length + 0.02], 1.2, F.All);
}

function edgeWall(k, style, x0, x1, length) {
  const dk = 0.8;
  if (style === 'plaster') {
    k.box(SubWall, [x0, 0, 0], [x1, WallH, length], [3.2, WallH], F.Sides, 0, dk);
    cap(k, x0, x1, length);
  } else if (style === 'brick') {
    k.box(SubBrick, [x0, 0, 0], [x1, WallH, length], BrickTile, F.Sides, 0, dk);
    cap(k, x0, x1, length);
  } else {
    // railing: low curb, a post every 2 m and a grille of thin iron bars
    const curb = 0.32, top = 1.0, cx = (x0 + x1) * 0.5;
    k.box(SubWall, [x0, 0, 0], [x1, curb, length], [3.2, WallH], F.Sides, 0, dk);
    k.box(SubCap, [x0 - 0.03, curb, -0.01], [x1 + 0.03, curb + 0.05, length + 0.01], 1.2, F.All);
    for (let z = 0.06; z < length; z += 2) k.box(SubMetal, [cx - 0.04, curb, z - 0.04], [cx + 0.04, top + 0.04, z + 0.04], 0.5, F.Sides | F.Top);
    k.box(SubMetal, [cx - 0.035, top - 0.03, 0], [cx + 0.035, top + 0.02, length], 0.5, F.All);
    k.box(SubMetal, [cx - 0.02, curb + 0.14, 0], [cx + 0.02, curb + 0.17, length], 0.5, F.All);
    for (let z = 0.2; z < length; z += 0.16) k.box(SubMetal, [cx - 0.011, curb + 0.05, z - 0.011], [cx + 0.011, top - 0.03, z + 0.011], 0.5, F.Left | F.Right | F.Front | F.Back);
  }
}

/** Adds a neighbour building to k (at k.o): facade on every side, a low wall all round. Groups: roof, facade, trim. */
export function neighbour(k, w, l, depth, hut) {
  k.floorStrip(0, -w, w, 0, -l, l, 4, 0, 0);
  k.box(1, [-w, depth, -l], [w, -0.05, l], [FacadeW, FacadeH], F.Sides, FacadeH);
  const c = 0.25, h = 0.6, t = [3.2, WallH];
  k.box(2, [-w, 0, -l], [w, h, -l + c], t, F.Top | F.Front | F.Back | F.Left | F.Right, 0, 0.7);
  k.box(2, [-w, 0, l - c], [w, h, l], t, F.Top | F.Front | F.Back | F.Left | F.Right, 0, 0.7);
  k.box(2, [-w, 0, -l + c], [-w + c, h, l - c], t, F.Top | F.Left | F.Right, 0, 0.7);
  k.box(2, [w - c, 0, -l + c], [w, h, l - c], t, F.Top | F.Left | F.Right, 0, 0.7);
  if (hut && w > 3.2) k.box(2, [-w + 0.6, 0, -l + 0.6], [-w + 2.8, 2.4, -l + 3], [3.2, 2.4], F.Top | F.Sides, 0, 0.7);
}

/** Low wall across one lane (vault over it). Centred on x and z, base at y = 0. Groups: cap top, plaster. */
export function parapet() {
  const k = new Geo(2);
  k.box(1, [-1.0, 0, -0.2], [1.0, 0.64, 0.2], [3.2, 0.64], F.Sides, 0, 0.75);
  k.box(0, [-1.06, 0.64, -0.25], [1.06, 0.72, 0.25], 1.2, F.All);
  return k.build();
}

/** A wooden plank 1 m long (scaled in z to the gap) and 1 m wide. */
export function plank() {
  const k = new Geo(1);
  k.box(0, [-0.5, -0.14, 0], [0.5, 0, 1], 1.2, F.All);
  return k.build();
}

/**
 * A laundry line across the whole roof: two bamboo poles, a rope at 2.05 m and a row of colourful cloths
 * hanging to about 1.1 m. Groups: cloth (double-sided, swaying), poles and rope.
 */
export function laundry(rng) {
  const k = new Geo(2);
  const rope = 2.05, half = 3.5;
  for (const s of [-1, 1]) k.box(1, [s * half - 0.05, 0, -0.05], [s * half + 0.05, rope + 0.25, 0.05], 0.5, F.Sides | F.Top);
  k.box(1, [-half, rope - 0.015, -0.015], [half, rope + 0.015, 0.015], 0.5, F.Sides | F.Top | F.Bottom);
  let x = -half + 0.2;
  while (x < half - 0.5) {
    let w = 0.55 + rng() * 0.5;
    if (x + w > half - 0.15) w = half - 0.15 - x;
    if (w < 0.35) break;
    const hang = 0.78 + rng() * 0.14, strip = Math.floor(rng() * 4);
    const u0 = strip * 0.25 + 0.02, u1 = u0 + 0.2;
    const vTop = rng() * 0.4 + 0.55, vBot = vTop - 0.4, vMid = (vTop + vBot) * 0.5;
    const mid = rope - hang * 0.5, bot = rope - hang, sag = rng() * 0.04;
    k.quad(0, [x, mid, 0], [x, rope - sag, 0], [x + w, rope - sag, 0], [x + w, mid, 0], [u0, vMid], [u0, vTop], [u1, vTop], [u1, vMid], 0.5, 0);
    k.quad(0, [x, bot, 0], [x, mid, 0], [x + w, mid, 0], [x + w, bot, 0], [u0, vBot], [u0, vMid], [u1, vMid], [u1, vBot], 1, 0.5);
    x += w + 0.06 + rng() * 0.12;
  }
  return k.build();
}

/** A flat quad lying on the floor (decal), centred, using one quarter of an atlas. q = [u0, v0, u1, v1]. */
export function floorDecal(w, l, q, y = 0.012) {
  const k = new Geo(1);
  k.quad(0, [-w / 2, y, -l / 2], [-w / 2, y, l / 2], [w / 2, y, l / 2], [w / 2, y, -l / 2], [q[0], q[1]], [q[0], q[3]], [q[2], q[3]], [q[2], q[1]]);
  return k.build();
}

/** An upright quad facing -z (towards the runner), base at y = 0. */
export function wallDecal(w, h) {
  const k = new Geo(1);
  k.quad(0, [-w / 2, 0, 0], [-w / 2, h, 0], [w / 2, h, 0], [w / 2, 0, 0], [0, 0], [0, 1], [1, 1], [1, 0]);
  return k.build();
}

/** A kite token: a diamond split down its spine into two colours, plus a little tail. Vertex coloured. */
export function kiteGeometry(w, h, ca, cb) {
  const a = new THREE.Color(ca), b = new THREE.Color(cb);
  const top = [0, h * 0.5, 0], bot = [0, -h * 0.5, 0], l = [-w * 0.5, h * 0.12, 0], r = [w * 0.5, h * 0.12, 0];
  const pos = [], col = [];
  const tri = (p, q, s, c) => { pos.push(...p, ...q, ...s); for (let i = 0; i < 3; i++) col.push(c.r, c.g, c.b); };
  tri(top, l, [0, h * 0.12, 0.02], a); tri([0, h * 0.12, 0.02], l, bot, a.clone().multiplyScalar(0.8));
  tri(top, [0, h * 0.12, 0.02], r, b); tri([0, h * 0.12, 0.02], bot, r, b.clone().multiplyScalar(0.8));
  const t = new THREE.Color('#ffffff');
  tri([-0.03, -h * 0.5, 0], [0.03, -h * 0.5, 0], [0, -h * 0.85, 0], t);
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3));
  g.setAttribute('color', new THREE.Float32BufferAttribute(col, 3));
  return g;
}

/** Small seeded random number generator, so every play of the ad looks the same. */
export function rng(seed) {
  let s = seed >>> 0;
  return () => { s = (s + 0x6D2B79F5) >>> 0; let t = s; t = Math.imul(t ^ (t >>> 15), t | 1); t ^= t + Math.imul(t ^ (t >>> 7), t | 61); return ((t ^ (t >>> 14)) >>> 0) / 4294967296; };
}
