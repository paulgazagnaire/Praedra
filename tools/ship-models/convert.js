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
//   node convert.js --battle                         (the ships Paul approved for the new space battle only, 2026-12-23: from source/battle/logic.js
//                                                     into godot/art/ships-battle/; the normal game never reads that folder. Works with --check too)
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
// The new space battle has models of its own: the four ships Paul approved for it (card, 2026-12-23), from the frozen copy of the hull code his
// target pictures were drawn with. The older models in godot/art/ships/ are what the normal game's windows show, so they stay untouched.
const battle = args.includes('--battle'), BATTLE_SHIPS = ['mandate', 'writ', 'rake', 'wasp'];
const OUT = path.join(REPO, battle ? 'godot/art/ships-battle' : 'godot/art/ships');
let src = opt('--src') || path.join(HERE, battle ? 'source/battle/logic.js' : 'source/logic.js');
if (args.includes('--pull')) { fs.mkdirSync(path.join(HERE, 'source'), { recursive: true }); fs.copyFileSync(SHARED, path.join(HERE, 'source/logic.js')); src = path.join(HERE, 'source/logic.js'); }
const check = args.includes('--check');

const classes = fs.readFileSync(path.join(HERE, 'classes.csv'), 'utf8').trim().split('\n').slice(1).map((l) => {
  const c = l.split(','); return { id: c[0], cls: c[1], side: c[2], kind: c[3], lore: c[4] ? parseFloat(c[4]) : null, loreSource: c.slice(5).join(',') };
}).filter((c) => !battle || BATTLE_SHIPS.includes(c.id));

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
function stands() { const p = comp.ship.position; return [p.x, p.y, p.z].map((v) => v * CAPITAL_M_PER_UNIT); }

// What the new battle's light needs to know about a hull and its builder already wrote down: where the engines burn, which places are dark
// inside, how its paint takes the light. In metres, axes as in the file. The Mandate has no such list on the canvas (her builder is older):
// her engine bells and her gap and launch tunnel are the numbers the canvas and the target pictures use for her.
function light(id) {
  const fx = comp.flx && comp.flx[id], M = CAPITAL_M_PER_UNIT, r = (v) => +v.toFixed(2), o = stands(), b2 = [o[0], o[0], o[1], o[1], o[2], o[2]];
  if (id === 'mandate') return { engines: [[-10.62, 0, 0.735], [-10.62, 0, -0.735], [-10.62, 0, 2.2], [-10.62, 0, -2.2]].map((e) => e.map((v) => r(v * M))),
    dark: [[-9.6, 12, -0.35, 0.35, -2.3, 2.3, 1], [6.1, 9.7, -0.6, 0.6, -1.06, 1.06, 1]].map((b) => b.map((v, i) => (i < 6 ? r(v * M) : v))), paint: null, hot: [-10.25, -10.95].map((v) => r(v * M)) };
  const k = M / fx.sc; // the builder's own units, brought to the canvas's
  return { engines: fx.lamps.filter((l) => l[3] === '#a9c8ff' || l[3] === '#cfe0ff').map((l) => l.slice(0, 3).map((v, i) => r(v * k + o[i]))),
    dark: fx.boxes.slice(0, 8).map((b) => b.map((v, i) => (i < 6 ? r(v * k + b2[i]) : v))), paint: fx.pal, hot: fx.hot[0] < -1e3 ? null : fx.hot.map((v) => r(v * k + o[0])) };
}

// Where the turrets stand (metres, axes as in the file) and what they are: the canvas notes every gun it mounts.
function turrets(id) {
  const o = stands();
  const k = CAPITAL_M_PER_UNIT / (((comp.flx && comp.flx[id]) || {}).sc || 1), KIND = { laser: 'ciws', pulse: 'pulse' };
  return comp.mounts.map((m) => ({ kind: KIND[m.kind] || 'heavy', at: [0, 1, 2].map((i) => Math.round(((m.bb[2 * i] + m.bb[2 * i + 1]) / 2) * k + o[i]) || 0),
    box: m.bb.map((v, i) => +(v * k + o[i >> 1]).toFixed(1) || 0) })); // box: from and to on each axis, so that the game can find a turret's faces in the hull and swing it
}

const srgb = (c) => { c = Math.min(1, Math.max(0, c)); return Math.round(255 * (c <= 0.0031308 ? c * 12.92 : 1.055 * Math.pow(c, 1 / 2.4) - 0.055)); };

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
  const parts = build(c.id);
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
    turningRing: parts.some((p) => p.kind >= 2), ...(battle ? { light: light(c.id), turrets: turrets(c.id) } : {}) });
  console.log(c.id.padEnd(11), String(r.tris).padStart(6), 'tris (far ' + r.lodTris.join(', ') + ')', String(r.verts).padStart(6), 'verts', String(r.gz.length).padStart(8), 'bytes',
    L.toFixed(0).padStart(5), 'm long (lore ' + c.lore + ')', Math.abs(off) > TOLERANCE ? '  <-- ' + (off * 100).toFixed(0) + '%' : '');
}
const json = JSON.stringify(index, null, 1) + '\n';
if (check) {
  const old = fs.existsSync(path.join(OUT, 'index.json')) ? fs.readFileSync(path.join(OUT, 'index.json'), 'utf8') : '';
  if (old !== json) { drift++; console.log('DIFFERS: index.json'); }
  if (drift) { console.log(drift + ' file(s) differ from what the builders make now: run node convert.js'); process.exit(1); }
  console.log('ship models are in step with ' + src);
} else fs.writeFileSync(path.join(OUT, 'index.json'), json);
