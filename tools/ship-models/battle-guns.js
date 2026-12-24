// Praedra ship models: which turret of a hull fires to which side in the new space battle, and the rows of data/design/space-turrets.csv for it.
//
// The models know where every turret stands (godot/art/ships-battle/index.json, written by `node convert.js --battle`), data/design/weapons.csv knows
// how many shells each side of a class throws. This tool brings the two together: it looks along the barrels of every turret, against the whole hull,
// to all four sides, and shares the shells of a side out among the turrets that see it.
//
//   node battle-guns.js              (writes the rows of every class but the first four, which were set by hand from Paul's approved models)
//   node battle-guns.js --check      (writes nothing; fails if the rows are not what the models and weapons.csv ask for, and lists every class)
//
// rule: m7-space-battle §11.2: `turns` = the shells of each turn, their sum is exactly the side's number in weapons.csv; `mounts` = the turrets that take the turns.
'use strict';
const fs = require('fs'), path = require('path'), zlib = require('zlib');
const REPO = path.resolve(__dirname, '../..'), ART = path.join(REPO, 'godot/art/ships-battle'), FILE = path.join(REPO, 'data/design/space-turrets.csv');
const FIRST_FOUR = ['Mandate', 'Writ', 'Rake', 'Wasp'], SOURCE = '"turrets of the rebuilt models, sides by line of fire (tools/ship-models/battle-guns.js), m7-space-battle §11.2"';
const SIDES = [['fore', 'bow', [1, 0, 0]], ['aft', 'stern', [-1, 0, 0]], ['port', 'port', [0, 0, -1]], ['starboard', 'starboard', [0, 0, 1]]];
const GUNS = { heavy_cannon: 'heavy', ion_cannon: 'pulse', laser_cannon: 'ciws' };
const TURNS_FREE = 0.45, LOOKS_AT = 0.7; // a turret serves a side when it can fire into so much of it (as the ship designer's own check); a fixed barrel when it points that way

// ---- the hull: its faces in metres, in a tree of boxes, so that a line finds the first face it meets
function faces(file) {
  const b = zlib.gunzipSync(fs.readFileSync(file)), many = b.readUInt16LE(6), m = b.readFloatLE(8), out = []; let o = 12;
  for (let p = 0; p < many; p++) {
    const nv = b.readUInt32LE(o + 4), ni = b.readUInt32LE(o + 8), mn = [0, 1, 2].map((k) => b.readFloatLE(o + 12 + 4 * k)), sz = [0, 1, 2].map((k) => b.readFloatLE(o + 24 + 4 * k)); o += 48; const vp = o; o += nv * 9;
    const wide = nv <= 65535 ? 2 : 4, index = (n) => (wide === 2 ? b.readUInt16LE(o + 2 * n) : b.readUInt32LE(o + 4 * n));
    for (let i = 0; i < ni; i++) { const v = index(i); for (let k = 0; k < 3; k++) out.push((mn[k] + (b.readUInt16LE(vp + 6 * v + 2 * k) / 65535) * sz[k]) * m); }
    o += ni * wide; const lods = b.readUInt8(o++); for (let l = 0; l < lods; l++) o += 8 + b.readUInt32LE(o + 4) * wide;
  }
  return Float64Array.from(out);
}
function tree(T) {
  const N = T.length / 9, C = new Float64Array(N * 3); for (let i = 0; i < N; i++) for (let k = 0; k < 3; k++) C[3 * i + k] = (T[9 * i + k] + T[9 * i + 3 + k] + T[9 * i + 6 + k]) / 3;
  const build = (ids) => {
    const bb = [9e9, 9e9, 9e9, -9e9, -9e9, -9e9]; for (const i of ids) for (let j = 0; j < 9; j++) { const v = T[9 * i + j], k = j % 3; if (v < bb[k]) bb[k] = v; if (v > bb[k + 3]) bb[k + 3] = v; }
    if (ids.length < 9) return { bb, ids }; let ax = 0; for (let k = 1; k < 3; k++) if (bb[k + 3] - bb[k] > bb[ax + 3] - bb[ax]) ax = k;
    ids.sort((a, c) => C[3 * a + ax] - C[3 * c + ax]); const h = ids.length >> 1; return { bb, l: build(ids.slice(0, h)), r: build(ids.slice(h)) };
  };
  return { root: build([...Array(N).keys()]), C, T };
}
// does a line from o along d meet a face that does not belong to the gun itself (own: its box)?
function blocked({ root, C, T }, o, d, from, own) {
  const st = [root], inv = d.map((v) => 1 / (v || 1e-12)), x = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]], dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
  while (st.length) {
    const n = st.pop(); let a = 0, z = 1e9; for (let k = 0; k < 3; k++) { let u = (n.bb[k] - o[k]) * inv[k], v = (n.bb[k + 3] - o[k]) * inv[k]; if (u > v) [u, v] = [v, u]; a = Math.max(a, u); z = Math.min(z, v); } if (a > z) continue;
    if (!n.ids) { st.push(n.l, n.r); continue; }
    for (const i of n.ids) {
      const q = 9 * i, A = [T[q], T[q + 1], T[q + 2]], e = [T[q + 3] - A[0], T[q + 4] - A[1], T[q + 5] - A[2]], f = [T[q + 6] - A[0], T[q + 7] - A[1], T[q + 8] - A[2]], p = x(d, f), det = dot(e, p); if (Math.abs(det) < 1e-9) continue;
      const t = [o[0] - A[0], o[1] - A[1], o[2] - A[2]], u = dot(t, p) / det; if (u < 0 || u > 1) continue; const r = x(t, e), v = dot(d, r) / det; if (v < 0 || u + v > 1) continue; const far = dot(f, r) / det;
      if (far > from && ![0, 1, 2].every((k) => C[3 * i + k] > own[2 * k] - 1 && C[3 * i + k] < own[2 * k + 1] + 1)) return true;
    }
  }
  return false;
}

// ---- how much of each side a turret can fire into: the whole quarter of the circle a side has, almost level, because the battle is flat
function sees(hull, g) {
  const b = g.box, mid = [0, 1, 2].map((i) => (b[2 * i] + b[2 * i + 1]) / 2), eye = g.pivot ? g.pivot.slice() : [mid[0], g.on === 'belly' ? mid[1] - (b[3] - b[2]) * 0.15 : mid[1] + (b[3] - b[2]) * 0.15, mid[2]];
  return SIDES.map(([, , D]) => {
    if (g.fixed) return g.ahead[0] * D[0] + g.ahead[2] * D[2] > LOOKS_AT ? 1 : 0;
    let free = 0, all = 0; const reach = Math.max(b[1] - b[0], b[5] - b[4]) * 0.3;
    for (let h = -40; h <= 40; h += 10) for (const v of [-5, 0, 5]) { const a = h * Math.PI / 180, w = v * Math.PI / 180, c = Math.cos(a), s = Math.sin(a), d = [(D[0] ? D[0] * c : s) * Math.cos(w), Math.sin(w), (D[0] ? s : D[2] * c) * Math.cos(w)]; all++; if (!blocked(hull, eye, d, reach, b)) free++; }
    return free / all;
  });
}

function csv(file) { // no field of these files has a comma inside but the last one (source)
  const l = fs.readFileSync(file, 'utf8').trim().split('\n'), h = l[0].split(','); return l.slice(1).map((r) => { const c = r.split(','); return Object.fromEntries(h.map((k, i) => [k, c[i]])); });
}

const index = JSON.parse(fs.readFileSync(path.join(ART, 'index.json'), 'utf8')), weapons = csv(path.join(REPO, 'data/design/weapons.csv')), out = [], report = [];
for (const c of index.classes) {
  if (c.kind !== 'capital' || FIRST_FOUR.includes(c.class)) continue;
  const mine = weapons.filter((w) => w.name === c.class && GUNS[w.weapon]); if (!mine.length) { report.push(`${c.class.padEnd(11)} no guns`); continue; }
  const hull = tree(faces(path.join(ART, c.model))), all = c.turrets.map((g) => ({ ...g, sees: sees(hull, g) })), notes = [];
  all.forEach((g) => out.push([c.class, 'turret', g.id, g.at[0], g.at[2], g.on, '', '', '', '', SOURCE].join(',')));
  for (const w of mine) {
    const gun = GUNS[w.weapon], side = SIDES.findIndex((s) => s[0] === w.arc), kind = all.filter((g) => g.kind === gun), many = +w.guns;
    let serve = kind.filter((g) => g.sees[side] >= TURNS_FREE);
    if (!serve.length) { const best = (kind.length ? kind : all).slice().sort((a, b) => b.sees[side] - a.sees[side])[0]; serve = [best]; notes.push(`${SIDES[side][1]}: no ${gun} gun sees it, ${best.id} takes it (${Math.round(best.sees[side] * 100)}%)`); }
    // from bow to stern and from one flank to the other in turn, so that the fire wanders over the ship and no neighbours fire one after the other
    serve.sort((a, b) => b.at[0] - a.at[0] || a.at[2] - b.at[2]); const step = serve.length > 4 ? 2 : 1, order = []; for (let s = 0; s < step; s++) for (let i = s; i < serve.length; i += step) order.push(serve[i]);
    const turns = []; for (let left = many, i = 0; left > 0; i++) { const n = gun === 'ciws' ? 1 : Math.min(left, order[i % order.length].barrels); turns.push(n); left -= n; }
    out.push([c.class, 'battery', '', '', '', '', gun, SIDES[side][1], turns.join(' '), order.map((g) => g.id).join(' '), SOURCE].join(','));
    if (turns.reduce((a, b) => a + b, 0) !== many) throw new Error(`${c.class}: ${gun} ${w.arc} does not add up`);
  }
  report.push(`${c.class.padEnd(11)} ${String(all.length).padStart(2)} turrets  ` + ['heavy', 'pulse', 'ciws'].map((g) => { const n = SIDES.map(([a]) => mine.find((w) => GUNS[w.weapon] === g && w.arc === a)).map((w) => (w ? w.guns : 0)); return n.some((v) => +v) ? `${g} ${n.join('/')}` : ''; }).filter(Boolean).join('  ') + (notes.length ? '\n              ' + notes.join('\n              ') : ''));
}

const old = fs.readFileSync(FILE, 'utf8').trimEnd().split('\n'), keep = old.filter((l, i) => i === 0 || FIRST_FOUR.includes(l.split(',')[0])), text = keep.concat(out).join('\n') + '\n';
console.log(report.join('\n'));
if (process.argv.includes('--check')) {
  if (text !== old.join('\n') + '\n') { console.log('DIFFERS: data/design/space-turrets.csv, run node battle-guns.js'); process.exit(1); }
  console.log('the turrets of every class add up and are in step with the models');
} else fs.writeFileSync(FILE, text);
