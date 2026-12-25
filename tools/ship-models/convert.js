// Praedra ship models: turns the Ship Designer's hull builders into the game's model files.
//
// The hulls are drawn by code (look-dev logic.js, the canvas "Praedra ships, dithered"). This tool runs that same code in Node,
// with the real three.js (0.147, the canvas's version) and no browser, calls the canvas's own rebuild() for every class, and
// writes what it built. Nothing is redrawn or copied by hand, so a model can never drift from its design: after any change on
// the canvas, run this again.
//
//   node convert.js                                  (every class, from source/logic.js)
//   node convert.js --src /path/to/logic.js          (another copy of the builders, e.g. the shared folder's)
//   node convert.js --pull                           (copy the shared folder's current logic.js into source/ first, then convert)
//   node convert.js --check                          (convert in memory and fail if the game's files differ: CI-style drift check)
//   node convert.js --battle                         (every ship and fighter for the new space battle only, from source/battle/logic.js into
//                                                     godot/art/ships-battle/; the normal game never reads that folder. Works with --check too.
//                                                     After it: node battle-guns.js, which gives the new classes their turrets in the rules' data)
//
// Output: godot/art/ships/<id>.pship (gzip) and godot/art/ships/index.json. File layout, version 2, little endian, gzip-wrapped:
//   "PSHP", u16 version = 2, u16 partCount, f32 metresPerUnit
//   per part: u8 kind (0 hull, 1 lit parts, 2 turning-ring hull, 3 turning-ring lit parts), 3 pad bytes,
//             u32 vertexCount, u32 indexCount, f32 x3 box minimum, f32 x3 box size (model units),
//             f32 x3 pivot (the ring turns about the X axis through this point; 0,0,0 otherwise),
//             u16 x3 per vertex: position, 0..65535 across the part's box,
//             u8 x3 per vertex: colour, sRGB (for hull parts the MID tone of the colour's four-tone ramp, see the ship kit README),
//             indices: u16 each if vertexCount <= 65535, else u32; three per triangle,
//             u8 lodCount, then per lower-detail version: f32 the share of the ship's length below which a part is left out, u32 indexCount,
//             its indices (same width; same vertices). See LODS below.
// Axes as on the canvas: bow +X, up +Y, starboard +Z. Multiply by metresPerUnit for metres.
// Corners are shared only where both position and colour match, so every face keeps its own flat colour;
// the game's shader makes flat normals itself, so sharing corners never smooths a face.
'use strict';
const vm = require('vm'), fs = require('fs'), path = require('path'), zlib = require('zlib'), crypto = require('crypto');
const THREE = require('./node_modules/three/build/three.cjs');

const HERE = __dirname, REPO = path.resolve(HERE, '../..');
const SHARED = '/mnt/project-files/praedra/look-dev/ships-dithered/logic.js';
const CAPITAL_M_PER_UNIT = 45; // every capital hull on the canvas is built at 1 unit = 45 m (logic.js "detail pass helpers")
const TOLERANCE = 0.15;        // a model whose length is more than 15% off its lore length is flagged in the index
// Lower-detail versions for ships seen from far: the same mesh with its small parts left out. A part is a group of faces that touch
// (a box, a gun, a plate); it is left out when its box is smaller than this share of the ship's length. Nothing is moved or reshaped,
// so a far ship is exactly the near one with its fittings gone. 2%: fittings under about 20 m on a Mandate; 8%: only the big masses.
const LODS = [0.02, 0.08];

const args = process.argv.slice(2), opt = (k) => { const i = args.indexOf(k); return i >= 0 ? args[i + 1] : null; };
// The new space battle has models of its own, from the frozen copy of the hull code his target pictures were drawn with: first the four ships Paul
// approved for it (card, 2026-12-23), since 2026-12-24 all the rebuilt ones ("Yes, all of them", in the battles only). The older models in
// godot/art/ships/ are what the normal game's windows show, so they stay untouched. The four keep exactly the entries they were approved with.
const battle = args.includes('--battle'), FIRST_FOUR = ['mandate', 'writ', 'rake', 'wasp'];
const OUT = path.join(REPO, battle ? 'godot/art/ships-battle' : 'godot/art/ships');
let src = opt('--src') || path.join(HERE, battle ? 'source/battle/logic.js' : 'source/logic.js');
if (args.includes('--pull')) { fs.mkdirSync(path.join(HERE, 'source'), { recursive: true }); fs.copyFileSync(SHARED, path.join(HERE, 'source/logic.js')); src = path.join(HERE, 'source/logic.js'); }
const check = args.includes('--check');

const classes = fs.readFileSync(path.join(HERE, 'classes.csv'), 'utf8').trim().split('\n').slice(1).map((l) => {
  const c = l.split(','); return { id: c[0], cls: c[1], side: c[2], kind: c[3], lore: c[4] ? parseFloat(c[4]) : null, loreSource: c.slice(5).join(',') };
}).filter((c) => !battle || c.id); // the harvester never enters a battle

// ---- run the canvas's own code ----
const code = fs.readFileSync(src, 'utf8');
const ctx = vm.createContext({ THREE, console, Math, Set, Map, Object, Array, JSON, Number, String, Date });
vm.runInContext('class DCLogic { constructor(p) { this.props = p || {}; } setState(u) { this.state = Object.assign({}, this.state, u); } }', ctx);
vm.runInContext(code + '\n;this.Component = Component;', ctx);
const comp = new ctx.Component({});
comp.scene = new THREE.Scene(); comp.camera = new THREE.PerspectiveCamera(); // the newer builders set its view angle; nothing here looks through it
comp.matSolid = { name: 'solid' }; comp.matGlow = { name: 'glow' }; comp.matMirror = { name: 'mirror' }; // rebuild() only compares materials

function build(id) {
  comp.state.ship = id; comp.state.lift = false; comp.mounts = []; comp.rebuild();
  const parts = [];
  comp.ship.scale.setScalar(1); // the newer builders enlarge small ships to fill the canvas; the game wants them at their true size
  comp.ship.updateMatrixWorld(true);
  comp.ship.traverse((o) => {
    if (!o.isMesh) return;
    const P = o.geometry.attributes.position.array, C = o.geometry.attributes.color.array; if (!P.length) return;
    const ring = comp.rings && comp.rings.some((r) => r === o.parent);
    if (ring) o.parent.rotation.set(0, 0, 0), o.parent.updateMatrixWorld(true);
    const m = o.matrixWorld, v = new THREE.Vector3(), pos = new Float64Array(P.length);
    for (let i = 0; i < P.length; i += 3) { v.set(P[i], P[i + 1], P[i + 2]).applyMatrix4(m); pos[i] = v.x; pos[i + 1] = v.y; pos[i + 2] = v.z; }
    const pivot = ring ? new THREE.Vector3().setFromMatrixPosition(o.parent.matrixWorld) : new THREE.Vector3();
    parts.push({ kind: (ring ? 2 : 0) + (o.material === comp.matGlow ? 1 : 0), pos, col: C, pivot: [pivot.x, pivot.y, pivot.z] });
  });
  return parts;
}

// The canvas moves some hulls a little to stand in the middle of the picture. The corners in the file have moved with them; what the builders
// wrote down (engines, dark places, guns) has not, so it is moved here. In metres.
function stands(M) { const p = comp.ship.position; return [p.x, p.y, p.z].map((v) => v * M); }

// What the new battle's light needs to know about a hull and its builder already wrote down: where the engines burn, which places are dark
// inside, how its paint takes the light. In metres, axes as in the file. The builders from before the fleet night have no such list on the canvas:
// their numbers are the ones the canvas's steel uses for them (logic.js "the Edict's dark places" and after it) and the bells they were built with.
// engines of the later classes have a fourth number, how wide the bell is; jets are the soot spots round the side jets, with their size.
const BY_HAND = { // canvas units, before the hull is moved; dark: from and to on each axis, then how dark
  mandate: { engines: [[-10.62, 0, 0.735], [-10.62, 0, -0.735], [-10.62, 0, 2.2], [-10.62, 0, -2.2]], dark: [[-9.6, 12, -0.35, 0.35, -2.3, 2.3, 1], [6.1, 9.7, -0.6, 0.6, -1.06, 1.06, 1]], hot: [-10.25, -10.95] },
  mandate2: { engines: [[-10.9, 0, 0, 1.3], [-10.62, 0, 2.21, 0.43], [-10.62, 0, -2.21, 0.43], [-10.62, 0, 2.955, 0.24], [-10.62, 0, -2.955, 0.24]],
    dark: [[-9.6, 12, -0.35, 0.35, -2.3, 2.3, 1], [6.1, 9.7, -0.6, 0.6, -1.06, 1.06, 1]], hot: [-10.5, -11.5], jets: [[8.05, 0, 2.3, 0.6], [8.05, 0, -2.3, 0.6], [-6.7, 0, 2.3, 0.6], [-6.7, 0, -2.3, 0.6]] },
  edict: { engines: [[-31.3, 0, 0, 1.38], [-31.3, 0, 2.94, 1.26], [-31.3, 0, -2.94, 1.26], [-31.3, 0, 5.46, 0.96], [-31.3, 0, -5.46, 0.96]],
    dark: [[0, 6.55, -1.45, 1.45, -2.37, 2.37, 0.35], [6.9, 40, -0.6, 0.6, 2.9, 6.75, 0.8], [6.9, 40, -0.6, 0.6, -6.75, -2.9, 0.8], [-40, 40, -0.24, 0.24, 6.7, 7.62, 1], [-40, 40, -0.24, 0.24, -7.62, -6.7, 1],
      [-5.52, -2.98, -1.3, 1.5, -6.35, 6.35, 0.6], [-17.85, -15.65, -1.3, 1.5, -6.35, 6.35, 0.6]], hot: [-30.9, -32.6], jets: [[28.2, 0, 7.4, 1.4], [28.2, 0, -7.4, 1.4], [-28.1, 0, 7.4, 1.4], [-28.1, 0, -7.4, 1.4]] },
  ark: { engines: [[-14.6, -0.1, -2.55, 0.95], [-14.5, 1.4, 2.3, 0.72], [-14.5, -1.4, 2.3, 0.72]], dark: [[-3.87, -1.23, -1.87, 0.77, -0.75, 0.75, 0.6], [-13.6, 13.6, -2.36, 2.36, -0.5, 0.5, 0.75]],
    hot: [-14.65, -15.55], jets: [[12.9, 1.74, 0.84, 0.4], [12.75, 1.9, -0.78, 0.4], [12.75, -1.1, -0.92, 0.4], [-12.9, 1.74, 1.1, 0.4], [-12.9, 1.74, -1.1, 0.4]] },
  barricade: { engines: [[-14.9, 1.28, 1.86, 0.62], [-14.9, 1.28, 0, 0.62], [-14.9, 1.28, -1.86, 0.62], [-14.3, -1.28, 0, 0.5], [-14.3, -1.28, 1.52, 0.5]],
    dark: [[8.8, 20, -0.8, 1.04, -1.26, 1.26, 0.55], [-3, 8.4, -0.62, 0.8, -2.29, 2.29, 0.45]], hot: [-14.7, -16.2], jets: [[13.9, 1.02, 1.62, 0.5], [13.9, 1.02, -1.62, 0.5], [13.9, -0.78, 1.62, 0.5], [13.9, -0.78, -1.62, 0.5]] },
  jubilee: { engines: [[-4.75, 0, -1.07, 0.5], [-3.6, 0.16, 0.2, 0.52], [-3.85, -0.68, 0.5, 0.26]], dark: [[-4.6, -1.5, -1, 0.4, -0.43, 0.92, 0.45], [1.75, 2.75, -0.05, 0.15, 1.02, 3.3, 0.7]], hot: [-3.6, -4.3],
    jets: [[-7.2, 0, 1.2, 0.24], [-3.86, 0, -1.06, 0.24], [2, 0, 0.5, 0.24], [-6.55, 0, 1.87, 0.24], [3.86, 0, 0.56, 0.24], [-3.27, 0, -1.73, 0.24], [3.3, 0, -1.05, 0.24]] },
};
// the colours the builders gave the light of an engine; the Grudge's lower left one is a stranger, the Ox burns warm
const ENGINE_LIGHT = ['#a9c8ff', '#cfe0ff', '#cfe4ff', '#bfe9ff', '#bfe6ff', '#bfe0ff', '#ffd9b0', '#ffd2a0'];
function light(id, M) {
  const fx = comp.flx && comp.flx[id], r = (v) => +v.toFixed(2), o = stands(M), b2 = [o[0], o[0], o[1], o[1], o[2], o[2]], own = BY_HAND[id], first = FIRST_FOUR.includes(id);
  const k = own ? M : M / fx.sc, move = (l) => l.map((v, i) => r(v * k + (i < 3 ? o[i] : 0))); // the builder's own units, brought to the canvas's
  const lamps = own ? own.engines : fx.lamps.filter((l) => (first ? l[3] === '#a9c8ff' || l[3] === '#cfe0ff' : ENGINE_LIGHT.includes(l[3]) && l[0] / fx.sc < astern())).map((l) => [...l.slice(0, 3), ...(first ? [] : [l[4] * 0.8])]);
  const dark = own ? own.dark : fx.boxes.slice(0, 8), hot = own ? own.hot : fx.hot, jets = own ? own.jets : fx.soot;
  return { engines: lamps.map(move), dark: dark.map((b) => b.map((v, i) => (i < 6 ? r(v * k + b2[i]) : v))), paint: own ? null : fx.pal, hot: hot[0] < -1e3 ? null : hot.map((v) => r(v * k + o[0])),
    ...(first ? {} : { jets: (jets || []).map(move) }) };
}
// main engines sit in the last part of a hull; the same colours further forward are cabin lights and lift jets (canvas units, before the hull is moved)
function astern() { const b = new THREE.Box3().setFromObject(comp.ship); return b.min.x - comp.ship.position.x + (b.max.x - b.min.x) * 0.33; }

// Where the turrets stand (metres, axes as in the file) and what they are: the canvas notes every gun it mounts.
// The later builders also note what a gun turns around, where its barrels point and how many it has; the game swings it by that. "fixed": a barrel in a wall, it only follows a little.
const BARRELS = { twin: 2, wtwin: 2, triple: 3, quad: 4, pulse: 2, cheavy: 2, cpulse: 2 }, MOST_A_TURN = 4;
function turrets(id, M) {
  const o = stands(M), k = M / (((comp.flx && comp.flx[id]) || {}).sc || 1), KIND = { laser: 'ciws', pulse: 'pulse', cpulse: 'pulse' };
  if (FIRST_FOUR.includes(id)) return comp.mounts.map((m) => ({ kind: KIND[m.kind] || 'heavy', at: [0, 1, 2].map((i) => Math.round(((m.bb[2 * i] + m.bb[2 * i + 1]) / 2) * k + o[i]) || 0),
    box: m.bb.map((v, i) => +(v * k + o[i >> 1]).toFixed(1) || 0) })); // box: from and to on each axis, so that the game can find a turret's faces in the hull and swing it
  const count = {}, all = [], small = M < CAPITAL_M_PER_UNIT, r1 = (v) => +v.toFixed(small ? 2 : 1) || 0;
  for (const m of comp.mounts) {
    if (m.kind === 'bomb') continue; // it shells planets, it has no part in a battle
    const kind = KIND[m.kind] || 'heavy', eye = m.eye && m.eye.map((v, i) => v * k + o[i]), casemate = m.eye && m.axis === null; let barrels = m.n || (casemate && !m.F ? 3 : BARRELS[m.kind]);
    const box = m.bb[1] > m.bb[0] ? m.bb.map((v, i) => v * k + o[i >> 1]) : [-20, 0, -5, 5, -9, 9].map((v, i) => v + eye[i >> 1]); // the Indenture's bow guns are built into a plate and have no box of their own
    let F = m.F || (casemate ? [1, 0, 0] : null); const flat = F && Math.hypot(F[0], F[2]);
    // a row of many barrels in one wall is several guns to the rules: they fire one pair after another
    const parts = barrels > MOST_A_TURN ? barrels / 2 : 1, ax = Math.abs(F ? F[0] : 0) > 0.7 ? 2 : 0; barrels /= parts;
    for (let p = 0; p < parts; p++) {
      const b = box.slice(), w = (box[2 * ax + 1] - box[2 * ax]) / parts, e = eye && eye.slice(); if (parts > 1) { b[2 * ax] = box[2 * ax] + p * w; b[2 * ax + 1] = b[2 * ax] + w; e[ax] = b[2 * ax] + w / 2; }
      if (e && !m.axis) for (const i of [0, 2]) if (F && Math.abs(F[i]) > 0.7) e[i] = F[i] > 0 ? b[2 * i] : b[2 * i + 1]; // a fixed barrel hangs in its wall, the builder noted its mouth
      const at = [0, 1, 2].map((i) => +((b[2 * i] + b[2 * i + 1]) / 2).toFixed(small ? 2 : 0) || 0), letter = kind[0]; count[letter] = (count[letter] || 0) + 1;
      all.push({ id: letter + count[letter], kind, at, box: b.map(r1), barrels, ...(e ? { pivot: e.map(r1) } : {}), ...(F ? { ahead: [F[0] / flat, F[1] / flat, F[2] / flat].map((v) => +v.toFixed(3) || 0) } : {}),
        ...(m.eye && !m.axis ? { fixed: true } : {}), on: on(m, at, F, id) });
    }
  }
  return all;
}
// roof, belly, wall or bow, as the rules' data has it
function on(m, at, F, id) {
  const up = m.axis ? m.axis[1] : 0; if (up > 0.5) return 'roof'; if (up < -0.5) return 'belly'; if (m.axis) return 'wall'; if (m.eye) return F && F[0] > 0.7 ? 'bow' : 'wall';
  if (m.kind === 'wtwin') return 'wall'; const b = new THREE.Box3().setFromObject(comp.ship), middle = (b.min.y + b.max.y) / 2 * CAPITAL_M_PER_UNIT, high = (b.max.y - b.min.y) * CAPITAL_M_PER_UNIT;
  return at[1] > middle + high * 0.12 ? 'roof' : at[1] < middle - high * 0.12 ? 'belly' : Math.abs(at[0]) > b.max.x * CAPITAL_M_PER_UNIT * 0.8 ? 'bow' : 'wall';
}

const srgb = (c) => { c = Math.min(1, Math.max(0, c)); return Math.round(255 * (c <= 0.0031308 ? c * 12.92 : 1.055 * Math.pow(c, 1 / 2.4) - 0.055)); };

// Two faces of different colours in one plane flicker: the graphics chip shows now one, now the other. All 37 hulls of the new battle were searched for that (2026-12-25);
// where it can be seen, one of the two pieces is moved by a quarter of a metre, into the hull, so that the other one covers it. Each: the box of the piece in model units
// (x, y, z from and to) and the way it moves. A piece that is no longer there stops the run: then the design has changed and this list has to be looked through again.
const IN = 0.006, SETTLE = {
  edict: [[[-29.958, -27.000, 1.617, 1.836, 0.042, 3.858], [0, -IN, 0]], [[-29.958, -29.242, 0.164, 0.532, 7.590, 7.800], [0, 0, -IN]], [[-29.958, -29.242, -0.532, -0.164, -7.800, -7.590], [0, 0, IN]],
    [[26.708, 29.958, 1.465, 1.782, 3.004, 3.376], [0, -IN, 0]]],
  subpoena: [[[1.205, 2.195, -0.695, 0.275, -1.813, -1.700], [0, 0, IN]], [[1.205, 2.195, -0.695, 0.275, 1.700, 1.813], [0, 0, -IN]]],
  mender: [[[-2.827, -2.759, -0.852, -0.784, -1.438, -0.607], [0, -IN, 0]], [[-3.319, -3.250, -0.852, -0.784, -1.438, -0.607], [0, -IN, 0]]],
};
function settle(id, parts) {
  const list = battle && SETTLE[id]; if (!list) return parts; const found = list.map(() => 0);
  for (const { pos } of parts) {
    const at = new Map(), up = [], root = (x) => { while (up[x] !== x) x = up[x] = up[up[x]]; return x; }, own = new Int32Array(pos.length / 3);
    for (let i = 0; i < pos.length; i += 3) { const k = [0, 1, 2].map((j) => Math.round(pos[i + j] * 2000)).join(); if (!at.has(k)) { at.set(k, up.length); up.push(up.length); } own[i / 3] = at.get(k); }
    for (let t = 0; t < own.length; t += 3) { up[root(own[t + 1])] = root(own[t]); up[root(own[t + 2])] = root(own[t]); }
    const box = new Map();
    for (let i = 0; i < own.length; i++) { const r = root(own[i]); let b = box.get(r); if (!b) box.set(r, (b = [1e9, -1e9, 1e9, -1e9, 1e9, -1e9])); for (let k = 0; k < 3; k++) { const v = pos[3 * i + k]; if (v < b[2 * k]) b[2 * k] = v; if (v > b[2 * k + 1]) b[2 * k + 1] = v; } }
    const move = new Map(); for (const [r, b] of box) list.forEach(([want, by], n) => { if (want.every((w, k) => Math.abs(w - b[k]) < 0.003)) { found[n]++; move.set(r, by); } });
    if (move.size) for (let i = 0; i < own.length; i++) { const by = move.get(root(own[i])); if (by) for (let k = 0; k < 3; k++) pos[3 * i + k] += by[k]; }
  }
  if (found.some((n) => n !== 1)) throw new Error(`${id}: the pieces of SETTLE were found ${found} times, each should be there once`); return parts;
}

// one part: merge parts of the same kind, quantise, share corners with the same position and colour
function pack(kind, list, shipLen) {
  let n = 0; list.forEach((p) => (n += p.pos.length)); const pos = new Float64Array(n), col = new Float64Array(n); let o = 0;
  list.forEach((p) => { pos.set(p.pos, o); col.set(p.col, o); o += p.pos.length; });
  const mn = [1e9, 1e9, 1e9], mx = [-1e9, -1e9, -1e9];
  for (let i = 0; i < n; i++) { const k = i % 3; if (pos[i] < mn[k]) mn[k] = pos[i]; if (pos[i] > mx[k]) mx[k] = pos[i]; }
  const sz = mx.map((x, k) => Math.max(x - mn[k], 1e-6));
  const map = new Map(), vq = [], vc = [], idx = [];
  for (let i = 0; i < n; i += 3) {
    const q = [0, 1, 2].map((k) => Math.round(((pos[i + k] - mn[k]) / sz[k]) * 65535)), c = [0, 1, 2].map((k) => srgb(col[i + k]));
    const key = q.join(',') + '|' + c.join(',');
    let at = map.get(key); if (at === undefined) { at = vq.length / 3; map.set(key, at); vq.push(...q); vc.push(...c); } idx.push(at);
  }
  // drop triangles that quantising folded to a line or a point
  const keep = []; for (let t = 0; t < idx.length; t += 3) { const a = idx[t], b = idx[t + 1], c = idx[t + 2]; if (a !== b && b !== c && a !== c) keep.push(a, b, c); }
  return { kind, mn, sz, pivot: list[0].pivot, vq, vc, idx: keep, lods: LODS.map((f) => ({ f, idx: prune(vq, mn, sz, keep, f * shipLen) })) };
}

// the faces of parts whose box diagonal is at least `min` (model units); parts = faces joined through shared corner positions
function prune(vq, mn, sz, idx, min) {
  const nv = vq.length / 3, weld = new Int32Array(nv), at = new Map();
  for (let i = 0; i < nv; i++) { const k = vq[3 * i] + ',' + vq[3 * i + 1] + ',' + vq[3 * i + 2]; if (!at.has(k)) at.set(k, at.size); weld[i] = at.get(k); }
  const up = Int32Array.from({ length: at.size }, (_, i) => i), root = (x) => { while (up[x] !== x) { up[x] = up[up[x]]; x = up[x]; } return x; };
  for (let t = 0; t < idx.length; t += 3) { const a = root(weld[idx[t]]); up[root(weld[idx[t + 1]])] = a; up[root(weld[idx[t + 2]])] = a; }
  const box = new Map();
  for (let i = 0; i < nv; i++) { const r = root(weld[i]); let e = box.get(r); if (!e) box.set(r, (e = [1e9, 1e9, 1e9, -1e9, -1e9, -1e9]));
    for (let k = 0; k < 3; k++) { const v = mn[k] + (vq[3 * i + k] / 65535) * sz[k]; if (v < e[k]) e[k] = v; if (v > e[k + 3]) e[k + 3] = v; } }
  const out = [];
  for (let t = 0; t < idx.length; t += 3) { const e = box.get(root(weld[idx[t]])); if (Math.hypot(e[3] - e[0], e[4] - e[1], e[5] - e[2]) >= min) out.push(idx[t], idx[t + 1], idx[t + 2]); }
  return out;
}

function write(id, mpu, parts) {
  const kinds = [...new Set(parts.map((p) => p.kind))].sort();
  let x0 = 1e9, x1 = -1e9; parts.forEach((p) => { for (let i = 0; i < p.pos.length; i += 3) { if (p.pos[i] < x0) x0 = p.pos[i]; if (p.pos[i] > x1) x1 = p.pos[i]; } });
  const packed = kinds.map((k) => pack(k, parts.filter((p) => p.kind === k), x1 - x0));
  const bufs = [], head = Buffer.alloc(12); head.write('PSHP', 0, 'latin1'); head.writeUInt16LE(2, 4); head.writeUInt16LE(packed.length, 6); head.writeFloatLE(mpu, 8); bufs.push(head);
  let tris = 0, verts = 0; const lodTris = LODS.map(() => 0);
  for (const q of packed) {
    const nv = q.vq.length / 3, h = Buffer.alloc(48); h.writeUInt8(q.kind, 0); h.writeUInt32LE(nv, 4); h.writeUInt32LE(q.idx.length, 8);
    for (let k = 0; k < 3; k++) { h.writeFloatLE(q.mn[k], 12 + 4 * k); h.writeFloatLE(q.sz[k], 24 + 4 * k); h.writeFloatLE(q.pivot[k], 36 + 4 * k); }
    const vp = Buffer.from(new Uint16Array(q.vq).buffer), vc = Buffer.from(new Uint8Array(q.vc).buffer);
    const ixb = (a) => Buffer.from((nv <= 65535 ? new Uint16Array(a) : new Uint32Array(a)).buffer);
    bufs.push(h, vp, vc, ixb(q.idx), Buffer.from([q.lods.length])); tris += q.idx.length / 3; verts += nv;
    q.lods.forEach((l, i) => { const lh = Buffer.alloc(8); lh.writeFloatLE(l.f, 0); lh.writeUInt32LE(l.idx.length, 4); bufs.push(lh, ixb(l.idx)); lodTris[i] += l.idx.length / 3; });
  }
  const raw = Buffer.concat(bufs), gz = zlib.gzipSync(raw, { level: 9, mtime: 0 });
  gz[4] = gz[5] = gz[6] = gz[7] = 0; gz[9] = 255; // no time stamp, no OS byte: the same models give the same bytes on every machine
  const mn = [1e9, 1e9, 1e9], mx = [-1e9, -1e9, -1e9];
  packed.forEach((q) => { for (let k = 0; k < 3; k++) { mn[k] = Math.min(mn[k], q.mn[k]); mx[k] = Math.max(mx[k], q.mn[k] + q.sz[k]); } });
  return { gz, tris, verts, lodTris, size: mx.map((x, k) => x - mn[k]) };
}

const sha = crypto.createHash('sha256').update(code).digest('hex');
const index = { source: path.relative(REPO, src).startsWith('..') ? src : path.relative(REPO, src), sourceSha256: sha, axes: 'bow +X, up +Y, starboard +Z (model units; times metresPerUnit = metres)', classes: [] };
let drift = 0;
if (!check) fs.mkdirSync(OUT, { recursive: true });
for (const c of classes) {
  if (!c.id) { index.classes.push({ class: c.cls, side: c.side, kind: c.kind, model: null, standIn: true, note: c.loreSource }); continue; }
  const parts = settle(c.id, build(c.id));
  // metres per unit: capitals are all built at 45 m a unit; fighters and drones are built at their own working scales, so they
  // are sized to their lore length (over the whole craft, guns included)
  let probe = write(c.id, 1, parts), mpu = c.kind === 'capital' ? CAPITAL_M_PER_UNIT : c.lore / probe.size[0];
  const r = write(c.id, mpu, parts), L = r.size[0] * mpu, off = c.lore ? L / c.lore - 1 : 0;
  const file = path.join(OUT, c.id + '.pship');
  if (check) { if (!fs.existsSync(file) || !fs.readFileSync(file).equals(r.gz)) { drift++; console.log('DIFFERS:', c.id); } }
  else fs.writeFileSync(file, r.gz);
  index.classes.push({ class: c.cls, side: c.side, kind: c.kind, model: c.id + '.pship', standIn: false, triangles: r.tris, lodTriangles: r.lodTris, vertices: r.verts, bytes: r.gz.length,
    metresPerUnit: +mpu.toFixed(4), lengthM: +L.toFixed(1), widthM: +(r.size[2] * mpu).toFixed(1), heightM: +(r.size[1] * mpu).toFixed(1),
    loreLengthM: c.lore, lengthOffLore: +off.toFixed(3), flag: Math.abs(off) > TOLERANCE ? 'length off lore by more than 15%' : null, loreSource: c.loreSource,
    turningRing: parts.some((p) => p.kind >= 2), ...(battle ? { light: light(c.id, mpu), turrets: turrets(c.id, mpu) } : {}) });
  console.log(c.id.padEnd(11), String(r.tris).padStart(6), 'tris (far ' + r.lodTris.join(', ') + ')', String(r.verts).padStart(6), 'verts', String(r.gz.length).padStart(8), 'bytes',
    L.toFixed(0).padStart(5), 'm long (lore ' + c.lore + ')', Math.abs(off) > TOLERANCE ? '  <-- ' + (off * 100).toFixed(0) + '%' : '');
}
let json = JSON.stringify(index, null, 1) + '\n'; if (battle) json = json.replace(/\[[-\d.,\s]+\]/g, (a) => a.replace(/\s+/g, ' ').replace('[ ', '[').replace(' ]', ']')); // a list of numbers on one line
if (check) {
  const old = fs.existsSync(path.join(OUT, 'index.json')) ? fs.readFileSync(path.join(OUT, 'index.json'), 'utf8') : '';
  if (old !== json) { drift++; console.log('DIFFERS: index.json'); }
  if (drift) { console.log(drift + ' file(s) differ from what the builders make now: run node convert.js'); process.exit(1); }
  console.log('ship models are in step with ' + src);
} else fs.writeFileSync(path.join(OUT, 'index.json'), json);
