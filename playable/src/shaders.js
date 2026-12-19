// Shaders for the playable ad. They follow the Unity game's GHURI/Lit, Sky and Backdrop shaders: wrap
// lighting from a low sunset sun, a purple sky fill, a warm rim, baked corner darkness, amber distance fog
// and the same curved world (the road bends sideways and dips by the square of the distance ahead).
// Colour grading (neutral tonemap, +contrast, +saturation) is done at the end of every shader so no
// post-processing pass is needed, which keeps phones at 60 FPS.
import * as THREE from 'three';

// shared uniforms, updated once a frame by main.js
export const G = {
  uBend: { value: new THREE.Vector3(0, -0.0004, 4) },   // x sideways, y down (per metre squared), z straight run
  uBendOrigin: { value: new THREE.Vector3() },
  uFog: { value: new THREE.Vector2(52, 165) },
  uFogColor: { value: new THREE.Color('#C98654') },
  uLightDir: { value: new THREE.Vector3(-0.62, 0.5, -0.6).normalize() },
  uLightColor: { value: new THREE.Color('#FFE2B8') },
  uAmbSky: { value: new THREE.Color('#C7B3CC').multiplyScalar(0.75) },
  uAmbGround: { value: new THREE.Color('#8A6A5E').multiplyScalar(0.7) },
  uSunColor: { value: new THREE.Color('#FFC98A') },
  uSunDir: { value: new THREE.Vector3(-0.25, 0.12, -1).normalize() },
  uSkyTop: { value: new THREE.Color('#C9A2B2') },
  uSkyHorizon: { value: new THREE.Color('#F3C59B') },
  uTime: { value: 0 },
  uPan: { value: 0 },
};

const BEND = /* glsl */`
uniform vec3 uBend;
uniform vec3 uBendOrigin;
vec3 ghuriBend(vec3 w) {
  float d = max(0.0, (uBendOrigin.z - w.z) - uBend.z);   // the run goes towards -z
  w.x += uBend.x * d * d;
  w.y += uBend.y * d * d;
  return w;
}`;

const GRADE = /* glsl */`
// Khronos PBR neutral tonemap, then the game's colour adjustments (+0.12 exposure, contrast 28, saturation 24)
vec3 neutral(vec3 c) {
  const float start = 0.8 - 0.04, desat = 0.15;
  float x = min(c.r, min(c.g, c.b));
  float off = x < 0.08 ? x - 6.25 * x * x : 0.04;
  c -= off;
  float peak = max(c.r, max(c.g, c.b));
  if (peak < start) return c;
  float d = 1.0 - start;
  float np = 1.0 - d * d / (peak + d - start);
  c *= np / peak;
  float g = 1.0 - 1.0 / (desat * (peak - np) + 1.0);
  return mix(c, vec3(np), g);
}
vec3 toSRGB(vec3 c) { return mix(c * 12.92, 1.055 * pow(c, vec3(1.0 / 2.4)) - 0.055, step(0.0031308, c)); }
vec4 grade(vec3 c) {
  c = neutral(c * 1.087);
  vec3 s = toSRGB(clamp(c, 0.0, 1.0));
  s = (s - 0.5) * 1.18 + 0.5;
  float l = dot(s, vec3(0.299, 0.587, 0.114));
  s = mix(vec3(l), s, 1.24);
  return vec4(clamp(s, 0.0, 1.0) * vec3(1.0, 0.975, 0.965), 1.0);
}`;

const LIT_VERT = /* glsl */`
#include <common>
#include <skinning_pars_vertex>
${BEND}
uniform vec2 uFog;
uniform float uSway;
uniform float uTime;
attribute float ao;
attribute float sway;
varying vec2 vUv;
varying vec3 vN;
varying vec3 vView;
varying float vFog;
varying float vAO;
void main() {
  vec3 objectNormal = vec3(normal);
  #include <skinbase_vertex>
  #include <skinnormal_vertex>
  vec3 transformed = vec3(position);
  #include <skinning_vertex>
  vec4 w = modelMatrix * vec4(transformed, 1.0);
  if (uSway > 0.0) {
    float k = sway * uSway;
    w.z += sin(uTime * 3.1 + w.x * 1.7 - w.z * 0.6) * 0.12 * k;
    w.x += sin(uTime * 2.3 - w.z * 1.3 + w.x) * 0.05 * k;
  }
  w.xyz = ghuriBend(w.xyz);
  gl_Position = projectionMatrix * viewMatrix * w;
  vUv = uv;
  vN = normalize(mat3(modelMatrix) * objectNormal);
  vView = cameraPosition - w.xyz;
  float d = length(vView);
  vFog = clamp((d - uFog.x) / max(uFog.y - uFog.x, 1.0), 0.0, 1.0);
  vAO = 1.0 - ao * 0.55;
}`;

const LIT_FRAG = /* glsl */`
uniform sampler2D map;
uniform vec3 uTint;
uniform float uHue, uSat, uRim, uSpec, uGloss, uEmissive, uMacro, uAlphaTest;
uniform vec3 uLightDir, uLightColor, uAmbSky, uAmbGround, uFogColor, uSunColor, uSunDir;
varying vec2 vUv;
varying vec3 vN;
varying vec3 vView;
varying float vFog;
varying float vAO;
${GRADE}
vec3 hueSat(vec3 c, float turns, float sat) {
  float y = dot(c, vec3(0.299, 0.587, 0.114));
  float i = dot(c, vec3(0.596, -0.274, -0.322));
  float q = dot(c, vec3(0.211, -0.523, 0.312));
  float a = turns * 6.2831853, s = sin(a), k = cos(a);
  float i2 = (i * k - q * s) * sat, q2 = (i * s + q * k) * sat;
  return clamp(vec3(y + 0.956 * i2 + 0.621 * q2, y - 0.272 * i2 - 0.647 * q2, y - 1.106 * i2 + 1.703 * q2), 0.0, 1.0);
}
void main() {
  vec4 tex = texture2D(map, vUv);
  if (uAlphaTest > 0.5 && tex.a < 0.5) discard;
  vec3 albedo = tex.rgb * uTint;
  if (uMacro > 0.0) {
    vec3 big = texture2D(map, vec2(vUv.y, -vUv.x) * 0.127 + 0.31).rgb;
    float lum = dot(big, vec3(0.33, 0.34, 0.33));
    albedo *= mix(vec3(1.0), (lum * 0.9 + 0.6) * vec3(1.04, 1.0, 0.95), uMacro);
  }
  if (uHue != 0.0 || uSat != 1.0) albedo = hueSat(albedo, uHue, uSat);
  vec3 n = normalize(vN) * (gl_FrontFacing ? 1.0 : -1.0);
  vec3 v = normalize(vView);
  vec3 l = uLightDir;
  float wrap = clamp(dot(n, l) * 0.6 + 0.4, 0.0, 1.0);
  vec3 amb = mix(uAmbGround, uAmbSky, n.y * 0.5 + 0.5);
  vec3 lit = albedo * (amb * 0.8 * vAO + uLightColor * (wrap * wrap * 1.55) * (0.55 + 0.45 * vAO));
  vec3 h = normalize(l + v);
  lit += uLightColor * pow(clamp(dot(n, h), 0.0, 1.0), uGloss) * uSpec * vAO;
  float fres = 1.0 - clamp(dot(n, v), 0.0, 1.0);
  float facing = clamp(dot(-v, uSunDir) * 0.5 + 0.5, 0.0, 1.0);
  lit += uSunColor * fres * fres * fres * facing * uRim;
  lit = mix(lit, albedo, uEmissive);
  lit = mix(lit, uFogColor, vFog * (2.0 - vFog));
  gl_FragColor = grade(lit);
}`;

const white = new THREE.DataTexture(new Uint8Array([255, 255, 255, 255]), 1, 1);
white.needsUpdate = true;

/** The game's lit material. opts: map, tint, hue, sat, rim, spec, gloss, emissive, macro, sway, side, alphaTest */
export function litMaterial(o = {}) {
  const m = new THREE.ShaderMaterial({
    vertexShader: LIT_VERT,
    fragmentShader: LIT_FRAG,
    side: o.side ?? THREE.FrontSide,
    uniforms: {
      ...G,
      map: { value: o.map ?? white },
      uTint: { value: new THREE.Color(o.tint ?? '#ffffff') },
      uHue: { value: o.hue ?? 0 },
      uSat: { value: o.sat ?? 1 },
      uRim: { value: o.rim ?? 0.35 },
      uSpec: { value: o.spec ?? 0.12 },
      uGloss: { value: o.gloss ?? 18 },
      uEmissive: { value: o.emissive ?? 0 },
      uMacro: { value: o.macro ?? 0 },
      uSway: { value: o.sway ?? 0 },
      uAlphaTest: { value: o.alphaTest ? 1 : 0 },
    },
  });
  return m;
}

// Decals (moss, dirt, stains, graffiti): alpha blended over the floor or wall, lit by the same light.
const DECAL_FRAG = /* glsl */`
uniform sampler2D map;
uniform float uOpacity;
uniform vec3 uLightColor, uAmbSky, uFogColor;
varying vec2 vUv;
varying vec3 vN;
varying vec3 vView;
varying float vFog;
varying float vAO;
${GRADE}
void main() {
  vec4 t = texture2D(map, vUv);
  vec3 lit = t.rgb * (uAmbSky * 0.8 + uLightColor * 1.0);
  lit = mix(lit, uFogColor, vFog * (2.0 - vFog));
  gl_FragColor = vec4(grade(lit).rgb, t.a * uOpacity);
}`;

export function decalMaterial(map, opacity = 0.9) {
  return new THREE.ShaderMaterial({
    vertexShader: LIT_VERT,
    fragmentShader: DECAL_FRAG,
    transparent: true,
    depthWrite: false,
    polygonOffset: true,
    polygonOffsetFactor: -2,
    polygonOffsetUnits: -2,
    uniforms: { ...G, map: { value: map }, uOpacity: { value: opacity }, uSway: { value: 0 } },
  });
}

// Kite tokens and other bright things: flat colour, a little shading, fogged.
const FLAT_VERT = /* glsl */`
${BEND}
uniform vec2 uFog;
attribute vec3 color;
varying vec3 vColor;
varying float vFog;
void main() {
  vec4 w = modelMatrix * vec4(position, 1.0);
  w.xyz = ghuriBend(w.xyz);
  gl_Position = projectionMatrix * viewMatrix * w;
  vColor = color;
  float d = length(cameraPosition - w.xyz);
  vFog = clamp((d - uFog.x) / max(uFog.y - uFog.x, 1.0), 0.0, 1.0);
}`;
const FLAT_FRAG = /* glsl */`
uniform vec3 uFogColor;
uniform float uOpacity, uGlow;
varying vec3 vColor;
varying float vFog;
${GRADE}
void main() {
  vec3 c = vColor * uGlow;
  c = mix(c, uFogColor, vFog * vFog);
  gl_FragColor = vec4(grade(c).rgb, uOpacity);
}`;

export function flatMaterial(o = {}) {
  return new THREE.ShaderMaterial({
    vertexShader: FLAT_VERT,
    fragmentShader: FLAT_FRAG,
    side: THREE.DoubleSide,
    transparent: !!o.transparent,
    depthWrite: !o.transparent,
    blending: o.additive ? THREE.AdditiveBlending : THREE.NormalBlending,
    uniforms: { ...G, uOpacity: { value: o.opacity ?? 1 }, uGlow: { value: o.glow ?? 1.25 } },
  });
}

// Sky dome: horizon-to-zenith gradient that melts into the fog colour, plus the sun glow.
export function skyMaterial() {
  return new THREE.ShaderMaterial({
    vertexShader: /* glsl */`
      varying vec3 vDir;
      void main() {
        vDir = position;
        vec4 p = projectionMatrix * modelViewMatrix * vec4(position, 1.0);
        gl_Position = p.xyww;   // on the far plane
      }`,
    fragmentShader: /* glsl */`
      uniform vec3 uSkyTop, uSkyHorizon, uFogColor, uSunDir, uSunColor;
      varying vec3 vDir;
      ${GRADE}
      void main() {
        vec3 d = normalize(vDir);
        float t = clamp(d.y, 0.0, 1.0);
        vec3 c = mix(uSkyHorizon, uSkyTop, pow(t, 0.55));
        c = mix(uFogColor, c, clamp(d.y * 6.0 + 0.6, 0.0, 1.0));
        float s = clamp(dot(d, uSunDir), 0.0, 1.0);
        c += uSunColor * (pow(s, 12.0) * 0.35);
        gl_FragColor = grade(c);
      }`,
    side: THREE.BackSide,
    depthWrite: false,
    uniforms: G,
  });
}

// The painted Old Dhaka skyline on a distant arc, with the low sun drawn over the far end of the road,
// a haze at its foot and a soft top edge into the sky.
export function backdropMaterial(map) {
  return new THREE.ShaderMaterial({
    vertexShader: /* glsl */`
      varying vec2 vUv;
      void main() {
        vUv = uv;
        vec4 p = projectionMatrix * modelViewMatrix * vec4(position, 1.0);
        p.z = p.w * 0.99999;
        gl_Position = p;
      }`,
    fragmentShader: /* glsl */`
      uniform sampler2D map;
      uniform vec3 uFogColor;
      uniform float uPan;
      varying vec2 vUv;
      ${GRADE}
      vec3 toLinear(vec3 c) { return pow(c, vec3(2.2)); }
      void main() {
        float LOOP = 0.0643;
        float c = vUv.x + uPan;
        float x = LOOP + fract((c - LOOP) / (1.0 - LOOP)) * (1.0 - LOOP);
        vec3 col = texture2D(map, vec2(x, vUv.y)).rgb;
        // sun just above the tallest landmark, over the road ahead
        float du = (vUv.x - 0.5) * 130.0, dv = (vUv.y - 0.865) * 55.7;
        float r2 = du * du + dv * dv;
        float disc = 1.0 - smoothstep(1.5, 1.9, sqrt(r2));
        float glare = exp(-r2 / 18.0);
        float glow = exp(-(du * du / 200.0 + dv * dv / 60.0));
        vec3 sun = toLinear(vec3(1.0, 0.93, 0.78));
        col = mix(col, sun, clamp(disc + glare * 0.7, 0.0, 1.0));
        col += sun * glow * 0.16;
        float haze = clamp(1.0 - vUv.y / 0.3, 0.0, 1.0);
        col = mix(col, uFogColor, haze * haze * 0.85);
        float a = clamp((1.0 - vUv.y) / 0.2, 0.0, 1.0);
        gl_FragColor = vec4(grade(col).rgb, a * a * (3.0 - 2.0 * a));
      }`,
    transparent: true,
    depthWrite: false,
    uniforms: { ...G, map: { value: map } },
  });
}

// soft dark blob under the kid and props (cheaper than real-time shadows on phones)
export function blobMaterial() {
  return new THREE.ShaderMaterial({
    vertexShader: /* glsl */`
      ${BEND}
      varying vec2 vUv;
      void main() {
        vUv = uv;
        vec4 w = modelMatrix * vec4(position, 1.0);
        w.xyz = ghuriBend(w.xyz);
        gl_Position = projectionMatrix * viewMatrix * w;
      }`,
    fragmentShader: /* glsl */`
      uniform float uOpacity;
      varying vec2 vUv;
      void main() {
        float r = length(vUv - 0.5) * 2.0;
        float a = (1.0 - smoothstep(0.25, 1.0, r)) * uOpacity;
        gl_FragColor = vec4(0.16, 0.08, 0.14, a);
      }`,
    transparent: true,
    depthWrite: false,
    polygonOffset: true,
    polygonOffsetFactor: -3,
    polygonOffsetUnits: -3,
    uniforms: { ...G, uOpacity: { value: 0.5 } },
  });
}
