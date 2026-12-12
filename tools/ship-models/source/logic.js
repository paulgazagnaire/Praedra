class Component extends DCLogic {
  constructor(props) {
    super(props);
    this.state = { view: 'bow', spin: false, lift: false, wire: false, dither: 0, ship: 'edict', tris: 0 };
    this.cam = { theta: 0.5, phi: 1.25, r: 93 };
    this.setCanvas = (el) => { this.canvas = el; };
  }

  // ---------- geometry helpers: everything goes into two flat triangle lists ----------
  rng(seed) { let s = seed >>> 0; return () => { s = (s * 1664525 + 1013904223) >>> 0; return s / 4294967296; }; }
  lin(hex) { const c = new THREE.Color(hex); c.convertSRGBToLinear(); return [c.r, c.g, c.b]; }
  shade(c, k) { return [c[0] * k, c[1] * k, c[2] * k]; }
  tri(buf, a, b, c, col) { buf.p.push(a[0], a[1], a[2], b[0], b[1], b[2], c[0], c[1], c[2]); for (let i = 0; i < 3; i++) buf.c.push(col[0], col[1], col[2]); }
  quad(buf, a, b, c, d, col) { this.tri(buf, a, b, c, col); this.tri(buf, a, c, d, col); }
  box(buf, cx, cy, cz, sx, sy, sz, col) {
    const x0 = cx - sx / 2, x1 = cx + sx / 2, y0 = cy - sy / 2, y1 = cy + sy / 2, z0 = cz - sz / 2, z1 = cz + sz / 2;
    const v = [[x0, y0, z0], [x1, y0, z0], [x1, y1, z0], [x0, y1, z0], [x0, y0, z1], [x1, y0, z1], [x1, y1, z1], [x0, y1, z1]];
    [[0, 1, 2, 3], [5, 4, 7, 6], [4, 0, 3, 7], [1, 5, 6, 2], [3, 2, 6, 7], [4, 5, 1, 0]].forEach((f) => this.quad(buf, v[f[0]], v[f[1]], v[f[2]], v[f[3]], col));
  }
  // cylinder along X, n sides, radii r0 (at x0) and r1 (at x1)
  cylX(buf, x0, x1, cy, cz, r0, r1, n, col, cap0, cap1) {
    for (let i = 0; i < n; i++) {
      const a = (i / n) * Math.PI * 2, b = ((i + 1) / n) * Math.PI * 2;
      const p = (x, r, t) => [x, cy + Math.sin(t) * r, cz + Math.cos(t) * r];
      this.quad(buf, p(x0, r0, a), p(x1, r1, a), p(x1, r1, b), p(x0, r0, b), this.shade(col, 0.92 + 0.16 * ((i % 2))));
      if (cap0) this.tri(buf, [x0, cy, cz], p(x0, r0, a), p(x0, r0, b), cap0);
      if (cap1) this.tri(buf, [x1, cy, cz], p(x1, r1, a), p(x1, r1, b), cap1);
    }
  }
  // loft an open profile (list of [y,z]) along stations; colFn(stationIndex, pointIndex) gives the face colour
  loft(buf, xs, profFn, colFn, capCol) {
    let prev = null;
    xs.forEach((x, i) => {
      const cur = profFn(i).map((q) => [x, q[0], q[1]]);
      if (prev) for (let j = 0; j < cur.length - 1; j++) this.quad(buf, prev[j], cur[j], cur[j + 1], prev[j + 1], colFn(i - 1, j));
      prev = cur;
    });
    if (capCol) [0, xs.length - 1].forEach((i) => { const r = profFn(i).map((q) => [xs[i], q[0], q[1]]); for (let j = 1; j < r.length - 1; j++) this.tri(buf, r[0], r[j], r[j + 1], capCol); });
  }

  // ---------- detail pass helpers (1 unit = 45 m on both ships, so details keep one real size) ----------
  // box in a local frame: origin O, unit axes A, B and N (the surface normal)
  obox(buf, O, A, B, N, a0, a1, b0, b1, n0, n1, col) {
    const p = (a, b, n) => [O[0] + A[0] * a + B[0] * b + N[0] * n, O[1] + A[1] * a + B[1] * b + N[1] * n, O[2] + A[2] * a + B[2] * b + N[2] * n];
    const v = [p(a0, b0, n0), p(a1, b0, n0), p(a1, b1, n0), p(a0, b1, n0), p(a0, b0, n1), p(a1, b0, n1), p(a1, b1, n1), p(a0, b1, n1)];
    [[0, 1, 2, 3], [5, 4, 7, 6], [4, 0, 3, 7], [1, 5, 6, 2], [3, 2, 6, 7], [4, 5, 1, 0]].forEach((f) => this.quad(buf, v[f[0]], v[f[1]], v[f[2]], v[f[3]], col));
  }
  // armour plating over a flat face: a dark backing, raised plates with seams between them, rows of lit ports, small fittings
  panels(buf, gbuf, rnd, O, A, B, N, la, lb, ca, cb, col, o) {
    o = Object.assign({}, o || {}, { win: 0, fit: 0 }); // Hand armour carries no ports and no loose fittings: everything on a hull has a job and is placed by hand
    if (this._hand && !this._rivet) { // Hand craft is precision: few big plates, each milled with a stepped edge, a fine shadow gap between them. No rivets, no brick courses
      this.obox(buf, O, A, B, N, 0, la, 0, lb, 0, 0.012, this.shade(col, 0.26));
      const na = Math.max(1, Math.round(la / (ca * 1.7))), nb = Math.max(1, Math.round(lb / (cb * 1.9))), da = la / na, db = lb / nb, g = Math.min(0.035, 0.07 * Math.min(da, db)), st = Math.min(0.07, 0.13 * Math.min(da, db));
      for (let j = 0; j < nb; j++) for (let i = 0; i < na; i++) { const a0 = i * da, a1 = (i + 1) * da, b0 = j * db, b1 = (j + 1) * db, c = this.shade(col, 0.97 + rnd() * 0.06);
        if (o.skip && o.skip(a0, a1, b0, b1)) continue;
        this.obox(buf, O, A, B, N, a0 + g, a1 - g, b0 + g, b1 - g, 0, 0.045, this.shade(c, 0.86)); this.obox(buf, O, A, B, N, a0 + g + st, a1 - g - st, b0 + g + st, b1 - g - st, 0.04, 0.075, c); }
      return; }
    const WIN = this.lin('#e4ecff');
    this.obox(buf, O, A, B, N, 0, la, 0, lb, 0, 0.012, this.shade(col, 0.3));
    const na = Math.max(1, Math.round(la / ca)), nb = Math.max(1, Math.round(lb / cb)), da = la / na, db = lb / nb, g = 0.03;
    for (let j = 0; j < nb; j++) for (let i = 0; i < na; i++) {
      const w = i < na - 1 && rnd() < 0.22 ? 2 : 1;
      const a0 = i * da, a1 = (i + w) * da, b0 = j * db, b1 = (j + 1) * db; i += w - 1;
      const t = o.course ? 0.03 + ((j + (i % 2)) % 2) * 0.035 + rnd() * 0.01 : 0.03 + rnd() * 0.05, c = this.shade(col, o.calm ? 0.93 + rnd() * 0.1 : 0.84 + rnd() * 0.28), r = rnd(), r2 = rnd(), r3 = rnd();
      if (o.skip && o.skip(a0, a1, b0, b1)) continue;
      this.obox(buf, O, A, B, N, a0 + g, a1 - g, b0 + g, b1 - g, 0, t, c);
      const am = (a0 + a1) / 2, bm = (b0 + b1) / 2;
      if (o.riv) { // rivet lines along both long edges of the plate
        const pr = (a, b) => [O[0] + A[0] * a + B[0] * b + N[0] * (t + 0.005), O[1] + A[1] * a + B[1] * b + N[1] * (t + 0.005), O[2] + A[2] * a + B[2] * b + N[2] * (t + 0.005)], rc = this.shade(c, 1.45);
        for (let a = a0 + g + 0.05; a < a1 - g - 0.06; a += 0.15) [b0 + g + 0.025, b1 - g - 0.05].forEach((b) => this.quad(buf, pr(a, b), pr(a + 0.028, b), pr(a + 0.028, b + 0.028), pr(a, b + 0.028), rc));
      }
      if (r < (o.win || 0)) {
        const nl = Math.floor((a1 - a0 - 0.3) / 0.12), b = b0 + (0.25 + r2 * 0.5) * (b1 - b0), pt = (a, bb) => [O[0] + A[0] * a + B[0] * bb + N[0] * (t + 0.004), O[1] + A[1] * a + B[1] * bb + N[1] * (t + 0.004), O[2] + A[2] * a + B[2] * bb + N[2] * (t + 0.004)];
        for (let k = 0; k < nl; k++) { if ((k * 7 + Math.floor(r3 * 11)) % 5 === 0) continue; const a = a0 + 0.15 + k * 0.12; this.quad(gbuf, pt(a, b), pt(a + 0.06, b), pt(a + 0.06, b + 0.035), pt(a, b + 0.035), WIN); }
      } else if (r < (o.win || 0) + (o.fit || 0)) {
        const fa = Math.min(0.5, (a1 - a0) * 0.3), fb = Math.min(0.3, (b1 - b0) * 0.3);
        if (r2 < 0.5) { this.obox(buf, O, A, B, N, am - fa, am + fa, bm - fb, bm + fb, t, t + 0.05, this.shade(col, 1.18)); this.obox(buf, O, A, B, N, am - fa * 0.5, am + fa * 0.5, bm - fb * 0.5, bm + fb * 0.5, t + 0.05, t + 0.09, this.shade(col, 0.6)); }
        else for (let k = -1; k <= 1; k++) this.obox(buf, O, A, B, N, am - fa, am + fa, bm + k * fb * 0.7 - fb * 0.2, bm + k * fb * 0.7 + fb * 0.2, t, t + 0.025, this.shade(col, 0.38));
      }
    }
  }
  // heavy turret: pedestal, housing, cap, mantlet and n barrels with muzzles; ax = barrel axis, sg = its direction
  turret(buf, x, y, z, ax, sg, k, n, col, up, bf) { // the heavy gun, twin or triple, at the size the hulls always used (housing 1.45 k or 1.92 k across)
    this.mountGun(buf, null, n === 3 ? 'triple' : 'twin', x, y, z, ax, sg, 0.146 * k, col, up);
  }
  // engine: body with collars and ribs, flared bell, lit throat, centre plug
  engine(solid, glow, x0, y, z, r, len, ENG, JET) {
    const n = r > 1.2 ? 24 : r > 0.6 ? 16 : 12, x1 = x0 - len, cw = Math.min(0.28, len * 0.06);
    this.cylX(solid, x0, x1, y, z, r, r, n, ENG, this.shade(ENG, 0.8), null); // closed at the hull end: an engine that stands clear of its transom must never be a see-through tube
    for (let i = 0; i < 3; i++) {
      const xc = x0 - len * (0.2 + 0.27 * i), c = this.shade(ENG, i % 2 ? 0.7 : 1.45);
      this.cylX(solid, xc + cw * 1.7, xc + cw, y, z, r, r * 1.08, n, c, null, null);
      this.cylX(solid, xc + cw, xc - cw, y, z, r * 1.08, r * 1.08, n, c, null, null);
      this.cylX(solid, xc - cw, xc - cw * 1.7, y, z, r * 1.08, r, n, c, null, null);
    }
    const m = r > 1.2 ? 12 : 8, rs = Math.max(0.06, r * 0.08);
    for (let i = 0; i < m; i++) { const a = ((i + 0.5) / m) * Math.PI * 2; this.box(solid, x0 - len * 0.47, y + Math.sin(a) * r * 1.05, z + Math.cos(a) * r * 1.05, len * 0.9, rs, rs, this.shade(ENG, 1.2)); }
    const d = Math.min(0.7 * r, len * 0.5), xr = x1 - 0.22 * r;
    this.cylX(solid, x1, xr, y, z, r, r * 1.1, n, this.shade(ENG, 0.7), null, null);
    const DEEP = this.lin('#b9c6dc');
    this.cylX(glow, xr, x1 + d * 0.5, y, z, r * 1.05, r * 0.8, n, this.shade(DEEP, 0.3), null, null);
    this.cylX(glow, x1 + d * 0.5, x1 + d, y, z, r * 0.8, r * 0.5, n, this.shade(DEEP, 0.8), null, null);
    this.cylX(glow, x1 + d, x1 + d, y, z, r * 0.5, r * 0.5, n, JET, JET, null);
    this.cylX(solid, x1 + d * 0.5 + 0.02, x1 + d * 0.5 - 0.02, y, z, r * 0.79, r * 0.79, n, this.shade(ENG, 0.5), null, null);
    this.cylX(solid, x1 + d - 0.01, x1 - 0.02 * r, y, z, r * 0.2, r * 0.07, 8, this.shade(ENG, 0.4), null, this.shade(ENG, 0.4));
  }
  // structure between the engines on the stern block: boxes that keep clear of every nozzle
  engineBlock(solid, glow, rnd, xf, hy, hz, engines, GRB, WARM, cut) {
    if (this._hand) return; // random boxes between the engines are banned on Hand hulls: each stern is designed by hand or left clean
    for (let i = 0; i < 260; i++) {
      const y = (rnd() * 2 - 1) * hy, z = (rnd() * 2 - 1) * hz, sy = 0.15 + rnd() * 0.5, sz = 0.15 + rnd() * 0.5, d = 0.1 + rnd() * 0.45, lit = rnd();
      if (engines.some((e) => Math.hypot(y - e[1], z - e[0]) < e[2] * 1.12 + Math.max(sy, sz) * 0.75) || (cut && Math.abs(y) + Math.abs(z) > hy + hz - cut)) continue;
      this.box(solid, xf - d / 2, y, z, d, sy, sz, this.shade(GRB, 0.7 + rnd() * 0.7));
      if (lit < 0.12) this.box(glow, xf - d - 0.01, y, z, 0.02, 0.04, 0.1, WARM);
    }
  }
  // the open band on one flank: frames at the outer edge, pipe runs along the core, small machinery, a line of work lights
  bandDetail(solid, glow, rnd, o) {
    const WIN = this.lin('#e4ecff');
    for (let x = o.x0 + o.step / 2; x < o.x1; x += o.step / 2) {
      if (o.skip(x)) continue;
      this.box(solid, x, 0, o.side * (o.w - 0.13), 0.16, 2 * o.G, 0.16, this.shade(o.GRB, 1.2));
      this.box(solid, x, o.G - 0.08, o.side * (o.ci + o.w) / 2, 0.1, 0.1, o.w - o.ci, this.shade(o.GRB, 0.95));
      this.box(solid, x, -o.G + 0.08, o.side * (o.ci + o.w) / 2, 0.1, 0.1, o.w - o.ci, this.shade(o.GRB, 0.95));
    }
    [-0.66, -0.34, 0.22, 0.58].forEach((f) => {
      let x = o.x0 + 0.3;
      while (x < o.x1 - 0.5) {
        const len = 1.2 + rnd() * 4.5, th = 0.06 + rnd() * 0.07, keep = rnd() < 0.78, dz = 0.05 + rnd() * 0.1, sh = 0.7 + rnd() * 0.7;
        const xe = Math.min(o.x1 - 0.3, x + len);
        if (keep && !o.skip(x) && !o.skip(xe) && !o.skip((x + xe) / 2)) this.box(solid, (x + xe) / 2, f * o.G, o.side * (o.ci + dz), xe - x, th, 0.1, this.shade(o.GRB, sh));
        x = xe + 0.15;
      }
    });
    const nb = Math.round((o.x1 - o.x0) * 2.2);
    for (let i = 0; i < nb; i++) {
      const x = o.x0 + 0.4 + rnd() * (o.x1 - o.x0 - 0.8), sx = 0.12 + rnd() * 0.4, sy = 0.1 + rnd() * 0.35, d = 0.08 + rnd() * 0.3, y = (rnd() * 2 - 1) * (o.G - sy / 2 - 0.05), sh = 0.75 + rnd() * 0.7, lit = rnd();
      if (o.skip(x)) continue;
      this.box(solid, x, y, o.side * (o.ci + d / 2), sx, sy, d, this.shade(o.GRB, sh));
      if (lit < 0.14) this.box(glow, x, y, o.side * (o.ci + d + 0.01), sx * 0.5, 0.035, 0.02, lit < 0.07 ? o.WARM : WIN);
    }
    for (let x = o.x0 + 0.4; x < o.x1 - 0.3; x += 0.55) if (!o.skip(x)) this.box(glow, x, o.G - 0.2, o.side * (o.ci + 0.02), 0.07, 0.035, 0.02, WIN);
  }
  // a lit hangar deck in the band: overhead gantry, deck stripes and parked craft on the sill
  hangarDetail(solid, glow, rnd, xc, len, ci, G, side, GRB, WARM) {
    this.box(solid, xc, G * 0.42, side * (ci + 0.1), len, 0.07, 0.12, this.shade(GRB, 1.0));
    this.box(solid, xc, -G * 0.2, side * (ci + 0.07), len, 0.03, 0.05, this.shade(GRB, 0.8));
    const n = Math.round(len / 0.45);
    for (let i = 0; i < n; i++) {
      const x = xc - len / 2 + (i + 0.5) * (len / n), r = rnd();
      this.box(solid, x, G * 0.42 - 0.12, side * (ci + 0.1), 0.05, 0.2, 0.05, this.shade(GRB, 1.3));
      if (r < 0.6) { this.box(solid, x, -G + 0.16, side * (ci + 0.3), 0.2, 0.06, 0.16, this.lin('#aeb4bd')); this.box(solid, x + 0.03, -G + 0.2, side * (ci + 0.3), 0.08, 0.05, 0.3, this.lin('#8b919b')); }
      this.box(glow, x, -G + 0.125, side * (ci + 0.56), 0.12, 0.012, 0.03, WARM);
    }
  }

  // command tower dressing: slit windows on every face, buttresses, sensor blocks and two short masts
  towerDetail(buf, gbuf, rnd, x, y, z, sx, sy, sz, x2, z2, sx2, sy2, sz2, col, WARM) {
    if (this._hand) { // a Hand citadel: one slit band under a brow round the conning level, one forward slit on the base, a flush sensor grid for a roof. No ports, no masts
      const CER = this.lin('#101215'), FRM = this.lin('#30343a'), yb = y + sy + sy2 * 0.6, xf = x2 + sx2 / 2, BR = this.shade(col, 0.7);
      this.box(buf, xf + 0.012, yb, z2, 0.03, sy2 * 0.22, sz2 * 0.86, CER); this.box(gbuf, xf + 0.03, yb, z2, 0.008, sy2 * 0.07, sz2 * 0.78, WARM); this.box(buf, xf + 0.03, yb + sy2 * 0.17, z2, 0.1, sy2 * 0.08, sz2 * 0.96, BR);
      [-1, 1].forEach((q) => { this.box(buf, x2 + sx2 * 0.15, yb, z2 + q * (sz2 / 2 + 0.012), sx2 * 0.6, sy2 * 0.22, 0.03, CER); this.box(gbuf, x2 + sx2 * 0.15, yb, z2 + q * (sz2 / 2 + 0.03), sx2 * 0.52, sy2 * 0.07, 0.008, WARM); this.box(buf, x2 + sx2 * 0.15, yb + sy2 * 0.17, z2 + q * (sz2 / 2 + 0.03), sx2 * 0.66, sy2 * 0.08, 0.1, BR);
        for (let i = 0; i < 4; i++) this.box(buf, x2 - sx2 * 0.22 - i * sx2 * 0.06, y + sy + sy2 * 0.45, z2 + q * (sz2 / 2 + 0.012), sx2 * 0.03, sy2 * 0.5, 0.03, FRM); });
      const xl = x + sx / 2, yl = y + sy * 0.62; this.box(buf, xl + 0.012, yl, z, 0.03, sy * 0.14, sz * 0.8, CER); this.box(gbuf, xl + 0.03, yl, z, 0.008, sy * 0.045, sz * 0.72, WARM); this.box(buf, xl + 0.03, yl + sy * 0.11, z, 0.1, sy * 0.05, sz * 0.9, BR);
      const yt = y + sy + sy2; this.box(buf, x2 - sx2 * 0.1, yt + 0.015, z2, sx2 * 0.56, 0.03, sz2 * 0.62, FRM); for (let i = 0; i < 3; i++) [-1, 1].forEach((d) => this.box(buf, x2 - sx2 * 0.28 + i * sx2 * 0.18, yt + 0.036, z2 + d * sz2 * 0.14, sx2 * 0.15, 0.014, sz2 * 0.24, this.shade(col, 0.75)));
      return; }
    const WIN = this.lin('#e4ecff');
    [-1, 1].forEach((s) => {
      for (let i = 0; i < Math.floor(sx / 0.3); i++) if (i % 4 !== 3) this.box(gbuf, x - sx / 2 + 0.2 + i * 0.3, y + sy * 0.62, z + s * (sz / 2 + 0.01), 0.16, 0.04, 0.02, WIN);
      for (let i = 0; i < 5; i++) this.box(buf, x - sx / 2 + sx * (i + 0.5) / 5, y + sy * 0.25, z + s * (sz / 2 + 0.05), sx * 0.12, sy * 0.5, 0.1, this.shade(col, 0.7));
      for (let i = 0; i < Math.floor(sx2 / 0.3); i++) this.box(gbuf, x2 - sx2 / 2 + 0.2 + i * 0.3, y + sy + sy2 * 0.5, z2 + s * (sz2 / 2 + 0.01), 0.16, 0.04, 0.02, WIN);
    });
    this.box(buf, x, y + sy + 0.02, z, sx * 0.96, 0.04, sz * 0.96, this.shade(col, 0.6));
    this.box(buf, x + sx * 0.3, y + sy + 0.1, z - sz * 0.2, 0.5, 0.16, 0.4, this.shade(col, 1.15));
    this.box(buf, x + sx * 0.38, y + sy + 0.07, z + sz * 0.25, 0.3, 0.1, 0.3, this.shade(col, 0.7));
    this.box(buf, x - sx * 0.4, y + sy + 0.09, z, 0.35, 0.14, sz * 0.6, this.shade(col, 0.75));
    this.box(buf, x2, y + sy + sy2 + 0.03, z2, sx2 * 0.7, 0.06, sz2 * 0.7, this.shade(col, 0.7));
    this.box(buf, x2 - sx2 * 0.3, y + sy + sy2 + 0.3, z2 + sz2 * 0.25, 0.04, 0.6, 0.04, this.shade(col, 1.3));
    this.box(buf, x2 + sx2 * 0.25, y + sy + sy2 + 0.2, z2 - sz2 * 0.25, 0.04, 0.4, 0.04, this.shade(col, 1.3));
    this.box(gbuf, x2 - sx2 * 0.3, y + sy + sy2 + 0.62, z2 + sz2 * 0.25, 0.05, 0.05, 0.05, this.lin('#ff5a4a'));
  }

  // ---------- the Hand kit: the justified parts every Hand hull shares (first worked out on the Edict) ----------
  // a thruster bell built along +x with a real hollow mouth, then turned to fire along any axis
  // manoeuvring thruster: the bell is sunk in an armoured housing, so all that shows is a flat face with the hollow mouth flush in it (Paul 2026-12-10: no trumpets). bare = no housing, for a bell already inside a block
  noz(buf, x, y, z, ax, sg, r, len, bare, rect) { const t = { p: [], c: [] }, NZ = this.lin('#5d626b'), DK = this.lin('#23272e'), hs = r * 1.16, R = rect || [-hs, hs, -hs, hs]; // rect = the housing's face as [y0, y1, z0, z1] round the bell's axis, to fill a gap or continue a block
    if (!bare) { const A = [0, len - 0.004], q = (a, b, c) => [a, b, c]; // housing: four walls and a face frame round the mouth, built in bell space (bell along +x)
      const wall = (y0, y1, z0, z1, c) => { const P = [[A[0], y0, z0], [A[1], y0, z0], [A[1], y1, z1], [A[0], y1, z1]]; this.quad(t, P[0], P[1], P[2], P[3], c); };
      wall(R[0], R[0], R[2], R[3], this.shade(NZ, 0.75)); wall(R[1], R[1], R[3], R[2], this.shade(NZ, 1.15)); wall(R[0], R[1], R[2], R[2], this.shade(NZ, 0.9)); wall(R[1], R[0], R[3], R[3], this.shade(NZ, 1.0));
      const n = 12, F = this.shade(NZ, 1.05), sq = (a) => { const c = Math.cos(a), sn = Math.sin(a), ty = c > 1e-6 ? R[1] / c : c < -1e-6 ? R[0] / c : 1e9, tz = sn > 1e-6 ? R[3] / sn : sn < -1e-6 ? R[2] / sn : 1e9, m = Math.min(ty, tz); return [A[1], c * m, sn * m]; };
      const cors = [[R[1], R[3]], [R[0], R[3]], [R[0], R[2]], [R[1], R[2]]].map((q) => Math.atan2(q[1], q[0])).map((a) => (a < 0 ? a + 6.2832 : a)), angs = Array.from({ length: n * 2 }, (_, i) => i / (n * 2) * 6.2832).concat(cors).sort((p, q) => p - q);
      for (let i = 0; i < angs.length; i++) { const a = angs[i], b = i + 1 < angs.length ? angs[i + 1] : 6.2832, ri = r * 1.0; this.quad(t, [A[1], Math.cos(a) * ri, Math.sin(a) * ri], sq(a), sq(b), [A[1], Math.cos(b) * ri, Math.sin(b) * ri], F); } }
    this.cylX(t, len, len * 0.25, 0, 0, r * 0.95, r * 0.36, 12, this.shade(DK, 1.5), null, this.shade(DK, 0.3)); this.cylX(t, len - 0.05 * r / 0.5, len + 0.006, 0, 0, r * 1.05, r * 1.05, 12, this.shade(NZ, 1.3), null, null);
    if (bare) { this.cylX(t, 0, len * 0.3, 0, 0, r * 0.42, r * 0.42, 10, this.shade(NZ, 0.8), this.shade(NZ, 0.6), null); this.cylX(t, len * 0.3, len, 0, 0, r * 0.45, r, 12, NZ, null, null); }
    for (let i = 0; i < t.p.length; i += 3) { const a = t.p[i], b = t.p[i + 1], c = t.p[i + 2]; let px, py, pz;
      if (ax === 'x') { px = sg * a; py = b; pz = sg * c; } else if (ax === 'z') { px = -sg * c; py = b; pz = sg * a; } else { px = -sg * b; py = sg * a; pz = c; }
      buf.p.push(x + px, y + py, z + pz); } for (let i = 0; i < t.c.length; i++) buf.c.push(t.c[i]); }
  // vertical thruster pair for pitch and roll: scorch plate, armoured coaming, two bells. k = size (1 on the Edict); dir = +1 on a roof, -1 under a hull; al = 'x' or 'z', the line the two bells stand on
  vthr(buf, x, y, z, dir, k, col, al) { if (this._hand) k *= 0.55; const B = (bx, by, bz, sx, sy, sz, c) => (al === 'z' ? this.box(buf, x + bz, y + dir * by, z + bx, sz, sy, sx, c) : this.box(buf, x + bx, y + dir * by, z + bz, sx, sy, sz, c));
    B(0, 0.03 * k, 0, 2.4 * k, 0.06 * k, 1.25 * k, this.shade(col, 0.48)); B(0, 0.14 * k, 0, 1.8 * k, 0.22 * k, 1.0 * k, this.shade(col, 0.8));
    [1, -1].forEach((q) => { B(q * 0.94 * k, 0.2 * k, 0, 0.1 * k, 0.34 * k, 1.1 * k, this.shade(col, 1.2)); this.noz(buf, x + (al === 'z' ? 0 : q * 0.42 * k), y + dir * 0.12 * k, z + (al === 'z' ? q * 0.42 * k : 0), 'y', dir, 0.3 * k, 0.26 * k); }); }
  // side thruster blister for hulls with no trench: bolted on the armour, never cut into it. Thrust block, n bells firing out along z, scorch plate round them
  wthr(buf, x, y, z, side, k, n, col) { if (this._hand) k *= 0.55; const HAZ = this.lin('#c9a227'), w = (n * 1.24 + 0.2) * k;
    this.box(buf, x, y, z + side * 0.02 * k, w + 0.5 * k, 1.9 * k, 0.04 * k, this.shade(col, 0.5)); this.box(buf, x, y, z + side * 0.14 * k, w, 1.5 * k, 0.24 * k, this.shade(col, 1.25));
        for (let i = 0; i < n; i++) this.noz(buf, x + (i - (n - 1) / 2) * 1.24 * k, y, z + side * 0.2 * k, 'z', side, 0.53 * k, 0.4 * k);
    [-1, 1].forEach((q) => this.box(buf, x + q * (w / 2 + 0.16 * k), y, z + side * 0.05 * k, 0.06 * k, 1.5 * k, 0.04 * k, HAZ)); }
  // braking (or any fore-and-aft) thrusters: n bells stacked on a bracket, firing along x
  bthr(buf, x, y, z, sg, k, n, col, al) { const f = x - sg * 0.6 * k, DK = this.lin('#23272e'); if (this._hand) { k *= 0.55; x = f + sg * 0.6 * k; } // f = the hull face. The bell is sunk in the hull: only a low armoured collar (0.22k) stands proud, mouth flush with it
    for (let i = 0; i < n; i++) { const o = (i - (n - 1) / 2) * 0.86 * k, yy = al === 'z' ? y : y + o, zz = al === 'z' ? z + o : z;
      this.box(buf, f + sg * 0.015, yy, zz, 0.03, 0.74 * k, 0.74 * k, this.shade(DK, 0.8)); this.noz(buf, f - sg * 0.28 * k, yy, zz, 'x', sg, 0.36 * k, 0.5 * k); } }
  // a duct on a deck between two points (shell feed trunk or power main); runs along x first, then along z
  duct(buf, x0, z0, x1, z1, y, dir, w, h, col) { if (Math.abs(x1 - x0) > 0.001) this.box(buf, (x0 + x1) / 2, y + dir * h / 2, z0, Math.abs(x1 - x0) + w, h, w, col); if (Math.abs(z1 - z0) > 0.001) this.box(buf, x1, y + dir * h / 2, (z0 + z1) / 2, w, h, Math.abs(z1 - z0) + w, col); }
  // fire-control director: pad, post, armoured head with a dark sensor grid on the face it looks out of (ax 'x' or 'z', sg its direction)
  director(buf, x, y, z, dir, ax, sg, k, col) { const TUR = this.lin('#7f858e'), DK = this.lin('#23272e'), B = (bx, by, bz, sx, sy, sz, c) => this.box(buf, x + bx, y + dir * by, z + bz, sx, sy, sz, c);
    B(0, 0.08 * k, 0, 0.5 * k, 0.16 * k, 0.5 * k, this.shade(col, 0.7)); B(0, 0.3 * k, 0, 0.14 * k, 0.3 * k, 0.14 * k, this.shade(TUR, 0.95));
    if (ax === 'x') { B(0, 0.56 * k, 0, 0.36 * k, 0.24 * k, 0.8 * k, this.shade(TUR, 0.9)); B(sg * 0.185 * k, 0.56 * k, 0, 0.02 * k, 0.16 * k, 0.66 * k, this.shade(DK, 0.9)); }
    else { B(0, 0.56 * k, 0, 0.8 * k, 0.24 * k, 0.36 * k, this.shade(TUR, 0.9)); B(0, 0.56 * k, sg * 0.185 * k, 0.66 * k, 0.16 * k, 0.02 * k, this.shade(DK, 0.9)); } }
  // ring frames showing through the armour: a strake across a deck from z0 to z1 (both sides) and, if yw1 > yw0, a rib down the wall at zw with a formation light. keel = thicker strakes with yard keel blocks
  frames(buf, gbuf, xs, y, z0, z1, dir, col, o) { o = o || {}; const k = o.k || 1, sk = (o.keel ? 0.14 : 0.06) * k, COLD = this.lin('#e4ecff');
    xs.forEach((x) => [1, -1].forEach((side) => { if (o.skip && o.skip(x, side)) return;
      if (z1 > z0) { this.box(buf, x, y + dir * sk / 2, side * (z0 + z1) / 2, 0.16 * k, sk, z1 - z0, this.shade(col, 1.28)); if (o.keel) [0.25, 0.75].forEach((q) => this.box(buf, x, y + dir * (sk + 0.03 * k), side * (z0 + (z1 - z0) * q), 0.5 * k, 0.06 * k, 0.5 * k, this.shade(col, 0.8))); }
      if (o.zw !== undefined) { this.box(buf, x, dir * (o.yw0 + o.yw1) / 2, side * (o.zw + 0.03 * k), 0.16 * k, o.yw1 - o.yw0, 0.06 * k, this.shade(o.wcol || col, 1.22)); if (gbuf) this.box(gbuf, x, dir * (o.yw1 - 0.14 * k), side * (o.zw + 0.065 * k), 0.07 * k, 0.05 * k, 0.012, this.shade(COLD, 0.85)); } })); }
  // one trench bay with ONE job, built at Edict size about the origin (core wall at z 0, open side +z, gap y -0.9..0.9, bay 3.33 long, trench 0.98 deep), then set in place and scaled.
  // jobs: frame (the tie frame at a segment joint), gun (backing plate, shell hoists, blast fences: the caller mounts the gun), dock, tank, boats, fly, rad, hangar (recess 1.5 deep behind the wall), thr (side thrusters), main (coolant main)
  bay(solid, glow, job, x, zw, side, sx, sy, sz) { const S = { p: [], c: [] }, Gw = { p: [], c: [] }, G = 0.9, segL = 10 / 3, DP = 0.98, ze = DP, zm = DP / 2, HD = 1.5, BL = segL - 0.4;
    const CAR = this.lin('#54585f'), CORE = this.lin('#23272e'), GRB = this.lin('#444a55'), WARM = this.lin('#ffd9a0'), PIPE = this.lin('#7d838c'), HAZ = this.lin('#c9a227'), PALE = this.lin('#9ba1aa'), COLD = this.lin('#e4ecff');
    const SB = (bx, by, bz, a, b, c, col) => this.box(S, bx, by, bz, a, b, c, col), GB = (bx, by, bz, a, b, c, col) => this.box(Gw, bx, by, bz, a, b, c, col);
    if (job === 'frame') { SB(0, 0, ze - 0.16, 0.36, 2 * G, 0.32, this.shade(CAR, 1.15)); SB(0, 0, 0.1, 0.3, 2 * G, 0.2, this.shade(GRB, 1.3));
      [1, -1].forEach((u) => { SB(0, u * (G - 0.13), zm, 0.3, 0.26, DP, this.shade(GRB, 1.2)); SB(0, u * (G - 0.36), ze - 0.42, 0.22, 0.2, 0.24, GRB); SB(0, u * (G - 0.36), 0.3, 0.22, 0.2, 0.24, GRB); }); }
    if (job === 'main') [0.14, 0.26, 0.38].forEach((y, i) => SB(0, -G + y, 0.07, segL, 0.07, 0.07, this.shade(PIPE, 0.8 + i * 0.12)));
    if (job === 'gun') { SB(0, 0, 0.04, BL, 2 * G - 0.3, 0.08, this.shade(CAR, 1.25)); for (let q = -1; q <= 1; q += 2) for (let y = -0.6; y <= 0.61; y += 0.3) SB(q * (BL / 2 - 0.12), y, 0.09, 0.07, 0.07, 0.04, this.shade(CAR, 0.6));
      [1, -1].forEach((q) => { SB(q * 0.95, -G / 2 - 0.05, 0.2, 0.34, G - 0.1, 0.3, this.shade(GRB, 1.35)); for (let y = -0.75; y < -0.1; y += 0.2) SB(q * 0.95, y, 0.21, 0.38, 0.04, 0.32, this.shade(GRB, 0.8));
        SB(q * (segL / 2 - 0.32), 0, ze - 0.3, 0.1, 2 * G - 0.5, 0.6, this.shade(CAR, 1.3)); SB(q * (segL / 2 - 0.32), 0, ze - 0.005, 0.12, 2 * G - 0.5, 0.03, HAZ); }); }
    if (job === 'dock') { SB(0, -0.1, 0.04, 1.9, 1.3, 0.08, this.shade(GRB, 1.5)); [-0.46, 0.46].forEach((q) => SB(q, -0.1, 0.09, 0.86, 1.14, 0.04, this.shade(CORE, 1.6))); SB(0, -0.1, 0.1, 0.05, 1.14, 0.05, this.shade(GRB, 1.6));
      for (let q = 0; q < 8; q++) SB(-0.84 + q * 0.24, -0.78, 0.1, 0.12, 0.08, 0.06, q % 2 ? this.shade(CORE, 1.4) : HAZ);
      [-1.25, 1.25].forEach((q) => { SB(q, -0.35, zm - 0.05, 0.14, 0.14, DP - 0.3, this.shade(GRB, 1.4)); SB(q, -0.35, ze - 0.22, 0.3, 0.3, 0.24, this.shade(CAR, 1.3)); GB(q, -0.35, ze - 0.09, 0.12, 0.12, 0.02, COLD); });
      [0.55, 0.3].forEach((y) => [-0.6, 0, 0.6].forEach((q) => GB(q, y + 0.2, 0.09, 0.3, 0.03, 0.02, this.shade(COLD, 0.8)))); }
    if (job === 'tank') { [0.38, -0.3].forEach((y) => [-1.0, 0, 1.0].forEach((q) => { this.cylX(S, q + 0.42, q - 0.42, y, 0.42, 0.27, 0.27, 10, PALE, this.shade(PALE, 0.7), this.shade(PALE, 0.7));
        [0.26, -0.26].forEach((d) => this.cylX(S, q + d + 0.04, q + d - 0.04, y, 0.42, 0.3, 0.3, 10, this.shade(GRB, 0.9), null, null)); SB(q, y - 0.3, 0.3, 0.6, 0.08, 0.6, this.shade(GRB, 1.3)); SB(q, y, 0.1, 0.1, 0.1, 0.2, PIPE); }));
      SB(0, 0.04, 0.74, BL - 0.3, 0.07, 0.07, PIPE); [-1.0, 0, 1.0].forEach((q) => SB(q, 0.04, 0.6, 0.06, 0.06, 0.3, PIPE)); }
    if (job === 'boats') { SB(0, 0.05, 0.06, BL - 0.2, 1.4, 0.12, this.shade(GRB, 1.4));
      [0.36, -0.28].forEach((y) => { for (let q = -2; q <= 2; q++) { const xx = q * 0.56; SB(xx, y, 0.22, 0.46, 0.5, 0.24, this.shade(GRB, 0.9)); SB(xx, y, 0.42, 0.34, 0.36, 0.36, PALE); SB(xx, y, 0.62, 0.22, 0.24, 0.08, this.shade(PALE, 0.8)); GB(xx, y + 0.1, 0.665, 0.12, 0.03, 0.02, COLD); } }); }
    if (job === 'fly') { SB(0, 0.28, 0.38, 2.2, 0.46, 0.7, this.shade(CAR, 1.3)); SB(0, 0.56, 0.36, 2.3, 0.1, 0.78, this.shade(CAR, 0.9)); GB(0, 0.3, 0.735, 2.0, 0.16, 0.02, COLD);
      [1, -1].forEach((q) => { GB(q * 1.105, 0.3, 0.4, 0.02, 0.16, 0.5, COLD); SB(q * 0.8, -0.1, 0.22, 0.12, 0.5, 0.4, this.shade(GRB, 1.3)); SB(q * 0.5, 0.75, 0.3, 0.04, 0.3, 0.04, PIPE); });
      for (let q = -3; q <= 3; q++) { SB(q * 0.3, -0.42, 0.12, 0.14, 0.14, 0.14, this.shade(GRB, 0.8)); GB(q * 0.3, -0.42, 0.2, 0.08, 0.08, 0.02, q % 2 ? WARM : COLD); } }
    if (job === 'rad') { SB(0, G - 0.3, 0.12, BL, 0.12, 0.16, PIPE); SB(0, -G + 0.3, 0.12, BL, 0.12, 0.16, PIPE); GB(0, 0, 0.03, BL - 0.2, 1.0, 0.02, this.shade(WARM, 0.22));
      for (let q = -4; q <= 4; q++) SB(q * 0.34, 0, 0.43, 0.07, 2 * G - 0.5, 0.78, this.shade(GRB, 0.75 + (q & 1) * 0.12)); }
    if (job === 'thr') { const tk = this._tk || 1, sm = tk < 1, bw = sm ? 2.1 : 2.5, bh = sm ? 0.72 : 1.5; SB(0, 0, 0.12, bw, bh, 0.24, this.shade(CAR, 1.25)); [-1, 0, 1].forEach((q) => SB(q * (bw / 2 - 0.06), 0, 0.3, 0.1, bh - 0.2, 0.36, this.shade(GRB, 1.4))); // _tk < 1 = a hull that carries a bank of four small bells instead of two big ones
      if (sm) [-0.72, -0.24, 0.24, 0.72].forEach((q) => this.noz(S, q, 0, 0.24, 'z', 1, 0.56 * tk, DP - 0.38));
      [-1, 1].forEach((q) => { if (!sm) this.noz(S, q * 0.62, 0, 0.24, 'z', 1, 0.56, DP - 0.38); SB(q * 0.62, G - 0.22, 0.2, 0.07, 0.07, 0.3, PALE); SB(q * (bw / 2 + 0.1), 0, ze - 0.03, 0.06, 2 * G - 0.3, 0.04, HAZ); });
      [1, -1].forEach((u) => SB(0, u * (G - 0.03), zm + 0.15, bw + 0.3, 0.06, DP - 0.3, this.shade(CORE, 0.6))); }
    if (job === 'hangar') { const zb = -HD, zi = zb / 2, HL = segL - 0.5;
      SB(0, -G + 0.05, (zb + ze) / 2, HL, 0.1, HD + DP, this.shade(GRB, 1.45));
      [-0.9, 0, 0.9].forEach((q) => { SB(q, -G + 0.105, (zb + ze) / 2 + 0.2, 0.05, 0.01, HD + DP - 0.6, PALE); for (let d = 0; d < 6; d++) GB(q, -G + 0.115, zb + 0.5 + d * 0.38, 0.09, 0.01, 0.07, WARM); });
      for (let q = 0; q < 12; q++) SB(-HL / 2 + 0.12 + q * (HL - 0.24) / 11, -G + 0.105, ze - 0.12, (HL - 0.24) / 22, 0.012, 0.2, HAZ);
      [-1.05, -0.35, 0.35, 1.05].forEach((q) => { SB(q, G - 0.1, zi + 0.2, 0.1, 0.12, HD - 0.2, this.shade(GRB, 1.6)); GB(q + 0.14, G - 0.05, zi, 0.05, 0.02, HD - 0.4, this.shade(WARM, 0.9)); });
      SB(0, 0, zb + 0.03, HL, 2 * G, 0.06, this.shade(GRB, 0.9)); [-0.95, 0, 0.95].forEach((q) => { SB(q, -0.25, zb + 0.08, 0.78, 1.2, 0.06, this.shade(CAR, 1.2)); SB(q, -0.25, zb + 0.12, 0.66, 1.08, 0.03, this.shade(CORE, 1.5)); SB(q, -0.25, zb + 0.14, 0.03, 1.08, 0.03, this.shade(CAR, 1.2)); });
      GB(0, 0.6, zb + 0.07, HL - 0.6, 0.07, 0.02, COLD);
      [1, -1].forEach((q) => { for (let y = -0.55; y <= 0.31; y += 0.28) SB(q * (HL / 2 - 0.12), y, zi, 0.2, 0.05, HD - 0.5, this.shade(GRB, 1.5)); SB(q * (HL / 2 - 0.04), -0.1, zi, 0.06, 1.2, HD - 0.4, this.shade(GRB, 1.1));
        SB(q * (segL / 2 - 0.55), 0, ze - 0.08, 0.62, 2 * G - 0.24, 0.12, this.shade(CAR, 1.2)); SB(q * (segL / 2 - 0.86), 0, ze - 0.08, 0.05, 2 * G - 0.24, 0.13, HAZ); });
      SB(0, G - 0.05, ze - 0.08, segL - 0.4, 0.08, 0.16, this.shade(GRB, 1.6)); SB(0, -G + 0.02, ze - 0.08, segL - 0.4, 0.05, 0.16, this.shade(GRB, 1.6)); }
    if (this._hand) for (let i = 0; i < S.c.length; i++) S.c[i] *= 0.11; // the trench is the black gap between the hulls (the Hand pass halves it again)
    [[S, solid], [Gw, glow]].forEach((q) => { const p = q[0].p; for (let i = 0; i < p.length; i += 3) q[1].p.push(x + sx * p[i], sy * p[i + 1], zw + side * sz * p[i + 2]); for (let i = 0; i < q[0].c.length; i++) q[1].c.push(q[0].c[i]); }); }
  // a real hangar tunnel through a bow (or any face looking along +x): the caller has already left the hole in the core. Mouth at xm, back wall at xb, half width tz, gap half height G, lip at x0 (the hull's bow face)
  tunnel(solid, glow, x0, xm, xb, tz, G, k) { const CAR = this.lin('#54585f'), CORE = this.lin('#23272e'), GRB = this.lin('#444a55'), WARM = this.lin('#ffd9a0'), HAZ = this.lin('#c9a227'), PALE = this.lin('#9ba1aa'), COLD = this.lin('#e4ecff');
    const SB = (x, y, z, sx, sy, sz, c) => this.box(solid, x, y, z, sx, sy, sz, c), GB = (x, y, z, sx, sy, sz, c) => this.box(glow, x, y, z, sx, sy, sz, c), TL = xm - xb, xc = (xm + xb) / 2;
    SB(x0 + 0.2 * k, G + 0.16 * k, 0, 0.5 * k, 0.32 * k, 2 * tz + 0.5 * k, this.shade(CAR, 1.25)); SB(x0 + 0.45 * k, -G - 0.16 * k, 0, 1.0 * k, 0.32 * k, 2 * tz + 0.5 * k, this.shade(CAR, 1.25));
    [1, -1].forEach((q) => { SB((x0 + xm) / 2 + 0.1 * k, 0, q * (tz + 0.13 * k), x0 - xm + 0.2 * k, 2 * G, 0.26 * k, this.shade(CAR, 1.15)); for (let y = -G + 0.2 * k; y <= G - 0.2 * k; y += 0.35 * k) SB(x0 + 0.21 * k, y, q * (tz + 0.13 * k), 0.02, 0.18 * k, 0.2 * k, HAZ); });
    SB(xm + 0.1 * k, G - 0.07 * k, 0, 0.16 * k, 0.14 * k, 2 * tz, this.shade(CAR, 1.3)); SB(xm + 0.1 * k, G - 0.15 * k, 0, 0.17 * k, 0.03 * k, 2 * tz, HAZ); SB(xm + 0.1 * k, -G + 0.13 * k, 0, 0.16 * k, 0.06 * k, 2 * tz, this.shade(CAR, 1.3));
    SB((x0 + 0.9 * k + xb) / 2, -G + 0.05 * k, 0, x0 + 0.9 * k - xb, 0.1 * k, 2 * tz, this.shade(GRB, 1.45));
    [-0.6, 0, 0.6].forEach((q) => { SB(xc + 0.5 * k, -G + 0.105 * k, q * tz, TL + k, 0.01, 0.05 * k, PALE); for (let d = 0; d * 0.5 * k < TL - 0.4 * k; d++) GB(xb + 0.4 * k + d * 0.5 * k, -G + 0.115 * k, q * tz, 0.07 * k, 0.012, 0.09 * k, WARM); });
    for (let q = 0; q < 14; q++) SB(x0 + 0.82 * k, -G + 0.105 * k, -tz * 0.92 + q * tz * 1.84 / 13, 0.1 * k, 0.012, tz * 0.07, q % 2 ? this.shade(CORE, 1.4) : HAZ);
    const nf = Math.max(2, Math.round(TL / (1.05 * k))); for (let n = 0; n < nf; n++) { const x = xm - 0.5 * k - n * (TL - 0.8 * k) / Math.max(1, nf - 1); SB(x, G - 0.11 * k, 0, 0.16 * k, 0.22 * k, 2 * tz, this.shade(GRB, 1.5)); [1, -1].forEach((q) => { SB(x, 0, q * (tz - 0.08 * k), 0.16 * k, 2 * G, 0.16 * k, this.shade(GRB, 1.4)); SB(x, G - 0.32 * k, q * (tz - 0.3 * k), 0.14 * k, 0.2 * k, 0.3 * k, this.shade(GRB, 1.1)); }); }
    [-0.65, -0.22, 0.22, 0.65].forEach((q) => { SB(xc, G - 0.28 * k, q * tz, TL - 0.2 * k, 0.12 * k, 0.12 * k, this.shade(GRB, 1.7)); GB(xc, G - 0.23 * k, q * tz + 0.16 * k, TL - 0.6 * k, 0.02, 0.05 * k, this.shade(WARM, 0.9)); });
    [1, -1].forEach((q) => { for (let y = -G + 0.35 * k; y <= G - 0.55 * k; y += 0.28 * k) SB(xc, y, q * (tz - 0.2 * k), TL - 0.6 * k, 0.05 * k, 0.3 * k, this.shade(GRB, 1.5)); SB(xc, -0.1 * k, q * (tz - 0.03 * k), TL - 0.4 * k, 2 * G - 0.6 * k, 0.05 * k, this.shade(GRB, 1.05)); });
    SB(xb + 0.03 * k, 0, 0, 0.06 * k, 2 * G, 2 * tz, this.shade(GRB, 0.9)); [-0.63, 0, 0.63].forEach((q) => { SB(xb + 0.08 * k, -0.25 * k, q * tz, 0.06 * k, 2 * G - 0.6 * k, tz * 0.52, this.shade(CAR, 1.2)); SB(xb + 0.12 * k, -0.25 * k, q * tz, 0.03 * k, 2 * G - 0.72 * k, tz * 0.46, this.shade(CORE, 1.5)); SB(xb + 0.14 * k, -0.25 * k, q * tz, 0.03 * k, 2 * G - 0.72 * k, 0.03 * k, this.shade(CAR, 1.2)); });
    GB(xb + 0.07 * k, G - 0.3 * k, 0, 0.02, 0.07 * k, 2 * tz - 0.8 * k, COLD); }

  // ---------- the Edict (draft 4: the Mandate's language at flagship size) ----------
  // Two armoured hulls with cut corners, split along both flanks by an open band; engines in a cluster.
  // Gun mounts: one per 30 firepower in each direction (look-dev reading of the Edict's stats, not a game rule).
  // Heavy 500/150/300/300 -> 17 front, 5 rear, 10 a side. Pulse 200/100/200/200 -> 7 front, 3 rear, 7 a side.
  buildEdict(lift) {
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, top = { p: [], c: [] }, topGlow = { p: [], c: [] };
    const rnd = this.rng(5000);
    const L = 60, HW = 7, HH = 3.2, CH = 1.1, G = 0.9, IN = 0.86, SEG = 18, SP = 3.6, LIPW = 0.45, LIPH = 0.55, K = 0.37; // 1 unit = 45 m; heavy turret housing 24 m square
    const CAR = this.lin('#54585f'), ROOF = this.lin('#676b72'), KEEL = this.lin('#474b52'), CORE = this.lin('#23272e'), GRB = this.lin('#444a55');
    const TUR = this.lin('#7f858e'), PUL = this.lin('#6b717b'), ENG = this.lin('#3f444d'), RED = this.lin('#a8443c'), WARM = this.lin('#ffd9a0'), JET = this.lin('#f4f7ff'), FACE = this.lin('#39414f');
    const X = (t) => L / 2 - t * L; // t = 0 at the bow (+x), 1 at the stern
    const sW = (t) => (t >= 0.08 ? 1 : 0.7 + 0.3 * (t / 0.08)); // bow corners cut at an angle
    const st = (t0, t1, extra) => { const a = [t0, t1].concat(extra || []); for (let i = 0; i <= SEG; i++) a.push(i / SEG); return a.filter((t) => t >= t0 && t <= t1).sort((p, q) => p - q).filter((t, i, arr) => i === 0 || t > arr[i - 1] + 0.0005); };
    const jit = []; for (let i = 0; i < 16; i++) jit.push(0.88 + rnd() * 0.2);
    const pj = (t) => jit[Math.floor(t * 9 + 0.001) % 16]; // armour panels two segments long
    const dy = lift ? 5 : 0;
    const run = (buf, tl, prof, col, cap) => this.loft(buf, tl.map(X), (i) => prof(tl[i]), (i, j) => col(tl[i], j), cap);
    const tAll = st(0, 1, [0.08]);
    const hull = (dir) => (t) => { const w = HW * sW(t); return [[dir * G, -w], [dir * (HH - CH), -w], [dir * HH, -(w - CH)], [dir * HH, w - CH], [dir * (HH - CH), w], [dir * G, w], [dir * G, -w]]; };
    run(top, tAll, hull(1), (t, j) => this.shade(j === 2 ? ROOF : CAR, pj(t) * [1.0, 1.12, 0.9, 1.12, 1.0, 0.45][j]), this.shade(CAR, 0.78));
    run(solid, tAll, hull(-1), (t, j) => this.shade(KEEL, pj(1 - t) * [1.0, 0.85, 0.7, 0.85, 1.0, 0.45][j]), this.shade(KEEL, 0.78));
    const HB = [[6 / 18 + 0.004, 7 / 18 - 0.004], [8 / 18 + 0.004, 9 / 18 - 0.004]], HD = 1.5, inH = (t) => HB.some((h) => t >= h[0] && t <= h[1]); // the two flank hangars are cut 68 m into the core
    const TB = 0.095, TZ = 2.3; // the bow hangar is a real tunnel: the core starts 225 m back between two side blocks, so the bay is the space between the two hulls
    const coreCol = (t) => this.shade(CORE, 0.9 + (Math.floor(t * SEG + 0.01) % 2) * 0.2);
    run(solid, st(TB, 0.975, HB.reduce((q, h) => q.concat([h[0] - 0.001, h[0], h[1], h[1] + 0.001]), [])), (t) => { const wi = HW * sW(t) * IN - (inH(t) ? HD : 0); return [[G, -wi], [G, wi], [-G, wi], [-G, -wi], [G, -wi]]; }, coreCol, this.shade(CORE, 1.1));
    run(solid, st(0.012, TB, [0.08]), (t) => { const wi = HW * sW(t) * IN; return [[G, TZ], [G, wi], [-G, wi], [-G, TZ], [G, TZ]]; }, coreCol, this.shade(CORE, 1.1));
    run(solid, st(0.012, TB, [0.08]), (t) => { const wi = HW * sW(t) * IN; return [[G, -wi], [G, -TZ], [-G, -TZ], [-G, -wi], [G, -wi]]; }, coreCol, this.shade(CORE, 1.1));
    // roof spine: a raised plate with a sloped lip all round, as on the Mandate
    run(top, st(0.07, 0.975, [0.08]), (t) => { const k = sW(t); return [[HH, -(SP + LIPW) * k], [HH + LIPH, -SP * k], [HH + LIPH, SP * k], [HH, (SP + LIPW) * k], [HH, -(SP + LIPW) * k]]; },
      (t, j) => this.shade(ROOF, pj(t + 0.03) * [0.5, 1.06, 0.5, 0.4][j]), this.shade(ROOF, 0.6));
    this.box(top, X(0.52), HH + LIPH + 0.09, 0, L * 0.86, 0.18, 0.3, this.shade(ROOF, 0.5));
    // the same spine under the hull: raised plate, sloped lip all round, centre strip
    run(solid, st(0.07, 0.975, [0.08]), (t) => { const k = sW(t); return [[-HH, (SP + LIPW) * k], [-HH - LIPH, SP * k], [-HH - LIPH, -SP * k], [-HH, -(SP + LIPW) * k], [-HH, (SP + LIPW) * k]]; },
      (t, j) => this.shade(KEEL, pj(1 - t + 0.03) * [0.5, 1.06, 0.5, 0.4][j] * 1.1), this.shade(KEEL, 0.6));
    this.box(solid, X(0.52), -HH - LIPH - 0.09, 0, L * 0.86, 0.18, 0.3, this.shade(KEEL, 0.55));
    // detail pass: plating, seams, lit ports and fittings on every armour face
    {
      const Q = Math.SQRT1_2, xa = X(0.995), la = X(0.08) - xa, bw0 = HW * 0.7, tl = Math.hypot(0.08 * L, HW * 0.3);
      [1, -1].forEach((dir) => {
        const buf = dir > 0 ? top : solid, gb = dir > 0 ? topGlow : glow, col = dir > 0 ? CAR : KEEL, inner = dir > 0 ? SP + LIPW : 0;
        [1, -1].forEach((side) => {
          this.panels(buf, gb, rnd, [xa, dir * G, side * HW], [1, 0, 0], [0, dir, 0], [0, 0, side], la, HH - CH - G, 1.667, 0.6, col, {});
          this.panels(buf, gb, rnd, [xa, dir * (HH - CH), side * HW], [1, 0, 0], [0, dir * Q, -side * Q], [0, dir * Q, side * Q], la, CH / Q, 3.333, 0.8, this.shade(col, dir > 0 ? 1.1 : 0.85), {});
          this.panels(buf, gb, rnd, [xa, dir * HH, side * (HW - CH)], [1, 0, 0], [0, 0, -side], [0, dir, 0], la, HW - CH - inner, 1.667, 0.95, dir > 0 ? ROOF : this.shade(KEEL, 0.72), {});
          this.panels(buf, gb, rnd, [X(0.08), dir * G, side * HW], [0.08 * L / tl, 0, -side * HW * 0.3 / tl], [0, dir, 0], [HW * 0.3 / tl, 0, side * 0.08 * L / tl], tl, HH - CH - G, 1.3, 0.6, col, {});
        });
        this.panels(buf, gb, rnd, [X(0.08), dir * HH, -(bw0 - CH)], [1, 0, 0], [0, 0, 1], [0, dir, 0], 0.08 * L, 2 * (bw0 - CH), 1.6, 0.95, dir > 0 ? ROOF : this.shade(KEEL, 0.72), {});
        this.panels(buf, gb, rnd, [X(0), dir * G, -bw0], [0, 0, 1], [0, dir, 0], [1, 0, 0], 2 * bw0, HH - CH - G, 1.2, 0.6, col, {});
      });
      this.panels(top, topGlow, rnd, [X(0.97), HH + LIPH, -(SP - 0.06)], [1, 0, 0], [0, 0, 1], [0, 1, 0], X(0.085) - X(0.97), 2 * SP - 0.12, 3.333, 1.18, ROOF, {});
      this.panels(solid, glow, rnd, [X(0.97), -HH - LIPH, SP - 0.06], [1, 0, 0], [0, 0, -1], [0, -1, 0], X(0.085) - X(0.97), 2 * SP - 0.12, 3.333, 1.18, this.shade(KEEL, 1.15), {});
    }

    const segL = L / SEG, CI = HW * IN;
    const heavy = (buf, x, y, z, ax, sg, k) => this.turret(buf, x, y, z, ax, sg, k, 3, TUR); // the Edict carries the triple mount, 32 m wide
    const KH = K * 1.5, FH = 0.146 * KH; // guns: 14 heavy and 5 pulse, counted from the ship's total firepower. Quads at the bow, triangles on the roof shelf and on wall brackets in the trench, twins aft
    const hv = (buf, kind, x, y, z, ax, sg, f) => this.mountGun(buf, null, kind, x, y, z, ax, sg, f || FH, TUR);
    // a thruster bell built along +x, then turned to fire along any axis: neck, cone, rim, dark throat
    const noz = (buf, x, y, z, ax, sg, r, len) => this.noz(buf, x, y, z, ax, sg, r, len);
    // ===== ROOF AND UNDERSIDE. The hull is 18 ring frames; the armour hangs between them in slabs. Each frame shows as a strake across the shelf and a rib down the wall,
    // in line with the trench's tie frames. The raised spine is the magazine; the strip down its centre is the shell railway, and a feed trunk branches from it to every gun.
    // Heavy guns get a sacrificial blast plate under the muzzles. One fire-control director per battery. Roof only: the forward sensor field. Underside only: the hold-beam projectors and thicker strakes, the keel blocks the ship stands on in the yard. =====
    [1, -1].forEach((dir) => {
      const buf = dir > 0 ? top : solid, gb = dir > 0 ? topGlow : glow, col = dir > 0 ? ROOF : KEEL, wcol = dir > 0 ? CAR : KEEL, COLD = this.lin('#e4ecff');
      const B = (x, y, z, sx, sy, sz, c) => this.box(buf, x, dir * y, z, sx, sy, sz, c), Gl = (x, y, z, sx, sy, sz, c) => this.box(gb, x, dir * y, z, sx, sy, sz, c);
      const sh0 = SP + LIPW, sh1 = HW - CH, YS = HH + LIPH, TRK = this.shade(col, 0.66), PWR = this.shade(TUR, 0.95), sk = dir > 0 ? 0.06 : 0.14;
      for (let k = 2; k <= 17; k++) { const x = X(k / 18); [1, -1].forEach((side) => {
        B(x, HH + sk / 2, side * (sh0 + sh1) / 2, 0.16, sk, sh1 - sh0, this.shade(col, 1.28)); if (dir < 0) [0.25, 0.75].forEach((q) => B(x, HH + sk + 0.03, side * (sh0 + (sh1 - sh0) * q), 0.5, 0.06, 0.5, this.shade(col, 0.8)));
        B(x, HH - CH / 2 + 0.02, side * (HW - CH / 2 + 0.02), 0.2, 0.16, 0.16, this.shade(wcol, 1.3)); B(x, (G + HH - CH) / 2, side * (HW + 0.03), 0.16, HH - CH - G, 0.06, this.shade(wcol, 1.22));
        Gl(x, HH - CH - 0.14, side * (HW + 0.065), 0.07, 0.05, 0.012, this.shade(COLD, 0.85)); }); }
      const trunk = (t, side, pulse) => { const x = X(t), w = pulse ? 0.14 : 0.3, c = pulse ? PWR : TRK; // shells for the heavies, a slimmer power main for the pulse guns
        B(x, YS + 0.06, side * (SP / 2 + 0.05), w, 0.12, SP - 0.1, c); B(x, HH + 0.16, side * (SP + LIPW / 2 + 0.2), w, 0.32, LIPW + 0.4, c); B(x, YS + 0.12, 0, 0.5, 0.24, 0.5, this.shade(col, 0.5));
        if (!pulse) B(x, HH + 0.05, side * (sh0 + 1.25 + (sh1 - sh0 - 1.25) / 2), 1.4, 0.1, sh1 - sh0 - 1.25, this.shade(col, 0.5)); };
      [1, -1].forEach((side) => { (dir > 0 ? [5.5 / 18, 10.5 / 18] : [8.5 / 18]).forEach((t) => trunk(t, side, false)); trunk(dir > 0 ? 7.5 / 18 : 5.5 / 18, side, true);
        // bow quads: the railway forks on the spine's nose and runs forward to each; blast plate to the bow edge
        B(X(0.09), YS + 0.06, side * 1.2, 0.3, 0.12, 2.3, TRK); B((X(0.035) + X(0.085)) / 2, HH + 0.06, side * 2.3, X(0.035) - X(0.085), 0.12, 0.3, TRK); B(X(0.035) + 1.25, HH + 0.05, side * 2.3, 1.5, 0.1, 1.4, this.shade(col, 0.5));
        // aft twins, spread to the spine's corners: one cross trunk, a stub to each, blast plate to the stern edge
        B(X(0.94), YS + 0.06, side * 1.45, 0.3, 0.12, 2.9, TRK); B(X(0.9475), YS + 0.06, side * 2.9, 0.5, 0.12, 0.3, TRK); B(X(0.955) - 0.8, YS + 0.05, side * 2.9, 0.7, 0.1, 1.3, this.shade(col, 0.5));
        // flank director on the spine's edge, between the guns it lays
        const dx = X(dir > 0 ? 8.5 / 18 : 7 / 18), dz = side * (SP - 0.5); B(dx, YS + 0.08, dz, 0.5, 0.16, 0.5, this.shade(col, 0.7)); B(dx, YS + 0.3, dz, 0.14, 0.3, 0.14, PWR); B(dx, YS + 0.56, dz, 0.8, 0.24, 0.36, this.shade(TUR, 0.9)); B(dx, YS + 0.56, dz + side * 0.185, 0.66, 0.16, 0.02, this.shade(CORE, 0.9)); });
      // VERTICAL THRUSTERS: pitch and roll need a push up or down as far from the centre as possible, so a pair sits at each of the four corners, above and below, on the shelf's outer edge.
      // An armoured coaming round each pair, a scorch plate under it
      [25, -27.6].forEach((x) => [1, -1].forEach((side) => { const z = side * (sh1 - 0.65); B(x, HH + 0.03, z, 2.4, 0.06, 1.25, this.shade(col, 0.48)); B(x, HH + 0.14, z, 1.8, 0.22, 1.0, this.shade(col, 0.8));
        [1, -1].forEach((q) => { B(x + q * 0.94, HH + 0.2, z, 0.1, 0.34, 1.1, this.shade(col, 1.2)); noz(buf, x + q * 0.42, dir * (HH + 0.12), z, 'y', dir, 0.3, 0.36); }); B(x, HH + 0.16, z - side * 0.62, 0.9, 0.2, 0.24, PWR); }));
      B(X(0.9), YS + 0.1, 0, 1.2, 0.2, 1.2, this.shade(col, 0.6)); // the aft pulse dome's pad over the railway
      { const dx = X(0.108); B(dx, YS + 0.26, 0, 0.5, 0.16, 0.5, this.shade(col, 0.7)); B(dx, YS + 0.48, 0, 0.14, 0.3, 0.14, PWR); B(dx, YS + 0.74, 0, 0.36, 0.24, 0.8, this.shade(TUR, 0.9)); B(dx + 0.185, YS + 0.74, 0, 0.02, 0.16, 0.66, this.shade(CORE, 0.9)); } // forward director
      if (dir > 0) [0.15, 0.19, 0.23].forEach((t) => [1, -1].forEach((side) => { B(X(t), YS + 0.07, side * 1.75, 2.0, 0.14, 2.5, this.shade(col, 1.3)); B(X(t), YS + 0.08, side * 1.75, 1.8, 0.14, 2.3, this.shade(CORE, 1.15));
        for (let q = -2; q <= 2; q++) B(X(t) + q * 0.36, YS + 0.155, side * 1.75, 0.03, 0.012, 2.3, this.shade(CORE, 1.9)); })); // forward sensor field: framed grids where no gun shadows them
      else { B(X(0.19), YS + 0.06, 0, 7.6, 0.12, 5.4, this.shade(col, 1.3)); [0.15, 0.19, 0.23].forEach((t) => { B(X(t), YS + 0.15, 0, 2.0, 0.1, 4.6, this.shade(CORE, 0.8)); B(X(t), YS + 0.21, 0, 1.4, 0.1, 3.8, this.shade(GRB, 1.1)); B(X(t), YS + 0.27, 0, 0.9, 0.08, 3.0, this.shade(CORE, 0.6)); Gl(X(t), YS + 0.315, 0, 0.14, 0.02, 2.2, this.shade(COLD, 0.45)); }); } // hold-beam projectors: three in a frame, looking down and ahead
    });
    const tbE = { p: [], c: [] }; // everything in the trench is built apart and darkened: the gap between the hulls reads near black against the armour
    for (let side = -1; side <= 1; side += 2) {
      [0.14].forEach((t) => this.box(top, X(t), (G + HH - CH) / 2, side * (HW + 0.06), 0.3, HH - CH - G - 0.06, 0.1, RED));
      // ===== THE TRENCH. Armour cannot have holes, so both hulls are closed shells and everything that must reach space lives in the gap between them,
      // where fire can only arrive edge-on. A tie frame at every segment joint clamps the two hulls and divides the gap into bays; each bay does ONE job.
      // Bow to stern: pulse gun, munitions dock, heavy gun, tank farm, hangar, flight control, hangar, tank farm, boat rack, munitions dock, heavy gun, four radiator bays.
      // Docks sit beside the guns they feed, tanks beside the hangars they fuel, flight control between its two hangars, radiators aft by the engines. =====
      const zw = side * CI, ze = side * HW, zm = side * (CI + HW) / 2, DP = HW - CI, bx = (k) => X((k + 0.5) / 18), PIPE = this.lin('#7d838c'), HAZ = this.lin('#c9a227'), PALE = this.lin('#9ba1aa'), COLD = this.lin('#e4ecff');
      const SB = (x, y, z, sx, sy, sz, c) => this.box(tbE, x, y, z, sx, sy, sz, c), GB = (x, y, z, sx, sy, sz, c) => this.box(glow, x, y, z, sx, sy, sz, c);
      const JOB = { 2: 'pulse', 3: 'dock', 4: 'gun', 5: 'tank', 6: 'hangar', 7: 'fly', 8: 'hangar', 9: 'tank', 10: 'boats', 11: 'dock', 12: 'gun', 13: 'rad', 14: 'rad', 15: 'rad', 16: 'rad' };
      for (let k = 2; k <= 17; k++) { const x = X(k / 18); // tie frames: a portal of two columns and two beams, a knee brace top and bottom
        SB(x, 0, ze - side * 0.16, 0.36, 2 * G, 0.32, this.shade(CAR, 1.15)); SB(x, 0, zw + side * 0.1, 0.3, 2 * G, 0.2, this.shade(GRB, 1.3));
        [1, -1].forEach((u) => { SB(x, u * (G - 0.13), zm, 0.3, 0.26, DP, this.shade(GRB, 1.2)); SB(x, u * (G - 0.36), ze - side * 0.42, 0.22, 0.2, 0.24, this.shade(GRB, 1.0)); SB(x, u * (G - 0.36), zw + side * 0.3, 0.22, 0.2, 0.24, this.shade(GRB, 1.0)); }); }
      // the overhead crane rail runs the whole trench under the upper hull: shells and stores travel from the docks to the guns and hangars on it
      SB((X(2 / 18) + X(17 / 18)) / 2, G - 0.06, zw + side * 0.5, X(2 / 18) - X(17 / 18), 0.1, 0.12, this.shade(GRB, 1.5));
      [3, 11].forEach((k) => { const x = bx(k) + 0.9; SB(x, G - 0.2, zw + side * 0.5, 0.5, 0.2, 0.3, HAZ); SB(x, G - 0.42, zw + side * 0.5, 0.06, 0.26, 0.06, PIPE); SB(x, G - 0.6, zw + side * 0.5, 0.34, 0.12, 0.34, this.shade(GRB, 0.8)); });
      for (let k = 2; k <= 16; k++) { const x = bx(k), job = JOB[k], BL = segL - 0.4;
        // the coolant main: three pipes low on the wall, from the radiators aft to everything forward. It ducks behind the gun plates and under the hangar decks
        if (job !== 'hangar' && job !== 'gun' && job !== 'pulse' && job !== 'rad') [0.14, 0.26, 0.38].forEach((y, i) => SB(x, -G + y, zw + side * 0.07, segL, 0.07, 0.07, this.shade(PIPE, 0.8 + i * 0.12)));
        if (job === 'gun' || job === 'pulse') { // GUN BAY: an armoured backing plate, two shell hoists up from the magazines in the lower hull, blast fences so the muzzle blast spares the neighbours
          SB(x, 0, zw + side * 0.04, BL, 2 * G - 0.3, 0.08, this.shade(CAR, 1.25)); for (let q = -1; q <= 1; q += 2) for (let y = -0.6; y <= 0.61; y += 0.3) SB(x + q * (BL / 2 - 0.12), y, zw + side * 0.09, 0.07, 0.07, 0.04, this.shade(CAR, 0.6));
          [1, -1].forEach((q) => { SB(x + q * 0.95, -G / 2 - 0.05, zw + side * 0.2, 0.34, G - 0.1, 0.3, this.shade(GRB, 1.35)); for (let y = -0.75; y < -0.1; y += 0.2) SB(x + q * 0.95, y, zw + side * 0.21, 0.38, 0.04, 0.32, this.shade(GRB, 0.8));
            SB(x + q * (segL / 2 - 0.32), 0, ze - side * 0.3, 0.1, 2 * G - 0.5, 0.6, this.shade(CAR, 1.3)); SB(x + q * (segL / 2 - 0.32), 0, ze - side * 0.005, 0.12, 2 * G - 0.5, 0.03, HAZ); });
          if (job === 'gun') hv(solid, 'wtriple', x, 0, zw + side * 0.08, 'z', side); else this.mountGun(solid, glow, 'wpulse', x, 0, zw + side * 0.08, 'z', side, FH, PUL); }
        if (job === 'dock') { // MUNITIONS DOCK: a lighter ties up to the boom and feeds shells through the double door; the crane takes them to the gun next door
          SB(x, -0.1, zw + side * 0.04, 1.9, 1.3, 0.08, this.shade(GRB, 1.5)); [-0.46, 0.46].forEach((q) => SB(x + q, -0.1, zw + side * 0.09, 0.86, 1.14, 0.04, this.shade(CORE, 1.6))); SB(x, -0.1, zw + side * 0.1, 0.05, 1.14, 0.05, this.shade(GRB, 1.6));
          for (let q = 0; q < 8; q++) SB(x - 0.84 + q * 0.24, -0.78, zw + side * 0.1, 0.12, 0.08, 0.06, q % 2 ? this.shade(CORE, 1.4) : HAZ);
          [-1.25, 1.25].forEach((q) => { SB(x + q, -0.35, zm - side * 0.05, 0.14, 0.14, DP - 0.3, this.shade(GRB, 1.4)); SB(x + q, -0.35, ze - side * 0.22, 0.3, 0.3, 0.24, this.shade(CAR, 1.3)); GB(x + q, -0.35, ze - side * 0.09, 0.12, 0.12, 0.02, COLD); });
          [0.55, 0.3].forEach((y) => [-0.6, 0, 0.6].forEach((q) => GB(x + q, y + 0.2, zw + side * 0.09, 0.3, 0.03, 0.02, this.shade(COLD, 0.8)))); }
        if (job === 'tank') { // TANK FARM: reaction mass and coolant for the squadrons, two rows of three, right beside the hangar it fuels, with one manifold running to it
          [0.38, -0.3].forEach((y) => [-1.0, 0, 1.0].forEach((q) => { this.cylX(solid, x + q + 0.42, x + q - 0.42, y, zw + side * 0.42, 0.27, 0.27, 10, PALE, this.shade(PALE, 0.7), this.shade(PALE, 0.7));
            [0.26, -0.26].forEach((d) => this.cylX(solid, x + q + d + 0.04, x + q + d - 0.04, y, zw + side * 0.42, 0.3, 0.3, 10, this.shade(GRB, 0.9), null, null)); SB(x + q, y - 0.3, zw + side * 0.3, 0.6, 0.08, 0.6, this.shade(GRB, 1.3)); SB(x + q, y, zw + side * 0.1, 0.1, 0.1, 0.2, PIPE); }));
          SB(x, 0.04, zw + side * 0.74, BL - 0.3, 0.07, 0.07, PIPE); [-1.0, 0, 1.0].forEach((q) => SB(x + q, 0.04, zw + side * 0.6, 0.06, 0.06, 0.3, PIPE)); }
        if (job === 'boats') { // BOAT RACK: ten lifeboats nose-out in their tubes, amidships where most of the crew is
          SB(x, 0.05, zw + side * 0.06, BL - 0.2, 1.4, 0.12, this.shade(GRB, 1.4));
          [0.36, -0.28].forEach((y) => { for (let q = -2; q <= 2; q++) { const xx = x + q * 0.56; SB(xx, y, zw + side * 0.22, 0.46, 0.5, 0.24, this.shade(GRB, 0.9)); SB(xx, y, zw + side * 0.42, 0.34, 0.36, 0.36, PALE); SB(xx, y, zw + side * 0.62, 0.22, 0.24, 0.08, this.shade(PALE, 0.8)); GB(xx, y + 0.1, zw + side * 0.665, 0.12, 0.03, 0.02, COLD); } }); }
        if (job === 'fly') { // FLIGHT CONTROL: a glazed gallery hung out from the wall between its two hangars, so the controllers see both approaches; signal lamps under it
          SB(x, 0.28, zw + side * 0.38, 2.2, 0.46, 0.7, this.shade(CAR, 1.3)); SB(x, 0.56, zw + side * 0.36, 2.3, 0.1, 0.78, this.shade(CAR, 0.9)); GB(x, 0.3, zw + side * 0.735, 2.0, 0.16, 0.02, COLD);
          [1, -1].forEach((q) => { GB(x + q * 1.105, 0.3, zw + side * 0.4, 0.02, 0.16, 0.5, COLD); SB(x + q * 0.8, -0.1, zw + side * 0.22, 0.12, 0.5, 0.4, this.shade(GRB, 1.3)); SB(x + q * 0.5, 0.75, zw + side * 0.3, 0.04, 0.3, 0.04, PIPE); });
          for (let q = -3; q <= 3; q++) { SB(x + q * 0.3, -0.42, zw + side * 0.12, 0.14, 0.14, 0.14, this.shade(GRB, 0.8)); GB(x + q * 0.3, -0.42, zw + side * 0.2, 0.08, 0.08, 0.02, q % 2 ? WARM : COLD); } }
        if (job === 'rad') { // RADIATOR BAY: the reactors and engines are aft, so the heat is thrown away aft, from fins that stand in the hulls' shadow. Nothing else lives here
          SB(x, G - 0.3, zw + side * 0.12, BL, 0.12, 0.16, PIPE); SB(x, -G + 0.3, zw + side * 0.12, BL, 0.12, 0.16, PIPE); GB(x, 0, zw + side * 0.03, BL - 0.2, 1.0, 0.02, this.shade(WARM, 0.22));
          for (let q = -4; q <= 4; q++) SB(x + q * 0.34, 0, zw + side * 0.43, 0.07, 2 * G - 0.5, 0.78, this.shade(GRB, 0.75 + (q & 1) * 0.12)); }
        if (job === 'hangar') { // HANGAR: cut 68 m into the core. The deck runs out to the hull's edge as a landing apron; launch rails on the overhead; three lift doors in the back wall;
          // the armoured door is two leaves that part along a track at the hull's edge, drawn open
          const zb = zw - side * HD, zi = (zw + zb) / 2, HL = segL - 0.5;
          SB(x, -G + 0.05, (zb + ze) / 2, HL, 0.1, HD + DP, this.shade(GRB, 1.45)); // deck and apron
          [-0.9, 0, 0.9].forEach((q) => { SB(x + q, -G + 0.105, (zb + ze) / 2 + side * 0.2, 0.05, 0.01, HD + DP - 0.6, PALE); for (let d = 0; d < 6; d++) GB(x + q, -G + 0.115, zb + side * (0.5 + d * 0.38), 0.09, 0.01, 0.07, WARM); });
          for (let q = 0; q < 12; q++) SB(x - HL / 2 + 0.12 + q * (HL - 0.24) / 11, -G + 0.105, ze - side * 0.12, (HL - 0.24) / 22, 0.012, 0.2, HAZ); // the sill
          [-1.05, -0.35, 0.35, 1.05].forEach((q) => { SB(x + q, G - 0.1, zi + side * 0.2, 0.1, 0.12, HD - 0.2, this.shade(GRB, 1.6)); GB(x + q + 0.14, G - 0.05, zi, 0.05, 0.02, HD - 0.4, this.shade(WARM, 0.9)); }); // launch rails and strip lights
          SB(x, 0, zb + side * 0.03, HL, 2 * G, 0.06, this.shade(GRB, 0.9)); [-0.95, 0, 0.95].forEach((q) => { SB(x + q, -0.25, zb + side * 0.08, 0.78, 1.2, 0.06, this.shade(CAR, 1.2)); SB(x + q, -0.25, zb + side * 0.12, 0.66, 1.08, 0.03, this.shade(CORE, 1.5)); SB(x + q, -0.25, zb + side * 0.14, 0.03, 1.08, 0.03, this.shade(CAR, 1.2)); });
          GB(x, 0.6, zb + side * 0.07, HL - 0.6, 0.07, 0.02, COLD); // the hangar controllers' window over the lift doors
          [1, -1].forEach((q) => { for (let y = -0.55; y <= 0.31; y += 0.28) { SB(x + q * (HL / 2 - 0.12), y, zi, 0.2, 0.05, HD - 0.5, this.shade(GRB, 1.5)); } SB(x + q * (HL / 2 - 0.04), -0.1, zi, 0.06, 1.2, HD - 0.4, this.shade(GRB, 1.1)); // cradle racks down both side walls
            SB(x + q * (segL / 2 - 0.55), 0, ze - side * 0.08, 0.62, 2 * G - 0.24, 0.12, this.shade(CAR, 1.2)); SB(x + q * (segL / 2 - 0.86), 0, ze - side * 0.08, 0.05, 2 * G - 0.24, 0.13, HAZ); }); // the two door leaves, parted
          SB(x, G - 0.05, ze - side * 0.08, segL - 0.4, 0.08, 0.16, this.shade(GRB, 1.6)); SB(x, -G + 0.02, ze - side * 0.08, segL - 0.4, 0.05, 0.16, this.shade(GRB, 1.6)); } // door tracks
      }
      // MANOEUVRING THRUSTERS. To swing 2.7 km of ship you push sideways at the two ends, so the side thrusters sit in the first and last bays of the trench, where the lever arm is longest
      // and the bells fire out of the gap without a hole in the armour. A thrust block spreads the push into the tie frames; scorch liners on both hull lips; propellant comes down a main from the tank farms.
      const latSt = (xc, r, dx, bw) => { SB(xc, 0, zw + side * 0.12, bw, 0.72, 0.24, this.shade(CAR, 1.25)); [-1, 0, 1].forEach((q) => SB(xc + q * (bw / 2 - 0.06), 0, zw + side * 0.3, 0.1, 0.6, 0.36, this.shade(GRB, 1.4))); // a bank of four small bells, the size the Collective hulls carry
        [-1.5, -0.5, 0.5, 1.5].forEach((q) => noz(tbE, xc + q * dx, 0, zw + side * 0.24, 'z', side, r, 0.5));
        [-1, 1].forEach((q) => { SB(xc + q * dx, G - 0.22, zw + side * 0.2, 0.07, 0.07, 0.3, PALE); SB(xc + q * (bw / 2 + 0.1), 0, ze - side * 0.03, 0.06, 2 * G - 0.3, 0.04, HAZ); });
        [1, -1].forEach((u) => SB(xc, u * (G - 0.03), zm + side * 0.15, bw + 0.3, 0.06, DP - 0.3, this.shade(CORE, 0.6))); };
      latSt(bx(1) - 0.15, 0.2, 0.5, 2.2); latSt(-27.6, 0.16, 0.36, 1.5);
      SB((bx(5) + bx(1)) / 2, G - 0.22, zw + side * 0.1, bx(1) - bx(5), 0.08, 0.08, PALE); SB((bx(9) - 27.6) / 2, G - 0.22, zw + side * 0.1, bx(9) + 27.6, 0.08, 0.08, PALE); // the propellant mains, forward and aft from the tank farms
      // BRAKING THRUSTERS: a stacked pair in each bow corner firing straight ahead. The bow's corners are cut back so their exhaust has a clear line past the hull
      { const xr = 27.2, wr = HW * sW((L / 2 - xr) / L) * IN, zr = side * (wr + 0.47); SB(xr - 0.15, 0, side * (wr + 0.3), 0.7, 1.1, 0.7, this.shade(CAR, 1.25)); [0.27, -0.27].forEach((y) => noz(tbE, xr + 0.15, y, zr, 'x', 1, 0.2, 0.75));
        SB(xr - 1.2, G - 0.22, side * (wr + 0.02), 2.0, 0.08, 0.08, PALE); for (let q = 0; q < 4; q++) SB(xr + 0.6 + q * 0.45, 0, side * (HW * sW((L / 2 - xr - 0.6 - q * 0.45) / L) * IN + 0.04), 0.4, 1.5, 0.05, this.shade(CORE, 0.6)); }
      for (let q = 0; q < 26; q++) GB(X(5 / 18) - q * (X(5 / 18) - X(10 / 18)) / 25, -G - 0.04, ze + side * 0.012, 0.12, 0.04, 0.02, q % 5 ? this.shade(COLD, 0.8) : WARM); // approach lights along the lower hull's lip, past both hangars
      // broadside: 2 heavy triangles a side on the roof shelf, a pulse dome between them
      [5.5 / 18, 10.5 / 18].forEach((t) => hv(top, 'triple', X(t), HH, side * (SP + LIPW + 0.8), 'z', side));
      this.mountGun(top, topGlow, 'pulse', X(7.5 / 18), HH, side * (SP + LIPW + 0.75), 'z', side, 0.085, PUL);
    }
    for (let i = 0; i < tbE.c.length; i++) tbE.c[i] *= 0.12; solid.p = solid.p.concat(tbE.p); solid.c = solid.c.concat(tbE.c);
    // forward: 9 heavy across the roof's bow end, 8 more in the bow face beside the hangar door; 7 pulse across the upper bow
    const bw = HW * sW(0);
    [-2.3, 2.3].forEach((z) => hv(top, 'quad', X(0.035), HH, z, 'x', 1)); // forward: 2 quads on the roof, 2 more in the bow trench either side of the hangar door
    [-3.3, 3.3].forEach((z) => { this.box(solid, X(0.012) + 0.03, 0, z, 0.06, 2 * G, 1.7, this.shade(GRB, 0.9)); hv(solid, 'wquad', X(0.012) + 0.06, 0, z, 'x', 1); }); // forward: 4 heavy across the roof's bow end, 2 pulse domes behind them on the raised roof
    // the underside mirrors the roof: 2 quads forward, a triangle and a pulse dome a side on the shelf against the lip, 2 twins and a pulse dome on the spine aft
    [-2.3, 2.3].forEach((z) => this.mountGun(solid, null, 'quad', X(0.035), -HH, z, 'x', 1, FH, TUR, -1));
    [-1, 1].forEach((sd) => { this.mountGun(solid, null, 'triple', X(8.5 / 18), -HH, sd * (SP + LIPW + 0.8), 'z', sd, FH, TUR, -1); this.mountGun(solid, glow, 'pulse', X(5.5 / 18), -HH, sd * (SP + LIPW + 0.75), 'z', sd, 0.085, PUL, -1); });
    [-2.9, 2.9].forEach((z) => this.mountGun(solid, null, 'twin', X(0.955), -HH - LIPH, z, 'x', -1, FH, TUR, -1));
    this.mountGun(solid, glow, 'pulse', X(0.895), -HH - LIPH - 0.2, 0, 'x', -1, 0.085, PUL, -1);
    // THE BOW HANGAR: a real tunnel 207 m wide, 81 m high and 225 m deep between the two hulls. Roof = the upper hull's belly, floor = the lower hull's back.
    // An armoured portal stands proud of the bow; its lower jaw runs out as the landing apron. Inside: ring frames, launch rails on the overhead, cradle racks down both walls,
    // three lift doors and the controllers' window in the back wall. The door is two leaves that meet in the middle: one rises from the lower hull, one drops from the upper; drawn open.
    { const x0 = X(0), xm = X(0.012), xb = X(TB), TL = xm - xb, xc = (xm + xb) / 2, HAZ = this.lin('#c9a227'), PALE = this.lin('#9ba1aa'), COLD = this.lin('#e4ecff'), SB = (x, y, z, sx, sy, sz, c) => this.box(solid, x, y, z, sx, sy, sz, c), GB = (x, y, z, sx, sy, sz, c) => this.box(glow, x, y, z, sx, sy, sz, c);
      SB(x0 + 0.2, G + 0.16, 0, 0.5, 0.32, 5.1, this.shade(CAR, 1.25)); SB(x0 + 0.45, -G - 0.16, 0, 1.0, 0.32, 5.1, this.shade(CAR, 1.25)); // portal lintel and the longer lower jaw
      [1, -1].forEach((q) => { SB((x0 + xm) / 2 + 0.1, 0, q * (TZ + 0.13), x0 - xm + 0.2, 2 * G, 0.26, this.shade(CAR, 1.15)); for (let y = -0.7; y <= 0.71; y += 0.35) SB(x0 + 0.21, y, q * (TZ + 0.13), 0.02, 0.18, 0.2, HAZ); });
      SB(xm + 0.1, G - 0.07, 0, 0.16, 0.14, 2 * TZ, this.shade(CAR, 1.3)); SB(xm + 0.1, G - 0.15, 0, 0.17, 0.03, 2 * TZ, HAZ); SB(xm + 0.1, -G + 0.13, 0, 0.16, 0.06, 2 * TZ, this.shade(CAR, 1.3)); // the two door leaves, drawn into the hulls
      SB((x0 + 0.9 + xb) / 2, -G + 0.05, 0, x0 + 0.9 - xb, 0.1, 2 * TZ, this.shade(GRB, 1.45)); // deck, out over the jaw
      [-1.4, 0, 1.4].forEach((q) => { SB(xc + 0.5, -G + 0.105, q, TL + 1.0, 0.01, 0.05, PALE); for (let d = 0; d < 12; d++) GB(xb + 0.4 + d * 0.5, -G + 0.115, q, 0.07, 0.012, 0.09, WARM); });
      for (let q = 0; q < 14; q++) SB(x0 + 0.82, -G + 0.105, -2.1 + q * 0.323, 0.1, 0.012, 0.16, q % 2 ? this.shade(CORE, 1.4) : HAZ);
      for (let n = 0; n < 5; n++) { const x = xm - 0.5 - n * (TL - 0.8) / 4; SB(x, G - 0.11, 0, 0.16, 0.22, 2 * TZ, this.shade(GRB, 1.5)); [1, -1].forEach((q) => { SB(x, 0, q * (TZ - 0.08), 0.16, 2 * G, 0.16, this.shade(GRB, 1.4)); SB(x, G - 0.32, q * (TZ - 0.3), 0.14, 0.2, 0.3, this.shade(GRB, 1.1)); }); } // ring frames with knees
      [-1.5, -0.5, 0.5, 1.5].forEach((q) => { SB(xc, G - 0.28, q, TL - 0.2, 0.12, 0.12, this.shade(GRB, 1.7)); GB(xc, G - 0.23, q + 0.16, TL - 0.6, 0.02, 0.05, this.shade(WARM, 0.9)); }); // launch rails under the frames, a strip light beside each
      [1, -1].forEach((q) => { for (let y = -0.55; y <= 0.31; y += 0.28) SB(xc, y, q * (TZ - 0.2), TL - 0.6, 0.05, 0.3, this.shade(GRB, 1.5)); SB(xc, -0.1, q * (TZ - 0.03), TL - 0.4, 1.2, 0.05, this.shade(GRB, 1.05)); }); // cradle racks
      SB(xb + 0.03, 0, 0, 0.06, 2 * G, 2 * TZ, this.shade(GRB, 0.9)); [-1.45, 0, 1.45].forEach((q) => { SB(xb + 0.08, -0.25, q, 0.06, 1.2, 1.2, this.shade(CAR, 1.2)); SB(xb + 0.12, -0.25, q, 0.03, 1.08, 1.06, this.shade(CORE, 1.5)); SB(xb + 0.14, -0.25, q, 0.03, 1.08, 0.03, this.shade(CAR, 1.2)); });
      GB(xb + 0.07, 0.6, 0, 0.02, 0.07, 2 * TZ - 0.8, COLD); }
    // aft: 2 heavy across the spine's stern end, 1 pulse dome between and ahead of them
    [-2.9, 2.9].forEach((z) => hv(top, 'twin', X(0.955), HH + LIPH, z, 'x', -1));
    this.mountGun(top, topGlow, 'pulse', X(0.895), HH + LIPH + 0.2, 0, 'x', -1, 0.085, PUL);
    // command tower: one, very low, two steps, starboard, aft, straddling the lip
    const tx = X(0.82), tz = 4.6;
    this.box(top, tx, HH + 0.45, tz, 6.5, 0.9, 2.5, this.shade(ROOF, 0.85));
    this.box(top, tx - 0.5, HH + 1.1, tz + 0.2, 2.8, 0.4, 1.3, this.shade(ROOF, 1.08));
    this.box(topGlow, tx + 3.27, HH + 0.6, tz, 0.05, 0.12, 2.0, WARM);
    this.box(topGlow, tx + 0.92, HH + 1.12, tz + 0.2, 0.05, 0.1, 1.0, WARM);
    this.towerDetail(top, topGlow, rnd, tx, HH, tz, 6.5, 0.9, 2.5, tx - 0.5, tz + 0.2, 2.8, 0.4, 1.3, ROOF, WARM);
    // engine cluster: three huge in a row (the middle one biggest), four medium between them, four small in the corners
    const sx = -L / 2;
    const oct = (hy, hz, c) => [[hy - c, -hz], [hy, -(hz - c)], [hy, hz - c], [hy - c, hz], [-(hy - c), hz], [-hy, hz - c], [-hy, -(hz - c)], [-(hy - c), -hz], [hy - c, -hz]];
    this.loft(solid, [sx, sx - 0.9], () => oct(HH - 0.3, HW - 0.3, CH), () => this.shade(ENG, 0.8), this.shade(ENG, 0.7));
    { // a frame with cut corners round the whole cluster
      const o = oct(HH, HW, CH), n = oct(HH - 0.28, HW - 0.28, CH - 0.1), xe = sx - 1.6;
      this.loft(solid, [sx + 0.3, xe], () => o, (i, j) => this.shade(KEEL, [1.0, 1.15, 1.0, 0.9, 0.75, 0.6, 0.75, 0.9][j]), null);
      this.loft(solid, [sx, xe], () => n, () => this.shade(ENG, 0.6), null);
      for (let j = 0; j < 8; j++) this.quad(solid, [xe, o[j][0], o[j][1]], [xe, o[j + 1][0], o[j + 1][1]], [xe, n[j + 1][0], n[j + 1][1]], [xe, n[j][0], n[j][1]], this.shade(KEEL, 0.55));
    }
    const engs = [[0, 0, 2.6, 3.8], [-4.7, 0, 2.0, 3.1], [4.7, 0, 2.0, 3.1], [-2.5, 2.45, 0.7, 1.8], [2.5, 2.45, 0.7, 1.8], [-2.5, -2.45, 0.7, 1.8], [2.5, -2.45, 0.7, 1.8],
      [-5.95, 2.25, 0.45, 1.2], [5.95, 2.25, 0.45, 1.2], [-5.95, -2.25, 0.45, 1.2], [5.95, -2.25, 0.45, 1.2]];
    engs.forEach((e) => this.engine(solid, glow, sx - 0.6, e[1], e[0], e[2], e[3] + 0.3, ENG, JET));
    this.engineBlock(solid, glow, rnd, sx - 0.9, HH - 0.5, HW - 0.5, engs, GRB, WARM, CH + 0.3);
    [top, topGlow].forEach((b) => { for (let k = 1; k < b.p.length; k += 3) b.p[k] += dy; });
    [[solid, top], [glow, topGlow]].forEach((q) => { q[0].p = q[0].p.concat(q[1].p); q[0].c = q[0].c.concat(q[1].c); });
    return { solid, glow };
  }

  // ---------- the Mandate (draft 2, from Paul's reference picture of 2026-12-07) ----------
  // A tall armoured box with cut corners, split along both flanks by an open band; engines in a cluster.
  // Gun mounts, same reading as the Edict (one per 30 firepower): heavy 3 front, 1 rear, 2 a side; pulse 3 / 1 / 1 a side.
  // two = the Mandate II refit: heavy 200 / 60 / 120 a side -> 7 fore (triple mounts), 2 aft, 4 a side; pulse 200 / 20 / 80 a side -> 7 fore, 1 aft, 3 a side;
  // rows of square screen-emitter masts on every segment (height with masts 260 m).
  buildMandate(lift, two) {
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, top = { p: [], c: [] }, topGlow = { p: [], c: [] };
    const rnd = this.rng(707);
    const L = 20, HW = 2.7, HH = 2.6, CH = 0.75, G = 0.7, CI = 2.05, SEG = 6;
    const CAR = this.lin('#3d4147'), ROOF = this.lin('#4c5057'), KEEL = this.lin('#2f3338'), CORE = this.lin('#050607'), GRB = this.lin('#444a55'), FRM = this.lin('#30343a'), CER = this.lin('#101215');
    const TUR = this.lin('#7f858e'), PUL = this.lin('#6b717b'), ENG = this.lin('#3f444d'), RED = this.lin('#a8443c'), WARM = this.lin('#ffd9a0'), JET = this.lin('#f4f7ff'), FACE = this.lin('#39414f');
    const X = (t) => L / 2 - t * L;
    const ts = []; for (let i = 0; i <= SEG; i++) ts.push(i / SEG);
    const jit = ts.map(() => 0.88 + rnd() * 0.2);
    const dy = lift ? 3 : 0;
    const run = (buf, tl, prof, col, cap) => this.loft(buf, tl.map(X), () => prof, (i, j) => col(i, j), cap);
    // upper armour: flat roof, cut corners, tall side slabs
    run(top, ts, [[G, -HW], [HH - CH, -HW], [HH, -(HW - CH)], [HH, HW - CH], [HH - CH, HW], [G, HW], [G, -HW]],
      (i, j) => this.shade(j === 2 ? ROOF : CAR, jit[i] * [1.0, 1.12, 0.9, 1.12, 1.0, 0.45][j]), this.shade(CAR, 0.78));
    // lower armour, the same shape upside down
    run(solid, ts, [[-G, -HW], [-(HH - CH), -HW], [-HH, -(HW - CH)], [-HH, HW - CH], [-(HH - CH), HW], [-G, HW], [-G, -HW]],
      (i, j) => this.shade(KEEL, jit[SEG - i] * [1.0, 0.85, 0.7, 0.85, 1.0, 0.45][j]), this.shade(KEEL, 0.78));
    // core inside the open band. It starts 126 m back between two side blocks, so the bow hangar is a real tunnel, and is cut back at the flank hangar bay
    const segL = L / SEG, DP = HW - CI, SY = G / 0.9, SZ = DP / 0.98, TB = 0.14, TZ = 0.95, HDm = 1.5 * SZ, bxm = (k) => X((k + 0.5) / SEG);
    [[TB, 3 / 6, CI], [3 / 6 + 0.012, 4 / 6 - 0.012, CI - HDm], [4 / 6, 1.0, CI]].forEach((q, i) => this.loft(solid, [X(q[0]), X(q[1])], () => [[G, -q[2]], [G, q[2]], [-G, q[2]], [-G, -q[2]], [G, -q[2]]], () => this.shade(CORE, 0.95 + i * 0.1), this.shade(CORE, 1.1)));
    [1, -1].forEach((q) => this.box(solid, (X(0.02) + X(TB)) / 2, 0, q * (TZ + CI) / 2, X(0.02) - X(TB), 2 * G, CI - TZ, CORE));
    // roof spine: a raised plate with a sloped lip, as on the Edict
    const SP = 1.0, LIPH = 0.32;
    this.loft(top, [X(0.14), X(0.5), X(0.95)], () => [[HH, -SP - 0.22], [HH + LIPH, -SP], [HH + LIPH, SP], [HH, SP + 0.22], [HH, -SP - 0.22]], (i, j) => this.shade(ROOF, [0.55, 1.05 - i * 0.08, 0.55, 0.4][j]), this.shade(ROOF, 0.6));
    // the roofline. Forward, the spine widens into the battery deck that carries the two bow guns; along the spine runs the magazine ridge, the shell railway inside it
    this.wedge(top, X(0.012), X(0.14), HH - 0.02, HH + LIPH, 1.97, { f: 0.25, r: 0, s: 0.22 }, this.shade(ROOF, 0.97));
    this.wedge(top, X(0.2), X(0.84), HH + LIPH - 0.02, HH + LIPH + 0.34, 0.5, { f: 0.5, r: 0.5, s: 0.13 }, this.shade(ROOF, 1.03));
    for (let k = 0; k < 9; k++) { this.box(top, X(0.24) - k * 1.45, HH + LIPH + 0.345, 0, 0.7, 0.03, 0.4, this.shade(ROOF, 0.6)); this.box(top, X(0.24) - k * 1.45, HH + LIPH + 0.365, 0, 0.6, 0.012, 0.3, this.shade(ROOF, 0.85)); } // the ridge's flush magazine hatches, one per bay
    // machined plating: few big plates, each milled with a stepped edge, a fine shadow gap between them. No rivets, no straps, nothing stuck on
    const mpl = (buf, O, A, B, N, la, lb, na, nb, col) => { this.obox(buf, O, A, B, N, 0, la, 0, lb, 0, 0.012, this.shade(col, 0.26)); const da = la / na, db = lb / nb, g = 0.035;
      for (let j = 0; j < nb; j++) for (let i = 0; i < na; i++) { const c = this.shade(col, 0.97 + rnd() * 0.06);
        this.obox(buf, O, A, B, N, i * da + g, (i + 1) * da - g, j * db + g, (j + 1) * db - g, 0, 0.045, this.shade(c, 0.86)); this.obox(buf, O, A, B, N, i * da + g + 0.07, (i + 1) * da - g - 0.07, j * db + g + 0.07, (j + 1) * db - g - 0.07, 0.04, 0.075, c); } };
    const oct8 = (r) => { const p = []; for (let q = 0; q < 8; q++) p.push([Math.cos(q * 0.7854 + 0.3927) * r, Math.sin(q * 0.7854 + 0.3927) * r]); return p; };
    // a gun well: the turret stands at deck level inside a machined coaming, on a roller ring, with a ceramic blast apron ahead of it and a flush shell-hoist hatch behind
    const well = (buf, x, y, z, r, sg) => { const i8 = oct8(r), o8 = oct8(r + 0.16), h = 0.15, V = (p, yy) => [x + p[0], y + yy, z + p[1]];
      for (let q = 0; q < 8; q++) { const n = (q + 1) % 8; this.quad(buf, V(i8[q], h), V(i8[n], h), V(o8[n], h), V(o8[q], h), this.shade(ROOF, 1.06)); this.quad(buf, V(o8[q], -0.02), V(o8[n], -0.02), V(o8[n], h), V(o8[q], h), this.shade(FRM, 1.5)); this.quad(buf, V(i8[q], -0.02), V(i8[n], -0.02), V(i8[n], h), V(i8[q], h), FRM); }
      const f8 = oct8(r - 0.005), c8 = oct8(r - 0.09); for (let q = 1; q < 7; q++) this.tri(buf, V(f8[0], 0.012), V(f8[q], 0.012), V(f8[q + 1], 0.012), CER); for (let q = 1; q < 7; q++) this.tri(buf, V(c8[0], 0.03), V(c8[q], 0.03), V(c8[q + 1], 0.03), this.shade(TUR, 0.7));
      this.box(buf, x + sg * (r + 0.31), y + 0.012, z, 0.3, 0.024, 2 * r, CER); this.box(buf, x + sg * (r + 0.49), y + 0.02, z, 0.05, 0.04, 2 * r + 0.12, RED);
      this.box(buf, x - sg * (r + 0.42), y + 0.02, z, 0.4, 0.04, 0.62, FRM); [-0.14, 0.14].forEach((d) => this.box(buf, x - sg * (r + 0.42), y + 0.045, z + d, 0.3, 0.02, 0.24, this.shade(ROOF, 0.8))); };
    {
      const Q = Math.SQRT1_2, xa = X(0.995), la = X(0.005) - xa;
      [1, -1].forEach((dir) => {
        const buf = dir > 0 ? top : solid, gb = dir > 0 ? topGlow : glow, col = dir > 0 ? CAR : KEEL, inner = dir > 0 ? SP + 0.22 : 0;
        [1, -1].forEach((side) => {
          mpl(buf, [xa, dir * G, side * HW], [1, 0, 0], [0, dir, 0], [0, 0, side], la, HH - CH - G, 12, 1, col);
          mpl(buf, [xa, dir * (HH - CH), side * HW], [1, 0, 0], [0, dir * Q, -side * Q], [0, dir * Q, side * Q], la, CH / Q, 6, 1, this.shade(col, dir > 0 ? 0.6 : 0.55)); // the cut corner is the dark shoulder: one line of frame value the length of the ship
          mpl(buf, [xa, dir * HH, side * (HW - CH)], [1, 0, 0], [0, 0, -side], [0, dir, 0], la, HW - CH - inner, 12, 1, dir > 0 ? ROOF : this.shade(KEEL, 0.72));
        });
        mpl(buf, [X(0), dir * G, -HW], [0, 0, 1], [0, dir, 0], [1, 0, 0], 2 * HW, HH - CH - G, 4, 1, col);
      });
      mpl(top, [X(0.94), HH + LIPH, -(SP - 0.05)], [1, 0, 0], [0, 0, 1], [0, 1, 0], X(0.145) - X(0.94), 2 * SP - 0.1, 10, 2, ROOF);
    }
    // ===== Same logic as the Edict. The armour has no holes, so everything that must reach space lives in the trench, one job per bay between tie frames.
    // Bow to stern: side thrusters, heavy gun, tank farm, hangar, radiators, side thrusters. Stores come in through the hangar and ride the crane rail forward to the gun. =====
    const K = 0.37, FHm = 0.146 * K, hk = two ? 'triple' : 'twin', PALE = this.lin('#9ba1aa'), TRK = this.shade(ROOF, 0.66), PWR = this.shade(TUR, 0.95), YS = HH + LIPH, sh0 = SP + 0.22, sh1 = HW - CH, shelf = (sh0 + sh1) / 2;
    const hvm = (buf, x, y, z, ax, sg, up) => this.mountGun(buf, null, hk, x, y, z, ax, sg, FHm, TUR, up);
    const JOBS = ['thr', 'gun', 'tank', 'hangar', 'rad', 'thr'], tb = { p: [], c: [] }; // the trench is built apart and then darkened: it is the black ceramic gap between two titanium hulls
    this._tk = 0.36; // manoeuvring jets at the size the Collective hulls carry: banks of small bells, not two huge ones
    for (let side = -1; side <= 1; side += 2) {
      [0.36, 0.86].forEach((t) => this.box(top, X(t), (G + HH - CH) / 2, side * (HW + 0.06), 0.22, HH - CH - G - 0.06, 0.1, RED));
      for (let k = 1; k < SEG; k++) this.bay(tb, glow, 'frame', X(k / SEG), side * CI, side, 1, SY, SZ);
      JOBS.forEach((job, k) => { this.bay(tb, glow, job, bxm(k) + (k === 5 ? 0.3 : 0), side * CI, side, 1, SY, SZ); if (job === 'tank') this.bay(tb, glow, 'main', bxm(k), side * CI, side, 1, SY, SZ);
        if (job === 'gun') this.mountGun(solid, null, 'w' + hk, bxm(k), 0, side * (CI + 0.08 * SZ), 'z', side, FHm, TUR); });
      this.box(tb, (bxm(1) + bxm(3)) / 2, G - 0.05, side * (CI + 0.33), bxm(1) - bxm(3), 0.08, 0.09, this.shade(GRB, 1.5)); this.box(tb, bxm(3) + 1.2, G - 0.16, side * (CI + 0.33), 0.36, 0.16, 0.22, this.lin('#c9a227')); // crane rail and its carriage
      this.box(tb, (bxm(0) + bxm(5)) / 2, G - 0.2, side * (CI + 0.07), bxm(0) - bxm(5), 0.06, 0.06, PALE); // propellant main from the tank farm to both thruster bays
      // roof shelf: pulse domes, each on a power main from the spine
      (two ? (side > 0 ? [1.5 / 6, 2.5 / 6] : [1.5 / 6, 3.5 / 6]) : [2.5 / 6]).forEach((t) => { this.mountGun(top, topGlow, 'pulse', X(t), HH, side * shelf, 'z', side, 0.06, PUL);
        this.duct(top, X(t), 0, X(t), side * (SP - 0.05), YS, 1, 0.1, 0.08, PWR); this.box(top, X(t), HH + 0.1, side * (SP + 0.2), 0.1, 0.2, 0.3, PWR); });
      // braking thruster: one bell on the front of each side block beside the bow tunnel, firing straight ahead out of the gap
      this.noz(solid, X(0.02), 0, side * (TZ + CI) / 2, 'x', 1, 0.2, X(0) - X(0.02), false, [-G, G, -(CI - TZ) / 2, (CI - TZ) / 2]); // the side block runs on to the bow face and the bell's mouth sits flush in it, like the side thrusters in the trench
      // vertical thrusters at the four corners, roof and underside
      [bxm(0), bxm(5)].forEach((x) => { this.vthr(top, x, HH + 0.06, side * (sh1 - 0.36), 1, 0.2, ROOF); this.vthr(solid, x, -HH - 0.06, side * (sh1 - 0.36), -1, 0.2, KEEL); });
    }
    this._tk = 0; for (let i = 0; i < tb.c.length; i++) tb.c[i] *= 0.055; solid.p = solid.p.concat(tb.p); solid.c = solid.c.concat(tb.c);
    // ring frames show as strakes and ribs, in line with the tie frames; under the hull they carry the yard keel blocks
    { const xs = []; for (let k = 1; k < SEG; k++) xs.push(X(k / SEG));
      this.frames(top, topGlow, xs, HH, sh0, sh1, 1, ROOF, { k: 0.7, zw: HW, yw0: G, yw1: HH - CH, wcol: CAR, skip: (x, side) => side > 0 && Math.abs(x - X(0.74)) < 2.1 });
      this.frames(solid, glow, xs, -HH, 0.2, sh1, -1, KEEL, { k: 0.7, keel: true, zw: HW, yw0: G, yw1: HH - CH }); }
    // heavy guns: two across the bow roof, one aft on the spine, one a side in the trench. The spine is the magazine; the centre strip is the shell railway
    [-0.95, 0.95].forEach((z) => { well(top, 8.38, YS, z, 0.56, 1); hvm(top, 8.38, YS + 0.03, z, 'x', 1); });
    well(top, X(0.895), YS, 0, 0.56, -1); hvm(top, X(0.895), YS + 0.03, 0, 'x', -1);
    this.director(top, X(0.165), YS, 0, 1, 'x', 1, 0.65, ROOF);
    // underside: a pulse dome forward (the Mandate II adds a heavy ahead of it), one small hold-beam projector
    if (two) hvm(solid, X(0.1), -HH, 0, 'x', 1, -1);
    this.mountGun(solid, glow, 'pulse', X(two ? 0.27 : 0.15), -HH, 0, 'x', 1, 0.06, PUL, -1);
    { const x = X(0.42); this.box(solid, x, -HH - 0.05, 0, 1.6, 0.1, 2.2, this.shade(KEEL, 1.3)); this.box(solid, x, -HH - 0.12, 0, 1.2, 0.08, 1.8, this.shade(CORE, 0.8)); this.box(solid, x, -HH - 0.17, 0, 0.8, 0.07, 1.4, this.shade(GRB, 1.1)); this.box(glow, x, -HH - 0.21, 0, 0.1, 0.02, 1.0, this.shade(this.lin('#e4ecff'), 0.45)); }
    if (two) for (let i = 0; i < 6; i++) [-0.76, 0.76].forEach((z) => { const x = X(0.2 + i * 0.125) + 0.4, y = YS; // screen emitters in two rows down the spine, the refit's mark: flush plates in a frame, not posts
      this.box(top, x, y + 0.045, z, 0.62, 0.09, 0.36, FRM); this.box(top, x, y + 0.1, z, 0.5, 0.02, 0.26, PALE); this.box(top, x, y + 0.112, z, 0.03, 0.012, 0.26, FRM); });
    // bow hangar: a real tunnel between the two hulls, 85 m wide, 63 m high, 108 m deep
    this.tunnel(solid, glow, X(0), X(0.02), X(TB), TZ, G, 0.6);
    // command tower: low, two steps, starboard, aft, straddling the lip
    const tx = X(0.74), tz = 1.35;
    // a citadel in solved flat planes, three levels, each with a job. Base = flag deck: one slit band forward under a brow, machined plates on both flanks.
    // Conning level = one slit band right round the front and sides. Top = fire control: the range-finder bar with an armoured head at each end, a flush sensor grid behind it
    this.wedge(top, tx + 2.0, tx - 2.0, HH - 0.02, HH + 0.62, 0.78, { f: 0.5, r: 0.22, s: 0.1, zc: tz }, this.shade(ROOF, 0.93));
    this.box(top, tx, HH + 0.04, tz, 4.16, 0.1, 1.72, FRM); // the plinth it stands on: a dark shadow line all round its foot
    [1, -1].forEach((sd) => { const l = Math.hypot(0.64, 0.1), Bv = [0, 0.64 / l, -sd * 0.1 / l], Nv = [0, 0.1 / l, sd * 0.64 / l]; mpl(top, [tx - 1.6, HH + 0.08, tz + sd * 0.765], [1, 0, 0], Bv, Nv, 3.0, 0.5, 3, 1, this.shade(ROOF, 0.93)); });
    this.box(top, tx + 1.67, HH + 0.38, tz, 0.03, 0.06, 1.2, CER); this.box(topGlow, tx + 1.69, HH + 0.38, tz, 0.008, 0.02, 1.05, WARM); this.box(top, tx + 1.655, HH + 0.425, tz, 0.08, 0.03, 1.32, this.shade(ROOF, 0.7));
    this.wedge(top, tx + 1.2, tx - 1.3, HH + 0.6, HH + 1.12, 0.5, { f: 0.4, r: 0.15, s: 0.08, zc: tz }, this.shade(ROOF, 1.06));
    this.box(top, tx + 0.913, HH + 0.95, tz, 0.03, 0.07, 0.8, CER); this.box(topGlow, tx + 0.933, HH + 0.95, tz, 0.008, 0.025, 0.7, WARM); this.box(top, tx + 0.9, HH + 1.0, tz, 0.08, 0.03, 0.92, this.shade(ROOF, 0.7));
    [1, -1].forEach((sd) => { this.box(top, tx + 0.3, HH + 0.95, tz + sd * 0.437, 1.1, 0.07, 0.02, CER); this.box(topGlow, tx + 0.32, HH + 0.95, tz + sd * 0.449, 0.95, 0.025, 0.008, WARM); this.box(top, tx + 0.28, HH + 1.0, tz + sd * 0.45, 1.2, 0.03, 0.04, this.shade(ROOF, 0.7));
      for (let q = 0; q < 4; q++) this.box(top, tx - 0.62 - q * 0.14, HH + 0.82, tz + sd * 0.445, 0.07, 0.3, 0.03, FRM); }); // cooling louvres aft of the slit
    this.wedge(top, tx + 0.55, tx - 1.1, HH + 1.1, HH + 1.3, 0.36, { f: 0.16, r: 0.1, s: 0.05, zc: tz }, this.shade(ROOF, 0.98));
    this.box(top, tx + 0.1, HH + 1.36, tz, 0.2, 0.14, 0.2, FRM); this.box(top, tx + 0.1, HH + 1.47, tz, 0.16, 0.12, 1.5, this.shade(TUR, 0.9)); [1, -1].forEach((sd) => { this.box(top, tx + 0.1, HH + 1.47, tz + sd * 0.78, 0.24, 0.2, 0.16, this.shade(TUR, 1.05)); this.box(top, tx + 0.225, HH + 1.47, tz + sd * 0.78, 0.014, 0.1, 0.08, CER); });
    this.box(top, tx - 0.55, HH + 1.31, tz, 0.86, 0.03, 0.5, FRM); for (let i = 0; i < 3; i++) [-0.12, 0.12].forEach((d) => this.box(top, tx - 0.82 + i * 0.27, HH + 1.33, tz + d, 0.22, 0.014, 0.19, this.shade(PALE, 0.5)));
    this.director(top, tx - 1.55, HH + 0.62, tz, 1, 'x', -1, 0.5, ROOF); // the after director covers the arc the citadel masks
    this.box(top, tx + 1.3, HH + 0.63, tz, 0.3, 0.03, 0.5, FRM); this.box(top, tx + 1.3, HH + 0.65, tz, 0.22, 0.014, 0.4, this.shade(ROOF, 0.8)); // crew hatch on the flag deck's fore-roof
    // ===== the rear section. The engine room is the last thing the Hand lets anyone see, so it is finished like the bow. The two hulls run on aft as an armoured skirt round the
    // engine bay; inside it a black thrust bulkhead; every engine on a thrust ring, the corner engines tied to the main one by a thrust beam; steering rams on the main engine;
    // propellant mains in from both trench ends; radiator fields flush in the roof and keel over the engine room =====
    const sx = -L / 2, SK = 1.15, xs0 = sx + 0.02, xs1 = sx - SK, xsm = (xs0 + xs1) / 2, T = 0.24;
    { const hy = HH - 0.3, hz = HW - 0.3, c = 0.78; // the thrust bulkhead has the hull's own cut-corner section, set in from the skirt on every side: it never shows through the armour
      this.loft(solid, [sx + 0.02, sx - 0.72], () => [[hy - c, -hz], [hy, -(hz - c)], [hy, hz - c], [hy - c, hz], [-(hy - c), hz], [-hy, hz - c], [-hy, -(hz - c)], [-(hy - c), -hz], [hy - c, -hz]], () => CER, CER); }
    [1, -1].forEach((u) => { const buf = u > 0 ? top : solid, c = u > 0 ? CAR : KEEL, Q = Math.SQRT1_2;
      [1, -1].forEach((sd) => { this.box(buf, xsm, u * (HH - T / 2), sd * (0.95 + HW - CH) / 2, SK, T, HW - CH - 0.95, this.shade(u > 0 ? ROOF : KEEL, u > 0 ? 0.95 : 0.8)); // roof (keel) skirt, parted on the centreline for the tall engine
        this.box(buf, xsm, u * (G + HH - CH) / 2, sd * (HW - T / 2), SK, HH - CH - G, T, c);
        this.obox(buf, [xs1, u * (HH - CH), sd * HW], [1, 0, 0], [0, u * Q, -sd * Q], [0, u * Q, sd * Q], 0, SK, -0.04, CH / Q + 0.04, -0.5, 0, this.shade(c, 0.6));
        this.box(buf, xs1 - 0.03, u * (G + HH - CH) / 2, sd * (HW - T / 2), 0.08, HH - CH - G + 0.04, T + 0.04, FRM); this.box(buf, xs1 - 0.03, u * (HH - T / 2), sd * (0.95 + HW - CH) / 2, 0.08, T + 0.04, HW - CH - 0.91, FRM); }); }); // a dark trailing edge
    [1, -1].forEach((sd) => { this.box(solid, xsm, 0, sd * (HW - T / 2 - 0.02), SK - 0.1, 2 * G, T, FRM); this.box(solid, sx - 0.5, 0, sd * (HW - 0.75), 0.16, 0.22, 1.1, PALE); this.box(solid, sx - 0.5, 0, sd * (HW - 0.3), 0.3, 0.4, 0.3, GRB); }); // the trench closes in a frame; a propellant main comes in from each side through a valve chest
    const engs = [[0, 0, 1.35, 2.2], [0, 2.15, 0.68, 1.4], [0, -2.15, 0.68, 1.4], [-1.85, 1.2, 0.5, 1.0], [1.85, 1.2, 0.5, 1.0], [-1.85, -1.2, 0.5, 1.0], [1.85, -1.2, 0.5, 1.0]];
    engs.forEach((e) => { this.engine(solid, glow, sx - 0.5, e[1], e[0], e[2], e[3] + 0.2, ENG, JET);
      this.cylX(solid, sx - 0.7, sx - 0.98, e[1], e[0], e[2] * 1.2, e[2] * 1.2, e[2] > 1 ? 24 : 14, this.shade(ROOF, 0.8), null, this.shade(FRM, 1.2)); }); // thrust rings
    [[1, 1], [1, -1], [-1, 1], [-1, -1]].forEach((q) => { const dy = q[0] * 1.2, dz = q[1] * 1.85, l = Math.hypot(dy, dz), A = [0, dy / l, dz / l], B = [0, -dz / l, dy / l];
      this.obox(solid, [sx - 0.86, 0, 0], A, B, [1, 0, 0], 1.5, l - 0.55, -0.16, 0.16, -0.1, 0.1, GRB); // thrust beams, main engine to each corner engine
      this.box(solid, sx - 1.5, q[0] * 0.3, q[1] * 1.52, 1.5, 0.1, 0.1, PALE); this.box(solid, sx - 0.82, q[0] * 0.3, q[1] * 1.52, 0.2, 0.2, 0.2, GRB); }); // four steering rams on the main engine
    // the tall engines stand through the skirt: each on its own block, raked down onto the roof (or keel) ahead of it
    [1, -1].forEach((u) => { this.box(solid, sx - 0.42, u * 2.15, 0, 0.84, 1.6, 1.86, this.shade(ENG, 0.9)); const a = [[sx, u * 2.95, -0.93], [sx, u * 2.95, 0.93], [sx + 1.3, u * (HH - 0.02), 0.93], [sx + 1.3, u * (HH - 0.02), -0.93]]; this.quad(solid, a[0], a[1], a[2], a[3], this.shade(ROOF, u > 0 ? 0.9 : 0.5));
      [-0.93, 0.93].forEach((z) => this.tri(solid, [sx, u * 2.95, z], [sx + 1.3, u * (HH - 0.02), z], [sx, u * (HH - 0.02), z], this.shade(ROOF, 0.7)));
      // radiator fields over the engine room, flush in a frame on each shelf
      [1, -1].forEach((sd) => { const buf = u > 0 ? top : solid, zc = sd * shelf, xc = X(0.965); this.box(buf, xc, u * (HH + 0.05), zc, 1.2, 0.1, 0.7, FRM); for (let i = 0; i < 9; i++) this.box(buf, xc - 0.48 + i * 0.12, u * (HH + 0.115), zc, 0.05, 0.05, 0.6, this.shade(PALE, 0.55)); }); });
    [top, topGlow].forEach((b) => { for (let k = 1; k < b.p.length; k += 3) b.p[k] += dy; });
    [[solid, top], [glow, topGlow]].forEach((q) => { q[0].p = q[0].p.concat(q[1].p); q[0].c = q[0].c.concat(q[1].c); });
    return { solid, glow };
  }

  // ---------- the Decree (draft 1, from Paul's reference picture of 2026-12-07 and the lore's Decree row) ----------
  // 600 x 130 x 110 m, four segments: two hulls set close, a narrow lit slot, armour bands at the seams, flat roof, two engines low.
  // Heavy guns only, 120 fore / 0 aft / 100 a side -> 11 twin mounts: 6 on the roof, 5 under the lower hull. Nothing bears aft.
  // two = the Decree II refit: heavy 120 / 80 / 80 a side -> 4 fore, 3 aft, 3 a side (13: 6 on the roof, 7 under the hull); pulse 40 every way -> 4 domes;
  // screen masts; an oversized engine block rising to about 160 m; the troop bay welded shut.
  buildDecree(lift, two) {
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, top = { p: [], c: [] }, topGlow = { p: [], c: [] };
    const rnd = this.rng(132);
    const L = 13.33, HW = 1.45, HH = 1.22, CH = 0.4, G = 0.2, CI = 1.12, SEG = 4, K = 0.37, Q = Math.SQRT1_2;
    const CAR = this.lin('#5a5e66'), ROOF = this.lin('#6c7078'), KEEL = this.lin('#4c5058'), CORE = this.lin('#23272e'), GRB = this.lin('#444a55');
    const TUR = this.lin('#7f858e'), ENG = this.lin('#3f444d'), RED = this.lin('#a8443c'), YEL = this.lin('#d9a514'), WARM = this.lin('#ffd9a0'), JET = this.lin('#f4f7ff'), WIN = this.lin('#e4ecff');
    const X = (t) => L / 2 - t * L, BT = 0.07;
    const sW = (t) => (t >= BT ? 1 : 0.62 + 0.38 * (t / BT));
    const tl = [0, BT, 0.25, 0.5, 0.75, 1];
    const dy = lift ? 2 : 0;
    const prof = (dir, w) => [[dir * G, -w], [dir * (HH - CH), -w], [dir * HH, -(w - CH)], [dir * HH, w - CH], [dir * (HH - CH), w], [dir * G, w], [dir * G, -w]];
    this.loft(top, tl.map(X), (i) => prof(1, HW * sW(tl[i])), (i, j) => this.shade(j === 2 ? ROOF : CAR, [1.0, 1.12, 0.9, 1.12, 1.0, 0.45][j]), this.shade(CAR, 0.78));
    this.loft(solid, tl.map(X), (i) => prof(-1, HW * sW(tl[i])), (i, j) => this.shade(KEEL, [1.0, 0.85, 0.7, 0.85, 1.0, 0.45][j]), this.shade(KEEL, 0.78));
    // core in the slot, cut back at the hangar bay (and at the troop drop bay on the Decree)
    const segL = L / SEG, DP = HW - CI, SY = G / 0.9, SZ = DP / 0.98, HDd = 1.5 * SZ, bxd = (k) => X((k + 0.5) / SEG), sq = (c) => [[G, -c], [G, c], [-G, c], [-G, -c], [G, -c]];
    this.loft(solid, [X(0.03), X(BT)], (i) => sq(CI * (i ? 1 : 0.7)), () => CORE, this.shade(CORE, 1.1));
    [[BT, 0.25, CI], [0.256, 0.494, CI - HDd], [0.5, 0.506, CI], [0.506, 0.744, two ? CI : CI - HDd], [0.75, 0.985, CI]].forEach((q) => this.loft(solid, [X(q[0]), X(q[1])], () => sq(q[2]), () => CORE, this.shade(CORE, 1.1)));
    // plating on every armour face
    const xa = X(0.995), la = X(BT) - xa, bl = Math.hypot(BT * L, HW * 0.38), bw0 = HW * 0.62;
    [1, -1].forEach((dir) => {
      const buf = dir > 0 ? top : solid, gb = dir > 0 ? topGlow : glow, col = dir > 0 ? CAR : KEEL, rc = dir > 0 ? ROOF : this.shade(KEEL, 0.72);
      [1, -1].forEach((side) => {
        this.panels(buf, gb, rnd, [xa, dir * G, side * HW], [1, 0, 0], [0, dir, 0], [0, 0, side], la, HH - CH - G, 0.83, 0.31, col, { win: 0.3, fit: 0.08 });
        this.panels(buf, gb, rnd, [xa, dir * (HH - CH), side * HW], [1, 0, 0], [0, dir * Q, -side * Q], [0, dir * Q, side * Q], la, CH / Q, 1.667, 0.57, this.shade(col, dir > 0 ? 1.1 : 0.85), { fit: 0.12 });
        this.panels(buf, gb, rnd, [X(BT), dir * G, side * HW], [BT * L / bl, 0, -side * HW * 0.38 / bl], [0, dir, 0], [HW * 0.38 / bl, 0, side * BT * L / bl], bl, HH - CH - G, 0.5, 0.31, col, { win: 0.2 });
      });
      this.panels(buf, gb, rnd, [xa, dir * HH, -(HW - CH)], [1, 0, 0], [0, 0, 1], [0, dir, 0], la, 2 * (HW - CH), 0.83, 0.7, rc, { fit: 0.22 });
      this.panels(buf, gb, rnd, [X(0), dir * G, -bw0], [0, 0, 1], [0, dir, 0], [1, 0, 0], 2 * bw0, HH - CH - G, 0.6, 0.31, col, { win: 0.3 });
      // heavy armour bands at the three segment seams
      [0.25, 0.5, 0.75].forEach((t) => this.loft(buf, [X(t) + 0.2, X(t) - 0.2], () => { const w = HW + 0.09, h = HH + 0.07, c = CH + 0.03; return [[dir * (G - 0.06), -w], [dir * (h - c), -w], [dir * h, -(w - c)], [dir * h, w - c], [dir * (h - c), w], [dir * (G - 0.06), w], [dir * (G - 0.06), -w]]; },
        (i, j) => this.shade(col, [0.8, 0.95, 0.75, 0.95, 0.8, 0.4][j] * (dir > 0 ? 1 : 0.85)), this.shade(col, 0.6)));
      // paint: one red band near the bow, hazard yellow at the stern corners
      [1, -1].forEach((side) => {
        this.box(buf, X(0.13), dir * (G + HH - CH) / 2, side * (HW + 0.05), 0.5, HH - CH - G - 0.04, 0.08, RED);
        if (two) for (let i = 0; i < 5; i++) this.obox(buf, [X(0.995), dir * (HH - CH), side * HW], [1, 0, 0], [0, dir * Q, -side * Q], [0, dir * Q, side * Q], i * 0.14, i * 0.14 + 0.14, 0.03, CH / Q - 0.03, 0.085, 0.1, i % 2 ? this.shade(CORE, 0.8) : YEL);
      });
    });
    if (two) this.registry(top, 'DECREE 0340', X(0.732), G + 0.17, HW + 0.1, 0.28); else this.registry(top, 'DECREE 0212', X(0.735), G + 0.17, HW + 0.1, 0.28);
    // ===== The slot is only 18 m high: too low for a gun, right for everything else that must reach space. One job per bay between the seam bands' tie frames:
    // tank farm, hangar (2 squadrons), troop drop bay (welded shut on the Decree II), radiators by the engines. Thrusters are bolted on outside the armour, never cut into it. =====
    for (let side = -1; side <= 1; side += 2) {
      [0.25, 0.5, 0.75].forEach((t) => this.bay(solid, glow, 'frame', X(t), side * CI, side, 0.6, SY, SZ));
      this.bay(solid, glow, 'tank', bxd(0) - 0.3, side * CI, side, 0.8, SY, SZ); this.bay(solid, glow, 'main', bxd(0) - 0.3, side * CI, side, 0.8, SY, SZ);
      this.bay(solid, glow, 'hangar', bxd(1), side * CI, side, 0.96, SY, SZ);
      if (!two) { this.bay(solid, glow, 'hangar', bxd(2), side * CI, side, 0.96, SY, SZ); this.bay(solid, glow, 'rad', X(0.81), side * CI, side, 0.42, SY, SZ); }
      else { this.box(solid, bxd(2), 0, side * (HW - 0.03), 3.33, 2 * G + 0.1, 0.08, this.shade(CAR, 0.9)); for (let k = 0; k < 9; k++) this.box(solid, bxd(2) - 1.6 + k * 0.4, 0, side * (HW + 0.02), 0.05, 2 * G + 0.1, 0.04, this.shade(CAR, 1.25)); }
      for (let x = X(0.74); x < X(0.09); x += 0.4) this.box(glow, x, G - 0.05, side * (CI + 0.02), 0.06, 0.03, 0.02, WIN);
      // side thruster blisters low on the lower hull, bow and stern; one braking bell under each bow cheek; vertical pairs at the four corners, roof and underside
      [X(0.17), X(two ? 0.72 : 0.8)].forEach((x) => { this.wthr(solid, x, -(G + HH - CH) / 2, side * HW, side, 0.3, 2, KEEL); this.vthr(top, x - (two && x < 0 ? -1.6 : 0), HH, side * (HW - CH - 0.27), 1, 0.4, ROOF); this.vthr(solid, x, -HH, side * (HW - CH - 0.27), -1, 0.4, KEEL); });
      this.noz(solid, X(0.03), 0, side * 0.45, 'x', 1, G * 0.8, X(0) - X(0.03), false, [-G, G, -0.3, 0.3]); // braking bell in the slot at the bow: a thrust block fills the gap between the two hulls ahead of the core, the mouth flush with the bow face
    }
    // guns: 6 on the roof (two ahead, four outboard) on ring pedestals, 5 under the lower hull (two ahead, three outboard)
    const ring = (buf, x, y, z, up) => this.cylX(buf, x - 0.001, x + 0.001, y, z, 0, 0, 3, TUR, null, null) || this.box(buf, x, y + up * 0.03, z, 0.86, 0.06, 0.86, this.shade(TUR, 0.45));
    // heavy twins counted from total firepower: three on the roof, three under (the Decree II: three on the roof, one under, two on the engine block's shoulders). A blast plate under every muzzle; one director forward
    const gun = (buf, g, up) => { const y = up * HH; ring(buf, X(g[0]), y + up * 0.09, g[1], up); this.turret(buf, X(g[0]), y + up * 0.14, g[1], g[2], g[3], K, 2, TUR, up);
      if (g[2] === 'x') this.box(buf, X(g[0]) + g[3] * 0.6, y + up * 0.04, g[1], 0.6, 0.08, 0.7, this.shade(up > 0 ? ROOF : KEEL, 0.5)); else this.box(buf, X(g[0]), y + up * 0.04, g[1] + g[3] * 0.5, 0.7, 0.08, 0.4, this.shade(up > 0 ? ROOF : KEEL, 0.5)); };
    (two ? [[0.1, 0, 'x', 1]] : [[0.1, 0, 'x', 1], [0.375, -0.45, 'z', -1], [0.625, 0.45, 'z', 1]]).forEach((g) => gun(top, g, 1));
    gun(solid, [0.1, 0, 'x', 1], -1);
    // the broadside pair is wall-mounted on the upper hull's flank: the armour swells into a two-step boss, the mount's shelf stands on it, the shell trunk goes straight through to the magazine
    [1, -1].forEach((side) => { const xg = X(two ? 0.36 : 0.5), y0 = G + 0.015, y1 = HH - CH + 0.22, ym = (y0 + y1) / 2 + 0.005, D = 0.16, xs = [xg + 1.15, xg + 0.62, xg - 0.62, xg - 1.15], dd = [0.012, D, D, 0.012];
      // a faired blister the full height of the upper hull's wall, tapered fore and aft; its flat face carries the mount, well clear of the hangar slot underneath
      this.loft(top, xs, (i) => [[y0, side * (HW - 0.02)], [y1, side * (HW - 0.02)], [y1, side * (HW + dd[i])], [y0, side * (HW + dd[i])], [y0, side * (HW - 0.02)]], (i, j) => this.shade(CAR, [0.8, 1.1, 0.95, 0.6][j] || 1), this.shade(CAR, 0.8));
      this.box(top, xg, ym - 0.02, side * (HW + D + 0.02), 0.9, y1 - y0 - 0.1, 0.05, this.shade(CAR, 0.7)); [-0.5, 0.5].forEach((d) => this.box(top, xg + d, ym - 0.02, side * (HW + D + 0.03), 0.05, y1 - y0 - 0.04, 0.06, this.shade(GRB, 0.9)));
      this.mountGun(top, null, 'wtwin', xg, ym, side * (HW + D + 0.045), 'z', side, 0.146 * K, TUR); });
    this.director(top, X(0.2), HH, 0, 1, 'x', 1, 0.55, ROOF);
    this.frames(solid, null, [X(0.125), X(0.375), X(0.625)], -HH, 0.15, HW - CH, -1, KEEL, { k: 0.6, keel: true });
    // command deck: one squat step, starboard, aft; no masts
    const tx = X(two ? 0.76 : 0.9), tz = 0.4;
    this.box(top, tx, HH + 0.22, tz, 1.5, 0.3, 1.0, this.shade(ROOF, 0.85));
    this.box(top, tx, HH + 0.39, tz, 1.3, 0.04, 0.86, this.shade(ROOF, 0.6));
    this.box(top, tx - 0.3, HH + 0.45, tz, 0.4, 0.1, 0.4, this.shade(ROOF, 1.1));
    [-1, 1].forEach((s) => { for (let i = 0; i < 5; i++) this.box(topGlow, tx - 0.56 + i * 0.28, HH + 0.27, tz + s * 0.51, 0.16, 0.04, 0.02, WIN); });
    this.box(topGlow, tx + 0.76, HH + 0.27, tz, 0.02, 0.04, 0.8, WIN);
    // stern: see the two branches below
    const sx = -L / 2, engs = [[-0.7, -0.62, 0.64, 1.1], [0.7, -0.62, 0.64, 1.1]];
    if (!two) {
      // both hulls close into one full-height engine block with cut corners; the two engines sit one above the other on the centreline
      const oc = (y1, y0, w, c) => [[y1 - c, -w], [y1, -(w - c)], [y1, w - c], [y1 - c, w], [y0 + c, w], [y0, w - c], [y0, -(w - c)], [y0 + c, -w], [y1 - c, -w]];
      const Q2 = Math.SQRT1_2, cy1 = HH + 0.06, cy0 = -HH - 0.2, cw = HW + 0.05, cc = 0.42, cx0 = X(0.875), cxm = X(0.905), cx1 = sx - 0.3;
      this.loft(solid, [cx0, cxm, cx1], (i) => (i ? oc(cy1, cy0, cw, cc) : oc(HH, -HH, HW, CH)), (i, j) => this.shade(j < 3 ? CAR : KEEL, [1.12, 1.0, 1.12, 1.0, 0.8, 0.65, 0.8, 1.0][j]), this.shade(ENG, 0.7));
      this.loft(solid, [cxm + 0.1, cxm - 0.1], () => oc(cy1 + 0.05, cy0 - 0.05, cw + 0.06, cc + 0.02), (i, j) => this.shade(KEEL, [0.95, 0.82, 0.95, 0.85, 0.68, 0.55, 0.68, 0.85][j]), this.shade(KEEL, 0.6));
      const cl = cxm - 0.12 - cx1;
      [1, -1].forEach((side) => {
        this.panels(solid, glow, rnd, [cx1, cy0 + cc, side * cw], [1, 0, 0], [0, 1, 0], [0, 0, side], cl, cy1 - cy0 - 2 * cc, 0.55, 0.42, CAR, { fit: 0.15, win: 0.12 });
        [1, -1].forEach((dir) => this.panels(solid, glow, rnd, [cx1, dir > 0 ? cy1 - cc : cy0 + cc, side * cw], [1, 0, 0], [0, dir * Q2, -side * Q2], [0, dir * Q2, side * Q2], cl, cc / Q2, 0.8, 0.59, this.shade(dir > 0 ? CAR : KEEL, dir > 0 ? 1.08 : 0.88), { fit: 0.1 }));
        // a lit service slot where the hull's open band used to run, and hazard bars at the stern edge
        this.box(solid, cx1 + cl * 0.55, -0.04, side * (cw + 0.09), cl * 0.6, 0.3, 0.1, this.shade(CORE, 1.3));
        for (let k = 0; k < 4; k++) this.box(glow, cx1 + cl * 0.34 + k * cl * 0.14, -0.04, side * (cw + 0.145), 0.12, 0.04, 0.02, WARM);
        this.hazard(solid, [cx1 + 0.03, cy0 + cc + 0.05, side * (cw + 0.09)], [1, 0, 0], [0, 1, 0], [0, 0, side], 0.36, 0.46, 5, YEL, this.shade(CORE, 0.8));
        this.hazard(solid, [cx1 + 0.03, cy1 - cc - 0.51, side * (cw + 0.09)], [1, 0, 0], [0, 1, 0], [0, 0, side], 0.36, 0.46, 5, YEL, this.shade(CORE, 0.8));
      });
      this.panels(solid, glow, rnd, [cx1, cy1, -(cw - cc)], [1, 0, 0], [0, 0, 1], [0, 1, 0], cl, 2 * (cw - cc), 0.55, 0.52, ROOF, { fit: 0.2 });
      // a cut-corner frame round the stern face
      const xe = cx1 - 0.35;
      { const o = oc(cy1, cy0, cw, cc), n = oc(cy1 - 0.16, cy0 + 0.16, cw - 0.16, cc - 0.06);
        this.loft(solid, [cx1 + 0.1, xe], () => o, (i, j) => this.shade(KEEL, [1.15, 1.25, 1.15, 1.0, 0.8, 0.65, 0.8, 1.0][j]), null);
        this.loft(solid, [cx1, xe], () => n, () => this.shade(ENG, 0.6), null);
        for (let k = 0; k < 8; k++) this.quad(solid, [xe, o[k][0], o[k][1]], [xe, o[k + 1][0], o[k + 1][1]], [xe, n[k + 1][0], n[k + 1][1]], [xe, n[k][0], n[k][1]], this.shade(KEEL, 0.55)); }
      // two engines stacked, a yoke between them, and a finned radiator bank in each cheek
      const ec = (cy1 + cy0) / 2, eo = 0.68;
      [eo, -eo].forEach((d) => this.engine(solid, glow, cx1, ec + d, 0, 0.6, 1.25, ENG, JET));
      this.box(solid, cx1 - 0.2, ec, 0, 0.4, 0.16, 1.5, this.shade(GRB, 1.2));
      [1, -1].forEach((side) => {
        const zc = side * 1.03;
        this.box(solid, cx1 - 0.12, ec, zc, 0.24, 1.9, 0.5, this.shade(ENG, 0.8));
        for (let k = 0; k < 9; k++) this.box(solid, cx1 - 0.27, ec - 0.84 + k * 0.21, zc, 0.1, 0.07, 0.56, this.shade(GRB, 1.45));
        this.box(solid, cx1 - 0.28, ec, zc, 0.12, 1.96, 0.06, this.shade(GRB, 1.1));
        [0.9, -0.9].forEach((dyy) => this.box(glow, cx1 - 0.26, ec + dyy * 1.14, zc, 0.03, 0.05, 0.3, WARM));
      });
      this.box(solid, cx1 - 0.03, ec, 0, 0.06, cy1 - cy0 - 0.3, 2 * cw - 0.3, this.shade(ENG, 0.55));
    } else {
      // the refit's engine block: wider and far taller than the hull (about 160 m), two big engines low and two medium above
      const PUL = this.lin('#6b717b'), FACE = this.lin('#39414f'), Q2 = Math.SQRT1_2;
      const bx0 = X(0.8), bxm = X(0.845), bx1 = sx - 0.45, yb = -HH - 0.25, ym = HH + 0.33, yt = yb + 3.56, bw = HW + 0.22, bc = 0.45;
      const oc = (y1, y0, w, c) => [[y1 - c, -w], [y1, -(w - c)], [y1, w - c], [y1 - c, w], [y0 + c, w], [y0, w - c], [y0, -(w - c)], [y0 + c, -w], [y1 - c, -w]];
      // the hull swells into the block over a short ramp, keeping its cut corners
      this.loft(solid, [bx0, bxm, bx1], (i) => (i ? oc(ym, yb, bw, bc) : oc(HH, -HH, HW, CH)), (i, j) => this.shade(CAR, [1.1, 0.95, 1.1, 1.0, 0.8, 0.65, 0.8, 1.0][j]), this.shade(ENG, 0.7));
      this.loft(solid, [bxm + 0.14, bxm - 0.14], () => oc(ym + 0.07, yb - 0.07, bw + 0.08, bc + 0.03), (i, j) => this.shade(CAR, [0.9, 0.78, 0.9, 0.82, 0.65, 0.5, 0.65, 0.82][j]), this.shade(CAR, 0.6));
      const bl = bxm - 0.16 - bx1;
      [1, -1].forEach((side) => {
        this.panels(solid, glow, rnd, [bx1, yb + bc, side * bw], [1, 0, 0], [0, 1, 0], [0, 0, side], bl, ym - yb - 2 * bc, 0.83, 0.42, CAR, { win: 0.2, fit: 0.12 });
        [1, -1].forEach((dir) => this.panels(solid, glow, rnd, [bx1, dir > 0 ? ym - bc : yb + bc, side * bw], [1, 0, 0], [0, dir * Q2, -side * Q2], [0, dir * Q2, side * Q2], bl, bc / Q2, 1.3, 0.64, this.shade(dir > 0 ? CAR : KEEL, dir > 0 ? 1.08 : 0.9), { fit: 0.12 }));
        this.box(solid, bx1 + bl / 2, -0.02, side * (bw + 0.1), bl * 0.7, 0.34, 0.12, this.shade(CORE, 1.3));
        for (let k = 0; k < 6; k++) this.box(solid, bx1 + bl * 0.2 + k * bl * 0.12, -0.02, side * (bw + 0.17), 0.05, 0.34, 0.05, this.shade(GRB, 1.5));
        for (let k = 0; k < 5; k++) this.box(glow, bx1 + bl * 0.26 + k * bl * 0.12, -0.02, side * (bw + 0.165), 0.14, 0.04, 0.02, WARM);
        this.hazard(solid, [bx1 + 0.04, yb + bc + 0.06, side * (bw + 0.09)], [1, 0, 0], [0, 1, 0], [0, 0, side], 0.42, 0.5, 5, YEL, this.shade(CORE, 0.8));
      });
      this.panels(top, topGlow, rnd, [bx1, ym, -(bw - bc)], [1, 0, 0], [0, 0, 1], [0, 1, 0], bl, 2 * (bw - bc), 0.83, 0.62, ROOF, { fit: 0.2 });
      // a narrower dorsal housing with a raked front carries the block up to about 160 m
      this.wedge(top, bxm - 0.25, bx1 + 0.12, ym, yt - 0.14, 0.72, { f: 0.6, r: 0.12, s: 0.16 }, this.shade(ROOF, 0.92));
      this.wedge(top, bxm - 1.1, bx1 + 0.4, yt - 0.14, yt, 0.4, { f: 0.2, r: 0.08, s: 0.08 }, this.shade(ROOF, 1.05));
      [1, -1].forEach((side) => { for (let k = 0; k < 5; k++) this.box(top, bx1 + 0.7 + k * 0.22, ym + 0.22, side * 0.67, 0.12, 0.2, 0.06, this.shade(CORE, 1.5)); });
      // a frame with cut corners round the engines, as on the Edict
      { const o = oc(ym, yb, bw, bc), n = oc(ym - 0.24, yb + 0.24, bw - 0.24, bc - 0.08), xe = bx1 - 0.75;
        this.loft(solid, [bx1 + 0.2, xe], () => o, (i, j) => this.shade(KEEL, [1.1, 1.2, 1.1, 1.0, 0.8, 0.65, 0.8, 1.0][j]), null);
        this.loft(solid, [bx1, xe], () => n, () => this.shade(ENG, 0.6), null);
        for (let k = 0; k < 8; k++) this.quad(solid, [xe, o[k][0], o[k][1]], [xe, o[k + 1][0], o[k + 1][1]], [xe, n[k + 1][0], n[k + 1][1]], [xe, n[k][0], n[k][1]], this.shade(KEEL, 0.55)); }
      const e2 = [[-0.78, -0.62, 0.68, 1.25], [0.78, -0.62, 0.68, 1.25], [-0.66, 0.78, 0.46, 0.95], [0.66, 0.78, 0.46, 0.95]];
      e2.forEach((e) => this.engine(solid, glow, bx1, e[1], e[0], e[2], e[3], ENG, JET));
      this.engineBlock(solid, glow, rnd, bx1 - 0.02, 1.2, bw - 0.4, e2.map((e) => [e[0], e[1] - 0.05, e[2]]), GRB, WARM, 0);
      // turrets on the stern at last: two on the block's shoulders facing aft, and a pulse dome on the housing
      [-1, 1].forEach((sd) => { const zc = sd * (bw - bc / 2 - 0.02), xs = bx1 + 0.85; // each aft turret stands on a sponson that fills the block's cut corner: a full level seat on the 45 degree slope, braced below, fed by a shell trunk from the dorsal housing
        this.box(top, xs, ym - bc / 2 - 0.02, zc, 1.1, bc + 0.16, bc + 0.3, this.shade(CAR, 0.92)); this.box(top, xs, ym + 0.08, zc, 0.95, 0.06, bc + 0.2, this.shade(TUR, 0.45));
        [-1, 1].forEach((q) => this.wedge(top, xs + q * 0.55 + 0.06, xs + q * 0.55 - 0.06, ym - bc - 0.1, ym - bc - 0.5, 0.2, { zc: sd * (bw + 0.02), s: 0.2 }, this.shade(CAR, 0.75)));
        this.duct(top, xs, sd * 0.7, xs, sd * (bw - bc - 0.2), ym, 1, 0.22, 0.1, this.shade(ROOF, 0.55));
        this.turret(top, xs, ym + 0.11, zc, 'x', -1, K, 2, TUR, 1); });
      this.mountGun(top, topGlow, 'pulse', bx1 + 1.2, yt, 0, 'x', -1, 0.044, PUL);
      [0.35, 0.6].forEach((t) => this.mountGun(solid, glow, 'pulse', X(t), -HH, 0, 'x', 1, 0.044, PUL, -1)); // two more pulse domes under the hull
      // short screen-emitter masts along the roof
      [0.25, 0.5, 0.68].forEach((t) => [-0.85, 0.85].forEach((z) => { const x = X(t) + 0.45, y = HH;
        this.box(top, x, y + 0.085, z, 0.56, 0.09, 0.34, this.shade(GRB, 0.9)); this.box(top, x, y + 0.14, z, 0.44, 0.02, 0.24, this.lin('#9ba1aa')); this.box(top, x, y + 0.152, z, 0.03, 0.012, 0.24, this.shade(GRB, 0.9)); })); // flush framed emitter plates, not posts
    }
    [top, topGlow].forEach((b) => { for (let k = 1; k < b.p.length; k += 3) b.p[k] += dy; });
    [[solid, top], [glow, topGlow]].forEach((q) => { q[0].p = q[0].p.concat(q[1].p); q[0].c = q[0].c.concat(q[1].c); });
    return { solid, glow };
  }

  // ---------- the Statute (draft 1, from Paul's reference picture of 2026-12-07 and the lore's Statute row) ----------
  // 700 x 130 x 100 m, the oldest hull in service: no segments, one continuous box of riveted plates in overlapping courses.
  // Heavy guns only, 40 fore / 20 aft / 70 a side -> 7 twin mounts: 2 on the flank pods each side, 2 on the roof ahead of the bridge, 1 aft.
  buildStatute(lift, sub, gr) { // gr = the Grudge: a Statute stolen by the Collective and re-engineered: paint stripped, keel trussed, Hand guns and bridge replaced
    // sub = the Subpoena: a Statute pulled from the reserve yards and rebuilt round a revolving gravity ring
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, top = { p: [], c: [] }, topGlow = { p: [], c: [] };
    const rnd = this.rng(142);
    const L = 15.56, HW = 1.45, HH = 1.1, CH = 0.36, K = 0.37, Q = Math.SQRT1_2;
    const CAR = this.lin(gr ? '#5c5d5c' : '#62666d'), ROOF = this.lin(gr ? '#666763' : '#6c7077'), KEEL = this.lin(gr ? '#4b4c4c' : '#50545b'), CORE = this.lin('#23272e'), GRB = this.lin('#444a55');
    const TUR = this.lin('#7f858e'), ENG = this.lin('#3f444d'), RED = this.lin('#a8443c'), YEL = this.lin('#d9a514'), WARM = this.lin('#ffd9a0'), JET = this.lin('#f4f7ff'), WIN = this.lin('#ffe9b8');
    const X = (t) => L / 2 - t * L, dy = lift ? 2 : 0;
    const oct = (hy, hz, c) => [[hy - c, -hz], [hy, -(hz - c)], [hy, hz - c], [hy - c, hz], [-(hy - c), hz], [-hy, hz - c], [-hy, -(hz - c)], [-(hy - c), -hz], [hy - c, -hz]];
    // THE WAIST TRENCH. The Statute is where the Hand's trench began: one box hull with a gallery cut along each flank, 32 m high and 22 m deep, closed at both ends.
    // The armour was to have no holes, so what must reach space was moved out of hatches and into the gallery. Later classes deepened the cut until the hull became two.
    const G = 0.36, DP = 0.5, CI = HW - DP, T0 = 0.11, T1 = 0.93, SY = G / 0.9, SZ = DP / 0.98, HDm = 1.5 * SZ, hA = 0.465, hB = 0.625;
    const half = (dir) => [[dir * G, -HW], [dir * (HH - CH), -HW], [dir * HH, -(HW - CH)], [dir * HH, HW - CH], [dir * (HH - CH), HW], [dir * G, HW], [dir * G, -HW]];
    this.loft(solid, [X(0), X(1)], () => half(1), (i, j) => this.shade(CAR, [1.0, 1.1, 1.1, 1.1, 1.0, 0.45][j]), this.shade(CAR, 0.8));
    this.loft(solid, [X(0), X(1)], () => half(-1), (i, j) => this.shade(CAR, [0.8, 0.65, 0.8, 0.65, 0.8, 0.45][j]), this.shade(CAR, 0.8));
    this.box(solid, 0, 0, 0, L, 2 * G, 0.3, CORE);
    [1, -1].forEach((side) => [[0, T0, HW - 0.002, CAR], [T0, hA, CI, CORE], [hA, hB, side > 0 && !sub ? CI - HDm : CI, CORE], [hB, T1, CI, CORE], [T1, 1, HW - 0.002, CAR]].forEach((q) => this.box(solid, (X(q[0]) + X(q[1])) / 2, 0, side * q[2] / 2, X(q[0]) - X(q[1]), 2 * G, q[2], q[3])));
    // riveted plates in overlapping courses on every face; no seams, no frame rings
    const xa = X(0.995), la = X(0.005) - xa, o = { riv: true, course: true };
    [1, -1].forEach((side) => {
      [G, -(HH - CH)].forEach((y0) => this.panels(solid, glow, rnd, [xa, y0, side * HW], [1, 0, 0], [0, 1, 0], [0, 0, side], la, HH - CH - G, 0.95, 0.5, CAR, o));
      this.panels(solid, glow, rnd, [xa, -G, side * HW], [1, 0, 0], [0, 1, 0], [0, 0, side], X(T1) - xa, 2 * G, 0.95, 0.5, CAR, o); this.panels(solid, glow, rnd, [X(T0), -G, side * HW], [1, 0, 0], [0, 1, 0], [0, 0, side], X(0.005) - X(T0), 2 * G, 0.95, 0.5, CAR, o);
      // the gallery's bays, bow to stern, split by tie frames. Statute: side thrusters, tank farm, [gun pod over the gallery], hangar cut into the core to starboard / boat rack to port, [director pod], radiators by the engines, side thrusters.
      // Subpoena: side thrusters, tank farm, boat rack, supply dock for the ring's crew, two radiator bays under the ring it powers, side thrusters
      (sub ? [[T0, 0.2, 'thr'], [0.2, 0.335, 'tank'], [0.335, hA, 'boats'], [hA, hB, 'dock'], [hB, 0.755, 'rad'], [0.755, 0.84, 'rad'], [0.84, T1, 'thr']]
        : [[T0, 0.2, 'thr'], [0.2, 0.335, 'tank'], [0.335, hA, 'pod'], [hA, hB, side > 0 ? 'hangar' : 'boats'], [hB, 0.755, 'pod'], [0.755, 0.84, 'rad'], [0.84, T1, 'thr']]).forEach((b, k) => { const xm = (X(b[0]) + X(b[1])) / 2, len = X(b[0]) - X(b[1]);
        if (k) this.bay(solid, glow, 'frame', X(b[0]), side * CI, side, 0.6, SY, SZ);
        if (b[2] === 'thr') { const rr = G * (this._hand ? 0.47 : 0.78), d = Math.min(0.42, len / 2 - rr * 1.25); [-1, 1].forEach((q) => this.noz(solid, xm + q * d, 0, side * CI, 'z', side, rr, DP, false, [-G, G, -d - 0.02, d + 0.02])); // two bells in a thrust block that fills the gallery: mouths flush with the flank
          [-1, 1].forEach((q) => this.box(solid, xm + q * (2 * d + 0.12), 0, side * (HW - 0.02), 0.05, 2 * G - 0.1, 0.04, YEL)); }
        else if (b[2] !== 'pod') this.bay(solid, glow, b[2], xm, side * CI, side, len / 3.333, SY, SZ); });
      this.box(solid, (X(0.2) + X(0.87)) / 2, G - 0.07, side * (CI + 0.05), X(0.2) - X(0.87), 0.05, 0.05, this.lin('#9ba1aa')); // propellant main from the tank farm to both thruster bays
      [1, -1].forEach((dir) => this.panels(solid, glow, rnd, [xa, dir * (HH - CH), side * HW], [1, 0, 0], [0, dir * Q, -side * Q], [0, dir * Q, side * Q], la, CH / Q, 1.3, 0.51, this.shade(dir > 0 ? CAR : KEEL, dir > 0 ? 1.08 : 0.9), o));
    });
    [1, -1].forEach((dir) => this.panels(solid, glow, rnd, [xa, dir * HH, -(HW - CH)], [1, 0, 0], [0, 0, 1], [0, dir, 0], la, 2 * (HW - CH), 0.95, 0.55, dir > 0 ? ROOF : this.shade(KEEL, 0.8), Object.assign({ fit: dir > 0 ? 0.05 : 0.12 }, o)));
    this.panels(solid, glow, rnd, [X(0), -(HH - CH), -HW], [0, 0, 1], [0, 1, 0], [1, 0, 0], 2 * HW, 2 * (HH - CH), 0.72, 0.5, CAR, o);
    // one red band near the bow, round the whole section
    if (!gr) { const xr = X(0.075), w = 0.5, n = 0.085;
      [1, -1].forEach((side) => { this.box(solid, xr, 0, side * (HW + n / 2), w, 2 * (HH - CH), n, RED); [1, -1].forEach((dir) => this.obox(solid, [xr - w / 2, dir * (HH - CH), side * HW], [1, 0, 0], [0, dir * Q, -side * Q], [0, dir * Q, side * Q], 0, w, 0, CH / Q, 0, n, RED)); });
      this.box(solid, xr, HH + n / 2, 0, w, n, 2 * (HW - CH), RED); }
    if (gr) this.registry(solid, 'GRUDGE', X(0.3), G + 0.03, HW + 0.085, 0.32, '#c9c7bd'); else if (sub) this.registry(solid, 'SUBPOENA 0117', X(0.335), G + 0.04, HW + 0.085, 0.28); else this.registry(solid, 'STATUTE 0031', X(0.328), G + 0.04, HW + 0.085, 0.28);
    // vent grilles on the roof
    [[0.14, -0.45], [0.14, 0.45], [0.2, -0.45], [0.2, 0.45], [0.72, -0.45], [0.72, 0.45], [0.865, -0.5]].forEach((v) => { this.box(top, X(v[0]), HH + 0.1, v[1], 0.8, 0.04, 0.7, this.shade(ROOF, 0.75)); for (let i = 0; i < 6; i++) this.box(top, X(v[0]) - 0.3 + i * 0.12, HH + 0.125, v[1], 0.06, 0.02, 0.6, this.shade(CORE, 0.9)); });
    // armoured sponson pods bolted along both flanks, a heavy turret on each
    if (!sub && !gr) [1, -1].forEach((side) => [0.4, 0.69].forEach((t) => {
      const zc = side * (HW + 0.36);
      this.box(solid, X(t), -0.05, zc, 1.9, 0.8, 0.72, this.shade(CAR, 0.95));
      this.box(solid, X(t), -0.6, side * (HW + 0.22), 1.5, 0.3, 0.44, this.shade(KEEL, 0.9));
      this.box(solid, X(t), 0.38, zc, 1.6, 0.06, 0.6, this.shade(CAR, 0.7));
      [-0.8, 0.8].forEach((dx) => this.box(solid, X(t) + dx, -0.05, side * (HW + 0.74), 0.16, 0.6, 0.06, this.shade(CAR, 0.75)));
      for (let i = 0; i < 9; i++) [0.28, -0.38].forEach((y) => this.box(solid, X(t) - 0.8 + i * 0.2, y, side * (HW + 0.73), 0.04, 0.04, 0.02, this.shade(CAR, 1.5)));
      if (t < 0.5) { this.box(solid, X(t), -0.05, side * (HW + 0.74), 1.1, 0.66, 0.06, this.shade(CAR, 0.6)); this.mountGun(solid, null, 'wtwin', X(t), -0.05, side * (HW + 0.77), 'z', side, 0.146 * K, TUR); } // the forward pod carries the broadside gun, with a blast plate on its face
      else this.director(top, X(t), 0.41, zc, 1, 'z', side, 0.6, CAR); // the after pod carries that flank's fire-control director
    }));
    // guns counted from total firepower: four twins. One on the roof ahead of the bridge, one aft, one on each forward flank pod. A blast plate under each muzzle
    if (!sub && !gr) { this.turret(top, X(0.3), HH + 0.08, 0, 'x', 1, K, 2, TUR, 1); this.box(top, X(0.3) + 0.6, HH + 0.05, 0, 0.6, 0.06, 0.7, this.shade(ROOF, 0.5));
      this.turret(top, X(0.92), HH + 0.08, 0, 'x', -1, K, 2, TUR, 1); this.box(top, X(0.92) - 0.6, HH + 0.05, 0, 0.6, 0.06, 0.7, this.shade(ROOF, 0.5));
      }
    // the magazine sits under the bridge: an armoured shell trunk runs along the roof from the bridge block to each roof gun, and across the roof and down the wall to each gun pod
    if (!sub) { const TRK = this.shade(ROOF, 0.55); this.duct(top, X(0.54) + 1.6, 0, X(0.3) - 0.3, 0, HH, 1, 0.28, 0.13, TRK); this.duct(top, X(0.54) - 1.6, 0, X(0.92) + 0.3, 0, HH, 1, 0.28, 0.13, TRK);
      [1, -1].forEach((side) => { this.duct(top, X(0.4), 0, X(0.4), side * (HW - CH), HH, 1, 0.28, 0.13, TRK); this.box(top, X(0.4), HH - CH / 2 + 0.03, side * (HW - CH / 2 + 0.03), 0.2, 0.14, 0.14, TRK); this.box(solid, X(0.4), (0.41 + HH - CH) / 2, side * (HW + 0.05), 0.2, HH - CH - 0.41, 0.1, TRK); }); }
    // thrusters, bolted on outside the old riveted shell: side blisters at bow and stern, two braking bells on the bow face, vertical pairs at the four corners above and below
    [1, -1].forEach((side) => {
      [X(0.035), X(0.955)].forEach((x) => { this.vthr(top, x, HH, side * (HW - CH - 0.27), 1, 0.4, ROOF); this.vthr(solid, x, -HH, side * (HW - CH - 0.27), -1, 0.4, KEEL); });
      this.bthr(solid, X(0) + 0.24, 0, side * 0.85, 1, 0.4, 1, CAR); });
    // bridge block amidships: low, stepped, a row of lit ports along its top; no tower, no mast
    const bx = X(0.54);
    if (gr) { // ---- what the Collective did to it. Nothing is hidden and nothing is crude: every change answers a fault of the old ship
      const STEEL = this.lin('#5e5f5f'), RUST = this.lin('#684838'), PALE = this.lin('#9c9a90'), DARK = this.lin('#1b1c1e'), RAIL = this.lin('#494b4d'), CAP = this.lin('#85867f'), GUN = this.lin('#74777a'), COLD = this.lin('#dfe9ff');
      const bar = (buf, p, q, t, col) => { const d = [q[0] - p[0], q[1] - p[1], q[2] - p[2]], Ln = Math.hypot(d[0], d[1], d[2]), A = [d[0] / Ln, d[1] / Ln, d[2] / Ln];
        const up = Math.abs(A[1]) > 0.9 ? [0, 0, 1] : [0, 1, 0]; let B = [A[1] * up[2] - A[2] * up[1], A[2] * up[0] - A[0] * up[2], A[0] * up[1] - A[1] * up[0]]; const bl = Math.hypot(B[0], B[1], B[2]); B = [B[0] / bl, B[1] / bl, B[2] / bl];
        const N = [A[1] * B[2] - A[2] * B[1], A[2] * B[0] - A[0] * B[2], A[0] * B[1] - A[1] * B[0]]; this.obox(buf, p, A, B, N, 0, Ln, -t / 2, t / 2, -t / 2, t / 2, col); };
      // 1. the keel was tired: two strongback trusses along the roof carry the hull from bow to stern. This is what you see from above
      { const x0 = X(0.07), x1 = X(0.9), zt = 0.93, n = 14, dx = (x0 - x1) / n;
        [1, -1].forEach((dir) => { const buf = dir > 0 ? top : solid, yb = dir * HH, yt = dir * (HH + 0.5);
          [1, -1].forEach((sd) => { this.box(buf, (x0 + x1) / 2, yt, sd * zt, x0 - x1, 0.1, 0.1, RAIL); this.box(buf, (x0 + x1) / 2, yb + dir * 0.05, sd * zt, x0 - x1 + 0.3, 0.08, 0.16, this.shade(RAIL, 0.85));
            for (let k = 0; k <= n; k++) { const x = x0 - k * dx; this.box(buf, x, (yt + yb) / 2, sd * zt, 0.08, 0.5, 0.08, RAIL); if (k < n) bar(buf, [x, k % 2 ? yt : yb + dir * 0.06, sd * zt], [x - dx, k % 2 ? yb + dir * 0.06 : yt, sd * zt], 0.06, this.shade(RAIL, 0.85)); }
            [x0 + 0.1, x1 - 0.1].forEach((x) => this.box(buf, x, yb + dir * 0.14, sd * zt, 0.5, 0.2, 0.3, CAP)); }); // anchor blocks at both ends
          for (let k = 0; k <= n; k += 2) { const x = x0 - k * dx; if (dir < 0 || Math.abs(x - bx) > 1.5) this.box(buf, x, yt, 0, 0.07, 0.07, 2 * zt, this.shade(RAIL, 0.9)); } }); } // cross ties; on the roof left out over the bridge
      // 2. the Hand's bridge was a lit box on the roof: cut off. A sloped armoured citadel between the trusses, slits only
      this.wedge(top, bx + 1.5, bx - 1.3, HH, HH + 0.46, 0.8, { f: 0.6, r: 0.3, s: 0.2 }, CAP);
      this.box(top, bx - 0.1, HH + 0.48, 0, 1.5, 0.05, 1.0, RAIL);
      [1, -1].forEach((sd) => { for (let i = 0; i < 5; i++) this.box(topGlow, bx + 0.3 - i * 0.2, HH + 0.33, sd * 0.69, 0.12, 0.04, 0.02, COLD); });
      // 3. the Hand's turrets: replaced with armoured drums. One on the roof forward, one aft, and one wall twin a flank in a casemate that stands across the gallery
      // the roof guns stand on armoured barbette towers taller than the trusses, so they traverse and fire over the rails on every bearing
      [[0.3, 1], [0.92, -1]].forEach((g) => { const x = X(g[0]), ty = HH + 0.66;
        this.wedge(top, x + 0.5, x - 0.5, HH, ty, 0.5, { f: 0.1, r: 0.1, s: 0.1 }, this.shade(CAP, 0.85)); this.box(top, x, ty + 0.02, 0, 0.84, 0.05, 0.84, RAIL);
        [1, -1].forEach((sd) => this.box(top, x, HH + 0.3, sd * 0.7, 0.5, 0.1, 0.5, this.shade(RAIL, 0.9))); // the tower is tied into both trusses
        { const l = Math.hypot(0.66, 0.1), c = 0.66 / l, t = 0.1 / l, d = g[1]; // bolted slabs on all four faces, corner posts, a roller-path collar under the drum
          [1, -1].forEach((sd) => { this.panels(top, topGlow, rnd, [x - 0.4, HH, sd * 0.5], [1, 0, 0], [0, c, -sd * t], [0, t, sd * c], 0.8, l, 0.4, 0.33, CAP, { riv: 1, course: 1 });
            [1, -1].forEach((e) => bar(top, [x + e * 0.5, HH, sd * 0.5], [x + e * 0.4, ty, sd * 0.4], 0.09, RAIL));
            // knee braces from the tower's shoulders down to the truss chords: the gun's recoil goes into the strongbacks
            [0.3, -0.3].forEach((dx) => bar(top, [x + dx, ty - 0.12, sd * 0.42], [x + dx * 1.6, HH + 0.5, sd * 0.93], 0.07, RAIL)); });
          [1, -1].forEach((e) => this.panels(top, topGlow, rnd, [x + e * 0.5, HH, -0.4], [0, 0, 1], [-e * t, c, 0], [e * c, t, 0], 0.8, l, 0.4, 0.33, this.shade(CAP, e * d > 0 ? 1.05 : 0.85), { riv: 1, course: 1 }));
          this.cylX(top, x - 0.001, x + 0.001, ty, 0, 0.01, 0.01, 4, RAIL, null, null);
          this.box(top, x, ty + 0.045, 0, 0.92, 0.04, 0.92, DARK); this.box(top, x, ty + 0.075, 0, 0.7, 0.03, 0.7, PALE);
          // behind the gun: the shell hoist trunk up the back face from the magazine under the roof, and the crew hatch with its rungs beside it
          const bx0 = x - d * 0.5; bar(top, [bx0 - d * 0.1, HH, 0.16], [bx0 + d * 0.02, ty, 0.16], 0.2, RUST); this.box(top, bx0 - d * 0.16, HH + 0.06, 0.16, 0.3, 0.12, 0.3, this.shade(STEEL, 0.8));
          this.obox(top, [bx0, HH + 0.1, -0.3], [0, 0, 1], [d * t, c, 0], [-d * c, t, 0], 0, 0.2, 0, 0.32, 0.085, 0.11, DARK);
          for (let k = 0; k < 5; k++) this.obox(top, [bx0, HH, -0.3], [0, 0, 1], [d * t, c, 0], [-d * c, t, 0], 0.04, 0.16, 0.46 + k * 0.045, 0.475 + k * 0.045, 0.085, 0.12, YEL);
          // a slit-fronted local director on the forward shoulder, so the gun can fight if the citadel is hit
          this.box(top, x + d * 0.3, ty + 0.0, -0.47, 0.22, 0.2, 0.14, this.shade(STEEL, 0.9)); this.box(topGlow, x + d * 0.415, ty + 0.03, -0.47, 0.01, 0.03, 0.09, COLD); }
        this.mountGun(top, topGlow, 'cheavy', x, ty + 0.09, 0, 'x', g[1], 0.05, GUN); });
      [1, -1].forEach((side) => { const x = X(0.4), zf = HW + 0.3;
        this.box(solid, x, 0.02, side * (HW + 0.15), 1.5, 1.3, 0.3, this.shade(STEEL, 0.8)); this.box(solid, x, 0.02, side * (zf - 0.02), 1.2, 1.0, 0.1, CAP);
        [-0.8, 0.8].forEach((dx) => { this.box(solid, x + dx, 0.02, side * (HW + 0.12), 0.1, 1.5, 0.24, RAIL); });
        this.mountGun(solid, glow, 'wcheavy', x, 0.02, side * (zf + 0.03), 'z', side, 0.05, GUN);
        // 4. the after pod position: the Hand's director pod is gone; a welded doubler plate closes the old mounting, in different steel
        this.box(solid, X(0.69), 0.55, side * (HW + 0.09), 1.6, 0.34, 0.03, RUST); this.box(solid, X(0.69), -0.55, side * (HW + 0.09), 1.6, 0.34, 0.03, this.shade(RUST, 0.85));
        [-0.82, 0.82].forEach((dx) => [0.55, -0.55].forEach((y) => this.box(solid, X(0.69) + dx, y, side * (HW + 0.1), 0.04, 0.38, 0.04, PALE))); });
      // 5. battle repairs: doubler plates over the old rivets where the mutiny's fire went in, each framed by its weld
      [[0.12, 0.55, 1, 1.2], [0.26, -0.55, -1, 1.1], [0.8, 0.55, -1, 1.2], [0.6, -0.55, 1, 1.5]].forEach((q, k) => { const c = k % 2 ? PALE : RUST; this.box(solid, X(q[0]), q[1], q[2] * (HW + 0.09), q[3], 0.34, 0.03, this.shade(c, 0.8));
        [-1, 1].forEach((e) => this.box(solid, X(q[0]) + e * q[3] / 2, q[1], q[2] * (HW + 0.1), 0.04, 0.38, 0.04, this.shade(STEEL, 1.3))); });
      this.box(top, X(0.15), HH + 0.03, -0.3, 1.1, 0.03, 0.9, this.shade(RUST, 0.9)); this.box(top, X(0.8), HH + 0.03, 0.25, 1.3, 0.03, 0.8, this.shade(PALE, 0.75));
    } else {
    this.box(top, bx, HH + 0.2, 0, 3.2, 0.32, 2.0, this.shade(ROOF, 0.85));
    this.box(top, bx - 0.1, HH + 0.5, 0, 2.2, 0.3, 1.4, this.shade(ROOF, 0.95));
    this.box(top, bx - 0.1, HH + 0.67, 0, 1.6, 0.06, 1.0, this.shade(ROOF, 0.7));
    [-1, 1].forEach((sd) => { for (let i = 0; i < 12; i++) this.box(topGlow, bx - 0.1 - 0.99 + i * 0.18, HH + 0.56, sd * 0.71, 0.09, 0.05, 0.02, WIN); [-1.3, -0.5, 0.5, 1.3].forEach((dx) => this.box(top, bx + dx, HH + 0.16, sd * 1.03, 0.4, 0.24, 0.08, this.shade(ROOF, 0.7))); });
    for (let i = 0; i < 7; i++) this.box(topGlow, bx + 1.01, HH + 0.56, -0.54 + i * 0.18, 0.02, 0.05, 0.09, WIN);
    }
    // stern: a chamfered block with four round engines in a 2x2 square
    const sx = -L / 2, engs = [[-0.66, 0.5, 0.47, 0.45], [0.66, 0.5, 0.47, 0.45], [-0.66, -0.5, 0.47, 0.45], [0.66, -0.5, 0.47, 0.45]];
    this.loft(solid, [sx + 0.2, sx - 0.5], () => oct(HH + 0.05, HW + 0.05, CH + 0.02), (i, j) => this.shade(KEEL, [1.0, 0.9, 1.0, 0.9, 0.75, 0.6, 0.75, 0.9][j]), this.shade(ENG, 0.7));
    engs.forEach((e) => this.engine(solid, glow, sx - 0.3, e[1], e[0], e[2], e[3], ENG, JET));
    let ring = null;
    if (sub) {
      // ---- the refit: small guns only, screen masts, sensor masts, and the gravity ring round the after half
      const kh = 0.26, kl = 0.17, re = HW - CH - 0.22;
      this.turret(top, X(0.1), HH + 0.08, 0, 'x', 1, kh, 2, TUR, 1);
      this.laser(top, X(0.025), HH + 0.08, 0, 'x', 1, kl, 2, TUR, 1);
      [1, -1].forEach((side) => {
        [0.2, 0.62].forEach((t) => this.laser(top, X(t), HH + 0.08, side * (re + 0.06), 'z', side, kl, 2, TUR, 1));
        this.box(top, X(0.44), HH + 0.17, side * re, 0.42, 0.2, 0.42, this.lin('#6b717b')); this.box(topGlow, X(0.44), HH + 0.275, side * re, 0.26, 0.02, 0.26, this.lin('#39414f'));
      });
      // four short square screen masts on the roof ahead of the bridge
      [0.33, 0.4].forEach((t) => [-0.55, 0.55].forEach((z) => { const x = X(t), y = HH + 0.06;
        this.box(top, x, y + 0.025, z, 0.6, 0.09, 0.36, this.shade(GRB, 0.9)); this.box(top, x, y + 0.08, z, 0.48, 0.02, 0.26, this.lin('#9ba1aa')); this.box(top, x, y + 0.092, z, 0.03, 0.012, 0.26, this.shade(GRB, 0.9)); })); // flush framed emitter plates, not posts
      // a cluster of short sensor masts on the bridge
      if (!this._hand) [[-0.5, -0.3, 0.55], [-0.62, 0.05, 0.8], [-0.4, 0.3, 0.45], [-0.75, -0.15, 0.35], [-0.78, 0.28, 0.6]].forEach((m) => { this.box(top, bx + m[0], HH + 0.74, m[1], 0.09, 0.08, 0.09, this.shade(GRB, 1.3)); this.box(top, bx + m[0], HH + 0.78 + m[2] / 2, m[1], 0.03, m[2], 0.03, this.shade(GRB, 1.8)); if (m[2] > 0.5) this.box(top, bx + m[0], HH + 0.78 + m[2] * 0.7, m[1], 0.035, 0.03, 0.2, this.shade(GRB, 1.6)); });
      // four thick pylons set diagonally, cable runs down each, a hazard-yellow band at each base; the ring stands clear of the hull on them
      const xr = X(0.74), RO = 3.333, RI = 2.778, RW = 0.5, NEW = this.lin('#80858e'), NEWD = this.lin('#5b6069');
      [[1, 1], [1, -1], [-1, 1], [-1, -1]].forEach((d) => { const O = [xr, 0, 0], A = [1, 0, 0], N = [0, d[0] * Q, d[1] * Q], B = [0, -d[1] * Q, d[0] * Q];
        this.obox(solid, O, A, B, N, -0.46, 0.46, -0.36, 0.36, 1.3, 1.66, this.shade(CAR, 0.85));
        this.obox(solid, O, A, B, N, -0.39, 0.39, -0.3, 0.3, 1.66, 1.76, YEL);
        for (let k = 0; k < 4; k++) this.obox(solid, O, A, B, N, -0.395 + k * 0.2, -0.295 + k * 0.2, -0.305, 0.305, 1.66, 1.76, this.shade(CORE, 0.8));
        this.obox(solid, O, A, B, N, -0.32, 0.32, -0.24, 0.24, 1.76, 2.56, NEWD);
        [1.95, 2.2, 2.42].forEach((n) => this.obox(solid, O, A, B, N, -0.35, 0.35, -0.27, 0.27, n, n + 0.06, this.shade(NEW, 0.9)));
        [-0.14, 0.14].forEach((b) => [-1, 1].forEach((s) => this.obox(solid, O, A, B, N, s * 0.32, s * 0.37, b - 0.04, b + 0.04, 1.5, 2.56, this.shade(CORE, 1.1))));
        this.obox(solid, O, A, B, N, -0.5, 0.5, -0.34, 0.34, 2.54, RI - 0.05, this.shade(NEWD, 0.8));
        this.obox(glow, O, A, B, N, -0.52, 0.52, -0.05, 0.05, 2.6, 2.64, this.lin('#e4ecff')); });
      // the ring: a thick flat band of armoured plate segments, newer and cleaner than the hull, inner face glowing dull red; built round its own
      // centre so the canvas can turn it
      const rs = { p: [], c: [] }, rg = { p: [], c: [] }, NS = 28, GLO = this.lin('#c2402c');
      const P = (r, a, x) => [x, r * Math.cos(a), r * Math.sin(a)];
      const band = (buf, r0, r1, x0, x1, a0, a1, cs) => { // one curved slab; cs = colours [outer, inner, fore, aft]
        const n = 2; for (let k = 0; k < n; k++) { const b0 = a0 + (a1 - a0) * k / n, b1 = a0 + (a1 - a0) * (k + 1) / n;
          this.quad(buf, P(r1, b0, x0), P(r1, b1, x0), P(r1, b1, x1), P(r1, b0, x1), cs[0]); this.quad(buf, P(r0, b0, x0), P(r0, b1, x0), P(r0, b1, x1), P(r0, b0, x1), cs[1]);
          this.quad(buf, P(r0, b0, x1), P(r0, b1, x1), P(r1, b1, x1), P(r1, b0, x1), cs[2]); this.quad(buf, P(r0, b0, x0), P(r0, b1, x0), P(r1, b1, x0), P(r1, b0, x0), cs[3]); }
        this.quad(buf, P(r0, a0, x0), P(r1, a0, x0), P(r1, a0, x1), P(r0, a0, x1), this.shade(cs[0], 0.6)); this.quad(buf, P(r0, a1, x0), P(r1, a1, x0), P(r1, a1, x1), P(r0, a1, x1), this.shade(cs[0], 0.6)); };
      for (let i = 0; i < NS; i++) { const da = 2 * Math.PI / NS, g = 0.012, a0 = i * da + g, a1 = (i + 1) * da - g, rm = (RI + RO) / 2, j = () => 0.9 + rnd() * 0.22, big = i % 7 === 0;
        band(rs, RI + 0.04, RO - 0.04, -RW + 0.05, RW - 0.05, i * da, (i + 1) * da, [0, 0, 0, 0].map(() => this.shade(NEWD, 0.45)));
        band(rs, rm + 0.012, RO, -RW, RW, a0, a1, [this.shade(NEW, 1.05 * j()), NEW, this.shade(NEW, 0.95 * j()), this.shade(NEW, 0.8 * j())]);
        band(rs, RI, rm - 0.012, -RW, RW, a0, a1, [NEW, this.shade(NEWD, 0.7), this.shade(NEW, 0.86 * j()), this.shade(NEW, 0.72 * j())]);
        band(rs, RO, RO + (big ? 0.09 : 0.035), -RW * 0.55, RW * 0.55, a0 + 0.03, a1 - 0.03, [this.shade(NEW, big ? 0.7 : 1.15), NEW, this.shade(NEW, 0.8), this.shade(NEW, 0.7)]);
        if (i % 2) [RW, -RW - 0.03].forEach((x) => band(rs, rm - 0.13, rm + 0.13, x, x + 0.03, a0 + 0.05, a1 - 0.05, [NEWD, NEWD, this.shade(NEWD, 1.1), this.shade(NEWD, 0.9)]));
        band(rg, RI - 0.012, RI - 0.008, -RW * 0.62, RW * 0.62, a0 + 0.012, a1 - 0.012, [GLO, GLO, GLO, GLO]); }
      ring = { solid: rs, glow: rg, x: xr };
    }
    [top, topGlow].forEach((b) => { for (let k = 1; k < b.p.length; k += 3) b.p[k] += dy; });
    [[solid, top], [glow, topGlow]].forEach((q) => { q[0].p = q[0].p.concat(q[1].p); q[0].c = q[0].c.concat(q[1].c); });
    return { solid, glow, ring };
  }

  // ---------- the Warrant (draft 2, rebuilt on Paul's concept art of 2026-12-08) ----------
  // 600 x 140 x 170 m with the stern superstructure. A wide armoured upper hull over a narrower, darker lower hull; a deep girder bay
  // amidships; a superstructure with overhanging shoulders stepping up to the bridge; two big engines stacked at the stern, as in the art.
  // Light lasers 60 fore / 60 aft / 90 a side -> 10 rotary clusters (3 pods a flank, 2 in the bow face, 2 at the stern). Heavy guns: 2 small turrets.
  wedge(buf, x0, x1, y0, y1, hw, o, col) { // box whose front, back and sides may slope: f / r = how far the top is set back, s = how far it narrows
    const f = o.f || 0, r = o.r || 0, sd = o.s || 0, zc = o.zc || 0;
    const a = [[x0, y0, zc - hw], [x0, y0, zc + hw], [x0 - f, y1, zc + hw - sd], [x0 - f, y1, zc - hw + sd]], b = [[x1, y0, zc - hw], [x1, y0, zc + hw], [x1 + r, y1, zc + hw - sd], [x1 + r, y1, zc - hw + sd]];
    this.quad(buf, a[0], a[1], a[2], a[3], this.shade(col, 1.08)); this.quad(buf, b[0], b[1], b[2], b[3], this.shade(col, 0.75)); this.quad(buf, a[0], a[1], b[1], b[0], this.shade(col, 0.6));
    this.quad(buf, a[1], b[1], b[2], a[2], this.shade(col, 0.9)); this.quad(buf, a[3], a[2], b[2], b[3], col); this.quad(buf, a[0], b[0], b[3], a[3], this.shade(col, 0.9));
  }
  // slanted hazard bars on a flat face
  hazard(buf, O, A, B, N, la, lb, n, YEL, DARK) {
    const k = 0.45, m = Math.hypot(B[0] + k * A[0], B[1] + k * A[1], B[2] + k * A[2]), Bs = [(B[0] + k * A[0]) / m, (B[1] + k * A[1]) / m, (B[2] + k * A[2]) / m];
    for (let i = 0; i < n; i++) this.obox(buf, O, A, Bs, N, (i * la) / n, ((i + 1) * la) / n, 0, lb * m, 0, 0.03, i % 2 ? DARK : YEL);
  }
  buildWarrant(lift) {
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, rnd = this.rng(1310);
    const L = 13.33, X = (t) => L / 2 - t * L;
    const CAR = this.lin('#676b72'), ROOF = this.lin('#6f737a'), KEEL = this.lin('#3d4148'), CORE = this.lin('#1d2026'), GRB = this.lin('#3c414b'), PALE = this.lin('#9ba1aa'), PIPE = this.lin('#565b64');
    const TUR = this.lin('#7f858e'), ENG = this.lin('#22252b'), RED = this.lin('#b0392f'), YEL = this.lin('#d9a514'), DARK = this.lin('#17191d'), JET = this.lin('#f4f7ff'), WIN = this.lin('#ffe2a8'), COLD = this.lin('#dfe8ff'), LAS = this.lin('#ff5a4a');
    // the three hull sections: half width, bottom, top, chamfer
    const F = { w: 0.8, b: -0.72, t: 0.72, c: 0.26, x0: X(0.06), x1: X(0.335) }, M = { w: 1.2, b: -0.95, t: 0.95, c: 0.3, x0: X(0.335), x1: X(0.57) }, D = { w: 1.58, b: -1.45, t: 1.4, c: 0.4, x0: X(0.735), x1: X(0.95) };
    const oct = (s, k) => { const w = s.w * (k || 1), c = s.c * (k || 1), b = s.b * (k || 1), t = s.t * (k || 1); return [[b, -(w - c)], [b + c, -w], [t - c, -w], [t, -(w - c)], [t, w - c], [t - c, w], [b + c, w], [b, w - c], [b, -(w - c)]]; };
    const hc = (i, j) => this.shade([KEEL, CAR, CAR, ROOF, CAR, CAR, KEEL, KEEL][j], [0.8, 1.0, 1.1, 1.0, 1.1, 1.0, 0.8, 0.6][j]);
    // fore hull with a chisel prow, gun hull, drive block
    this.loft(solid, [X(0), F.x0, F.x1], (i) => oct(F, i ? 1 : 0.62), hc, this.shade(CAR, 0.8));
    this.loft(solid, [M.x0, M.x1], () => oct(M), hc, this.shade(CAR, 0.78));
    this.loft(solid, [D.x0, D.x1], () => oct(D), hc, this.shade(CAR, 0.74));
    const Q = Math.SQRT1_2;
    const skin = (s, xa, xb, ca) => [1, -1].forEach((side) => { // armour plates on a section's flank, upper chamfer and roof
      this.panels(solid, glow, rnd, [xb, s.b + s.c, side * s.w], [1, 0, 0], [0, 1, 0], [0, 0, side], xa - xb, s.t - s.b - 2 * s.c, ca, 0.5, CAR, {});
      this.panels(solid, glow, rnd, [xb, s.t - s.c, side * s.w], [1, 0, 0], [0, Q, -side * Q], [0, Q, side * Q], xa - xb, s.c / Q, ca, 0.5, this.shade(CAR, 1.08), {});
      if (side > 0) this.panels(solid, glow, rnd, [xb, s.t, -(s.w - s.c)], [1, 0, 0], [0, 0, 1], [0, 1, 0], xa - xb, 2 * (s.w - s.c), ca, 0.55, ROOF, {}); });
    skin(F, F.x0, F.x1, 0.92); skin(M, M.x0, M.x1, 1.05); skin(D, D.x0, D.x1, 0.96);

    // ---- BOW: the hunter's nose. The whole upper bow face is the tracking array that holds a running ship; under it two braking bells, flush, to stop as hard as it sprints
    const bw = F.w * 0.62;
    this.box(solid, X(0) + 0.03, 0.12, 0, 0.07, 0.5, 2 * bw - 0.36, this.shade(CAR, 0.7)); for (let a = 0; a < 4; a++) this.box(solid, X(0) + 0.072, 0.12, -0.24 + a * 0.16, 0.012, 0.4, 0.13, DARK);
    [-1, 1].forEach((sd) => { this.box(solid, X(0) + 0.015, -0.26, sd * 0.17, 0.03, 0.3, 0.3, this.shade(DARK, 0.8)); this.noz(solid, X(0) - 0.1, -0.26, sd * 0.17, 'x', 1, 0.11, 0.18); });
    // one red band behind the prow
    [1, -1].forEach((side) => { this.box(solid, X(0.105), 0, side * (F.w + 0.065), 0.5, F.t - F.b - 2 * F.c, 0.07, RED); this.obox(solid, [X(0.105) - 0.25, F.t - F.c, side * F.w], [1, 0, 0], [0, Q, -side * Q], [0, Q, side * Q], 0, 0.5, 0, F.c / Q, 0, 0.06, RED); });
    this.box(solid, X(0.105), F.t + 0.03, 0, 0.5, 0.06, 2 * (F.w - F.c), RED);

    // ---- THE STOPPING GUN: one small heavy turret on the fore hull's centreline. It does not kill; it breaks the prey's engines so the lasers can work. Shell trunk back to the gun hull, which is its magazine
    this.box(solid, X(0.2), F.t + 0.09, 0, 0.8, 0.18, 0.8, this.shade(ROOF, 0.85)); this.turret(solid, X(0.2), F.t + 0.18, 0, 'x', 1, 0.3, 2, TUR, 1);
    this.box(solid, (X(0.2) - 0.4 + F.x1) / 2, F.t + 0.06, 0, X(0.2) - 0.4 - F.x1, 0.12, 0.3, this.shade(ROOF, 0.55)); this.box(solid, X(0.2) + 0.62, F.t + 0.03, 0, 0.45, 0.05, 0.6, this.shade(ROOF, 0.5));

    // ---- CORNER DRUMS: the laser batteries. Each is an armoured drum on a vertical axle, let into a forward corner of the hull between two plates of the hull's own armour.
    // It turns on that axle (forward, out to its side, and aft until the hull stops it) and the rotary cluster tips in a slot in the drum's face. Nothing is bolted on: take the drum out and the corner is a hole.
    const drum = (x, z, r, h, d, side) => { const n = 14, y0 = -h / 2, y1 = h / 2, s0 = solid.p.length, P = (a, y, rr) => [x + Math.cos(a) * rr, y, z + Math.sin(a) * rr];
      for (let k = 0; k < n; k++) { const a0 = k / n * 6.2832, a1 = (k + 1) / n * 6.2832, c = this.shade(TUR, 0.78 + 0.3 * Math.abs(Math.cos(a0 + 0.4)));
        this.quad(solid, P(a0, y0, r), P(a1, y0, r), P(a1, y1, r), P(a0, y1, r), c);
        [[y0 + h * 0.18, 0.05], [y1 - h * 0.18, 0.05]].forEach((b) => this.quad(solid, P(a0, b[0] - b[1], r + 0.012), P(a1, b[0] - b[1], r + 0.012), P(a1, b[0] + b[1], r + 0.012), P(a0, b[0] + b[1], r + 0.012), this.shade(TUR, 0.55))); } // roller paths
      // the hull's own plates over and under the drum, with a rib from each back into the hull
      [1, -1].forEach((u) => { this.box(solid, x - d * r * 0.25, u * (h / 2 + 0.07), z - side * r * 0.2, 2.5 * r, 0.14, 2.4 * r, this.shade(u > 0 ? ROOF : KEEL, u > 0 ? 0.95 : 1.1));
        this.box(solid, x, u * (h / 2 + 0.16), z, 0.5 * r, 0.06, 0.5 * r, this.shade(GRB, 1.5)); }); // axle caps
      // slot in the drum's face, trunnion block, the rotary cluster
      const fx = x + d * r;
      this.box(solid, fx - d * 0.02, 0, z, 0.08, h * 0.62, r * 0.9, DARK); this.box(solid, fx + d * 0.05, 0, z, 0.16, 0.3, 0.34, this.shade(TUR, 0.7));
      this.cylX(solid, fx + d * 0.42, fx + d * 0.1, 0, z, 0.15, 0.17, 12, DARK, this.shade(DARK, 1.4), null);
      for (let k = 0; k < 6; k++) { const a = k / 6 * 6.2832 + 0.26, by = Math.sin(a) * 0.095, bz = z + Math.cos(a) * 0.095; this.cylX(solid, fx + d * 0.95, fx + d * 0.42, by, bz, 0.03, 0.036, 6, k % 2 ? this.shade(DARK, 1.5) : this.shade(DARK, 2.2), DARK, null); this.cylX(glow, fx + d * 0.955, fx + d * 0.955, by, bz, 0.018, 0.018, 6, LAS, LAS, null); }
      [0.58, 0.76].forEach((q) => this.cylX(solid, fx + d * (q + 0.02), fx + d * (q - 0.02), 0, z, 0.14, 0.14, 12, this.shade(TUR, 0.8), DARK, DARK)); this.cylX(solid, fx + d * 0.9, fx + d * 0.86, 0, z, 0.142, 0.142, 12, RED, DARK, DARK);
      // sight on the drum's shoulder, scorch liner on the hull wall the muzzles fire along
      this.box(solid, fx - d * 0.06, h * 0.38, z + side * r * 0.5, 0.1, 0.1, 0.16, DARK); this.box(glow, fx + d * 0.0, h * 0.38, z + side * r * 0.5, 0.02, 0.05, 0.1, COLD);
      // more of the drum: mantlet cheeks beside the slot, cooling fins on the side away from the muzzles, bolts round each roller path's plate, a hatch and the power conduit from the hull to the axle cap,
      // and yellow travel stops on the plate edge where the hull ends the drum's swing
      [1, -1].forEach((q) => { this.box(solid, fx + d * 0.03, 0, z + q * r * 0.56, 0.2, h * 0.7, 0.09, this.shade(TUR, 1.12)); this.box(solid, fx + d * 0.14, q * h * 0.26, z, 0.06, 0.05, r * 1.0, this.shade(TUR, 0.6)); });
      for (let k = -3; k <= 3; k++) this.box(solid, x - d * (r + 0.03), 0, z + k * r * 0.2, 0.08, h * 0.56, 0.035, this.shade(DARK, 1.5));
      [1, -1].forEach((u) => { for (let k = 0; k < 10; k++) { const a = k / 10 * 6.2832 + 0.3; this.box(solid, x + Math.cos(a) * r * 0.82, u * (h / 2 + 0.145), z + Math.sin(a) * r * 0.82, 0.045, 0.02, 0.045, this.shade(GRB, 2.0)); }
        this.box(solid, x - d * r * 0.75, u * (h / 2 + 0.17), z - side * r * 0.55, r * 1.3, 0.07, 0.1, this.shade(GRB, 1.3)); // conduit to the axle
        [-1, 1].forEach((q) => this.box(solid, x + d * (r * 1.0 - 0.02), u * (h / 2 + 0.07), z - side * r * 0.2 + q * r * 1.05, 0.05, 0.1, 0.16, YEL)); });
      this.box(solid, x - d * r * 0.3, h / 2 + 0.16, z + side * r * 0.55, 0.2, 0.04, 0.16, this.shade(ROOF, 0.6)); // hatch
      const bb = [x - r, x + r, y0, y1, z - r, z + r]; (this.mounts = this.mounts || []).push({ kind: 'rotary', bb }); };
    const DR = 0.34, DH = 0.74;
    [1, -1].forEach((side) => {
      drum(M.x0 + 0.02, side * (M.w - 0.1), DR, DH, 1, side); this.box(solid, M.x0 + 0.9, 0, side * (F.w + 0.09), 1.0, 0.5, 0.02, this.shade(CORE, 1.1)); // chase pair
      drum(D.x0 + 0.02, side * (D.w + 0.24), DR, DH, 1, side); this.wedge(solid, D.x0 - 0.3, D.x0 - 0.8, -DH / 2 - 0.14, DH / 2 + 0.14, 0.2, { zc: side * (D.w + 0.2) }, this.shade(CAR, 0.95)); // set out on an armoured shoulder so their fire clears the chase pair ahead
      this.box(solid, D.x0 - 0.55, 0, side * (D.w + 0.41), 0.36, 0.5, 0.03, this.shade(CAR, 0.75)); // beam pair: they see forward past the gun hull, and across the open neck
      drum(D.x1 - 0.02, side * (D.w - 0.14), DR, DH, -1, side); // stern pair: the only guns that see past the engines
    });

    // ---- GUN HULL: crew, magazine, fire control. The bridge sits low at its after end, sheltered by the drive block behind it, looking forward along the fore hull
    this.wedge(solid, X(0.44), M.x1 + 0.05, M.t, M.t + 0.3, 0.82, { f: 0.3, r: 0.1, s: 0.1 }, this.shade(ROOF, 0.95));
    this.wedge(solid, X(0.475), M.x1 + 0.2, M.t + 0.3, M.t + 0.56, 0.52, { f: 0.24, r: 0.08, s: 0.08 }, this.shade(ROOF, 1.04));
    for (let k = 0; k < 6; k++) { const z = -0.35 + k * 0.14, x = X(0.475) - 0.12; this.quad(glow, [x + 0.012, M.t + 0.4, z - 0.045], [x + 0.012, M.t + 0.4, z + 0.045], [x - 0.04, M.t + 0.45, z + 0.045], [x - 0.04, M.t + 0.45, z - 0.045], WIN); }
    this.director(solid, X(0.52), M.t + 0.56, 0, 1, 'x', 1, 0.5, ROOF); // one director for the chase: it looks only ahead
    [1, -1].forEach((side) => this.director(solid, X(0.5), M.t + 0.3, side * 0.66, 1, 'z', side, 0.4, ROOF)); // and one for each broadside
    this.box(solid, (X(0.335) + X(0.44)) / 2, M.t + 0.05, 0, X(0.335) - X(0.44) + 0.2, 0.1, 0.3, this.shade(ROOF, 0.55)); // the shell trunk carries on to the magazine under the bridge
    this.registry(solid, 'WARRANT 0144', M.x1 + 0.2, -0.12, M.w + 0.088, 0.22);

    // ---- THE NECK: the hull's frame left bare, because armour here would only be weight. Four propellant tanks ride round a slim core; a yard lifts them out between the diagonals.
    // The gap also keeps the crew a neck's length from the drive
    const n0 = M.x1, n1 = D.x0, nl = n0 - n1, NW = 1.0, NH = 0.66;
    this.box(solid, (n0 + n1) / 2, 0, 0, nl + 0.1, 0.8, 0.8, CORE); this.box(solid, (n0 + n1) / 2, 0.44, 0, nl + 0.1, 0.1, 0.3, this.shade(GRB, 1.5)); // core and the power main on top of it
    [1, -1].forEach((side) => { [1, -1].forEach((u) => { this.cylX(solid, n0 - 0.14, n1 + 0.14, u * 0.33, side * 0.66, 0.25, 0.25, 14, PALE, this.shade(PALE, 0.7), this.shade(PALE, 0.7));
        [0.25, 0.5, 0.75].forEach((q) => this.cylX(solid, n0 - nl * q + 0.035, n0 - nl * q - 0.035, u * 0.33, side * 0.66, 0.27, 0.27, 14, this.shade(GRB, 1.1), null, null));
        this.box(solid, (n0 + n1) / 2, u * NH, side * NW, nl + 0.04, 0.14, 0.14, this.shade(CAR, 1.05)); // chords
        const nd = 4, dx = nl / nd, dl = Math.hypot(dx, NW * 2); if (side > 0) for (let k = 0; k < nd; k++) { const e = k % 2 ? -1 : 1; this.obox(solid, [n1 + k * dx, u * NH, -e * NW], [dx / dl, 0, e * 2 * NW / dl], [0, 1, 0], [-e * 2 * NW / dl, 0, dx / dl], 0, dl, -0.05, 0.05, -0.05, 0.05, this.shade(CAR, 0.9)); } }); // top and bottom lacing
      const nd = 4, dx = nl / nd, gl = Math.hypot(dx, 2 * NH); for (let k = 0; k < nd; k++) { const e = k % 2 ? -1 : 1; this.obox(solid, [n1 + k * dx, -e * NH, side * NW], [dx / gl, e * 2 * NH / gl, 0], [-e * 2 * NH / gl, dx / gl, 0], [0, 0, 1], 0, gl, -0.06, 0.06, -0.06, 0.06, this.shade(CAR, 1.0)); }
      this.box(solid, (n0 + n1) / 2, 0, side * 0.36, nl - 0.5, 0.06, 0.06, PIPE); }); // propellant main to the drive

    // ---- DRIVE BLOCK: two engines stacked, each wider than the fore hull. What the speed costs shows on its skin: radiator fields on the roof and both flanks
    const dm = (D.x0 + D.x1) / 2, dl = D.x0 - D.x1;
    [1, -1].forEach((side) => {
      this.box(solid, dm - 0.1, 0.05, side * (D.w + 0.05), dl - 1.5, 1.5, 0.1, DARK); for (let x = dm - 0.1 - (dl - 1.6) / 2; x <= dm - 0.1 + (dl - 1.6) / 2 + 0.001; x += 0.11) this.box(solid, x, 0.05, side * (D.w + 0.14), 0.035, 1.4, 0.1, this.shade(GRB, 0.9 + (Math.round(x * 100) & 1) * 0.2));
      this.box(solid, dm - 0.1, D.t + 0.01, side * 0.62, dl - 0.9, 0.03, 0.74, DARK); for (let x = dm - 0.1 - (dl - 1.0) / 2; x <= dm - 0.1 + (dl - 1.0) / 2 + 0.001; x += 0.11) this.box(solid, x, D.t + 0.05, side * 0.62, 0.035, 0.09, 0.68, this.shade(GRB, 0.9 + (Math.round(x * 100) & 1) * 0.2));
      this.hazard(solid, [D.x0 - 0.5, D.b + D.c + 0.05, side * (D.w + 0.09)], [1, 0, 0], [0, 1, 0], [0, 0, side], 0.4, 0.42, 4, YEL, DARK);
});
    this.box(solid, dm - 0.1, D.t + 0.07, 0, dl - 0.6, 0.14, 0.34, this.shade(ROOF, 0.9)); // spine between the two roof radiators
    const sx = D.x1; this.box(solid, sx - 0.08, 0, 0, 0.2, 2.5, 2.3, DARK); this.box(solid, sx - 0.5, -0.02, 0, 0.9, 0.2, 1.7, this.shade(GRB, 1.1));
    [0.72, -0.76].forEach((y) => this.engine(solid, glow, sx + 0.15, y, 0, 0.7, 1.75, ENG, JET));

    // ---- MANOEUVRING: a hunter turns with its prey. Side pairs at both ends, sunk in the wall with only a collar proud; vertical pairs on the bow and on the drive block, above and below
    const st = (x, y, w, side, r) => { this.box(solid, x, y, side * (w + 0.05), r * 5.6, r * 3.0, 0.1, this.shade(CAR, 1.2)); // thrust block standing just proud of the armour plates (they are up to 0.08 thick and used to bury the bells)
      [-1, 1].forEach((q) => { this.box(solid, x + q * r * 1.3, y, side * (w + 0.1), r * 2.5, r * 2.5, 0.016, this.shade(DARK, 0.8)); this.noz(solid, x + q * r * 1.3, y, side * (w + 0.115 - r * 1.2), 'z', side, r, r * 1.2); }); };
    [1, -1].forEach((side) => { st(X(0.185), -0.1, F.w, side, 0.13); st(X(0.905), -0.9, D.w, side, 0.14);
      this.vthr(solid, X(0.085), F.t, side * 0.3, 1, 0.28, ROOF); this.vthr(solid, X(0.085), F.b, side * 0.3, -1, 0.28, KEEL);
      this.vthr(solid, X(0.925), D.t, side * 1.05, 1, 0.26, ROOF, 'z'); this.vthr(solid, dm, D.b, side * 1.0, -1, 0.26, KEEL, 'z'); });
    // ---- UNDERSIDE. A hunter's catch has to be boarded, so the keel is the working side: nothing here fights
    // fore hull: the lower half of the tracking array (a ship that dives under the bow is still held), then keel frames
    this.box(solid, X(0.2), F.b - 0.02, 0, 1.5, 0.04, 0.8, this.shade(KEEL, 0.6)); for (let a = 0; a < 6; a++) for (let b = 0; b < 2; b++) this.box(solid, X(0.2) - 0.62 + a * 0.25, F.b - 0.045, -0.19 + b * 0.38, 0.21, 0.02, 0.33, DARK);
    [X(0.13), X(0.27), X(0.335) + 0.1].forEach((x) => this.box(solid, x, F.b - 0.04, 0, 0.14, 0.08, 2 * (F.w - F.c), this.shade(KEEL, 1.5)));
    // gun hull: the boarding gear. A docking collar on the centreline that the Warrant sets down on a stopped ship, two prize boats in cradles beside it, a keel director to guide the approach
    { const cx = X(0.43), y = M.b; this.box(solid, cx, y - 0.03, 0, 1.0, 0.06, 1.0, this.shade(KEEL, 1.35));
      [[0.38, 0], [-0.38, 0], [0, 0.38], [0, -0.38]].forEach((q) => this.box(solid, cx + q[0], y - 0.13, q[1], q[0] ? 0.12 : 0.88, 0.16, q[0] ? 0.88 : 0.12, this.shade(TUR, 0.8))); // collar walls
      this.box(solid, cx, y - 0.07, 0, 0.64, 0.02, 0.64, DARK); [[0.38, 0], [-0.38, 0]].forEach((q) => this.box(solid, cx + q[0], y - 0.215, 0, 0.12, 0.012, 0.88, YEL));
      [[1, 1], [1, -1], [-1, 1], [-1, -1]].forEach((q) => { this.box(solid, cx + q[0] * 0.46, y - 0.2, q[1] * 0.46, 0.1, 0.3, 0.1, this.shade(GRB, 1.6)); this.box(glow, cx + q[0] * 0.46, y - 0.36, q[1] * 0.46, 0.05, 0.02, 0.05, COLD); }); // four clamps with guide lights
      [1, -1].forEach((side) => { const bz = side * 0.72; this.box(solid, cx, y - 0.04, bz, 1.3, 0.08, 0.3, this.shade(KEEL, 1.3)); [-0.45, 0.45].forEach((q) => this.box(solid, cx + q, y - 0.13, bz, 0.07, 0.18, 0.34, this.shade(GRB, 1.7))); // cradle
        this.box(solid, cx - 0.05, y - 0.2, bz, 0.9, 0.2, 0.22, this.shade(TUR, 1.0)); this.box(solid, cx + 0.47, y - 0.2, bz, 0.14, 0.14, 0.16, this.shade(TUR, 0.8)); this.box(solid, cx - 0.05, y - 0.31, bz, 0.5, 0.02, 0.12, this.shade(TUR, 0.6)); this.box(solid, cx - 0.52, y - 0.2, bz, 0.06, 0.12, 0.14, DARK); }); // the boat
      this.director(solid, X(0.36), M.b, 0, -1, 'x', 1, 0.45, KEEL); this.director(solid, X(0.53), M.b, 0, -1, 'x', -1, 0.45, KEEL);
      [M.x0 - 0.12, M.x1 + 0.12].forEach((x) => this.box(solid, x, M.b - 0.04, 0, 0.14, 0.08, 2 * (M.w - M.c), this.shade(KEEL, 1.5))); }
    // drive block: a third radiator field between two keel frames, and the fill points for the neck's tanks at its forward edge
    this.box(solid, dm - 0.1, D.b - 0.01, 0, dl - 1.1, 0.03, 1.5, DARK); for (let x = dm - 0.1 - (dl - 1.2) / 2; x <= dm - 0.1 + (dl - 1.2) / 2 + 0.001; x += 0.11) this.box(solid, x, D.b - 0.05, 0, 0.035, 0.09, 1.4, this.shade(GRB, 0.9 + (Math.round(x * 100) & 1) * 0.2));
    [D.x0 - 0.14, D.x1 + 0.14].forEach((x) => this.box(solid, x, D.b - 0.05, 0, 0.16, 0.1, 2 * (D.w - D.c), this.shade(KEEL, 1.5)));
    [1, -1].forEach((side) => { this.cylX(solid, D.x0 + 0.1, D.x0 - 0.02, -1.0, side * 0.66, 0.1, 0.1, 10, PALE, this.shade(PALE, 0.6), null); this.box(solid, D.x0 + 0.04, -0.66, side * 0.66, 0.06, 0.6, 0.06, PIPE); });
    return { solid, glow };
  }

  // registry lettering: stencil figures in a 5 x 7 grid, laid on a flat face (A = reading direction, B = up, N = outward)
  lettering(buf, str, O, A, B, N, h, col) {
    const F = { A: '01110100011000111111100011000110001', C: '01111100001000010000100001000001111', D: '11110100011000110001100011000111110', E: '11111100001000011110100001000011111',
      I: '11111001000010000100001000010011111', M: '10001110111010110101100011000110001', N: '10001110011010110011100011000110001', R: '11110100011000111110101001001010001',
      S: '01111100001000001110000010000111110', T: '11111001000010000100001000010000100', U: '10001100011000110001100011000101110', W: '10001100011000110101101011101110001',
      0: '01110100011001110101110011000101110', 1: '00100011000010000100001000010001110', 2: '01110100010000100010001000100011111', 3: '11110000010000101110000010000111110',
      4: '00010001100101010010111110001000010', 7: '11111000010001000100010000100001000', H: '10001100011000111111100011000110001', V: '10001100011000110001100010101000100', J: '00111000100001000010000101001001100', O: '01110100011000110001100011000101110', 8: '01110100011000101110100011000101110', B: '11110100011000111110100011000111110', P: '11110100011000111110100001000010000', G: '01111100001000010111100011000101110', K: '10001100101010011000101001001010001', X: '10001100010101000100010101000110001', F: '11111100001000011110100001000010000', L: '10000100001000010000100001000011111', 5: '11111100001111000001000011000101110', 6: '01110100001000011110100011000101110' };
    const px = h / 7, pt = (a, b) => [O[0] + A[0] * a + B[0] * b + N[0] * 0.003, O[1] + A[1] * a + B[1] * b + N[1] * 0.003, O[2] + A[2] * a + B[2] * b + N[2] * 0.003];
    str.split('').forEach((ch, ci) => {
      const g = F[ch]; if (!g) return;
      for (let r = 0; r < 7; r++) for (let c = 0; c < 5; c++) {
        if (g[r * 5 + c] !== '1') continue;
        let e = c; while (e < 4 && g[r * 5 + e + 1] === '1') e++;
        const a0 = (ci * 6 + c) * px, a1 = (ci * 6 + e + 1) * px, b0 = (6 - r) * px, b1 = (7 - r) * px;
        this.quad(buf, pt(a0, b0), pt(a1, b0), pt(a1, b1), pt(a0, b1), col); c = e;
      }
    });
  }
  // the same registry on both flanks, reading left to right from outside; xLow = its stern-side end
  registry(buf, str, xLow, y, zAbs, h, col) {
    const w = str.length * 6 * (h / 7), W = this.lin(col || '#e9ebee');
    this.lettering(buf, str, [xLow, y, zAbs], [1, 0, 0], [0, 1, 0], [0, 0, 1], h, W);
    this.lettering(buf, str, [xLow + w, y, -zAbs], [-1, 0, 0], [0, 1, 0], [0, 0, -1], h, W);
  }

  // ---------- the Writ (draft 1, built on Paul's concept art of 2026-12-08 and the lore's Writ row) ----------
  // 300 x 80 x 85 m, masts to about 130 m, two segments: the smallest Hand warship. An upper and a lower armoured hull, an open band of bare
  // machinery between them, a gun pod over the band on each flank, a mast cluster on the roof.
  // Light lasers only, 150 every way -> 20 small twin turrets: 3 bow face, 3 stern face, 3 a side on the roof edges, 2 on each pod, 2 along each lower edge.
  buildWrit(lift) {
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, top = { p: [], c: [] }, topGlow = { p: [], c: [] };
    const rnd = this.rng(129);
    const L = 6.67, HW = 0.9, YT = 0.95, YU = 0.15, YL = -0.3, YB = -0.95, WL = 0.8, CI = 0.52, CH = 0.24, Q = Math.SQRT1_2, KL = 0.17;
    const CAR = this.lin('#85898f'), ROOF = this.lin('#8b8f95'), KEEL = this.lin('#43474e'), SKIRT = this.lin('#73777e'), CORE = this.lin('#1d2026'), GRB = this.lin('#3c414b'), PIPE = this.lin('#565b64');
    const TUR = this.lin('#7f858e'), ENG = this.lin('#22252b'), RED = this.lin('#b0392f'), DARK = this.lin('#17191d'), WARM = this.lin('#ffcf8a'), JET = this.lin('#f4f7ff'), COLD = this.lin('#dfe8ff');
    const X = (t) => L / 2 - t * L, dy = lift ? 1.5 : 0;
    // upper hull: a long slab, its bow tapering to a raised beak, its stern cut in
    const up = (w, yb, yt) => [[yb, -w], [yt - CH, -w], [yt, -(w - CH)], [yt, w - CH], [yt - CH, w], [yb, w], [yb, -w]];
    const us = [[0, 0.5, 0.5, 0.8], [0.2, 1, YU, YT], [0.88, 1, YU, YT], [1, 0.72, 0.3, YT - 0.08]];
    this.loft(top, us.map((u) => X(u[0])), (i) => up(HW * us[i][1], us[i][2], us[i][3]), (i, j) => this.shade(j === 2 ? ROOF : CAR, [1.0, 1.1, 0.95, 1.1, 1.0, 0.5][j]), this.shade(CAR, 0.75));
    // lower hull: narrower, darker, eight-sided
    const lo = (w, yt, yb) => [[yt, -(w - 0.16)], [yt - 0.16, -w], [yb + 0.22, -w], [yb, -(w - 0.22)], [yb, w - 0.22], [yb + 0.22, w], [yt - 0.16, w], [yt, w - 0.16], [yt, -(w - 0.16)]];
    const ls = [[0.03, 0.6, YL - 0.08, YB + 0.12], [0.16, 1, YL, YB], [0.9, 1, YL, YB], [0.98, 0.75, YL - 0.05, YB + 0.1]];
    this.loft(solid, ls.map((u) => X(u[0])), (i) => lo(WL * ls[i][1], ls[i][2], ls[i][3]), (i, j) => this.shade(KEEL, [1.1, 1.0, 0.85, 0.7, 0.85, 1.0, 1.1, 0.5][j]), this.shade(KEEL, 0.7));
    // core in the open band, and the one segment seam at mid-length
    this.box(solid, X(0.52), (YU + YL) / 2, 0, L * 0.84, YU - YL + 0.06, 2 * CI, CORE);
    this.box(solid, X(0.5), (YU + YL) / 2, 0, 0.22, YU - YL + 0.02, 2 * HW - 0.1, this.shade(GRB, 1.3));
    this.box(top, X(0.5), YU + 0.33, 0, 0.16, 0.66, 2 * HW + 0.06, this.shade(CAR, 0.8));
    const xa = X(0.875), xb = X(0.2);
    [1, -1].forEach((side) => {
      // upper flank: big clean plates, then raised plates with slanted ends, and a dark six-sided recess with a chevron
      this.panels(top, topGlow, rnd, [xa, YU + 0.03, side * HW], [1, 0, 0], [0, 1, 0], [0, 0, side], xb - xa, YT - CH - YU - 0.03, 1.1, 0.28, CAR, { fit: 0.05 });
      this.panels(top, topGlow, rnd, [xa, YT - CH, side * HW], [1, 0, 0], [0, Q, -side * Q], [0, Q, side * Q], xb - xa, CH / Q, 1.1, 0.34, this.shade(CAR, 1.06), {});
      const sk = (x0, len, y0, hh, k, col) => { const m = Math.hypot(1, k); this.obox(top, [x0, y0, side * HW], [1, 0, 0], [k / m, 1 / m, 0], [0, 0, side], 0, len, 0, hh * m, 0.085, 0.13, col); };
      sk(X(0.47), 1.5, YU + 0.02, 0.3, 0.9, this.shade(CAR, 1.07)); sk(X(0.86), 1.9, YU + 0.02, 0.26, -0.9, this.shade(CAR, 1.05)); sk(X(0.84), 1.2, YU + 0.3, 0.26, 0.9, this.shade(CAR, 0.93));
      const hx = X(0.36);
      this.box(top, hx, YU + 0.33, side * (HW + 0.07), 0.5, 0.4, 0.14, DARK);
      [1, -1].forEach((v) => this.obox(top, [hx - 0.16, YU + 0.33, side * (HW + 0.14)], [0.8, v * 0.6, 0], [-v * 0.6, 0.8, 0], [0, 0, side], 0, 0.3, -0.035, 0.035, 0, 0.03, this.shade(CAR, 0.8)));
      // bow taper plating
      const bl = Math.hypot(0.2 * L, HW * 0.5);
      this.obox(top, [X(0.2), 0.52, side * HW], [0.2 * L / bl, 0, -side * HW * 0.5 / bl], [0, 1, 0], [HW * 0.5 / bl, 0, side * 0.2 * L / bl], 0.1, bl - 0.15, 0, 0.16, 0.01, 0.05, this.shade(CAR, 1.06));
      // the open band is the laser plant. A Writ is twelve lasers and the machinery to keep them firing: charge and cooling. Posts at the frame joints split the band into bays, each with one job:
      // bay 1 capacitor bank for the forward lasers, bay 2 radiators, bay 3 capacitor bank for the flank pod (the pod sits over bay 4), bay 5 radiators by the engines; a two-pipe coolant main along the lower lip links them
      const yc = (YU + YL) / 2, PALE = this.lin('#9ba1aa'), BT = [0.16, 0.33, 0.5, 0.61, 0.79, 0.93];
      BT.forEach((t) => { this.box(solid, X(t), yc, side * (HW - 0.1), 0.1, YU - YL, 0.12, this.shade(GRB, 1.5)); [1, -1].forEach((u) => this.box(solid, X(t), yc + u * ((YU - YL) / 2 - 0.03), side * (CI + HW - 0.1) / 2, 0.08, 0.06, HW - 0.1 - CI, this.shade(GRB, 1.3))); });
      [0.035, 0.1].forEach((y, k) => this.box(solid, X(0.545), YL + y, side * (CI + 0.035), L * 0.77, 0.045, 0.05, this.shade(PIPE, 0.8 + k * 0.3)));
      const cap = (t0, t1, n) => { const x0 = X(t0) - 0.12, x1 = X(t1) + 0.12, len = (x0 - x1) / n; for (let q = 0; q < n; q++) { const xm = x0 - len * (q + 0.5), hl = len / 2 - 0.05;
          this.cylX(solid, xm + hl, xm - hl, yc + 0.04, side * (CI + 0.16), 0.13, 0.13, 12, PALE, this.shade(PALE, 0.7), this.shade(PALE, 0.7));
          [-0.6, 0.6].forEach((f) => this.cylX(solid, xm + hl * f + 0.02, xm + hl * f - 0.02, yc + 0.04, side * (CI + 0.16), 0.145, 0.145, 12, this.shade(GRB, 0.9), null, null));
          this.box(solid, xm, yc - 0.13, side * (CI + 0.16), hl * 1.4, 0.07, 0.24, this.shade(GRB, 1.3)); // saddle
          this.box(solid, xm, yc + 0.17, side * (CI + 0.16), 0.07, (YU - YL) / 2 - 0.13, 0.05, this.shade(CORE, 1.9)); } // bus bar up into the upper hull, under the lasers it charges
        this.box(solid, (x0 + x1) / 2, YU - 0.035, side * (CI + 0.16), x0 - x1 - 0.1, 0.03, 0.07, this.shade(CORE, 1.9)); };
      const rad = (t0, t1) => { const x0 = X(t0) - 0.1, x1 = X(t1) + 0.1, n = Math.round((x0 - x1) / 0.1);
        this.box(glow, (x0 + x1) / 2, yc, side * (CI + 0.012), x0 - x1, YU - YL - 0.14, 0.012, this.shade(WARM, 0.09));
        for (let q = 0; q <= n; q++) this.box(solid, x0 - (x0 - x1) * q / n, yc, side * (CI + 0.15), 0.025, YU - YL - 0.14, 0.28, this.shade(GRB, 0.85 + (q & 1) * 0.14));
        [1, -1].forEach((u) => this.box(solid, (x0 + x1) / 2, yc + u * ((YU - YL) / 2 - 0.09), side * (CI + 0.05), x0 - x1 + 0.06, 0.05, 0.06, PIPE)); };
      cap(0.16, 0.33, 2); rad(0.33, 0.5); cap(0.5, 0.61, 1); rad(0.79, 0.93);
      // lower hull = the power house: propellant forward, the reactor amidships under the radiators it heats, the main engine aft. Its flank shows that and nothing else:
      // frame ribs carry the band's posts down to the keel; two bolted shield slabs cover the reactor only; one docking collar forward, on the hull the crew does not live in, so a boarding party lands far from the guns
      const yf = (YB + 0.22 + YL - 0.16) / 2, hf = YL - 0.16 - YB - 0.22;
      BT.forEach((t) => { this.box(solid, X(t), yf, side * (WL + 0.025), 0.09, hf + 0.04, 0.05, this.shade(KEEL, 1.5)); });
      [[0.33, 0.5], [0.5, 0.61]].forEach((q) => { const x0 = X(q[0]) - 0.08, x1 = X(q[1]) + 0.08; this.box(solid, (x0 + x1) / 2, yf, side * (WL + 0.035), x0 - x1, hf - 0.03, 0.07, SKIRT);
        [x0 - 0.06, x1 + 0.06].forEach((x) => [-1, 1].forEach((u) => this.box(solid, x, yf + u * (hf / 2 - 0.06), side * (WL + 0.075), 0.035, 0.035, 0.015, this.shade(KEEL, 0.8)))); });
      { const cx = X(0.245); this.box(solid, cx, yf, side * (WL + 0.04), 0.3, hf - 0.02, 0.08, this.shade(KEEL, 1.6)); this.box(solid, cx, yf, side * (WL + 0.085), 0.2, hf - 0.1, 0.012, DARK); this.box(glow, cx, yf + hf / 2 + 0.03, side * (WL + 0.03), 0.16, 0.02, 0.02, COLD); }
      // gun pod bolted over the band: a box with a six-sided nose
      const px = X(0.7), pz = side * (HW + 0.2);
      this.box(top, px, -0.04, pz, 1.15, 0.56, 0.42, this.shade(CAR, 1.02));
      this.wedge(top, px + 0.575, px + 0.775, -0.04, 0.24, 0.21, { zc: pz, r: -0.0, f: 0.0, s: 0.06 }, this.shade(CAR, 0.95));
      this.wedge(top, px + 0.575, px + 0.775, -0.04, -0.32, 0.21, { zc: pz, s: 0.06 }, this.shade(CAR, 0.85));
      this.box(top, px + 0.79, -0.04, pz, 0.03, 0.34, 0.26, DARK); this.box(topGlow, px + 0.81, -0.04, pz, 0.02, 0.03, 0.2, COLD);
      this.box(top, px, -0.04, side * (HW + 0.02), 0.7, 0.3, 0.1, this.shade(GRB, 1.4));
      this.box(top, px - 0.05, -0.04, side * (HW + 0.42), 0.5, 0.44, 0.03, this.shade(CAR, 0.78)); // backing plate for the pod's wall mount
      // light-laser turrets: 2 on the pod, 3 along the roof edge, 2 along the lower hull's edge
      this.wlaser(top, topGlow, px - 0.05, -0.04, side * (HW + 0.435), 'z', side, KL, TUR);
      [0.3, 0.82].forEach((t) => { this.box(top, X(t), YT + 0.03, side * (HW - CH - 0.14), 0.36, 0.06, 0.36, this.shade(TUR, 0.5)); this.laser(top, X(t), YT + 0.06, side * (HW - CH - 0.14), 'z', side, KL, 2, TUR, 1); });
      // keel lasers at the four corners, mirroring the roof: a picket that fighters can come at from below is no picket. They sit closest to the reactor, so their power mains are the shortest on the ship
      [0.3, 0.82].forEach((t) => { this.box(solid, X(t), YB - 0.03, side * 0.42, 0.36, 0.06, 0.3, this.shade(TUR, 0.5)); this.laser(solid, X(t), YB - 0.06, side * 0.42, 'z', side, KL, 2, TUR, -1);
        this.duct(solid, X(0.5) + (t < 0.5 ? 0.62 : -0.62), side * 0.2, X(t), side * 0.3, YB, -1, 0.1, 0.07, this.shade(TUR, 0.6)); });
      // thrusters, bolted on: side blisters on the lower hull at bow and stern, a braking bell each side of the chin, vertical pairs at the corners of the roof and of the keel
      [X(0.15), X(0.88)].forEach((x) => { this.wthr(solid, x, YL - 0.32, side * WL, side, 0.2, 2, KEEL); this.vthr(solid, x, YB, side * 0.33, -1, 0.22, KEEL); });
      [X(0.2), X(0.92)].forEach((x) => this.vthr(top, x, YT, side * (HW - CH - 0.14), 1, 0.22, ROOF));
      [0.3, 0.82].forEach((t) => this.duct(top, X(0.6), side * 0.38, X(t), side * (HW - CH - 0.3), YT, 1, 0.13, 0.1, this.shade(TUR, 0.6))); // power mains from the mast cluster's generator room to each roof laser
      // braking bell in the band's forward bulkhead: it fires ahead through the gap under the beak, so no hole is cut in either hull
      this.noz(solid, X(0.1) + 0.07, yc, side * 0.27, 'x', 1, 0.13, 0.2); this.box(solid, X(0.1) + 0.05, yc, side * 0.27, 0.04, 0.36, 0.36, this.shade(CORE, 1.3));
      // one red band near the bow
      this.box(top, X(0.245), (YU + YT - CH) / 2, side * (HW + 0.07), 0.32, YT - CH - YU - 0.04, 0.14, RED);
      this.obox(top, [X(0.245) - 0.16, YT - CH, side * HW], [1, 0, 0], [0, Q, -side * Q], [0, Q, side * Q], 0, 0.32, 0, CH / Q, 0, 0.09, RED);
    });
    this.box(top, X(0.245), YT + 0.045, 0, 0.32, 0.09, 2 * (HW - CH), RED);
    this.registry(top, 'WRIT 0388', X(0.845), YU + 0.3, HW + 0.135, 0.26);
    // roof: inset dark panels, two turrets on rings fore and aft (art), the mast cluster
    this.panels(top, topGlow, rnd, [xa, YT, -(HW - CH)], [1, 0, 0], [0, 0, 1], [0, 1, 0], xb - xa, 2 * (HW - CH), 0.9, 0.44, ROOF, { fit: 0.1 });
    [0.72, 0.8].forEach((t) => this.box(top, X(t), YT + 0.09, 0, 0.4, 0.02, 0.6, this.shade(CORE, 1.6)));
    const mx = X(0.6);
    this.wedge(top, mx + 0.45, mx - 0.45, YT, YT + 0.16, 0.42, { f: 0.12, r: 0.12, s: 0.1 }, this.shade(ROOF, 0.8));
    // fire control: twelve lasers chasing small fast targets need eyes more than anything. One search array on a braced mast, and four tracking directors on the mast house, one per quadrant (bow, stern, each flank)
    this.box(top, mx, YT + 0.24, 0, 0.74, 0.16, 0.74, this.shade(ROOF, 0.65));
    const MC = this.shade(GRB, 1.5), my = YT + 0.32;
    this.box(top, mx, my + 0.45, 0, 0.08, 0.9, 0.08, MC); this.box(top, mx - 0.13, my + 0.3, 0, 0.045, 0.6, 0.045, MC); [0.3, 0.58].forEach((y) => this.box(top, mx - 0.065, my + y, 0, 0.13, 0.03, 0.03, MC));
    this.box(top, mx + 0.03, my + 0.98, 0, 0.06, 0.3, 0.66, this.shade(ROOF, 0.95)); this.box(top, mx + 0.065, my + 0.98, 0, 0.012, 0.24, 0.6, DARK); this.box(top, mx - 0.02, my + 0.98, 0, 0.05, 0.06, 0.2, MC);
    this.box(topGlow, mx, my + 1.16, 0, 0.03, 0.03, 0.03, this.lin('#ff5a4a'));
    this.director(top, mx + 0.25, my, 0, 1, 'x', 1, 0.28, ROOF); this.director(top, mx - 0.27, my, 0, 1, 'x', -1, 0.28, ROOF); [1, -1].forEach((side) => this.director(top, mx, my, side * 0.26, 1, 'z', side, 0.28, ROOF));
    // bow: the beak is a sloped glacis that sheds head-on fire, and its face is the forward search array, ahead of the ship's own gun flash and exhaust. One chin laser under the nose covers ahead and below, where the beak blinds the roof guns; one laser at the stern
    this.box(top, X(0) + 0.015, 0.63, 0, 0.05, 0.24, 0.54, this.shade(CAR, 0.7)); this.box(top, X(0) + 0.045, 0.63, 0, 0.012, 0.18, 0.48, DARK); [-0.12, 0, 0.12].forEach((z) => this.box(top, X(0) + 0.052, 0.63, z, 0.01, 0.18, 0.014, this.shade(CAR, 0.7)));
    // the band's forward bulkhead closes the core between the two hulls and carries the braking bells; a scorch plate on the lower nose under their line of fire
    this.box(solid, X(0.1) + 0.02, (YU + YL) / 2, 0, 0.05, YU - YL + 0.1, 2 * CI + 0.1, this.shade(CAR, 0.72)); [-1, 0, 1].forEach((q) => this.box(solid, X(0.1) + 0.05, (YU + YL) / 2, q * (CI + 0.02), 0.05, YU - YL + 0.1, 0.06, this.shade(GRB, 1.5)));
    this.box(solid, X(0.065), YL - 0.03, 0, 0.42, 0.02, 0.8, this.shade(CORE, 1.1));
    this.cylX(top, X(0.06) - 0.001, X(0.06), 0, 0, 0, 0, 3, TUR, null, null);
    this.box(solid, X(0.1), YB + 0.04, 0, 0.36, 0.06, 0.36, this.shade(TUR, 0.5)); this.laser(solid, X(0.1), YB + 0.01, 0, 'x', 1, KL, 2, TUR, -1);
    this.laser(solid, X(0.955), YB + 0.1, 0, 'x', -1, KL, 2, TUR, -1);
    // keel centreline: the reactor hatch (the reactor goes in and out through the keel, so a yard can swap it), a tracking director at each end of it for the keel lasers, and a flush search array aft (a mast below would foul a dock)
    { const hx = X(0.5), HK = this.shade(KEEL, 1.5); this.box(solid, hx, YB - 0.015, 0, 1.06, 0.03, 0.66, HK); this.box(solid, hx, YB - 0.035, 0, 0.94, 0.02, 0.54, this.shade(KEEL, 0.75)); this.box(solid, hx, YB - 0.05, 0, 0.03, 0.02, 0.54, HK);
      for (let q = 0; q < 8; q++) [1, -1].forEach((u) => this.box(solid, hx + u * 0.5, YB - 0.035, -0.28 + q * 0.08, 0.035, 0.012, 0.04, q % 2 ? this.shade(KEEL, 0.6) : this.lin('#c9a227')));
      [[-0.44, -0.27], [0.44, -0.27], [-0.44, 0.27], [0.44, 0.27], [0, -0.3], [0, 0.3]].forEach((b) => this.box(solid, hx + b[0], YB - 0.05, b[1], 0.04, 0.02, 0.04, HK));
      this.director(solid, hx + 0.72, YB, 0, -1, 'x', 1, 0.28, KEEL); this.director(solid, hx - 0.72, YB, 0, -1, 'x', -1, 0.28, KEEL);
      this.box(solid, X(0.71), YB - 0.02, 0, 0.5, 0.04, 0.42, HK); this.box(solid, X(0.71), YB - 0.045, 0, 0.42, 0.012, 0.34, DARK); [-0.1, 0.1].forEach((d) => this.box(solid, X(0.71) + d, YB - 0.05, 0, 0.014, 0.012, 0.34, HK)); }
    // stern: ONE big engine on the ship's centreline. It pushes on the core, the beam that ties the two hulls, so the thrust goes through the middle of the mass and neither hull is bent by it.
    // A thrust block closes the core between the hull ends; a transom frame spreads the load into both hulls; the bell hangs on four steering rams (the bell steers the ship, the thrusters only trim); two propellant trunks rise from the lower hull, where the reactor and tanks are
    const sx = -L / 2, ey = -0.03, PL = this.lin('#9ba1aa');
    this.box(solid, sx + 0.22, ey, 0, 0.5, 0.92, 1.16, this.shade(CAR, 0.55));
    this.box(solid, sx + 0.0, ey, 0, 0.08, 1.3, 1.24, this.shade(GRB, 1.45)); [1, -1].forEach((u) => { this.box(solid, sx - 0.02, ey + u * 0.6, 0, 0.12, 0.1, 1.3, this.shade(GRB, 1.7)); this.box(solid, sx - 0.02, ey, u * 0.6, 0.12, 1.3, 0.1, this.shade(GRB, 1.7)); });
    this.cylX(solid, sx - 0.03, sx - 0.16, ey, 0, 0.66, 0.62, 16, this.shade(CAR, 0.7), this.shade(CAR, 0.6), this.shade(CAR, 0.5));
    this.engine(solid, glow, sx - 0.12, ey, 0, 0.55, 0.8, ENG, JET);
    [[1, 1], [1, -1], [-1, 1], [-1, -1]].forEach((q) => { const y = ey + q[0] * 0.5, z = q[1] * 0.5; this.box(solid, sx - 0.08, y, z, 0.12, 0.16, 0.16, this.shade(GRB, 1.2)); this.box(solid, sx - 0.3, y - q[0] * 0.02, z - q[1] * 0.02, 0.4, 0.06, 0.06, PL); this.box(solid, sx - 0.5, y - q[0] * 0.05, z - q[1] * 0.05, 0.08, 0.12, 0.12, this.shade(GRB, 1.2)); });
    [1, -1].forEach((side) => { this.box(solid, sx - 0.06, -0.66, side * 0.2, 0.08, 0.4, 0.1, PL); this.box(solid, sx - 0.06, -0.47, side * 0.2, 0.12, 0.05, 0.14, this.shade(GRB, 1.2)); });
    [top, topGlow].forEach((b) => { for (let k = 1; k < b.p.length; k += 3) b.p[k] += dy; });
    [[solid, top], [glow, topGlow]].forEach((q) => { q[0].p = q[0].p.concat(q[1].p); q[0].c = q[0].c.concat(q[1].c); });
    return { solid, glow };
  }

  // ---------- the Indenture (draft 1, built on Paul's concept art of 2026-12-08 and the lore's Indenture row) ----------
  // 300 x 60 x 60 m, engine block about 80 m high, two segments: Continuity's troop ship, matte black. Two troop decks, each with a huge
  // hinged drop door on each flank. Light lasers only, 150 front / 0 aft / 60 a side -> 9 mounts: five in the gun face (one of them the roof
  // turret), two short pods on each flank. Emitters cold white.
  buildIndenture(lift) {
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, top = { p: [], c: [] }, topGlow = { p: [], c: [] };
    const rnd = this.rng(135);
    const L = 6.67, HW = 0.67, HH = 0.67, CH = 0.2, Q = Math.SQRT1_2, SL = HH - CH;
    const CAR = this.lin('#2e3035'), ROOF = this.lin('#33353a'), KEEL = this.lin('#232529'), EDGE = this.lin('#43464c'), DARK = this.lin('#0e0f11'), GRB = this.lin('#2a2c31');
    const TUR = this.lin('#3d4046'), ENG = this.lin('#1a1c20'), RED = this.lin('#8e2f28'), YEL = this.lin('#c9980f'), CHALK = this.lin('#b9bcc0'), JET = this.lin('#f4f7ff'), COLD = this.lin('#e6ecff');
    const X = (t) => L / 2 - t * L, dy = lift ? 1.2 : 0;
    const oct = (yt, yb, w, c) => [[yt - c, -w], [yt, -(w - c)], [yt, w - c], [yt - c, w], [yb + c, w], [yb, w - c], [yb, -(w - c)], [yb + c, -w], [yt - c, -w]];
    // hull: one long box; the bow is blunt and raked, its chin cut back so the belly rises to the gun face
    const st = [[0, 0.62, -0.12, 0.84], [0.13, HH, -HH, 1], [0.84, HH, -HH, 1]];
    this.loft(solid, st.map((u) => X(u[0])), (i) => oct(st[i][1], st[i][2], HW * st[i][3], CH * (i ? 1 : 0.8)), (i, j) => this.shade(CAR, [1.15, 1.0, 1.15, 1.0, 0.8, 0.6, 0.8, 1.0][j]), this.shade(KEEL, 0.9));
    const xa = X(0.835), xb = X(0.135), la = xb - xa;
    const doors = [[0.3, 0.49], [0.535, 0.725]];
    [1, -1].forEach((side) => {
      this.panels(solid, glow, rnd, [xa, -SL, side * HW], [1, 0, 0], [0, 1, 0], [0, 0, side], la, 2 * SL, 0.55, 0.31, CAR, { fit: 0.1, skip: (a0, a1) => doors.some((d) => a1 > X(d[1]) - xa - 0.05 && a0 < X(d[0]) - xa + 0.05) });
      [1, -1].forEach((dir) => this.panels(solid, glow, rnd, [xa, dir * SL, side * HW], [1, 0, 0], [0, dir * Q, -side * Q], [0, dir * Q, side * Q], la, CH / Q, 0.8, 0.28, this.shade(dir > 0 ? CAR : KEEL, dir > 0 ? 1.12 : 0.9), { fit: 0.08 }));
      // two huge hinged drop doors, one per troop deck: a raised slab, hinge arms at both ends, hazard yellow along the sill, a chalked number
      doors.forEach((d, n) => {
        const x0 = X(d[1]), x1 = X(d[0]), xc = (x0 + x1) / 2, w = x1 - x0, z = side * (HW + 0.05);
        this.box(solid, xc, -0.06, side * (HW + 0.015), w + 0.14, 0.86, 0.03, DARK);
        this.box(solid, xc, -0.04, z, w, 0.74, 0.08, this.shade(CAR, 1.1));
        this.box(solid, xc, 0.12, side * (HW + 0.095), w * 0.6, 0.2, 0.02, this.shade(CAR, 0.85));
        [x0 + 0.02, x1 - 0.02].forEach((x) => { this.box(solid, x, -0.02, side * (HW + 0.1), 0.07, 0.86, 0.09, this.shade(EDGE, 0.9)); [0.36, -0.42].forEach((y) => this.box(solid, x, y, side * (HW + 0.12), 0.12, 0.1, 0.12, EDGE)); });
        this.hazard(solid, [x0 + 0.1, -0.4, side * (HW + 0.091)], [1, 0, 0], [0, 1, 0], [0, 0, side], w - 0.28, 0.07, 16, YEL, DARK);
        [0.25, 0.5, 0.75].forEach((f) => this.box(glow, x0 + w * f, 0.44, side * (HW + 0.03), 0.07, 0.025, 0.02, COLD));
      });
      // two short laser pods on each flank, clear of the doors
      [0.225].forEach((t) => { const x = X(t), z = side * (HW + 0.09);
        this.box(solid, x, 0.02, z, 0.32, 0.16, 0.18, this.shade(TUR, 1.0)); this.box(solid, x + 0.2, 0.02, z, 0.1, 0.1, 0.12, DARK);
        this.box(solid, x + 0.3, 0.02, z, 0.2, 0.04, 0.04, this.shade(TUR, 0.6)); this.box(glow, x + 0.42, 0.02, z, 0.03, 0.03, 0.03, COLD); this.box(glow, x - 0.02, 0.02, side * (HW + 0.185), 0.14, 0.02, 0.02, COLD); });
      // a thin red band near the bow, the family mark
      this.box(solid, X(0.165), 0, side * (HW + 0.045), 0.08, 2 * SL - 0.04, 0.09, RED);
      for (let k = 0; k < 6; k++) this.box(glow, X(0.2 + k * 0.12), -SL - 0.04, side * (HW - 0.03), 0.07, 0.02, 0.02, COLD);
    });
    // thrusters, bolted on clear of the drop doors: side blisters forward and aft (the after one where a laser pod used to sit), a braking bell slung each side under the chin, vertical pairs at the corners above and below
    [1, -1].forEach((side) => { this.wthr(solid, X(0.165) + 0.36, -0.2, side * HW, side, 0.16, 2, CAR); this.wthr(solid, X(0.787), 0, side * HW, side, 0.16, 2, CAR);
      [X(0.195), X(0.775)].forEach((x) => { this.vthr(top, x, HH, side * 0.37, 1, 0.18, ROOF); this.vthr(solid, x, -HH, side * 0.3, -1, 0.18, KEEL); });
      this.bthr(solid, X(0.1), -0.66, side * 0.28, 1, 0.2, 1, KEEL); this.wedge(solid, X(0.1) - 0.1, X(0.1) - 0.75, -0.74, -0.56, 0.085, { zc: side * 0.28 }, this.shade(KEEL, 1.25)); }); // each keel braking bell is the nose of a keel fairing, not a pod hanging under the bow
    this.frames(solid, glow, [X(0.5125)], 0, 0, 0, 1, CAR, { k: 1.0, zw: HW, yw0: -SL, yw1: SL }); // the one segment joint shows as a rib between the two drop doors
    this.duct(top, X(0.35), 0.36, X(0.18), 0.36, HH, 1, 0.13, 0.1, this.shade(TUR, 0.6)); // power main from the spine plate forward to the roof turret
    this.registry(solid, '041', X(0.43), -0.02, HW + 0.092, 0.16, '#9da0a5'); this.registry(solid, '042', X(0.665), -0.02, HW + 0.092, 0.16, '#9da0a5');
    // roof: raised spine plate, a vent grille, a small low command deck forward with the roof turret
    this.panels(top, topGlow, rnd, [xa, HH, -(HW - CH)], [1, 0, 0], [0, 0, 1], [0, 1, 0], la, 2 * (HW - CH), 0.7, 0.47, ROOF, { fit: 0.15 });
    this.box(top, X(0.56), HH + 0.1, 0, L * 0.42, 0.06, 0.5, this.shade(ROOF, 1.08));
    this.box(top, X(0.27), HH + 0.1, 0, 0.7, 0.04, 0.6, DARK); for (let k = 0; k < 9; k++) this.box(top, X(0.27) - 0.32 + k * 0.08, HH + 0.125, 0, 0.03, 0.02, 0.56, this.shade(ROOF, 0.9));
    this.wedge(top, X(0.06), X(0.17), HH - 0.02, HH + 0.14, 0.4, { f: 0.1, r: 0.08, s: 0.07 }, this.shade(ROOF, 1.0));
    for (let k = 0; k < 4; k++) this.box(topGlow, X(0.07) - 0.045, HH + 0.07, -0.21 + k * 0.14, 0.02, 0.03, 0.08, COLD);
    this.laser(top, X(0.125), HH + 0.14, 0, 'x', 1, 0.14, 2, TUR, 1);
    this.box(top, X(0.16), HH + 0.3, 0.2, 0.02, 0.32, 0.02, EDGE);
    // the gun face: a dark recess across the bow with four wide laser emitters (the roof turret is the fifth forward mount)
    this.box(solid, X(0) + 0.03, 0.26, 0, 0.08, 0.5, 2 * HW * 0.84 - 0.3, DARK);
    [-0.3, 0.3].forEach((z) => [0.36, 0.14].forEach((y) => { this.box(solid, X(0) + 0.09, y, z, 0.1, 0.12, 0.44, this.shade(TUR, 0.9)); this.box(glow, X(0) + 0.15, y, z, 0.02, 0.03, 0.34, COLD); }));
    this.box(solid, X(0.02), 0.62, 0, 0.4, 0.05, 1.0, this.shade(CAR, 1.2));
    // belly: landing feet in two pairs, cold work lights
    [0.3, 0.68].forEach((t) => [-0.36, 0.36].forEach((z) => { this.box(solid, X(t), -HH - 0.08, z, 0.7, 0.16, 0.34, this.shade(KEEL, 1.1)); this.box(solid, X(t), -HH - 0.19, z, 0.5, 0.06, 0.26, this.shade(KEEL, 0.7)); this.box(glow, X(t) + 0.36, -HH - 0.06, z, 0.02, 0.03, 0.12, COLD); }));
    this.panels(solid, glow, rnd, [xa, -HH, -(HW - CH)], [1, 0, 0], [0, 0, 1], [0, -1, 0], la, 2 * (HW - CH), 0.7, 0.47, KEEL, { fit: 0.2 });
    // stern: an oversized engine block, wider and taller than the hull, layered fin plates round four big engines
    const sx = X(0.84), ex = -L / 2;
    this.loft(solid, [sx + 0.25, sx - 0.05, ex], (i) => (i ? oct(0.84, -0.84, 0.86, 0.3) : oct(HH, -HH, HW, CH)), (i, j) => this.shade(CAR, [1.15, 1.0, 1.15, 1.0, 0.8, 0.6, 0.8, 1.0][j]), DARK);
    [0.9, 0.62, -0.62, -0.9].forEach((y, k) => this.wedge(solid, sx - 0.1, k % 3 === 0 ? ex - 0.28 : ex + 0.02, y - 0.035, y + 0.035, k % 3 === 0 ? 0.62 : 0.95, { f: k < 2 ? 0.3 : -0.3, r: 0 }, this.shade(EDGE, 0.75)));
    [1, -1].forEach((side) => { [0.3, -0.3].forEach((y) => this.box(solid, (sx + ex) / 2, y, side * 0.93, sx - ex - 0.04, 0.06, 0.1, this.shade(EDGE, 0.75))); this.wedge(top, sx + 0.1, ex - 0.1, 0.84, 1.08, 0.04, { zc: side * 0.45, f: 0.6, r: 0 }, this.shade(CAR, 1.1));
      for (let k = 0; k < 5; k++) this.box(solid, (sx + ex) / 2, -0.4 + k * 0.2, side * 0.87, (sx - ex) * 0.6, 0.05, 0.03, DARK); });
    [[-0.4, 0.4], [0.4, 0.4], [-0.4, -0.4], [0.4, -0.4]].forEach((e) => this.engine(solid, glow, ex + 0.05, e[1], e[0], 0.34, 0.42, ENG, JET));
    [top, topGlow].forEach((b) => { for (let k = 1; k < b.p.length; k += 3) b.p[k] += dy; });
    [[solid, top], [glow, topGlow]].forEach((q) => { q[0].p = q[0].p.concat(q[1].p); q[0].c = q[0].c.concat(q[1].c); });
    return { solid, glow };
  }

  // ---------- the Injunction (draft 1, built on Paul's locked concept art v3 of 2026-12-08 and the lore's Injunction row) ----------
  // 450 x 150 x 60 m, turrets and bridge to about 90 m, 3 segments: the only lopsided Hand hull. A narrow armoured spine carries every gun,
  // the bridge and the engines; a wide flat hangar bay is bolted along one flank and is shorter than the spine at both ends.
  // Heavy 120 front / 80 rear / 40 a side, pulse 60 front / 40 a side -> 5 heavy twins on the rail, a small heavy twin and a pulse mount a flank, 2 pulse on the bow face.
  buildInjunction(lift) {
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, top = { p: [], c: [] }, topGlow = { p: [], c: [] };
    const rnd = this.rng(128);
    const S = 1; // which flank carries the hangar bay: +1 = starboard, as the concept art shows it; -1 = port, as the lore says
    const Q = Math.SQRT1_2, K = 0.37, dy = lift ? 1.6 : 0;
    const CAR = this.lin('#5f636a'), ROOF = this.lin('#6b6f76'), KEEL = this.lin('#4d5158'), CORE = this.lin('#1d2026'), GRB = this.lin('#444a55'), DECK = this.lin('#6d7178');
    const TUR = this.lin('#7f858e'), ENG = this.lin('#30343b'), RED = this.lin('#b0443b'), YEL = this.lin('#d9a514'), JET = this.lin('#f4f7ff'), COLD = this.lin('#dfe8ff'), WIN = this.lin('#e4ecff');
    const SW = 0.61, SH = 0.665, SC = 0.18, zs = -S * 1.055, xb = 5, xn = 4.5, xa = -4.1; // the spine
    const BW = 1.055, BT = 0.57, BB = -0.6, BC = 0.14, zb = S * 0.61, bx0 = 3.67, bx1 = -3.6, zo = S * 1.665, MD = 0.95; // the bay; MD = depth of its mouth
    const oc = (y1, y0, w, c, zc) => [[y1 - c, zc - w], [y1, zc - (w - c)], [y1, zc + w - c], [y1 - c, zc + w], [y0 + c, zc + w], [y0, zc + w - c], [y0, zc - (w - c)], [y0 + c, zc - w], [y1 - c, zc - w]];
    const SHD = [1.1, 0.98, 1.1, 1.0, 0.8, 0.65, 0.8, 1.0];
    const ring = (buf, o, n, x, col) => { for (let k = 0; k < 8; k++) this.quad(buf, [x, o[k][0], o[k][1]], [x, o[k + 1][0], o[k + 1][1]], [x, n[k + 1][0], n[k + 1][1]], [x, n[k][0], n[k][1]], col); };
    // ---- the spine: a narrow armoured box with cut corners, full length, a blunt bevelled bow
    this.loft(solid, [xb, xn, xa], (i) => (i ? oc(SH, -SH, SW, SC, zs) : oc(SH * 0.74, -SH * 0.74, SW * 0.72, SC * 0.8, zs)), (i, j) => this.shade(j === 1 ? ROOF : j > 3 && j < 7 ? KEEL : CAR, SHD[j] * (i ? 1 : 1.05)), this.shade(CAR, 0.92));
    this.loft(solid, [xn + 0.05, xn - 0.05], () => oc(SH + 0.03, -SH - 0.03, SW + 0.03, SC + 0.01, zs), (i, j) => this.shade(CAR, SHD[j] * 0.72), this.shade(CAR, 0.5));
    const sl = xn - 0.06 - xa;
    this.panels(solid, glow, rnd, [xa, -(SH - SC), zs - S * SW], [1, 0, 0], [0, 1, 0], [0, 0, -S], sl, 2 * (SH - SC), 0.8, 0.485, CAR, { win: 0.28, fit: 0.08 });
    this.panels(solid, glow, rnd, [bx0 + 0.02, -(SH - SC), zs + S * SW], [1, 0, 0], [0, 1, 0], [0, 0, S], xn - 0.08 - bx0, 2 * (SH - SC), 0.8, 0.485, CAR, {});
    this.panels(solid, glow, rnd, [xa, SH, zs - (SW - SC)], [1, 0, 0], [0, 0, 1], [0, 1, 0], sl, 2 * (SW - SC), 0.8, 0.43, ROOF, { fit: 0.06 });
    this.panels(solid, glow, rnd, [xa, -SH, zs - (SW - SC)], [1, 0, 0], [0, 0, 1], [0, -1, 0], sl, 2 * (SW - SC), 0.8, 0.43, this.shade(KEEL, 0.8), { fit: 0.15 });
    [1, -1].forEach((dir) => [1, -1].forEach((side) => this.panels(solid, glow, rnd, [xa, dir * (SH - SC), zs + side * SW], [1, 0, 0], [0, dir * Q, -side * Q], [0, dir * Q, side * Q], sl, SC / Q, 1.2, SC / Q, this.shade(dir > 0 ? CAR : KEEL, dir > 0 ? 1.1 : 0.88), {})));
    // lit ports along the spine's shoulder over the bay, and on the bow
    for (let x = bx1 + 0.5; x < bx0 - 0.2; x += 0.62) this.box(glow, x, SH - 0.05, zs + S * (SW - 0.115), 0.18, 0.03, 0.03, WIN);
    // the one red band, wrapping the spine's bow
    { const xr = 4.16, w = 0.42, n = 0.075;
      [1, -1].forEach((side) => { this.box(solid, xr, 0, zs + side * (SW + n / 2), w, 2 * (SH - SC), n, RED); [1, -1].forEach((dir) => this.obox(solid, [xr - w / 2, dir * (SH - SC), zs + side * SW], [1, 0, 0], [0, dir * Q, -side * Q], [0, dir * Q, side * Q], 0, w, 0, SC / Q, 0, n, RED)); });
      [1, -1].forEach((dir) => this.box(solid, xr, dir * (SH + n / 2), zs, w, n, 2 * (SW - SC), RED)); }
    // wall guns: a housing on a plate with two barrels pointing ahead; pulse mounts are squatter with short thick emitters
    const wallGun = (x, y, z, nz, k, pulse) => {
      this.box(solid, x, y, z + nz * 0.02, 1.5 * k, 1.1 * k, 0.04, this.shade(TUR, 0.5));
      this.box(solid, x, y, z + nz * 0.42 * k, 1.2 * k, 0.8 * k, 0.8 * k, pulse ? this.shade(TUR, 0.86) : TUR);
      this.box(solid, x - 0.1 * k, y + 0.45 * k, z + nz * 0.42 * k, 0.7 * k, 0.12 * k, 0.56 * k, this.shade(TUR, 1.12));
      [-0.2, 0.2].forEach((o) => { const bl = pulse ? 0.7 : 1.5; this.box(solid, x + (0.6 + bl / 2) * k, y + 0.05 * k, z + nz * (0.42 + o) * k, bl * k, (pulse ? 0.2 : 0.13) * k, (pulse ? 0.2 : 0.13) * k, this.shade(TUR, 0.5));
        if (pulse) this.box(glow, x + (0.6 + bl) * k + 0.006, y + 0.05 * k, z + nz * (0.42 + o) * k, 0.01, 0.11 * k, 0.11 * k, this.lin('#39414f')); });
    };
    // guns counted from total firepower: the five heavy twins on the rail, two pulse mounts (a yoke mount on the spine's own flank, a dome on the bay roof). No guns set into walls or the bow face
    this.mountGun(solid, glow, 'wpulse', -1.4, 0.02, zs - S * SW, 'z', -S, 0.045, this.shade(TUR, 0.86));
    this.mountGun(solid, glow, 'pulse', -1.65, BT, zb + S * 0.55, 'z', S, 0.045, this.shade(TUR, 0.86));
    // thrusters, bolted on. Side blisters at bow and stern on both outer walls; two braking bells on the spine's bow face; vertical pairs at the four corners above and below
    // (the spine's stern corner has no free roof, so its pair stands on an outrigger)
    this.wthr(solid, 3.2, 0, zs - S * SW, -S, 0.25, 2, CAR); this.wthr(solid, -3.0, -0.12, zs - S * SW, -S, 0.25, 2, CAR); this.wthr(solid, 3.1, 0, zo, S, 0.25, 2, CAR); this.wthr(solid, -3.1, 0, zo, S, 0.25, 2, CAR);
    this.bthr(solid, xb + 0.22, 0.02, zs, 1, 0.3, 2, CAR, 'z');
    // the spine is the magazine: a shell transfer trunk links the five pedestals, each pedestal has a blast lip, the bridge carries the director; segment joints show as ribs on the spine's own flank; a power main crosses to the bay's pulse dome
    [2.575, 1.225, -0.125, -1.475].forEach((x) => this.box(top, x, SH + 0.13, zs, 0.3, 0.2, 0.5, this.shade(CAR, 0.7)));
    [3.25, 1.9, 0.55, -0.8, -2.15].forEach((x) => this.box(top, x + 0.44, SH + 0.425, zs, 0.14, 0.03, 0.7, this.shade(CAR, 0.45)));
    this.director(top, -3.05, SH + 0.345, zs, 1, 'x', 1, 0.34, ROOF);
    [1.67, -1.9].forEach((x) => { this.box(solid, x, 0, zs - S * (SW + 0.04), 0.18, 2 * (SH - SC), 0.08, this.shade(CAR, 1.22)); this.box(glow, x, SH - SC - 0.08, zs - S * (SW + 0.085), 0.07, 0.05, 0.01, COLD); });
    this.duct(solid, -1.65, zs + S * SW, -1.65, zb + S * 0.35, BT, 1, 0.13, 0.1, this.shade(TUR, 0.6));
    this.vthr(solid, 4.1, SH, zs, 1, 0.25, ROOF); this.vthr(solid, 4.0, -SH, zs, -1, 0.25, KEEL); this.vthr(solid, -3.6, -SH, zs, -1, 0.25, KEEL);
    this.box(solid, -3.75, SH - SC - 0.1, zs - S * (SW + 0.15), 0.7, 0.12, 0.34, this.shade(CAR, 0.8)); this.vthr(solid, -3.75, SH - SC - 0.04, zs - S * (SW + 0.16), 1, 0.22, CAR);
    [3.2, -3.2].forEach((x) => { this.vthr(solid, x, BT, zb + S * 0.75, 1, 0.25, ROOF); this.vthr(solid, x, BB, zb + S * 0.75, -1, 0.25, KEEL); });
    [-1, 1].forEach((sd) => { this.box(glow, xb + 0.004, 0.28, zs + sd * 0.3, 0.01, 0.035, 0.14, WIN); this.box(glow, xb + 0.004, -0.3, zs + sd * 0.3, 0.01, 0.035, 0.14, WIN); });
    // hold beam projector: a lit square grille set into the belly under the spine's bow
    { const O = [xn, -SH, zs], m = Math.hypot(xb - xn, SH * 0.26), A = [(xb - xn) / m, (SH * 0.26) / m, 0], N = [A[1], -A[0], 0], B = [0, 0, 1];
      this.obox(solid, O, A, B, N, 0.04, 0.48, -0.27, 0.27, 0, 0.06, this.shade(GRB, 0.8));
      this.obox(glow, O, A, B, N, 0.09, 0.43, -0.22, 0.22, 0.06, 0.066, COLD);
      for (let k = 0; k < 6; k++) this.obox(solid, O, A, B, N, 0.115 + k * 0.055, 0.135 + k * 0.055, -0.22, 0.22, 0.066, 0.075, this.shade(GRB, 0.7)); }
    // ---- the hangar bay: a wide flat plain armoured box, roof a step below the spine's
    this.loft(solid, [bx0 - MD, bx1], () => oc(BT, BB, BW, BC, zb), (i, j) => this.shade(j === 1 ? ROOF : j > 3 && j < 7 ? KEEL : CAR, SHD[j]), this.shade(CAR, 0.62));
    const bl = bx0 - bx1;
    this.panels(solid, glow, rnd, [bx1, BT, zb - (BW - BC)], [1, 0, 0], [0, 0, 1], [0, 1, 0], bl, 2 * (BW - BC), 0.91, 0.61, ROOF, { fit: 0.05 });
    this.panels(solid, glow, rnd, [bx1, BB, zb - (BW - BC)], [1, 0, 0], [0, 0, 1], [0, -1, 0], bl, 2 * (BW - BC), 0.91, 0.61, this.shade(KEEL, 0.8), { fit: 0.12 });
    this.panels(solid, glow, rnd, [bx1, BB + BC, zo], [1, 0, 0], [0, 1, 0], [0, 0, S], bl, BT - BB - 2 * BC, 0.91, 0.445, CAR, {});
    [1, -1].forEach((dir) => this.panels(solid, glow, rnd, [bx1, dir > 0 ? BT - BC : BB + BC, zo], [1, 0, 0], [0, dir * Q, -S * Q], [0, dir * Q, S * Q], bl, BC / Q, 1.2, BC / Q, this.shade(dir > 0 ? CAR : KEEL, dir > 0 ? 1.1 : 0.88), {}));
    this.panels(solid, glow, rnd, [bx1, BB + BC, zb - BW + BC], [0, 0, 1], [0, 1, 0], [-1, 0, 0], 2 * (BW - BC), BT - BB - 2 * BC, 0.6, 0.445, this.shade(CAR, 0.9), { fit: 0.1 });
    // rows of small lit windows along the outer wall, and the huge registry
    for (let x = bx1 + 0.3; x < bx0 - 0.25; x += 0.44) { this.box(glow, x, BT - BC - 0.1, zo + S * 0.095, 0.17, 0.035, 0.02, WIN); if (Math.abs(x + 2.95) > 0.4) this.box(glow, x + 0.22, BB + BC + 0.09, zo + S * 0.095, 0.17, 0.035, 0.02, WIN); }
    { const str = 'INJUNCTION 0472', h = 0.36, w = str.length * 6 * (h / 7), x0 = 0.25 - w / 2, W = this.lin('#e9ebee');
      if (S > 0) this.lettering(solid, str, [x0, -0.19, zo + 0.1], [1, 0, 0], [0, 1, 0], [0, 0, 1], h, W); else this.lettering(solid, str, [x0 + w, -0.19, zo - 0.1], [-1, 0, 0], [0, 1, 0], [0, 0, -1], h, W); }
    // roof: a few flat hatches, and the brackets that bolt the bay to the spine
    [[2.2, 0.35], [0.4, -0.3], [-0.9, 0.45], [-2.4, -0.1], [1.2, -0.55]].forEach((v) => { this.box(solid, v[0], BT + 0.1, zb + S * v[1], 0.62, 0.02, 0.44, this.shade(ROOF, 0.55)); this.box(solid, v[0], BT + 0.115, zb + S * v[1], 0.54, 0.02, 0.36, this.shade(ROOF, 1.06)); });
    [2.75, 1.25, -0.25, -1.75, -3.2].forEach((x) => { this.wedge(solid, x + 0.14, x - 0.14, BT + 0.05, BT + 0.2, 0.1, { f: 0.1, r: 0.1, zc: zs + S * (SW + 0.1) }, this.shade(CAR, 0.8)); this.box(solid, x, BT + 0.09, zs + S * (SW + 0.1), 0.34, 0.04, 0.26, this.shade(CAR, 0.6)); });
    // the one opening: a wide door filling most of the bow face, framed in hazard yellow, lit cold white inside
    { const o = oc(BT, BB, BW, BC, zb), y1 = BT - 0.2, y0 = BB + 0.2, wo = BW - 0.2, n = oc(y1, y0, wo, 0.07, zb), xi = bx0 - MD;
      this.loft(solid, [bx0, xi], () => o, (i, j) => this.shade(j === 1 ? ROOF : j > 3 && j < 7 ? KEEL : CAR, SHD[j]), null);
      ring(solid, o, n, bx0, this.shade(CAR, 0.95));
      this.loft(solid, [bx0, xi], () => n, (i, j) => (j === 5 ? this.lin('#8b9099') : j === 1 ? this.lin('#5d626b') : this.lin('#7c828c')), null);
      this.box(solid, xi + 0.01, (y1 + y0) / 2, zb, 0.02, y1 - y0, 2 * wo, this.lin('#6f757f'));
      for (let k = 0; k < 6; k++) { const z = zb - wo + (k + 0.5) * (2 * wo / 6);
        this.box(solid, xi + 0.05, (y1 + y0) / 2, z - wo / 6 + 0.02, 0.08, y1 - y0, 0.07, this.lin('#4b5059'));
        this.box(glow, xi + 0.035, (y1 + y0) / 2 + 0.02, z, 0.02, 0.36, 0.035, COLD); }
      [-0.5, 0, 0.5].forEach((f) => this.box(glow, bx0 - MD / 2, y1 - 0.012, zb + f * wo * 1.2, MD * 0.7, 0.012, 0.04, COLD));
      [-1, 1].forEach((sd) => [0.25, 0.6].forEach((f) => this.box(glow, bx0 - MD * f, (y1 + y0) / 2 + 0.05, zb + sd * (wo - 0.012), 0.035, 0.3, 0.012, COLD)));
      [-0.33, 0.33].forEach((f) => this.box(solid, bx0 - MD / 2, y0 + 0.006, zb + f * wo, MD * 0.92, 0.008, 0.02, YEL));
      const DK = this.shade(CORE, 0.8), nz = 18, ny = 8, hz = (2 * wo + 0.14) / nz, hy = (y1 - y0) / ny;
      for (let i = 0; i < nz; i++) [y1 + 0.035, y0 - 0.035].forEach((y) => this.box(solid, bx0 + 0.015, y, zb - wo - 0.07 + (i + 0.5) * hz, 0.05, 0.07, hz, i % 2 ? DK : YEL));
      for (let i = 0; i < ny; i++) [-1, 1].forEach((sd) => this.box(solid, bx0 + 0.015, y0 + (i + 0.5) * hy, zb + sd * (wo + 0.035), 0.05, hy, 0.07, i % 2 ? YEL : DK)); }
    // ---- gun rail: five heavy twin turrets in a row on the spine's roof, each on a tall square armoured pedestal so it fires over the bay
    [3.25, 1.9, 0.55, -0.8, -2.15].forEach((x) => {
      this.box(top, x, SH + 0.03, zs, 1.1, 0.06, 0.9, this.shade(CAR, 0.55));
      this.wedge(top, x + 0.5, x - 0.5, SH + 0.06, SH + 0.38, 0.44, { f: 0.1, r: 0.1, s: 0.08, zc: zs }, this.shade(CAR, 0.98));
      this.box(top, x, SH + 0.4, zs, 0.84, 0.04, 0.76, this.shade(CAR, 0.6));
      [-1, 1].forEach((sd) => this.box(topGlow, x, SH + 0.2, zs + sd * 0.405, 0.12, 0.03, 0.02, WIN));
      this.turret(top, x, SH + 0.42, zs, 'x', 1, K, 2, TUR, 1, 0.5);
    });
    // ---- stern of the spine: a raised deck, a low two-step bridge with two short masts
    { const x = -3.45, y = SH;
      this.wedge(top, -2.85, xa, y, y + 0.16, SW - SC + 0.06, { f: 0.16, r: 0, s: 0.04, zc: zs }, this.shade(CAR, 0.92));
      this.box(top, x, y + 0.24, zs, 1.0, 0.16, 0.8, this.shade(ROOF, 0.9));
      this.box(top, x, y + 0.33, zs, 1.06, 0.025, 0.86, this.shade(ROOF, 0.55));
      this.box(top, x - 0.05, y + 0.4, zs, 0.66, 0.12, 0.54, this.shade(ROOF, 1.0));
      this.box(top, x - 0.05, y + 0.47, zs, 0.7, 0.02, 0.58, this.shade(ROOF, 0.55));
      this.box(top, x - 0.08, y + 0.5, zs, 0.36, 0.05, 0.3, this.shade(ROOF, 1.1));
      [-1, 1].forEach((sd) => { for (let i = 0; i < 4; i++) this.box(topGlow, x - 0.33 + i * 0.22, y + 0.25, zs + sd * 0.405, 0.13, 0.03, 0.02, WIN); for (let i = 0; i < 3; i++) this.box(topGlow, x - 0.25 + i * 0.2, y + 0.405, zs + sd * 0.275, 0.11, 0.028, 0.02, WIN); });
      this.box(topGlow, x + 0.505, y + 0.25, zs, 0.02, 0.03, 0.6, WIN); this.box(topGlow, x + 0.285, y + 0.405, zs, 0.02, 0.028, 0.4, WIN);
      if (!this._hand) [-0.07, 0.07].forEach((dz) => { this.box(top, x - 0.1, y + 0.56, zs + dz, 0.07, 0.08, 0.07, this.shade(GRB, 1.3)); this.box(top, x - 0.1, y + 0.82, zs + dz, 0.03, 0.5, 0.03, this.shade(GRB, 1.7)); }); }
    // ---- engines: a cross block behind the spine, three big round engines standing proud, cold white throats
    { const ew = 0.4, n3 = 3, span = n3 * 2 * ew + (n3 - 1) * 0.08, zc0 = -S * 1.665 + S * span / 2, x0 = bx1 - 0.03, x1 = -4.28, xe = -5;
      this.loft(solid, [x0, x1], () => oc(0.62, -0.62, span / 2, 0.16, zc0), (i, j) => this.shade(j === 1 ? ROOF : KEEL, SHD[j]), this.shade(ENG, 0.9));
      this.panels(solid, glow, rnd, [x1, 0.62, zc0 - span / 2 + 0.16], [1, 0, 0], [0, 0, 1], [0, 1, 0], x0 - x1, span - 0.32, 0.34, 0.6, ROOF, { fit: 0.2 });
      this.panels(solid, glow, rnd, [x1, -0.46, zc0 + S * span / 2], [1, 0, 0], [0, 1, 0], [0, 0, S], x0 - x1, 0.92, 0.34, 0.46, CAR, { fit: 0.15 });
      this.box(solid, x1 - 0.02, 0, zc0, 0.05, 1.0, span - 0.4, this.shade(ENG, 0.7));
      const es = []; for (let k = 0; k < n3; k++) es.push(-S * 1.665 + S * (ew + k * (2 * ew + 0.08)));
      es.forEach((zc) => this.engine(solid, glow, x1, 0.02, zc, 0.4, 0.72, ENG, JET));
      this.engineBlock(solid, glow, rnd, x1 - 0.02, 0.58, span / 2 - 0.1, es.map((zc) => [zc - zc0, 0.02, 0.42]), GRB, this.lin('#ffd9a0'), 0);
      es.slice(1).forEach((zc) => this.box(solid, x1 - 0.2, 0.02, zc - S * (ew + 0.04), 0.4, 0.8, 0.07, this.shade(GRB, 1.2))); }
    [top, topGlow].forEach((b) => { for (let k = 1; k < b.p.length; k += 3) b.p[k] += dy; });
    [[solid, top], [glow, topGlow]].forEach((q) => { q[0].p = q[0].p.concat(q[1].p); q[0].c = q[0].c.concat(q[1].c); });
    return { solid, glow };
  }

  // ---------- the Tender (try-out draft 2, 2026-12-08: Paul's upside-down carrier idea, half of it turned back up so it reads from above) ----------
  // 450 x 200 x 70 m, tower to about 100 m, 3 segments. Two halves side by side, staggered at the bow, one the other's mirror in height:
  // the launch half (port) is a low floor with twelve magnetic rails on top, open to the sky, 72 Gleaners clamped to them;
  // the loading half (starboard) is a flat armoured deck with an enclosed hangar hanging under it. One engine block across the whole stern.
  // Light lasers only, 30 front / 30 rear / 60 a side -> 6 small mounts.
  buildTender(lift) {
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, top = { p: [], c: [] }, topGlow = { p: [], c: [] };
    const rnd = this.rng(141), dy = lift ? 1.4 : 0;
    const CAR = this.lin('#5f636a'), ROOF = this.lin('#6b6f76'), KEEL = this.lin('#4d5158'), CORE = this.lin('#1d2026'), GRB = this.lin('#444a55');
    const TUR = this.lin('#7f858e'), ENG = this.lin('#3f444d'), RED = this.lin('#b0443b'), YEL = this.lin('#d9a514'), JET = this.lin('#f4f7ff'), COLD = this.lin('#dfe8ff'), WIN = this.lin('#e4ecff'), WHITE = this.lin('#e3e5e8');
    const HW = 2.22, YT = 0.5, YD = 0.2, YB = -1.06, ZM = 0.22, ST = 1.11, FT = -0.05, FB = -0.5; // FT / FB = top and underside of the launch floor
    const xb = 5, XS = -4.1, lx1 = xb, lx0 = XS, hx1 = xb - ST, hx0 = XS, zo = -HW;
    const oc = (y1, y0, w, c, zc) => [[y1 - c, zc - w], [y1, zc - (w - c)], [y1, zc + w - c], [y1 - c, zc + w], [y0 + c, zc + w], [y0, zc + w - c], [y0, zc - (w - c)], [y0 + c, zc - w], [y1 - c, zc - w]];
    const SHD = [1.1, 0.98, 1.1, 1.0, 0.8, 0.65, 0.8, 1.0];
    // ---- the loading half's deck (starboard): a flat armoured plate, chamfered edges, plain plating
    const dz0 = ZM - 0.1, dz1 = HW + 0.09, dzc = (dz0 + dz1) / 2, dhw = (dz1 - dz0) / 2, dx1 = hx1 + 0.12;
    this.loft(solid, [dx1, XS], () => oc(YT, YD, dhw, 0.1, dzc), (i, j) => this.shade(j === 1 ? ROOF : j === 5 ? CORE : CAR, SHD[j] * (j === 5 ? 1.6 : 1)), this.shade(CAR, 0.85));
    this.panels(solid, glow, rnd, [XS, YT, dz0 + 0.1], [1, 0, 0], [0, 0, 1], [0, 1, 0], dx1 - XS - 0.03, dz1 - dz0 - 0.2, 0.8, 0.72, ROOF, { fit: 0.06 });
    for (let x = XS + 0.4; x < dx1 - 0.2; x += 0.5) { this.box(glow, x, YD + 0.1, dz1 + 0.005, 0.16, 0.03, 0.02, WIN); this.box(glow, x + 0.25, YD + 0.1, dz0 - 0.005, 0.16, 0.03, 0.02, WIN); }
    for (let z = dz0 + 0.3; z < dz1; z += 0.5) this.box(glow, dx1 + 0.005, YD + 0.1, z, 0.02, 0.03, 0.16, WIN);
    // the one red band near the bow: across the deck and round the launch half's outer wall
    { const xr = 3.25, w = 0.45; this.box(solid, xr, YT + 0.045, dzc, w, 0.09, dz1 - dz0 - 0.2, RED); this.box(solid, xr, (YT + YD) / 2, dz1 + 0.01, w, YT - YD - 0.16, 0.05, RED); }
    // vents and small domes on the deck
    [[2.5, 1.25], [0.7, 1.25], [-1.1, 1.25]].forEach((v) => { this.box(top, v[0], YT + 0.1, v[1], 0.8, 0.04, 0.6, this.shade(ROOF, 0.7)); for (let i = 0; i < 6; i++) this.box(top, v[0] - 0.3 + i * 0.12, YT + 0.125, v[1], 0.06, 0.02, 0.5, this.shade(CORE, 0.9)); });
    [[1.6, 0.6], [-0.2, 1.85], [-2.0, 0.6]].forEach((d) => { this.box(top, d[0], YT + 0.12, d[1], 0.34, 0.08, 0.34, this.shade(ROOF, 0.75)); this.box(top, d[0], YT + 0.2, d[1], 0.24, 0.1, 0.24, this.shade(TUR, 1.05)); this.box(top, d[0], YT + 0.265, d[1], 0.14, 0.04, 0.14, this.shade(TUR, 1.2)); });
    // ---- the launch half (port), turned up: a low armoured floor, open to the sky, an angular armoured wall up its outer side
    const fz0 = zo - 0.08, fzc = (fz0 + ZM) / 2, fhw = (ZM - fz0) / 2;
    this.loft(solid, [lx1, lx1 - 0.5, lx0], (i) => (i ? oc(FT, FB, fhw, 0.1, fzc) : oc(FT, FB + 0.22, fhw, 0.1, fzc)), (i, j) => this.shade(j === 1 ? CORE : KEEL, SHD[j] * (j === 1 ? 1.5 : 1)), this.shade(CAR, 0.8));
    this.panels(solid, glow, rnd, [lx0, FB, fz0 + 0.1], [1, 0, 0], [0, 0, 1], [0, -1, 0], lx1 - 0.53 - lx0, 2 * fhw - 0.2, 0.83, 0.6, this.shade(KEEL, 0.8), { fit: 0.14 });
    this.panels(solid, glow, rnd, [lx0, FB + 0.1, fz0], [1, 0, 0], [0, 1, 0], [0, 0, -1], lx1 - 0.53 - lx0, FT - FB - 0.2, 0.83, 0.25, CAR, {});
    const sk = (d) => [[0, zo - 0.08], [0, zo + 0.16], [Math.min(d, 0.34), zo + 0.16], [Math.min(d, 0.43), zo + 0.04], [Math.min(d, 0.43), zo - 0.1], [Math.min(d, 0.3), zo - 0.18], [0, zo - 0.08]].map((q) => [FT + q[0], q[1]]);
    this.loft(solid, [lx1, lx1 - 0.7, lx0], (i) => sk(i ? 1 : 0.12), (i, j) => this.shade(j < 3 ? KEEL : CAR, [0.5, 0.8, 0.9, 1.05, 1.1, 1.0][j]), this.shade(CAR, 0.8));
    { const m = Math.hypot(0.3, 0.1), by = 0.3 / m, bz = -0.1 / m;
      this.panels(solid, glow, rnd, [lx0, FT, zo - 0.08], [1, 0, 0], [0, by, bz], [0, bz, -by], lx1 - 0.72 - lx0, m, 0.83, m, CAR, { win: 0.3 });
      this.obox(solid, [3.025, FT, zo - 0.08], [1, 0, 0], [0, by, bz], [0, bz, -by], 0, 0.45, 0, m, 0, 0.1, RED); }
    // the hangar's wall looks down on the rails through a row of lit ports
    this.panels(solid, glow, rnd, [lx0, FT, ZM], [1, 0, 0], [0, 1, 0], [0, 0, -1], hx1 - 0.48 - lx0, YD - FT, 0.6, YD - FT, CAR, { win: 0.5 });
    // twelve box-girder magnetic rails fore and aft on the floor, coil rings along each, six Gleaners clamped nose-forward on top of each
    this.box(solid, (lx1 + lx0) / 2, FT + 0.012, (zo + 0.16 + ZM) / 2, lx1 - lx0 - 0.04, 0.02, ZM - zo - 0.16, this.shade(CORE, 1.5));
    const r0 = zo + 0.33, dr = (ZM - 0.17 - r0) / 11, ry = FT + 0.17, rx0 = lx0 + 0.15, rx1 = lx1 - 0.02;
    for (let k = 0; k < 12; k++) { const z = r0 + k * dr;
      this.box(solid, (rx0 + rx1) / 2, ry, z, rx1 - rx0, 0.09, 0.07, this.shade(GRB, 1.5));
      this.box(solid, (rx0 + rx1) / 2, ry + 0.05, z, rx1 - rx0, 0.015, 0.035, this.shade(CORE, 1.2));
      for (let x = rx0 + 0.2; x < rx1; x += 0.36) { this.box(solid, x, ry - 0.005, z, 0.1, 0.13, 0.11, this.shade(GRB, 2.0)); this.box(solid, x + 0.18, ry - 0.1, z, 0.04, 0.18, 0.04, this.shade(GRB, 1.1)); }
      this.box(glow, rx1 + 0.012, ry, z, 0.01, 0.03, 0.03, COLD);
      for (let g = 0; g < 6; g++) { const x = rx1 - 0.25 - g * 0.42; // a Gleaner at true size (8 m): the sealed pod, titanium top with the framed white field, black ceramic flanks narrowing to the belly, the centre cannon with its red ring
        const TIg = this.lin('#8b9097'), CERg = this.lin('#16181c'), REDg = this.lin('#c0352b');
        this.box(solid, x, ry + 0.094, z, 0.16, 0.022, 0.046, this.shade(CERg, 1.3)); this.box(solid, x, ry + 0.074, z, 0.15, 0.02, 0.026, CERg);
        this.box(solid, x, ry + 0.108, z, 0.165, 0.007, 0.04, TIg); this.box(solid, x - 0.012, ry + 0.113, z, 0.07, 0.004, 0.02, WHITE);
        this.box(solid, x + 0.092, ry + 0.09, z, 0.03, 0.012, 0.012, this.shade(TIg, 0.8)); this.box(solid, x + 0.104, ry + 0.09, z, 0.006, 0.016, 0.016, REDg);
        this.box(solid, x - 0.086, ry + 0.09, z, 0.014, 0.022, 0.022, this.shade(CERg, 2.2)); this.box(solid, x - 0.02, ry + 0.058, z, 0.08, 0.014, 0.03, this.shade(GRB, 1.3)); } }
    // exposed pipes and cable trays between the rails
    for (let x = lx0 + 0.5; x < lx1 - 0.3; x += 1.05) { this.box(solid, x, FT + 0.05, (zo + 0.16 + ZM) / 2, 0.12, 0.05, ZM - zo - 0.2, this.shade(GRB, 0.9)); this.box(solid, x + 0.3, FT + 0.04, (zo + 0.16 + ZM) / 2, 0.035, 0.035, ZM - zo - 0.2, this.shade(GRB, 1.7)); }
    [3, 7].forEach((k) => this.box(solid, (rx0 + rx1) / 2, FT + 0.04, r0 + (k + 0.5) * dr, rx1 - rx0, 0.04, 0.04, this.shade(GRB, 1.25)));
    // hazard-yellow frame at the forward edge where the rails end
    { const DK = this.shade(CORE, 0.8), n = 22, w = (ZM - zo - 0.16) / n; for (let i = 0; i < n; i++) this.box(solid, lx1 + 0.012, FT - 0.05, zo + 0.16 + (i + 0.5) * w, 0.03, 0.08, w, i % 2 ? DK : YEL); }
    // ---- the loading half (starboard): an enclosed long low armoured hangar under the deck, sloped chamfered sides
    const hp = (f) => { const b = YD + (YB - YD) * f; return [[YD, ZM], [YD, HW], [YD + (-0.5 - YD) * f, HW], [b, HW - 0.5], [b, ZM + 0.4], [YD + (-0.68 - YD) * f, ZM], [YD, ZM]]; };
    this.loft(solid, [hx1, hx1 - 0.45, hx0], (i) => hp(i ? 1 : 0.75), (i, j) => this.shade(j === 1 ? CAR : KEEL, [1, 1.0, 0.82, 0.62, 0.72, 0.85][j]), this.shade(CAR, 0.85));
    const hl = hx1 - 0.48 - hx0;
    this.panels(solid, glow, rnd, [hx1, -0.3, ZM + 0.04], [0, 0, 1], [0, 1, 0], [1, 0, 0], HW - ZM - 0.08, 0.47, 0.5, 0.235, CAR, { win: 0.2 });
    this.panels(solid, glow, rnd, [hx1, -0.72, ZM + 0.42], [0, 0, 1], [0, 1, 0], [1, 0, 0], HW - ZM - 0.94, 0.4, 0.53, 0.4, this.shade(KEEL, 0.95), { fit: 0.2 });
    this.panels(solid, glow, rnd, [hx0, -0.5, HW], [1, 0, 0], [0, 1, 0], [0, 0, 1], hl, 0.7, 0.83, 0.35, CAR, {});
    { const m = Math.hypot(0.56, 0.5); this.panels(solid, glow, rnd, [hx0, -0.5, HW], [1, 0, 0], [0, -0.56 / m, -0.5 / m], [0, -0.5 / m, 0.56 / m], hl, m, 0.83, m / 2, this.shade(KEEL, 0.95), { fit: 0.08 }); }
    { const m = Math.hypot(0.38, 0.4); this.panels(solid, glow, rnd, [hx0, -0.68, ZM], [1, 0, 0], [0, -0.38 / m, 0.4 / m], [0, -0.4 / m, -0.38 / m], hl, m, 0.83, m, this.shade(KEEL, 0.9), { fit: 0.08 }); }
    this.panels(solid, glow, rnd, [hx0, YB, ZM + 0.4], [1, 0, 0], [0, 0, 1], [0, -1, 0], hl, HW - 0.5 - ZM - 0.4, 0.83, 0.55, this.shade(KEEL, 0.8), { fit: 0.1, skip: (a0, a1) => a1 > 0.35 && a0 < 2.8 });
    for (let x = hx0 + 0.3; x < hx1 - 0.6; x += 0.44) this.box(glow, x, YD - 0.09, HW + 0.095, 0.17, 0.035, 0.02, WIN);
    { const str = 'TENDER 0214', h = 0.34, w = str.length * 6 * (h / 7); this.lettering(solid, str, [0.2 - w / 2, -0.4, HW + 0.1], [1, 0, 0], [0, 1, 0], [0, 0, 1], h, this.lin('#e9ebee')); }
    // one wide recovery mouth in its underside near the stern, lit cold white inside
    { const x0 = hx0 + 0.5, x1 = hx0 + 2.7, z0 = ZM + 0.52, z1 = HW - 0.62, y = YB, DK = this.shade(CORE, 0.8);
      this.box(solid, (x0 + x1) / 2, y - 0.02, (z0 + z1) / 2, x1 - x0 + 0.24, 0.05, z1 - z0 + 0.24, this.shade(KEEL, 0.6));
      this.box(solid, (x0 + x1) / 2, y - 0.035, (z0 + z1) / 2, x1 - x0, 0.03, z1 - z0, this.lin('#8b9099'));
      for (let k = 0; k < 6; k++) this.box(glow, x0 + (k + 0.5) * (x1 - x0) / 6, y - 0.052, (z0 + z1) / 2, 0.05, 0.01, (z1 - z0) * 0.8, COLD);
      [z0 + 0.03, z1 - 0.03].forEach((z) => this.box(glow, (x0 + x1) / 2, y - 0.052, z, x1 - x0 - 0.1, 0.01, 0.03, COLD));
      const n = 16, w = (x1 - x0 + 0.24) / n; for (let i = 0; i < n; i++) [z0 - 0.085, z1 + 0.085].forEach((z) => this.box(solid, x0 - 0.12 + (i + 0.5) * w, y - 0.055, z, w, 0.03, 0.07, i % 2 ? DK : YEL)); }
    // ---- stern: one chamfered engine block across the whole width, six round engines in two rows of three, on the centreline
    { const ex0 = XS + 0.02, ex1 = -4.58, zc = (fz0 + dz1) / 2, hw = (dz1 - fz0) / 2, y1 = YT, y0 = YB - 0.04, o = oc(y1, y0, hw, 0.22, zc), n = oc(y1 - 0.12, y0 + 0.12, hw - 0.12, 0.16, zc), xe = ex1 - 0.2, pl = ex0 - 0.09 - ex1;
      this.loft(solid, [ex0, ex1], () => o, (i, j) => this.shade(j < 3 ? CAR : KEEL, SHD[j]), this.shade(CAR, 0.6));
      this.loft(solid, [ex0 + 0.07, ex0 - 0.07], () => oc(y1 + 0.04, y0 - 0.04, hw + 0.04, 0.24, zc), (i, j) => this.shade(KEEL, SHD[j] * 0.75), this.shade(KEEL, 0.55));
      [1, -1].forEach((side) => this.panels(solid, glow, rnd, [ex1, y0 + 0.22, zc + side * hw], [1, 0, 0], [0, 1, 0], [0, 0, side], pl, y1 - y0 - 0.44, 0.39, 0.37, CAR, { fit: 0.12 }));
      this.panels(solid, glow, rnd, [ex1, y1, zc - hw + 0.22], [1, 0, 0], [0, 0, 1], [0, 1, 0], pl, 2 * hw - 0.44, 0.39, 0.7, ROOF, { fit: 0.15 });
      this.panels(solid, glow, rnd, [ex1, y0, zc - hw + 0.22], [1, 0, 0], [0, 0, 1], [0, -1, 0], pl, 2 * hw - 0.44, 0.39, 0.7, this.shade(KEEL, 0.8), { fit: 0.15 });
      this.loft(solid, [ex1 + 0.05, xe], () => o, (i, j) => this.shade(KEEL, SHD[j] * 1.05), null);
      this.loft(solid, [ex1, xe], () => n, () => this.shade(ENG, 0.6), null);
      for (let k = 0; k < 8; k++) this.quad(solid, [xe, o[k][0], o[k][1]], [xe, o[k + 1][0], o[k + 1][1]], [xe, n[k + 1][0], n[k + 1][1]], [xe, n[k][0], n[k][1]], this.shade(KEEL, 0.55));
      this.box(solid, ex1 - 0.01, (y1 + y0) / 2, zc, 0.04, y1 - y0 - 0.3, 2 * hw - 0.3, this.shade(ENG, 0.55));
      const ym = (y1 + y0) / 2, es = []; [ym + 0.37, ym - 0.37].forEach((y) => [-1.45, 0, 1.45].forEach((d) => es.push([zc + d, y])));
      es.forEach((e) => this.engine(solid, glow, ex1, e[1], e[0], 0.33, 0.42, ENG, JET));
      this.engineBlock(solid, glow, rnd, ex1 - 0.02, (y1 - y0) / 2 - 0.2, hw - 0.25, es.map((e) => [e[0] - zc, e[1] - ym, 0.36]), GRB, this.lin('#ffd9a0'), 0);
      this.laser(top, (ex0 + ex1) / 2, y1 + 0.09, zc, 'x', -1, 0.17, 2, TUR, 1); }
    // ---- one low stepped command tower near the stern, on the loading half's deck
    { const x = -3.0, z = 1.25, y = YT;
      this.box(top, x, y + 0.15, z, 1.5, 0.26, 0.95, this.shade(ROOF, 0.9)); this.box(top, x, y + 0.29, z, 1.56, 0.025, 1.01, this.shade(ROOF, 0.55));
      this.box(top, x - 0.1, y + 0.42, z, 1.0, 0.24, 0.66, this.shade(ROOF, 1.0)); this.box(top, x - 0.1, y + 0.55, z, 1.04, 0.02, 0.7, this.shade(ROOF, 0.55));
      this.box(top, x - 0.2, y + 0.63, z, 0.5, 0.14, 0.4, this.shade(ROOF, 1.1));
      [-1, 1].forEach((sd) => { for (let i = 0; i < 6; i++) this.box(topGlow, x - 0.55 + i * 0.22, y + 0.17, z + sd * 0.48, 0.13, 0.03, 0.02, WIN); for (let i = 0; i < 4; i++) this.box(topGlow, x - 0.43 + i * 0.22, y + 0.44, z + sd * 0.335, 0.13, 0.03, 0.02, WIN); });
      this.box(topGlow, x + 0.755, y + 0.17, z, 0.02, 0.03, 0.7, WIN); this.box(topGlow, x + 0.405, y + 0.44, z, 0.02, 0.03, 0.5, WIN);
      this.box(top, x - 0.3, y + 0.86, z + 0.1, 0.03, 0.34, 0.03, this.shade(GRB, 1.7)); }
    // ---- guns: six small light-laser mounts: bow, stern (on the engine block), two along each side
    const kl = 0.17, wy = FT + 0.43, wz = zo - 0.03;
    this.laser(top, dx1 - 0.3, YT + 0.09, dzc, 'x', 1, kl, 2, TUR, 1);
    this.laser(top, 2.0, YT + 0.09, HW - 0.22, 'z', 1, kl, 2, TUR, 1); // four mounts from total firepower: bow, stern, one each side
    this.box(top, -1.9, wy + 0.02, wz, 0.4, 0.04, 0.34, this.shade(CAR, 0.6)); this.laser(top, -1.9, wy + 0.04, wz, 'z', -1, kl, 2, TUR, 1);
    // thrusters, bolted on: side blisters at bow and stern on the hangar wall and on the launch floor's edge; braking bells on the floor's nose and under the deck's front edge;
    // vertical pairs at the corners of the deck, on top of the launch wall, and under both halves
    [3.2, -3.3].forEach((x) => this.wthr(solid, x, -0.15, HW, 1, 0.3, 2, CAR)); [4.0, -3.3].forEach((x) => this.wthr(solid, x, (FT + FB) / 2, fz0, -1, 0.2, 2, KEEL));
    this.bthr(solid, lx1 + 0.2, (FT + FB) / 2 + 0.1, fzc, 1, 0.25, 2, KEEL, 'z'); this.bthr(solid, hx1 + 0.2, 0.02, 1.2, 1, 0.25, 2, KEEL, 'z');
    this.vthr(top, 3.3, YT, HW - 0.5, 1, 0.3, ROOF); this.vthr(top, -3.6, YT, HW - 0.33, 1, 0.3, ROOF); [4.0, -3.6].forEach((x) => { this.vthr(top, x, wy, wz, 1, 0.24, CAR); this.vthr(solid, x, FB, fzc - 0.5, -1, 0.25, KEEL); });
    [3.2, -0.9].forEach((x) => this.vthr(solid, x, YB, 1.17, -1, 0.25, KEEL));
    [2.3, -1.9].forEach((x) => { this.box(solid, x, -0.15, HW + 0.04, 0.18, 0.68, 0.08, this.shade(CAR, 1.22)); this.box(glow, x, 0.12, HW + 0.085, 0.07, 0.05, 0.01, this.lin('#e4ecff')); }); // segment ribs on the hangar wall
    this.duct(top, -2.2, 1.95, 2.0, 1.95, YT, 1, 0.13, 0.1, this.shade(TUR, 0.6)); // power main from the tower forward to the starboard laser
    [top, topGlow].forEach((b) => { for (let k = 1; k < b.p.length; k += 3) b.p[k] += dy; });
    [[solid, top], [glow, topGlow]].forEach((q) => { q[0].p = q[0].p.concat(q[1].p); q[0].c = q[0].c.concat(q[1].c); });
    return { solid, glow };
  }

  // ---------- the Bond (draft 1, 2026-12-08, layout from the picture Paul likes: a spine with boxes hanging off one side) ----------
  // 450 x 40 x 40 m, 3 segments, unarmed. A bare armoured spine down the port edge; standard Lode cargo boxes (30 x 8 x 8 m, Lode rust orange)
  // clamped to it in even rows, sticking out to starboard, each stencilled with a contract number. Bridge block at the bow, two engines aft.
  buildBondCargo(lift) { // the cargo comb, set aside by Paul 2026-12-08 (a civilian freighter at most); not on the canvas
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, top = { p: [], c: [] }, topGlow = { p: [], c: [] };
    const rnd = this.rng(137), dy = lift ? 1.0 : 0;
    const CAR = this.lin('#5f636a'), ROOF = this.lin('#6b6f76'), KEEL = this.lin('#4d5158'), CORE = this.lin('#1d2026'), GRB = this.lin('#444a55');
    const TUR = this.lin('#7f858e'), ENG = this.lin('#3f444d'), RED = this.lin('#b0443b'), JET = this.lin('#f4f7ff'), WIN = this.lin('#e4ecff'), LODE = this.lin('#a8552c'), PLATE = this.lin('#d8d2c4'), INK = this.lin('#2a2420');
    const HW = 0.444, HH = 0.444, SW = 0.111, zs = -HW + SW, zi = zs + SW; // the spine: 10 m wide down the port edge; zi = its inner face, where the boxes lock on
    const xc1 = 3.75, xc0 = -3.85, BL = 2 * HW - 2 * SW, BX = 0.178, BY = 0.178; // cargo run; a box is 30 m (across) x 8 m (along) x 8 m (high)
    const oc = (y1, y0, w, c, zc) => [[y1 - c, zc - w], [y1, zc - (w - c)], [y1, zc + w - c], [y1 - c, zc + w], [y0 + c, zc + w], [y0, zc + w - c], [y0, zc - (w - c)], [y0 + c, zc - w], [y1 - c, zc - w]];
    const SHD = [1.1, 0.98, 1.1, 1.0, 0.8, 0.65, 0.8, 1.0];
    // ---- the spine: a bare armoured beam the full height of the stack, frame ribs along it
    this.loft(solid, [4.3, -4.3], () => oc(HH, -HH, SW, 0.05, zs), (i, j) => this.shade(j === 1 ? ROOF : j > 3 && j < 7 ? KEEL : CAR, SHD[j]), this.shade(CAR, 0.7));
    this.panels(solid, glow, rnd, [-4.3, -HH + 0.05, -HW], [1, 0, 0], [0, 1, 0], [0, 0, -1], 8.6, 2 * HH - 0.1, 0.72, 0.39, CAR, { win: 0.12, fit: 0.08 });
    this.panels(solid, glow, rnd, [-4.3, HH, -HW + 0.05], [1, 0, 0], [0, 0, 1], [0, 1, 0], 8.6, 2 * SW - 0.1, 0.72, 2 * SW - 0.1, ROOF, {});
    this.panels(solid, glow, rnd, [-4.3, -HH, -HW + 0.05], [1, 0, 0], [0, 0, 1], [0, -1, 0], 8.6, 2 * SW - 0.1, 0.72, 2 * SW - 0.1, this.shade(KEEL, 0.8), {});
    [-3.33 / 2, 3.33 / 2].forEach((x) => this.loft(solid, [x + 0.09, x - 0.09], () => oc(HH + 0.04, -HH - 0.04, SW + 0.04, 0.06, zs), (i, j) => this.shade(CAR, SHD[j] * 0.75), this.shade(CAR, 0.55)));
    { const str = 'BOND 0731', h = 0.28, w = str.length * 6 * (h / 7); this.lettering(solid, str, [w / 2, -0.14, -HW - 0.085], [-1, 0, 0], [0, 1, 0], [0, 0, -1], h, this.lin('#e9ebee')); } // on the spine's outer face only
    // three mooring arms on the spine's outer face
    [2.6, 0, -2.6].forEach((x) => { this.box(solid, x, 0.28, -HW - 0.06, 0.3, 0.16, 0.12, this.shade(GRB, 1.4)); this.box(solid, x, 0.28, -HW - 0.16, 0.12, 0.08, 0.14, this.shade(GRB, 1.0)); this.box(solid, x, 0.28, -HW - 0.24, 0.4, 0.06, 0.06, this.shade(TUR, 0.8)); });
    // ---- the cargo: Lode boxes in even rows, locked to the spine by their ends; a clamp rib between columns; a few slots stand empty
    const NR = 4, gy = (2 * HH - NR * BY) / (NR + 1), NC = Math.floor((xc1 - xc0) / (BX + 0.024)), px = (xc1 - xc0) / NC, D = ['0', '1', '2', '3', '4', '7', '8'];
    const num = (n) => { let s = ''; for (let i = 0; i < n; i++) s += D[Math.floor(rnd() * D.length)]; return s; };
    this.box(solid, (xc1 + xc0) / 2, 0, zi + 0.015, xc1 - xc0, 2 * HH - 0.06, 0.03, this.shade(CORE, 1.3));
    for (let c = 0; c <= NC; c++) { const x = xc0 + c * px; this.box(solid, x, 0, zi + 0.11, 0.022, 2 * HH - 0.02, 0.22, this.shade(GRB, 1.35)); if (c % 6 === 0) this.box(solid, x, HH - 0.02, zi + BL / 2, 0.03, 0.04, BL, this.shade(GRB, 1.2)); }
    for (let c = 0; c < NC; c++) for (let r = 0; r < NR; r++) {
      const empty = rnd() < 0.07, x = xc0 + (c + 0.5) * px, y = -HH + gy + BY / 2 + r * (BY + gy), z0 = zi + 0.035, z1 = HW, col = this.shade(LODE, 0.82 + rnd() * 0.36), nA = num(4), nB = num(3);
      if (empty) { this.box(solid, x, y - BY / 2 - gy / 2 + 0.005, zi + 0.12, px - 0.03, 0.012, 0.2, this.shade(GRB, 1.1)); continue; }
      this.box(solid, x, y, (z0 + z1) / 2, BX, BY, z1 - z0, col);
      [z0 + 0.02, (z0 + z1) / 2, z1 - 0.02].forEach((z) => this.box(solid, x, y, z, BX + 0.012, BY + 0.012, 0.025, this.shade(col, 0.7)));
      // manifest plate with the contract number on the outer end
      this.box(solid, x, y + 0.02, z1 + 0.004, BX * 0.74, BY * 0.42, 0.008, PLATE);
      this.lettering(solid, nB, [x - 0.052, y - 0.008, z1 + 0.008], [1, 0, 0], [0, 1, 0], [0, 0, 1], 0.055, INK);
      if (r === NR - 1) { this.box(solid, x, y + BY / 2 + 0.004, z1 - 0.2, BX * 0.74, 0.008, 0.3, PLATE); this.lettering(solid, nA, [x - 0.036, y + BY / 2 + 0.008, z1 - 0.32], [0, 0, 1], [1, 0, 0], [0, 1, 0], 0.072, INK); }
    }
    // ---- bow: the bridge block, full width; the one red band; a low bridge with a dome and a mast
    { const x1 = 5, x0 = xc1 + 0.03, o = (f) => oc(HH * f + 0.03, -HH * f - 0.03, HW * f + 0.03, 0.12, 0);
      this.loft(solid, [x1, x1 - 0.3, x0], (i) => o(i ? 1 : 0.8), (i, j) => this.shade(j === 1 ? ROOF : j > 3 && j < 7 ? KEEL : CAR, SHD[j]), this.shade(CAR, 0.9));
      const la = x1 - 0.33 - x0;
      [1, -1].forEach((side) => this.panels(solid, glow, rnd, [x0, -HH + 0.09, side * (HW + 0.03)], [1, 0, 0], [0, 1, 0], [0, 0, side], la, 2 * HH - 0.18, 0.46, 0.35, CAR, { win: 0.3 }));
      this.panels(solid, glow, rnd, [x0, HH + 0.03, -HW + 0.09], [1, 0, 0], [0, 0, 1], [0, 1, 0], la, 2 * HW - 0.18, 0.46, 0.35, ROOF, {});
      this.panels(solid, glow, rnd, [x0, -HH - 0.03, -HW + 0.09], [1, 0, 0], [0, 0, 1], [0, -1, 0], la, 2 * HW - 0.18, 0.46, 0.35, this.shade(KEEL, 0.8), { fit: 0.2 });
      { const xr = x0 + 0.2, w = 0.22, n = 0.05; [1, -1].forEach((side) => this.box(solid, xr, 0, side * (HW + 0.07), w, 2 * HH - 0.2, n, RED)); this.box(solid, xr, HH + 0.075, 0, w, n, 2 * HW - 0.2, RED); }
      [-0.2, 0.2].forEach((z) => [0.15, -0.15].forEach((y) => this.box(glow, x1 + 0.004, y, z, 0.01, 0.03, 0.12, WIN)));
      const bx = x0 + 0.62, by = HH + 0.06;
      this.box(top, bx, by + 0.07, 0, 0.6, 0.14, 0.62, this.shade(ROOF, 0.9)); this.box(top, bx, by + 0.15, 0, 0.64, 0.02, 0.66, this.shade(ROOF, 0.55));
      this.box(top, bx - 0.04, by + 0.21, 0, 0.36, 0.1, 0.4, this.shade(ROOF, 1.0));
      this.box(top, bx - 0.06, by + 0.3, 0.06, 0.16, 0.08, 0.16, this.shade(TUR, 1.1)); this.box(top, bx - 0.06, by + 0.355, 0.06, 0.1, 0.03, 0.1, this.shade(TUR, 1.25));
      this.box(top, bx - 0.14, by + 0.45, -0.1, 0.025, 0.4, 0.025, this.shade(GRB, 1.7));
      [-1, 1].forEach((sd) => { for (let i = 0; i < 3; i++) this.box(topGlow, bx - 0.18 + i * 0.18, by + 0.08, sd * 0.315, 0.1, 0.028, 0.02, WIN); });
      this.box(topGlow, bx + 0.305, by + 0.08, 0, 0.02, 0.028, 0.46, WIN); }
    // ---- stern: an end plate wider than the stack, two round engines
    { const x0 = xc0 - 0.03, x1 = -4.6, o = oc(HH + 0.06, -HH - 0.06, HW + 0.07, 0.13, 0), n = oc(HH - 0.04, -HH + 0.04, HW - 0.03, 0.09, 0), xe = x1 - 0.14;
      this.loft(solid, [x0, x1], () => o, (i, j) => this.shade(j < 3 ? CAR : KEEL, SHD[j]), this.shade(CAR, 0.75));
      [1, -1].forEach((side) => this.panels(solid, glow, rnd, [x1, -HH + 0.07, side * (HW + 0.07)], [1, 0, 0], [0, 1, 0], [0, 0, side], x0 - x1, 2 * HH - 0.14, 0.37, 0.37, CAR, { fit: 0.15 }));
      this.panels(solid, glow, rnd, [x1, HH + 0.06, -HW + 0.06], [1, 0, 0], [0, 0, 1], [0, 1, 0], x0 - x1, 2 * HW - 0.12, 0.37, 0.38, ROOF, { fit: 0.2 });
      this.panels(solid, glow, rnd, [x1, -HH - 0.06, -HW + 0.06], [1, 0, 0], [0, 0, 1], [0, -1, 0], x0 - x1, 2 * HW - 0.12, 0.37, 0.38, this.shade(KEEL, 0.8), {});
      this.loft(solid, [x1 + 0.04, xe], () => o, (i, j) => this.shade(KEEL, SHD[j] * 1.05), null);
      this.loft(solid, [x1, xe], () => n, () => this.shade(ENG, 0.6), null);
      for (let k = 0; k < 8; k++) this.quad(solid, [xe, o[k][0], o[k][1]], [xe, o[k + 1][0], o[k + 1][1]], [xe, n[k + 1][0], n[k + 1][1]], [xe, n[k][0], n[k][1]], this.shade(KEEL, 0.55));
      this.box(solid, x1 - 0.01, 0, 0, 0.04, 2 * HH - 0.1, 2 * HW - 0.1, this.shade(ENG, 0.55));
      [-0.215, 0.215].forEach((z) => this.engine(solid, glow, x1, 0, z, 0.19, 0.4, ENG, JET));
      this.box(solid, x1 - 0.12, 0, 0, 0.24, 0.6, 0.05, this.shade(GRB, 1.2)); }
    [top, topGlow].forEach((b) => { for (let k = 1; k < b.p.length; k += 3) b.p[k] += dy; });
    [[solid, top], [glow, topGlow]].forEach((q) => { q[0].p = q[0].p.concat(q[1].p); q[0].c = q[0].c.concat(q[1].c); });
    return { solid, glow };
  }

  // ---------- the Bond (draft 2, a troop ship: Paul 2026-12-08 set the cargo comb aside, "it doesn't read as troop transport") ----------
  // 450 m long, 3 segments, unarmed, two regiments. A slim armoured hull with two wide troop blocks, one per regiment: each has barracks
  // tiers of lit ports, a huge drop door on both flanks, landing feet, and its number painted on the roof so it reads from above.
  // A bow ramp for vehicles, a low bridge starboard aft, two engines stacked.
  buildBond(lift, two) { // two = the Bond II: three troop blocks, a riveted armour shell, three light laser mounts on the roofs
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, top = { p: [], c: [] }, topGlow = { p: [], c: [] };
    const rnd = this.rng(137), dy = lift ? 1.0 : 0, Q = Math.SQRT1_2;
    const CAR = this.lin('#5f636a'), ROOF = this.lin('#6b6f76'), KEEL = this.lin('#4d5158'), DARK = this.lin('#15171b'), GRB = this.lin('#444a55'), EDGE = this.lin('#7b8089');
    const TUR = this.lin('#7f858e'), ENG = this.lin('#3f444d'), RED = this.lin('#b0443b'), JET = this.lin('#f4f7ff'), WIN = this.lin('#e4ecff'), YEL = this.lin('#c9980f'), PAINT = this.lin('#d9dbde');
    const HW = two ? 0.47 : 0.42, HH = two ? 0.46 : 0.42, CH = 0.13, PL = two ? { riv: 1, course: 1 } : {};          // the slim hull between the blocks
    const BW = 0.76, BT = 0.56, BB = -0.62, BC = 0.17; // a troop block: 63 m wide, about 50 m tall
    const oc = (y1, y0, w, c) => [[y1 - c, -w], [y1, -(w - c)], [y1, w - c], [y1 - c, w], [y0 + c, w], [y0, w - c], [y0, -(w - c)], [y0 + c, -w], [y1 - c, -w]];
    const SHD = [1.1, 0.98, 1.1, 1.0, 0.8, 0.65, 0.8, 1.0];
    const hullCol = (i, j) => this.shade(j === 1 ? ROOF : j > 3 && j < 7 ? KEEL : CAR, SHD[j]);
    const XB = 4.35, XS = two ? -4.0 : -0.75; // the Bond is the Bond II less one troop block (Paul 2026-12-10): same blocks, 2.4 units shorter
    // ---- the hull, bow to engine block; the bow is blunt and raked back under the chin, like a landing craft
    const st = [[5, 0.34, -0.2, 0.36, 0.1], [XB, HH, -HH, HW, CH], [XS, HH, -HH, HW, CH]];
    this.loft(solid, st.map((u) => u[0]), (i) => oc(st[i][1], st[i][2], st[i][3], st[i][4]), hullCol, this.shade(CAR, 0.8));
    // ---- two troop blocks, one per regiment
    const blocks = two ? [[2.75, '01'], [0.35, '02'], [-2.05, '03']] : [[3.0, '01'], [0.6, '02']], BL = 0.85, BR = 0.2, sc = BL / 1.15; // half length of the full section; length of the ramp at each end
    const necks = [[XS, blocks[blocks.length - 1][0] - BL - BR], [blocks[0][0] + BL + BR, XB]]; for (let k = 1; k < blocks.length; k++) necks.push([blocks[k][0] + BL + BR, blocks[k - 1][0] - BL - BR]);
    necks.forEach((n) => { const la = n[1] - n[0]; if (la < 0.2) return;
      [1, -1].forEach((side) => { this.panels(solid, glow, rnd, [n[0], -HH + CH, side * HW], [1, 0, 0], [0, 1, 0], [0, 0, side], la, 2 * (HH - CH), 0.5, 0.29, CAR, { fit: 0.12, win: 0.1 });
        [1, -1].forEach((dir) => this.panels(solid, glow, rnd, [n[0], dir * (HH - CH), side * HW], [1, 0, 0], [0, dir * Q, -side * Q], [0, dir * Q, side * Q], la, CH / Q, 0.5, CH / Q, this.shade(dir > 0 ? CAR : KEEL, dir > 0 ? 1.1 : 0.9), {})); });
      this.panels(top, topGlow, rnd, [n[0], HH, -(HW - CH)], [1, 0, 0], [0, 0, 1], [0, 1, 0], la, 2 * (HW - CH), 0.5, 0.29, ROOF, { fit: 0.2 });
      this.panels(solid, glow, rnd, [n[0], -HH, -(HW - CH)], [1, 0, 0], [0, 0, 1], [0, -1, 0], la, 2 * (HW - CH), 0.5, 0.29, this.shade(KEEL, 0.85), { fit: 0.15 }); });
    if (two) necks.slice(2).forEach((n) => { const m = (n[0] + n[1]) / 2; // the shell closes over the hull between blocks: a plated collar with a seam and clamp blocks
      this.loft(solid, [n[1] - 0.02, n[0] + 0.02], () => oc(HH + 0.07, -HH - 0.07, HW + 0.1, CH), hullCol, this.shade(CAR, 0.6));
      this.loft(solid, [m + 0.025, m - 0.025], () => oc(HH + 0.1, -HH - 0.1, HW + 0.13, CH), (i, j) => this.shade(CAR, SHD[j] * 0.6), this.shade(CAR, 0.45));
      [1, -1].forEach((side) => [0.2, -0.2].forEach((y) => [m + 0.09, m - 0.09].forEach((x) => this.box(solid, x, y, side * (HW + 0.11), 0.09, 0.14, 0.04, this.shade(EDGE, 0.85)))));
      [m + 0.09, m - 0.09].forEach((x) => this.box(top, x, HH + 0.08, 0, 0.09, 0.03, 0.4, this.shade(ROOF, 0.8))); });
    blocks.forEach((bk, bi) => { const xc = bk[0], x0 = xc - BL, x1 = xc + BL, la = 2 * BL, DW = 0.4, DH = 0.74, dyc = -0.1;
      const bs = [[x1 + BR, HH, -HH, HW, CH], [x1, BT, BB, BW, BC], [x0, BT, BB, BW, BC], [x0 - BR, HH, -HH, HW, CH]];
      this.loft(solid, bs.map((u) => u[0]), (i) => oc(bs[i][1], bs[i][2], bs[i][3], bs[i][4]), hullCol, null);
      // seam bands where the block meets its ramps
      [x1, x0].forEach((x) => this.loft(solid, [x + 0.05, x - 0.05], () => oc(BT + 0.03, BB - 0.03, BW + 0.03, BC), (i, j) => this.shade(CAR, SHD[j] * 0.72), this.shade(CAR, 0.55)));
      [1, -1].forEach((side) => {
        // barracks tiers: plated flank with many lit ports, cut round the drop door
        this.panels(solid, glow, rnd, [x0 + 0.06, BB + BC, side * BW], [1, 0, 0], [0, 1, 0], [0, 0, side], la - 0.12, BT - BB - 2 * BC, 0.44, 0.26, CAR, { win: 0.55, fit: 0.05, riv: two ? 1 : 0, course: two ? 1 : 0, skip: (a0, a1) => a1 > BL - 0.06 - DW + 0.05 && a0 < BL - 0.06 + DW - 0.05 });
        [1, -1].forEach((dir) => this.panels(solid, glow, rnd, [x0 + 0.06, dir > 0 ? BT - BC : BB + BC, side * BW], [1, 0, 0], [0, dir * Q, -side * Q], [0, dir * Q, side * Q], la - 0.12, BC / Q, 0.44, BC / Q, this.shade(dir > 0 ? CAR : KEEL, dir > 0 ? 1.1 : 0.9), {}));
        // the drop door: a dark frame, a raised slab in two leaves, hinge posts, hazard yellow along the sill, cold lights over the lintel
        const z = side * (BW + 0.05);
        this.box(solid, xc, dyc, side * (BW + 0.012), 2 * DW + 0.16, DH + 0.12, 0.03, DARK);
        [-1, 1].forEach((h) => this.box(solid, xc + h * (DW / 2 + 0.005), dyc, z, DW - 0.03, DH, 0.08, this.shade(CAR, 1.12)));
        [-1, 1].forEach((h) => [0.2, -0.12].forEach((y) => this.box(solid, xc + h * DW / 2, dyc + y, side * (BW + 0.095), DW * 0.7, 0.05, 0.02, this.shade(CAR, 0.8))));
        [xc - DW - 0.03, xc + DW + 0.03].forEach((x) => { this.box(solid, x, dyc, side * (BW + 0.07), 0.08, DH + 0.14, 0.14, this.shade(EDGE, 0.9)); [0.3, -0.3].forEach((y) => this.box(solid, x, dyc + y, side * (BW + 0.1), 0.13, 0.1, 0.16, EDGE)); });
        this.hazard(solid, [xc - DW + 0.02, dyc - DH / 2 + 0.01, side * (BW + 0.091)], [1, 0, 0], [0, 1, 0], [0, 0, side], 2 * DW - 0.14, 0.08, 22, YEL, DARK);
        this.box(solid, xc, dyc - DH / 2 - 0.09, side * (BW + 0.1), 2 * DW + 0.3, 0.05, 0.22, this.shade(KEEL, 1.2)); // the sill step the ramp drops from
        [0.2, 0.4, 0.6, 0.8].forEach((f) => this.box(glow, xc - DW + 2 * DW * f, dyc + DH / 2 + 0.09, side * (BW + 0.03), 0.08, 0.025, 0.02, WIN));
      });
      // roof: plating, a raised assembly hatch with a hazard frame, vents, and the regiment's number painted large
      this.panels(top, topGlow, rnd, [x0 + 0.06, BT, -(BW - BC)], [1, 0, 0], [0, 0, 1], [0, 1, 0], la - 0.12, 2 * (BW - BC), 0.46, 0.53, ROOF, PL);
      const nh = 0.5 * 0.84, nw = 11 * nh / 7, nx = xc - 0.55 * sc, hx = xc + 0.6 * sc, hs = 0.52;
      this.box(top, nx, BT + 0.07, 0, nw + 0.12, 0.05, 0.7, this.shade(ROOF, 0.55));
      this.lettering(top, bk[1], [nx - nw / 2, BT + 0.1, nh / 2], [1, 0, 0], [0, 0, -1], [0, 1, 0], nh, PAINT);
      this.box(top, hx, BT + 0.08, 0, hs, 0.06, hs, this.shade(ROOF, 1.1)); this.box(top, hx, BT + 0.115, 0, hs - 0.12, 0.02, hs - 0.12, this.shade(ROOF, 0.7));
      [[hx - hs / 2 - 0.03, 0, 0.04, hs + 0.08], [hx + hs / 2 + 0.03, 0, 0.04, hs + 0.08], [hx, hs / 2 + 0.02, hs + 0.1, 0.04], [hx, -hs / 2 - 0.02, hs + 0.1, 0.04]].forEach((q, k) => { for (let i = 0; i < 6; i++) { const lx = k < 2 ? q[2] : q[2] / 6, lz = k < 2 ? q[3] / 6 : q[3]; this.box(top, q[0] + (k < 2 ? 0 : (i - 2.5) * lx), BT + 0.085, q[1] + (k < 2 ? (i - 2.5) * lz : 0), lx, 0.03, lz, i % 2 ? DARK : YEL); } });
      // Bond II: a light laser twin on the hatch plate of each block: port, starboard, aft (30 a side, 30 rear)
      if (two) { const d = [['z', -1], ['z', 1], ['x', -1]][bi]; this.laser(top, hx, BT + 0.125, 0, d[0], d[1], 0.23, 2, TUR, 1, 0.8); }
      [-0.42, 0.42].forEach((z) => { this.box(top, nx, BT + 0.06, z, nw + 0.12, 0.04, 0.1, DARK); for (let k = 0; k < 9; k++) this.box(top, nx - (nw + 0.12) / 2 + 0.05 + k * (nw + 0.02) / 9, BT + 0.085, z, 0.03, 0.02, 0.09, this.shade(ROOF, 0.9)); });
      // belly: plating, two pairs of landing feet, cold work lights
      this.panels(solid, glow, rnd, [x0 + 0.06, BB, -(BW - BC)], [1, 0, 0], [0, 0, 1], [0, -1, 0], la - 0.12, 2 * (BW - BC), 0.46, 0.53, this.shade(KEEL, 0.85), { fit: 0.2 });
      [xc + 0.7 * sc, xc - 0.7 * sc].forEach((x) => [-0.36, 0.36].forEach((z) => { this.box(solid, x, BB - 0.07, z, 0.6 * sc, 0.14, 0.3, this.shade(KEEL, 1.1)); this.box(solid, x, BB - 0.17, z, 0.44 * sc, 0.06, 0.22, this.shade(KEEL, 0.7)); this.box(glow, x + 0.31 * sc, BB - 0.05, z, 0.02, 0.03, 0.1, WIN); }));
    });
    // thrusters, bolted on: side blisters on the bow neck and on the engine block, a braking bell each side under the bow, vertical pairs on the outer corners of the first and last troop blocks, above and below
    { const b0 = blocks[0][0] + BL - 0.25, b1 = blocks[blocks.length - 1][0] - BL + 0.25, k = two ? 0.13 : 0.16;
      [1, -1].forEach((side) => { this.wthr(solid, two ? 3.75 : 4.45, 0, side * (HW + (two ? 0.09 : -0.01)), side, two ? 0.17 : 0.14, 1, CAR); this.wthr(solid, XS - 0.3, 0, side * (HW + 0.06), side, 0.16, 2, CAR); this.bthr(solid, XB - 0.1, -HH - 0.06, side * 0.2, 1, 0.16, 1, KEEL); this.wedge(solid, XB - 0.18, XB - 0.85, -HH - 0.125, -HH + 0.01, 0.07, { zc: side * 0.2 }, this.shade(KEEL, 1.25));
        [b0, b1].forEach((x) => { this.vthr(top, x, BT, side * (BW - BC - 0.12), 1, 0.16, ROOF); this.vthr(solid, x, BB, side * (BW - BC - 0.12), -1, 0.16, KEEL); }); }); }
    // ---- bow: the vehicle ramp, a slab hinged at the chin with a hazard sill; the one red band just behind it
    { const A = [5, -0.2, 0], Bv = [0, 0.54, 0]; const ny = 0.54;
      this.box(solid, 5.005, 0.07, 0, 0.03, 0.5, 0.6, DARK); this.box(solid, 5.03, 0.09, 0, 0.05, 0.4, 0.5, this.shade(CAR, 1.15));
      [0.2, 0.0].forEach((y) => this.box(solid, 5.06, y, 0, 0.02, 0.04, 0.42, this.shade(CAR, 0.8)));
      this.hazard(solid, [5.056, -0.115, -0.24], [0, 0, 1], [0, 1, 0], [1, 0, 0], 0.42, 0.05, 10, YEL, DARK);
      [-0.3, 0.3].forEach((z) => this.box(solid, 5.02, 0.07, z, 0.1, 0.52, 0.07, EDGE));
      const xr = XB - (two ? 0.22 : 0.15), w = 0.2, n = 0.05; [1, -1].forEach((side) => this.box(solid, xr, 0, side * (HW + 0.07), w, 2 * (HH - CH) - 0.02, n, RED)); this.box(top, xr, HH + 0.055, 0, w, 0.03, 2 * (HW - CH) - 0.02, RED);
      // armour bands round the raked bow, so the taper is not a bare wedge
      const bp = (t) => { const a = st[0], b = st[1], m = (k) => a[k] + (b[k] - a[k]) * t; return oc(m(1) + 0.025, m(2) - 0.025, m(3) + 0.025, m(4)); };
      [[0.12, 0.3], [0.52, 0.7]].forEach((q) => this.loft(solid, [5 + (XB - 5) * q[0], 5 + (XB - 5) * q[1]], (i) => bp(q[i]), (i, j) => this.shade(j === 1 ? ROOF : j > 3 && j < 7 ? KEEL : CAR, SHD[j] * 0.8), this.shade(CAR, 0.55)));
      [-0.12, 0.12].forEach((z) => this.box(glow, 5 + (XB - 5) * 0.41, 0.3, z, 0.1, 0.02, 0.05, WIN)); }
    // ---- spine plate along the roof, joining the blocks; the bridge: low, two steps, starboard aft
    this.box(top, (XB - 0.5 + XS) / 2, HH + 0.05, 0, XB - 0.5 - XS, 0.08, 0.26, this.shade(ROOF, 0.9));
    { const bx = XS + (two ? 0.48 : -0.25), bz = 0.14, by = HH + (two ? 0.03 : 0.23); // Bond (300 m): no room on the neck, the bridge sits on the engine block
      this.wedge(top, bx + 0.42, bx - 0.42, by, by + 0.17, 0.26, { zc: bz, f: 0.1, r: 0.06, s: 0.04 }, this.shade(ROOF, 0.95));
      this.wedge(top, bx + 0.2, bx - 0.3, by + 0.17, by + 0.29, 0.17, { zc: bz, f: 0.07, r: 0.04, s: 0.03 }, this.shade(ROOF, 1.08));
      for (let k = 0; k < 4; k++) this.box(topGlow, bx + 0.375, by + 0.1, bz - 0.15 + k * 0.1, 0.02, 0.03, 0.06, WIN);
      [-1, 1].forEach((sd) => { for (let i = 0; i < 4; i++) this.box(topGlow, bx - 0.28 + i * 0.16, by + 0.09, bz + sd * 0.245, 0.09, 0.026, 0.02, WIN); });
      if (!this._hand) { this.box(top, bx - 0.2, by + 0.5, bz - 0.08, 0.025, 0.42, 0.025, this.shade(GRB, 1.7)); this.box(top, bx - 0.1, by + 0.4, bz + 0.08, 0.02, 0.22, 0.02, this.shade(GRB, 1.7)); } }
    { const str = two ? 'BOND 0842' : 'BOND 0731', h = two ? 0.11 : 0.07, w = str.length * 6 * (h / 7), xl = two ? XS + 0.03 : XS - 0.58, ry = two ? -0.02 : 0.33, rz = HW + (two ? 0 : 0.06); [1, -1].forEach((side) => this.box(solid, xl + w / 2 - 0.01, ry, side * (rz + 0.085), w + (two ? 0.12 : 0.04), h + 0.1, 0.02, this.shade(CAR, 0.5))); this.registry(solid, str, xl, ry - h / 2, rz + 0.097, h); }
    // ---- stern: a full-height cut-corner block, two round engines stacked on the centreline inside a frame
    { const x0 = XS + 0.02, x1 = XS - 0.6, hy = HH + 0.2, hz = HW + 0.06, o = oc(hy, -hy, hz, 0.16), n = oc(hy - 0.09, -hy + 0.09, hz - 0.09, 0.11), xe = x1 - 0.14;
      this.loft(solid, [x0 + 0.3, x0, x1], (i) => (i ? o : oc(HH, -HH, HW, CH)), hullCol, this.shade(CAR, 0.75));
      [1, -1].forEach((side) => this.panels(solid, glow, rnd, [x1, -hy + 0.16, side * hz], [1, 0, 0], [0, 1, 0], [0, 0, side], x0 - x1, 2 * hy - 0.32, 0.3, 0.3, CAR, { fit: 0.2 }));
      this.panels(top, topGlow, rnd, [x1, hy, -hz + 0.16], [1, 0, 0], [0, 0, 1], [0, 1, 0], x0 - x1, 2 * hz - 0.32, 0.3, 0.3, ROOF, { fit: 0.2 });
      this.loft(solid, [x1 + 0.04, xe], () => o, (i, j) => this.shade(KEEL, SHD[j] * 1.05), null);
      this.loft(solid, [x1, xe], () => n, () => this.shade(ENG, 0.6), null);
      for (let k = 0; k < 8; k++) this.quad(solid, [xe, o[k][0], o[k][1]], [xe, o[k + 1][0], o[k + 1][1]], [xe, n[k + 1][0], n[k + 1][1]], [xe, n[k][0], n[k][1]], this.shade(KEEL, 0.55));
      this.box(solid, x1 - 0.01, 0, 0, 0.04, 2 * hy - 0.2, 2 * hz - 0.2, this.shade(ENG, 0.55));
      [0.29, -0.29].forEach((y) => this.engine(solid, glow, x1, y, 0, two ? 0.26 : 0.23, 0.42, ENG, JET));
      [-1, 1].forEach((sd) => { for (let k = 0; k < 5; k++) this.box(solid, x1 - 0.05, -0.3 + k * 0.15, sd * 0.38, 0.1, 0.05, 0.1, this.shade(GRB, 0.9 + (k % 2) * 0.4)); }); }
    [top, topGlow].forEach((b) => { for (let k = 1; k < b.p.length; k += 3) b.p[k] += dy; });
    [[solid, top], [glow, topGlow]].forEach((q) => { q[0].p = q[0].p.concat(q[1].p); q[0].c = q[0].c.concat(q[1].c); });
    if (!two) { let lo = 1e9, hi = -1e9; for (let k = 0; k < solid.p.length; k += 3) { lo = Math.min(lo, solid.p[k]); hi = Math.max(hi, solid.p[k]); } const sh = (lo + hi) / 2; this.bondLen = hi - lo; [solid, glow].forEach((b) => { for (let k = 0; k < b.p.length; k += 3) b.p[k] -= sh; }); } // centre the shorter hull
    return { solid, glow };
  }

  // ---------- the Rake (Collective; was the Crowbar. Paul 2026-12-10: derive the shape from the function, an H with the bar set aft, raw industrial, no containers) ----------
  // A fast broadside gunship that lives on its screens. Two gun hulls, each the keel of a Hand ore hauler, side by side: each carries its battery on an outboard
  // gun gallery, so the hull itself shelters the guns from the other side and the magazines sit behind them. The screen plant, the ship's real armour, hangs in the
  // crossbar between the hulls, the safest place on the ship. Its heat goes to two radiator vanes that stand out of the after quarters: that is why nothing fires aft.
  // About 480 m long, 225 m over the galleries. 1 unit = 45 m.
  buildRake(lift) {
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, rnd = this.rng(911), Q = Math.SQRT1_2;
    const STEEL = this.lin('#a3a5a4'), RUST = this.lin('#3d4146'), PALE = this.lin('#b9bbb8'), DARK = this.lin('#1b1c1e'), RAIL = this.lin('#2f3236'), CAP = this.lin('#8b8e90');
    const GUN = this.lin('#74777a'), ENG = this.lin('#3a3c3f'), JET = this.lin('#eef3ff'), COLD = this.lin('#dfe9ff'), ION = this.lin('#8fd0ff'), RAD = this.lin('#26282c'), YEL = this.lin('#b9952a');
    const ZC = 1.4, HW = 0.4, HH = 0.45, CH = 0.1;
    const pr = (y1, y0, za, zb, c) => [[y1 - c, za], [y1, za + c], [y1, zb - c], [y1 - c, zb], [y0 + c, zb], [y0, zb - c], [y0, za + c], [y0 + c, za], [y1 - c, za]];
    const SHD = [1.08, 1.0, 1.08, 0.94, 0.78, 0.62, 0.78, 0.94];
    const bar = (p, q, t, col) => { const d = [q[0] - p[0], q[1] - p[1], q[2] - p[2]], L = Math.hypot(d[0], d[1], d[2]), A = [d[0] / L, d[1] / L, d[2] / L];
      const up = Math.abs(A[1]) > 0.9 ? [0, 0, 1] : [0, 1, 0]; let B = [A[1] * up[2] - A[2] * up[1], A[2] * up[0] - A[0] * up[2], A[0] * up[1] - A[1] * up[0]]; const bl = Math.hypot(B[0], B[1], B[2]); B = [B[0] / bl, B[1] / bl, B[2] / bl];
      const N = [A[1] * B[2] - A[2] * B[1], A[2] * B[0] - A[0] * B[2], A[0] * B[1] - A[1] * B[0]]; this.obox(solid, p, A, B, N, 0, L, -t / 2, t / 2, -t / 2, t / 2, col); };
    const skin = (x0, x1, hh, hw, zc, col, o) => { const la = x0 - x1; // plate the four flat faces of a trunk section
      [1, -1].forEach((sd) => this.panels(solid, glow, rnd, [x1, -hh + CH, zc + sd * hw], [1, 0, 0], [0, 1, 0], [0, 0, sd], la, 2 * (hh - CH), 0.5, 0.36, col, o));
      [1, -1].forEach((dir) => this.panels(solid, glow, rnd, [x1, dir * hh, zc - hw + CH], [1, 0, 0], [0, 0, 1], [0, dir, 0], la, 2 * (hw - CH), 0.5, 0.3, this.shade(col, dir > 0 ? 1.06 : 0.8), o)); };
    [1, -1].forEach((side) => { const zc = side * ZC, za = zc - HW, zb = zc + HW, zo = zc + side * HW, zi = zc - side * HW;
      // ---- the head: a blunt cap of thick rock-filled plate, the only real armour on the ship, bolted over the keel's old bow
      { const TH = HH + 0.13, TW = HW + 0.12, st = [[5.33, 0.3, -0.34, 0.3], [4.95, TH, -TH, TW], [4.15, TH, -TH, TW], [3.95, HH, -HH, HW]];
        this.loft(solid, st.map((u) => u[0]), (i) => pr(st[i][1], st[i][2], zc - st[i][3], zc + st[i][3], i ? CH : 0.07), (i, j) => this.shade(CAP, SHD[j] * (i === 2 ? 0.8 : 1)), this.shade(CAP, 0.7));
        [4.9, 4.2].forEach((x) => this.loft(solid, [x + 0.05, x - 0.05], () => pr(TH + 0.04, -TH - 0.04, zc - TW - 0.04, zc + TW + 0.04, CH), (i, j) => this.shade(RAIL, SHD[j]), this.shade(RAIL, 0.7)));
        this.box(solid, 5.325, -0.02, zc, 0.04, 0.4, 0.44, DARK); // the nose recess the braking bell fires from
        this.wedge(solid, 5.42, 4.95, 0.2, 0.34, 0.3, { f: 0.12, r: -0.1, s: 0.04, zc }, this.shade(CAP, 1.1)); this.wedge(solid, 5.5, 4.95, -0.4, -0.24, 0.3, { f: -0.1, r: 0, s: 0, zc }, this.shade(CAP, 0.8)); // brow and chin: the cap's plates run on past the nose
        [1, -1].forEach((sd) => this.box(solid, 5.2, -0.03, zc + sd * 0.31, 0.5, 0.5, 0.06, this.shade(CAP, 0.9)));
        [1, -1].forEach((sd) => { for (let k = 0; k < 4; k++) if (sd !== side) this.box(solid, 4.4 + k * 0.1, 0.3, zc + sd * (HW + 0.13), 0.05, 0.05, 0.05, DARK); });
        this.bthr(solid, 5.33 + 0.084, 0, zc, 1, 0.14, 1, CAP); // braking bell sunk in the nose
        this.mountGun(solid, glow, 'cheavy', 4.55, HH + 0.13, zc, 'x', 1, 0.05, GUN); // chase gun: bears ahead and out to its own side
        this.mountGun(solid, glow, 'wcpulse', 4.55, 0.04, zc + side * (HW + 0.165), 'z', side, 0.05, GUN); // pulse gun under the head
        this.vthr(solid, 4.55, -HH - 0.13, zc, -1, 0.13, CAP); }
      // ---- the gun section: the hauler's keel trunk, plated in whatever was to hand; magazines inside, the gallery outside
      { const SD = this.shade(STEEL, 0.78), cols = [STEEL, SD, RUST, STEEL, PALE, SD, STEEL, SD];
        this.loft(solid, [4.0, 0.2], () => pr(HH, -HH, za, zb, CH), (i, j) => this.shade(STEEL, SHD[j] * 0.7), this.shade(STEEL, 0.5));
        for (let k = 0; k < 8; k++) skin(k ? 4.2 - k * 0.5 : 3.95, 3.7 - k * 0.5, HH, HW, zc, cols[(k + (side > 0 ? 0 : 3)) % 8], { riv: 1, course: 1 });
        for (let x = 3.2; x > 0.1; x -= 1.0) this.loft(solid, [x + 0.04, x - 0.04], () => pr(HH + 0.07, -HH - 0.07, za - 0.07, zb + 0.07, CH), (i, j) => this.shade(RAIL, SHD[j]), this.shade(RAIL, 0.7)); // the keel's ring frames, left showing
        this.vthr(solid, 3.6, HH, zc + side * 0.12, 1, 0.13, STEEL);
        // the magazine casemate: a raised armoured back along the inboard edge of the roof, so the hull steps down toward the enemy: casemate, roof, gallery
        { const hz = zc - side * 0.17, hw = 0.2; this.wedge(solid, 3.3, 0.45, HH - 0.02, HH + 0.2, hw, { f: 0.25, r: 0.25, s: 0.04, zc: hz }, this.shade(CAP, 0.92));
          for (let x = 2.8; x > 0.8; x -= 0.5) { this.box(solid, x, HH + 0.215, hz, 0.3, 0.03, 0.26, this.shade(x % 1 ? STEEL : RUST, 0.9)); this.box(solid, x + 0.25, HH + 0.1, hz + side * 0.2, 0.05, 0.2, 0.05, RAIL); }
          this.box(solid, 1.9, HH + 0.1, hz - side * 0.2, 2.5, 0.08, 0.04, RAIL); }
        // the keel girder under the trunk: the hauler's old backbone, deepest under the magazines
        this.wedge(solid, 3.9, 0.3, -HH - 0.16, -HH + 0.02, 0.16, { f: -0.3, r: -0.3, s: 0, zc }, this.shade(RAIL, 0.9)); for (let x = 3.4; x > 0.6; x -= 0.5) this.box(solid, x, -HH - 0.08, zc, 0.06, 0.2, 0.42, RAIL);
        // the battery: one heavy triple a flank on the Collective's wall mount, let into an armoured casemate on the outer face. The casemate is the thickest plate on the
        // trunk because the magazine is right behind it; the mount's stub goes through it, so shells never leave the armour. One big gun a side, not a row of small ones.
        { const gx = 2.1, t = 0.16;
          this.box(solid, gx, 0, zo + side * t / 2, 2.3, 2 * HH + 0.14, t, this.shade(CAP, 0.95));
          [1, -1].forEach((e) => this.quad(solid, [gx + e * 1.15, HH + 0.07, zo + side * t], [gx + e * 1.15, -HH - 0.07, zo + side * t], [gx + e * 1.6, -HH + 0.05, zo], [gx + e * 1.6, HH - 0.05, zo], this.shade(CAP, e > 0 ? 1.05 : 0.8)));
          [1, -1].forEach((e) => [1, -1].forEach((u) => this.tri(solid, [gx + e * 1.15, u * (HH + 0.07), zo + side * t], [gx + e * 1.6, u * (HH - 0.05), zo], [gx + e * 1.15, u * (HH + 0.07), zo], this.shade(CAP, u > 0 ? 1.1 : 0.7))));
          [1, -1].forEach((e) => { this.box(solid, gx + e * 1.0, 0, zo + side * (t + 0.03), 0.1, 2 * HH + 0.2, 0.06, RAIL); for (let k = -3; k <= 3; k++) this.box(solid, gx + e * 1.0, k * 0.14, zo + side * (t + 0.07), 0.05, 0.05, 0.03, DARK); });
          this.mountGun(solid, glow, 'wctriple', gx, 0, zo + side * t, 'z', side, 0.058, GUN);
          this.hazard(solid, [gx - 1.1, -HH - 0.06, zo + side * (t + 0.005)], [1, 0, 0], [0, 1, 0], [0, 0, side], 2.2, 0.05, 30, YEL, DARK);
          this.wthr(solid, 3.55, -0.2, zo + side * 0.09, side, 0.13, 2, STEEL); }
        // inboard face: the coolant main to the screen plant and the propellant line, clipped to the frames
        this.box(solid, 0.9, -0.2, zi - side * 0.1, 6.0, 0.1, 0.1, PALE); this.box(solid, 0.9, 0.12, zi - side * 0.09, 6.0, 0.07, 0.07, RUST);
        for (let x = 3.7; x > -2.0; x -= 0.5) this.box(solid, x, -0.04, zi - side * 0.09, 0.06, 0.46, 0.1, RAIL); }
      // ---- the tank section: the keel stripped to its girders, three propellant drums and the spine pipe showing
      { const x0 = 0.2, x1 = -2.0, cy = HH - 0.05, cz = HW - 0.05, n = 4, dx = (x0 - x1) / n;
        [[cy, -cz], [cy, cz], [-cy, -cz], [-cy, cz]].forEach((q) => this.box(solid, (x0 + x1) / 2, q[0], zc + q[1], x0 - x1, 0.1, 0.1, RAIL));
        for (let k = 0; k <= n; k++) { const x = x0 - k * dx; [-cz, cz].forEach((z) => this.box(solid, x, 0, zc + z, 0.08, 2 * cy, 0.08, RAIL)); [-cy, cy].forEach((y) => this.box(solid, x, y, zc, 0.08, 0.08, 2 * cz, RAIL));
          if (k < n) { const sg = k % 2 ? 1 : -1; [-cz, cz].forEach((z) => bar([x, sg * cy, zc + z], [x - dx, -sg * cy, zc + z], 0.06, this.shade(RAIL, 0.85))); [-cy, cy].forEach((y) => bar([x, y, zc + sg * cz], [x - dx, y, zc - sg * cz], 0.06, this.shade(RAIL, 0.85))); } }
        this.cylX(solid, x0, x1, 0, zc, 0.09, 0.09, 8, PALE, null, null);
        [[-0.27, PALE], [-0.9, RUST], [-1.53, PALE]].forEach((t) => { this.cylX(solid, t[0] + 0.25, t[0] - 0.25, 0, zc, 0.3, 0.3, 14, t[1], this.shade(t[1], 0.7), this.shade(t[1], 0.7));
          [0.14, -0.14].forEach((d) => this.cylX(solid, t[0] + d + 0.025, t[0] + d - 0.025, 0, zc, 0.32, 0.32, 14, DARK, DARK, DARK)); this.box(solid, t[0], 0.32, zc, 0.1, 0.08, 0.1, YEL); }); }
      // ---- the machinery block, where the crossbar lands: reactor and screen feed; the engine behind it
      { const MH = 0.56, MW = 0.5, x0 = -2.0, x1 = -3.5, ma = zc - MW, mb = zc + MW;
        this.loft(solid, [x0 + 0.02, x0 - 0.12, x1 + 0.1, x1, -4.3], (i) => (i === 0 ? pr(HH, -HH, za, zb, CH) : i === 4 ? pr(0.5, -0.5, zc - 0.44, zc + 0.44, 0.2) : pr(MH, -MH, ma, mb, 0.14)), (i, j) => this.shade(i === 3 ? RAIL : STEEL, SHD[j] * 0.8), this.shade(STEEL, 0.5));
        skin(x0 - 0.15, x1 + 0.1, MH, MW, zc, STEEL, { riv: 1, course: 1 }); skin(-2.6, -3.1, MH, MW, zc, this.shade(STEEL, 0.78), { riv: 1, course: 1 });
        this.engine(solid, glow, -4.3, 0, zc, 0.46, 0.95, ENG, JET);
        for (let k = 0; k < 8; k++) { const a = k / 8 * 6.2832 + 0.39; this.box(solid, -3.9, Math.sin(a) * 0.5, zc + Math.cos(a) * 0.46, 0.8, 0.07, 0.07, RAIL); } // thrust struts onto the block
        this.vthr(solid, -3.2, MH, zc, 1, 0.14, STEEL); this.vthr(solid, -3.2, -MH, zc, -1, 0.14, STEEL);
        this.wthr(solid, -2.4, -0.36, zc + side * (MW + 0.05), side, 0.13, 2, STEEL);
        // the radiator vane: two dark panels in a pale tube frame on a root girder, swept aft, standing out of the after quarter
        const zr = zc + side * MW, T = (x, w) => [x, 0.1, zr + side * w], VS = 1.15, rt = [[-2.15, 0.05], [-3.4, 0.05], [-3.5, VS], [-2.75, VS]];
        [0.1, -0.02].forEach((y, li) => { const P = rt.map((q) => [q[0] - li * 0.08, y, zr + side * q[1]]);
          this.quad(solid, P[0], P[1], P[2], P[3], this.shade(RAD, 1 - li * 0.25)); this.quad(solid, P[0].map((v, i) => (i === 1 ? v - 0.025 : v)), P[1].map((v, i) => (i === 1 ? v - 0.025 : v)), P[2].map((v, i) => (i === 1 ? v - 0.025 : v)), P[3].map((v, i) => (i === 1 ? v - 0.025 : v)), this.shade(RAD, 0.6));
          for (let k = 0; k < 4; k++) bar(P[k].map((v, i) => (i === 1 ? v - 0.012 : v)), P[(k + 1) % 4].map((v, i) => (i === 1 ? v - 0.012 : v)), 0.05, PALE);
          for (let k = 1; k < 9; k++) { const f = k / 9, a = [P[0][0] + (P[3][0] - P[0][0]) * f, y + 0.004, P[0][2] + (P[3][2] - P[0][2]) * f], b = [P[1][0] + (P[2][0] - P[1][0]) * f, y + 0.004, P[1][2] + (P[2][2] - P[1][2]) * f]; bar(a, b, 0.022, this.shade(PALE, 0.55)); } });
        bar([-2.3, -0.2, zr], [-2.85, 0.03, zr + side * (VS - 0.1)], 0.08, RAIL); bar([-3.3, -0.2, zr], [-3.4, 0.03, zr + side * (VS - 0.1)], 0.08, RAIL);
        { const zt = zr + side * VS, P = [[-2.72, -0.42], [-3.55, -0.42], [-3.7, 0.62], [-3.1, 0.62]]; // the tip plates: the same panel stood on edge, above and below, to get the area back the short vane lost
          [0.03, -0.03].forEach((d) => this.quad(solid, [P[0][0], P[0][1], zt + d], [P[1][0], P[1][1], zt + d], [P[2][0], P[2][1], zt + d], [P[3][0], P[3][1], zt + d], this.shade(RAD, d * side > 0 ? 1 : 0.8)));
          for (let k = 0; k < 4; k++) bar([P[k][0], P[k][1], zt], [P[(k + 1) % 4][0], P[(k + 1) % 4][1], zt], 0.06, PALE);
          for (let k = 1; k < 6; k++) { const f = k / 6; bar([P[0][0] + (P[3][0] - P[0][0]) * f, P[0][1] + (P[3][1] - P[0][1]) * f, zt + side * 0.035], [P[1][0] + (P[2][0] - P[1][0]) * f, P[1][1] + (P[2][1] - P[1][1]) * f, zt + side * 0.035], 0.022, this.shade(PALE, 0.55)); } } this.box(solid, -2.8, 0.04, zr + side * 0.06, 1.3, 0.2, 0.12, RAIL); }
    });
    // ---- the crossbar: a girder frame between the machinery blocks; the screen plant slung in the middle of it, the bridge cab hung on its forward chord
    { const xa = -2.2, xb = -3.3, cy = 0.4, zi = ZC - 0.5;
      [xa, xb].forEach((x) => [cy, -cy].forEach((y) => this.box(solid, x, y, 0, 0.12, 0.12, 2 * zi, RAIL)));
      [1, -1].forEach((sd) => { [0.72, zi - 0.02].forEach((z) => { [xa, xb].forEach((x) => this.box(solid, x, 0, sd * z, 0.08, 2 * cy, 0.08, RAIL)); [cy, -cy].forEach((y) => this.box(solid, (xa + xb) / 2, y, sd * z, xa - xb, 0.08, 0.08, RAIL)); });
        [cy, -cy].forEach((y) => { bar([xa, y, sd * 0.72], [xb, y, sd * zi], 0.06, this.shade(RAIL, 0.85)); bar([xb, y, sd * 0.72], [xa, y, sd * zi], 0.06, this.shade(RAIL, 0.85)); });
        [xa, xb].forEach((x) => bar([x, cy, sd * 0.72], [x, -cy, sd * zi], 0.06, this.shade(RAIL, 0.85)));
        [-2.5, -3.0].forEach((x, i) => this.box(solid, x, i ? -0.14 : 0.14, sd * (0.58 + zi) / 2, 0.14, 0.14, zi - 0.56, i ? RUST : PALE)); }); // feed and return, plant to hull
      // the screen plant: a fat drum in bolted sections, four emitter coils round it, capacitor drums each side
      this.cylX(solid, -2.2, -3.55, 0, 0, 0.6, 0.6, 20, STEEL, this.shade(DARK, 1.6), this.shade(DARK, 1.6));
      this.cylX(solid, -3.55, -3.7, 0, 0, 0.6, 0.36, 20, RAIL, null, DARK);
      [-2.5, -2.92, -3.34].forEach((x) => { this.cylX(solid, x + 0.09, x - 0.09, 0, 0, 0.68, 0.68, 20, PALE, DARK, DARK); this.cylX(glow, x + 0.03, x - 0.03, 0, 0, 0.695, 0.695, 20, this.shade(ION, 0.75), null, null); });
      for (let k = 0; k < 10; k++) { const a = k / 10 * 6.2832; this.box(solid, -2.9, Math.sin(a) * 0.63, Math.cos(a) * 0.63, 1.3, 0.05, 0.05, RAIL); }
      // the bridge front: the crossbar's forward face is one armoured wall from hull to hull, sloped back, shielding the plant from ahead; the bridge is the raised
      // middle of that wall, looking forward down the gap between the gun hulls. Not a cab hung on: it is the bar's own bulkhead.
      this.wedge(solid, -1.72, xa + 0.02, -0.5, 0.5, zi, { f: 0.22, r: 0, s: 0 }, this.shade(STEEL, 0.9));
      this.panels(solid, glow, rnd, [-1.72, -0.5, -zi + 0.04], [0, 0, 1], [-0.215, 0.977, 0], [0.977, 0.215, 0], 2 * zi - 0.08, 1.0, 0.45, 0.32, CAP, { riv: 1, course: 1 });
      this.wedge(solid, -1.9, -2.5, 0.5, 0.74, 0.46, { f: 0.16, r: 0.1, s: 0.08 }, this.shade(CAP, 0.95)); this.wedge(solid, -2.05, -2.45, 0.74, 0.8, 0.3, { f: 0.04, r: 0.04, s: 0.04 }, RAIL);
      for (let k = 0; k < 7; k++) this.box(glow, -1.99, 0.64, -0.3 + k * 0.1, 0.02, 0.045, 0.06, COLD);
      [1, -1].forEach((sd) => { for (let k = 0; k < 3; k++) this.box(glow, -2.1 - k * 0.12, 0.63, sd * 0.4, 0.07, 0.04, 0.02, COLD); this.wedge(solid, -1.85, -2.4, 0.5, 0.6, 0.2, { f: 0.1, r: 0, s: 0, zc: sd * 0.68 }, this.shade(STEEL, 1.05)); });
      this.box(solid, -2.3, 1.0, 0.1, 0.03, 0.42, 0.03, PALE); this.box(solid, -2.38, 0.94, -0.12, 0.03, 0.3, 0.03, PALE);
      this.box(solid, (-1.72 + xa) / 2, -0.52, 0, xa + 1.72 < 0 ? -(xa + 1.72) : 0.4, 0.06, 2 * zi, RAIL); }
    return { solid, glow };
  }

  // ---------- the Mender (Collective; Paul 2026-12-10: stats -> function -> form, "don't forget the hospital thing") ----------
  // The fleet's aid station. The stats: the weakest hull of any Collective warship (600), slow, but the best sensors in the fleet, long heavy guns that bear ahead and
  // never aft, light lasers all round, two squadrons, a weak hold beam. So: it stands behind the line, watches the whole fight, pulls lifeboats in, takes the wounded
  // aboard, and keeps fighters off itself. Form: A SHIELD HELD IN FRONT OF THE WOUNDED. A wide slab of thick plate across the bow, wider and taller than anything behind
  // it, with the heavy guns in its face; behind it a bare girder spine carrying, in order, the sensor masts (tall enough to see over the shield), a through hangar with
  // the recovery beam under it, and the wards: four pressure vessels painted white with one sky-blue band, so nobody can say they did not see what they were shooting at.
  // About 375 m long, 190 m across the shield. 1 unit = 45 m.
  buildMender(lift) {
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, rnd = this.rng(417);
    const STEEL = this.lin('#5e5f5f'), RUST = this.lin('#684838'), PALE = this.lin('#9c9a90'), DARK = this.lin('#1b1c1e'), RAIL = this.lin('#494b4d'), CAP = this.lin('#85867f');
    const GUN = this.lin('#74777a'), ENG = this.lin('#3a3c3f'), JET = this.lin('#eef3ff'), COLD = this.lin('#dfe9ff'), ION = this.lin('#8fd0ff'), YEL = this.lin('#b9952a');
    const WHITE = this.lin('#cfd2cd'), SKY = this.lin('#6fc3ee'), WARM = this.lin('#ffe9c4'), GRID = this.lin('#15181d');
    const bar = (p, q, t, col) => { const d = [q[0] - p[0], q[1] - p[1], q[2] - p[2]], L = Math.hypot(d[0], d[1], d[2]), A = [d[0] / L, d[1] / L, d[2] / L];
      const up = Math.abs(A[1]) > 0.9 ? [0, 0, 1] : [0, 1, 0]; let B = [A[1] * up[2] - A[2] * up[1], A[2] * up[0] - A[0] * up[2], A[0] * up[1] - A[1] * up[0]]; const bl = Math.hypot(B[0], B[1], B[2]); B = [B[0] / bl, B[1] / bl, B[2] / bl];
      const N = [A[1] * B[2] - A[2] * B[1], A[2] * B[0] - A[0] * B[2], A[0] * B[1] - A[1] * B[0]]; this.obox(solid, p, A, B, N, 0, L, -t / 2, t / 2, -t / 2, t / 2, col); };
    const XF = 4.0, SH = 0.82, ST = 0.34, CW = 0.95, WL = 1.2, SW = 0.38; // shield: front face x, half height, thickness, centre half width, wing length, sweep
    // ---- the shield: a centre slab and two wings swept back, thick plate in bolted slabs on a girder grid that shows from behind
    const cols = [CAP, this.shade(CAP, 0.86), CAP, this.shade(STEEL, 1.15), CAP, RUST, this.shade(CAP, 0.92)];
    const face = (O, A, N, la) => { this.obox(solid, O, A, [0, 1, 0], N, 0, la, -SH, SH, -ST, 0, this.shade(STEEL, 0.6)); const nx = Math.round(la / 0.4), dx = la / nx, ny = 4, dy = 2 * SH / ny;
      for (let i = 0; i < nx; i++) for (let j = 0; j < ny; j++) { const c = cols[Math.floor(rnd() * cols.length)]; this.obox(solid, O, A, [0, 1, 0], N, i * dx + 0.02, (i + 1) * dx - 0.02, -SH + j * dy + 0.02, -SH + (j + 1) * dy - 0.02, 0, 0.05 + rnd() * 0.03, c);
        [[0.07, 0.07], [dx - 0.07, 0.07], [0.07, dy - 0.07], [dx - 0.07, dy - 0.07]].forEach((q) => this.obox(solid, O, A, [0, 1, 0], N, i * dx + q[0] - 0.015, i * dx + q[0] + 0.015, -SH + j * dy + q[1] - 0.015, -SH + j * dy + q[1] + 0.015, 0.08, 0.095, DARK)); }
      for (let i = 0; i <= nx; i++) this.obox(solid, O, A, [0, 1, 0], N, i * dx - 0.04, i * dx + 0.04, -SH, SH, -ST - 0.14, -ST, RAIL); // the grid behind: uprights, three stringers
      [-0.6, 0, 0.6].forEach((y) => this.obox(solid, O, A, [0, 1, 0], N, 0, la, y - 0.04, y + 0.04, -ST - 0.1, -ST, this.shade(RAIL, 0.85)));
      [SH, -SH].forEach((y) => this.obox(solid, O, A, [0, 1, 0], N, -0.02, la + 0.02, y - 0.05, y + 0.05, -ST - 0.02, 0.1, RAIL)); };
    face([XF, 0, -CW], [0, 0, 1], [1, 0, 0], 2 * CW);
    [1, -1].forEach((side) => { const wl = Math.hypot(SW, WL), A = [-SW / wl, 0, side * WL / wl], N = [WL / wl, 0, side * SW / wl];
      if (side > 0) face([XF, 0, CW], A, N, wl); else face([XF - SW, 0, -CW - WL], [SW / wl, 0, WL / wl], N, wl);
      this.box(solid, XF - 0.17, 0, side * CW, 0.5, 2 * SH + 0.12, 0.12, RAIL); // the hinge post where wing meets centre
      // tip block: side thruster, vertical pairs, and a laser on top, at the widest point of the ship
      const tx = XF - SW - 0.2, tz = side * (CW + WL + 0.06);
      this.box(solid, tx, 0, tz, 0.56, 1.1, 0.26, this.shade(STEEL, 0.9)); this.box(solid, tx, 0.57, tz, 0.62, 0.06, 0.32, RAIL); this.box(solid, tx, -0.57, tz, 0.62, 0.06, 0.32, RAIL);
      this.wthr(solid, tx, -0.1, tz + side * 0.13, side, 0.13, 2, STEEL); this.vthr(solid, tx - 0.12, -0.6, tz, -1, 0.11, STEEL);
      this.mountGun(solid, glow, 'claser', tx, 0.6, tz, 'x', 1, 0.055, GUN);
      // braces from the wing's back to the spine
      [0.5, -0.5].forEach((y) => { bar([XF - SW * 0.7 - ST, y, side * (CW + WL * 0.7)], [2.5, y * 0.5, side * 0.25], 0.09, RAIL); bar([XF - ST - 0.05, y, side * CW * 0.9], [3.0, y * 0.5, side * 0.25], 0.07, this.shade(RAIL, 0.85)); });
      // heavy guns in the shield's face, on the wall mount: the stub runs back through the plate to the magazine on the spine
      this.mountGun(solid, glow, 'wcheavy', XF + 0.085, 0, side * 0.47, 'x', 1, 0.052, GUN);
      this.box(solid, XF - ST - 0.3, 0, side * 0.47, 0.5, 0.5, 0.5, this.shade(STEEL, 0.8)); this.box(solid, 3.2, 0, side * 0.36, 0.5, 0.36, 0.3, RUST); // the stub's back end and its shell trunk to the magazine
      this.bthr(solid, XF + 0.1 + 0.084, side > 0 ? 0.62 : -0.62, 0, 1, 0.14, 1, CAP); });
    // ---- the spine: one bare box girder from the shield to the engines; everything else hangs on it
    { const x0 = XF - ST, x1 = -3.0, c = 0.25, n = 13, dx = (x0 - x1) / n;
      [[c, c], [c, -c], [-c, c], [-c, -c]].forEach((q) => this.box(solid, (x0 + x1) / 2, q[0], q[1], x0 - x1, 0.09, 0.09, RAIL));
      for (let k = 0; k <= n; k++) { const x = x0 - k * dx; [c, -c].forEach((z) => this.box(solid, x, 0, z, 0.07, 2 * c, 0.07, RAIL)); [c, -c].forEach((y) => this.box(solid, x, y, 0, 0.07, 0.07, 2 * c, RAIL));
        if (k < n && x - dx > 0.9) { const sg = k % 2 ? 1 : -1; [c, -c].forEach((z) => bar([x, sg * c, z], [x - dx, -sg * c, z], 0.05, this.shade(RAIL, 0.85))); [c, -c].forEach((y) => bar([x, y, sg * c], [x - dx, y, -sg * c], 0.05, this.shade(RAIL, 0.85))); } }
      this.cylX(solid, x0, x1, 0, 0, 0.1, 0.1, 8, PALE, null, null); this.box(solid, 3.1, 0, 0, 0.7, 0.44, 0.44, this.shade(STEEL, 0.85)); } // the magazine, plated, right behind the shield
    // ---- the citadel: magazine below, conning position above, built hard against the back of the shield, the one place on the ship that is always covered
    { const oc = (y1, y0, w, c) => [[y1 - c, -w], [y1, -(w - c)], [y1, w - c], [y1 - c, w], [y0 + c, w], [y0, w - c], [y0, -(w - c)], [y0 + c, -w], [y1 - c, -w]], S8 = [1.08, 1.0, 1.08, 0.94, 0.78, 0.62, 0.78, 0.94];
      const x0 = XF - ST - 0.12, x1 = 2.45, hy = 0.52, hz = 0.58;
      this.loft(solid, [x0, x1, x1 - 0.2], (i) => (i < 2 ? oc(hy, -hy, hz, 0.12) : oc(0.36, -0.36, 0.36, 0.08)), (i, j) => this.shade(STEEL, S8[j] * 0.8), this.shade(STEEL, 0.5));
      [1, -1].forEach((sd) => this.panels(solid, glow, rnd, [x1, -hy + 0.12, sd * hz], [1, 0, 0], [0, 1, 0], [0, 0, sd], x0 - x1, 2 * hy - 0.24, 0.36, 0.4, sd > 0 ? STEEL : this.shade(STEEL, 0.9), { riv: 1, course: 1 }));
      [1, -1].forEach((dir) => this.panels(solid, glow, rnd, [x1, dir * hy, -hz + 0.12], [1, 0, 0], [0, 0, 1], [0, dir, 0], x0 - x1, 2 * hz - 0.24, 0.36, 0.34, this.shade(STEEL, dir > 0 ? 1.05 : 0.8), { riv: 1, course: 1 }));
      [x0 - 0.3, x1 + 0.05].forEach((x) => this.loft(solid, [x + 0.04, x - 0.04], () => oc(hy + 0.06, -hy - 0.06, hz + 0.06, 0.12), (i, j) => this.shade(RAIL, S8[j]), this.shade(RAIL, 0.7)));
      this.wedge(solid, 2.74, 2.36, hy, hy + 0.36, 0.34, { f: 0.06, r: 0.14, s: 0.06 }, this.shade(CAP, 0.9)); this.box(solid, 2.52, hy + 0.38, 0, 0.3, 0.04, 0.5, RAIL); // the conning position, behind and below the gun, looking out to both sides
      [1, -1].forEach((sd) => { for (let k = 0; k < 4; k++) this.box(glow, 2.66 - k * 0.08, hy + 0.25, sd * 0.3, 0.05, 0.04, 0.02, COLD); });
      // the sensor house the masts stand on, and the pipes that tie it to the citadel
      const sx0 = x1 - 0.2, sx1 = 1.72; this.loft(solid, [sx0, sx1], () => oc(0.36, -0.36, 0.36, 0.08), (i, j) => this.shade(STEEL, S8[j] * 0.72), this.shade(STEEL, 0.45));
      [1, -1].forEach((sd) => { this.box(solid, (sx0 + sx1) / 2, 0.1, sd * 0.375, sx0 - sx1 - 0.1, 0.3, 0.03, DARK); for (let k = 0; k < 6; k++) this.box(solid, sx1 + 0.1 + k * 0.08, 0.1, sd * 0.4, 0.03, 0.26, 0.04, PALE); }); // its cooling fins
      // water and propellant: four drums round the spine, the same vessels as the wards, left bare
      const t0 = 1.6, t1 = 0.98, o = 0.4, r = 0.25; [[o, o, PALE], [o, -o, STEEL], [-o, o, RUST], [-o, -o, PALE]].forEach((q) => { this.cylX(solid, t0, t1, q[0], q[1], r, r, 14, q[2], this.shade(q[2], 0.7), this.shade(q[2], 0.7));
        [t0 - 0.14, t1 + 0.14].forEach((x) => this.cylX(solid, x + 0.025, x - 0.025, q[0], q[1], r + 0.02, r + 0.02, 14, DARK, DARK, DARK)); });
      [t0 + 0.03, t1 - 0.03].forEach((x) => { const e = o + r + 0.03; [e, -e].forEach((y) => this.box(solid, x, y, 0, 0.07, 0.06, 2 * e + 0.06, RAIL)); [e, -e].forEach((z) => this.box(solid, x, 0, z, 0.07, 2 * e + 0.06, 0.06, RAIL)); });
      this.box(solid, (t0 + t1) / 2, o + r + 0.06, 0, t0 - t1, 0.07, 0.1, PALE); this.box(solid, (t0 + t1) / 2, -o - r - 0.06, 0, t0 - t1, 0.07, 0.1, RUST); }
    // ---- the third heavy: a deck twin on a tower behind the shield, firing over its top edge
    this.wedge(solid, 3.5, 2.72, 0.5, SH + 0.06, 0.4, { f: 0.08, r: 0.1, s: 0.04 }, this.shade(STEEL, 0.95)); this.box(solid, 3.1, SH + 0.07, 0, 0.66, 0.04, 0.7, RAIL);
    this.mountGun(solid, glow, 'cheavy', 3.1, SH + 0.09, 0, 'x', 1, 0.045, GUN);
    // ---- the sensor masts: the best eyes in the fleet, above and below the spine, tall enough to look over the shield. Lattice post, framed dark grids facing ahead and to both sides
    [1, -1].forEach((dir) => { const xm = 2.05, h = 1.75, top = dir * h;
      [[0.12, 0.12], [0.12, -0.12], [-0.12, 0.12], [-0.12, -0.12]].forEach((q) => bar([xm + q[0], dir * 0.25, q[1]], [xm + q[0] * 0.5, top, q[1] * 0.5], 0.05, RAIL));
      for (let y = 0.5; y < h; y += 0.3) { const f = 1 - 0.5 * (y - 0.25) / (h - 0.25); this.box(solid, xm, dir * y, 0, 0.26 * f + 0.04, 0.04, 0.26 * f + 0.04, this.shade(RAIL, 0.85)); }
      const gy = dir * (h - 0.42); this.box(solid, xm + 0.1, gy, 0, 0.06, 0.62, 0.9, PALE); this.box(solid, xm + 0.135, gy, 0, 0.02, 0.52, 0.8, GRID);
      [1, -1].forEach((sd) => { this.box(solid, xm - 0.1, gy, sd * 0.3, 0.5, 0.5, 0.06, PALE); this.box(solid, xm - 0.1, gy, sd * 0.335, 0.42, 0.42, 0.02, GRID); });
      for (let k = -2; k <= 2; k++) this.box(solid, xm + 0.15, gy, k * 0.16, 0.012, 0.52, 0.02, this.shade(PALE, 0.7));
      this.box(solid, xm, top + dir * 0.06, 0, 0.3, 0.1, 0.3, STEEL); this.box(glow, xm, top + dir * 0.13, 0, 0.06, 0.03, 0.06, COLD);
      [1, -1].forEach((sd) => bar([xm - 0.9, dir * 0.25, sd * 0.2], [xm - 0.05, dir * (h - 0.8), sd * 0.08], 0.04, this.shade(RAIL, 0.85))); });
    // ---- the hangar: two bays, one a flank, on either side of a core wall that boxes in the spine; roof and floor slabs, door leaves on tracks at both ends of each mouth.
    // Boats bring the wounded in on one side, squadrons fly from the other; the lifts in the core wall go down to the triage lock and aft to the wards
    { const x0 = 0.85, x1 = -0.75, hw = 0.84, xc = (x0 + x1) / 2, la = x0 - x1, CORE = this.lin('#2b2d31');
      [1, -1].forEach((dir) => { this.box(solid, xc, dir * 0.46, 0, la, 0.32, 2 * hw, this.shade(STEEL, dir > 0 ? 1 : 0.8));
        this.panels(solid, glow, rnd, [x1, dir * 0.62, -hw + 0.04], [1, 0, 0], [0, 0, 1], [0, dir, 0], la, 2 * hw - 0.08, 0.4, 0.4, dir > 0 ? STEEL : this.shade(STEEL, 0.8), { riv: 1, course: 1 });
        [1, -1].forEach((sd) => this.box(solid, xc, dir * 0.46, sd * (hw + 0.02), la + 0.1, 0.36, 0.06, RAIL)); });
      [x0, x1].forEach((x) => this.box(solid, x, 0, 0, 0.1, 0.94, 2 * hw + 0.06, RAIL)); // end frames, full height
      this.box(solid, xc, 0, 0, la, 0.6, 0.6, CORE); // the core wall round the spine
      [1, -1].forEach((sd) => { const zw = sd * 0.3;
        [-0.5, 0, 0.5].forEach((d) => { this.box(solid, xc + d, -0.08, zw + sd * 0.012, 0.36, 0.4, 0.02, PALE); this.box(solid, xc + d, -0.09, zw + sd * 0.024, 0.3, 0.36, 0.02, this.shade(STEEL, 0.7)); this.box(solid, xc + d, -0.09, zw + sd * 0.036, 0.015, 0.36, 0.01, DARK); }); // three lift doors
        for (let k = 0; k < 9; k++) this.box(glow, x1 + 0.2 + k * 0.15, 0.2, zw + sd * 0.012, 0.09, 0.035, 0.01, COLD); // the deck office window
        this.box(solid, xc, -0.292, sd * 0.57, la - 0.12, 0.016, 0.52, this.shade(RAIL, 0.7)); this.box(solid, xc, -0.282, sd * 0.57, la - 0.3, 0.006, 0.03, PALE); // deck, centre line
        [-0.5, 0, 0.5].forEach((d) => { this.box(solid, xc + d + 0.12, -0.278, sd * 0.6, 0.04, 0.014, 0.46, PALE); this.box(solid, xc + d - 0.12, -0.278, sd * 0.6, 0.04, 0.014, 0.46, PALE); }); // three pairs of launch rails, out through the mouth
        for (let k = 0; k < 9; k++) this.box(glow, x1 + 0.2 + k * 0.15, -0.276, sd * 0.82, 0.05, 0.012, 0.03, COLD);
        this.hazard(solid, [x1 + 0.05, -0.34, sd * (hw + 0.055)], [1, 0, 0], [0, 1, 0], [0, 0, sd], la - 0.1, 0.05, 22, YEL, DARK);
        this.box(solid, xc, 0.27, sd * 0.6, la - 0.2, 0.04, 0.05, PALE); [-0.5, 0, 0.5].forEach((d) => { this.box(solid, xc + d, 0.2, sd * 0.6, 0.16, 0.1, 0.2, this.shade(STEEL, 1.15)); this.box(solid, xc + d, 0.14, sd * 0.6, 0.05, 0.05, 0.3, RAIL); }); // crane rail and three cradles under the roof
        [x0 - 0.05, x1 + 0.05].forEach((x, i) => { const e = i ? 1 : -1; this.box(solid, x + e * 0.11, 0, sd * (hw + 0.03), 0.24, 0.58, 0.04, this.shade(CAP, 0.9)); for (let k = -2; k <= 2; k++) this.box(solid, x + e * 0.11, k * 0.11, sd * (hw + 0.055), 0.2, 0.02, 0.02, RAIL); }); // door leaves, parted
        [0.31, -0.31].forEach((y) => this.box(solid, xc, y, sd * (hw + 0.06), la + 0.5, 0.04, 0.04, PALE)); // their tracks, running on past the mouth
        [x0 + 0.02, x1 - 0.02].forEach((x) => bar([x, 0.3, sd * hw], [x + Math.sign(x - xc) * 0.25, 0.3, sd * hw], 0.04, PALE)); });
      this.vthr(solid, xc, 0.62, 0.55, 1, 0.11, STEEL); this.vthr(solid, xc, -0.62, -0.55, -1, 0.11, STEEL);
      // the recovery beam under the floor: a weak hold beam, good for lifeboats and nothing else. A cradle, a ring of coils, the emitter looking down
      this.box(solid, xc, -0.69, 0, 0.7, 0.14, 0.7, RAIL); this.box(solid, xc, -0.81, 0, 0.5, 0.1, 0.5, this.shade(STEEL, 0.8));
      for (let k = 0; k < 8; k++) { const a = k / 8 * 6.2832; this.box(solid, xc + Math.cos(a) * 0.22, -0.88, Math.sin(a) * 0.22, 0.09, 0.08, 0.09, PALE); } this.box(glow, xc, -0.87, 0, 0.22, 0.02, 0.22, ION); }
    // ---- the wards: four pressure vessels round the spine, white, one sky-blue band each; ring frames hold them; a few warm slits, the only warm light on the ship
    { const x0 = -0.95, x1 = -2.95, r = 0.4, o = 0.47;
      [[o, o], [o, -o], [-o, o], [-o, -o]].forEach((q, i) => { this.cylX(solid, x0, x1, q[0], q[1], r, r, 16, WHITE, null, null);
        this.cylX(solid, x0, x0 + 0.16, q[0], q[1], r, r * 0.55, 16, this.shade(WHITE, 0.9), null, this.shade(WHITE, 0.8)); this.cylX(solid, x1, x1 - 0.12, q[0], q[1], r, r * 0.6, 16, this.shade(WHITE, 0.8), null, this.shade(WHITE, 0.7));
        this.cylX(solid, -1.35, -1.62, q[0], q[1], r + 0.012, r + 0.012, 16, SKY, null, null);
        const a = Math.atan2(q[0], q[1]), ly = q[0] + Math.sin(a) * (r + 0.005), lz = q[1] + Math.cos(a) * (r + 0.005);
        for (let k = 0; k < 6; k++) if (k !== 1) this.box(glow, -1.15 - k * 0.3, ly, lz, 0.12, 0.03, 0.03, WARM); });
      [-1.05, -1.95, -2.85].forEach((x) => { const e = o + r + 0.03; [e, -e].forEach((y) => this.box(solid, x, y, 0, 0.08, 0.07, 2 * e + 0.07, RAIL)); [e, -e].forEach((z) => this.box(solid, x, 0, z, 0.08, 2 * e + 0.07, 0.07, RAIL));
        [1, -1].forEach((a) => [1, -1].forEach((b) => bar([x, a * 0.25, b * 0.25], [x, a * (o - 0.26), b * (o - 0.26)], 0.06, RAIL))); });
      { const e = o + r + 0.03; [[e, e], [e, -e], [-e, e], [-e, -e]].forEach((q) => this.box(solid, (x0 + x1) / 2, q[0], q[1], x0 - x1 + 0.1, 0.07, 0.07, RAIL)); // the cage's four longerons
        [1, -1].forEach((dir) => { this.box(solid, (x0 + x1) / 2, dir * (e - 0.1), 0, x0 - x1 - 0.2, 0.12, 0.2, PALE); for (let x = -1.3; x > -2.8; x -= 0.45) this.box(solid, x, dir * (e - 0.1), 0, 0.1, 0.14, 0.5, WHITE); }); // the ward corridor above and below, a branch into each vessel
        [1, -1].forEach((sd) => { this.box(solid, (x0 + x1) / 2, 0, sd * (e - 0.1), x0 - x1 - 0.2, 0.16, 0.1, PALE); [-1.25, -2.3].forEach((x) => this.box(solid, x, 0, sd * (e - 0.06), 0.3, 0.3, 0.14, this.shade(WHITE, 0.85))); }); } // service trunks on the flanks, two escape-boat hatches each
      this.box(solid, -0.86, 0, 0, 0.16, 1.3, 1.3, this.shade(STEEL, 0.9)); this.box(solid, -0.86, 0, 0, 0.2, 0.5, 0.5, SKY); } // the triage lock between hangar and wards, its door in the mark's blue

    // ---- the stern: the engine block is as tall and wide as the ward cluster, so the wards lie between two walls, the shield ahead and the machinery astern.
    // Reactor, the hospital's water plant and power, two engines; radiator banks on the flanks; the after lasers above and below
    { const x0 = -3.0, x1 = -4.0, hy = 0.84, hz = 0.9, pr = (y1, y0, w, c) => [[y1 - c, -w], [y1, -(w - c)], [y1, w - c], [y1 - c, w], [y0 + c, w], [y0, w - c], [y0, -(w - c)], [y0 + c, -w], [y1 - c, -w]], SHD = [1.08, 1.0, 1.08, 0.94, 0.78, 0.62, 0.78, 0.94];
      this.loft(solid, [x0 + 0.06, x0 - 0.06, x1 + 0.2, x1], (i) => (i === 3 ? pr(hy - 0.14, -hy + 0.14, hz - 0.14, 0.2) : pr(hy, -hy, hz, 0.2)), (i, j) => this.shade(STEEL, SHD[j] * 0.8), this.shade(STEEL, 0.5));
      [1, -1].forEach((dir) => this.panels(solid, glow, rnd, [x1 + 0.2, dir * hy, -hz + 0.2], [1, 0, 0], [0, 0, 1], [0, dir, 0], x0 - x1 - 0.26, 2 * hz - 0.4, 0.36, 0.36, dir > 0 ? STEEL : this.shade(STEEL, 0.8), { riv: 1, course: 1 }));
      [x0 - 0.02, x1 + 0.2].forEach((x) => this.loft(solid, [x + 0.04, x - 0.04], () => pr(hy + 0.05, -hy - 0.05, hz + 0.05, 0.2), (i, j) => this.shade(RAIL, SHD[j]), this.shade(RAIL, 0.7)));
      [0.44, -0.44].forEach((z) => { this.engine(solid, glow, x1, 0, z, 0.4, 0.75, ENG, JET); for (let k = 0; k < 6; k++) { const a = k / 6 * 6.2832 + 0.5; this.box(solid, x1 - 0.25, Math.sin(a) * 0.44, z + Math.cos(a) * 0.44, 0.5, 0.06, 0.06, RAIL); } });
      this.box(solid, x1 - 0.02, 0, 0, 0.06, 2 * hy - 0.4, 2 * hz - 0.4, this.shade(ENG, 0.7));
      [1, -1].forEach((sd) => { this.box(solid, -3.48, 0.18, sd * (hz + 0.03), 0.66, 0.8, 0.04, DARK); for (let k = 0; k < 8; k++) this.box(solid, -3.2 - k * 0.08, 0.18, sd * (hz + 0.09), 0.03, 0.76, 0.1, PALE); // radiator bank
        this.box(solid, -3.48, 0.61, sd * (hz + 0.06), 0.74, 0.05, 0.1, RAIL); this.box(solid, -3.48, -0.25, sd * (hz + 0.06), 0.74, 0.05, 0.1, RAIL);
        this.wthr(solid, -3.5, -0.48, sd * (hz + 0.09), sd, 0.12, 2, STEEL);
        this.box(solid, -3.3, 0, sd * 0.3, 0.1, 0.1, 0.1, DARK); });
      [1, -1].forEach((dir) => { this.box(solid, -3.72, dir * (hy + 0.03), 0, 0.3, 0.04, 1.1, DARK); for (let k = -5; k <= 5; k++) this.box(solid, -3.72, dir * (hy + 0.07), k * 0.1, 0.26, 0.06, 0.03, PALE); }); // roof and keel radiators, right aft
      this.mountGun(solid, glow, 'claser', -3.35, hy + 0.085, 0, 'x', -1, 0.055, GUN); this.mountGun(solid, glow, 'claser', -3.35, -hy - 0.085, 0, 'x', -1, 0.055, GUN, -1);
      this.vthr(solid, -3.3, hy, 0.5, 1, 0.11, STEEL); this.vthr(solid, -3.3, -hy, -0.5, -1, 0.11, STEEL); }
    return { solid, glow };
  }

  // ---------- the Thresher (draft 1; Paul 2026-12-08: "Infer the Thresher design from this language... stick 3 gleaners together to make a bomber") ----------
  // About 10 m long, 6 m wide. Drone scale, 1 unit = 1 m. Three Gleaner pods locked together: the centre pod keeps the cannon and the white field and sits
  // a little ahead; a bomb pod each side is turned over so its flat face looks down and carries the bomb doors, and nests against the centre pod's slanted flank.
  buildHauler(lift) { // the Collective's Hauler: a small ship wrapped in rock. Three ballast hoppers on a keel hull; the rock is the armour
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, rnd = this.rng(533);
    const STEEL = this.lin('#5e5f5f'), RUST = this.lin('#684838'), PALE = this.lin('#9c9a90'), DARK = this.lin('#1b1c1e'), RAIL = this.lin('#494b4d'), CAP = this.lin('#85867f');
    const GUN = this.lin('#74777a'), ENG = this.lin('#3a3c3f'), JET = this.lin('#eef3ff'), COLD = this.lin('#dfe9ff'), ION = this.lin('#8fd0ff'), YEL = this.lin('#b9952a');
    const ROCK = this.lin('#3a3430'), ROCK2 = this.lin('#4b423a'), ROCK3 = this.lin('#2c2826');
    const bar = (p, q, t, col) => { const d = [q[0] - p[0], q[1] - p[1], q[2] - p[2]], L = Math.hypot(d[0], d[1], d[2]), A = [d[0] / L, d[1] / L, d[2] / L];
      const up = Math.abs(A[1]) > 0.9 ? [0, 0, 1] : [0, 1, 0]; let B = [A[1] * up[2] - A[2] * up[1], A[2] * up[0] - A[0] * up[2], A[0] * up[1] - A[1] * up[0]]; const bl = Math.hypot(B[0], B[1], B[2]); B = [B[0] / bl, B[1] / bl, B[2] / bl];
      const N = [A[1] * B[2] - A[2] * B[1], A[2] * B[0] - A[0] * B[2], A[0] * B[1] - A[1] * B[0]]; this.obox(solid, p, A, B, N, 0, L, -t / 2, t / 2, -t / 2, t / 2, col); };
    const KX0 = 4.5, KX1 = -4.5, KW = 1.0, KT = -0.5, KB = -1.2; // the keel hull: the real ship, low and narrow under the hoppers
    const HL = 1.3, HB = -0.75, WB = 1.9, E = 0.22, XC = [3.05, 0, -3.05], HTS = [1.75, 1.3, 0.85], wtOf = (i) => WB - 0.5 * (HTS[i] - HB) / 2.2; // the hoppers step down from the bow: a ramp of rock facing the enemy
    // ---- the keel hull: drive train, reactor, crew, magazines. Everything that matters, and all of it under rock
    this.box(solid, (KX0 + KX1) / 2, (KT + KB) / 2, 0, KX0 - KX1, KT - KB, 2 * KW, this.shade(STEEL, 0.62));
    this.panels(solid, glow, rnd, [KX1, KB, -KW], [1, 0, 0], [0, 0, 1], [0, -1, 0], KX0 - KX1, 2 * KW, 0.5, 0.5, this.shade(STEEL, 0.75), { riv: 1, course: 1 });
    [1, -1].forEach((sd) => this.panels(solid, glow, rnd, [KX1, KB, sd * KW], [1, 0, 0], [0, 1, 0], [0, 0, sd], KX0 - KX1, KT - KB - 0.2, 0.5, 0.25, this.shade(STEEL, 0.8), { riv: 1, course: 1 }));
    this.box(solid, 0, KB - 0.13, 0, KX0 - KX1 - 0.6, 0.1, 0.3, RAIL); for (let k = 0; k < 13; k++) this.box(solid, KX1 + 0.5 + k * 0.68, KB - 0.1, 0, 0.1, 0.06, 2 * KW + 0.1, RAIL); // keel girder and floor frames
    // ---- three ballast hoppers: sloped plate walls on buttress ribs, open tops under a grate, heaped with rock. They cover the keel hull from above and from both sides
    XC.forEach((xc, hi) => { const HT = HTS[hi], WT = WB - 0.5 * (HT - HB) / 2.2, f = hi === 0 ? 0.6 : E, r = E, xf = xc + HL, xr = xc - HL, col = [this.shade(STEEL, 0.95), this.shade(RUST, 0.95), this.shade(STEEL, 0.82)][hi];
      this.wedge(solid, xf, xr, HB, HT, WB, { f, r, s: WB - WT }, this.shade(col, 0.7));
      const tx0 = xr + r, tx1 = xf - f, tl = tx1 - tx0, tc = (tx0 + tx1) / 2, lb = Math.hypot(HT - HB, WB - WT);
      [1, -1].forEach((sd) => { const B = [0, (HT - HB) / lb, -sd * (WB - WT) / lb], N = [0, (WB - WT) / lb, sd * (HT - HB) / lb], O = [tx0, HB, sd * WB];
        this.panels(solid, glow, rnd, O, [1, 0, 0], B, N, tl, lb, 0.42, 0.55, col, { riv: 1, course: 1 });
        const nr = 5; for (let k = 0; k <= nr; k++) { const a = k * tl / nr; this.obox(solid, O, [1, 0, 0], B, N, a - 0.06, a + 0.06, -0.05, lb + 0.02, 0, 0.22 - 0, RAIL); this.obox(solid, O, [1, 0, 0], B, N, a - 0.1, a + 0.1, -0.05, 0.3, 0, 0.3, this.shade(RAIL, 0.85)); } // buttress ribs, deeper at the foot
        this.obox(solid, O, [1, 0, 0], B, N, -0.05, tl + 0.05, lb * 0.5 - 0.05, lb * 0.5 + 0.05, 0, 0.16, this.shade(RAIL, 0.9)); // the belt stringer
        this.box(solid, tc, HT + 0.03, sd * (WT - 0.1), tl + 0.1, 0.16, 0.26, CAP); // rim
        // ballast doors under the overhang: the Hauler can drop its rock and run
        this.box(solid, xc, HB - 0.03, sd * 1.45, 1.9, 0.06, 0.7, DARK); [-0.48, 0.48].forEach((dx) => this.box(solid, xc + dx, HB - 0.07, sd * 1.45, 0.9, 0.05, 0.6, this.shade(STEEL, 0.9)));
        this.hazard(solid, [xc - 0.95, HB - 0.1, sd * 1.45 + 0.31], [1, 0, 0], [0, 0, 1], [0, -1, 0], 1.9, 0.05, 18, YEL, DARK);
        [-0.8, 0, 0.8].forEach((dx) => bar([xc + dx, KB + 0.12, sd * KW], [xc + dx, HB, sd * (WB - 0.12)], 0.11, RAIL)); }); // knee braces from the keel hull to the overhang
      [tx0 + 0.02, tx1 - 0.02].forEach((x) => this.box(solid, x, HT + 0.03, 0, 0.26, 0.16, 2 * WT, CAP));
      if (hi === 0) { const l = Math.hypot(HT - HB, f); this.panels(solid, glow, rnd, [xf, HB, -WT], [0, 0, 1], [-f / l, (HT - HB) / l, 0], [(HT - HB) / l, f / l, 0], 2 * WT, l, 0.56, 0.5, CAP, { riv: 1, course: 1 }); } // the forward hopper's face is the glacis
      // the lid: the rock is sealed in under bolted roof slabs. One pair of loading hatches a hopper, on a raised coaming, shut and dogged
      this.box(solid, tc, HT - 0.02, 0, tl - 0.2, 0.08, 2 * WT - 0.3, this.shade(col, 0.6));
      this.panels(solid, glow, rnd, [tx0 + 0.15, HT + 0.02, -WT + 0.24], [1, 0, 0], [0, 0, 1], [0, 1, 0], tl - 0.3, 2 * WT - 0.48, 0.48, 0.46, this.shade(col, 1.05), { riv: 1, course: 1 });
      for (let k = 1; k < 4; k++) this.box(solid, tx0 + k * tl / 4, HT + 0.1, 0, 0.09, 0.1, 2 * WT - 0.4, RAIL); // roof beams over the slabs, rim to rim
      { const hl = Math.min(1.0, tl * 0.5), hw = 0.5; this.box(solid, tc, HT + 0.13, 0, hl + 0.14, 0.14, 2 * hw + 0.14, RAIL);
        [1, -1].forEach((sd) => { this.box(solid, tc, HT + 0.215, sd * hw / 2, hl, 0.05, hw - 0.03, CAP); this.box(solid, tc, HT + 0.23, sd * (hw + 0.02), hl * 0.9, 0.06, 0.06, DARK);
          [-0.3, 0, 0.3].forEach((dx) => this.box(solid, tc + dx * hl, HT + 0.25, sd * 0.06, 0.07, 0.04, 0.1, YEL)); }); } });
    // tie beams from rim to rim across the gaps: the three hoppers work as one girder
    [0, 1].forEach((g) => [1, -1].forEach((sd) => { const xa = XC[g] - HL + E, xb = XC[g + 1] + HL - E, pa = [xa, HTS[g] + 0.03, sd * (wtOf(g) - 0.1)], pb = [xb, HTS[g + 1] + 0.03, sd * (wtOf(g + 1) - 0.1)], pm = [(xa + xb) / 2, KT + 0.6, sd * 1.0];
      bar(pa, pb, 0.13, RAIL); bar(pa, pm, 0.08, this.shade(RAIL, 0.85)); bar(pb, pm, 0.08, this.shade(RAIL, 0.85)); }));
    // ---- gap one: the gun casemate. One wall twin a flank, the magazine straight below it in the keel hull
    { const gx = (XC[0] + XC[1]) / 2, gz = 1.8;
      this.box(solid, gx, 0.1, 0, 0.62, 1.2, 2 * gz - 0.3, this.shade(STEEL, 0.7));
      [1, -1].forEach((sd) => { this.box(solid, gx, 0.1, sd * (gz - 0.1), 0.66, 1.0, 0.2, CAP); this.box(solid, gx, -0.62, sd * (gz - 0.4), 0.4, 0.3, 0.4, RUST);
        this.mountGun(solid, glow, 'wcheavy', gx, 0.15, sd * gz, 'z', sd, 0.04, GUN); });
      this.box(solid, gx, 0.74, 0, 0.5, 0.08, 2 * gz - 0.2, RAIL); }
    // ---- gap two: the citadel, between two hoppers, lower than their rims. It sees forward by a mast
    { const gx = (XC[1] + XC[2]) / 2;
      this.box(solid, gx, 0.2, 0, 0.62, 1.5, 2.3, this.shade(CAP, 0.8)); this.wedge(solid, gx + 0.31, gx - 0.31, 0.95, 1.3, 0.8, { f: 0.08, r: 0.08, s: 0.12 }, CAP);
      [1, -1].forEach((sd) => { this.box(solid, gx, 0.3, sd * 1.16, 0.66, 1.1, 0.06, RAIL); for (let k = 0; k < 4; k++) this.box(glow, gx - 0.18 + k * 0.12, 1.12, sd * 0.75, 0.07, 0.04, 0.02, COLD); });
      this.box(solid, gx, 1.75, 0, 0.12, 0.9, 0.12, RAIL); bar([gx, 1.5, 0], [gx + 0.3, 1.3, 0], 0.05, RAIL); bar([gx, 1.5, 0], [gx - 0.3, 1.3, 0], 0.05, RAIL);
      this.box(solid, gx + 0.08, 2.25, 0, 0.08, 0.3, 0.5, this.shade(PALE, 0.8)); this.box(solid, gx + 0.13, 2.25, 0, 0.02, 0.24, 0.44, DARK); }
    // ---- the prow: a solid plough ahead of the first hopper. Braking bells, the one forward gun, the tow beam under it
    { this.wedge(solid, 5.6, 4.3, KB, 0.5, 1.5, { f: 0.8, s: 0.45 }, this.shade(CAP, 0.85));
      const l = Math.hypot(1.7, 0.8); this.panels(solid, glow, rnd, [5.6, KB, -1.0], [0, 0, 1], [-0.8 / l, 1.7 / l, 0], [1.7 / l, 0.8 / l, 0], 2.0, l, 0.5, 0.47, CAP, { riv: 1, course: 1 });
      this.box(solid, 4.55, 0.52, 0, 0.5, 0.06, 1.7, RAIL); this.mountGun(solid, glow, 'cheavy', 4.56, 0.55, 0, 'x', 1, 0.04, GUN);
      this.box(solid, 5.45, -0.9, 0, 0.4, 0.5, 1.7, this.shade(STEEL, 0.8)); [0.5, -0.5].forEach((z) => this.bthr(solid, 5.65 + 0.084, -0.9, z, 1, 0.14, 1, CAP));
      [1, -1].forEach((sd) => { this.box(solid, 4.85, -0.85, sd * 1.42, 0.7, 0.5, 0.3, this.shade(STEEL, 0.85)); this.wthr(solid, 4.85, -0.85, sd * 1.57, sd, 0.13, 2, STEEL); this.vthr(solid, 4.8, KB, sd * 0.6, -1, 0.11, STEEL); });
      this.box(solid, 4.0, KB - 0.2, 0, 0.6, 0.16, 0.6, RAIL); this.cylX(solid, 3.85, 4.15, KB - 0.36, 0, 0.2, 0.2, 10, this.shade(STEEL, 0.9), DARK, DARK); this.box(glow, 4.0, KB - 0.57, 0, 0.16, 0.02, 0.16, ION); } // the tow beam projector
    // ---- the stern: the engine house. Lower and narrower than the last hopper so nothing ahead can see it; an armoured hump fairs it into the hopper's back
    { const x0 = -4.35, x1 = -5.5, hy0 = -1.2, hy1 = 0.5, hz = 1.3, yc = (hy0 + hy1) / 2, ez = 0.64, ey = -0.35, er = 0.58;
      this.box(solid, (x0 + x1) / 2, yc, 0, x0 - x1, hy1 - hy0, 2 * hz, this.shade(STEEL, 0.65));
      this.wedge(solid, x0, x1, hy1, hy1 + 0.32, hz - 0.1, { r: 0.55, s: 0.3 }, this.shade(CAP, 0.8)); // the hump: reactor shield over the engine room
      this.panels(solid, glow, rnd, [x1 + 0.6, hy1 + 0.32, -hz + 0.45], [1, 0, 0], [0, 0, 1], [0, 1, 0], x0 - x1 - 0.65, 2 * hz - 0.9, 0.5, 0.42, CAP, { riv: 1, course: 1 });
      this.panels(solid, glow, rnd, [x1, hy0, -hz], [1, 0, 0], [0, 0, 1], [0, -1, 0], x0 - x1, 2 * hz, 0.45, 0.45, this.shade(STEEL, 0.75), { riv: 1, course: 1 });
      [1, -1].forEach((sd) => { this.panels(solid, glow, rnd, [x1, hy0, sd * hz], [1, 0, 0], [0, 1, 0], [0, 0, sd], x0 - x1, hy1 - hy0, 0.45, 0.45, this.shade(STEEL, 0.85), { riv: 1, course: 1 });
        // flank radiator bank, standing proud of the plates, beside the engine it cools
        this.box(solid, -5.08, -0.2, sd * (hz + 0.1), 0.66, 1.0, 0.05, DARK); for (let k = 0; k < 8; k++) this.box(solid, -5.37 + k * 0.083, -0.2, sd * (hz + 0.17), 0.03, 0.94, 0.12, PALE);
        this.box(solid, -5.08, 0.33, sd * (hz + 0.15), 0.74, 0.06, 0.16, RAIL); this.box(solid, -5.08, -0.73, sd * (hz + 0.15), 0.74, 0.06, 0.16, RAIL);
        this.wthr(solid, -4.57, -0.75, sd * (hz + 0.09), sd, 0.12, 2, STEEL); this.vthr(solid, -4.65, hy1 + 0.32, sd * 0.6, 1, 0.11, STEEL); this.vthr(solid, -4.8, hy0, sd * 0.85, -1, 0.11, STEEL);
        // propellant main from the keel hull up the block's forward corner to the engines
        this.box(solid, x0 - 0.12, -0.2, sd * (hz + 0.12), 0.1, 1.5, 0.1, PALE); });
      // the transom: one thick frame carrying both engines, a thrust block between them, steering rams round each bell
      this.box(solid, x1 - 0.06, yc, 0, 0.14, hy1 - hy0 + 0.16, 2 * hz + 0.16, RAIL); this.box(solid, x0 - 0.05, yc, 0, 0.1, hy1 - hy0 + 0.12, 2 * hz + 0.12, RAIL);
      this.box(solid, x1 - 0.3, ey, 0, 0.5, 1.0, 0.16, this.shade(STEEL, 0.8)); this.box(solid, x1 - 0.2, hy1 - 0.1, 0, 0.3, 0.14, 2 * hz - 0.2, this.shade(CAP, 0.8)); // thrust block, and the cowl plate over the bells
      [ez, -ez].forEach((z) => { this.engine(solid, glow, x1 - 0.1, ey, z, er, 0.95, ENG, JET); this.cylX(solid, x1 - 0.13, x1 - 0.3, ey, z, er + 0.1, er + 0.1, 16, RAIL, null, null);
        for (let k = 0; k < 4; k++) { const a = k / 4 * 6.2832 + 0.785; bar([x1 - 0.13, ey + Math.sin(a) * (er + 0.16), z + Math.cos(a) * (er + 0.16)], [x1 - 0.75, ey + Math.sin(a) * (er + 0.04), z + Math.cos(a) * (er + 0.04)], 0.07, PALE); } }); }
    return { solid, glow };
  }
  buildJubilee(lift) { // the Collective's Jubilee, 2026-12-11, SHAPE PASS on Paul's brief: one compact coherent hull, no blocks locked together. Start at the stern: four reactors in a triangle, the hull's underside rising behind the keel in a slope; the triangle section carried forward to the bow; a hangar at the bottom.
    // The story: an autonomous patrol ship for the far edge. One narrow-roofed, wide-keeled hull: guns on the roof, regiments down the stern slope, six squadrons through a hangar that runs right across the bottom of the hull.
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, rnd = this.rng(911), o = { calm: 1 }, COP = this.lin('#8a5a3a');
    const WHITE = this.lin('#c8cac7'), PALE = this.lin('#d6d7d2'), CAP = this.lin('#b6b9b8'), STEEL = this.lin('#8d9196'), RAIL = this.lin('#3b3e44'), CORE = this.lin('#2a2d31'), DARK = this.lin('#1b1c1e');
    const SKY = this.lin('#5fb4e6'), YEL = this.lin('#b9952a'), GUN = this.lin('#74777a'), ENG = this.lin('#3a3c3f'), JET = this.lin('#eef3ff'), COLD = this.lin('#dfe9ff'), ION = this.lin('#8fd0ff');
    const bx = (x0, x1, y0, y1, z0, z1, col, buf) => this.box(buf || solid, (x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2, Math.abs(x0 - x1), Math.abs(y1 - y0), Math.abs(z1 - z0), col);
    const oct = (x, z, y0, y1, r, col) => { for (let k = 0; k < 8; k++) { const a0 = (k + 0.5) / 8 * 6.2832, a1 = (k + 1.5) / 8 * 6.2832, p = (an, y) => [x + Math.cos(an) * r, y, z + Math.sin(an) * r]; this.quad(solid, p(a0, y0), p(a1, y0), p(a1, y1), p(a0, y1), this.shade(col, 0.72 + 0.34 * Math.abs(Math.cos(a0 + 0.4)))); this.tri(solid, [x, y1, z], p(a0, y1), p(a1, y1), this.shade(col, 1.05)); } };
    const octz = (x, y, z, sd, r, t, col) => { for (let k = 0; k < 8; k++) { const a0 = (k + 0.5) / 8 * 6.2832, a1 = (k + 1.5) / 8 * 6.2832, p = (an, zz) => [x + Math.cos(an) * r, y + Math.sin(an) * r, zz]; this.quad(solid, p(a0, z), p(a1, z), p(a1, z + sd * t), p(a0, z + sd * t), this.shade(col, 0.8)); this.tri(solid, [x, y, z + sd * t], p(a0, z + sd * t), p(a1, z + sd * t), col); } };
    // Two hulls in one: an UPPER hull, wide, flat-sided, overhanging; under it a LOWER hull set in by a quarter of a unit, grey, with the keel; a low roof fairing along the centreline from the top reactor forward. No taper along the length: bow and stern are as wide as the middle.
    const U = { yt: 0.6, wt: 1.25, ys: 0.35, ws: 1.55, yu: -0.3, yv: -0.42, wv: 1.43 };   // upper hull: deck, top of the side, bottom of the side, the undercut
    const UB = { yt: 0.46, wt: 0.98, ys: 0.24, ws: 1.28, yu: -0.22, yv: -0.32, wv: 1.18 }; // its bow face: the corners cut, the deck edge rolled down
    const PU = (s, d) => { d = d || 0; return [[s.yt + d, -s.wt], [s.yt + d, s.wt], [s.ys + d * 0.5, s.ws + d], [s.yu, s.ws + d], [s.yv - d, s.wv], [s.yv - d, -s.wv], [s.yu, -s.ws - d], [s.ys + d * 0.5, -s.ws - d], [s.yt + d, -s.wt]]; };
    const L = { wl: 1.3, yc: -0.82, yb: -1.0, wb: 1.05 }, LS = { wl: 1.3, yc: -0.5, yb: -0.6, wb: 1.15 }, LB = { wl: 1.12, yc: -0.55, yb: -0.64, wb: 0.95 }; // lower hull: full, at the stern (the keel rises), at its bow (the chin cut up)
    const PL = (s) => [[-0.4, -s.wl], [-0.4, s.wl], [s.yc, s.wl], [s.yb, s.wb], [s.yb, -s.wb], [s.yc, -s.wl], [-0.4, -s.wl]];
    const GREY = this.shade(STEEL, 0.92), lc = (i, j) => [CORE, GREY, this.shade(GREY, 0.7), this.shade(CORE, 0.8), this.shade(GREY, 0.66), this.shade(GREY, 0.9)][j];
    const uc = (W) => (i, j) => [this.shade(W, 1.04), this.shade(W, 0.97), this.shade(W, 0.88), this.shade(CORE, 1.2), CORE, this.shade(CORE, 1.2), this.shade(W, 0.84), this.shade(W, 0.93)][j];
    const XS = -4.3, XA = -3.0, HX = 0.9, XF = 3.85, XN = 4.2, HY = U.yv, FY = -0.87, FW = 1.23; // stern face, where the keel is full depth, the hangar's half length, where the bow face starts, the bow face; hangar deckhead, hangar deck, deck half width
    const RT = 0.9, RW = 0.5, RB = 0.68, RX = 1.9; // the roof fairing: its top, half width at the top and at the deck, its forward end
    // ---- upper hull: one skin bow to stern; the after cap round the reactors and the flight section over the hangar are marked by colour only
    this.loft(solid, [XS, -HX], () => PU(U), uc(CORE), DARK); this.loft(solid, [-HX, HX], () => PU(U), uc(this.shade(SKY, 0.45)), null); this.loft(solid, [HX, XF], () => PU(U), uc(CORE), null); this.loft(solid, [XF, XN], (i) => PU(i === 1 ? UB : U), uc(WHITE), this.shade(STEEL, 0.5));
    
    // ---- lower hull: set in under the upper hull, cut right through amidships by the hangar; only the keel runs on under it
    this.loft(solid, [XS, XA, 3.2, 3.8], (i) => PL(i === 0 ? LS : i === 3 ? LB : L), lc, DARK);
    // ---- the roof fairing: the top reactor's housing carried forward as one low spine. Its sloped forward end is the helm
    const R7 = (t, wt, ym, wm, wb) => [[t, -wt], [t, wt], [ym, wm], [U.yt - 0.01, wb], [U.yt - 0.01, -wb], [ym, -wm], [t, -wt]], rc = (i, j) => [CORE, this.shade(CORE, 1.2), this.shade(CORE, 1.1), CORE, this.shade(CORE, 0.95), this.shade(CORE, 1.05)][j];
    const HT = 1.4, HW = 0.62, HC = 0.36, HM = 1.12, HH = (d) => R7(HT + d, HC + d * 0.5, HM + d * 0.5, HW + d, RB + d); // the reactor housing: its top corners cut to a bevel like the hull's own shoulder (Paul 21:25 'like this, at least')
    this.loft(solid, [XS, -3.0, -2.2, RX, RX + 0.6], (i) => (i < 2 ? HH(0) : i < 4 ? R7(RT, RW, 0.75, 0.59, RB) : R7(U.yt + 0.1, RW - 0.06, U.yt + 0.05, RW - 0.03, RB - 0.06)), rc, DARK);
    
    // ---- the hangar: right across the lower hull under the sky-blue section, sheltered by the upper hull's overhang, open on both flanks. Three squadron doors in each end wall, numbered 1 to 6
    // ---- the stern: three large reactors in a triangle that fill the whole stern face (Paul: 'they take all the back'; one high under the fairing, two low in the corners) and a fourth, small, low between the two
    // Paul 21:30 'clean the back section, it's messy and glitchy': one flat dark stern face (the lofts' own end caps, nothing laid over them), one mount ring a reactor with the bell's own facets, no petals, no shroud
    [[0.72, 0, 0.6], [-0.05, 0.95, 0.53], [-0.05, -0.95, 0.53], [-0.4, 0, 0.19]].forEach((e) => { this.engine(solid, glow, XS - 0.05, e[0], e[1], e[2], e[2] * 1.05, ENG, JET); this.cylX(solid, XS + 0.02, XS - 0.07, e[0], e[1], e[2] * 1.08, e[2] * 1.08, 12, RAIL, null, RAIL); });

    // the stern slope under the reactors: the regiments' ramp, shut
    { const O = [XS, LS.yb, 0], A = [0.956, -0.294, 0], B = [0, 0, 1], N = [-0.294, -0.956, 0]; this.obox(solid, O, A, B, N, 0.2, 1.2, -0.7, 0.7, 0, 0.03, DARK); [-0.34, 0.34].forEach((z) => this.obox(solid, O, A, B, N, 0.25, 1.15, z - 0.31, z + 0.31, 0.03, 0.05, CAP)); [-0.74, 0.74].forEach((z) => this.obox(glow, O, A, B, N, 0.3, 1.1, z - 0.012, z + 0.012, 0, 0.012, COLD)); }
    // ---- guns: three in one line on the fairing behind the helm; a heavy twin aft and a pulse gun forward on each flank of the upper hull, in bosses
    [[1.45, 'cpulse', 0.27, 0.04, 1, 0], [0.5, 'cheavy', 0.4, 0.05, 1, 0.1], [-0.9, 'cheavy', 0.4, 0.05, 1, 0.32]].forEach((g) => { const h = (g[1] === 'cheavy' ? 0.26 : 0.2) + g[5]; oct(g[0], 0, RT, RT + 0.11, g[2] + 0.07, CAP); oct(g[0], 0, RT + 0.11, RT + h - 0.05, g[2], WHITE); oct(g[0], 0, RT + h - 0.05, RT + h, g[2] - 0.07, RAIL); this.mountGun(solid, glow, g[1], g[0], RT + h, 0, 'x', g[4], g[3], GUN); });
    [1, -1].forEach((sd) => { // Paul 2026-12-11 21:15: no guns on the flanks; only the side jets stay
      [2.5, -1.6].forEach((x) => { this.box(solid, x, -0.62, sd * (L.wl + 0.05), 0.32, 0.26, 0.1, CAP); this.wthr(solid, x, -0.62, sd * (L.wl + 0.1), sd, 0.1, 2, STEEL); }); });
    // the name on both forward flanks
    // ---- bow face: an armoured plate with the braking bell in it; jets, skids
    bx(XN, XN + 0.04, -0.18, 0.3, -0.85, 0.85, WHITE); this.bthr(solid, XN + 0.04 + 0.6 * 0.26, 0.06, 0, 1, 0.26, 1, CAP); this.box(glow, XN + 0.045, 0.27, 0, 0.012, 0.025, 1.2, COLD);
    [[2.9, 0.97], [2.9, -0.97], [-3.15, 0.97], [-3.15, -0.97]].forEach((j) => this.vthr(solid, j[0], U.yt + 0.075, j[1], 1, 0.09, WHITE)); [[2.9, 0], [-2.5, 0]].forEach((j) => this.vthr(solid, j[0], L.yb, j[1], -1, 0.15, STEEL));
    [[2.1, -0.7], [2.1, 0.7], [-1.9, -0.7], [-1.9, 0.7]].forEach((s) => { this.box(solid, s[0], L.yb - 0.17, s[1], 1.0, 0.08, 0.26, CAP); [-0.3, 0.3].forEach((dx) => this.box(solid, s[0] + dx, L.yb - 0.07, s[1], 0.12, 0.14, 0.14, RAIL)); });
    // ==== the armour and the fittings, in the Shiv's language: a dark core, white plates hung over it with the core showing in every joint, one bold sky-blue block, working parts left bare
    const PT = U.yt + 0.075, SG = [[-4.12, -3.5], [-3.4, -0.95], [-0.87, 0.87], [0.95, 3.46]], scol = (k) => (k === 2 ? SKY : WHITE);
    SG.forEach((g, k) => { const la = g[1] - g[0], c = scol(k);
      this.panels(solid, glow, rnd, [g[0], U.yu, U.ws], [1, 0, 0], [0, 1, 0], [0, 0, 1], la, U.ys - U.yu, 0.6, 0.33, c, o); this.panels(solid, glow, rnd, [g[1], U.yu, -U.ws], [-1, 0, 0], [0, 1, 0], [0, 0, -1], la, U.ys - U.yu, 0.6, 0.33, this.shade(c, 0.95), o); // flanks
      this.panels(solid, glow, rnd, [g[1], U.yt, U.wt], [-1, 0, 0], [0, -0.64, 0.768], [0, 0.768, 0.64], la, 0.39, 0.6, 0.4, c, o); this.panels(solid, glow, rnd, [g[0], U.yt, -U.wt], [1, 0, 0], [0, -0.64, -0.768], [0, 0.768, -0.64], la, 0.39, 0.6, 0.4, c, o); // shoulders
      this.panels(solid, glow, rnd, [g[0], U.yt, RB + 0.03], [1, 0, 0], [0, 0, 1], [0, 1, 0], la, U.wt - RB - 0.03, 0.6, 0.3, c, o); this.panels(solid, glow, rnd, [g[0], U.yt, -U.wt], [1, 0, 0], [0, 0, 1], [0, 1, 0], la, U.wt - RB - 0.03, 0.6, 0.3, c, o); }); // deck strips either side of the fairing
    this.panels(solid, glow, rnd, [RX + 0.68, U.yt, -RB - 0.03], [1, 0, 0], [0, 0, 1], [0, 1, 0], 3.46 - RX - 0.68, 2 * RB + 0.06, 0.45, 0.48, WHITE, o); // foredeck ahead of the helm
    [[-2.15, -0.6], [-0.5, 0.7], [0.8, RX - 0.05]].forEach((g) => this.panels(solid, glow, rnd, [g[0], RT, -RW + 0.02], [1, 0, 0], [0, 0, 1], [0, 1, 0], g[1] - g[0], 2 * RW - 0.04, 0.5, 0.5, WHITE, o)); // the fairing's roof
    // sky-blue bands round the hull just inside the bow and just ahead of the reactors, as on the Shiv's tips
    [[3.5, 3.82], [-3.46, -3.44]].forEach((b, k) => { if (k === 0) this.loft(solid, b, () => PU(U, 0.082), (i, j) => (j === 4 ? CORE : this.shade(SKY, [1.04, 0.97, 0.88, 0.8, 1, 0.8, 0.84, 0.93][j])), SKY); });
    this.loft(solid, [-3.5, -3.4], () => PU(U, 0.082), (i, j) => (j === 4 ? CORE : this.shade(SKY, [1.04, 0.97, 0.88, 0.8, 1, 0.8, 0.84, 0.93][j])), SKY); this.loft(solid, [-3.5, -3.4], () => HH(0.085), () => SKY, SKY);
    // the fairing's sloped sides are the reactors' radiators: banks of fins bow to stern, bare, with a heat main under them
    [1, -1].forEach((sd) => { const O = (x) => [x, RT, sd * RW], Bv = [0, -0.857, sd * 0.514], Nv = [0, 0.514, sd * 0.857];
      [[-2.1, -0.3]].forEach((g) => { for (let x = g[0]; x <= g[1] + 0.001; x += 0.075) this.obox(solid, O(x), [1, 0, 0], Bv, Nv, -0.014, 0.014, 0.05, 0.3, 0, 0.08, PALE); this.obox(solid, O(g[0]), [1, 0, 0], Bv, Nv, -0.05, g[1] - g[0] + 0.05, 0.3, 0.345, 0, 0.06, COP); });
      this.obox(solid, O(0.45), [1, 0, 0], Bv, Nv, 0, RX - 0.5, 0.03, 0.32, 0, 0.06, WHITE); this.obox(solid, O(0.9), [1, 0, 0], Bv, Nv, 0, 0.5, 0.1, 0.25, 0.06, 0.075, DARK); for (let k = 0; k < 6; k++) this.obox(solid, O(0.94 + k * 0.08), [1, 0, 0], Bv, Nv, 0, 0.03, 0.11, 0.24, 0.075, 0.09, PALE); });
    // deck fittings, the same both sides: louvre grilles over the machinery, raised hatches, one sky panel, lights
    const grille = (x, z, la, lb) => { bx(x, x + la, PT, PT + 0.012, z - lb / 2, z + lb / 2, DARK); const n = Math.round(la / 0.07); for (let k = 0; k < n; k++) bx(x + 0.02 + k * (la - 0.04) / n, x + 0.045 + k * (la - 0.04) / n, PT + 0.012, PT + 0.03, z - lb / 2 + 0.02, z + lb / 2 - 0.02, this.shade(RAIL, 0.9)); };
    const hatch = (x, z, la, lb, c) => { bx(x, x + la, PT, PT + 0.03, z - lb / 2, z + lb / 2, c || this.shade(STEEL, 1.05)); bx(x + 0.03, x + la - 0.03, PT + 0.03, PT + 0.04, z - lb / 2 + 0.03, z + lb / 2 - 0.03, c ? this.shade(c, 1.05) : CAP); };
    [1, -1].forEach((sd) => { const z = sd * 0.97; grille(-2.75, z, 0.5, 0.36); grille(-1.55, z, 0.4, 0.3); hatch(-2.1, z, 0.36, 0.3); hatch(-0.55, z, 0.5, 0.34, this.shade(SKY, 1.08)); hatch(0.25, z, 0.3, 0.26, this.shade(SKY, 1.08)); grille(1.2, z, 0.5, 0.36); hatch(1.9, z, 0.4, 0.3); grille(2.3, z, 0.3, 0.3);
      [-3.3, -1.0, 1.0, 3.3].forEach((x) => this.box(glow, x, PT + 0.02, sd * 1.2, 0.04, 0.025, 0.03, sd > 0 ? COLD : ION)); });
    hatch(2.75, 0, 0.5, 0.6); grille(3.3, -0.35, 0.12, 0.3); grille(3.3, 0.35, 0.12, 0.3);
    // on the fairing: a range finder behind the helm, hatches between the guns
    [[-0.33, 0.26], [-1.8, 0.26]].forEach((h) => { bx(h[0], h[0] + h[1], RT + 0.075, RT + 0.1, -0.2, 0.2, this.shade(STEEL, 1.05)); bx(h[0] + 0.03, h[0] + h[1] - 0.03, RT + 0.1, RT + 0.11, -0.17, 0.17, CAP); });
    // roof gun doublers' bolts
    [[1.45, 0.34], [0.5, 0.47], [-0.9, 0.47]].forEach((g) => { for (let k = 0; k < 8; k++) { const an = k / 8 * 6.2832; this.box(solid, g[0] + Math.cos(an) * g[1] * 0.93, RT + 0.115, Math.sin(an) * g[1] * 0.93, 0.04, 0.015, 0.04, RAIL); } });
    // under the overhang: the service band. A copper power bus each side, clips, hung plates on the lower hull, portal posts and wave-off lamps at the hangar mouths
    [1, -1].forEach((sd) => { const z = sd * L.wl; [[-3.0, 3.7]].forEach((s) => this.cylX(solid, s[0], s[1], -0.47, z + sd * 0.03, 0.022, 0.022, 8, COP, COP, COP)); [-2.8, -2.0, -1.2, -0.4, 0.4, 1.2, 2.0, 2.8, 3.5].forEach((x) => bx(x - 0.03, x + 0.03, -0.52, -0.42, z, z + sd * 0.06, RAIL));
      [[-2.9, -1.85], [-1.35, -0.1], [0.1, 2.25], [2.75, 3.15]].forEach((s) => { bx(s[0], s[1], -0.79, -0.54, z, z + sd * 0.04, CAP); bx(s[0] + 0.05, s[1] - 0.05, -0.67, -0.66, z + sd * 0.04, z + sd * 0.046, RAIL); }); });
    // ==== Paul 2026-12-11 20:38: a bigger top reactor in a raised housing, a big fin on the after end with a nacelle on its top, the helm in a cylinder nacelle to starboard, the hangar out of the bottom and onto the port side
    // the housing's hung plates
    [1, -1].forEach((sd) => { const Os = (x) => [x, HM, sd * HW], Bs = [0, -0.9934, sd * 0.1146], Ns = [0, 0.1146, sd * 0.9934], Oc = (x) => [x, HT, sd * HC], Bc = [0, -0.7328, sd * 0.6805], Nc = [0, 0.6805, sd * 0.7328];
      [[-4.1, 0.58, 1], [-3.38, 0.36, 0.95]].forEach((g) => { this.obox(solid, Os(g[0]), [1, 0, 0], Bs, Ns, 0, g[1], 0.04, 0.46, 0, 0.03, this.shade(WHITE, g[2])); this.obox(solid, Oc(g[0]), [1, 0, 0], Bc, Nc, 0, g[1], 0.04, 0.34, 0, 0.03, this.shade(WHITE, g[2] * 1.03)); });
      const Or = (x) => [x, HT, sd * HC], Br = [0, 0.8354, -sd * 0.5496], Nr = [0, 0.5496, sd * 0.8354]; [[-4.1, 0.58, 1.02], [-3.38, 0.36, 0.98]].forEach((g) => this.obox(solid, Or(g[0]), [1, 0, 0], Br, Nr, 0, g[1], 0.04, 0.41, 0, 0.03, this.shade(WHITE, g[2]))); });
    // the fin's root (Paul 21:28: 'prolong the bevel to the fin so it merges'): the housing's bevel carried on up in a second, steeper slope that dies into the fin's faces; forward it runs down the ramp with the leading edge
    const RTY = 1.78, RTW = 0.11, rsec = (i, d) => { const b = [HT, HT, RT, RT][i], t = [RTY, RTY, 1.2, 0.98][i], wb = [HC, HC, HC, 0.2][i] + d, wt = [RTW, RTW, RTW, 0.09][i] + d; return [[t + d, -wt], [t + d, wt], [b, wb], [b, -wb], [t + d, -wt]]; };
    this.loft(solid, [XS, -3.0, -2.2, -1.95], (i) => rsec(i, 0), (i, j) => [CORE, this.shade(CORE, 1.2), CORE, this.shade(CORE, 1.05)][j], DARK); this.loft(solid, [-3.5, -3.4], () => rsec(0, 0.04), () => SKY, SKY);
    [1, -1].forEach((sd) => this.quad(solid, [-3.02, HT + 0.02, sd * (HC - 0.02)], [-2.24, RT + 0.02, sd * (HC - 0.02)], [-2.24, 1.2, sd * (RTW + 0.03)], [-3.02, RTY - 0.02, sd * (RTW + 0.03)], this.shade(WHITE, sd > 0 ? 0.99 : 0.94)));
    // THE FIN: the ship's mast. It lifts the far-search nacelle clear of the hull's own reactor glare and screens. Dark core, hung plates, sky-blue leading edge
    const FT = 0.08, FTOP = 2.45, yle = (x) => 0.95 + (-1.9 - x) * 1.154, hT = (x) => (x > -2.2 ? RT : x > -3.0 ? RT + (HT - RT) * (-2.2 - x) / 0.8 : HT);
    this.loft(solid, [XS, -3.2, -1.9], (i) => { const t = [FTOP, FTOP, 0.97][i], b = [RTY, RTY, 0.85][i]; return [[t, -FT], [t, FT], [b, FT], [b, -FT], [t, -FT]]; }, (i, j) => this.shade(CAP, [1.0, 0.95, 0.7, 0.88][j]), this.shade(CAP, 0.8));
    const rT = (x) => (x < -3.0 ? RTY : x < -2.2 ? 1.2 + (RTY - 1.2) * (-2.2 - x) / 0.8 : x < -1.95 ? 0.98 + 0.22 * (-1.95 - x) / 0.25 : RT);
    const fpl = (x0, x1, y0, ya, yb, col) => [1, -1].forEach((sd) => { const z0 = sd * FT, z1 = sd * (FT + 0.03), c = sd > 0 ? col : this.shade(col, 0.95); this.quad(solid, [x0, y0, z1], [x1, y0, z1], [x1, yb, z1], [x0, ya, z1], c); this.quad(solid, [x0, ya, z0], [x1, yb, z0], [x1, yb, z1], [x0, ya, z1], this.shade(c, 1.05)); this.quad(solid, [x0, y0, z0], [x1, y0, z0], [x1, y0, z1], [x0, y0, z1], this.shade(c, 0.7)); this.quad(solid, [x0, y0, z0], [x0, ya, z0], [x0, ya, z1], [x0, y0, z1], this.shade(c, 0.8)); this.quad(solid, [x1, y0, z0], [x1, yb, z0], [x1, yb, z1], [x1, y0, z1], this.shade(c, 0.85)); });
    for (let x0 = -4.22; x0 < -2.1; x0 += 0.3) { const x1 = Math.min(x0 + 0.28, -2.02), ta = Math.min(2.24, yle(x0) - 0.07), tb = Math.min(2.24, yle(x1) - 0.07), bot = Math.max(rT(x0), rT(x1)) + 0.03; if (ta - bot < 0.06) continue; const tbb = Math.max(tb, bot + 0.02);
      const cuts = [bot, 1.98].filter((y) => y < tbb - 0.12 || y === bot); cuts.forEach((y0, k) => { const full = k < cuts.length - 1, c = this.shade(WHITE, 0.94 + 0.08 * rnd()); fpl(x0, x1, y0 + (k ? 0.02 : 0), full ? cuts[k + 1] : ta, full ? cuts[k + 1] : tbb, c); }); }

    this.obox(solid, [-1.9, 0.95, 0], [-0.6549, 0.7557, 0], [0, 0, 1], [0.7557, 0.6549, 0], 0.05, 1.93, -FT - 0.035, FT + 0.035, 0, 0.035, SKY);
    // no name on the fin, and the fin's core is plate grey, not black (Paul 21:28)
    // the nacelle on the fin's top: sensor array in its face, a small reactor of its own in its tail (the array keeps working when the hull's plant is shut down on the ground)
    { const y = 2.5, r = 0.22, xa = -4.5, xf = -2.85; this.cylX(solid, xa, xf, y, 0, r, r, 18, CORE, DARK, DARK);
      [[xa + 0.06, -3.9, WHITE], [-3.84, -3.36, WHITE], [-3.3, -3.16, SKY], [-3.1, xf - 0.05, WHITE]].forEach((g) => this.cylX(solid, g[0], g[1], y, 0, r + 0.03, r + 0.03, 18, g[2], null, null));
      this.engine(solid, glow, xa - 0.02, y, 0, 0.15, 0.17, ENG, JET); this.cylX(solid, xa + 0.02, xa - 0.1, y, 0, 0.185, 0.185, 14, RAIL, null, null);
      bx(xf, xf + 0.03, y - 0.16, y + 0.16, -0.16, 0.16, RAIL); for (let a = -1; a <= 1; a++) for (let b = -1; b <= 1; b++) this.box(solid, xf + 0.04, y + a * 0.1, b * 0.1, 0.02, 0.08, 0.08, (a + b) % 2 ? PALE : this.shade(STEEL, 0.9));
      this.box(glow, xf + 0.055, y, 0, 0.012, 0.04, 0.04, COLD); this.cylX(solid, xf + 0.03, xf + 0.5, y + 0.19, 0, 0.014, 0.008, 6, RAIL, null, RAIL); [-1, 1].forEach((sd) => this.cylX(solid, xf + 0.03, xf + 0.32, y - 0.1, sd * 0.19, 0.012, 0.008, 6, RAIL, null, RAIL)); this.box(glow, -3.6, y + r + 0.04, 0, 0.04, 0.025, 0.04, COLD); }
    // THE HELM NACELLE, starboard: a cylinder carried on a sky-blue pylon off the flight section, the helm in its nose behind a quarter sphere of glass (the upper half of the round nose; the lower half is armour)
    { const HZ = 2.2, HYc = 0.05, HR = 0.32, GLASS = this.lin('#27536f'), xa = -0.6, xf = 2.6;
      this.cylX(solid, xa, xf, HYc, HZ, HR, HR, 22, CORE, DARK, DARK);
      [[xa + 0.06, 0.3, WHITE], [0.36, 1.2, WHITE], [1.26, 2.12, WHITE], [2.18, 2.34, SKY], [2.4, xf, WHITE]].forEach((g, k) => this.cylX(solid, g[0], g[1], HYc, HZ, HR + 0.03, HR + 0.03, 22, k % 2 ? this.shade(g[2], 0.96) : g[2], null, null));
      this.cylX(solid, xa, xa - 0.28, HYc, HZ, HR, 0.17, 16, CAP, null, DARK); this.engine(solid, glow, xa - 0.28, HYc, HZ, 0.1, 0.12, ENG, JET);
      const n = 6, m = 26, P = (a, b) => [xf + HR * Math.cos(a), HYc + HR * Math.sin(a) * Math.sin(b), HZ + HR * Math.sin(a) * Math.cos(b)];
      for (let i = 0; i < n; i++) for (let k = 0; k < m; k++) { const a0 = i / n * 1.5708, a1 = (i + 1) / n * 1.5708, b0 = k / m * 6.2832, b1 = (k + 1) / m * 6.2832, up = k < 13, fr = up && (k === 0 || k === 12 || k === 6 || k === 3 || k === 9 || i === n - 1);
        const col = !up ? this.shade(WHITE, 0.8 + 0.2 * Math.abs(Math.cos(b0))) : fr ? PALE : this.shade(GLASS, 0.75 + 0.6 * Math.sin((b0 + b1) / 2) * (0.6 + 0.4 * i / n)); this.quad(solid, P(a0, b0), P(a1, b0), P(a1, b1), P(a0, b1), col); }
      // pylon: the walkway from the flight section to the helm
      bx(-0.3, 0.8, -0.1, 0.2, U.ws, HZ - HR + 0.05, CORE); bx(-0.27, 0.77, 0.2, 0.23, U.ws + 0.1, HZ - HR - 0.02, SKY); bx(-0.27, 0.77, -0.13, -0.1, U.ws + 0.1, HZ - HR - 0.02, CAP); bx(0.8, 0.83, -0.07, 0.17, U.ws + 0.1, HZ - HR - 0.02, WHITE); this.cylX(solid, -0.36, -0.3, 0.05, 1.78, 0.03, 0.03, 8, COP, COP, COP);
      // range finder on the nacelle's back, behind the glass; side jets; lights
      bx(1.86, 1.94, HYc + HR, HYc + HR + 0.16, HZ - 0.04, HZ + 0.04, RAIL); bx(1.87, 1.93, HYc + HR + 0.16, HYc + HR + 0.2, HZ - 0.4, HZ + 0.4, PALE); [-0.4, 0.4].forEach((z) => this.box(solid, 1.9, HYc + HR + 0.18, HZ + z, 0.09, 0.07, 0.07, RAIL));
      this.box(solid, 1.5, HYc, HZ + HR + 0.03, 0.3, 0.22, 0.06, CAP); this.wthr(solid, 1.5, HYc, HZ + HR + 0.06, 1, 0.08, 2, STEEL); [0.6, -0.3].forEach((x) => this.box(glow, x, HYc + HR + 0.04, HZ, 0.04, 0.025, 0.04, COLD)); }
    // THE HANGAR, port: one bay grown out of the flank of the flight section, its ends drawn in, its mouth facing outboard. The hull's own flank is its back wall: six squadron doors, numbered
    { const X0 = -1.3, X1 = 1.1, Z1 = -2.65, zi = -U.ws - 0.075, T = 0.3, M0 = X0 + T + 0.2, M1 = X1 - T - 0.2;
      const prism = (P, y0, y1, top, side, bot) => { const n = P.length; for (let i = 0; i < n; i++) { const a = P[i], b = P[(i + 1) % n]; this.quad(solid, [a[0], y0, a[1]], [b[0], y0, b[1]], [b[0], y1, b[1]], [a[0], y1, a[1]], this.shade(side, 0.8 + 0.2 * (i % 2))); }
        for (let i = 1; i < n - 1; i++) { this.tri(solid, [P[0][0], y1, P[0][1]], [P[i][0], y1, P[i][1]], [P[i + 1][0], y1, P[i + 1][1]], top); this.tri(solid, [P[0][0], y0, P[0][1]], [P[i][0], y0, P[i][1]], [P[i + 1][0], y0, P[i + 1][1]], bot); } };
      const PL4 = [[X0, -1.5], [X1, -1.5], [X1 - T, Z1], [X0 + T, Z1]]; prism(PL4, 0.3, 0.4, CORE, CORE, DARK); prism(PL4, -0.42, -0.3, this.shade(CORE, 1.3), CORE, DARK);
      prism([[X1, -1.5], [X1 - 0.08, -1.5], [X1 - T - 0.08, Z1], [X1 - T, Z1]], -0.3, 0.3, CORE, CORE, CORE); prism([[X0 + 0.08, -1.5], [X0, -1.5], [X0 + T, Z1], [X0 + T + 0.08, Z1]], -0.3, 0.3, CORE, CORE, CORE);
      prism([[X1 + 0.03, -1.68], [X1, -1.68], [X1 - T + 0.02, Z1 + 0.06], [X1 - T + 0.05, Z1 + 0.06]], -0.38, 0.36, WHITE, WHITE, WHITE); prism([[X0, -1.68], [X0 - 0.03, -1.68], [X0 + T - 0.05, Z1 + 0.06], [X0 + T - 0.02, Z1 + 0.06]], -0.38, 0.36, CAP, CAP, CAP);
      bx(X0 + T, M0, -0.42, 0.4, Z1, Z1 + 0.08, CORE); bx(M1, X1 - T, -0.42, 0.4, Z1, Z1 + 0.08, CORE); bx(X0 + T + 0.02, M0 - 0.02, -0.38, 0.36, Z1, Z1 - 0.03, WHITE); bx(M1 + 0.02, X1 - T - 0.02, -0.38, 0.36, Z1, Z1 - 0.03, WHITE);
      bx(M0, M1, 0.3, 0.4, Z1 - 0.03, Z1, WHITE); bx(M0, M1, -0.42, -0.34, Z1 - 0.03, Z1, CAP);
      this.panels(solid, glow, rnd, [X0 + T, 0.4, Z1 + 0.03], [1, 0, 0], [0, 0, 1], [0, 1, 0], X1 - X0 - 2 * T, -1.6 - Z1 - 0.03, 0.6, 0.34, SKY, o);
      prism([[X1 - 0.07, -1.62], [X1 - T + 0.04, Z1 + 0.14], [X1 - T + 0.04, -1.62]], 0.4, 0.46, WHITE, this.shade(WHITE, 0.9), WHITE); prism([[X0 + 0.07, -1.62], [X0 + T - 0.04, -1.62], [X0 + T - 0.04, Z1 + 0.14]], 0.4, 0.46, WHITE, this.shade(WHITE, 0.9), WHITE);
      bx(X0 + T, X1 - T, -0.45, -0.42, Z1 + 0.05, -1.65, CAP);
      for (let k = 0; k < 6; k++) { const x = 0.85 - k * 0.38, h = 0.1, w = 6 * h / 7; bx(x - 0.15, x + 0.15, -0.3, 0.08, zi, zi - 0.03, this.shade(STEEL, 0.8)); bx(x - 0.01, x + 0.01, -0.3, 0.08, zi - 0.03, zi - 0.036, DARK);
        this.lettering(solid, String(k + 1), [x + w / 2, 0.12, zi - 0.012], [-1, 0, 0], [0, 1, 0], [0, 0, -1], h, CORE); if (k > 0 && k < 5) bx(x - 0.012, x + 0.012, -0.3, -0.294, Z1 + 0.25, zi - 0.05, YEL); }
      this.hazard(solid, [M0, -0.297, Z1 + 0.09], [1, 0, 0], [0, 0, 1], [0, 1, 0], M1 - M0, 0.12, 20, YEL, DARK);
      [M0, M1].forEach((x) => [-0.15, 0, 0.15].forEach((y, k) => this.box(glow, x + (x > 0 ? 0.06 : -0.06), y, Z1 - 0.035, 0.035, 0.05, 0.02, k === 1 ? COLD : ION)));
      for (let q = 0; q < 8; q++) this.box(glow, M0 + 0.08 + q * (M1 - M0 - 0.16) / 7, -0.296, Z1 + 0.3, 0.06, 0.008, 0.025, COLD); [-2.35, -1.95].forEach((z) => this.box(glow, (X0 + X1) / 2, 0.294, z, M1 - M0, 0.012, 0.04, COLD)); }
    // the bow: hung plates on the cut corners, a seam, the landing lamp bar; the stern: eight petals on each large bell
    bx(XN + 0.04, XN + 0.05, 0.02, 0.1, -0.6, -0.35, DARK); bx(XN + 0.04, XN + 0.05, 0.02, 0.1, 0.35, 0.6, DARK);

    return { solid, glow };
  }
  buildBarricade(lift) { // the Collective's Barricade, draft 2 on Paul's references of 2026-12-10: a dark structural core with light armour hung on it. A long armoured roof and a jaw under it
    // reach ahead of the core; the hold beam stands between them. The battery steps up along the roof and down along the keel, so six heavy quads bear ahead
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, rnd = this.rng(4127);
    const STEEL = this.lin('#5e5f5f'), RUST = this.lin('#8a5a3c'), PALE = this.lin('#9c9a90'), DARK = this.lin('#1b1c1e'), RAIL = this.lin('#494b4d'), CAP = this.lin('#85867f');
    const GUN = this.lin('#74777a'), ENG = this.lin('#3a3c3f'), JET = this.lin('#eef3ff'), COLD = this.lin('#dfe9ff'), ION = this.lin('#8fd0ff'), YEL = this.lin('#b9952a'), SKY = this.lin('#5aa9d6');
    const ARM = this.lin('#a3a5a4'), ARM2 = this.lin('#8b8e90'), CORE = this.lin('#2f3236'), CORE2 = this.lin('#3d4146');
    const o = { riv: 1, course: 1 };
    const oc = (y1, y0, w, c) => [[y1 - c, -w], [y1, -(w - c)], [y1, w - c], [y1 - c, w], [y0 + c, w], [y0, w - c], [y0, -(w - c)], [y0 + c, -w], [y1 - c, -w]], S8 = [1.08, 1.0, 1.08, 0.94, 0.72, 0.58, 0.72, 0.94];
    const CW = 1.5, CY = 1.3, CX0 = 8.5, CX1 = -8.6;          // the core
    const RW = 2.3, RY0 = 1.45, RY1 = 2.35, RX0 = 11.8, RX1 = -5.5; // the armoured roof
    const JW = 2.1, JY0 = -2.2, JY1 = -1.45, JX0 = 10.2, JX1 = -5.5; // the jaw
    const PZ0 = 1.78, PZ1 = 2.1;                               // flank armour: inner and outer face
    // a flat armour plate with cut corners, any orientation: pts in (u, v), map(u, v, n) to space
    const poly = (pts, map, n0, n1, cf, ce) => { const a = pts.map((p) => map(p[0], p[1], n0)), b = pts.map((p) => map(p[0], p[1], n1)), n = pts.length;
      for (let i = 1; i < n - 1; i++) { this.tri(solid, a[0], a[i], a[i + 1], this.shade(cf, 0.6)); this.tri(solid, b[0], b[i], b[i + 1], cf); }
      for (let i = 0; i < n; i++) this.quad(solid, a[i], a[(i + 1) % n], b[(i + 1) % n], b[i], ce); };
    const cham = (u0, u1, v0, v1, c) => [[u0 + c, v0], [u1 - c, v0], [u1, v0 + c], [u1, v1 - c], [u1 - c, v1], [u0 + c, v1], [u0, v1 - c], [u0, v0 + c]];
    // a hung flank plate: thick armour standing off the core on four brackets, an inset service panel and a vent let into it
    const fplate = (x0, x1, y0, y1, sd, col, band) => { poly(cham(x0, x1, y0, y1, 0.22), (u, v, n) => [u, v, sd * n], PZ0, PZ1, sd > 0 ? col : this.shade(col, 0.9), this.shade(col, 0.62));
      [x0 + 0.35, x1 - 0.35].forEach((x) => [y0 + 0.3, y1 - 0.3].forEach((y) => this.box(solid, x, y, sd * (CW + PZ0) / 2, 0.22, 0.22, PZ0 - CW + 0.04, CORE2)));
      const w = x1 - x0, h = y1 - y0; if (w > 1.2 && h > 0.9) { this.box(solid, x0 + w * 0.3, y0 + h * 0.5, sd * (PZ1 + 0.015), w * 0.3, h * 0.45, 0.03, this.shade(col, 0.82)); this.box(solid, x0 + w * 0.3, y0 + h * 0.5, sd * (PZ1 + 0.03), w * 0.18, h * 0.25, 0.03, this.shade(col, 0.95));
        this.box(solid, x0 + w * 0.72, y0 + h * 0.5, sd * (PZ1 + 0.01), w * 0.22, h * 0.36, 0.03, DARK); for (let k = 0; k < 4; k++) this.box(solid, x0 + w * 0.72, y0 + h * (0.38 + k * 0.08), sd * (PZ1 + 0.03), w * 0.2, h * 0.035, 0.03, ARM2); }
      if (band) this.box(solid, x0 + 0.5, (y0 + y1) / 2, sd * (PZ1 + 0.012), 0.32, h - 0.5, 0.024, SKY); };
    // ---- the core: the ship's dark working structure, everything hangs from it
    const corePan = (x0, x1, w) => { this.box(solid, (x0 + x1) / 2, 0, 0, x0 - x1, 2 * CY, 2 * w, CORE); [1, -1].forEach((sd) => this.panels(solid, glow, rnd, [x1, -CY, sd * w], [1, 0, 0], [0, 1, 0], [0, 0, sd], x0 - x1, 2 * CY, 0.7, 0.45, sd > 0 ? CORE2 : this.shade(CORE2, 0.85), o)); };
    const HX0 = 5.45, HX1 = 0.3, HY0 = -0.6, HY1 = 1.0;
    corePan(CX0, HX0, CW); corePan(HX1, CX1, CW); this.box(solid, (HX0 + HX1) / 2, 0, 0, HX0 - HX1, 2 * CY, 1.2, CORE);
    this.panels(solid, glow, rnd, [CX0, -CY, -CW], [0, 0, 1], [0, 1, 0], [1, 0, 0], 2 * CW, 2 * CY, 0.7, 0.45, CORE2, o);
    // necks: the core carries the roof and the jaw on two continuous webs
    this.box(solid, (CX0 + CX1) / 2 + 0.5, (CY + RY0) / 2, 0, CX0 - CX1 + 1.0, RY0 - CY + 0.1, 2 * CW - 0.5, this.shade(CORE, 0.8)); this.box(solid, (CX0 + CX1) / 2, (-CY + JY1) / 2, 0, CX0 - CX1, -CY - JY1 + 0.1, 2 * CW - 0.5, this.shade(CORE, 0.8));
    // ---- the armoured roof: one long shell from the prow tip to the engine pods. Its overhang ahead of the core shields the hold beam from above
    { const xs = [RX0, RX0 - 1.3, RX1], pf = (i) => (i === 0 ? oc(RY1 - 0.35, RY0 + 0.25, 1.5, 0.12) : oc(RY1, RY0, RW, 0.3));
      this.loft(solid, xs, pf, (i, j) => this.shade(ARM, S8[j] * (i === 0 ? 0.92 : 0.8)), this.shade(ARM2, 0.7));
      const x0 = RX0 - 1.3, cuts = [x0, 8.2, 7.9, 4.6, RX1];
      for (let k = 0; k < cuts.length - 1; k++) { const xa = cuts[k], xb = cuts[k + 1], band = k === 1, col = band ? SKY : (k === 2 ? ARM : ARM2);
        if (band) { this.box(solid, (xa + xb) / 2, RY1 + 0.02, 0, xa - xb, 0.03, 2 * (RW - 0.3), SKY); [1, -1].forEach((sd) => this.box(solid, (xa + xb) / 2, (RY0 + RY1) / 2, sd * (RW + 0.02), xa - xb, RY1 - RY0 - 0.6, 0.03, SKY)); continue; }
        this.panels(solid, glow, rnd, [xb, RY1, -(RW - 0.3)], [1, 0, 0], [0, 0, 1], [0, 1, 0], xa - xb, 2 * (RW - 0.3), 1.3, 1.0, k === 0 ? ARM : col, o);
        [1, -1].forEach((sd) => this.panels(solid, glow, rnd, [xb, RY0 + 0.3, sd * RW], [1, 0, 0], [0, 1, 0], [0, 0, sd], xa - xb, RY1 - RY0 - 0.6, 1.3, 0.3, sd > 0 ? ARM : this.shade(ARM, 0.9), o)); }
      // the after deck: a second armoured level, so the third quad and the citadel stand above the two forward quads
      this.loft(solid, [4.4, 3.8, -4.9], (i) => (i === 0 ? oc(RY1 + 0.1, RY1, 1.5, 0.05) : oc(3.0, RY1, 1.5, 0.25)), (i, j) => this.shade(ARM2, S8[j] * 0.85), this.shade(ARM2, 0.6));
      this.panels(solid, glow, rnd, [-4.9, 3.0, -1.25], [1, 0, 0], [0, 0, 1], [0, 1, 0], 8.7, 2.5, 1.3, 1.2, ARM, o); }
    // ---- the jaw: the keel shell. Shorter than the roof at the bow, so the keel battery can also bear on a world below
    { this.loft(solid, [JX0, JX0 - 1.2, JX1], (i) => (i === 0 ? oc(JY1 - 0.25, JY0 + 0.3, 1.4, 0.08) : oc(JY1, JY0, JW, 0.28)), (i, j) => this.shade(ARM2, S8[j] * 0.8), this.shade(ARM2, 0.6));
      this.panels(solid, glow, rnd, [JX1, JY0, -(JW - 0.28)], [1, 0, 0], [0, 0, 1], [0, -1, 0], JX0 - 1.2 - JX1, 2 * (JW - 0.28), 1.3, 1.0, this.shade(ARM2, 0.75), o);
      [1, -1].forEach((sd) => this.panels(solid, glow, rnd, [JX1, JY0 + 0.28, sd * JW], [1, 0, 0], [0, 1, 0], [0, 0, sd], JX0 - 1.2 - JX1, JY1 - JY0 - 0.56, 1.3, 0.19, sd > 0 ? ARM2 : this.shade(ARM2, 0.9), o));
      // the troop block: aft of the keel battery, so the guns clear the ground ahead of the landing and never fire across an open door
      this.wedge(solid, 0.1, -4.3, JY0, JY0 - 0.5, 1.45, { f: 0.4, r: 0.4, s: 0.2 }, this.shade(ARM2, 0.7));
      [[-1.15, 0.62], [-1.15, -0.62], [-3.05, 0.62], [-3.05, -0.62]].forEach((d) => { this.box(solid, d[0], JY0 - 0.52, d[1], 1.6, 0.05, 1.0, DARK); [-0.4, 0.4].forEach((dx) => this.box(solid, d[0] + dx, JY0 - 0.56, d[1], 0.74, 0.05, 0.9, this.shade(ARM2, 0.8)));
        this.hazard(solid, [d[0] - 0.8, JY0 - 0.56, d[1] + (d[1] > 0 ? 0.52 : -0.6)], [1, 0, 0], [0, 0, 1], [0, -1, 0], 1.6, 0.08, 12, YEL, DARK); }); }
    // ---- the hold beam: the projector stands on the core's front face between roof and jaw, on a cradle hung from the roof
    { const r = 0.74, y = 0.0; this.cylX(solid, CX0 - 0.1, 10.5, y, 0, r, r, 20, this.shade(STEEL, 0.9), DARK, DARK); this.cylX(solid, 10.5, 10.8, y, 0, r + 0.14, r - 0.08, 20, CAP, null, DARK); this.cylX(glow, 10.74, 10.77, y, 0, r - 0.12, r - 0.12, 20, ION, ION, ION);
      [9.1, 9.55, 10.0].forEach((x) => { this.cylX(solid, x + 0.1, x - 0.1, y, 0, r + 0.18, r + 0.18, 20, PALE, PALE, PALE); this.cylX(glow, x + 0.025, x - 0.025, y, 0, r + 0.2, r + 0.2, 20, ION, null, null); });
      // the cradle: two yokes hang the projector from the roof; under it a keel beam runs from the core's face to the forward yoke, and one post stands on the jaw where the jaw is still full depth
      [9.3, 10.25].forEach((x) => { [0.42, -0.42].forEach((z) => this.box(solid, x, (RY0 + 0.1 + 0.6) / 2, z, 0.2, RY0 + 0.1 - 0.6, 0.2, RAIL)); this.box(solid, x, -0.98, 0, 0.2, 0.2, 1.1, RAIL); [0.5, -0.5].forEach((z) => this.box(solid, x, -0.75, z, 0.2, 0.5, 0.16, RAIL)); });
      this.box(solid, (CX0 + 10.35) / 2, -0.98, 0, 10.35 - CX0, 0.22, 0.3, RAIL); this.box(solid, 9.3, (JY1 - 0.05 - 0.9) / 2, 0, 0.3, 0.9 + JY1 - 0.05 < 0 ? -(JY1 - 0.05) - 0.9 : 0.1, 0.4, RAIL);
      [1, -1].forEach((sd) => { this.box(solid, 9.4, RY0 - 0.05, sd * 1.5, 1.6, 0.1, 0.5, RUST);
        // four braking bells, one at each corner of the core's face, clear of the projector and its cradle, each sunk in its own armoured block
        [0.84, -0.84].forEach((y) => { this.box(solid, CX0 + 0.11, y, sd * 1.03, 0.22, 0.9, 0.9, CAP); this.bthr(solid, CX0 + 0.22 + 0.6 * 0.6, y, sd * 1.03, 1, 0.6, 1, CAP); }); }); } // braking bells beside it; the beam's power bus under the roof
    // ---- the flanks. Bow to stern: gun plate, two hangar mouths, gun plate, the screen plant left bare, the engine pods
    [1, -1].forEach((sd) => {
      fplate(5.7, 8.35, -1.15, 1.15, sd, ARM, true); fplate(-2.75, 0.05, -1.15, 1.15, sd, ARM, false);
      // each flank quad is part of its plate: the armour swells into a cut-cornered boss, the gun turns in an eight-sided collar let into it, and its shell trunk comes through the plate from the core
      [7.0, -1.35].forEach((x) => { const oc8 = (r) => { const p = []; for (let q = 0; q < 8; q++) p.push([x + Math.cos(q * 0.7854 + 0.3927) * r, Math.sin(q * 0.7854 + 0.3927) * r]); return p; }, M = (u, v, n) => [u, v, sd * n];
        poly(cham(x - 1.15, x + 1.15, -1.02, 1.02, 0.42), M, PZ1, PZ1 + 0.1, this.shade(ARM, 0.93), this.shade(ARM, 0.6)); poly(cham(x - 0.98, x + 0.98, -0.88, 0.88, 0.36), M, PZ1 + 0.1, PZ1 + 0.2, sd > 0 ? ARM : this.shade(ARM, 0.9), this.shade(ARM, 0.65));
        poly(oc8(0.84), M, PZ1 + 0.2, PZ1 + 0.3, RAIL, this.shade(RAIL, 0.8)); poly(oc8(0.7), M, PZ1 + 0.3, PZ1 + 0.34, CAP, this.shade(CAP, 0.8));
        this.box(solid, x, 0, sd * (CW + PZ0) / 2, 0.7, 0.5, PZ0 - CW + 0.04, RUST); this.mountGun(solid, glow, 'wcquad', x, 0, sd * (PZ1 + 0.34), 'z', sd, 0.095, GUN); });
      // hangars: the core is cut back to a narrow spine here, so each mouth is a real bay 40 m deep. Deck, lift doors on the spine, rails, lights
      this.box(solid, (HX0 + HX1) / 2, HY0 - 0.08, sd * (0.6 + PZ1) / 2, HX0 - HX1, 0.16, PZ1 - 0.6, CORE2); this.box(solid, (HX0 + HX1) / 2, HY1 + 0.15, sd * (0.6 + PZ1) / 2, HX0 - HX1, 0.3, PZ1 - 0.6, CORE);
      this.box(solid, (HX0 + HX1) / 2, (HY0 - 0.16 - CY) / 2, sd * 1.1, HX0 - HX1, CY + HY0 - 0.16, 1.0, CORE);
      [HX0 - 0.12, (HX0 + HX1) / 2, HX1 + 0.12].forEach((x, i) => this.box(solid, x, (HY0 + HY1) / 2, sd * (0.6 + PZ1) / 2, i === 1 ? 0.5 : 0.24, HY1 - HY0, PZ1 - 0.6, i === 1 ? ARM2 : CORE2));
      [(HX0 * 3 + HX1) / 4 - 0.03, (HX0 + HX1 * 3) / 4 + 0.03].forEach((xc) => { const bw = (HX0 - HX1) / 2 - 0.5;
        this.box(solid, xc, HY1 + 0.06, sd * (PZ1 + 0.04), bw + 0.3, 0.14, 0.14, ARM2); this.box(solid, xc, HY0 - 0.06, sd * (PZ1 + 0.04), bw + 0.3, 0.14, 0.14, ARM2);
        [-1, 1].forEach((e) => this.box(solid, xc + e * (bw / 2 + 0.08), (HY0 + HY1) / 2, sd * (PZ1 + 0.04), 0.14, HY1 - HY0 + 0.26, 0.14, ARM2));
        this.hazard(solid, [xc - bw / 2, HY0 + 0.005, sd * (PZ1 - 0.02) - (sd > 0 ? 0.14 : 0)], [1, 0, 0], [0, 0, 1], [0, 1, 0], bw, 0.14, 14, YEL, DARK);
        [-0.5, 0, 0.5].forEach((dx) => { this.box(solid, xc + dx * 1.2, HY0 + 0.45, sd * 0.62, 0.5, 0.8, 0.04, this.shade(STEEL, 0.9)); this.box(solid, xc + dx * 1.2, HY0 + 0.03, sd * 1.3, 0.06, 0.04, 1.3, PALE); });
        this.box(glow, xc, HY1 - 0.12, sd * 0.63, bw - 0.3, 0.1, 0.02, COLD); this.box(glow, xc, HY1 - 0.02, sd * 1.5, bw - 0.4, 0.02, 0.06, COLD); this.box(solid, xc, HY1 - 0.05, sd * 1.1, 0.08, 0.08, 1.4, YEL); });
      // lower armour under the hangar sills, and the fuel main along them
      fplate(3.0, 5.35, -2.0 + 0.62, -0.72, sd, ARM2, false); fplate(0.4, 2.8, -2.0 + 0.62, -0.72, sd, ARM2, false);
      this.cylX(solid, HX0, HX1, HY0 - 0.02, sd * (PZ1 + 0.1), 0.07, 0.07, 8, RUST, RUST, RUST);
      // the screen plant: capacitor banks, coil drums and their radiators, left bare so the heat can leave. Whoever wants the screens down knows where to aim
      { const x0 = -3.0, zc = sd * (CW + 0.02); this.box(solid, -4.2, 0, zc, 2.3, 2 * CY - 0.2, 0.04, DARK);
        for (let i = 0; i < 3; i++) for (let j = 0; j < 3; j++) { this.box(solid, x0 - 0.3 - i * 0.36, 0.55 - j * 0.36 + 0.3, sd * (CW + 0.2), 0.3, 0.3, 0.36, this.shade(CORE2, 1.25)); this.box(solid, x0 - 0.3 - i * 0.36, 0.55 - j * 0.36 + 0.3, sd * (CW + 0.39), 0.2, 0.2, 0.03, ARM2); }
        [0.75, 0.25].forEach((y) => { this.cylX(solid, -4.25, -5.3, y, sd * (CW + 0.24), 0.2, 0.2, 12, PALE, CAP, CAP); [-4.5, -4.8, -5.1].forEach((x) => this.cylX(glow, x + 0.02, x - 0.02, y, sd * (CW + 0.24), 0.215, 0.215, 12, ION, null, null)); });
        this.box(solid, -4.2, -0.6, sd * (CW + 0.05), 2.2, 0.9, 0.06, DARK); for (let q = 0; q < 12; q++) this.box(solid, -3.2 - q * 0.18, -0.6, sd * (CW + 0.2), 0.05, 0.84, 0.3, PALE);
        this.cylX(solid, -3.0, -5.4, -0.08, sd * (CW + 0.12), 0.06, 0.06, 8, RUST, RUST, RUST); }
      // pulse guns: one in the roof's cheek at the prow, one in it aft
      // each grows out of the roof as a faired blister: full roof height, tapered into the flank fore and aft, the gun turning in a collar on its flat face
      [9.3, -3.9].forEach((x) => { const ym = (RY0 + RY1) / 2, y0 = RY0 + 0.04, y1 = RY1 - 0.04, zi = sd * (RW - 0.32), zo = sd * (RW + 0.3), hx = 0.55, tl = 1.1, zw = sd * (RW - 0.02), col = ARM2;
        this.box(solid, x, ym, (zi + zo) / 2, 2 * hx, y1 - y0, Math.abs(zo - zi), this.shade(col, 0.9));
        [1, -1].forEach((e) => { const xa = x + e * hx, xb = x + e * (hx + tl); this.quad(solid, [xa, y1, zo], [xa, y0, zo], [xb, y0 + 0.28, zw], [xb, y1 - 0.28, zw], this.shade(col, e > 0 ? 1.0 : 0.72));
          this.quad(solid, [xa, y1, zo], [xb, y1 - 0.28, zw], [xa, y1, zi], [xa, y1, zi], this.shade(col, 1.08)); this.quad(solid, [xa, y0, zo], [xb, y0 + 0.28, zw], [xa, y0, zi], [xa, y0, zi], this.shade(col, 0.55)); });
        const oc8 = (r) => { const p = []; for (let q = 0; q < 8; q++) p.push([x + Math.cos(q * 0.7854 + 0.3927) * r, ym + Math.sin(q * 0.7854 + 0.3927) * r]); return p; }, M = (u, v, n) => [u, v, sd * n];
        poly(oc8(0.4), M, RW + 0.3, RW + 0.36, RAIL, this.shade(RAIL, 0.8)); poly(oc8(0.32), M, RW + 0.36, RW + 0.39, CAP, this.shade(CAP, 0.8));
        this.mountGun(solid, glow, 'wcpulse', x, ym, sd * (RW + 0.39), 'z', sd, 0.05, GUN); });
      this.wthr(solid, 6.6, (RY0 + RY1) / 2, sd * (RW + 0.09), sd, 0.14, 2, ARM2); this.wthr(solid, -8.6, 1.35, sd * (RW + 0.09), sd, 0.16, 2, ARM2);
      this.vthr(solid, 10.0, RY1, sd * 1.5, 1, 0.16, ARM); this.vthr(solid, 9.0, JY0, sd * 1.4, -1, 0.16, ARM2); this.vthr(solid, -9.0, RY1, sd * 1.5, 1, 0.16, ARM); this.vthr(solid, -9.0, JY0, sd * 1.4, -1, 0.16, ARM2); });
    // ---- the battery. Roof: three heavy quads in line, each on a taller barbette than the one ahead. Keel: the same again, and these are the bombardment guns
    // The guns are not set on the hull, they are the top of it: one armoured ridge runs down the centreline, magazines and hoists inside, and rises a full turret height at each gun,
    // so every quad sits on its own roller path at the head of a step and fires over the one ahead
    const ridge = (dir, Yb, lv, xe, RWd) => { const Y = (h) => Yb + dir * h, prof = (h) => (dir > 0 ? oc(Y(h), Yb, RWd, 0.22) : oc(Yb, Y(h), RWd, 0.22));
      lv.forEach((l, k) => { const xf = l[0], h = l[1], hp = k ? lv[k - 1][1] : 0, xn = k < lv.length - 1 ? lv[k + 1][0] + 0.5 : xe, col = k % 2 ? ARM : ARM2, xg = xf - 1.2;
        this.loft(solid, [xf + 0.5, xf, xe], (i) => prof(i === 0 ? hp + 0.05 : h), (i, j) => this.shade(i === 0 ? CAP : col, S8[dir > 0 ? j : (j + 4) % 8] * 0.85), this.shade(col, 0.6));
        this.panels(solid, glow, rnd, [xn, Y(h), -(RWd - 0.22)], [1, 0, 0], [0, 0, 1], [0, dir, 0], xf - xn, 2 * (RWd - 0.22), 1.2, 0.9, this.shade(col, dir > 0 ? 1.05 : 0.7), o);
        // the roller path: an eight-sided armoured collar let into the step, the turret turning inside it
        const oct = (r) => { const p = []; for (let q = 0; q < 8; q++) p.push([Math.cos(q * 0.7854 + 0.3927) * r, Math.sin(q * 0.7854 + 0.3927) * r]); return p; };
        poly(oct(0.95), (u, v, n) => [xg + u, Y(h) + dir * n, v], 0, 0.14, RAIL, this.shade(RAIL, 0.8)); poly(oct(0.78), (u, v, n) => [xg + u, Y(h) + dir * n, v], 0.14, 0.2, CAP, this.shade(CAP, 0.8));
        this.mountGun(solid, glow, 'cquad', xg, Y(h + 0.2), 0, 'x', 1, 0.095, GUN, dir);
        // blast apron on the deck ahead of the step, under the muzzles; a local director behind each gun; the shell hoist's hatch in the ridge's flank under it
        this.box(solid, xf + 1.0, Y(hp + 0.03), 0, 0.9, 0.04, 2 * RWd - 0.6, this.shade(STEEL, 0.5)); this.hazard(solid, [xf + 1.45, Y(hp + 0.03) + (dir > 0 ? 0.021 : -0.021), -(RWd - 0.3)], [0, 0, 1], [1, 0, 0], [0, dir, 0], 2 * RWd - 0.6, 0.08, 14, YEL, DARK);
        [1, -1].forEach((sd) => { this.box(solid, xg - 0.95, Y(h + 0.12), sd * (RWd - 0.4), 0.4, 0.24, 0.34, CAP); this.box(solid, xg - 0.74, Y(h + 0.14), sd * (RWd - 0.4), 0.02, 0.07, 0.24, DARK);
          this.box(solid, xg, Y((h + hp) / 2 + 0.02), sd * (RWd + 0.02), 0.6, Math.max(0.1, (h - hp) * 0.5), 0.04, DARK); this.box(solid, xg, Y(hp + 0.1), sd * (RWd + 0.04), 0.7, 0.05, 0.06, YEL);
          [xf - 0.15, xg - 1.0].forEach((x) => this.box(solid, x, Y((h + hp) / 2), sd * (RWd + 0.03), 0.1, h - hp - 0.3 > 0 ? h - hp - 0.3 : 0.05, 0.06, RAIL)); }); }); };
    ridge(1, RY1, [[9.95, 0.14], [7.4, 0.84], [4.3, 1.54]], -2.6, 1.1);
    ridge(-1, JY0, [[8.9, 0.14], [6.4, 0.84], [3.5, 1.54]], 0.45, 1.1);
    // the citadel: an armoured wedge on the after deck, behind the battery it directs; masts behind it
    // the citadel: the ridge's after end. It stands behind the battery it directs and sees over all three guns
    { const B = RY1 + 1.54, T = B + 0.78, TW = 0.86;
      this.wedge(solid, 1.45, 0.62, B, B + 0.34, 0.95, { f: 0.55, r: 0, s: 0.1 }, CAP); // a glacis at its foot, toward the after quad's blast
      this.loft(solid, [0.62, -1.7], () => oc(T, B, TW, 0.2), (i, j) => this.shade(ARM, S8[j] * 0.85), this.shade(ARM, 0.75));
      this.loft(solid, [-1.7, -2.45], () => oc(B + 0.42, B, TW, 0.16), (i, j) => this.shade(ARM2, S8[j] * 0.85), this.shade(ARM2, 0.6)); // the after shoulder, foot of the masts
      // the conning slit: one armoured window band round the front and both sides under a heavy brow
      this.box(solid, 0.63, T - 0.3, 0, 0.04, 0.13, 2 * TW - 0.5, DARK); this.box(glow, 0.655, T - 0.3, 0, 0.01, 0.022, 2 * TW - 0.7, COLD);
      [1, -1].forEach((sd) => { this.box(solid, -0.15, T - 0.3, sd * (TW + 0.01), 1.4, 0.13, 0.04, DARK); this.box(glow, -0.15, T - 0.3, sd * (TW + 0.035), 1.2, 0.022, 0.01, COLD);
        this.box(solid, -0.05, T - 0.19, sd * (TW + 0.05), 1.7, 0.07, 0.14, ARM2); this.box(solid, -0.05, T - 0.41, sd * (TW + 0.03), 1.6, 0.05, 0.08, ARM2);
        [-1.05, -1.4].forEach((x) => this.box(solid, x, (B + T) / 2, sd * (TW + 0.03), 0.07, T - B - 0.4, 0.06, RAIL)); this.box(solid, -1.22, (B + T) / 2, sd * (TW + 0.015), 0.2, T - B - 0.44, 0.03, SKY); });
      this.box(solid, 0.68, T - 0.19, 0, 0.2, 0.07, 2 * TW - 0.3, ARM2); this.box(solid, 0.66, T - 0.41, 0, 0.1, 0.05, 2 * TW - 0.4, ARM2);
      // the main director: a range-finder bar across the roof, an armoured head at each end, turning on a pedestal
      this.box(solid, -0.2, T + 0.08, 0, 0.6, 0.16, 0.6, CAP); this.box(solid, -0.2, T + 0.24, 0, 0.24, 0.18, 2.7, RAIL);
      [1, -1].forEach((sd) => { this.box(solid, -0.2, T + 0.24, sd * 1.4, 0.36, 0.3, 0.34, CAP); this.box(solid, -0.01, T + 0.24, sd * 1.4, 0.02, 0.16, 0.2, DARK); });
      this.box(solid, -1.1, T + 0.08, 0, 0.7, 0.16, 1.1, ARM2); for (let k = 0; k < 4; k++) this.box(solid, -1.1, T + 0.17, -0.36 + k * 0.24, 0.6, 0.03, 0.16, DARK); // the plot's cooling grille
      // two lattice-free masts on the shoulder: search array on one, signals on the other; a hatch between them
      [1, -1].forEach((sd) => { this.box(solid, -2.05, B + 0.42 + 0.75, sd * 0.5, 0.14, 1.5, 0.14, RAIL); this.box(solid, -2.05, B + 0.5, sd * 0.5, 0.36, 0.16, 0.36, CAP);
        this.box(solid, -2.05, B + 1.85, sd * 0.5, 0.5, 0.07, 0.07, PALE); this.box(solid, -2.05, B + 1.55, sd * 0.5, 0.34, 0.05, 0.05, PALE); this.box(solid, -1.9, B + 1.2, sd * 0.5, 0.05, 0.3, 0.5, sd > 0 ? ARM2 : RAIL); });
      this.box(solid, -2.46, B + 0.2, 0, 0.03, 0.3, 0.3, DARK); this.box(solid, -2.47, B + 0.38, 0, 0.04, 0.04, 0.4, YEL); }
    this.box(solid, -4.1, 3.04, 0, 1.0, 0.08, 1.0, RAIL); this.mountGun(solid, glow, 'cpulse', -4.1, 3.08, 0, 'x', -1, 0.06, GUN);
    this.box(solid, 10.9, RY1 - 0.02, 0, 0.7, 0.08, 0.9, RAIL); this.mountGun(solid, glow, 'cpulse', 10.9, RY1 + 0.0, 0, 'x', 1, 0.05, GUN);
    this.box(solid, -4.95, JY0 - 0.04, 0, 0.9, 0.08, 0.9, RAIL); this.mountGun(solid, glow, 'cpulse', -4.95, JY0 - 0.08, 0, 'x', -1, 0.06, GUN, -1);
    // ---- the stern: two armoured engine pods, one over the other, the core's radiators in the gap between them
    { const px0 = -5.9, px1 = -9.7, pods = [[RY1, 0.38, RW, 1.36, ARM], [-0.38, JY0, JW, -1.29, ARM2]];
      pods.forEach((p, pi) => { const y1 = p[0], y0 = p[1], w = p[2], yc = p[3], col = p[4];
        this.loft(solid, [px0, px0 - 0.5, px1 + 0.4, px1], (i) => (i === 0 ? oc(y1 - 0.2, y0 + 0.2, w - 0.25, 0.3) : i === 3 ? oc(y1 - 0.12, y0 + 0.12, w - 0.12, 0.34) : oc(y1, y0, w, 0.36)), (i, j) => this.shade(col, S8[j] * 0.82), this.shade(CORE, 0.9));
        [1, -1].forEach((sd) => { this.panels(solid, glow, rnd, [px1 + 0.4, y0 + 0.36, sd * w], [1, 0, 0], [0, 1, 0], [0, 0, sd], px0 - 0.5 - px1 - 0.4, y1 - y0 - 0.72, 1.4, 0.6, sd > 0 ? col : this.shade(col, 0.9), o);
          this.box(solid, -8.3, (y0 + y1) / 2, sd * (w + 0.085), 0.4, y1 - y0 - 0.74, 0.03, SKY); });
        this.panels(solid, glow, rnd, [px1 + 0.4, pi ? y0 : y1, -(w - 0.36)], [1, 0, 0], [0, 0, 1], [0, pi ? -1 : 1, 0], px0 - 0.5 - px1 - 0.4, 2 * (w - 0.36), 1.4, 1.0, pi ? this.shade(col, 0.75) : col, o);
        // the pod's transom works: a recessed thrust frame, two engines on it, steering rams, a propellant main between the bells
        this.box(solid, px1 - 0.02, yc, 0, 0.06, y1 - y0 - 0.5, 2 * w - 0.6, DARK); this.box(solid, px1 - 0.1, yc, 0, 0.2, 0.16, 2 * w - 0.5, RAIL); this.box(solid, px1 - 0.1, yc, 0, 0.2, y1 - y0 - 0.4, 0.18, RAIL);
        [1.08, -1.08].forEach((z) => { this.engine(solid, glow, px1 - 0.05, yc, z, 0.7, 0.7, ENG, JET); this.cylX(solid, px1 - 0.05, px1 - 0.28, yc, z, 0.8, 0.8, 18, RAIL, null, null);
          for (let k = 0; k < 4; k++) { const an = k / 4 * 6.2832 + 0.785; this.box(solid, px1 - 0.38, yc + Math.sin(an) * 0.76, z + Math.cos(an) * 0.76, 0.66, 0.06, 0.06, PALE); } });
        [0.5, -0.5].forEach((dy) => this.cylX(solid, px1 - 0.05, px1 - 0.3, yc + dy, 0, 0.09, 0.09, 8, RUST, DARK, DARK)); });
      // between the pods: the drive's radiators, standing out of the core where both pods shade them
      [1, -1].forEach((sd) => { for (let q = 0; q < 14; q++) this.box(solid, -6.3 - q * 0.22, 0, sd * (CW + 0.3), 0.06, 0.6, 0.6, PALE); this.box(solid, -7.7, 0, sd * (CW + 0.04), 3.2, 0.64, 0.06, DARK); });
      this.box(solid, -7.4, RY1 + 0.04, 0, 1.6, 0.08, 1.6, RAIL); this.mountGun(solid, glow, 'cheavy', -7.4, RY1 + 0.08, 0, 'x', -1, 0.095, GUN);
      this.box(solid, -7.4, JY0 - 0.04, 0, 1.6, 0.08, 1.6, RAIL); this.mountGun(solid, glow, 'cheavy', -7.4, JY0 - 0.08, 0, 'x', -1, 0.095, GUN, -1); }
    return { solid, glow };
  }
  buildNest(lift) { // the Collective's Nest: an ore hauler gutted into a hangar. The three ore holds lose their hatch covers and the middle of each side wall: three open flight bays, two squadrons each.
    // Cheap, slow, thin, and nothing at all bears aft
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, rnd = this.rng(2291);
    const STEEL = this.lin('#5e5f5f'), RUST = this.lin('#684838'), PALE = this.lin('#9c9a90'), DARK = this.lin('#1b1c1e'), RAIL = this.lin('#494b4d'), CAP = this.lin('#85867f');
    const GUN = this.lin('#74777a'), ENG = this.lin('#3a3c3f'), JET = this.lin('#eef3ff'), COLD = this.lin('#dfe9ff'), YEL = this.lin('#b9952a'), SKY = this.lin('#6fc3ee'), ORE = this.lin('#5a4a40');
    const o = { riv: 1, course: 1 };
    const oc = (y1, y0, w, c) => [[y1 - c, -w], [y1, -(w - c)], [y1, w - c], [y1 - c, w], [y0 + c, w], [y0, w - c], [y0, -(w - c)], [y0 + c, -w], [y1 - c, -w]], S8 = [1.08, 1.0, 1.08, 0.94, 0.72, 0.58, 0.72, 0.94];
    const poly = (pts, map, n0, n1, cf, ce) => { const a = pts.map((p) => map(p[0], p[1], n0)), b = pts.map((p) => map(p[0], p[1], n1)), n = pts.length;
      for (let i = 1; i < n - 1; i++) { this.tri(solid, a[0], a[i], a[i + 1], this.shade(cf, 0.6)); this.tri(solid, b[0], b[i], b[i + 1], cf); }
      for (let i = 0; i < n; i++) this.quad(solid, a[i], a[(i + 1) % n], b[(i + 1) % n], b[i], ce); };
    const oct = (r) => { const p = []; for (let q = 0; q < 8; q++) p.push([Math.cos(q * 0.7854 + 0.3927) * r, Math.sin(q * 0.7854 + 0.3927) * r]); return p; };
    const KW = 0.9, KT = -0.55, KB = -1.25, WB = 1.5, WT = 1.9, RIM = 0.9, BT = 1.05; // keel hull; hold walls flare from WB at the deck to WT at the rim; bulkhead tops
    const XC = [2.7, 0, -2.7], HH = 1.15, BX = [4.05, 1.35, -1.35, -4.05], OP = 0.8; // hold centres, half length; bulkheads; half width of the launch opening
    // a laser tub: the gun turns in an eight-sided armoured collar that is part of the structure under it
    const tub = (x, y, z, sg) => { poly(oct(0.36), (u, v, n) => [x + u, y + n, z + v], 0, 0.14, CAP, this.shade(CAP, 0.75)); poly(oct(0.27), (u, v, n) => [x + u, y + n, z + v], 0.14, 0.18, RAIL, this.shade(RAIL, 0.8));
      this.mountGun(solid, glow, 'claser', x, y + 0.18, z, 'x', sg, 0.055, GUN); };
    // ---- the keel hull: the hauler's own. Drive train, crew, stores; the holds ride on it
    this.loft(solid, [5.0, -4.25], () => oc(KT, KB, KW, 0.15), (i, j) => this.shade(STEEL, S8[j] * 0.75), this.shade(STEEL, 0.6));
    [1, -1].forEach((sd) => { this.panels(solid, glow, rnd, [-4.25, KB + 0.15, sd * KW], [1, 0, 0], [0, 1, 0], [0, 0, sd], 9.25, KT - KB - 0.3, 0.7, 0.2, sd > 0 ? STEEL : this.shade(STEEL, 0.9), o);
      this.wthr(solid, 3.6, -0.9, sd * (KW + 0.09), sd, 0.1, 2, STEEL); this.wthr(solid, -3.6, -0.9, sd * (KW + 0.09), sd, 0.1, 2, STEEL); });
    this.panels(solid, glow, rnd, [-4.25, KB, -(KW - 0.15)], [1, 0, 0], [0, 0, 1], [0, -1, 0], 9.25, 2 * (KW - 0.15), 0.7, 0.7, this.shade(STEEL, 0.65), o);
    this.registry(solid, 'NEST', -0.75, -1.06, KW + 0.09, 0.3, '#c9c7bd');
    // ---- four bulkheads: the old hold ends, now the only solid walls on the ship. Knees carry them into the keel
    BX.forEach((x, bi) => { this.loft(solid, [x + 0.2, x - 0.2], () => [[BT, -(WT + 0.1)], [BT, WT + 0.1], [KT - 0.05, WB + 0.1], [KT - 0.05, -(WB + 0.1)], [BT, -(WT + 0.1)]], (i, j) => this.shade(STEEL, [1.05, 0.9, 0.55, 0.9][j]), this.shade(STEEL, 0.78));
      [1, -1].forEach((sd) => { this.loft(solid, [x + 0.14, x - 0.14], () => [[KT - 0.04, sd * (WB + 0.08)], [KT - 0.04, sd * KW], [KB + 0.1, sd * KW], [KT - 0.04, sd * (WB + 0.08)]], () => RAIL, this.shade(RAIL, 0.8));
        this.obox(solid, [x, KT, sd * (WB + 0.1)], [1, 0, 0], [0, 0.964, sd * 0.266], [0, -0.266, sd * 0.964], -0.26, 0.26, 0.1, 1.5, 0, 0.07, bi % 2 ? this.shade(STEEL, 1.1) : ORE); // a doubler plate on each bulkhead end, whatever plate was to hand
        this.box(glow, x, BT + 0.03, sd * (WT - 0.05), 0.08, 0.04, 0.08, COLD); });
      });
    // ---- the three holds, gutted. Hatch covers gone, so each bay is open to the sky; the middle of each side wall is cut out, so each bay also launches to both flanks
    XC.forEach((xc, hi) => { this.box(solid, xc, KT - 0.02, 0, 2 * HH + 0.1, 0.1, 2 * WB, this.shade(STEEL, 0.55)); this.box(solid, xc, KT + 0.035, 0, 2 * HH, 0.01, 2 * WB - 0.1, this.shade(ORE, 0.55)); // the deck, still stained with ore
      // the spine corridor: one closed trunk on the centreline, bridge to engine house, through every bulkhead. The bays stay sealed from each other; crew and stores move inside it
      // and reach each half bay through one stores door and two crew doors a side. Its roof carries the fuel main and the posts that hold up the hatch beam
      this.box(solid, xc, KT + 0.33, 0, 2 * HH, 0.62, 0.6, this.shade(STEEL, 0.82)); this.box(solid, xc, KT + 0.66, 0, 2 * HH, 0.05, 0.7, RAIL);
      [HH - 0.05, -(HH - 0.05)].forEach((dx) => this.box(solid, xc + dx, KT + 0.35, 0, 0.1, 0.72, 0.76, RAIL)); // the collar where it passes a bulkhead
      this.cylX(solid, xc + HH, xc - HH, KT + 0.73, 0.2, 0.05, 0.05, 8, RUST, null, null); this.cylX(solid, xc + HH, xc - HH, KT + 0.73, -0.2, 0.04, 0.04, 8, PALE, null, null);
      [0.62, -0.62].forEach((dx) => { this.box(solid, xc + dx, (KT + 0.68 + RIM) / 2, 0, 0.1, RIM - KT - 0.7, 0.1, RAIL); this.box(solid, xc + dx, RIM - 0.08, 0, 0.3, 0.08, 0.3, RAIL); });
      [1, -1].forEach((sd) => { this.box(solid, xc, KT + 0.27, sd * 0.31, 0.56, 0.44, 0.03, DARK); this.box(solid, xc, KT + 0.52, sd * 0.33, 0.66, 0.06, 0.05, YEL); [-0.31, 0.31].forEach((dx) => this.box(solid, xc + dx, KT + 0.27, sd * 0.33, 0.05, 0.5, 0.05, RAIL));
        this.box(solid, xc, KT + 0.05, sd * 0.42, 0.56, 0.014, 0.2, YEL); // the stores door's sill plate
        [-0.8, 0.8].forEach((dx) => { this.box(solid, xc + dx, KT + 0.2, sd * 0.31, 0.14, 0.3, 0.03, DARK); this.box(glow, xc + dx, KT + 0.4, sd * 0.32, 0.14, 0.03, 0.03, COLD); }); });
      [1, -1].forEach((sd) => { const O = [0, KT, sd * WB], B = [0, 0.964, sd * 0.266], N = [0, -0.266, sd * 0.964], L = 1.504, wc = (hi + (sd > 0 ? 0 : 1)) % 2 ? STEEL : this.shade(STEEL, 0.88);
        [[xc - HH, xc - OP], [xc + OP, xc + HH]].forEach((s) => { this.obox(solid, O, [1, 0, 0], B, N, s[0], s[1], 0, L, -0.05, 0.04, wc); this.panels(solid, glow, rnd, [s[0], O[1] + N[1] * 0.04, O[2] + N[2] * 0.04], [1, 0, 0], B, N, s[1] - s[0], L - 0.24, 0.35, 0.42, wc, o); });
        [xc - OP, xc + OP].forEach((x) => this.obox(solid, O, [1, 0, 0], B, N, x - 0.07, x + 0.07, 0, L, -0.08, 0.16, RAIL)); // the cut edges, stiffened with whatever beam fitted
        this.obox(solid, O, [1, 0, 0], B, N, xc - HH, xc + HH, L - 0.24, L, -0.1, 0.14, CAP); // the old hatch coaming, kept as the rim beam
        this.obox(solid, O, [1, 0, 0], B, N, xc - OP, xc + OP, 0, 0.1, -0.06, 0.1, RAIL); this.hazard(solid, [xc - OP, O[1] + B[1] * 0.1 + N[1] * 0.0, O[2] + B[2] * 0.1 - (sd > 0 ? 0.12 : 0)], [1, 0, 0], [0, 0, 1], [0, 1, 0], 2 * OP, 0.12, 14, YEL, DARK);
        this.obox(glow, O, [1, 0, 0], B, N, xc - OP + 0.1, xc + OP - 0.1, L - 0.3, L - 0.27, -0.13, -0.1, COLD);
        // one squadron's station a side: a pad, three cradles, two launch rails out through the cut wall
        this.box(solid, xc, KT + 0.045, sd * 0.78, 1.5, 0.012, 0.95, DARK);
        [-0.5, 0, 0.5].forEach((dx) => { this.box(solid, xc + dx, KT + 0.13, sd * 0.78, 0.07, 0.16, 0.8, RAIL); this.box(solid, xc + dx, KT + 0.225, sd * 0.78, 0.11, 0.03, 0.86, YEL); });
        [-0.25, 0.25].forEach((dx) => this.box(solid, xc + dx, KT + 0.06, sd * 1.02, 0.05, 0.04, 1.1, PALE));
        // the old dump doors under the hold's overhang, welded shut
        [-0.55, 0.55].forEach((dx) => { this.box(solid, xc + dx, KT - 0.085, sd * (KW + WB) / 2, 0.9, 0.03, WB - KW - 0.1, this.shade(STEEL, 0.75)); this.box(solid, xc + dx, KT - 0.105, sd * (KW + WB) / 2, 0.08, 0.02, WB - KW - 0.1, RUST); }); }); });
    // the hatch covers stay on: each hold keeps its roof, two cover leaves dogged down on the coaming, so the bays open to the flanks only and the decks are sheltered from above.
    // Yellow lead-in bars on each cover show a returning pilot which flank and which bay
    XC.forEach((xc, hi) => { this.box(solid, xc, RIM + 0.03, 0, 2 * HH, 0.1, 2 * WT - 0.1, this.shade(STEEL, 0.6));
      [1, -1].forEach((sd) => { this.panels(solid, glow, rnd, [xc - HH + 0.04, RIM + 0.08, sd > 0 ? 0.05 : -(WT - 0.12)], [1, 0, 0], [0, 0, 1], [0, 1, 0], 2 * HH - 0.08, WT - 0.17, 0.75, 0.6, (hi + (sd > 0 ? 0 : 1)) % 2 ? STEEL : this.shade(STEEL, 0.9), o);
        [-0.7, 0, 0.7].forEach((dx) => this.box(solid, xc + dx, RIM + 0.19, sd * (WT - 0.2), 0.16, 0.06, 0.2, RAIL)); // the dogs along the coaming
        [-0.3, 0.3].forEach((dx) => this.box(solid, xc + dx, RIM + 0.175, sd * 1.25, 0.1, 0.02, 0.7, YEL)); this.box(glow, xc, RIM + 0.18, sd * (WT - 0.42), 0.5, 0.03, 0.05, COLD); });
      this.box(solid, xc, RIM + 0.13, 0, 2 * HH - 0.1, 0.1, 0.14, RAIL); }); // the centre beam the two leaves meet on
    // ---- lasers: one at the bow, two a flank on the middle bulkheads' ends. None aft
    [BX[1], BX[2]].forEach((x) => [1, -1].forEach((sd) => { tub(x, BT, sd * 1.55, sd > 0 ? 1 : 1); this.box(solid, x, BT + 0.05, sd * 0.75, 0.1, 0.1, 1.3, RUST); }));
    // ---- the bow: the hauler's blunt prow. The bridge is the forward bulkhead's own top strake, a slit under a brow looking over the prow
    { const FX = [BX[0] + 0.2, 4.9, 5.5], FT = [0.75, 0.75, 0.42], FWT = [1.86, 1.58, 0.95], FWB = [1.5, 1.3, 0.85], FB = KT - 0.05, sh = [1.05, 0.9, 0.55, 0.9];
      // the forecastle: the hold section itself carried forward one short bay and drawn in, same flare, same steel, same strakes. The keel hull runs on under it to a stem
      this.loft(solid, FX, (i) => [[FT[i], -FWT[i]], [FT[i], FWT[i]], [FB, FWB[i]], [FB, -FWB[i]], [FT[i], -FWT[i]]], (i, j) => this.shade(STEEL, sh[j] * (i ? 0.92 : 1)), this.shade(STEEL, 0.7));
      this.loft(solid, [5.0, 5.5], (i) => (i ? oc(KT, KB + 0.18, 0.7, 0.15) : oc(KT, KB, KW, 0.15)), (i, j) => this.shade(STEEL, S8[j] * 0.75), this.shade(STEEL, 0.62));
      // frames: the bulkhead rhythm goes on into the bow, a half frame at the knuckle and a stem frame round the bow face, each with its knee down to the keel
      [[1, 0.07], [2, 0.05]].forEach((q) => { const k = q[0], x = FX[k] - (k === 2 ? 0.06 : 0), g = 0.05;
        this.loft(solid, [x + q[1], x - q[1]], () => [[FT[k] + g, -(FWT[k] + g)], [FT[k] + g, FWT[k] + g], [FB - 0.02, FWB[k] + g], [FB - 0.02, -(FWB[k] + g)], [FT[k] + g, -(FWT[k] + g)]], () => RAIL, this.shade(RAIL, 0.8)); });
      [1, -1].forEach((sd) => { this.loft(solid, [4.97, 4.83], () => [[KT - 0.04, sd * 1.33], [KT - 0.04, sd * KW], [KB + 0.1, sd * KW], [KT - 0.04, sd * 1.33]], () => RAIL, this.shade(RAIL, 0.8));
        // the rim beam of the holds runs on along the forecastle edge to the stem; a strake below it
        [[0, 1], [1, 2]].forEach((q) => { const a = q[0], b = q[1], P = (k, dy, dz) => [FX[k], FT[k] + dy, sd * (FWT[k] + dz)];
          this.quad(solid, P(a, 0.06, 0.06), P(b, 0.06, 0.06), P(b, -0.16, 0.02), P(a, -0.16, 0.02), CAP); this.quad(solid, P(a, 0.06, 0.06), P(b, 0.06, 0.06), P(b, 0.06, -0.14), P(a, 0.06, -0.14), this.shade(CAP, 1.08));
          const M = (k, t) => [FX[k], FB + (FT[k] - FB) * t, sd * (FWB[k] + (FWT[k] - FWB[k]) * t + 0.03)];
          this.quad(solid, M(a, 0.4), M(b, 0.4), M(b, 0.32), M(a, 0.32), RAIL); });
        this.vthr(solid, 4.55, 0.75, sd * 1.25, 1, 0.1, STEEL); this.vthr(solid, 4.4, KB, sd * 0.5, -1, 0.1, STEEL); this.wthr(solid, 4.55, -0.9, sd * (KW + 0.09), sd, 0.1, 2, STEEL); });
      this.panels(solid, glow, rnd, [FX[0] + 0.02, 0.75, -1.45], [1, 0, 0], [0, 0, 1], [0, 1, 0], 0.6, 2.9, 0.3, 0.72, this.shade(STEEL, 0.95), o);
      // the bow laser: its tub is the head of a raised power trunk that runs back into the bridge bulkhead
      this.box(solid, 4.6, 0.8, 0, 0.74, 0.1, 0.66, RAIL); this.box(solid, 4.34, 0.83, 0, 0.2, 0.16, 0.9, CAP); tub(4.72, 0.85, 0, 1);
      // the bow face: navigation array in a frame over the braking bell, scorch plate round the bell
      const ay = (FT[2] + FB) / 2 + 0.06; this.box(solid, 5.51, ay, 0, 0.03, 0.62, 1.4, DARK); [-0.48, -0.16, 0.16, 0.48].forEach((z) => [0.14, -0.14].forEach((dy) => this.box(solid, 5.53, ay + dy, z, 0.02, 0.22, 0.26, this.shade(PALE, 0.55))));
      [0.33, -0.33].forEach((dy) => this.box(solid, 5.53, ay + dy, 0, 0.06, 0.05, 1.5, CAP)); [0.73, -0.73].forEach((z) => this.box(solid, 5.53, ay, z, 0.06, 0.7, 0.05, CAP));
      this.box(solid, 5.51, -0.86, 0, 0.03, 0.5, 1.1, this.shade(STEEL, 0.45)); this.bthr(solid, 5.52 + 0.6 * 0.26, -0.86, 0, 1, 0.26, 1, CAP); }
    this.box(solid, BX[0] + 0.21, BT - 0.14, 0, 0.03, 0.1, 2.4, DARK); this.box(glow, BX[0] + 0.23, BT - 0.14, 0, 0.01, 0.022, 2.2, COLD); this.box(solid, BX[0] + 0.27, BT - 0.05, 0, 0.16, 0.06, 2.7, CAP);
    // ---- the stern, a working face. Top to bottom: the last bulkhead's after face is the ship's approach wall (flight control slit under a brow, stiffeners, landing lights, the mast stepped on it);
    // the fighters' fuel rides in two drums on the engine house roof behind a blast screen; the engine house ends in a framed transom, each engine on its own thrust block with steering rams
    { const x0 = BX[3] - 0.2, x1 = -5.6, ht = 0.05, hw = 1.2, xf = x0 - 0.01;
      this.loft(solid, [x0, x1], () => oc(ht, KB, hw, 0.2), (i, j) => this.shade(STEEL, S8[j] * 0.72), this.shade(ENG, 0.9));
      [-4.55, -5.25].forEach((x) => this.loft(solid, [x + 0.06, x - 0.06], () => oc(ht + 0.05, KB - 0.05, hw + 0.05, 0.22), () => RAIL, this.shade(RAIL, 0.8))); // ring frames
      [1, -1].forEach((sd) => { this.panels(solid, glow, rnd, [x1, KB + 0.2, sd * hw], [1, 0, 0], [0, 1, 0], [0, 0, sd], x0 - x1, ht - KB - 0.4, 0.6, 0.45, sd > 0 ? STEEL : this.shade(STEEL, 0.9), o);
        this.box(solid, -4.9, -0.55, sd * (hw + 0.1), 0.56, 0.7, 0.04, DARK); for (let q = 0; q < 4; q++) this.box(solid, -5.11 + q * 0.14, -0.55, sd * (hw + 0.17), 0.04, 0.64, 0.16, PALE); // drive radiators between the ring frames
        this.box(solid, -4.9, -0.16, sd * (hw + 0.14), 0.6, 0.06, 0.1, RAIL); this.box(solid, -4.9, -0.94, sd * (hw + 0.14), 0.6, 0.06, 0.1, RAIL);
        this.wthr(solid, -5.42, -0.6, sd * (hw + 0.09), sd, 0.1, 2, STEEL); this.vthr(solid, -5.4, KB, sd * 0.6, -1, 0.1, STEEL); this.vthr(solid, -5.4, ht, sd * 0.98, 1, 0.09, STEEL);
        // the approach wall: stiffeners up the bulkhead's after face, knees down onto the engine house roof
        [0.42, 1.0, 1.5].forEach((z) => { this.box(solid, xf - 0.05, (BT + ht) / 2 - 0.12, sd * z, 0.1, BT - ht - 0.26, 0.09, RAIL);
          this.loft(solid, [xf, xf - 0.5], (i) => (i ? [[ht + 0.02, sd * z - 0.04], [ht + 0.02, sd * z + 0.04], [ht, sd * z + 0.04], [ht, sd * z - 0.04], [ht + 0.02, sd * z - 0.04]] : [[ht + 0.4, sd * z - 0.04], [ht + 0.4, sd * z + 0.04], [ht, sd * z + 0.04], [ht, sd * z - 0.04], [ht + 0.4, sd * z - 0.04]]), () => RAIL, this.shade(RAIL, 0.8)); });
        this.box(solid, xf - 0.03, 0.4, sd * 1.25, 0.04, 0.34, 0.4, DARK); for (let q = 0; q < 3; q++) this.box(glow, xf - 0.06, 0.3 + q * 0.1, sd * 1.25, 0.02, 0.04, 0.26, COLD); }); // landing light bars, one bank a side
      this.box(solid, xf - 0.05, 0.56, 0, 0.1, 0.09, 3.3, RAIL); // the girder that ties the stiffeners
      // flight control: the bulkhead's top strake, a slit under a brow looking aft down the approach
      this.box(solid, xf - 0.06, BT - 0.16, 0, 0.14, 0.3, 2.3, CAP); this.box(solid, xf - 0.14, BT - 0.14, 0, 0.03, 0.1, 2.0, DARK); this.box(glow, xf - 0.16, BT - 0.14, 0, 0.01, 0.022, 1.8, COLD); this.box(solid, xf - 0.16, BT - 0.04, 0, 0.2, 0.06, 2.4, CAP);
      // the corridor's after lock, where crew step out onto the engine house roof to work the fuel
      this.box(solid, xf - 0.1, ht + 0.22, 0, 0.2, 0.44, 0.24, STEEL); this.box(solid, xf - 0.21, ht + 0.2, 0, 0.02, 0.32, 0.14, DARK); this.box(glow, xf - 0.215, ht + 0.4, 0, 0.01, 0.03, 0.14, COLD);
      // fuel: two drums in saddles, a walkway between, a blast screen between them and the exhaust, a main forward into the corridor
      [-0.72, 0.72].forEach((z, k) => { this.cylX(solid, -4.6, x1 + 0.3, ht + 0.3, z, 0.27, 0.27, 12, PALE, CAP, CAP); [-4.75, -5.15].forEach((x) => { this.cylX(solid, x + 0.04, x - 0.04, ht + 0.3, z, 0.29, 0.29, 12, RAIL, RAIL, RAIL); this.box(solid, x, ht + 0.06, z, 0.12, 0.12, 0.6, RAIL); });
        this.box(solid, -4.48, ht + 0.3, z, 0.24, 0.08, 0.08, RUST); this.box(solid, -4.38, ht + 0.3, z * 0.5, 0.08, 0.08, Math.abs(z), RUST); });
      this.box(solid, -4.38, ht + 0.3, 0, 0.08, 0.08, 0.5, RUST);
      this.box(solid, -4.95, ht + 0.02, 0, 1.0, 0.04, 0.5, RAIL); this.hazard(solid, [-5.45, ht + 0.042, -0.25], [1, 0, 0], [0, 0, 1], [0, 1, 0], 1.0, 0.06, 10, YEL, DARK); this.hazard(solid, [-5.45, ht + 0.042, 0.19], [1, 0, 0], [0, 0, 1], [0, 1, 0], 1.0, 0.06, 10, YEL, DARK);
      this.box(solid, x1 + 0.12, ht + 0.13, 0, 0.07, 0.26, 2.2, CAP); [-1.05, -0.36, 0.36, 1.05].forEach((z) => this.box(solid, x1 + 0.2, ht + 0.1, z, 0.12, 0.2, 0.08, RAIL)); // blast screen and its stays
      // the transom: a framed plate; each engine on a thrust block, in a collar, held by four steering rams; inspection hatch between them
      [ht - 0.07, KB + 0.07].forEach((y) => this.box(solid, x1 - 0.06, y, 0, 0.16, 0.14, 2 * hw - 0.4, CAP)); [1, -1].forEach((sd) => this.box(solid, x1 - 0.06, (ht + KB) / 2, sd * (hw - 0.07), 0.16, ht - KB - 0.4, 0.14, CAP));
      this.box(solid, x1 - 0.04, -0.6, 0, 0.1, ht - KB - 0.3, 0.16, RAIL); this.box(solid, x1 - 0.07, -0.6, 0, 0.04, 0.34, 0.1, DARK); this.hazard(solid, [x1 - 0.095, -0.82, -0.08], [0, 0, 1], [0, 1, 0], [-1, 0, 0], 0.16, 0.05, 4, YEL, DARK);
      [0.58, -0.58].forEach((z) => { this.box(solid, x1 - 0.1, -0.6, z, 0.2, 0.62, 0.62, RAIL); this.engine(solid, glow, x1 - 0.2, -0.6, z, 0.44, 0.5, ENG, JET); this.cylX(solid, x1 - 0.2, x1 - 0.36, -0.6, z, 0.52, 0.52, 14, CAP, null, null);
        [[1, 1], [1, -1], [-1, 1], [-1, -1]].forEach((q) => { this.box(solid, x1 - 0.22, -0.6 + q[0] * 0.4, z + q[1] * 0.4, 0.34, 0.07, 0.07, PALE); this.box(solid, x1 - 0.08, -0.6 + q[0] * 0.4, z + q[1] * 0.4, 0.12, 0.13, 0.13, RAIL); });
        this.box(solid, x1 - 0.12, -0.1, z, 0.08, 0.3, 0.08, RUST); }); }
    // the flight mast: stepped on the last bulkhead's top, a foot plate and four knees, approach lights for craft coming home
    this.box(solid, BX[3], BT + 0.04, 0, 0.36, 0.08, 0.5, CAP); this.box(solid, BX[3], BT + 0.78, 0, 0.1, 1.44, 0.1, RAIL);
    [[1, 0], [-1, 0], [0, 1], [0, -1]].forEach((q) => this.loft(solid, [BX[3] + q[0] * 0.05 + 0.03, BX[3] + q[0] * 0.05 - 0.03], (i) => { const z0 = q[1] * 0.05; return q[1] ? [[BT + 0.5, z0], [BT + 0.08, z0 + q[1] * 0.2], [BT + 0.08, z0], [BT + 0.5, z0]] : [[BT + 0.5, -0.03], [BT + 0.5, 0.03], [BT + 0.08, 0.03], [BT + 0.08, -0.03], [BT + 0.5, -0.03]]; }, () => RAIL, this.shade(RAIL, 0.8)));
    this.box(solid, BX[3], BT + 1.45, 0, 0.06, 0.06, 0.9, PALE); this.box(solid, BX[3], BT + 1.15, 0, 0.06, 0.06, 0.6, PALE);
    [-0.4, -0.2, 0, 0.2, 0.4].forEach((z) => this.box(glow, BX[3] - 0.04, BT + 1.45, z, 0.02, 0.05, 0.06, COLD));
    return { solid, glow };
  }
  buildDodger(lift) { // the Collective's Dodger: an ore-yard pusher tug with a flak ring. It used to shove haulers about a loading yard: a push bow, far more drive than its size needs,
    // one drive and nothing spare. The Collective hung a ring of laser tubs round its waist so every side is covered, and sent it out to keep drones off the haulers
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, rnd = this.rng(4417);
    const STEEL = this.lin('#5e5f5f'), RUST = this.lin('#684838'), PALE = this.lin('#9c9a90'), DARK = this.lin('#1b1c1e'), RAIL = this.lin('#494b4d'), CAP = this.lin('#85867f');
    const GUN = this.lin('#74777a'), ENG = this.lin('#3a3c3f'), JET = this.lin('#eef3ff'), COLD = this.lin('#dfe9ff'), YEL = this.lin('#b9952a'), ORE = this.lin('#5a4a40');
    const o = { riv: 1, course: 1 };
    const oc = (y1, y0, w, c) => [[y1 - c, -w], [y1, -(w - c)], [y1, w - c], [y1 - c, w], [y0 + c, w], [y0, w - c], [y0, -(w - c)], [y0 + c, -w], [y1 - c, -w]], S8 = [1.08, 1.0, 1.08, 0.94, 0.72, 0.58, 0.72, 0.94];
    const poly = (pts, map, n0, n1, cf, ce) => { const a = pts.map((p) => map(p[0], p[1], n0)), b = pts.map((p) => map(p[0], p[1], n1)), n = pts.length;
      for (let i = 1; i < n - 1; i++) { this.tri(solid, a[0], a[i], a[i + 1], this.shade(cf, 0.6)); this.tri(solid, b[0], b[i], b[i + 1], cf); }
      for (let i = 0; i < n; i++) this.quad(solid, a[i], a[(i + 1) % n], b[(i + 1) % n], b[i], ce); };
    const oct = (r) => { const p = []; for (let q = 0; q < 8; q++) p.push([Math.cos(q * 0.7854 + 0.3927) * r, Math.sin(q * 0.7854 + 0.3927) * r]); return p; };
    // a laser tub: the gun turns in an eight-sided armoured collar that grows out of the structure under it. up = -1 hangs it underneath
    const tub = (x, y, z, sg, up, h) => { poly(oct(0.34), (u, v, n) => [x + u, y + up * n, z + v], 0, h, CAP, this.shade(CAP, 0.75)); poly(oct(0.26), (u, v, n) => [x + u, y + up * n, z + v], h, h + 0.05, RAIL, this.shade(RAIL, 0.8));
      this.mountGun(solid, glow, 'claser', x, y + up * (h + 0.05), z, 'x', sg, 0.055, GUN, up); };
    const XR = 0.4, RF = 1.6, RW = 0.5, RH = 0.16; // the ring: centre, flat radius, rim width, half thickness
    // ---- the hull: a short eight-sided trunk; a slim neck aft of it carries the propellant drums; the drive block is bigger than the hull it pushes
    this.loft(solid, [1.9, -1.3], () => oc(0.4, -0.4, 0.5, 0.12), (i, j) => this.shade(STEEL, S8[j] * 0.8), this.shade(STEEL, 0.6));
    [1, -1].forEach((sd) => this.panels(solid, glow, rnd, [-1.3, -0.28, sd * 0.5], [1, 0, 0], [0, 1, 0], [0, 0, sd], 3.2, 0.56, 0.55, 0.28, sd > 0 ? STEEL : this.shade(STEEL, 0.9), o));
    this.panels(solid, glow, rnd, [-1.3, 0.4, -0.38], [1, 0, 0], [0, 0, 1], [0, 1, 0], 3.2, 0.76, 0.55, 0.38, this.shade(STEEL, 1.02), o);
    this.loft(solid, [-1.3, -1.95], () => oc(0.22, -0.22, 0.3, 0.08), (i, j) => this.shade(RAIL, S8[j]), this.shade(RAIL, 0.8));
    [[1, 1], [1, -1], [-1, 1], [-1, -1]].forEach((q) => { const y = q[0] * 0.4, z = q[1] * 0.42; this.cylX(solid, -1.3, -1.95, y, z, 0.25, 0.25, 12, q[0] > 0 ? PALE : this.shade(PALE, 0.75), CAP, CAP);
      [-1.46, -1.79].forEach((x) => this.cylX(solid, x + 0.035, x - 0.035, y, z, 0.27, 0.27, 12, RAIL, RAIL, RAIL)); });
    [-1.46, -1.79].forEach((x) => { this.box(solid, x, 0, 0, 0.07, 0.3, 1.2, RAIL); this.box(solid, x, 0, 0, 0.07, 1.16, 0.3, RAIL); }); // the cross frames the drums are strapped to
    this.box(solid, -1.62, 0.4, 0, 0.5, 0.06, 0.1, RUST); // filling main along the top
    // ---- the push bow: the tug's working face. A wide flat pusher plate, two push knees faced with worn pads, the braking bell between them
    this.loft(solid, [2.72, 2.35, 1.9], (i) => (i === 2 ? oc(0.4, -0.4, 0.5, 0.12) : oc(0.46, -0.5, 0.92, 0.14)), (i, j) => this.shade(STEEL, S8[j] * 0.86), this.shade(STEEL, 0.55));
    [1, -1].forEach((sd) => { this.box(solid, 2.79, -0.02, sd * 0.56, 0.14, 0.86, 0.3, RAIL); this.box(solid, 2.87, -0.02, sd * 0.56, 0.04, 0.78, 0.24, ORE); [0.25, 0, -0.25].forEach((dy) => this.box(solid, 2.895, -0.02 + dy, sd * 0.56, 0.012, 0.03, 0.26, DARK));
      this.hazard(solid, [2.735, -0.4, sd * 0.74], [0, 1, 0], [0, 0, sd], [1, 0, 0], 0.76, 0.1, 8, YEL, DARK);
      this.wthr(solid, 2.52, -0.02, sd * 0.92, sd, 0.1, 2, STEEL); this.vthr(solid, 2.5, 0.46, sd * 0.62, 1, 0.09, STEEL); this.vthr(solid, 2.5, -0.5, sd * 0.62, -1, 0.09, STEEL); });
    this.box(solid, 2.73, -0.02, 0, 0.03, 0.5, 0.56, this.shade(STEEL, 0.45)); this.bthr(solid, 2.74 + 0.6 * 0.22, -0.02, 0, 1, 0.22, 1, CAP);
    // the wheelhouse: the bow block's own after roof raised one strake, a slit under a brow on three sides. A tug master has to see the load he is pushing
    this.wedge(solid, 2.38, 1.78, 0.44, 0.68, 0.46, { f: 0.12, r: 0.3, s: 0.06 }, this.shade(STEEL, 0.95));
    this.box(solid, 2.3, 0.6, 0, 0.03, 0.07, 0.7, DARK); this.box(glow, 2.32, 0.6, 0, 0.01, 0.02, 0.6, COLD);
    [1, -1].forEach((sd) => { this.box(solid, 2.12, 0.6, sd * 0.425, 0.3, 0.07, 0.03, DARK); this.box(glow, 2.12, 0.6, sd * 0.445, 0.24, 0.02, 0.01, COLD); });
    this.box(solid, 2.1, 0.69, 0, 0.34, 0.04, 0.82, CAP);
    // ---- the flak ring: the tug's old line-handling deck, an eight-sided ring girder round the waist, wider than anything else on the ship so its guns see past the hull.
    // It runs through the hull fore and aft; spokes carry it at the beams and the quarters
    for (let k = 0; k < 8; k++) { const a = k * 0.7854, R = [Math.cos(a), 0, Math.sin(a)], T = [-Math.sin(a), 0, Math.cos(a)], h = RF * 0.4142, c = k % 2 ? STEEL : this.shade(STEEL, 0.88);
      this.obox(solid, [XR, 0, 0], T, R, [0, 1, 0], -h, h, RF - RW, RF, -RH, RH, c);
      this.obox(solid, [XR, 0, 0], T, R, [0, 1, 0], -h, h, RF - 0.08, RF + 0.04, -RH - 0.04, RH + 0.04, CAP); // the rim beam
      this.obox(solid, [XR, 0, 0], T, R, [0, 1, 0], -h + 0.05, h - 0.05, RF - RW - 0.03, RF - RW + 0.05, -RH - 0.03, RH + 0.03, RAIL); // the inner chord
      [-h, h].forEach((t) => this.obox(solid, [XR, 0, 0], T, R, [0, 1, 0], t - 0.05, t + 0.05, RF - RW - 0.02, RF + 0.05, -RH - 0.05, RH + 0.05, RAIL)); // a joint plate at each corner
      if (k % 2 === 1) { this.obox(solid, [XR, 0, 0], R, T, [0, 1, 0], 0.45, RF - RW + 0.02, -0.09, 0.09, -0.11, 0.11, RAIL); this.obox(solid, [XR, 0, 0], R, T, [0, 1, 0], 0.5, RF - RW, 0.11, 0.15, -0.03, 0.03, RUST); } } // quarter spokes, each with its power lead
    [1, -1].forEach((sd) => { this.box(solid, XR, 0, sd * 0.8, 0.5, 0.26, 0.64, this.shade(STEEL, 0.8)); this.box(solid, XR, 0.14, sd * 0.8, 0.3, 0.04, 0.6, RAIL);
      [1, -1].forEach((up) => { this.loft(solid, [XR + 0.04, XR - 0.04], () => [[up * 0.4, sd * 0.5], [up * 0.13, sd * 1.05], [up * 0.13, sd * 0.5], [up * 0.4, sd * 0.5]], () => RAIL, this.shade(RAIL, 0.8)); // knees, hull to beam spoke
        tub(XR, up * RH, sd * (RF - 0.26), 1, up, 0.26); });
      tub(XR + 0.948, RH, sd * 0.948, 1, 1, 0.26); }); // the two bow-quarter guns on the ring's top
    // ---- the other three lasers: under the push bow, and above and below the drive block. Nine in all
    tub(2.28, -0.5, 0, 1, -1, 0.1);
    // the flak director: one ranging bar on a pedestal at the ring's centre
    this.box(solid, XR, 0.47, 0, 0.34, 0.14, 0.34, CAP); this.box(solid, XR, 0.6, 0, 0.14, 0.12, 0.14, RAIL); this.box(solid, XR, 0.68, 0, 0.1, 0.08, 0.84, RAIL); [0.42, -0.42].forEach((z) => this.box(solid, XR, 0.68, z, 0.16, 0.13, 0.13, CAP));
    // ---- the drive block: a yard tug's drive, built to shove a loaded hauler. One engine. Radiators on both flanks, a thrust frame, steering rams
    { const x0 = -1.95, x1 = -2.9, hw = 0.85, hy = 0.7;
      this.loft(solid, [x0, x1], () => oc(hy, -hy, hw, 0.2), (i, j) => this.shade(STEEL, S8[j] * 0.74), this.shade(ENG, 0.9));
      this.loft(solid, [x0 + 0.05, x0 - 0.07], () => oc(hy + 0.05, -hy - 0.05, hw + 0.05, 0.22), () => RAIL, this.shade(RAIL, 0.8)); this.loft(solid, [x1 + 0.07, x1 - 0.05], () => oc(hy + 0.05, -hy - 0.05, hw + 0.05, 0.22), () => CAP, this.shade(RAIL, 0.9));
      [1, -1].forEach((sd) => { this.box(solid, -2.42, 0, sd * (hw + 0.1), 0.66, 0.84, 0.04, DARK); for (let q = 0; q < 5; q++) this.box(solid, -2.68 + q * 0.13, 0, sd * (hw + 0.2), 0.04, 0.78, 0.22, PALE);
        [0.46, -0.46].forEach((y) => this.box(solid, -2.42, y, sd * (hw + 0.16), 0.7, 0.06, 0.14, RAIL));
        this.vthr(solid, -2.72, hy, sd * 0.5, 1, 0.09, STEEL); this.vthr(solid, -2.72, -hy, sd * 0.5, -1, 0.09, STEEL); this.wthr(solid, -2.05, 0.5, sd * (hw + 0.05), sd, 0.07, 1, STEEL); });
      this.panels(solid, glow, rnd, [x1 + 0.1, hy, -(hw - 0.2)], [1, 0, 0], [0, 0, 1], [0, 1, 0], x0 - x1 - 0.2, 2 * (hw - 0.2), 0.45, 0.65, this.shade(STEEL, 0.95), o);
      tub(-2.3, hy, 0, -1, 1, 0.1); tub(-2.3, -hy, 0, -1, -1, 0.1);
      this.box(solid, x1 - 0.06, 0, 0, 0.12, 0.2, 2 * hw - 0.3, RAIL); this.box(solid, x1 - 0.06, 0, 0, 0.12, 2 * hy - 0.3, 0.2, RAIL); // thrust frame
      this.engine(solid, glow, x1 - 0.1, 0, 0, 0.6, 0.6, ENG, JET); this.cylX(solid, x1 - 0.1, x1 - 0.28, 0, 0, 0.68, 0.68, 16, CAP, null, null);
      [[1, 1], [1, -1], [-1, 1], [-1, -1]].forEach((q) => { this.box(solid, x1 - 0.2, q[0] * 0.5, q[1] * 0.5, 0.36, 0.08, 0.08, PALE); this.box(solid, x1 - 0.05, q[0] * 0.5, q[1] * 0.5, 0.12, 0.16, 0.16, RAIL); }); }
    return { solid, glow };
  }
  buildWasp(lift) { // the Collective's Wasp: the first hull the Collective drew for war. A drone hunter and scout: fastest and most agile hull there is, long lasers, best sensors, no armour to speak of.
    // A slim blade so it shows the enemy as little as possible; its guns run down both flanks because it fights by running past; thrusters everywhere, the biggest out on spars because a long lever turns it fastest
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, rnd = this.rng(7723);
    const ARM = this.lin('#a3a5a4'), ARM2 = this.lin('#8b8e90'), CORE = this.lin('#2f3236'), CORE2 = this.lin('#3d4146'), SKY = this.lin('#5aa9d6'), RUST = this.lin('#8a5a3c');
    const DARK = this.lin('#16181b'), RAIL = this.lin('#494b4d'), PALE = this.lin('#9c9a90'), GUN = this.lin('#74777a'), ENG = this.lin('#3a3c3f'), JET = this.lin('#eef3ff'), COLD = this.lin('#dfe9ff'), YEL = this.lin('#b9952a');
    const o = { riv: 1, course: 1 };
    const oc = (y1, y0, w, c) => [[y1 - c, -w], [y1, -(w - c)], [y1, w - c], [y1 - c, w], [y0 + c, w], [y0, w - c], [y0, -(w - c)], [y0 + c, -w], [y1 - c, -w]], S8 = [1.08, 1.0, 1.08, 0.94, 0.72, 0.58, 0.72, 0.94];
    const poly = (pts, map, n0, n1, cf, ce) => { const a = pts.map((p) => map(p[0], p[1], n0)), b = pts.map((p) => map(p[0], p[1], n1)), n = pts.length;
      for (let i = 1; i < n - 1; i++) { this.tri(solid, a[0], a[i], a[i + 1], this.shade(cf, 0.6)); this.tri(solid, b[0], b[i], b[i + 1], cf); }
      for (let i = 0; i < n; i++) this.quad(solid, a[i], a[(i + 1) % n], b[(i + 1) % n], b[i], ce); };
    const oct = (r) => { const p = []; for (let q = 0; q < 8; q++) p.push([Math.cos(q * 0.7854 + 0.3927) * r, Math.sin(q * 0.7854 + 0.3927) * r]); return p; };
    const tub = (x, y, z, sg, up, h) => { poly(oct(0.2), (u, v, n) => [x + u, y + up * n, z + v], -0.06, h, ARM2, this.shade(ARM2, 0.75)); poly(oct(0.15), (u, v, n) => [x + u, y + up * n, z + v], h, h + 0.04, RAIL, this.shade(RAIL, 0.8));
      this.mountGun(solid, glow, 'claser', x, y + up * (h + 0.04), z, 'x', sg, 0.05, GUN, up); };
    // manoeuvring jets never sit on bare plate: each stands on a boss of the armour that reaches back into the hull, so nothing floats and no plate buries it
    const sjet = (x, y, zf, sd, k, n) => { const w = (n * 1.24 + 0.9) * k; this.box(solid, x, y, zf + sd * 0.03, w, 2.3 * k, 0.14, ARM2); this.wthr(solid, x, y, zf + sd * 0.1, sd, k, n, ARM2); };
    const vjet = (x, y, z, up, k) => { this.box(solid, x, y + up * 0.03, z, 2.8 * k, 0.14, 1.6 * k, ARM2); this.vthr(solid, x, y + up * 0.1, z, up, k, ARM2); };
    const HW = 0.3, HY = 0.5, XA = 0.9, XB = -0.9; // the parallel middle body
    // ---- the hull: one blade, taller than it is wide. Sensor nose, armoured shoulders, a dark core amidships where the gun trench is cut, armoured haunch, drive
    const XS = [2.35, 1.7, XA, XB, -1.5], SEC = [oc(0.1, -0.1, 0.07, 0.03), oc(0.3, -0.3, 0.2, 0.08), oc(HY, -HY, HW, 0.1), oc(HY, -HY, HW, 0.1), oc(0.62, -0.62, 0.38, 0.1)], SC = [DARK, ARM, CORE, ARM2];
    this.loft(solid, XS, (i) => SEC[i], (i, j) => this.shade(i === 1 && (j === 3 || j === 7) ? CORE : SC[Math.min(i, 3)], S8[j] * (i === 2 ? 1 : 0.92)), this.shade(DARK, 1));
    // the nose is the search and tracking array: tiles let into the four slanted faces, ring frames at both ends of it
    [[1.7, 0.3, 0.2, RAIL], [2.02, 0.2, 0.135, RAIL]].forEach((q) => this.loft(solid, [q[0] + 0.03, q[0] - 0.03], () => oc(q[1] + 0.03, -q[1] - 0.03, q[2] + 0.03, 0.09), () => q[3], this.shade(q[3], 0.8)));
    [1, -1].forEach((sd) => [1.8, 1.92, 2.12, 2.22].forEach((x) => { const t = (2.35 - x) / 0.65, w = 0.07 + 0.13 * t, hh = 0.1 + 0.2 * t; this.box(solid, x, 0, sd * (w + 0.004), 0.08, hh * 1.1, 0.012, this.shade(PALE, 0.5)); }));
    // ---- the gun trench: the armour is two strakes hung on the core, and the trench between them is the battery. Three long lasers a flank, each on a collar on the core wall,
    // fed by one power bus. The trench is open at both ends so every gun trains from bow quarter to stern quarter
    [1, -1].forEach((sd) => { [0.33, -0.33].forEach((y, k) => { this.box(solid, 0, y, sd * (HW + 0.02), XA - XB - 0.04, 0.3, 0.1, k ? ARM2 : ARM);
        this.panels(solid, glow, rnd, [XB + 0.04, y - 0.13, sd * (HW + 0.07)], [1, 0, 0], [0, 1, 0], [0, 0, sd], XA - XB - 0.08, 0.26, 0.45, 0.26, k ? ARM2 : ARM, o);
        this.box(solid, 0, y - Math.sign(y) * 0.165, sd * (HW + 0.045), XA - XB - 0.04, 0.04, 0.13, RAIL); // the trench lip
        this.box(solid, -0.78, y, sd * (HW + 0.165), 0.08, 0.26, 0.012, SKY);
        sjet(0.66, y, sd * (HW + 0.07), sd, 0.075, 2); sjet(-0.5, y, sd * (HW + 0.07), sd, 0.075, 1); }); // turning jets on both strakes, bow pair doubled
      this.box(solid, 0, 0.1, sd * (HW + 0.01), XA - XB - 0.2, 0.03, 0.05, RUST);
      [0.3, -0.12, -0.54].forEach((x) => { poly(oct(0.13), (u, v, n) => [x + u, v, sd * (HW - 0.02 + n)], 0, 0.06, RAIL, this.shade(RAIL, 0.8)); this.mountGun(solid, glow, 'wclaser', x, 0, sd * (HW + 0.04), 'z', sd, 0.05, GUN); });
      [0.09, -0.33].forEach((x) => this.box(solid, x, 0, sd * (HW + 0.01), 0.05, 0.28, 0.1, CORE2)); }); // frames between the guns
    [1, -1].forEach((up) => this.panels(solid, glow, rnd, [XB + 0.04, up * HY, -(HW - 0.1)], [1, 0, 0], [0, 0, 1], [0, up, 0], XA - XB - 0.08, 2 * (HW - 0.1), 0.45, 0.2, up > 0 ? ARM : ARM2, o));
    vjet(-0.05, HY, 0, 1, 0.085); vjet(0.72, -HY, 0, -1, 0.085); vjet(-0.62, -HY, 0, -1, 0.085);
    // ---- the shoulder: the same hung armour as amidships, drawn in toward the nose. Two cheek plates a flank stand off the dark core, and the trench line runs on between them
    // as a seam that carries the array's feed forward to the nose ring. A frame closes the strakes' forward ends
    this.loft(solid, [XA + 0.05, XA - 0.03], () => oc(HY + 0.035, -HY - 0.035, HW + 0.165, 0.12), () => RAIL, this.shade(RAIL, 0.8));
    [1, -1].forEach((sd) => { const xa = XA + 0.05, xb = 1.66, zf = (x) => 0.3 - 0.1 * (XA - x) / (XA - 1.7), hf = (x) => 0.4 - 0.18 * (XA - x) / (XA - 1.7), T = 0.04;
      [1, -1].forEach((up) => { const P = (x, f, t) => [x, up * (0.05 + (hf(x) - 0.05) * f), sd * (zf(x) + t)], q = [P(xa, 0, T), P(xb, 0, T), P(xb, 1, T), P(xa, 1, T)], b = [P(xa, 0, -0.01), P(xb, 0, -0.01), P(xb, 1, -0.01), P(xa, 1, -0.01)], c = up > 0 ? ARM : ARM2;
        this.quad(solid, q[0], q[1], q[2], q[3], c); for (let k = 0; k < 4; k++) this.quad(solid, q[k], q[(k + 1) % 4], b[(k + 1) % 4], b[k], this.shade(c, 0.72));
        const xm = 1.3, m0 = P(xm, 0, T + 0.004), m1 = P(xm, 1, T + 0.004), n0 = P(xm - 0.025, 0, T + 0.004), n1 = P(xm - 0.025, 1, T + 0.004); this.quad(solid, m0, m1, n1, n0, this.shade(c, 0.55)); // the plate joint
        [1.0, 1.2, 1.4, 1.58].forEach((x) => [0.2, 0.8].forEach((f) => { const p = P(x, f, T + 0.006); this.box(solid, p[0], p[1], p[2], 0.022, 0.022, 0.008, this.shade(c, 0.6)); })); }); // bolts
      const g0 = [xa, 0.02, sd * (zf(xa) + 0.012)], g1 = [xb, 0.02, sd * (zf(xb) + 0.012)]; this.quad(solid, [g0[0], 0.035, g0[2]], [g1[0], 0.035, g1[2]], [g1[0], 0.0, g1[2]], [g0[0], 0.0, g0[2]], RUST); });
    // ---- the helm: a faired ridge that grows out of the shoulder's top armour and runs back into the bow gun's ring. One slit band wraps its raked front and both sides under a brow lip.
    // It stands right forward, ahead of every gun: nothing between the pilot and where the ship is going
    this.wedge(solid, 1.66, 0.84, 0.26, 0.61, 0.155, { f: 0.36, r: 0.02, s: 0.035 }, ARM);
    this.wedge(solid, 1.72, 1.5, 0.24, 0.36, 0.2, { f: 0.1, r: 0.0, s: 0.03 }, ARM2); // the armoured foot at its nose
    this.box(solid, 1.405, 0.51, 0, 0.03, 0.05, 0.252, DARK); this.box(glow, 1.423, 0.51, 0, 0.008, 0.018, 0.21, COLD); this.box(solid, 1.385, 0.548, 0, 0.05, 0.022, 0.29, ARM2);
    [1, -1].forEach((sd) => { this.box(solid, 1.25, 0.51, sd * 0.124, 0.32, 0.05, 0.02, DARK); this.box(glow, 1.27, 0.51, sd * 0.136, 0.24, 0.018, 0.008, COLD); this.box(solid, 1.24, 0.548, sd * 0.13, 0.34, 0.022, 0.035, ARM2);
      [1.02, 0.92].forEach((x) => this.box(solid, x, 0.52, sd * 0.132, 0.05, 0.1, 0.02, CORE2)); }); // cooling louvres aft of the slit
    this.box(solid, 1.0, 0.615, 0, 0.16, 0.02, 0.14, RAIL); this.box(solid, 1.0, 0.63, 0, 0.1, 0.012, 0.08, CORE2); // the pilot's hatch
    // the long-range search array, flush in the roof behind the bow gun
    this.box(solid, -0.5, HY + 0.07, 0, 0.5, 0.06, 0.3, DARK); [-0.66, -0.5, -0.34].forEach((x) => [0.075, -0.075].forEach((z) => this.box(solid, x, HY + 0.105, z, 0.12, 0.012, 0.11, this.shade(PALE, 0.55))));
    // ---- the four chase lasers. The bow top gun stands on the roof behind the helm, on a raised ring so it fires over it; its twin hangs under the shoulder; two at the haunch
    this.box(solid, 0.56, HY + 0.02, 0, 0.56, 0.12, 0.46, ARM2); tub(0.56, HY + 0.08, 0, 1, 1, 0.12); this.box(solid, 0.2, HY + 0.05, 0, 0.3, 0.07, 0.1, RUST);
    this.box(solid, 1.32, -0.36, 0, 0.36, 0.14, 0.3, ARM2); tub(1.32, -0.43, 0, 1, -1, 0.05);
    [1, -1].forEach((up) => { this.box(solid, -1.22, up * 0.54, 0, 0.5, 0.12, 0.44, ARM2); tub(-1.22, up * 0.6, 0, -1, up, 0.07); });
    // ---- the thruster spars: one swept spar a side, as far aft and as far out as it can go. The pod on its tip is all jets: two turning jets, one up, one down, and a braking bell
    // that fires forward clear of the hull. The spar's upper face is a radiator
    [1, -1].forEach((sd) => { const PZ = 1.08, ph = 0.21, pw = 0.16;
      poly([[-0.86, HW - 0.04], [-1.42, PZ - 0.06], [-1.96, PZ - 0.06], [-1.52, HW + 0.02]], (u, v, n) => [u, n, sd * v], -0.07, 0.07, ARM2, this.shade(ARM2, 0.7));
      for (let q = 0; q < 5; q++) { const t = 0.16 + q * 0.15, xc = -1.19 - 0.5 * t, z = HW + 0.04 + (PZ - 0.1 - HW - 0.04) * t; this.box(solid, xc, 0.08, sd * z, 0.44, 0.04, 0.035, PALE); }
      this.loft(solid, [-1.2, -2.12], () => oc(ph, -ph, pw, 0.06).map((p) => [p[0], p[1] + sd * PZ]), (i, j) => this.shade(ARM, S8[j] * 0.9), this.shade(CORE, 1));
      this.loft(solid, [-1.52, -1.6], () => oc(ph + 0.02, -ph - 0.02, pw + 0.02, 0.06).map((p) => [p[0], p[1] + sd * PZ]), () => SKY, SKY);
      // the braking bell: a scorch-proof muzzle ring round the pod's nose, hazard marks above and below
      this.loft(solid, [-1.14, -1.3], () => oc(ph + 0.035, -ph - 0.035, pw + 0.035, 0.07).map((p) => [p[0], p[1] + sd * PZ]), () => RAIL, this.shade(DARK, 1.2));
      this.bthr(solid, -1.14 + 0.6 * 0.2, 0, sd * PZ, 1, 0.2, 1, ARM2);
      [ph + 0.045, -ph - 0.045].forEach((y) => this.box(solid, -1.22, y, sd * PZ, 0.1, 0.012, 0.2, YEL));
      // a small engine in each pod's tail: set this far off the centreline, running one harder than the other swings the whole ship
      this.loft(solid, [-2.06, -2.16], () => oc(ph + 0.03, -ph - 0.03, pw + 0.03, 0.07).map((p) => [p[0], p[1] + sd * PZ]), () => ARM2, this.shade(RAIL, 1));
      this.engine(solid, glow, -2.14, 0, sd * PZ, 0.125, 0.3, ENG, JET); this.cylX(solid, -2.14, -2.22, 0, sd * PZ, 0.15, 0.15, 12, ARM2, null, null);
      this.wthr(solid, -1.84, 0, sd * (PZ + pw), sd, 0.085, 2, ARM2); this.vthr(solid, -1.84, ph, sd * PZ, 1, 0.085, ARM2); this.vthr(solid, -1.84, -ph, sd * PZ, -1, 0.085, ARM2); });
    // ---- the drive: two engines stacked, so the ship stays a blade. Radiator banks on both flanks between two ring frames, propellant mains above and below them,
    // each engine on its own thrust block with a collar and four steering rams, an inspection hatch between
    { const x0 = -1.5, x1 = -2.15, hy = 0.78, hw = 0.4, xm = (x0 + x1) / 2;
      this.loft(solid, [x0, x1], () => oc(hy, -hy, hw, 0.14), (i, j) => this.shade(CORE, S8[j] * 1.05), this.shade(ENG, 0.9));
      [x0 - 0.07, x1 + 0.1].forEach((x) => this.loft(solid, [x + 0.045, x - 0.045], () => oc(hy + 0.05, -hy - 0.05, hw + 0.05, 0.16), () => ARM, this.shade(ARM2, 0.75)));
      [1, -1].forEach((sd) => { this.box(solid, xm, 0, sd * (hw + 0.005), 0.4, 1.1, 0.07, DARK);
        for (let q = 0; q < 6; q++) this.box(solid, xm - 0.165 + q * 0.066, 0, sd * (hw + 0.09), 0.028, 1.02, 0.13, PALE);
        [0.54, -0.54].forEach((y) => this.box(solid, xm, y, sd * (hw + 0.075), 0.44, 0.05, 0.13, RAIL));
        [0.675, -0.675].forEach((y) => this.box(solid, xm, y, sd * (hw - 0.005), 0.5, 0.05, 0.09, RUST)); });
      [1, -1].forEach((up) => { vjet(xm, up * hy, 0, up, 0.085);
        for (let q = 0; q < 4; q++) this.box(solid, xm - 0.2 + q * 0.13, up * (hy + 0.03), 0.26, 0.04, 0.1, 0.2, PALE); for (let q = 0; q < 4; q++) this.box(solid, xm - 0.2 + q * 0.13, up * (hy + 0.03), -0.26, 0.04, 0.1, 0.2, PALE); }); // small radiator banks on roof and keel either side of the jets
      // transom
      [hy - 0.08, -hy + 0.08].forEach((y) => this.box(solid, x1 - 0.02, y, 0, 0.1, 0.1, 2 * hw - 0.34, ARM2)); [1, -1].forEach((sd) => this.box(solid, x1 - 0.02, 0, sd * (hw - 0.07), 0.1, 2 * hy - 0.44, 0.08, ARM2));
      // two tiny cruise engines in the gaps either side of the hatch, between the big pair: fine speed control, and something to limp home on
      [0.285, -0.285].forEach((z) => { this.box(solid, x1 - 0.03, 0, z, 0.14, 0.2, 0.2, RAIL); this.engine(solid, glow, x1 - 0.1, 0, z, 0.095, 0.26, ENG, JET); this.cylX(solid, x1 - 0.1, x1 - 0.17, 0, z, 0.115, 0.115, 10, ARM2, null, null); });
      this.box(solid, x1 - 0.02, 0, 0, 0.1, 0.2, 0.3, RAIL); this.box(solid, x1 - 0.075, 0, 0, 0.02, 0.12, 0.2, DARK); this.hazard(solid, [x1 - 0.087, -0.085, -0.13], [0, 0, 1], [0, 1, 0], [-1, 0, 0], 0.26, 0.025, 6, YEL, DARK);
      [0.39, -0.39].forEach((y) => { this.box(solid, x1 - 0.03, y, 0, 0.14, 0.56, 0.6, RAIL); this.engine(solid, glow, x1 - 0.1, y, 0, 0.3, 0.42, ENG, JET); this.cylX(solid, x1 - 0.1, x1 - 0.22, y, 0, 0.345, 0.345, 14, ARM2, null, null);
        [[1, 1], [1, -1], [-1, 1], [-1, -1]].forEach((q) => { this.box(solid, x1 - 0.2, y + q[0] * 0.235, q[1] * 0.255, 0.26, 0.045, 0.045, PALE); this.box(solid, x1 - 0.1, y + q[0] * 0.235, q[1] * 0.255, 0.08, 0.09, 0.09, CORE2); }); }); }
    return { solid, glow };
  }
  buildMule(lift) { // the Collective's Mule: the cheap landing ship. Two regiments, one troop deck a flank, each behind a drop ramp. It lands on its own skids, drops both ramps and is empty in minutes.
    // Layout from Paul's reference of 2026-12-10 (a stubby lander with an open side bay, a ramp and skids): language only, no tail fin. A starting hull: raw dark steel and rust
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, rnd = this.rng(7031);
    const STEEL = this.lin('#4b4a48'), RUST = this.lin('#6b4632'), PALE = this.lin('#7d786c'), DARK = this.lin('#161617'), RAIL = this.lin('#3a3a3a'), CAP = this.lin('#523c2f'), SC = 0.55; // SC: the whole hull is built at working size then scaled, guns are mounted after at their true size
    const GUN = this.lin('#74777a'), ENG = this.lin('#3a3c3f'), JET = this.lin('#eef3ff'), COLD = this.lin('#dfe9ff'), YEL = this.lin('#b9952a'), WARM = this.lin('#ffd9a0');
    const o = { riv: 1, course: 1 }, guns = [];
    const oc = (y1, y0, w, c) => [[y1 - c, -w], [y1, -(w - c)], [y1, w - c], [y1 - c, w], [y0 + c, w], [y0, w - c], [y0, -(w - c)], [y0 + c, -w], [y1 - c, -w]], S8 = [1.08, 1.0, 1.08, 0.94, 0.72, 0.58, 0.72, 0.94];
    const B = (x, y, z, sx, sy, sz, c) => this.box(solid, x, y, z, sx, sy, sz, c);
    const YT = 0.62, YB = -0.5, HW = 0.9, CC = 0.2; // roof, keel, half beam, cut corner
    const XA = 1.45, XB = -1.05, YD = -0.3, YC = 0.34; // the troop bay runs XA..XB between the deck (YD) and the deckhead (YC)
    const frame = (x, w) => this.loft(solid, [x + w / 2, x - w / 2], () => oc(YT + 0.07, YB - 0.07, HW + 0.07, CC + 0.03), (i, j) => this.shade(CAP, S8[j] * 0.9), this.shade(CAP, 0.7));
    // ---- the cab: the hull's own section carried forward and drawn in to a blunt nose. The helm is right at the front: one slit band under a brow, round the nose and both cheeks
    this.loft(solid, [2.75, 2.35, XA], (i) => (i === 0 ? oc(0.3, -0.42, 0.62, 0.16) : oc(YT, YB, HW, CC)), (i, j) => this.shade(STEEL, S8[j] * 0.86), this.shade(STEEL, 0.6));
    [1, -1].forEach((sd) => this.panels(solid, glow, rnd, [XA + 0.06, YB + CC + 0.02, sd * HW], [1, 0, 0], [0, 1, 0], [0, 0, sd], 2.35 - XA - 0.1, YT - YB - 2 * CC - 0.04, 0.42, 0.3, STEEL, o));
    this.panels(solid, glow, rnd, [XA + 0.06, YT, -(HW - CC) + 0.03], [1, 0, 0], [0, 0, 1], [0, 1, 0], 2.35 - XA - 0.1, 2 * (HW - CC) - 0.06, 0.42, 0.4, this.shade(STEEL, 1.02), o);
    // the helm is the nose's own rake carried on up: the cab's sloping front runs unbroken into a low base and a conning tier, so nothing overhangs the nose. ONE slit band, let into the raked face and both cheeks
    this.wedge(solid, 2.34, 1.0, YT - 0.02, YT + 0.15, 0.64, { f: 0.2, r: 0.5, s: 0.07 }, this.shade(STEEL, 0.92));
    this.wedge(solid, 2.13, 1.35, YT + 0.13, YT + 0.32, 0.5, { f: 0.23, r: 0.3, s: 0.05 }, this.shade(STEEL, 1.04));
    { const O = [2.01, YT + 0.225, 0], Az = [0, 0, 1], Bs = [-0.781, 0.625, 0], N = [0.625, 0.781, 0];
      this.obox(solid, O, Az, Bs, N, -0.4, 0.4, -0.04, 0.04, -0.02, 0.012, DARK); this.obox(glow, O, Az, Bs, N, -0.36, 0.36, -0.014, 0.014, 0.012, 0.02, COLD);
      this.obox(solid, [1.955, YT + 0.27, 0], Az, Bs, N, -0.45, 0.45, -0.012, 0.012, -0.02, 0.05, this.shade(STEEL, 0.75)); } // the brow: a short lip standing off the face just above the slit
    [1, -1].forEach((sd) => { B(1.68, YT + 0.225, sd * 0.468, 0.42, 0.05, 0.03, DARK); this.box(glow, 1.68, YT + 0.225, sd * 0.485, 0.36, 0.02, 0.012, COLD); B(1.68, YT + 0.262, sd * 0.47, 0.5, 0.02, 0.06, this.shade(STEEL, 0.75)); });
    B(1.6, YT + 0.33, 0, 0.3, 0.03, 0.3, RAIL); B(1.6, YT + 0.35, 0, 0.2, 0.02, 0.2, this.shade(STEEL, 0.8)); // roof hatch
    // nose: a framed landing array (the pilot's eyes for the last hundred metres) over one braking bell
    B(2.76, 0.02, 0, 0.03, 0.34, 0.92, this.shade(STEEL, 0.5)); for (let q = 0; q < 4; q++) B(2.78, 0.02, -0.33 + q * 0.22, 0.02, 0.24, 0.17, q % 2 ? this.shade(PALE, 0.55) : this.shade(PALE, 0.7));
    this.bthr(solid, 2.74 + 0.6 * 0.18, -0.24, 0, 1, 0.18, 1, CAP);
    // ---- the after body: machinery, tanks, the drive's power. Same section as the cab
    this.loft(solid, [XB, -2.2], () => oc(YT, YB, HW, CC), (i, j) => this.shade(STEEL, S8[j] * 0.8), this.shade(ENG, 0.9));
    [1, -1].forEach((sd) => this.panels(solid, glow, rnd, [-2.14, YB + CC + 0.02, sd * HW], [1, 0, 0], [0, 1, 0], [0, 0, sd], XB + 2.08, YT - YB - 2 * CC - 0.04, 0.42, 0.3, this.shade(STEEL, 0.94), o));
    this.panels(solid, glow, rnd, [-2.14, YT, -(HW - CC) + 0.03], [1, 0, 0], [0, 0, 1], [0, 1, 0], XB + 2.08, 2 * (HW - CC) - 0.06, 0.42, 0.4, this.shade(STEEL, 0.98), o);
    // ---- the troop section: roof, deck and a closed spine trunk between cab and machinery; everything else is open to the flanks. One regiment a side
    this.loft(solid, [XA, XB], () => [[YT - CC, -HW], [YT, -(HW - CC)], [YT, HW - CC], [YT - CC, HW], [YC, HW], [YC, -HW], [YT - CC, -HW]], (i, j) => this.shade(STEEL, [1.08, 1.0, 1.08, 0.9, 0.5, 0.9][j] * 0.84), this.shade(STEEL, 0.6));
    this.loft(solid, [XA, XB], () => [[YD, -HW], [YD, HW], [YB + CC, HW], [YB, HW - CC], [YB, -(HW - CC)], [YB + CC, -HW], [YD, -HW]], (i, j) => this.shade(STEEL, [0.55, 0.8, 0.66, 0.55, 0.66, 0.8][j]), this.shade(STEEL, 0.6));
    this.panels(solid, glow, rnd, [XB + 0.06, YT, -(HW - CC) + 0.03], [1, 0, 0], [0, 0, 1], [0, 1, 0], XA - XB - 0.12, 2 * (HW - CC) - 0.06, 0.5, 0.4, STEEL, o);
    B((XA + XB) / 2, (YD + YC) / 2, 0, XA - XB + 0.06, YC - YD + 0.06, 2 * HW - 0.2, this.shade(RAIL, 0.5)); // the troop decks' inner shell, behind the ramps
    frame(XA, 0.2); frame(XB, 0.2); frame(-2.2, 0.14);
    [1, -1].forEach((sd) => { const xm = (XA + XB) / 2, len = XA - XB - 0.2;
      // THE DROP RAMP, shut: the bay's whole flank is one door, hinged along the deck edge. Armoured outer face in two leaves' worth of plate, cleats that become the ramp's footing, a hazard sill along the top, two latches, the rams folded in their housings
      { const zd = sd * (HW - 0.02), h = YC - YD;
        B(xm, (YD + YC) / 2, zd, len + 0.1, h + 0.04, 0.08, this.shade(RAIL, 0.9));
        [-1, 0, 1].forEach((q) => B(xm + q * (len / 3), (YD + YC) / 2 - 0.02, zd + sd * 0.05, len / 3 - 0.06, h - 0.14, 0.03, q ? this.shade(STEEL, 0.9) : this.shade(RUST, 0.85)));
        for (let q = 0; q < 4; q++) B(xm, YD + 0.1 + q * 0.11, zd + sd * 0.07, len - 0.3, 0.02, 0.02, this.shade(RAIL, 0.8)); // cleats
        this.hazard(solid, [xm - len / 2, YC - 0.07, zd + sd * 0.045], [1, 0, 0], [0, 1, 0], [0, 0, sd], len, 0.06, 18, YEL, DARK);
        for (let q = 0; q < 5; q++) B(xm - len / 2 + 0.2 + q * (len - 0.4) / 4, YD - 0.01, sd * (HW + 0.02), 0.18, 0.1, 0.12, CAP); // hinge knuckles
        [0.72, -0.72].forEach((d) => { B(xm + d, YC + 0.0, sd * (HW + 0.03), 0.12, 0.12, 0.1, CAP); B(xm + d, (YD + YC) / 2 + 0.04, sd * (HW + 0.065), 0.07, h - 0.2, 0.05, RAIL); B(xm + d, YD + 0.12, sd * (HW + 0.075), 0.1, 0.07, 0.05, PALE); }); // latch, folded ram
        // rust runs down from the deckhead joint, and a welded patch where a ramp was holed
        [0.95, 0.3, -0.5, -1.0].forEach((d, q) => B(xm + d, YC - 0.16 - q % 2 * 0.04, zd + sd * 0.068, 0.05, 0.14 + q % 2 * 0.08, 0.008, this.shade(RUST, 1.15)));
        if (sd > 0) { B(xm - 0.75, YD + 0.3, zd + sd * 0.072, 0.26, 0.2, 0.014, this.shade(PALE, 0.8)); } else B(xm + 0.6, YD + 0.24, zd + sd * 0.072, 0.2, 0.24, 0.014, this.shade(PALE, 0.8)); }
      // LANDING SKIDS: a leg under each portal frame, a long skid shoe between them, braced back to the keel
      [XA, XB].forEach((x) => { B(x, YB - 0.2, sd * 0.62, 0.16, 0.34, 0.14, RAIL); B(x, YB - 0.14, sd * 0.44, 0.1, 0.08, 0.4, RAIL); B(x, YB - 0.08, sd * 0.62, 0.24, 0.1, 0.22, CAP); });
      B((XA + XB) / 2, YB - 0.39, sd * 0.62, XA - XB + 0.7, 0.07, 0.26, this.shade(STEEL, 0.7)); B((XA + XB) / 2, YB - 0.43, sd * 0.62, XA - XB + 0.5, 0.03, 0.2, DARK);
      // one laser a flank, on the after body: the armour swells into a two-step boss with an eight-sided collar. It covers that flank's ramp and nothing else
      { const xg = -1.72, yg = 0.12; B(xg, yg, sd * (HW + 0.05), 0.84, 0.8, 0.12, this.shade(STEEL, 0.8)); B(xg, yg, sd * (HW + 0.12), 0.68, 0.66, 0.06, RAIL); guns.push([xg, yg, sd * (HW + 0.15), sd]); }
      // manoeuvring jets, each on its own boss: a side pair forward and aft, vertical pairs at the four corners above and below
      [[2.0, -0.05], [-1.3, -0.25]].forEach((j) => { B(j[0], j[1], sd * (HW + 0.06), 0.56, 0.4, 0.12, this.shade(STEEL, 0.8)); B(j[0], j[1], sd * (HW + 0.125), 0.46, 0.3, 0.03, RAIL); this.wthr(solid, j[0], j[1], sd * (HW + 0.14), sd, 0.16, 2, STEEL); }); // each side pair stands on a boss clear of the plating
      [0.8, -1.95].forEach((x) => { B(x, YT + 0.05, sd * 0.56, 0.42, 0.1, 0.3, this.shade(STEEL, 0.8)); this.vthr(solid, x, YT + 0.1, sd * 0.56, 1, 0.14, STEEL); this.vthr(solid, x, YB, sd * 0.3, -1, 0.14, STEEL); });
      // radiator bank on each after shoulder
      B(-1.4, YT + 0.02, sd * 0.3, 0.5, 0.04, 0.3, DARK); for (let q = 0; q < 4; q++) B(-1.58 + q * 0.12, YT + 0.07, sd * 0.3, 0.04, 0.1, 0.26, PALE);
    });
    // roof spine: the power and fuel main from the machinery to the cab, a deck hatch over each troop deck
    B((XA + XB) / 2 - 0.2, YT + 0.04, 0, XA - XB + 1.3, 0.08, 0.22, RAIL); B((XA + XB) / 2, YT + 0.1, 0, XA - XB - 0.4, 0.05, 0.08, RUST);
    [0.5, -0.5].forEach((z) => { B(0.2, YT + 0.02, z, 0.5, 0.04, 0.34, this.shade(STEEL, 0.7)); B(0.2, YT + 0.045, z, 0.42, 0.02, 0.26, CAP); });
    // keel: scorch plates under the machinery, a belly hatch
    B(-1.6, YB - 0.015, 0, 0.9, 0.03, 0.9, DARK); B(1.9, YB - 0.015, 0, 0.5, 0.03, 0.6, this.shade(STEEL, 0.6));
    // ---- the stern: a working face. Thrust frame, one main engine in a collar with four steering rams, a tiny cruise engine either side of it
    { const x1 = -2.2; B(x1 - 0.06, 0.06, 0, 0.12, 0.2, 2 * HW - 0.3, RAIL); B(x1 - 0.06, 0.06, 0, 0.12, YT - YB - 0.3, 0.2, RAIL);
      this.engine(solid, glow, x1 - 0.1, 0.06, 0, 0.44, 0.55, ENG, JET); this.cylX(solid, x1 - 0.1, x1 - 0.26, 0.06, 0, 0.5, 0.5, 16, CAP, null, null);
      [[1, 1], [1, -1], [-1, 1], [-1, -1]].forEach((q) => { B(x1 - 0.2, 0.06 + q[0] * 0.38, q[1] * 0.38, 0.34, 0.07, 0.07, PALE); B(x1 - 0.05, 0.06 + q[0] * 0.38, q[1] * 0.38, 0.12, 0.14, 0.14, RAIL); });
      [1, -1].forEach((sd) => { B(x1 - 0.05, -0.2, sd * 0.68, 0.12, 0.3, 0.3, RAIL); this.engine(solid, glow, x1 - 0.1, -0.2, sd * 0.68, 0.11, 0.2, ENG, JET); this.cylX(solid, x1 - 0.1, x1 - 0.17, -0.2, sd * 0.68, 0.135, 0.135, 12, CAP, null, null); });
      B(x1 - 0.03, 0.44, 0, 0.05, 0.14, 0.4, this.shade(STEEL, 0.6)); }
    [solid, glow].forEach((b) => { for (let i = 0; i < b.p.length; i++) b.p[i] *= SC; });
    guns.forEach((g) => this.mountGun(solid, glow, 'wclaser', g[0] * SC, g[1] * SC, g[2] * SC, 'z', g[3], 0.055, GUN));
    return { solid, glow };
  }
  buildBarge(lift) { // the Collective's Barge: the invasion ship. Six regiments, unarmed, blind, the slowest hull there is. The Mule's big sister: one long keel, three troop sections in a row,
    // a door a flank on each = six doors, six regiments. A strongback girder along the roof carries the long hull. A starting hull: raw dark steel and rust. Ramps always shut
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, rnd = this.rng(7187);
    const STEEL = this.lin('#4b4a48'), RUST = this.lin('#6b4632'), PALE = this.lin('#7d786c'), DARK = this.lin('#161617'), RAIL = this.lin('#3a3a3a'), CAP = this.lin('#523c2f'), SC = 0.55;
    const ENG = this.lin('#3a3c3f'), JET = this.lin('#eef3ff'), COLD = this.lin('#dfe9ff'), YEL = this.lin('#b9952a');
    const o = { riv: 1, course: 1 };
    const oc = (y1, y0, w, c) => [[y1 - c, -w], [y1, -(w - c)], [y1, w - c], [y1 - c, w], [y0 + c, w], [y0, w - c], [y0, -(w - c)], [y0 + c, -w], [y1 - c, -w]], S8 = [1.08, 1.0, 1.08, 0.94, 0.72, 0.58, 0.72, 0.94];
    const B = (x, y, z, sx, sy, sz, c) => this.box(solid, x, y, z, sx, sy, sz, c);
    const YT = 0.7, YB = -0.62, HW = 1.2, CC = 0.24, YD = -0.38, YC = 0.4;
    const XF = [3.9, 1.3, -1.3, -3.9]; // the four portal frames; a troop section between each pair
    const frame = (x, w) => this.loft(solid, [x + w / 2, x - w / 2], () => oc(YT + 0.08, YB - 0.08, HW + 0.08, CC + 0.03), (i, j) => this.shade(CAP, S8[j] * 0.9), this.shade(CAP, 0.7));
    const skin = (x0, x1, k) => { this.loft(solid, [x0, x1], () => oc(YT, YB, HW, CC), (i, j) => this.shade(STEEL, S8[j] * k), this.shade(STEEL, 0.6));
      [1, -1].forEach((sd) => this.panels(solid, glow, rnd, [x1 + 0.06, YB + CC + 0.02, sd * HW], [1, 0, 0], [0, 1, 0], [0, 0, sd], x0 - x1 - 0.12, YT - YB - 2 * CC - 0.04, 0.5, 0.32, this.shade(STEEL, k + 0.12), o));
      this.panels(solid, glow, rnd, [x1 + 0.06, YT, -(HW - CC) + 0.03], [1, 0, 0], [0, 0, 1], [0, 1, 0], x0 - x1 - 0.12, 2 * (HW - CC) - 0.06, 0.5, 0.45, this.shade(STEEL, k + 0.16), o); };
    const sjet = (x, y, sd) => { B(x, y, sd * (HW + 0.06), 0.56, 0.4, 0.12, this.shade(STEEL, 0.8)); B(x, y, sd * (HW + 0.125), 0.46, 0.3, 0.03, RAIL); this.wthr(solid, x, y, sd * (HW + 0.14), sd, 0.16, 2, STEEL); };
    const vjet = (x, z) => { B(x, YT + 0.05, z, 0.42, 0.1, 0.3, this.shade(STEEL, 0.8)); this.vthr(solid, x, YT + 0.1, z, 1, 0.14, STEEL); this.vthr(solid, x, YB, z * 0.6, -1, 0.14, STEEL); };
    // ---- the bow: a blunt landing prow, the hull's own section drawn in. The helm continues the prow's rake: a low base and a conning tier, one slit band
    const NX = 5.75, NB = 5.2; // nose tip, where the taper starts
    this.loft(solid, [NX, NB, XF[0]], (i) => (i === 0 ? oc(0.32, -0.5, 0.86, 0.2) : oc(YT, YB, HW, CC)), (i, j) => this.shade(STEEL, S8[j] * 0.86), this.shade(STEEL, 0.6));
    [1, -1].forEach((sd) => this.panels(solid, glow, rnd, [XF[0] + 0.06, YB + CC + 0.02, sd * HW], [1, 0, 0], [0, 1, 0], [0, 0, sd], NB - XF[0] - 0.1, YT - YB - 2 * CC - 0.04, 0.5, 0.32, STEEL, o));
    this.panels(solid, glow, rnd, [XF[0] + 0.06, YT, -(HW - CC) + 0.03], [1, 0, 0], [0, 0, 1], [0, 1, 0], NB - XF[0] - 0.1, 2 * (HW - CC) - 0.06, 0.5, 0.45, this.shade(STEEL, 1.02), o);
    { const sl = (YT - 0.32) / (NX - NB), f1 = 0.17 / sl, f2 = 0.2 / sl, Ln = Math.hypot(1, sl), Bs = [-1 / Ln, sl / Ln, 0], N = [sl / Ln, 1 / Ln, 0], Az = [0, 0, 1], xb = NB - 0.01, xt = xb - f1 + 0.02;
      this.wedge(solid, xb, 4.0, YT - 0.02, YT + 0.15, 0.8, { f: f1, r: 0.5, s: 0.08 }, this.shade(STEEL, 0.92));
      this.wedge(solid, xt, 4.25, YT + 0.13, YT + 0.33, 0.62, { f: f2, r: 0.3, s: 0.06 }, this.shade(STEEL, 1.04));
      const O = [xt - f2 * 0.5, YT + 0.23, 0];
      this.obox(solid, O, Az, Bs, N, -0.5, 0.5, -0.04, 0.04, -0.02, 0.012, DARK); this.obox(glow, O, Az, Bs, N, -0.46, 0.46, -0.014, 0.014, 0.012, 0.02, COLD);
      this.obox(solid, [O[0] + Bs[0] * 0.07, O[1] + Bs[1] * 0.07, 0], Az, Bs, N, -0.55, 0.55, -0.012, 0.012, -0.02, 0.04, this.shade(STEEL, 0.75));
      const xs = xt - f2 - 0.3; [1, -1].forEach((sd) => { B(xs, YT + 0.23, sd * 0.578, 0.44, 0.05, 0.03, DARK); this.box(glow, xs, YT + 0.23, sd * 0.595, 0.38, 0.02, 0.012, COLD); B(xs, YT + 0.268, sd * 0.58, 0.52, 0.02, 0.06, this.shade(STEEL, 0.75)); });
      B(xs - 0.05, YT + 0.34, 0, 0.3, 0.03, 0.3, RAIL); B(xs - 0.05, YT + 0.36, 0, 0.2, 0.02, 0.2, this.shade(STEEL, 0.8)); }
    B(NX + 0.01, -0.02, 0, 0.03, 0.4, 1.3, this.shade(STEEL, 0.5)); for (let q = 0; q < 6; q++) B(NX + 0.03, 0.04, -0.5 + q * 0.2, 0.02, 0.24, 0.15, q % 2 ? this.shade(PALE, 0.55) : this.shade(PALE, 0.7)); // landing array
    [0.45, -0.45].forEach((z) => this.bthr(solid, NX + 0.6 * 0.2 - 0.01, -0.3, z, 1, 0.2, 1, CAP));
    // ---- three troop sections. Roof and keel are the hull; each flank between two frames is one shut ramp door
    XF.slice(0, 3).forEach((xa, k) => { const xb = XF[k + 1], xm = (xa + xb) / 2, len = xa - xb - 0.24;
      this.loft(solid, [xa, xb], () => [[YT - CC, -HW], [YT, -(HW - CC)], [YT, HW - CC], [YT - CC, HW], [YC, HW], [YC, -HW], [YT - CC, -HW]], (i, j) => this.shade(STEEL, [1.08, 1.0, 1.08, 0.9, 0.5, 0.9][j] * 0.84), this.shade(STEEL, 0.6));
      this.loft(solid, [xa, xb], () => [[YD, -HW], [YD, HW], [YB + CC, HW], [YB, HW - CC], [YB, -(HW - CC)], [YB + CC, -HW], [YD, -HW]], (i, j) => this.shade(STEEL, [0.55, 0.8, 0.66, 0.55, 0.66, 0.8][j]), this.shade(STEEL, 0.6));
      this.panels(solid, glow, rnd, [xb + 0.06, YT, -(HW - CC) + 0.03], [1, 0, 0], [0, 0, 1], [0, 1, 0], xa - xb - 0.12, 2 * (HW - CC) - 0.06, 0.55, 0.45, STEEL, o);
      B(xm, (YD + YC) / 2, 0, xa - xb + 0.06, YC - YD + 0.06, 2 * HW - 0.2, this.shade(RAIL, 0.5));
      [1, -1].forEach((sd) => { const zd = sd * (HW - 0.02), h = YC - YD;
        B(xm, (YD + YC) / 2, zd, len + 0.1, h + 0.04, 0.08, this.shade(RAIL, 0.9));
        [-1, 0, 1].forEach((q) => B(xm + q * (len / 3), (YD + YC) / 2 - 0.02, zd + sd * 0.05, len / 3 - 0.06, h - 0.14, 0.03, (q + k + (sd > 0 ? 0 : 1)) % 3 === 0 ? this.shade(RUST, 0.85) : this.shade(STEEL, 0.9)));
        for (let q = 0; q < 5; q++) B(xm, YD + 0.1 + q * 0.11, zd + sd * 0.07, len - 0.3, 0.02, 0.02, this.shade(RAIL, 0.8));
        this.hazard(solid, [xm - len / 2, YC - 0.07, zd + sd * 0.045], [1, 0, 0], [0, 1, 0], [0, 0, sd], len, 0.06, 18, YEL, DARK);
        for (let q = 0; q < 5; q++) B(xm - len / 2 + 0.2 + q * (len - 0.4) / 4, YD - 0.01, sd * (HW + 0.02), 0.18, 0.1, 0.12, CAP);
        [0.72, -0.72].forEach((d) => { B(xm + d, YC, sd * (HW + 0.03), 0.12, 0.12, 0.1, CAP); B(xm + d, (YD + YC) / 2 + 0.04, sd * (HW + 0.065), 0.07, h - 0.2, 0.05, RAIL); B(xm + d, YD + 0.12, sd * (HW + 0.075), 0.1, 0.07, 0.05, PALE); });
        [0.95, 0.3, -0.5, -1.0].forEach((d, q) => B(xm + d, YC - 0.16 - (q + k) % 2 * 0.04, zd + sd * 0.068, 0.05, 0.14 + (q + k) % 2 * 0.08, 0.008, this.shade(RUST, 1.15)));
        if ((k + (sd > 0 ? 0 : 1)) % 2) B(xm - 0.7 + k * 0.5, YD + 0.3, zd + sd * 0.072, 0.26, 0.2, 0.014, this.shade(PALE, 0.8));
        // landing gear: a leg under each frame end, one skid shoe per section
        B(xm, YB - 0.33, sd * 0.85, len - 0.5, 0.07, 0.3, this.shade(STEEL, 0.7)); B(xm, YB - 0.375, sd * 0.85, len - 0.7, 0.03, 0.22, DARK);
        [len / 2 - 0.45, -len / 2 + 0.45].forEach((d) => { B(xm + d, YB - 0.16, sd * 0.85, 0.18, 0.3, 0.16, RAIL); B(xm + d, YB - 0.06, sd * 0.85, 0.28, 0.1, 0.26, CAP); B(xm + d * 0.7, YB - 0.2, sd * 0.85, 0.3, 0.06, 0.08, RAIL); }); });
      [0.62, -0.62].forEach((z) => { B(xm, YT + 0.02, z, 0.6, 0.04, 0.4, this.shade(STEEL, 0.7)); B(xm, YT + 0.045, z, 0.5, 0.02, 0.3, k === 1 && z > 0 ? this.shade(RUST, 0.9) : CAP); }); }); // a deck hatch over each troop deck
    XF.forEach((x) => frame(x, 0.22));
    // ---- the strongback: a girder along the roof from the bow frame to the stern frame. Two chords, a tie at every frame, diagonals between: it keeps 280 m of thin hull from breaking its back on landing
    { const y0 = YT + 0.08, hz = 0.24, yc = y0 + 0.2;
      [1, -1].forEach((sd) => { B(0, yc, sd * hz, XF[0] - XF[3], 0.1, 0.1, RAIL); B(0, y0 + 0.03, sd * hz, XF[0] - XF[3], 0.06, 0.12, this.shade(RAIL, 0.8)); });
      for (let q = 0; q <= 12; q++) { const x = XF[0] - q * (XF[0] - XF[3]) / 12; [1, -1].forEach((sd) => B(x, (y0 + yc) / 2, sd * hz, 0.07, yc - y0, 0.07, RAIL)); B(x, yc, 0, 0.08, 0.08, 2 * hz, RAIL);
        if (q < 12) { const dx = (XF[0] - XF[3]) / 12, L = Math.hypot(dx, 2 * hz), A = [-dx / L, 0, (q % 2 ? -1 : 1) * 2 * hz / L], Bv = [0, 1, 0], N = [-A[2], 0, A[0]]; this.obox(solid, [x, yc, (q % 2 ? 1 : -1) * hz], A, Bv, N, 0, L, -0.03, 0.03, -0.03, 0.03, this.shade(RAIL, 1.2)); } }
      B(0, y0 + 0.08, 0, XF[0] - XF[3] - 0.3, 0.06, 0.1, RUST); } // the fuel and power main runs inside it
    // ---- the after body and the stern: machinery, tanks. Two engines side by side, far too small for the hull: speed 1
    skin(XF[3], -5.3, 0.8); frame(-5.3, 0.16);
    [1, -1].forEach((sd) => { sjet(4.5, -0.1, sd); sjet(-4.6, -0.2, sd); vjet(4.35, sd * 0.86); vjet(-5.0, sd * 0.86);
      B(-4.55, YT + 0.02, sd * 0.68, 0.9, 0.04, 0.42, DARK); for (let q = 0; q < 7; q++) B(-4.94 + q * 0.13, YT + 0.07, sd * 0.68, 0.04, 0.1, 0.38, PALE);
      [-4.2, -4.75].forEach((x) => { this.cylX(solid, x + 0.2, x - 0.2, 0.05, sd * (HW + 0.2), 0.2, 0.2, 10, this.shade(PALE, 0.8), RAIL, RAIL); B(x, 0.05, sd * (HW + 0.08), 0.12, 0.5, 0.2, RAIL); }); // propellant drums in saddles on the flank
      const x1 = -5.3, ze = sd * 0.58; B(x1 - 0.06, 0, ze, 0.12, YT - YB - 0.3, 0.2, RAIL);
      this.engine(solid, glow, x1 - 0.1, 0, ze, 0.42, 0.55, ENG, JET); this.cylX(solid, x1 - 0.1, x1 - 0.26, 0, ze, 0.48, 0.48, 16, CAP, null, null);
      [[1, 1], [1, -1], [-1, 1], [-1, -1]].forEach((q) => { B(x1 - 0.2, q[0] * 0.36, ze + q[1] * 0.36, 0.34, 0.07, 0.07, PALE); B(x1 - 0.05, q[0] * 0.36, ze + q[1] * 0.36, 0.12, 0.14, 0.14, RAIL); }); });
    B(-5.36, 0, 0, 0.12, 0.2, 2 * HW - 0.3, RAIL); B(-5.33, 0.48, 0, 0.05, 0.14, 0.4, this.shade(STEEL, 0.6));
    B(-4.6, YB - 0.015, 0, 1.1, 0.03, 1.3, DARK);
    [solid, glow].forEach((b) => { for (let i = 0; i < b.p.length; i++) b.p[i] *= SC; });
    return { solid, glow };
  }
  buildShiv(lift) { // the Collective's Shiv (was the Picket): the fast raider and escort killer. Outranges light warships, outruns what it cannot kill, shoots as it leaves. The Rake's big brother: the same two keels, drawn for war.
    // Two long blades forward, joined aft by a clamp block into one sky-blue after-body that is all drive. The slot between the blades is the cold gap: the radiators stand in it, shaded from enemy fire.
    // Each blade is a stepped gun ridge (two heavy guns, the after one firing over the forward one); helm in the port tip, long-range director in the starboard tip, both ahead of every gun
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, rnd = this.rng(9091);
    const ARM = this.lin('#c9cbc8'), ARM2 = this.lin('#a9acab'), CORE = this.lin('#2a2d31'), CORE2 = this.lin('#383c41'), RAIL = this.lin('#3b3f44'), DARK = this.lin('#141518'), SKY = this.lin('#5fb4e6'), SKY2 = this.lin('#4b9fd2'), COP = this.lin('#8a5a3a');
    const GUN = this.lin('#8e9193'), ENG = this.lin('#3a3c3f'), JET = this.lin('#eef3ff'), COLD = this.lin('#dfe9ff'), ION = this.lin('#8fd0ff'), YEL = this.lin('#b9952a'), PALE = this.lin('#d6d8d4'), CAP = this.lin('#8b8e90');
    const o = { riv: 1, course: 1 };
    const ocz = (y1, y0, zc, w, c) => [[y1 - c, zc - w], [y1, zc - (w - c)], [y1, zc + w - c], [y1 - c, zc + w], [y0 + c, zc + w], [y0, zc + w - c], [y0, zc - (w - c)], [y0 + c, zc - w], [y1 - c, zc - w]], S8 = [1.08, 1.0, 1.08, 0.94, 0.72, 0.58, 0.72, 0.94];
    const B = (x, y, z, sx, sy, sz, c) => this.box(solid, x, y, z, sx, sy, sz, c);
    const poly = (pts, map, n0, n1, cf, ce) => { const a = pts.map((p) => map(p[0], p[1], n0)), b = pts.map((p) => map(p[0], p[1], n1)), n = pts.length;
      for (let i = 1; i < n - 1; i++) { this.tri(solid, a[0], a[i], a[i + 1], this.shade(cf, 0.6)); this.tri(solid, b[0], b[i], b[i + 1], cf); }
      for (let i = 0; i < n; i++) this.quad(solid, a[i], a[(i + 1) % n], b[(i + 1) % n], b[i], ce); };
    const oct = (r) => { const p = []; for (let q = 0; q < 8; q++) p.push([Math.cos(q * 0.7854 + 0.3927) * r, Math.sin(q * 0.7854 + 0.3927) * r]); return p; };
    const cham = (u0, u1, v0, v1, c) => [[u0 + c, v0], [u1 - c, v0], [u1, v0 + c], [u1, v1 - c], [u1 - c, v1], [u0 + c, v1], [u0, v1 - c], [u0, v0 + c]];
    const collar = (x, y, z, r, h, up) => { poly(oct(r + 0.07), (u, v, n) => [x + u, y + up * n, z + v], -0.03, h, ARM2, this.shade(ARM2, 0.8)); poly(oct(r), (u, v, n) => [x + u, y + up * n, z + v], h, h + 0.04, RAIL, this.shade(RAIL, 0.8)); return y + up * (h + 0.04); };
    // the hull is built at working height, then flattened to F of it; guns, engines, jets and lettering are set after, at true size
    const F = 0.7, late = [], MG = (kind, x, y, z, ax, sg, f, col, up) => late.push(() => this.mountGun(solid, glow, kind, x, y * F, z, ax, sg, f, col, up));
    const sjet = (x, y0, sd, z, k) => late.push(() => { const y = y0 * F; B(x, y, sd * (z + 0.06), 4.2 * k, 3 * k, 0.14, ARM2); this.wthr(solid, x, y, sd * (z + 0.13), sd, k, 2, ARM2); });
    const vjet = (x, y0, z, up, k) => late.push(() => { const y = y0 * F; B(x, y + up * 0.04, z, 3.2 * k, 0.1, 2.4 * k, ARM2); this.vthr(solid, x, y + up * 0.09, z, up, k, ARM2); });
    const BZ = 1.25, BW = 0.5, BH = 0.56, SH = 0.14, XT = 5.8, XS = 4.95, XR = 0.27; // blade centre line, half width, roof height, shell's lower edge, tip, shoulder, root
    const JX0 = 0.3, JX1 = -1.2, JH = 0.61, JW = 1.79;                                // the clamp block that joins the blades
    const AX1 = -4.6, AH = 0.86, AW = 1.92;                                           // the after-body
    // ================= the blades
    [1, -1].forEach((sd) => { const zc = sd * BZ, zo = sd * (BZ + BW), zi = sd * (BZ - BW);
      // dark core: the keel girder. Everything on the blade hangs from it
      B((XS + XR) / 2, 0, zc, XS - XR, 0.9, 0.82, CORE);
      // roof shell and keel shell: light armour, the service trench left open between them on both flanks
      this.loft(solid, [XS, XR], () => ocz(BH, SH, zc, BW, 0.1), (i, j) => this.shade(ARM, S8[j] * 0.9), this.shade(ARM2, 0.7));
      this.loft(solid, [XS, XR], () => ocz(-SH, -BH, zc, BW, 0.1), (i, j) => this.shade(ARM2, S8[j] * 0.9), this.shade(ARM2, 0.6));
      this.panels(solid, glow, rnd, [XR, BH, zc - (BW - 0.1)], [1, 0, 0], [0, 0, 1], [0, 1, 0], XS - XR, 2 * (BW - 0.1), 0.78, 0.4, ARM, o);
      this.panels(solid, glow, rnd, [XR, -BH, zc - (BW - 0.1)], [1, 0, 0], [0, 0, 1], [0, -1, 0], XS - XR, 2 * (BW - 0.1), 0.78, 0.4, this.shade(ARM2, 0.8), o);
      [1, -1].forEach((e) => { const zf = zc + e * BW; // e = +1 the face toward +z
        this.panels(solid, glow, rnd, [XR, SH + 0.1, zf], [1, 0, 0], [0, 1, 0], [0, 0, e], XS - XR, BH - SH - 0.2, 0.78, 0.22, e > 0 ? ARM : this.shade(ARM, 0.9), o);
        this.panels(solid, glow, rnd, [XR, -BH + 0.1, zf], [1, 0, 0], [0, 1, 0], [0, 0, e], XS - XR, BH - SH - 0.2, 0.78, 0.22, e > 0 ? ARM2 : this.shade(ARM2, 0.9), o); });
      // OUTER trench: the blade's power bus and coolant return, frames every bay, three access hatches
      B((XS + XR) / 2, 0.05, sd * (BZ + 0.43), XS - XR - 0.2, 0.06, 0.05, COP); B((XS + XR) / 2, -0.06, sd * (BZ + 0.43), XS - XR - 0.2, 0.035, 0.04, RAIL);
      for (let x = XS - 0.4; x > XR + 0.2; x -= 0.78) B(x, 0, sd * (BZ + 0.44), 0.07, 2 * SH + 0.02, 0.1, CORE2);
      [4.2, 2.6, 1.05].forEach((x) => { B(x, 0, sd * (BZ + 0.425), 0.36, 0.2, 0.03, CAP); B(x, 0, sd * (BZ + 0.445), 0.28, 0.13, 0.02, this.shade(CAP, 0.8)); B(x + 0.2, 0, sd * (BZ + 0.44), 0.03, 0.24, 0.03, YEL); });
      // INNER trench, facing the slot: the drive's radiators. Fins stand into the cold gap, the other blade and both shells shade them; the heat main runs along their feet
      B((4.5 + 0.7) / 2, 0, sd * (BZ - 0.425), 3.8, 2 * SH - 0.02, 0.03, DARK);
      for (let q = 0; q < 26; q++) B(4.45 - q * 0.147, 0, sd * (BZ - 0.56), 0.04, 2 * SH - 0.05, 0.28, PALE);
      B((4.5 + 0.3) / 2, -SH - 0.0, sd * (BZ - 0.6), 4.2, 0.07, 0.07, COP); B((4.5 + 0.7) / 2, SH - 0.02, sd * (BZ - 0.68), 3.86, 0.03, 0.04, RAIL);
      [4.5, 3.55, 2.6, 1.65, 0.7].forEach((x) => B(x, 0, sd * (BZ - 0.57), 0.06, 2 * SH + 0.04, 0.3, RAIL));
      // the TIP: the shells close round the core into one armoured head, drawn in to a blunt chisel. A sky-blue seam ring at the shoulder
      this.loft(solid, [XT, XT - 0.45, XS - 0.02], (i) => (i === 0 ? ocz(0.2, -0.26, zc, 0.24, 0.08) : i === 1 ? ocz(0.5, -0.5, zc, 0.44, 0.13) : ocz(BH + 0.035, -BH - 0.035, zc, BW + 0.035, 0.12)), (i, j) => this.shade(ARM, S8[j] * 0.92), this.shade(CAP, 0.7));
      this.loft(solid, [XS + 0.06, XS - 0.12], () => ocz(BH + 0.06, -BH - 0.06, zc, BW + 0.06, 0.13), () => SKY, this.shade(SKY, 0.8));
      this.loft(solid, [XT - 0.43, XT - 0.47], () => ocz(0.515, -0.515, zc, 0.455, 0.135), () => RAIL, RAIL);
      // tip face: an armoured sensor well. A cut-cornered frame round a black recess; in it one cold ranging lens in a ring, two marker lamps, and the braking bell below in its muzzle ring. A stem bar down the middle of the head
      poly(cham(zc - 0.225, zc + 0.225, -0.25, 0.19, 0.07), (u, v, n) => [XT + n, v, u], -0.02, 0.035, CAP, this.shade(CAP, 0.7)); poly(cham(zc - 0.175, zc + 0.175, -0.2, 0.14, 0.05), (u, v, n) => [XT + n, v, u], 0.035, 0.045, DARK, DARK);
      late.push(() => { const yl = 0.045, x0 = XT + 0.045; this.cylX(solid, x0, x0 + 0.03, yl, zc, 0.075, 0.075, 12, ARM2, null, ARM2); this.cylX(solid, x0, x0 + 0.04, yl, zc, 0.055, 0.055, 12, DARK, null, DARK); this.cylX(glow, x0 + 0.04, x0 + 0.046, yl, zc, 0.038, 0.038, 12, COLD, COLD, COLD);
        this.cylX(solid, x0, x0 + 0.03, -0.1, zc, 0.085, 0.085, 12, CAP, null, CAP); this.bthr(solid, x0 + 0.02 + 0.6 * 0.09, -0.1, zc, 1, 0.09, 1, ARM2); });
      // conning tier on the blade roof just behind the head: one slit band under a brow, let into the raked face and both cheeks. Port = the helm, starboard = fire control
      { const f = 0.42, h = 0.2, y0 = BH + 0.02, Ln = Math.hypot(f, h), Bs = [-f / Ln, h / Ln, 0], N = [h / Ln, f / Ln, 0], Az = [0, 0, 1], xf = XS - 0.1, xr = 3.92;
        this.wedge(solid, xf, xr, y0, y0 + h, 0.34, { f, r: 0.02, s: 0.06, zc }, ARM);
        const O = [xf - f * 0.56, y0 + h * 0.56, zc]; this.obox(solid, O, Az, Bs, N, -0.25, 0.25, -0.032, 0.032, -0.02, 0.012, DARK); this.obox(glow, O, Az, Bs, N, -0.22, 0.22, -0.011, 0.011, 0.012, 0.02, COLD);
        this.obox(solid, [O[0] + Bs[0] * 0.055, O[1] + Bs[1] * 0.055, zc], Az, Bs, N, -0.29, 0.29, -0.012, 0.012, -0.02, 0.034, ARM2);
        [1, -1].forEach((e) => { B(4.2, y0 + 0.115, zc + e * 0.3, 0.36, 0.04, 0.03, DARK); this.box(glow, 4.2, y0 + 0.115, zc + e * 0.316, 0.3, 0.015, 0.012, COLD); B(4.2, y0 + 0.146, zc + e * 0.302, 0.42, 0.018, 0.05, ARM2); });
        if (sd < 0) { B(4.22, y0 + h + 0.012, zc, 0.44, 0.024, 0.42, ARM2); for (let i = 0; i < 3; i++) for (let j = 0; j < 3; j++) B(4.1 + i * 0.12, y0 + h + 0.03, zc - 0.13 + j * 0.13, 0.09, 0.012, 0.1, this.shade(CORE, 1.3)); } // port: flush search array
        else { B(4.22, y0 + h + 0.03, zc, 0.22, 0.06, 0.22, CAP); B(4.22, y0 + h + 0.1, zc, 0.1, 0.09, 0.86, RAIL); [1, -1].forEach((e) => { B(4.22, y0 + h + 0.1, zc + e * 0.43, 0.16, 0.13, 0.12, CAP); B(4.305, y0 + h + 0.1, zc + e * 0.43, 0.012, 0.07, 0.07, DARK); }); } } // starboard: the long-base range finder, an armoured head at each end
      // the GUN RIDGE: one armoured ridge down the blade, magazines and hoists inside, rising a step at each gun so the after gun fires over the forward one and both fire over the tip
      { const RWd = 0.41, lv = [[3.5, 0.24]], xe = 0.9;
        lv.forEach((l, k) => { const xf = l[0], h = l[1], hp = k ? lv[k - 1][1] : 0, xg = xf - 0.68, col = k ? ARM : ARM2;
          this.loft(solid, [xf + 0.3, xf, xe, xe - 0.3 - k * 0.25], (i) => ocz(BH + (i === 0 ? hp + 0.03 : i === 3 ? 0.03 : h), BH - 0.03, zc, RWd - (i === 3 ? 0.06 : 0), 0.1), (i, j) => this.shade(i === 0 ? CAP : col, S8[j] * 0.88), this.shade(col, 0.6));
          const xn = k < lv.length - 1 ? lv[k + 1][0] + 0.3 : xe;
          this.panels(solid, glow, rnd, [xn, BH + h, zc - (RWd - 0.1)], [1, 0, 0], [0, 0, 1], [0, 1, 0], xf - xn, 2 * (RWd - 0.1), 0.7, 0.62, col, o);
          [1, -1].forEach((e) => [3.0, 2.0].forEach((x) => { B(x, BH + h / 2 + 0.02, zc + e * (RWd + 0.012), 0.34, 0.12, 0.03, DARK); B(x, BH + 0.07, zc + e * (RWd + 0.02), 0.42, 0.03, 0.04, YEL); })); // magazine hatches in the ridge's flanks
          [2.9, 2.2].forEach((x) => { B(x, BH + h + 0.085, zc, 0.4, 0.02, 0.4, CAP); B(x, BH + h + 0.1, zc, 0.3, 0.02, 0.3, this.shade(CAP, 0.8)); }); }); // shell-loading hatches on the ridge roof, where the gun used to stand
        B(1.6, BH + 0.24 + 0.085, zc, 0.5, 0.03, 0.4, RAIL); for (let q = 0; q < 4; q++) B(1.45 + q * 0.1, BH + 0.24 + 0.105, zc, 0.05, 0.02, 0.34, DARK); } // the magazine's cooling grille
      // the STUB WING: the blade's outer armour drawn out into a short sloped glacis, thick at the root and thin at the edge. It carries the broadside gun clear of the ridge, on its own barbette, and the roll jets at its edge
      { const zr = sd * (BZ + BW - 0.03), SP = 1.12, xs = [4.9, 4.15, -0.55, -1.17], sp = [0.04, SP, SP, 0.67], RT = 0.5, ET = 0.07;
        this.loft(solid, xs, (i) => { const zo = zr + sd * sp[i], e = ET + (RT - ET) * (1 - sp[i] / SP) * 0.0; return [[RT, zr], [ET, zo], [-ET, zo], [-RT, zr], [RT, zr]]; }, (i, j) => this.shade(j === 0 ? ARM : j === 2 ? ARM2 : CAP, [1.02, 0.8, 0.62, 1][j] || 1), ARM2);
        const L = Math.hypot(RT - ET, SP), Bv = [0, -(RT - ET) / L, sd * SP / L], Nv = [0, SP / L, sd * (RT - ET) / L], Bk = [0, (RT - ET) / L, sd * SP / L], Nk = [0, -SP / L, sd * (RT - ET) / L];
        [4.1, 3.5, 2.85, 1.15, 0.3, -0.55].forEach((x) => { this.obox(solid, [x, RT, zr], [1, 0, 0], Bv, Nv, -0.014, 0.014, 0.04, L - 0.03, -0.01, 0.012, RAIL); this.obox(solid, [x, -RT, zr], [1, 0, 0], Bk, Nk, -0.014, 0.014, 0.04, L - 0.03, -0.01, 0.012, RAIL); }); // plate seams across the glacis
        this.obox(solid, [3.18, RT, zr], [1, 0, 0], Bv, Nv, -0.26, 0.26, 0.14, 0.6, 0, 0.02, this.shade(ARM, 1.04)); this.obox(solid, [3.18, RT, zr], [1, 0, 0], Bv, Nv, -0.2, 0.2, 0.2, 0.54, 0.02, 0.032, SKY); // one sky-blue recognition panel a wing
        // plating: a raised field in every bay between the seams, top and under; an armour doubler round the barbette; magazine vents by the root; a position light at each end of the edge beam
        const bg = 0.6 / SP * L, fld = (xa, xb, b0, b1) => { this.obox(solid, [(xa + xb) / 2, RT, zr], [1, 0, 0], Bv, Nv, -(xa - xb) / 2 + 0.07, (xa - xb) / 2 - 0.07, b0, b1, 0, 0.016, this.shade(ARM, 1.035)); this.obox(solid, [(xa + xb) / 2, -RT, zr], [1, 0, 0], Bk, Nk, -(xa - xb) / 2 + 0.07, (xa - xb) / 2 - 0.07, b0, b1, 0, 0.016, this.shade(ARM2, 0.82));
          [[1, b0 + 0.04], [1, b1 - 0.04], [-1, b0 + 0.04], [-1, b1 - 0.04]].forEach((q) => this.obox(solid, [(xa + xb) / 2 + q[0] * ((xa - xb) / 2 - 0.11), RT, zr], [1, 0, 0], Bv, Nv, -0.012, 0.012, q[1] - 0.012, q[1] + 0.012, 0.016, 0.026, RAIL)); };
        fld(4.1, 3.5, 0.5, L - 0.1); fld(2.85, 2.52, 0.12, L - 0.1); fld(1.48, 1.15, 0.12, L - 0.1); fld(1.15, 0.3, 0.5, L - 0.1); fld(0.3, -0.55, 0.12, L - 0.1); fld(3.5, 2.85, 0.66, L - 0.1);
        [[Bv, Nv, RT, ARM2], [Bk, Nk, -RT, this.shade(ARM2, 0.8)]].forEach((q) => { this.obox(solid, [2.0, q[2], zr], [1, 0, 0], q[0], q[1], -0.5, 0.5, bg - 0.5, bg + 0.46, 0, 0.03, q[3]); [[-0.44, bg - 0.44], [0.44, bg - 0.44], [-0.44, bg + 0.4], [0.44, bg + 0.4]].forEach((c) => this.obox(solid, [2.0 + c[0], q[2], zr], [1, 0, 0], q[0], q[1], -0.02, 0.02, c[1] - 0.02, c[1] + 0.02, 0.03, 0.045, RAIL)); });
        this.obox(solid, [0.72, RT, zr], [1, 0, 0], Bv, Nv, -0.3, 0.3, 0.1, 0.42, 0, 0.02, CAP); for (let q = 0; q < 5; q++) this.obox(solid, [0.5 + q * 0.11, RT, zr], [1, 0, 0], Bv, Nv, -0.03, 0.03, 0.14, 0.38, 0.02, 0.032, DARK);
        this.obox(solid, [3.8, RT, zr], [1, 0, 0], Bv, Nv, -0.2, 0.2, 0.12, 0.4, 0, 0.02, CAP); this.obox(solid, [3.8, RT, zr], [1, 0, 0], Bv, Nv, -0.14, 0.14, 0.17, 0.35, 0.02, 0.03, this.shade(CAP, 0.8)); // an access hatch to the wing's jet lines
        [4.0, -0.4].forEach((x) => { B(x, 0, zr + sd * (SP + 0.05), 0.14, 0.07, 0.05, CAP); this.box(glow, x, 0, zr + sd * (SP + 0.08), 0.08, 0.03, 0.012, sd > 0 ? COLD : ION); });
        B((4.15 - 0.55) / 2, 0, zr + sd * (SP + 0.012), 4.7 - 0.1, 2 * ET + 0.04, 0.05, ARM2); B((4.15 - 0.55) / 2, 0, zr + sd * (SP + 0.04), 4.5, 0.05, 0.03, RAIL); // the edge beam
        // the wing gun: an eight-sided barbette stands through the wing, collar on top
        const xg = 2.0, zg = zr + sd * 0.6; poly(oct(0.42), (u, v, n) => [xg + u, n, zg + v], -0.36, 0.36, ARM2, this.shade(ARM2, 0.78));
        const yg = collar(xg, 0.36, zg, 0.3, 0.05, 1); MG('cheavy', xg, yg, zg, 'x', 1, 0.055, GUN);
        const yk = collar(xg, -0.36, zg, 0.3, 0.05, -1); MG('cheavy', xg, yk, zg, 'x', 1, 0.055, GUN, -1); // and its twin under the wing: the barbette is one barrel with a gun at each end
        B(xg, 0.3, zr + sd * 0.1, 0.3, 0.2, 0.3, RAIL); // the shell trunk from the blade's magazine
        sjet(3.6, 0, sd, Math.abs(zr) + SP + 0.03, 0.07); sjet(0.2, 0, sd, Math.abs(zr) + SP + 0.03, 0.07); }
      // manoeuvring jets, each pair on a boss: outboard at the tip, on the roof and under the keel
      vjet(4.72, -BH, zc, -1, 0.065); vjet(1.2, -BH, zc, -1, 0.065); vjet(XS + 0.3, 0.5, zc, 1, 0.05);
      // keel: a strake of frames along the centre of each blade and the under-keel coolant sump
      for (let x = 4.5; x > 0.6; x -= 0.78) B(x, -BH - 0.085, zc, 0.06, 0.03, 0.5, RAIL); B(2.9, -BH - 0.1, zc, 1.3, 0.06, 0.3, CAP); B(2.9, -BH - 0.14, zc, 1.1, 0.03, 0.2, DARK);
    });
    // ================= the clamp block: where the blades meet the body. One thick collar of armour round both roots, gusset knees in the corners of the slot, the throat between them
    B((JX0 + JX1) / 2, 0, 0, JX0 - JX1, 1.0, 2 * (JW - 0.1), CORE);
    this.loft(solid, [JX0, JX1], () => ocz(JH, SH, 0, JW, 0.1), (i, j) => this.shade(ARM, S8[j] * 0.9), this.shade(ARM2, 0.75));
    this.loft(solid, [JX0, JX1], () => ocz(-SH, -JH, 0, JW, 0.1), (i, j) => this.shade(ARM2, S8[j] * 0.9), this.shade(ARM2, 0.6));
    this.panels(solid, glow, rnd, [JX1, JH, -(JW - 0.1)], [1, 0, 0], [0, 0, 1], [0, 1, 0], JX0 - JX1, 2 * (JW - 0.1), 0.75, 0.6, ARM, o);
    this.panels(solid, glow, rnd, [JX1, -JH, -(JW - 0.1)], [1, 0, 0], [0, 0, 1], [0, -1, 0], JX0 - JX1, 2 * (JW - 0.1), 0.75, 0.6, this.shade(ARM2, 0.8), o);
    [1, -1].forEach((sd) => { B((JX0 + JX1) / 2, 0.05, sd * (JW - 0.07), JX0 - JX1 - 0.1, 0.06, 0.05, COP); [JX0 - 0.2, JX1 + 0.2].forEach((x) => B(x, 0, sd * (JW - 0.06), 0.08, 2 * SH + 0.02, 0.1, CORE2));
      // gusset knees: two thick triangular webs, roof and keel, tying each blade's inner face to the block's forward face
      [[SH + 0.04, JH - 0.04, ARM2], [-JH + 0.04, -SH - 0.04, ARM2]].forEach((g) => poly([[JX0 - 0.02, sd * (BZ - BW + 0.02)], [JX0 + 1.05, sd * (BZ - BW + 0.02)], [JX0 + 0.75, sd * (BZ - BW - 0.14)], [JX0 + 0.14, sd * 0.36], [JX0 - 0.02, sd * 0.36]], (u, v, n) => [u, n, v], g[0], g[1], g[2], this.shade(g[2], 0.7)));
      B(JX0 + 0.3, 0, sd * 0.58, 0.5, 2 * SH + 0.1, 0.08, CORE2); });
    // clamp bands: two heavy armour straps right round the block, roof and keel, bolted down every few metres. With the tie gone they are what holds the prongs
    [JX0 - 0.13, JX1 + 0.13].forEach((x) => [1, -1].forEach((up) => { B(x, up * (JH + 0.1), 0, 0.2, 0.07, 2 * (JW - 0.12), ARM2); B(x, up * (JH + 0.14), 0, 0.1, 0.03, 2 * (JW - 0.16), CAP);
      for (let z = -1.5; z <= 1.51; z += 0.3) B(x, up * (JH + 0.145), z, 0.15, 0.03, 0.06, RAIL); }));
    // a root shoe over each prong: a thick cut-cornered doubler, roof and keel, where the blade's girder runs into the block
    [1, -1].forEach((sd) => [1, -1].forEach((up) => { poly(cham(-0.28, 0.5, sd * BZ - 0.46, sd * BZ + 0.46, 0.12), (u, v, n) => [JX0 + 0.3 + u, up * n, v], BH + 0.07, BH + 0.11, up > 0 ? ARM2 : this.shade(ARM2, 0.8), this.shade(ARM2, 0.6));
      [[0.36, 0.3], [0.36, -0.3]].forEach((q) => B(JX0 + 0.3 + q[0], up * (BH + 0.115), sd * BZ + q[1], 0.05, 0.03, 0.05, RAIL)); }));
    // the throat's frame: an eight-sided armoured ring on the block's face round the projector, four struts to the gussets
    poly(oct(0.5), (u, v, n) => [JX0 + n, v * 0.78, u], 0.03, 0.09, CAP, this.shade(CAP, 0.7)); poly(oct(0.4), (u, v, n) => [JX0 + n, v * 0.78, u], 0.09, 0.12, RAIL, this.shade(RAIL, 0.8));
    [1, -1].forEach((sd) => [1, -1].forEach((up) => B(JX0 + 0.1, up * 0.25, sd * 0.47, 0.12, 0.07, 0.22, ARM2)));
    // the throat: the hold beam's projector stands on the block's face at the head of the slot, in its own coil rings
    B(JX0 + 0.02, 0, 0, 0.06, 0.9, 0.74, DARK);
    late.push(() => { const r = 0.26; this.cylX(solid, JX0, JX0 + 0.5, 0, 0, r, r, 16, CAP, DARK, DARK); this.cylX(solid, JX0 + 0.5, JX0 + 0.6, 0, 0, r + 0.05, r - 0.05, 16, ARM2, null, DARK); this.cylX(solid, JX0 + 0.58, JX0 + 0.605, 0, 0, r - 0.1, r - 0.1, 16, DARK, DARK, DARK); this.cylX(glow, JX0 + 0.58, JX0 + 0.612, 0, 0, r - 0.045, r - 0.045, 16, ION, null, null);
      [0.16, 0.34].forEach((d) => { this.cylX(solid, JX0 + d + 0.04, JX0 + d - 0.04, 0, 0, r + 0.07, r + 0.07, 16, PALE, PALE, PALE); this.cylX(glow, JX0 + d + 0.012, JX0 + d - 0.012, 0, 0, r + 0.08, r + 0.08, 16, ION, null, null); }); });
    // pulse guns: one on the block's roof on the centreline, its twin mirrored under the keel. Between them they cover the whole sky round the joint, the ship's weakest point
    { const yp = collar(-0.5, JH + 0.07, 0, 0.25, 0.06, 1); MG('cpulse', -0.5, yp, 0, 'x', 1, 0.045, GUN); B(0.0, JH + 0.085, 0, 0.3, 0.02, 0.18, RAIL);
      const yk = collar(-0.5, -JH - 0.07, 0, 0.25, 0.06, -1); MG('cpulse', -0.5, yk, 0, 'x', 1, 0.045, GUN, -1); B(0.0, -JH - 0.085, 0, 0.3, 0.02, 0.18, RAIL); }
    // the block's shoulders, over the blade roots: a flush magazine hatch and a cooling grille each
    [1, -1].forEach((sd) => { B(-0.55, JH + 0.085, sd * BZ, 0.6, 0.02, 0.5, CAP); B(-0.55, JH + 0.1, sd * BZ, 0.46, 0.02, 0.36, this.shade(CAP, 0.8)); for (let q = 0; q < 4; q++) B(-0.08 + q * 0.07, JH + 0.09, sd * BZ, 0.035, 0.02, 0.36, DARK);
      // keel: the regiment's drop doors, one under each shoulder of the block, shut; hazard sill, hinges. Clear of every heavy gun
      B(-0.45, -JH - 0.085, sd * 1.12, 0.95, 0.03, 0.66, RAIL); B(-0.45, -JH - 0.105, sd * 1.12, 0.85, 0.02, 0.56, ARM2); [0.3, -0.3].forEach((dx) => B(-0.45 + dx, -JH - 0.1, sd * 1.43, 0.1, 0.04, 0.06, CAP));
      this.hazard(solid, [-0.875, -JH - 0.105, sd * 0.8 - (sd > 0 ? 0 : 0.05)], [1, 0, 0], [0, 0, 1], [0, -1, 0], 0.85, 0.05, 12, YEL, DARK); });
    // ================= the after-body: all drive. The block's section swells into it; its armour is one field of sky blue, the only colour on the ship
    this.loft(solid, [JX1 + 0.03, JX1 - 1.0, AX1], (i) => (i === 0 ? ocz(JH - 0.02, -JH + 0.02, 0, JW - 0.02, 0.1) : ocz(AH, -AH, 0, AW, 0.3)), (i, j) => this.shade(SKY, S8[j] * 0.86), this.shade(CORE, 0.9));
    { const xa = JX1 - 1.0, xb = AX1 + 0.3;
      this.panels(solid, glow, rnd, [xb, AH, -(AW - 0.3)], [1, 0, 0], [0, 0, 1], [0, 1, 0], xa - xb, 2 * (AW - 0.3), 0.8, 0.8, SKY, o);
      this.panels(solid, glow, rnd, [xb, -AH, -(AW - 0.3)], [1, 0, 0], [0, 0, 1], [0, -1, 0], xa - xb, 2 * (AW - 0.3), 0.8, 0.8, this.shade(SKY2, 0.75), o);
      this.loft(solid, [xa + 0.07, xa - 0.07], () => ocz(AH + 0.03, -AH - 0.03, 0, AW + 0.03, 0.31), () => ARM, this.shade(ARM, 0.8)); // a white seam ring at the knuckle
      [1, -1].forEach((sd) => { // flank: hung plates above and below a dark service band; the band carries the propellant main, three valve chests and the drive's inspection doors
        [[0.22, AH - 0.3, SKY], [-(AH - 0.3), -0.22, SKY2]].forEach((b) => this.panels(solid, glow, rnd, [xb, b[0], sd * AW], [1, 0, 0], [0, 1, 0], [0, 0, sd], xa - 0.1 - xb, b[1] - b[0], 0.8, 0.34, sd > 0 ? b[2] : this.shade(b[2], 0.9), o));
        B((xa + xb) / 2 - 0.05, 0, sd * (AW + 0.012), xa - xb - 0.2, 0.4, 0.03, CORE); B((xa + xb) / 2 - 0.05, 0.1, sd * (AW + 0.05), xa - xb - 0.4, 0.07, 0.07, COP);
        [-2.7, -3.3, -3.9].forEach((x) => { B(x, -0.06, sd * (AW + 0.05), 0.3, 0.22, 0.08, CAP); B(x, -0.06, sd * (AW + 0.095), 0.2, 0.12, 0.02, DARK); B(x + 0.36, -0.08, sd * (AW + 0.04), 0.26, 0.2, 0.04, ARM2); });
        // the after WINGLET: a long low strake in the after-body's blue, from the clamp block to the stern. It carries the stern's roll jets far out, where they have leverage, and shades the valve chests
        { const SP = 0.5, RT = 0.3, ET = 0.07, xs = [-1.2, -2.2, -4.15, -4.5], zs = [JW - 0.03, AW - 0.03, AW - 0.03, AW - 0.03], sp = [AW - JW + SP, SP, SP, 0.3];
          this.loft(solid, xs, (i) => { const zr = sd * zs[i], zo = zr + sd * sp[i]; return [[RT, zr], [ET, zo], [-ET, zo], [-RT, zr], [RT, zr]]; }, (i, j) => this.shade(j === 0 ? SKY : j === 2 ? SKY2 : this.shade(SKY2, 0.8), [1.02, 0.8, 0.62, 1][j] || 1), SKY2);
          const L = Math.hypot(RT - ET, SP), Bv = [0, -(RT - ET) / L, sd * SP / L], Nv = [0, SP / L, sd * (RT - ET) / L];
          [[-2.25, AW], [-2.9, AW], [-3.55, AW], [-4.15, AW]].forEach((q) => this.obox(solid, [q[0], RT, sd * (q[1] - 0.03)], [1, 0, 0], Bv, Nv, -0.012, 0.012, 0.03, L - 0.02, -0.01, 0.01, this.shade(SKY2, 0.55)));
          B(-3.2, 0, sd * (AW - 0.03 + SP + 0.01), 1.85, 2 * ET + 0.03, 0.04, ARM2); sjet(-3.6, 0, sd, AW - 0.03 + SP + 0.02, 0.065); }
        sjet(-4.25, 0.5, sd, AW, 0.085); sjet(-4.25, -0.5, sd, AW, 0.085); vjet(-2.55, AH, sd * 1.3, 1, 0.07); vjet(-2.55, -AH, sd * 1.3, -1, 0.07); vjet(-1.75, -0.74, sd * 1.25, -1, 0.06); });
      // the name, in white on the sky-blue upper plate
      late.push(() => { const h = 0.15, str = 'SHIV', w = str.length * 6 * (h / 7), xl = -2.6; [1, -1].forEach((sd) => this.lettering(solid, str, sd > 0 ? [xl - w, 0.2, AW + 0.092] : [xl, 0.2, -(AW + 0.092)], [sd, 0, 0], [0, 1, 0], [0, 0, sd], h, PALE)); }); }
    // the after gun: on its own barbette on the after-body, covering the retreat. Reactor hatches and the drive's trunk ahead of it
    this.wedge(solid, -2.65, -4.1, AH - 0.02, AH + 0.3, 0.6, { f: 0.3, r: 0.34, s: 0.1 }, ARM);
    { const yg = collar(-3.4, AH + 0.3, 0, 0.3, 0.05, 1); MG('cheavy', -3.4, yg, 0, 'x', -1, 0.055, GUN); B(-3.9, AH + 0.305, 0, 0.12, 0.012, 0.6, DARK); B(-2.95, AH + 0.31, 0, 0.14, 0.02, 0.22, RAIL); }
    // and its twin under the after-body, mirrored, but trained forward: it shoots ahead under the hull while the upper gun covers the retreat
    this.loft(solid, [-2.65, -2.95, -3.76, -4.1], (i) => ((i === 0 || i === 3) ? ocz(-AH + 0.04, -AH - 0.03, 0, 0.5, 0.02) : ocz(-AH + 0.04, -AH - 0.3, 0, 0.6, 0.1)), (i, j) => this.shade(SKY2, S8[j] * 0.75), this.shade(SKY2, 0.6));
    { const yg = collar(-3.4, -AH - 0.3, 0, 0.3, 0.05, -1); MG('cheavy', -3.4, yg, 0, 'x', 1, 0.055, GUN, -1); B(-2.9, -AH - 0.305, 0, 0.12, 0.012, 0.6, DARK); }
    [1, -1].forEach((sd) => { B(-3.3, AH + 0.1, sd * 1.15, 0.9, 0.05, 0.5, ARM2); for (let q = 0; q < 5; q++) B(-3.62 + q * 0.16, AH + 0.135, sd * 1.15, 0.07, 0.03, 0.42, DARK); }); // reactor vents either side of the barbette
    B(-2.05, AH - 0.2, 0, 0.5, 0.3, 0.3, RAIL);
    [1, -1].forEach((sd) => { // UNDERSIDE of the after-body: a propellant tank faired into the keel each side of the gun hump, strapped, with a filling point; heat exchangers under each cowl; drive access hatches; mooring points
      this.loft(solid, [-2.3, -2.5, -4.2, -4.4], (i) => ((i === 0 || i === 3) ? ocz(-AH + 0.03, -AH - 0.03, sd * 1.12, 0.3, 0.02) : ocz(-AH + 0.03, -AH - 0.2, sd * 1.12, 0.36, 0.1)), (i, j) => this.shade(SKY2, S8[j] * 0.72), this.shade(SKY2, 0.55));
      [-2.75, -3.35, -3.95].forEach((x) => B(x, -AH - 0.11, sd * 1.12, 0.08, 0.22, 0.76, ARM2)); B(-3.05, -AH - 0.21, sd * 1.12, 0.16, 0.03, 0.16, CAP); B(-3.05, -AH - 0.225, sd * 1.12, 0.09, 0.02, 0.09, YEL);
      B(-4.62, -AH + 0.0, sd * 1.26, 0.3, 0.2, 0.9, CAP); for (let q = 0; q < 6; q++) B(-4.62, -AH - 0.1, sd * 1.26 - 0.35 + q * 0.14, 0.24, 0.03, 0.06, DARK);
      B(-2.48, -AH - 0.09, sd * 0.5, 0.26, 0.03, 0.4, CAP); B(-2.48, -AH - 0.105, sd * 0.5, 0.18, 0.03, 0.3, this.shade(SKY2, 0.7));
      [-2.4, -4.3].forEach((x) => { B(x, -AH - 0.09, sd * 1.62, 0.14, 0.05, 0.14, CAP); B(x, -AH - 0.12, sd * 1.62, 0.05, 0.05, 0.05, YEL); }); });
    B(-2.3, -AH - 0.1, 0, 0.5, 0.1, 0.3, RAIL); B(-4.3, -AH - 0.09, 0, 0.3, 0.03, 0.5, ARM2); B(-4.3, -AH - 0.105, 0, 0.2, 0.02, 0.4, this.shade(CORE, 1.3)); // the shell trunk to the belly gun; a flush search array looking down
    [1, -1].forEach((sd) => { // drive access hatches forward of the vents, heat exchangers over each cowl, frames at both ends of the roof, a white recognition bar
      B(-2.48, AH + 0.09, sd * 1.05, 0.34, 0.03, 0.66, CAP); B(-2.48, AH + 0.105, sd * 1.05, 0.26, 0.03, 0.56, SKY2); [0.2, -0.2].forEach((dz) => B(-2.3, AH + 0.1, sd * 1.05 + dz, 0.05, 0.04, 0.08, RAIL));
      B(-4.32, AH + 0.09, sd * 1.0, 0.34, 0.04, 1.2, CAP); for (let q = 0; q < 8; q++) B(-4.32, AH + 0.12, sd * 1.0 - 0.49 + q * 0.14, 0.28, 0.03, 0.06, DARK);
      B(-3.3, AH + 0.09, sd * 0.72, 1.3, 0.02, 0.07, ARM); B(-3.3, -AH - 0.09, sd * 0.72, 1.3, 0.02, 0.07, ARM2);
      B(-2.3, AH + 0.08, sd * 0.38, 0.06, 0.04, 0.3, RAIL); });
    B(-2.48, AH + 0.09, 0, 0.3, 0.03, 0.5, ARM); B(-2.48, AH + 0.105, 0, 0.2, 0.02, 0.4, this.shade(CORE, 1.3)); // the after search array, flush // the shell trunk from the block up to the after magazine
    // ================= the stern: a working face. A white transom frame round a black thrust bulkhead; THREE big drives abreast, each in its own white armoured cowl with a seam ring and a sky-blue trim band,
    // each on a collar with four steering rams and heat petals; four tiny cruise engines in the notches between the cowls, top and bottom
    this.loft(solid, [AX1 + 0.06, AX1 - 0.1], () => ocz(AH + 0.04, -AH - 0.04, 0, AW + 0.04, 0.32), () => ARM, this.shade(DARK, 1.2));
    [0, 1, -1].forEach((sd) => { const z = sd * 1.26, XC = AX1 - 0.62, CWd = 0.6;
      this.loft(solid, [AX1 + 0.45, AX1 - 0.02, XC + 0.12, XC], (i) => (i === 0 ? ocz(AH + 0.02, -AH - 0.02, z, CWd + 0.02, 0.3) : i === 3 ? ocz(0.72, -0.72, z, CWd - 0.07, 0.24) : ocz(0.8, -0.8, z, CWd, 0.26)), (i, j) => this.shade(ARM, S8[j] * 0.9), this.shade(CORE, 0.9));
      this.loft(solid, [AX1 - 0.2, AX1 - 0.3], () => ocz(0.825, -0.825, z, CWd + 0.025, 0.27), () => SKY, this.shade(SKY, 0.8));
      B(XC - 0.02, 0, z, 0.06, 1.2, 0.9, DARK); late.push(() => { this.engine(solid, glow, XC - 0.02, 0, z, 0.47, 0.9, ENG, JET); this.cylX(solid, XC + 0.02, XC - 0.2, 0, z, 0.53, 0.53, 18, RAIL, null, null); this.cylX(solid, XC - 0.34, XC - 0.42, 0, z, 0.5, 0.5, 18, ARM2, null, null);
      for (let k = 0; k < 8; k++) { const an = k / 8 * 6.2832 + 0.3927; B(XC - 0.52, Math.sin(an) * 0.5, z + Math.cos(an) * 0.5, 0.16, 0.07, 0.07, CAP); }
      for (let k = 0; k < 4; k++) { const an = k / 4 * 6.2832 + 0.785; B(XC - 0.16, Math.sin(an) * 0.47, z + Math.cos(an) * 0.47, 0.42, 0.05, 0.05, PALE); } });
      if (sd) [1, -1].forEach((up) => { B(AX1 - 0.13, up * 0.68, sd * 0.63, 0.12, 0.3, 0.26, RAIL); late.push(() => { this.engine(solid, glow, AX1 - 0.16, up * 0.47, sd * 0.63, 0.085, 0.18, ENG, JET); this.cylX(solid, AX1 - 0.16, AX1 - 0.23, up * 0.47, sd * 0.63, 0.11, 0.11, 12, ARM2, null, null); }); }); });
    [solid, glow].forEach((bf) => { for (let i = 1; i < bf.p.length; i += 3) bf.p[i] *= F; }); late.forEach((f) => f());
    return { solid, glow };
  }
  buildHomeward(lift) { // the Collective's Homeward: the ship of the line and prize-taker. It cannot turn, so it sails between two enemies and fires both flanks: heavy guns to break, pulse guns to cripple, hold beam and two regiments to take.
    // The wall: the Barricade's language stood on edge. A tall narrow dark core, an armoured roof shell and keel shell reaching ahead of it to a blade stem, and each flank a gun wall of hung plates in two decks:
    // heavy quads on the upper deck, pulse guns on the lower, set chequerwise so no two guns share a frame; an open gallery between the decks with the hangar in it. Three drives stacked at the stern
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, rnd = this.rng(7310);
    const ARM = this.lin('#c9cbc8'), ARM2 = this.lin('#a9acab'), CORE = this.lin('#2a2d31'), CORE2 = this.lin('#383c41'), RAIL = this.lin('#3b3f44'), DARK = this.lin('#141518'), SKY = this.lin('#5fb4e6'), SKY2 = this.lin('#4b9fd2'), COP = this.lin('#8a5a3a');
    const GUN = this.lin('#8e9193'), ENG = this.lin('#3a3c3f'), JET = this.lin('#eef3ff'), COLD = this.lin('#dfe9ff'), ION = this.lin('#8fd0ff'), YEL = this.lin('#b9952a'), PALE = this.lin('#d6d8d4'), CAP = this.lin('#8b8e90');
    const o = { riv: 1, course: 1 };
    const oc = (y1, y0, w, c) => [[y1 - c, -w], [y1, -(w - c)], [y1, w - c], [y1 - c, w], [y0 + c, w], [y0, w - c], [y0, -(w - c)], [y0 + c, -w], [y1 - c, -w]], S8 = [1.08, 1.0, 1.08, 0.94, 0.72, 0.58, 0.72, 0.94];
    const B = (x, y, z, sx, sy, sz, c) => this.box(solid, x, y, z, sx, sy, sz, c);
    const poly = (pts, map, n0, n1, cf, ce) => { const a = pts.map((p) => map(p[0], p[1], n0)), b = pts.map((p) => map(p[0], p[1], n1)), n = pts.length;
      for (let i = 1; i < n - 1; i++) { this.tri(solid, a[0], a[i], a[i + 1], this.shade(cf, 0.6)); this.tri(solid, b[0], b[i], b[i + 1], cf); }
      for (let i = 0; i < n; i++) this.quad(solid, a[i], a[(i + 1) % n], b[(i + 1) % n], b[i], ce); };
    const cham = (u0, u1, v0, v1, c) => [[u0 + c, v0], [u1 - c, v0], [u1, v0 + c], [u1, v1 - c], [u1 - c, v1], [u0 + c, v1], [u0, v1 - c], [u0, v0 + c]];
    const oct = (r) => { const p = []; for (let q = 0; q < 8; q++) p.push([Math.cos(q * 0.7854 + 0.3927) * r, Math.sin(q * 0.7854 + 0.3927) * r]); return p; };
    const collar = (x, y, z, r, h, up) => { poly(oct(r + 0.09), (u, v, n) => [x + u, y + up * n, z + v], -0.03, h, ARM2, this.shade(ARM2, 0.8)); poly(oct(r), (u, v, n) => [x + u, y + up * n, z + v], h, h + 0.05, RAIL, this.shade(RAIL, 0.8)); return y + up * (h + 0.05); };
    const CW = 0.8, CY = 2.0, CX0 = 6.0, CX1 = -5.5;                 // the core: 72 m wide, 180 m tall
    const RW = 1.3, RY0 = 2.05, RY1 = 2.62, RX0 = 6.95, RX1 = -5.35; // the roof shell; the keel shell mirrors it
    const W0 = 1.85, W1 = 1.58; // the brow's two wider tiers
    const PZ0 = 1.02, PZ1 = 1.26, D0 = 0.36, D1 = 1.9;               // flank armour inner and outer face; a gun deck runs from D0 to D1 above and below the gallery
    const sjet = (x, y, sd, z, k) => { B(x, y, sd * (z + 0.06), 4.2 * k, 3 * k, 0.14, ARM2); this.wthr(solid, x, y, sd * (z + 0.13), sd, k, 2, ARM2); };
    const vjet = (x, y, z, up, k) => { B(x, y + up * 0.06, z, 3.2 * k, 0.12, 2.4 * k, ARM2); this.vthr(solid, x, y + up * 0.12, z, up, k, ARM2); };
    // a hung flank plate: thick armour standing off the core on brackets, a stepped inner field, a service panel and a vent let into it
    const fplate = (x0, x1, y0, y1, sd, col, kind) => { poly(cham(x0, x1, y0, y1, 0.2), (u, v, n) => [u, v, sd * n], PZ0, PZ1, sd > 0 ? col : this.shade(col, 0.9), this.shade(col, 0.62));
      [x0 + 0.32, x1 - 0.32].forEach((x) => [y0 + 0.28, y1 - 0.28].forEach((y) => B(x, y, sd * (CW + PZ0) / 2, 0.2, 0.2, PZ0 - CW + 0.04, CORE2)));
      const w = x1 - x0, h = y1 - y0, zf = sd * (PZ1 + 0.012);
      poly(cham(x0 + 0.14, x1 - 0.14, y0 + 0.14, y1 - 0.14, 0.14), (u, v, n) => [u, v, sd * n], PZ1 - 0.01, PZ1 + 0.02, this.shade(col, sd > 0 ? 1.04 : 0.94), this.shade(col, 0.7));
      [[x0 + 0.24, y0 + 0.24], [x1 - 0.24, y0 + 0.24], [x0 + 0.24, y1 - 0.24], [x1 - 0.24, y1 - 0.24]].forEach((q) => B(q[0], q[1], sd * (PZ1 + 0.025), 0.05, 0.05, 0.02, RAIL));
      if (kind === 'vent') { B(x0 + w * 0.3, y0 + h * 0.5, sd * (PZ1 + 0.03), w * 0.3, h * 0.5, 0.03, DARK); for (let k = 0; k < 6; k++) B(x0 + w * 0.3, y0 + h * (0.3 + k * 0.08), sd * (PZ1 + 0.045), w * 0.27, h * 0.035, 0.03, ARM2);
        B(x0 + w * 0.72, y0 + h * 0.5, sd * (PZ1 + 0.03), w * 0.2, h * 0.3, 0.03, this.shade(col, 0.85)); B(x0 + w * 0.72, y0 + h * 0.5, sd * (PZ1 + 0.045), w * 0.13, h * 0.2, 0.02, this.shade(col, 0.98)); }
      if (kind === 'band') B(x0 + 0.52, (y0 + y1) / 2, sd * (PZ1 + 0.03), 0.34, h - 0.56, 0.024, SKY);
      if (kind === 'hatch') { [0.3, 0.7].forEach((f) => { B(x0 + w * f, y0 + h * 0.5, sd * (PZ1 + 0.03), w * 0.2, h * 0.34, 0.03, this.shade(col, 0.85)); B(x0 + w * f, y0 + h * 0.5, sd * (PZ1 + 0.045), w * 0.14, h * 0.24, 0.02, this.shade(col, 0.98)); B(x0 + w * f, y0 + h * 0.3, sd * (PZ1 + 0.05), w * 0.2, 0.03, 0.03, YEL); }); } };
    // ---- the core
    const HX0 = 0.45, HX1 = 2.65, HY0 = -0.3, HY1 = 0.8, HXC = (HX0 + HX1) / 2, HLW = HX1 - HX0, YL = 0.95; // the through hangar: a hole right across the core, open on both flanks
    [[CX1, -CY, HX0 - CX1, 2 * CY], [HX1, -CY, CX0 - HX1, 2 * CY], [HX0, HY1, HLW, CY - HY1], [HX0, -CY, HLW, HY0 + CY]].forEach((q) => { B(q[0] + q[2] / 2, q[1] + q[3] / 2, 0, q[2], q[3], 2 * CW, CORE);
      [1, -1].forEach((sd) => this.panels(solid, glow, rnd, [q[0], q[1], sd * CW], [1, 0, 0], [0, 1, 0], [0, 0, sd], q[2], q[3], 0.8, 0.5, sd > 0 ? CORE2 : this.shade(CORE2, 0.85), o)); });
    // necks: two continuous webs carry the shells
    [1, -1].forEach((up) => B((CX0 + CX1) / 2 + 0.2, up * (CY + RY0) / 2, 0, CX0 - CX1 + 0.4, RY0 - CY + 0.1, 2 * CW - 0.4, this.shade(CORE, 0.8)));
    // ---- roof shell and keel shell: one long armoured shell each, reaching ahead of the core
    [1, -1].forEach((up) => { const Y1 = up > 0 ? RY1 : -RY0, Y0 = up > 0 ? RY0 : -RY1, col = up > 0 ? ARM : ARM2, yo = up > 0 ? RY1 : -RY1;
      // the shell overhangs the gun decks as a brow, widest at the bow, stepping in twice toward the stern: from above the ship is three tiers, in section an I-girder
      const TW = [0, W0, W0, W1, W1, RW, RW], segs = [[3.0, RX0 - 1.5, W0], [-2.4, 2.8, W1], [RX1, -2.6, RW]];
      this.loft(solid, [RX0, RX0 - 1.5, 3.0, 2.8, -2.4, -2.6, RX1], (i) => (i === 0 ? oc(Y1 - (up > 0 ? 0.2 : 0.1), Y0 + (up > 0 ? 0.1 : 0.2), 0.42, 0.08) : oc(Y1, Y0, TW[i], 0.2)), (i, j) => this.shade(col, S8[j] * (i === 0 ? 0.95 : 0.85)), this.shade(ARM2, 0.7));
      segs.forEach((g) => { this.panels(solid, glow, rnd, [g[0], yo, -(g[2] - 0.2)], [1, 0, 0], [0, 0, 1], [0, up, 0], g[1] - g[0], 2 * (g[2] - 0.2), 1.1, 0.8, up > 0 ? col : this.shade(col, 0.75), o);
        [1, -1].forEach((sd) => this.panels(solid, glow, rnd, [g[0], Y0 + 0.2, sd * g[2]], [1, 0, 0], [0, 1, 0], [0, 0, sd], g[1] - g[0], RY1 - RY0 - 0.4, 1.1, 0.17, sd > 0 ? col : this.shade(col, 0.9), o)); });
      [1, -1].forEach((sd) => { B(4.9, (Y0 + Y1) / 2, sd * (W0 + 0.02), 0.3, RY1 - RY0 - 0.42, 0.03, SKY); // a sky-blue band on each shell near the bow
        // knees in the gaps between the bays carry the brow from the core
        [[5.82, 1.3], [2.9, W1], [0.2, W1], [-2.5, RW]].forEach((k) => poly([[RY0 + 0.02, CW - 0.02], [RY0 + 0.02, k[1] - 0.1], [RY0 - 0.14, k[1] - 0.1], [RY0 - 1.0, CW + 0.12], [RY0 - 1.0, CW - 0.02]], (u, v, n) => [n, up * u, sd * v], k[0] - 0.06, k[0] + 0.06, RAIL, this.shade(RAIL, 0.75)));
        sjet(4.2, (Y0 + Y1) / 2, sd, W0, 0.085); sjet(-4.6, (Y0 + Y1) / 2, sd, RW, 0.085); vjet(4.6, yo, sd * 1.3, up, 0.08); vjet(-4.7, yo, sd * 0.85, up, 0.08); }); });
    // ---- the stem: a blade of armour down the bow, in two pieces, joining roof shell to keel shell ahead of the core. The hold beam looks out through the gap between them
    [1, -1].forEach((up) => { poly([[CX0 - 0.1, up * (RY0 + 0.04)], [RX0 - 0.02, up * (RY0 + 0.04)], [6.45, up * 0.7], [CX0 - 0.1, up * 0.7]], (u, v, n) => [u, v, n], -0.3, 0.3, up > 0 ? ARM : ARM2, this.shade(ARM2, up > 0 ? 0.85 : 0.7));
      poly([[CX0 + 0.05, up * (RY0 - 0.1)], [6.6, up * (RY0 - 0.1)], [6.3, up * 0.95], [CX0 + 0.05, up * 0.95]], (u, v, n) => [u, v, n], -0.33, 0.33, RAIL, this.shade(RAIL, 0.8)); // its backing frame
      [1.75, 1.3].forEach((y) => B(6.3, up * y, 0, 0.5, 0.05, 0.66, CORE2)); });
    { const r = 0.42; B(CX0 + 0.02, 0, 0, 0.06, 1.3, 1.3, DARK); this.cylX(solid, CX0, CX0 + 0.5, 0, 0, r, r, 18, CAP, DARK, DARK); this.cylX(solid, CX0 + 0.5, CX0 + 0.62, 0, 0, r + 0.07, r - 0.06, 18, ARM2, null, DARK);
      this.cylX(solid, CX0 + 0.6, CX0 + 0.63, 0, 0, r - 0.12, r - 0.12, 18, DARK, DARK, DARK); this.cylX(glow, CX0 + 0.6, CX0 + 0.635, 0, 0, r - 0.06, r - 0.06, 18, ION, null, null);
      [0.16, 0.34].forEach((d) => { this.cylX(solid, CX0 + d + 0.04, CX0 + d - 0.04, 0, 0, r + 0.09, r + 0.09, 18, PALE, PALE, PALE); this.cylX(glow, CX0 + d + 0.012, CX0 + d - 0.012, 0, 0, r + 0.1, r + 0.1, 18, ION, null, null); });
      [1, -1].forEach((sd) => [0.42, -0.42].forEach((y) => { B(CX0 + 0.1, y, sd * 0.56, 0.2, 0.3, 0.3, CAP); this.bthr(solid, CX0 + 0.2 + 0.6 * 0.22, y, sd * 0.56, 1, 0.22, 1, CAP); })); } // four braking bells round the projector
    // ---- the flanks: two gun decks and the gallery between them
    const UG = [4.3, -1.15], LG = [1.55, -3.9], cuts = [[3.0, 5.65], [0.3, 2.8], [-2.4, 0.1], [-5.1, -2.6]];
    [1, -1].forEach((sd) => {
      fplate(cuts[0][0], cuts[0][1], D0, D1, sd, ARM, 'gun'); fplate(cuts[1][0], cuts[1][1], YL, D1, sd, ARM, 'band'); fplate(cuts[2][0], cuts[2][1], D0, D1, sd, ARM, 'gun'); fplate(cuts[3][0], cuts[3][1], D0, D1, sd, ARM, 'vent');
      fplate(cuts[0][0], cuts[0][1], -D1, -D0, sd, ARM2, 'hatch'); fplate(cuts[1][0], cuts[1][1], -D1, -D0, sd, ARM2, 'gun'); fplate(cuts[2][0], cuts[2][1], -D1, -D0, sd, ARM2, 'vent'); fplate(cuts[3][0], cuts[3][1], -D1, -D0, sd, ARM2, 'gun');
      // upper deck: heavy quads. The armour swells into a stepped cut-cornered boss, the gun turns in an eight-sided collar let into it, its shell trunk comes through from the core
      UG.forEach((x) => { const yc = (D0 + D1) / 2, M = (u, v, n) => [x + u, yc + v, sd * n];
        poly(cham(-0.98, 0.98, -0.66, 0.66, 0.3), M, PZ1, PZ1 + 0.09, this.shade(ARM, 0.93), this.shade(ARM, 0.6)); poly(cham(-0.84, 0.84, -0.58, 0.58, 0.26), M, PZ1 + 0.09, PZ1 + 0.18, sd > 0 ? ARM : this.shade(ARM, 0.9), this.shade(ARM, 0.65));
        poly(oct(0.56), M, PZ1 + 0.18, PZ1 + 0.26, RAIL, this.shade(RAIL, 0.8)); poly(oct(0.46), M, PZ1 + 0.26, PZ1 + 0.3, CAP, this.shade(CAP, 0.8));
        B(x, yc, sd * (CW + PZ0) / 2, 0.6, 0.44, PZ0 - CW + 0.04, COP); this.mountGun(solid, glow, 'wcquad', x, yc, sd * (PZ1 + 0.3), 'z', sd, 0.07, GUN); });
      // lower deck: pulse guns, each in a faired blister the height of the deck
      LG.forEach((x) => { const yc = -(D0 + D1) / 2, M = (u, v, n) => [x + u, yc + v, sd * n];
        poly(cham(-0.8, 0.8, -0.6, 0.6, 0.34), M, PZ1, PZ1 + 0.1, this.shade(ARM2, 0.95), this.shade(ARM2, 0.6)); poly(cham(-0.62, 0.62, -0.48, 0.48, 0.28), M, PZ1 + 0.1, PZ1 + 0.2, sd > 0 ? ARM2 : this.shade(ARM2, 0.9), this.shade(ARM2, 0.65));
        poly(oct(0.4), M, PZ1 + 0.2, PZ1 + 0.26, RAIL, this.shade(RAIL, 0.8)); poly(oct(0.32), M, PZ1 + 0.26, PZ1 + 0.29, CAP, this.shade(CAP, 0.8));
        B(x, yc, sd * (CW + PZ0) / 2, 0.5, 0.36, PZ0 - CW + 0.04, COP); this.mountGun(solid, glow, 'wcpulse', x, yc, sd * (PZ1 + 0.29), 'z', sd, 0.055, GUN); });
      // the gallery: an open walk between the decks the length of the ship. Deck and deckhead, a frame every bay, the power bus and the coolant main, the name
      B((5.65 - 5.1) / 2, -D0 + 0.03, sd * (CW + PZ1) / 2, 10.75, 0.06, PZ1 - CW, CORE2); [[-5.1, HX0], [HX1, 5.65]].forEach((g) => B((g[0] + g[1]) / 2, D0 - 0.03, sd * (CW + PZ1) / 2, g[1] - g[0], 0.06, PZ1 - CW, CORE));
      for (let x = 5.5; x > -5.1; x -= 0.9) if (x < HX0 - 0.1 || x > HX1 + 0.1) B(x, 0, sd * (PZ1 - 0.06), 0.08, 2 * D0 - 0.1, 0.12, RAIL);
      [[-5.1, HX0 - 0.1], [HX1 + 0.1, 5.5]].forEach((g) => { B((g[0] + g[1]) / 2, 0.2, sd * (CW + 0.05), g[1] - g[0], 0.07, 0.07, COP); B((g[0] + g[1]) / 2, 0.08, sd * (CW + 0.04), g[1] - g[0], 0.04, 0.05, PALE); });
      // the hangar mouth: an armoured portal round the hole, a landing apron standing out from the wall, hazard sill, approach lights
      { const zo = PZ1 + 0.07, zm = sd * (CW + zo) / 2, zd = zo - CW;
        [HX0 - 0.11, HX1 + 0.11].forEach((x) => { B(x, (HY0 + YL) / 2, zm, 0.26, YL - HY0 + 0.06, zd, ARM2); for (let k = 0; k < 3; k++) this.box(glow, x, HY0 + 0.25 + k * 0.3, sd * (zo + 0.006), 0.05, 0.08, 0.012, COLD); });
        B(HXC, (HY1 + YL) / 2 + 0.02, zm, HLW + 0.48, YL - HY1 + 0.08, zd, ARM2); B(HXC, (HY1 + YL) / 2 + 0.02, sd * (zo + 0.01), HLW - 0.3, 0.05, 0.02, SKY);
        B(HXC, HY0 - 0.05, sd * (PZ1 + 0.2), HLW + 0.3, 0.1, 0.44, ARM2); B(HXC, HY0 - 0.13, sd * (PZ1 + 0.12), HLW - 0.2, 0.08, 0.24, RAIL); [HX0 + 0.1, HX1 - 0.1].forEach((x) => this.box(glow, x, HY0 + 0.008, sd * (PZ1 + 0.36), 0.08, 0.016, 0.06, ION));
        this.hazard(solid, [HX0, HY0 + 0.006, sd * (PZ1 + 0.3) - (sd > 0 ? 0 : 0.1)], [1, 0, 0], [0, 0, 1], [0, 1, 0], HLW, 0.1, 16, YEL, DARK); }
      { const h = 0.22, str = 'HOMEWARD', w = str.length * 6 * (h / 7), xm = (cuts[1][0] + cuts[1][1]) / 2 + 0.33; this.lettering(solid, str, sd > 0 ? [xm - w / 2, 1.31, PZ1 + 0.022] : [xm + w / 2, 1.31, -(PZ1 + 0.022)], [sd, 0, 0], [0, 1, 0], [0, 0, sd], h, DARK); }
    });
    // ---- inside the through hangar: flight deck with a centre line and landing lanes, two crane rails and a trolley under the deckhead, and four squadron bays, two in each bulkhead, numbered
    { B(HXC, HY0 + 0.01, 0, HLW, 0.02, 2 * CW + 0.3, this.shade(CORE2, 1.25)); for (let z = -0.9; z < 0.95; z += 0.36) B(HXC, HY0 + 0.026, z, 0.05, 0.012, 0.2, YEL);
      [-0.62, 0.62].forEach((dx) => { for (let z = -0.84; z < 0.9; z += 0.24) this.box(glow, HXC + dx, HY0 + 0.026, z, 0.03, 0.012, 0.1, ION); B(HXC + dx * 0.8, HY1 - 0.05, 0, 0.08, 0.1, 2 * PZ0, RAIL); this.box(glow, HXC + dx * 1.5, HY1 - 0.012, 0, 0.05, 0.024, 2 * CW - 0.3, COLD); });
      B(HXC, HY1 - 0.13, 0.35, 1.1, 0.07, 0.22, CAP); B(HXC + 0.2, HY1 - 0.22, 0.35, 0.2, 0.12, 0.2, YEL);
      [[HX0, 1, ['1', '2']], [HX1, -1, ['3', '4']]].forEach((w) => { const x = w[0], d = w[1]; B(x + d * 0.012, (HY0 + HY1) / 2, 0, 0.024, HY1 - HY0, 2 * CW, this.shade(CORE, 1.15));
        [-0.39, 0.39].forEach((z, i) => { const yd = HY0 + 0.02 + 0.33; B(x + d * 0.03, yd, z, 0.03, 0.7, 0.66, ARM2); B(x + d * 0.045, yd - 0.01, z, 0.03, 0.6, 0.56, this.shade(CORE2, 1.5)); B(x + d * 0.06, yd - 0.01, z, 0.012, 0.6, 0.02, DARK);
          B(x + d * 0.05, HY0 + 0.045, z, 0.06, 0.05, 0.66, YEL); this.box(glow, x + d * 0.05, yd + 0.4, z, 0.02, 0.03, 0.4, COLD);
          const h = 0.2, gw = 2.5 * h / 7; this.lettering(solid, w[2][d > 0 ? 1 - i : i], [x + d * 0.062, yd + 0.02, z + d * gw * (z > 0 ? 2.4 : -0.4) * 0 + (d > 0 ? gw + 0.14 : -gw - 0.14)], [0, 0, -d], [0, 1, 0], [d, 0, 0], h, PALE); }); }); }
    // ---- the roof: helm at the prow, ahead of every gun; behind it the ridge steps up to the forward heavy quad, then runs aft as the magazine spine to the after gun
    { const f = 0.5, h = 0.34, y0 = RY1 - 0.02, Ln = Math.hypot(f, h), Bs = [-f / Ln, h / Ln, 0], N = [h / Ln, f / Ln, 0], Az = [0, 0, 1], xf = 5.85, xr = 4.75;
      this.wedge(solid, xf, xr, y0, y0 + h, 0.62, { f, r: 0.02, s: 0.1 }, ARM);
      const O = [xf - f * 0.56, y0 + h * 0.56, 0]; this.obox(solid, O, Az, Bs, N, -0.42, 0.42, -0.04, 0.04, -0.02, 0.012, DARK); this.obox(glow, O, Az, Bs, N, -0.38, 0.38, -0.013, 0.013, 0.012, 0.02, COLD);
      this.obox(solid, [O[0] + Bs[0] * 0.07, O[1] + Bs[1] * 0.07, 0], Az, Bs, N, -0.47, 0.47, -0.014, 0.014, -0.02, 0.04, ARM2);
      [1, -1].forEach((sd) => { B(5.05, y0 + 0.2, sd * 0.535, 0.44, 0.05, 0.03, DARK); this.box(glow, 5.05, y0 + 0.2, sd * 0.552, 0.36, 0.018, 0.012, COLD); B(5.05, y0 + 0.24, sd * 0.54, 0.5, 0.02, 0.05, ARM2); });
      B(5.05, y0 + h + 0.015, 0, 0.5, 0.03, 0.7, ARM2); for (let i = 0; i < 3; i++) for (let j = 0; j < 4; j++) B(4.92 + i * 0.13, y0 + h + 0.035, -0.24 + j * 0.16, 0.1, 0.012, 0.12, this.shade(CORE, 1.3)); }
    const ridge = (up) => { const Yb = up > 0 ? RY1 : -RY1, Y = (h) => Yb + up * h, RWd = 0.78, prof = (h) => (up > 0 ? oc(Y(h), Yb - 0.03, RWd, 0.18) : oc(Yb + 0.03, Y(h), RWd, 0.18)), xf = 4.55, h = 0.62, xe = -3.2;
      this.loft(solid, [xf + 0.4, xf, 2.6, 2.2, xe, xe - 0.4], (i) => prof(i === 0 ? 0.04 : i < 3 ? h : i < 5 ? 0.3 : 0.04), (i, j) => this.shade(i === 0 ? CAP : ARM2, S8[up > 0 ? j : (j + 4) % 8] * 0.88), this.shade(ARM2, 0.6));
      this.panels(solid, glow, rnd, [2.6, Y(h), -(RWd - 0.18)], [1, 0, 0], [0, 0, 1], [0, up, 0], xf - 2.6, 2 * (RWd - 0.18), 0.95, 0.6, up > 0 ? ARM : this.shade(ARM2, 0.75), o);
      this.panels(solid, glow, rnd, [xe, Y(0.3), -(RWd - 0.18)], [1, 0, 0], [0, 0, 1], [0, up, 0], 2.2 - xe, 2 * (RWd - 0.18), 0.9, 0.6, up > 0 ? ARM : this.shade(ARM2, 0.75), o);
      [1, -1].forEach((sd) => { [1.4, 0.2, -1.0, -2.2].forEach((x) => { B(x, Y(0.16), sd * (RWd + 0.012), 0.4, 0.16, 0.03, DARK); B(x, Y(0.05), sd * (RWd + 0.02), 0.48, 0.03, 0.04, YEL); }); }); // magazine hatches along the spine
      return Y; };
    { const Y = ridge(1); const yg = collar(3.55, Y(0.62), 0, 0.5, 0.06, 1); this.mountGun(solid, glow, 'cquad', 3.55, yg, 0, 'x', 1, 0.07, GUN);
      B(4.75, RY1 + 0.09, 0, 0.5, 0.02, 1.1, this.shade(CORE2, 0.9)); this.hazard(solid, [4.5, RY1 + 0.1, -0.55], [0, 0, 1], [1, 0, 0], [0, 1, 0], 1.1, 0.06, 12, YEL, DARK);
      // the after fire-control tower on the spine: a slit band, a range-finder bar, two short masts
      this.loft(solid, [-0.9, -1.2, -2.3, -2.6], (i) => oc(Y(0.3) + ((i === 0 || i === 3) ? 0.04 : 0.62), Y(0.3) - 0.03, 0.5 - ((i === 0 || i === 3) ? 0.06 : 0), 0.14), (i, j) => this.shade(ARM, S8[j] * 0.88), this.shade(ARM, 0.7));
      [1, -1].forEach((sd) => { B(-1.75, Y(0.76), sd * 0.51, 0.9, 0.09, 0.03, DARK); this.box(glow, -1.75, Y(0.76), sd * 0.53, 0.76, 0.02, 0.012, COLD); B(-1.75, Y(0.83), sd * 0.52, 1.0, 0.03, 0.06, ARM2); });
      B(-1.75, Y(0.97), 0, 0.3, 0.1, 0.3, CAP); B(-1.75, Y(1.07), 0, 0.14, 0.1, 1.5, RAIL); [1, -1].forEach((sd) => { B(-1.75, Y(1.07), sd * 0.75, 0.22, 0.17, 0.16, CAP); B(-1.635, Y(1.07), sd * 0.75, 0.012, 0.09, 0.09, DARK); });
      const ya = collar(-4.2, RY1 + 0.07, 0, 0.36, 0.08, 1); this.mountGun(solid, glow, 'cheavy', -4.2, ya, 0, 'x', -1, 0.07, GUN); }
    // the keel: the same spine underneath. The forward pulse gun under the bow, the after one aft; between them the two regiments' drop doors, shut
    { const Y = ridge(-1); const yp = collar(3.55, Y(0.62), 0, 0.36, 0.06, -1); this.mountGun(solid, glow, 'cpulse', 3.55, yp, 0, 'x', 1, 0.06, GUN, -1);
      const ya = collar(-4.2, -RY1 - 0.07, 0, 0.36, 0.08, -1); this.mountGun(solid, glow, 'cpulse', -4.2, ya, 0, 'x', -1, 0.06, GUN, -1);
      [0.9, -1.3].forEach((x) => { B(x, Y(0.31), 0, 1.3, 0.03, 1.0, RAIL); [0.26, -0.26].forEach((z) => B(x, Y(0.33), z, 1.2, 0.02, 0.46, ARM2)); this.hazard(solid, [x - 0.6, Y(0.33), -0.58], [1, 0, 0], [0, 0, 1], [0, -1, 0], 1.2, 0.06, 14, YEL, DARK); }); }
    // ---- the stern: three armoured engine pods stacked one over the other, the drive's radiators in the two gaps between them, a tiny cruise engine either side in each gap
    { const px0 = -5.3, px1 = -6.75, PW = 1.12;
      [1.78, 0, -1.78].forEach((yc, pi) => { const col = pi === 2 ? ARM2 : ARM, y1 = yc + 0.72, y0 = yc - 0.72;
        this.loft(solid, [px0, px0 - 0.4, px1 + 0.3, px1], (i) => (i === 0 ? oc(y1 - 0.15, y0 + 0.15, PW - 0.2, 0.24) : i === 3 ? oc(y1 - 0.08, y0 + 0.08, PW - 0.1, 0.27) : oc(y1, y0, PW, 0.28)), (i, j) => this.shade(col, S8[j] * 0.85), this.shade(CORE, 0.9));
        this.loft(solid, [px1 + 0.72, px1 + 0.6], () => oc(y1 + 0.025, y0 - 0.025, PW + 0.025, 0.29), () => SKY, this.shade(SKY, 0.8));
        [1, -1].forEach((sd) => this.panels(solid, glow, rnd, [px1 + 0.3, y0 + 0.28, sd * PW], [1, 0, 0], [0, 1, 0], [0, 0, sd], px0 - 0.4 - px1 - 0.3, y1 - y0 - 0.56, 0.75, 0.44, sd > 0 ? col : this.shade(col, 0.9), o));
        B(px1 - 0.02, yc, 0, 0.06, 1.2, 2 * PW - 0.5, DARK); this.engine(solid, glow, px1 - 0.03, yc, 0, 0.56, 0.95, ENG, JET); this.cylX(solid, px1 + 0.02, px1 - 0.22, yc, 0, 0.63, 0.63, 18, RAIL, null, null); this.cylX(solid, px1 - 0.36, px1 - 0.45, yc, 0, 0.6, 0.6, 18, ARM2, null, null);
        for (let k = 0; k < 4; k++) { const an = k / 4 * 6.2832 + 0.785; B(px1 - 0.18, yc + Math.sin(an) * 0.57, Math.cos(an) * 0.57, 0.44, 0.055, 0.055, PALE); }
        for (let k = 0; k < 8; k++) { const an = k / 8 * 6.2832 + 0.3927; B(px1 - 0.56, yc + Math.sin(an) * 0.6, Math.cos(an) * 0.6, 0.16, 0.08, 0.08, CAP); } });
      [0.89, -0.89].forEach((yg) => { B(-6.0, yg, 0, 1.3, 0.3, 2 * CW - 0.3, CORE); [1, -1].forEach((sd) => { for (let q = 0; q < 9; q++) B(-5.5 - q * 0.13, yg, sd * (CW + 0.12), 0.04, 0.3, 0.5, PALE);
          B(px1 + 0.12, yg, sd * 0.42, 0.3, 0.3, 0.3, RAIL); this.engine(solid, glow, px1 - 0.02, yg, sd * 0.42, 0.11, 0.2, ENG, JET); this.cylX(solid, px1 - 0.02, px1 - 0.1, yg, sd * 0.42, 0.14, 0.14, 12, ARM2, null, null); }); }); }
    return { solid, glow };
  }
buildBreaker(lift) { // the Collective's Breaker: the heavy torpedo fighter, the last and finest fighter the Walkout yards learn to build. It cannot turn with anything; it flies straight at a capital ship behind the thickest screens a fighter carries and puts torpedoes into it
    // Form: A RIFLE WITH AN ENGINE. Everything lies on one axis in the order the torpedo travels it: reactor, revolving magazine, breech under the pilot, screen coil, accelerator tube, muzzle. The pilot sits astride the tube and aims the whole craft.
    // The magazine turns in a yoke of two side beams, its six chambers open to the sky and the keel so a deck crew can reload it; the same beams carry the two radiator strakes, and each strake carries a gun at its root and tip and a cruise engine at its heel.
    // Built at working size (1 unit = 2 m), drawn at ten times true size: about 24 m
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, SC = 20 / 45;
    const WHT = this.lin('#d9dbd8'), WH2 = this.lin('#b3b6b5'), RAIL = this.lin('#3b3f44'), DARK = this.lin('#141518'), SKY = this.lin('#5fb4e6'), COP = this.lin('#8a5a3a'), ENG = this.lin('#3a3c3f'), JET = this.lin('#eef3ff'), COLD = this.lin('#dfe9ff'), ION = this.lin('#8fd0ff'), CAP = this.lin('#8b8e90');
    const oc = (y1, y0, w, c) => [[y1 - c, -w], [y1, -(w - c)], [y1, w - c], [y1 - c, w], [y0 + c, w], [y0, w - c], [y0, -(w - c)], [y0 + c, -w], [y1 - c, -w]], S8 = [1.08, 1.0, 1.08, 0.94, 0.72, 0.58, 0.72, 0.94];
    const B = (x, y, z, sx, sy, sz, c) => this.box(solid, x, y, z, sx, sy, sz, c);
    const ring = (buf, x0, x1, y1, y0, w, c, col) => this.loft(buf, [x0, x1], () => oc(y1, y0, w, c), (i, j) => this.shade(col, S8[j]), this.shade(col, 0.8));
    const poly = (pts, map, n0, n1, cf, ce) => { const a = pts.map((p) => map(p[0], p[1], n0)), b = pts.map((p) => map(p[0], p[1], n1)), n = pts.length;
      for (let i = 1; i < n - 1; i++) { this.tri(solid, a[0], a[i], a[i + 1], this.shade(cf, 0.62)); this.tri(solid, b[0], b[i], b[i + 1], cf); }
      for (let i = 0; i < n; i++) this.quad(solid, a[i], a[(i + 1) % n], b[(i + 1) % n], b[i], ce); };
    // ---- the accelerator tube: muzzle collar, two accelerator stages, the section seams, a jet collar near the muzzle to swing the craft onto its target
    this.loft(solid, [7.0, 2.8], () => oc(0.3, -0.3, 0.3, 0.08), (i, j) => this.shade(WHT, S8[j]), DARK);
    ring(solid, 7.06, 6.62, 0.36, -0.36, 0.36, 0.1, WH2); B(7.062, 0, 0, 0.012, 0.42, 0.42, DARK); ring(solid, 6.56, 6.5, 0.33, -0.33, 0.33, 0.09, RAIL);
    ring(solid, 6.2, 5.9, 0.37, -0.37, 0.37, 0.1, WH2); [[0.42, 0], [-0.42, 0], [0, 0.42], [0, -0.42]].forEach((q) => { B(6.05, q[0], q[1], 0.16, q[0] ? 0.1 : 0.16, q[1] ? 0.1 : 0.16, RAIL); B(6.05, q[0] * 1.13, q[1] * 1.13, 0.1, q[0] ? 0.02 : 0.1, q[1] ? 0.02 : 0.1, DARK); });
    [5.4, 4.9].forEach((x) => { ring(solid, x + 0.09, x - 0.09, 0.33, -0.33, 0.33, 0.09, SKY); ring(solid, x + 0.13, x + 0.09, 0.315, -0.315, 0.315, 0.085, RAIL); ring(solid, x - 0.09, x - 0.13, 0.315, -0.315, 0.315, 0.085, RAIL); });
    ring(solid, 3.12, 3.07, 0.312, -0.312, 0.312, 0.084, RAIL);
    { const h = 0.24, str = 'BREAKER', w = str.length * 6 * (h / 7); [1, -1].forEach((sd) => this.lettering(solid, str, sd > 0 ? [3.25, -0.12, 0.312] : [3.25 + w, -0.12, -0.312], [sd, 0, 0], [0, 1, 0], [0, 0, sd], h, DARK)); }
    // ---- the receiver: the tube runs on, bare, from the throat to the magazine. The screen coil sits on the throat, ahead of everything; the feed rams and the coolant line run along its flanks in the open; at the back it spreads into the shoulders that hold the yoke
    this.loft(solid, [3.0, 2.75, 0.35, -0.5], (i) => [oc(0.36, -0.36, 0.36, 0.1), oc(0.48, -0.48, 0.48, 0.13), oc(0.48, -0.48, 0.48, 0.13), oc(0.92, -0.8, 1.08, 0.3)][i], (i, j) => this.shade(WHT, S8[j] * 0.96), RAIL);
    [2.6, 2.2].forEach((x) => ring(solid, x + 0.07, x - 0.07, 0.54, -0.54, 0.54, 0.15, COP)); ring(solid, 2.46, 2.34, 0.51, -0.51, 0.51, 0.142, WH2); ring(glow, 2.415, 2.385, 0.522, -0.522, 0.522, 0.146, ION);
    [1.5, 0.9].forEach((x) => ring(solid, x + 0.03, x - 0.03, 0.492, -0.492, 0.492, 0.134, RAIL)); B(0.75, 0.49, 0, 0.9, 0.03, 0.5, RAIL); B(0.75, 0.51, 0, 0.6, 0.02, 0.3, CAP); // the breech hatch, under the pod
    [1, -1].forEach((sd) => { this.cylX(solid, 1.95, 0.45, 0.16, sd * 0.57, 0.09, 0.09, 10, CAP, CAP, CAP); this.cylX(solid, 1.2, 0.45, 0.16, sd * 0.57, 0.115, 0.115, 10, WH2, WH2, WH2); [1.9, 0.5].forEach((x) => B(x, 0.16, sd * 0.53, 0.14, 0.26, 0.16, RAIL));
      this.cylX(solid, 2.05, 0.3, -0.24, sd * 0.52, 0.04, 0.04, 8, COP, null, null); [1.7, 1.1, 0.6].forEach((x) => B(x, -0.24, sd * 0.5, 0.06, 0.12, 0.1, RAIL)); });
    // ---- the cockpit: a pod of its own, carried over the breech. Its tail is bolted to the shoulders, one faired pylon steadies its nose. A framed canopy: the pilot aims the craft by eye when the screens blind his instruments
    { const GLS = this.lin('#1a2b3a');
      this.loft(solid, [2.25, 1.8, 1.0, -0.1, -0.5], (i) => [oc(1.05, 0.9, 0.15, 0.05), oc(1.2, 0.78, 0.4, 0.12), oc(1.22, 0.72, 0.5, 0.15), oc(1.22, 0.72, 0.5, 0.15), oc(1.16, 0.84, 0.38, 0.12)][i], (i, j) => this.shade(WHT, S8[j] * 0.97), WH2);
      this.loft(solid, [1.78, 1.25, 0.45, 0.08], (i) => [oc(1.24, 1.18, 0.3, 0.02), oc(1.52, 1.2, 0.4, 0.14), oc(1.56, 1.2, 0.42, 0.14), oc(1.36, 1.2, 0.36, 0.07)][i], (i, j) => this.shade(GLS, [1.5, 1.9, 1.5, 1.1, 1, 1, 1, 1.1][j]), GLS);
      ring(solid, 1.28, 1.21, 1.535, 1.19, 0.415, 0.145, WHT); ring(solid, 0.49, 0.42, 1.575, 1.19, 0.435, 0.145, WHT); ring(solid, 0.1, -0.02, 1.375, 1.19, 0.375, 0.075, WHT);
      { const Ln = Math.hypot(0.53, 0.28), A = [-0.53 / Ln, 0.28 / Ln, 0], N = [0.28 / Ln, 0.53 / Ln, 0]; this.obox(solid, [1.78, 1.24, 0], A, [0, 0, 1], N, 0, Ln, -0.03, 0.03, -0.02, 0.012, WHT); } B(0.85, 1.555, 0, 0.8, 0.03, 0.06, WHT); // the canopy's centre frame
      this.loft(solid, [0.05, -0.5], (i) => (i === 0 ? oc(1.36, 1.15, 0.36, 0.07) : oc(1.2, 1.1, 0.3, 0.03)), (i, j) => this.shade(WHT, S8[j] * 0.97), WH2);
      ring(solid, -0.12, -0.24, 1.235, 0.705, 0.515, 0.155, SKY); [1, -1].forEach((sd) => { B(1.35, 0.98, sd * 0.47, 0.5, 0.2, 0.03, WH2); B(2.0, 0.95, sd * 0.2, 0.3, 0.06, 0.06, RAIL); });
      // the pod is the pilot's escape capsule: a Breaker goes where capital guns are, and a pilot who can fly one is worth more than the craft. So both joints are release joints.
      // forward: a swept blade pylon on a shoe, ending in a clamp collar with two claws round the pod's keel rail; two umbilicals beside it
      const YEL = this.lin('#b9952a');
      poly([[1.45, 0.47], [1.7, 0.8], [1.05, 0.8], [0.7, 0.47]], (u, v, n) => [u, v, n], -0.07, 0.07, WHT, this.shade(WH2, 0.9)); B(1.08, 0.495, 0, 1.0, 0.05, 0.3, WH2); [1.5, 0.66].forEach((x) => B(x, 0.53, 0, 0.06, 0.04, 0.22, RAIL));
      B(1.38, 0.775, 0, 0.82, 0.07, 0.36, RAIL); [1.66, 1.1].forEach((x) => [1, -1].forEach((sd) => { B(x, 0.8, sd * 0.2, 0.14, 0.14, 0.07, CAP); B(x, 0.87, sd * 0.215, 0.08, 0.03, 0.05, YEL); }));
      [1, -1].forEach((sd) => { B(1.22, 0.63, sd * 0.074, 0.34, 0.05, 0.012, SKY); B(0.45, 0.62, sd * 0.16, 0.05, 0.26, 0.05, COP); B(0.45, 0.72, sd * 0.16, 0.1, 0.06, 0.1, RAIL); B(0.45, 0.5, sd * 0.16, 0.1, 0.05, 0.1, RAIL); });
      // aft: the pod's tail sits in a saddle on the shoulders, held by two claws a side on its flank rail; its own escape motor looks out over the magazine
      this.loft(solid, [0.22, 0.05, -0.5], (i) => (i === 0 ? oc(0.78, 0.5, 0.5, 0.1) : oc(0.92, 0.5, 0.6, 0.12)), (i, j) => this.shade(WH2, S8[j]), WH2);
      [1, -1].forEach((sd) => { B(-0.2, 0.99, sd * 0.515, 0.6, 0.06, 0.04, WH2); [-0.02, -0.38].forEach((x) => { B(x, 0.97, sd * 0.57, 0.12, 0.16, 0.1, CAP); B(x, 1.0, sd * 0.625, 0.07, 0.05, 0.02, YEL); }); });
      this.cylX(solid, -0.48, -0.68, 1.02, 0, 0.12, 0.12, 12, RAIL, null, DARK); this.cylX(solid, -0.6, -0.7, 1.02, 0, 0.14, 0.15, 12, CAP, null, null); }
    // ---- the magazine: a six-chamber revolving drum on the tube's own axis, between two bearing plates. Chambers stand open above and below; each has a breech band and a loading hatch
    this.cylX(solid, -0.45, -2.05, 0, 0, 0.6, 0.6, 18, WH2, null, null); [-0.56, -1.94].forEach((x) => this.cylX(solid, x + 0.06, x - 0.06, 0, 0, 0.9, 0.9, 18, RAIL, RAIL, RAIL));
    for (let k = 0; k < 6; k++) { const a = k / 6 * 6.2832 + 0.5236, y = Math.sin(a) * 0.6, z = Math.cos(a) * 0.6; this.cylX(solid, -0.62, -1.88, y, z, 0.27, 0.27, 12, WHT, null, null);
      [-0.74, -1.76].forEach((x) => this.cylX(solid, x + 0.04, x - 0.04, y, z, 0.285, 0.285, 12, RAIL, null, null)); this.cylX(solid, -1.1, -1.4, y, z, 0.278, 0.278, 12, SKY, null, null); }
    // ---- the yoke: two side beams from the shoulders to the after body. They carry the drum's bearings, the thrust, and the strakes
    [1, -1].forEach((sd) => { B(-1.25, 0, sd * 0.98, 1.7, 0.5, 0.2, WHT); B(-1.25, 0, sd * 1.085, 1.3, 0.3, 0.02, WH2); [-0.75, -1.75].forEach((x) => B(x, 0, sd * 1.09, 0.08, 0.4, 0.03, RAIL));
      // the strake: radiator for the reactor and the screen plant, swept back from the yoke. Pulse gun built into its root, laser in its tip, cruise engine in its heel
      poly([[-0.4, 0.9], [-1.6, 2.0], [-3.0, 2.0], [-3.3, 0.7]], (u, v, n) => [u, n, sd * v], -0.08, 0.08, WHT, this.shade(WH2, 0.9));
      [1, -1].forEach((up) => { for (let q = 0; q < 6; q++) B(-1.8 - q * 0.2, up * 0.085, sd * 1.5, 0.07, 0.02, 0.62, RAIL); B(-2.3, up * 0.085, sd * 1.88, 1.3, 0.02, 0.08, SKY); });
      B(-0.75, 0, sd * 1.22, 1.5, 0.28, 0.26, WH2); B(-0.75, 0, sd * 1.22, 0.5, 0.32, 0.3, RAIL); this.cylX(solid, 1.15, 0, 0, sd * 1.22, 0.06, 0.06, 8, RAIL, DARK, null); this.cylX(solid, 1.2, 1.0, 0, sd * 1.22, 0.085, 0.085, 8, CAP, DARK, null); this.cylX(glow, 1.206, 1.19, 0, sd * 1.22, 0.04, 0.04, 8, ION, ION, null);
      B(-2.3, 0, sd * 2.04, 1.5, 0.2, 0.16, WH2); this.cylX(solid, -0.9, -1.55, 0, sd * 2.04, 0.035, 0.035, 8, RAIL, DARK, null); B(-2.95, 0, sd * 2.13, 0.14, 0.1, 0.04, RAIL); B(-2.95, 0, sd * 2.155, 0.08, 0.06, 0.012, DARK);
      B(-3.15, 0, sd * 1.05, 0.56, 0.28, 0.3, WH2); this.engine(solid, glow, -3.43, 0, sd * 1.05, 0.12, 0.26, ENG, JET); });
    // ---- the after body: the reactor, tapering into the thrust ring. Jets top and keel
    this.loft(solid, [-2.0, -2.35, -3.2, -3.5], (i) => [oc(0.9, -0.9, 1.08, 0.3), oc(0.9, -0.9, 1.08, 0.3), oc(0.82, -0.82, 0.86, 0.28), oc(0.72, -0.72, 0.72, 0.25)][i], (i, j) => this.shade(WHT, S8[j] * 0.96), RAIL);
    ring(solid, -2.1, -2.24, 0.915, -0.915, 1.095, 0.305, SKY);
    [1, -1].forEach((up) => { if (up < 0) { B(-2.75, up * 0.84, 0, 0.5, 0.06, 0.6, WH2); B(-2.75, up * 0.875, 0, 0.3, 0.02, 0.4, this.shade(WHT, 1.05)); } B(-2.42, up * 0.9, 0.5, 0.14, 0.08, 0.14, RAIL); B(-2.42, up * 0.945, 0.5, 0.08, 0.012, 0.08, DARK); B(-2.42, up * 0.9, -0.5, 0.14, 0.08, 0.14, RAIL); B(-2.42, up * 0.945, -0.5, 0.08, 0.012, 0.08, DARK); });
    // ---- the fin: twice the height of a strake's span. The third radiator, and the mast for the torpedo guidance head, lifted clear of the drive's glare
    poly([[-2.0, 0.85], [-3.0, 3.05], [-3.6, 3.05], [-3.45, 0.7]], (u, v, n) => [u, v, n], -0.06, 0.06, WHT, this.shade(WH2, 0.9));
    [1, -1].forEach((sd) => { for (let q = 0; q < 6; q++) { const y = 1.25 + q * 0.22, xl = -2.0 - (y - 0.85) * 0.4545 - 0.16, xt = -3.45 - (y - 0.7) * 0.0638 + 0.12; B((xl + xt) / 2, y, sd * 0.065, xl - xt, 0.07, 0.02, RAIL); } B(-3.26, 2.78, sd * 0.065, 0.5, 0.1, 0.02, SKY); });
    B(-3.3, 3.1, 0, 0.8, 0.14, 0.2, WH2); B(-2.89, 3.1, 0, 0.03, 0.09, 0.13, DARK); this.box(glow, -2.872, 3.1, 0, 0.01, 0.04, 0.06, ION); B(-2.75, 0.95, 0, 1.3, 0.16, 0.24, WH2);
    ring(solid, -3.46, -3.62, 0.76, -0.76, 0.76, 0.26, RAIL); this.engine(solid, glow, -3.55, 0, 0, 0.7, 1.15, ENG, JET);
    [solid, glow].forEach((b) => { for (let i = 0; i < b.p.length; i++) b.p[i] *= SC; });
    return { solid, glow };
  }
  buildSwift(lift) { // the Collective's Swift: the everyday gun fighter it starts the war with. Its one strong number is its lasers, so the craft is its lasers
    // Form: TWO ORE-YARD CUTTING LASERS WITH A CAB BETWEEN THEM. Each boom is one Lode rock cutter, complete: emitter head, beam tube under worn yellow guard plates, its own drive bolted on behind so the thrust runs straight through the mass.
    // The centre body between the after halves holds the reactor and the screen plant; the cab stands on it, raised so the pilot sees over the booms. Four torpedo tubes in the body's nose fire down the lane between the booms. A short outrigger a side carries the jets far from the axis, to swing all that weight.
    // Built at working size (1 unit = 1.5 m), drawn at ten times true size: about 14 m
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, SC = 15 / 45;
    const STEEL = this.lin('#4b4a48'), PALE = this.lin('#7d786c'), YELW = this.lin('#a8892e'), RUST = this.lin('#6b4632'), RAIL = this.lin('#333435'), DARK = this.lin('#141518'), COP = this.lin('#8a5a3a'), GLS = this.lin('#1a2b3a'), ENG = this.lin('#3a3c3f'), JET = this.lin('#eef3ff'), ION = this.lin('#8fd0ff'), CAP = this.lin('#6c6d6b');
    const oc = (y1, y0, w, c, zc) => [[y1 - c, -w], [y1, -(w - c)], [y1, w - c], [y1 - c, w], [y0 + c, w], [y0, w - c], [y0, -(w - c)], [y0 + c, -w], [y1 - c, -w]].map((p) => [p[0], p[1] + (zc || 0)]), S8 = [1.08, 1.0, 1.08, 0.94, 0.72, 0.58, 0.72, 0.94];
    const B = (x, y, z, sx, sy, sz, c) => this.box(solid, x, y, z, sx, sy, sz, c);
    const L = (xs, pf, col, cap) => this.loft(solid, xs, pf, (i, j) => this.shade(col, S8[j]), cap || this.shade(col, 0.7));
    const poly = (pts, map, n0, n1, cf, ce) => { const a = pts.map((p) => map(p[0], p[1], n0)), b = pts.map((p) => map(p[0], p[1], n1)), n = pts.length;
      for (let i = 1; i < n - 1; i++) { this.tri(solid, a[0], a[i], a[i + 1], this.shade(cf, 0.62)); this.tri(solid, b[0], b[i], b[i + 1], cf); }
      for (let i = 0; i < n; i++) this.quad(solid, a[i], a[(i + 1) % n], b[(i + 1) % n], b[i], ce); };
    const jet = (x, y, z, dx, dy, dz) => { B(x, y, z, 0.2, 0.2, 0.2, RAIL); B(x + dx * 0.105, y + dy * 0.105, z + dz * 0.105, dx ? 0.02 : 0.12, dy ? 0.02 : 0.12, dz ? 0.02 : 0.12, DARK); };
    const BZ = 1.05;
    [1, -1].forEach((sd) => { const z = sd * BZ;
      // ---- the boom: the cutter's beam tube, dark, with the yellow guard plates the ore yard put over it, in three lengths. Cooling slots in the middle plate, the power cable along the inner flank
      L([4.1, -1.8], () => oc(0.36, -0.4, 0.4, 0.1, z), STEEL, DARK); B(1.2, -0.46, z, 5.2, 0.1, 0.56, RAIL);
      [[3.75, 2.15], [2.05, 0.35], [0.25, -1.55]].forEach((g, k) => { L([g[0], g[1]], () => oc(0.5, -0.06, 0.5, 0.14, z), YELW, this.shade(YELW, 0.6)); [g[0] - 0.12, g[1] + 0.12].forEach((x) => B(x, 0.505, z, 0.05, 0.02, 0.5, RAIL));
        if (k === 1) for (let q = 0; q < 3; q++) B(1.55 - q * 0.3, 0.2, z + sd * 0.495, 0.1, 0.3, 0.03, DARK); });
      B(3.38, 0.34, z + sd * 0.505, 0.4, 0.14, 0.012, RUST); B(-0.9, 0.42, z + sd * 0.42, 0.7, 0.03, 0.2, RUST); B(0.9, 0.505, z - sd * 0.1, 0.4, 0.012, 0.3, this.shade(YELW, 0.75));
      this.cylX(solid, 3.9, -1.5, -0.2, z - sd * 0.43, 0.05, 0.05, 8, COP, null, null); [3.2, 2.0, 0.8, -0.4].forEach((x) => B(x, -0.2, z - sd * 0.42, 0.08, 0.16, 0.1, RAIL));
      { const h = 0.28, str = '0' + (sd > 0 ? '4' : '4'), w = str.length * 6 * (h / 7); this.lettering(solid, str, sd > 0 ? [2.45, 0.08, z + 0.505] : [2.45 + w, 0.08, z - 0.505], [sd, 0, 0], [0, 1, 0], [0, 0, sd], h, DARK); }
      // ---- the emitter head: a heavy block, taller than the boom. The cutting lens in four focus claws, a jet on the outer cheek and one on top
      L([4.95, 4.05], () => oc(0.62, -0.66, 0.6, 0.12, z), PALE, this.shade(PALE, 0.55)); L([4.2, 4.05], () => oc(0.64, -0.68, 0.62, 0.13, z), RAIL);
      B(4.96, -0.02, z, 0.02, 0.9, 0.9, RAIL); this.cylX(solid, 5.04, 4.95, -0.02, z, 0.34, 0.34, 16, CAP, DARK, null); this.cylX(solid, 5.05, 5.0, -0.02, z, 0.25, 0.25, 16, DARK, DARK, null); this.cylX(solid, 5.056, 5.04, -0.02, z, 0.15, 0.15, 12, COP, COP, null); this.cylX(solid, 5.062, 5.05, -0.02, z, 0.1, 0.1, 12, GLS, GLS, null);
      [[0.36, 0], [-0.36, 0], [0, 0.36], [0, -0.36]].forEach((q) => B(5.0, -0.02 + q[0], z + q[1], 0.1, q[0] ? 0.1 : 0.16, q[1] ? 0.1 : 0.16, PALE)); // the four focus claws round the lens
      B(4.6, 0.625, z, 0.5, 0.02, 0.6, YELW); [4.85, 4.3].forEach((x) => [0.45, -0.6].forEach((y) => B(x, y, z + sd * 0.605, 0.06, 0.06, 0.02, RAIL)));
      jet(4.5, -0.1, z + sd * 0.62, 0, 0, sd); jet(4.5, -0.68, z, 0, -1, 0);
      // ---- the boom's own drive behind it: a nacelle swelling from the tube, a yellow band, one engine
      L([-1.5, -2.0, -3.4, -3.65], (i) => [oc(0.4, -0.42, 0.44, 0.12, z), oc(0.62, -0.58, 0.62, 0.18, z), oc(0.62, -0.58, 0.62, 0.18, z), oc(0.5, -0.48, 0.5, 0.15, z)][i], STEEL, RAIL);
      L([-2.3, -2.6], () => oc(0.635, -0.595, 0.635, 0.185, z), YELW); B(-3.0, 0.625, z, 0.5, 0.02, 0.5, RAIL); for (let q = 0; q < 4; q++) B(-2.85 - q * 0.1, 0.64, z, 0.04, 0.02, 0.4, PALE);
      this.cylX(solid, -3.6, -3.78, 0.02, z, 0.52, 0.52, 14, RAIL, null, null); this.engine(solid, glow, -3.7, 0.02, z, 0.45, 0.85, ENG, JET);
      // ---- the outrigger: short, swept, carrying the jet pod as far from the axis as the hangar allows
      poly([[-1.95, 1.5], [-2.6, 2.95], [-3.15, 2.95], [-3.3, 1.5]], (u, v, n) => [u, n, sd * v], -0.07, 0.07, STEEL, this.shade(STEEL, 0.7)); [1, -1].forEach((up) => { B(-2.87, up * 0.075, sd * 2.75, 0.5, 0.012, 0.3, YELW); B(-2.6, up * 0.075, sd * 2.0, 0.9, 0.012, 0.08, RAIL); });
      B(-2.85, 0, sd * 3.0, 0.9, 0.22, 0.2, PALE); jet(-2.6, 0.14, sd * 3.0, 0, 1, 0); jet(-2.6, -0.14, sd * 3.0, 0, -1, 0); jet(-3.1, 0, sd * 3.06, 0, 0, sd); });
    // ---- the centre body: reactor between the after halves of the booms, a blunt armoured nose
    L([1.7, 1.1, -2.9, -3.35], (i) => [oc(0.26, -0.46, 0.5, 0.1), oc(0.4, -0.46, 0.6, 0.12), oc(0.4, -0.46, 0.6, 0.12), oc(0.26, -0.34, 0.5, 0.1)][i], STEEL, RAIL);
    // the four torpedo tubes in the body's blunt nose, two by two: they fire down the open lane between the booms, which is why nothing ties the two heads together
    B(1.71, -0.14, 0, 0.03, 0.62, 0.86, PALE); [0.02, -0.3].forEach((y) => [0.22, -0.22].forEach((zz) => { this.cylX(solid, 1.77, 1.7, y, zz, 0.13, 0.13, 12, CAP, DARK, null); this.cylX(solid, 1.78, 1.74, y, zz, 0.09, 0.09, 12, DARK, DARK, null); }));
    B(-3.36, 0, 0, 0.04, 0.4, 0.7, DARK); for (let q = 0; q < 5; q++) B(-3.39, -0.2 + q * 0.1, 0, 0.03, 0.04, 0.6, PALE);
    // the screen plant on the body's back: a short drum, two copper coils, the emitter band between
    this.cylX(solid, -1.35, -2.6, 0.5, 0, 0.3, 0.3, 14, PALE, PALE, PALE); [-1.6, -2.35].forEach((x) => this.cylX(solid, x + 0.09, x - 0.09, 0.5, 0, 0.34, 0.34, 14, COP, null, null)); this.cylX(solid, -1.9, -2.05, 0.5, 0, 0.325, 0.325, 14, STEEL, null, null); this.cylX(glow, -1.96, -1.99, 0.5, 0, 0.335, 0.335, 14, ION, null, null);
    // ---- the cab: raised on the body so the canopy clears the booms. Steel tub with a yellow collar, framed glass
    L([1.55, 0.95, -0.6, -1.25], (i) => [oc(0.52, 0.2, 0.2, 0.06), oc(0.88, 0.3, 0.44, 0.12), oc(0.92, 0.3, 0.46, 0.12), oc(0.74, 0.3, 0.36, 0.1)][i], PALE, STEEL);
    L([1.02, 0.5, -0.3, -0.62], (i) => [oc(0.9, 0.84, 0.3, 0.02), oc(1.2, 0.86, 0.36, 0.12), oc(1.22, 0.86, 0.37, 0.12), oc(1.0, 0.86, 0.3, 0.06)][i], GLS, GLS);
    [[0.54, 0.47, 1.215, 0.375], [-0.26, -0.33, 1.235, 0.385]].forEach((g) => this.loft(solid, [g[0], g[1]], () => oc(g[2], 0.85, g[3], 0.125), (i, j) => this.shade(PALE, S8[j]), PALE)); B(0.1, 1.215, 0, 0.8, 0.03, 0.06, PALE);
    { const Ln = Math.hypot(0.52, 0.3), A = [-0.52 / Ln, 0.3 / Ln, 0], N = [0.3 / Ln, 0.52 / Ln, 0]; this.obox(solid, [1.02, 0.9, 0], A, [0, 0, 1], N, 0, Ln, -0.03, 0.03, -0.02, 0.012, PALE); }
    L([-0.7, -0.84], () => oc(0.935, 0.29, 0.475, 0.125), YELW); L([-0.6, -1.25], (i) => (i === 0 ? oc(1.0, 0.86, 0.3, 0.06) : oc(0.76, 0.7, 0.24, 0.02)), PALE);
    [1, -1].forEach((sd) => { B(0.3, 0.62, sd * 0.462, 0.7, 0.2, 0.02, STEEL); B(1.25, 0.55, sd * 0.2, 0.3, 0.05, 0.05, RAIL); });
    // ---- the care pass. Every part below has a job
    [1, -1].forEach((sd) => { const z = sd * BZ;
      // the cutter's capacitor bank along the tube's outer flank, under the guard plates: five cells with copper end caps
      for (let q = 0; q < 5; q++) { const x = 3.45 - q * 0.68; this.cylX(solid, x, x - 0.5, -0.2, z + sd * 0.46, 0.1, 0.1, 10, PALE, null, null); [x, x - 0.5].forEach((xx) => this.cylX(solid, xx + 0.03, xx - 0.03, -0.2, z + sd * 0.46, 0.115, 0.115, 10, COP, COP, COP)); }
      // guard plate latches along the lower edge, wear bars where the yard crews step, a patch plate
      [3.5, 2.4, 1.8, 0.6, 0.0, -1.3].forEach((x) => B(x, 0.05, z + sd * 0.5, 0.12, 0.1, 0.05, RAIL)); for (let q = 0; q < 3; q++) B(3.55 - q * 0.14, 0.506, z, 0.07, 0.012, 0.6, DARK);
      B(-0.6, 0.22, z + sd * 0.505, 0.5, 0.22, 0.014, this.shade(YELW, 0.7)); [-0.8, -0.4].forEach((x) => [0.15, 0.29].forEach((y) => B(x, y, z + sd * 0.515, 0.03, 0.03, 0.01, RAIL)));
      // the head: cooling fins behind the emitter, a service door on the inner cheek, a yellow warning band on the outer one: do not stand in front of this
      for (let q = 0; q < 3; q++) B(4.12 + q * 0.09, 0.66, z, 0.04, 0.1, 0.8, PALE); B(4.55, -0.05, z - sd * 0.605, 0.5, 0.56, 0.02, CAP); B(4.72, -0.05, z - sd * 0.62, 0.04, 0.2, 0.02, RAIL); B(4.84, -0.02, z + sd * 0.605, 0.1, 1.0, 0.012, YELW);
      // the nacelle: the bolted flange where the drive meets the tube, a coolant grille underneath, four steering rams on the thrust ring
      L([-1.68, -1.8], () => oc(0.52, -0.52, 0.54, 0.15, z), RAIL); [0.42, -0.42].forEach((y) => [0.3, -0.3].forEach((dz) => B(-1.66, y, z + dz, 0.05, 0.07, 0.07, PALE)));
      B(-2.9, -0.585, z, 0.7, 0.02, 0.7, DARK); for (let q = 0; q < 5; q++) B(-3.18 + q * 0.14, -0.595, z, 0.04, 0.02, 0.62, PALE);
      [[0.4, 0.4], [0.4, -0.4], [-0.4, 0.4], [-0.4, -0.4]].forEach((q) => B(-3.72, 0.02 + q[0], z + q[1], 0.34, 0.07, 0.07, PALE));
      // the outrigger: a heavy leading spar, radiator louvres, a root fairing, a running light on the pod
      { const Ln = Math.hypot(0.65, 1.45), A = [-0.65 / Ln, 0, sd * 1.45 / Ln], N = [-A[2], 0, A[0]]; this.obox(solid, [-1.95, 0, sd * 1.5], A, [0, 1, 0], N, 0, Ln, -0.1, 0.1, -0.07, 0.07, RAIL); }
      [1, -1].forEach((up) => [1.75, 2.25, 2.5].forEach((zq) => { const xl = -1.95 - (zq - 1.5) * 0.448 - 0.2, xt = -3.3 + (zq - 1.5) * 0.103 + 0.12; B((xl + xt) / 2, up * 0.076, sd * zq, xl - xt, 0.014, 0.08, DARK); }));
      B(-2.6, 0, sd * 1.66, 1.2, 0.24, 0.14, CAP); this.box(glow, -2.385, 0, sd * 3.0, 0.03, 0.07, 0.07, this.lin(sd > 0 ? '#5aff8a' : '#ff5a4a'));
      // landing skids under the body: a raw craft sits on a deck, it is not hung from a rack
      B(-0.6, -0.72, sd * 0.4, 2.6, 0.06, 0.1, RAIL); [0.4, -1.6].forEach((x) => B(x, -0.58, sd * 0.4, 0.1, 0.24, 0.08, CAP)); B(0.72, -0.7, sd * 0.4, 0.1, 0.1, 0.1, RAIL);
      B(-0.62, 1.0, sd * 0.2, 0.1, 0.06, 0.08, RAIL); }); // the canopy's hinges
    for (let q = 0; q < 5; q++) B(0.95 + q * 0.07, 0.24, BZ + 0.506, 0.03, 0.12, 0.012, PALE); // kills, chalked on the starboard boom
    B(1.705, -0.14, 0, 0.02, 0.72, 0.96, YELW); // the torpedo nose's warning frame
    for (let q = 0; q < 3; q++) B(-0.3, 0.42 + q * 0.15, 0.475, 0.22, 0.03, 0.05, RAIL); B(0.25, 0.78, 0.468, 0.3, 0.07, 0.012, STEEL); // boarding rungs and a name plate, starboard
    B(1.5, 0.4, 0, 0.16, 0.14, 0.22, RAIL); B(1.585, 0.4, 0, 0.012, 0.08, 0.14, DARK); // the ranging head on the cab's nose
    B(-1.15, 1.15, 0.16, 0.03, 0.9, 0.03, RAIL); B(-1.15, 0.72, 0.16, 0.08, 0.06, 0.08, CAP); // the whip aerial
    B(-0.2, -0.47, 0, 1.0, 0.02, 0.7, CAP); B(-2.2, -0.47, 0, 0.8, 0.02, 0.6, DARK); for (let q = 0; q < 5; q++) B(-2.5 + q * 0.15, -0.48, 0, 0.04, 0.02, 0.54, PALE); // belly hatch and the reactor's keel radiator
    [solid, glow].forEach((b) => { for (let i = 0; i < b.p.length; i++) b.p[i] *= SC; });
    return { solid, glow };
  }
  buildOx(lift) { // the Collective's Ox: the bomber it starts the war with. Slow, turns badly, shoots badly; it exists to carry eight torpedoes to a capital ship and to hang over a world as a shield against bombardment
    // Form: A SHIELD CARRIED OVER A TORPEDO RACK. A thin faceted blast shell on standoffs, wider than everything under it. Under it a plain chassis: a spine with the reactor and two drives, three cross beams out to a sponson each side.
    // The eight torpedoes hang from the two forward beams, four a side of the spine, noses to the open front under the shell's brim; a blast wall behind their tails keeps the launch off the tanks.
    // The cab is a pod on the port sponson's nose, pushed out from under the shell so the pilot sees ahead and below; it is blind above. One long pulse gun under its chin, two short lasers on the starboard sponson.
    // Built at working size (1 unit = 1.5 m), drawn at ten times true size: about 16 x 11 x 3 m
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, SC = 15 / 45;
    const STEEL = this.lin('#4b4a48'), PALE = this.lin('#7d786c'), RED = this.lin('#7c4a36'), RED2 = this.lin('#8f5a40'), RUST = this.lin('#5a3828'), RAIL = this.lin('#333435'), DARK = this.lin('#141518'), COP = this.lin('#8a5a3a'), GLS = this.lin('#1a2b3a'), ENG = this.lin('#3a3c3f'), JET = this.lin('#eef3ff'), ION = this.lin('#8fd0ff'), CAP = this.lin('#6c6d6b'), YELW = this.lin('#a8892e');
    const oc = (y1, y0, w, c, zc) => [[y1 - c, -w], [y1, -(w - c)], [y1, w - c], [y1 - c, w], [y0 + c, w], [y0, w - c], [y0, -(w - c)], [y0 + c, -w], [y1 - c, -w]].map((p) => [p[0], p[1] + (zc || 0)]), S8 = [1.08, 1.0, 1.08, 0.94, 0.72, 0.58, 0.72, 0.94];
    const B = (x, y, z, sx, sy, sz, c) => this.box(solid, x, y, z, sx, sy, sz, c);
    const L = (xs, pf, col, cap) => this.loft(solid, xs, pf, (i, j) => this.shade(col, S8[j]), cap || this.shade(col, 0.7));
    const poly = (pts, map, n0, n1, cf, ce) => { const a = pts.map((p) => map(p[0], p[1], n0)), b = pts.map((p) => map(p[0], p[1], n1)), n = pts.length;
      for (let i = 1; i < n - 1; i++) { this.tri(solid, a[0], a[i], a[i + 1], this.shade(cf, 0.5)); this.tri(solid, b[0], b[i], b[i + 1], cf); }
      for (let i = 0; i < n; i++) this.quad(solid, a[i], a[(i + 1) % n], b[(i + 1) % n], b[i], ce); };
    const jet = (x, y, z, dx, dy, dz) => { B(x, y, z, 0.22, 0.22, 0.22, RAIL); B(x + dx * 0.115, y + dy * 0.115, z + dz * 0.115, dx ? 0.02 : 0.13, dy ? 0.02 : 0.13, dz ? 0.02 : 0.13, DARK); };
    const rib = (a, b, y, h0, h1, w, col) => { const dx = b[0] - a[0], dz = b[1] - a[1], l = Math.hypot(dx, dz), nx = -dz / l * w / 2, nz = dx / l * w / 2, v = (p, s, h) => [p[0] + nx * s, y + h, p[1] + nz * s];
      this.quad(solid, v(a, 1, h0), v(a, -1, h0), v(b, -1, h1), v(b, 1, h1), col); [1, -1].forEach((s) => this.quad(solid, v(a, s, 0), v(a, s, h0), v(b, s, h1), v(b, s, 0), this.shade(col, 0.75))); this.quad(solid, v(a, 1, 0), v(a, -1, 0), v(a, -1, h0), v(a, 1, h0), this.shade(col, 0.6)); this.quad(solid, v(b, 1, 0), v(b, -1, 0), v(b, -1, h1), v(b, 1, h1), this.shade(col, 0.6)); };
    const strut = (p, q, w, col) => { const d = [q[0] - p[0], q[1] - p[1], q[2] - p[2]], l = Math.hypot(d[0], d[1], d[2]), A = d.map((k) => k / l), u = Math.abs(A[1]) > 0.9 ? [1, 0, 0] : [0, 1, 0];
      let Bv = [A[1] * u[2] - A[2] * u[1], A[2] * u[0] - A[0] * u[2], A[0] * u[1] - A[1] * u[0]]; const bl = Math.hypot(Bv[0], Bv[1], Bv[2]); Bv = Bv.map((k) => k / bl); const N = [A[1] * Bv[2] - A[2] * Bv[1], A[2] * Bv[0] - A[0] * Bv[2], A[0] * Bv[1] - A[1] * Bv[0]];
      this.obox(solid, p, A, Bv, N, 0, l, -w / 2, w / 2, -w / 2, w / 2, col); };
    const PZ = -3.1, SZ = 3.0; // port and starboard sponson centre lines
    // ---- the chassis: spine, three cross beams, two sponsons, the engine block
    L([3.5, 3.2, -3.4], (i) => (i === 0 ? oc(0.1, -0.7, 0.34, 0.1) : oc(0.3, -0.9, 0.5, 0.14)), STEEL, RAIL);
    [2.2, 0.6, -1.8].forEach((x) => { B(x, 0.3, (PZ + SZ) / 2, 0.26, 0.2, SZ - PZ, RAIL); B(x, 0.21, (PZ + SZ) / 2, 0.34, 0.03, SZ - PZ - 0.4, STEEL); });
    L([2.3, 1.9, -3.2, -3.5], (i) => ((i === 0 || i === 3) ? oc(0.3, -0.5, 0.26, 0.08, PZ) : oc(0.42, -0.62, 0.36, 0.1, PZ)), STEEL, RAIL);
    L([3.1, 2.7, -3.2, -3.5], (i) => ((i === 0 || i === 3) ? oc(0.3, -0.5, 0.26, 0.08, SZ) : oc(0.42, -0.62, 0.36, 0.1, SZ)), STEEL, RAIL);
    L([-3.3, -3.6, -4.3], (i) => (i === 0 ? oc(0.3, -0.8, 1.3, 0.14) : oc(0.36, -0.9, 1.5, 0.16)), STEEL, RAIL);
    // the sponsons were the rig's side tanks and walkways: ring frames, an access hatch, a cooling grille, the power conduit along the chine, a grab rail, the yard's yellow band
    [[PZ, -1, 1.9], [SZ, 1, 2.7]].forEach((q) => { const z = q[0], sd = q[1], zf = z + sd * 0.36;
      [0.3, -1.0, -2.0, -3.05].forEach((x) => L([x + 0.06, x - 0.06], () => oc(0.455, -0.655, 0.395, 0.1, z), RAIL));
      B(-0.35, -0.06, zf + sd * 0.012, 0.74, 0.52, 0.03, PALE); B(-0.35, -0.06, zf + sd * 0.03, 0.62, 0.4, 0.02, this.shade(PALE, 0.82)); B(-0.1, -0.06, zf + sd * 0.05, 0.05, 0.2, 0.03, RAIL); [0.16, -0.28].forEach((dy) => B(-0.68, -0.06 + dy, zf + sd * 0.035, 0.08, 0.08, 0.04, RAIL));
      B(-1.5, -0.06, zf + sd * 0.006, 0.72, 0.5, 0.02, DARK); for (let k = 0; k < 6; k++) B(-1.5, -0.27 + k * 0.085, zf + sd * 0.025, 0.7, 0.035, 0.04, CAP);
      this.cylX(solid, q[2] - 0.5, -3.0, -0.44, zf + sd * 0.05, 0.045, 0.045, 8, COP, COP, COP); [0.85, -0.6, -1.5, -2.4].forEach((x) => B(x, -0.44, zf + sd * 0.04, 0.07, 0.13, 0.09, RAIL));
      B(-0.9, 0.26, zf + sd * 0.07, 2.0, 0.03, 0.03, RAIL); [0.05, -0.9, -1.85].forEach((x) => B(x, 0.26, zf + sd * 0.035, 0.04, 0.04, 0.07, RAIL));
      B(0.72, -0.1, zf + sd * 0.008, 0.3, 0.82, 0.02, YELW); B(-2.32, 0.1, zf + sd * 0.008, 0.2, 0.26, 0.02, RUST); B(-2.95, -0.3, zf + sd * 0.008, 0.1, 0.4, 0.016, RUST);
      // dampers from the sponson up to the shell's brim: the shell rides on them
      [1.3, -0.65, -2.45].forEach((x) => { strut([x, 0.2, zf - sd * 0.06], [x, 0.56, zf + sd * 0.3], 0.07, CAP); strut([x, 0.3, zf - sd * 0.02], [x, 0.47, zf + sd * 0.14], 0.11, RAIL); });
      // skids: upturned shoes, a brace to each leg
      B(1.0, -0.99, z, 0.3, 0.07, 0.12, RAIL); B(1.17, -0.94, z, 0.12, 0.07, 0.12, RAIL); B(-2.58, -0.99, z, 0.2, 0.07, 0.12, RAIL); [0.5, -2.1].forEach((x) => { strut([x - 0.5, -1.0, z], [x, -0.6, z], 0.06, CAP); B(x, -0.62, z, 0.2, 0.06, 0.2, RAIL); }); });
    // ---- the engine block: a thrust frame, flank radiators, feed lines from the tanks, a plume guard under the shell's lip, the old tow eye
    B(-4.31, -0.27, 0, 0.05, 0.14, 2.94, RAIL); [0.31, -0.85].forEach((y) => B(-4.31, y, 0, 0.05, 0.08, 2.7, RAIL)); [1.42, -1.42].forEach((z) => B(-4.31, -0.27, z, 0.05, 1.1, 0.08, RAIL));
    [0.13, -0.67].forEach((y) => { B(-4.3, y, 0, 0.14, 0.2, 0.26, RAIL); this.engine(solid, glow, -4.36, y, 0, 0.09, 0.2, ENG, JET); });
    [1, -1].forEach((sd) => { B(-3.95, -0.27, sd * 1.5, 0.56, 0.8, 0.05, DARK); for (let k = 0; k < 7; k++) B(-4.19 + k * 0.08, -0.27, sd * 1.535, 0.025, 0.76, 0.07, PALE); B(-3.95, 0.16, sd * 1.53, 0.62, 0.05, 0.08, RAIL); B(-3.95, -0.7, sd * 1.53, 0.62, 0.05, 0.08, RAIL);
      this.cylX(solid, -2.85, -3.35, -0.28, sd * 1.25, 0.11, 0.11, 8, COP, null, null); this.cylX(solid, -3.0, -3.1, -0.28, sd * 1.25, 0.15, 0.15, 8, RAIL, RAIL, RAIL);
      strut([-4.2, 0.36, sd * 1.0], [-4.72, 0.47, sd * 1.0], 0.06, CAP); });
    B(-4.5, 0.47, 0, 0.56, 0.035, 2.7, RAIL); B(-4.77, 0.44, 0, 0.03, 0.09, 2.7, RAIL); for (let k = 0; k < 5; k++) B(-4.5, 0.492, -1.08 + k * 0.54, 0.5, 0.014, 0.05, CAP);
    B(-4.36, -0.84, 0, 0.16, 0.1, 0.5, CAP); B(-4.5, -0.84, 0.17, 0.2, 0.08, 0.06, YELW); B(-4.5, -0.84, -0.17, 0.2, 0.08, 0.06, YELW); B(-4.6, -0.84, 0, 0.06, 0.08, 0.4, YELW);
    [0.75, -0.75].forEach((z) => { this.cylX(solid, -4.28, -4.44, -0.27, z, 0.57, 0.57, 14, RAIL, null, null); this.engine(solid, glow, -4.36, -0.27, z, 0.5, 0.8, ENG, JET); [[0.44, 0.44], [0.44, -0.44], [-0.44, 0.44], [-0.44, -0.44]].forEach((q) => B(-4.42, -0.27 + q[0], z + q[1], 0.3, 0.07, 0.07, PALE)); });
    [PZ, SZ].forEach((z) => { B(-3.5, -0.1, z, 0.2, 0.34, 0.4, RAIL); this.engine(solid, glow, -3.58, -0.1, z, 0.13, 0.26, ENG, JET); });
    B(-3.9, 0.37, 0, 0.6, 0.02, 2.4, DARK); for (let q = 0; q < 5; q++) B(-4.15 + q * 0.12, 0.385, 0, 0.04, 0.02, 2.2, PALE);
    // ---- the torpedoes: eight, four a side of the spine, each in two clamps under the forward beams. Painted noses. The blast wall behind their tails
    [0.8, 1.32, 1.84, 2.36].forEach((az) => [1, -1].forEach((sd) => { const z = sd * az, y = -0.16;
      this.cylX(solid, 2.7, 0.15, y, z, 0.2, 0.2, 12, PALE, null, RAIL); this.cylX(solid, 3.0, 2.7, y, z, 0.06, 0.2, 12, RED2, RED2, null); this.cylX(solid, 2.6, 2.48, y, z, 0.208, 0.208, 12, YELW, null, null); this.cylX(solid, 0.5, 0.15, y, z, 0.215, 0.215, 12, RAIL, null, DARK);
      [2.2, 0.6].forEach((x) => { B(x, 0.12, z, 0.14, 0.2, 0.1, CAP); B(x, y, z, 0.1, 0.06, 0.48, CAP); }); }));
    [1, -1].forEach((sd) => { B(-0.05, -0.2, sd * 1.61, 0.08, 0.8, 2.0, RAIL); for (let q = 0; q < 3; q++) B(-0.1, -0.45 + q * 0.25, sd * 1.61, 0.03, 0.05, 1.9, STEEL);
      // tanks and plumbing behind the wall, either side of the spine
      this.cylX(solid, -0.5, -2.9, -0.28, sd * 1.25, 0.44, 0.44, 14, PALE, PALE, PALE); [-0.8, -2.6].forEach((x) => this.cylX(solid, x + 0.05, x - 0.05, -0.28, sd * 1.25, 0.46, 0.46, 14, RAIL, null, null)); this.cylX(solid, -0.6, -3.3, -0.1, sd * 2.1, 0.09, 0.09, 8, COP, null, null); [-1.2, -2.4].forEach((x) => B(x, 0.05, sd * 2.1, 0.08, 0.3, 0.12, RAIL)); });
    // the screen plant on the spine's nose, between the two banks: a short coil
    this.cylX(solid, 3.6, 3.2, -0.3, 0, 0.2, 0.26, 12, PALE, DARK, null); [3.3, 3.45].forEach((x) => this.cylX(solid, x + 0.04, x - 0.04, -0.3, 0, 0.3, 0.3, 12, COP, null, null));
    // ---- the shell: three thin faceted plates stepping up, on standoffs. Earth red, patched, a steel edge. Heat from the drives leaves through a grille in it
    const SH = [[3.6, -2.2], [3.9, 0.4], [3.0, 3.0], [0.5, 3.75], [-3.2, 3.4], [-4.2, 1.2], [-4.2, -1.6], [-3.0, -3.5], [1.0, -3.6]], cx = -0.2, cz = 0.1, sc = (k) => SH.map((p) => [cx + (p[0] - cx) * k, cz + (p[1] - cz) * k]), M = (u, v, n) => [u, n, v];
    poly(SH, M, 0.55, 0.61, PALE, CAP); poly(sc(0.965), M, 0.61, 0.68, RED, this.shade(RED, 0.7)); poly(sc(0.7), M, 0.68, 0.84, RED2, this.shade(RED, 0.75)); poly(sc(0.4), M, 0.84, 0.95, RED, this.shade(RED, 0.7));
    [[2.2, PZ], [0.6, PZ], [-1.8, PZ], [2.2, SZ], [0.6, SZ], [-1.8, SZ], [2.2, 0], [0.6, 0], [-1.8, 0], [-3.6, 1.0], [-3.6, -1.0]].forEach((q) => B(q[0], 0.46, q[1] * 0.97, 0.16, 0.2, 0.16, CAP));
    [[-2.9, 2.2, 0.9, 0.6], [1.6, -2.4, 0.9, 0.7], [-1.0, -2.7, 0.6, 0.5]].forEach((q, k) => B(q[0], 0.686, q[1], q[2], 0.012, q[3], k % 2 ? RUST : this.shade(RED2, 1.1)));
    B(-3.0, 0.69, -0.4, 0.9, 0.02, 1.6, DARK); for (let q = 0; q < 6; q++) B(-3.35 + q * 0.14, 0.7, -0.4, 0.05, 0.02, 1.5, CAP);
    [[3.4, -1.8], [3.6, 0.4], [2.8, 2.6], [0.5, 3.4], [-3.0, 3.0], [-3.9, 1.1], [-3.9, -1.5], [-2.8, -3.2], [0.9, -3.3]].forEach((q) => B(q[0], 0.69, q[1], 0.1, 0.02, 0.1, RAIL));
    // the shell was the rig's rock canopy. Gussets brace each step at every corner, the plates are bolted in nine segments, the launch side carries the yard's warning chevrons
    { const s1 = sc(0.965), s7 = sc(0.7), s4 = sc(0.4), n = SH.length, mid = (P, i) => [(P[i][0] + P[(i + 1) % n][0]) / 2, (P[i][1] + P[(i + 1) % n][1]) / 2], lerp = (a, b, t) => [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t];
      for (let i = 0; i < n; i++) { rib(lerp(s7[i], s1[i], -0.02), lerp(s7[i], s1[i], 0.9), 0.68, 0.13, 0.025, 0.09, CAP); rib(lerp(s4[i], s7[i], -0.02), lerp(s4[i], s7[i], 0.85), 0.84, 0.09, 0.02, 0.08, CAP);
        rib(mid(s7, i), mid(s1, i), 0.68, 0.006, 0.006, 0.035, this.shade(RED, 0.4)); rib(mid(s4, i), mid(s7, i), 0.84, 0.006, 0.006, 0.035, this.shade(RED, 0.45));
        for (let k = 1; k < 6; k++) { const p = lerp(sc(0.93)[i], sc(0.93)[(i + 1) % n], k / 6); B(p[0], 0.685, p[1], 0.05, 0.016, 0.05, RAIL); } }
      [0, 1].forEach((i) => { const o = sc(0.9), u = sc(0.79), m = 10; for (let k = 0; k < m; k++) { const t0 = 0.08 + 0.84 * k / m, t1 = 0.08 + 0.84 * (k + 1) / m, a = lerp(o[i], o[i + 1], t0), b = lerp(o[i], o[i + 1], t1), c = lerp(u[i], u[i + 1], t1), d = lerp(u[i], u[i + 1], t0);
        this.quad(solid, [a[0], 0.684, a[1]], [b[0], 0.684, b[1]], [c[0], 0.684, c[1]], [d[0], 0.684, d[1]], k % 2 ? DARK : YELW); } });
      // the derrick seat: where the rig's mast stood. Blanked off with a bolted plate; the hoist eye that lifts the whole shell off
      const circ = (r, m) => Array.from({ length: m }, (_, k) => [cx + r * Math.cos(k * 2 * Math.PI / m), cz + r * Math.sin(k * 2 * Math.PI / m)]);
      poly(circ(0.82, 16), M, 0.95, 1.0, RAIL, this.shade(RAIL, 0.8)); poly(circ(0.68, 16), M, 1.0, 1.02, PALE, CAP); circ(0.75, 12).forEach((p) => B(p[0], 1.01, p[1], 0.05, 0.03, 0.05, CAP));
      B(cx, 1.035, cz, 0.44, 0.03, 0.2, RAIL); B(cx, 1.1, cz, 0.3, 0.1, 0.07, CAP); B(cx, 1.1, cz, 0.12, 0.05, 0.075, DARK); B(cx + 0.38, 1.025, cz - 0.3, 0.2, 0.012, 0.16, RUST);
      [[1.75, -1.5], [1.75, 1.6], [-2.2, -1.6], [-2.2, 1.7]].forEach((p) => { B(p[0], 0.88, p[1], 0.2, 0.08, 0.06, CAP); B(p[0], 0.93, p[1], 0.1, 0.06, 0.06, CAP); });
      B(1.9, 0.846, -0.9, 0.6, 0.012, 0.5, RUST); B(-1.9, 0.846, -0.3, 0.4, 0.012, 0.7, this.shade(RED2, 1.12)); B(2.3, 0.686, -1.6, 0.5, 0.012, 0.4, RUST); }
    this.lettering(solid, 'OX 07', [-1.65, 0.85, 2.27], [1, 0, 0], [0, 0, -1], [0, 1, 0], 0.42, PALE);
    // ---- the cab: a pod on the port sponson's nose, clear of the shell's corner. Framed glass over the nose, the long pulse gun under the chin, boarding rungs
    L([4.9, 4.2, 2.4, 1.9], (i) => [oc(-0.2, -0.66, 0.22, 0.08, PZ - 0.2), oc(0.08, -0.86, 0.52, 0.14, PZ - 0.2), oc(0.12, -0.86, 0.56, 0.14, PZ - 0.2), oc(0.3, -0.6, 0.4, 0.12, PZ - 0.1)][i], PALE, STEEL);
    L([4.45, 3.95, 3.15, 2.8], (i) => [oc(0.02, -0.04, 0.3, 0.02, PZ - 0.2), oc(0.4, 0.06, 0.4, 0.11, PZ - 0.2), oc(0.44, 0.09, 0.42, 0.11, PZ - 0.2), oc(0.2, 0.1, 0.32, 0.04, PZ - 0.2)][i], GLS, GLS);
    [[3.99, 3.92, 0.415, 0.415], [3.19, 3.12, 0.455, 0.435]].forEach((g) => this.loft(solid, [g[0], g[1]], () => oc(g[2], 0.05, g[3], 0.115, PZ - 0.2), (i, j) => this.shade(PALE, S8[j]), PALE)); B(3.55, 0.435, PZ - 0.2, 0.8, 0.03, 0.06, PALE);
    L([2.9, 2.75], () => oc(0.135, -0.875, 0.575, 0.145, PZ - 0.2), RED); for (let q = 0; q < 3; q++) B(3.4, -0.65 + q * 0.2, PZ - 0.2 - 0.575, 0.24, 0.03, 0.05, RAIL);
    B(4.3, -0.74, PZ - 0.2, 0.7, 0.2, 0.3, RAIL); this.cylX(solid, 6.9, 4.5, -0.76, PZ - 0.2, 0.045, 0.045, 8, RAIL, DARK, null); this.cylX(solid, 5.5, 4.6, -0.76, PZ - 0.2, 0.08, 0.08, 8, CAP, CAP, null); this.cylX(solid, 6.95, 6.75, -0.76, PZ - 0.2, 0.07, 0.07, 8, CAP, DARK, null);
    // ---- starboard sponson's nose: two short lasers in a block, a ranging head; jets on all four corners; skids
    B(3.0, -0.1, SZ, 0.6, 0.5, 0.6, PALE); [0.14, -0.14].forEach((dz) => this.cylX(solid, 3.9, 3.2, -0.1, SZ + dz, 0.04, 0.04, 8, RAIL, DARK, null)); B(3.1, 0.2, SZ, 0.2, 0.12, 0.2, RAIL); B(3.205, 0.2, SZ, 0.012, 0.07, 0.12, DARK);
    jet(1.2, -0.1, PZ - 0.47, 0, 0, -1); jet(-2.6, -0.1, PZ - 0.47, 0, 0, -1); jet(1.6, -0.1, SZ + 0.47, 0, 0, 1); jet(-2.6, -0.1, SZ + 0.47, 0, 0, 1); [PZ, SZ].forEach((z) => { jet(1.0, -0.73, z, 0, -1, 0); jet(-2.9, -0.73, z, 0, -1, 0); });
    [PZ, SZ].forEach((z) => { B(-0.8, -1.02, z, 3.4, 0.07, 0.12, RAIL); [0.5, -2.1].forEach((x) => B(x, -0.82, z, 0.1, 0.4, 0.1, CAP)); });
    this.box(glow, 2.28, 0.3, SZ + 0.3, 0.05, 0.07, 0.07, this.lin('#5aff8a')); this.box(glow, 1.88, 0.3, PZ - 0.3, 0.05, 0.07, 0.07, this.lin('#ff5a4a'));
    // ---- the working side. The torpedo bay was the rig's charge carrier: each torpedo rides a launch rail hung from the two beams, a yellow stop on the rail's end, an arming tag, a dark seeker in the nose; soot on the blast wall behind every tail
    [0.8, 1.32, 1.84, 2.36].forEach((az) => [1, -1].forEach((sd) => { const z = sd * az, y = -0.16;
      B(1.4, 0.1, z, 2.6, 0.08, 0.14, RAIL); B(1.4, 0.05, z, 2.4, 0.03, 0.06, CAP); B(2.73, 0.09, z, 0.06, 0.13, 0.17, YELW); [1.9, 0.95].forEach((x) => B(x, 0.045, z, 0.22, 0.05, 0.11, CAP));
      this.cylX(solid, 3.03, 2.97, y, z, 0.025, 0.075, 10, DARK, DARK, null); this.cylX(solid, 1.55, 1.45, y, z, 0.206, 0.206, 12, RAIL, null, null); B(1.2, y - 0.2, z, 0.3, 0.012, 0.1, this.shade(PALE, 0.7)); B(2.33, y - 0.215, z, 0.1, 0.03, 0.05, RED2);
      B(0.0, y, z, 0.02, 0.36, 0.4, DARK); [0.7854, 2.3562, 3.927, 5.4978].forEach((a) => this.obox(solid, [0.17, y, z], [1, 0, 0], [0, Math.sin(a), Math.cos(a)], [0, Math.cos(a), -Math.sin(a)], 0, 0.42, 0.17, 0.275, -0.014, 0.014, RAIL)); B(0.3, 0.02, z, 0.05, 0.1, 0.05, COP); }));
    // the spine's belly: ring frames, the reactor's access plates, its cooling grille, the power conduit down both sides, one aiming head under the nose
    [2.75, 1.4, -0.6, -2.6].forEach((x) => L([x + 0.05, x - 0.05], () => oc(0.33, -0.94, 0.535, 0.145), RAIL));
    B(2.05, -0.905, 0, 1.0, 0.03, 0.6, PALE); [2.4, 1.7].forEach((x) => B(x, -0.925, 0, 0.05, 0.02, 0.24, RAIL)); B(0.4, -0.905, 0, 1.5, 0.03, 0.6, this.shade(PALE, 0.8)); B(0.4, -0.922, 0.18, 0.5, 0.012, 0.16, RUST); [[1.05, 0.24], [1.05, -0.24], [-0.25, 0.24], [-0.25, -0.24]].forEach((q) => B(q[0], -0.925, q[1], 0.06, 0.02, 0.06, RAIL));
    B(-1.6, -0.9, 0, 1.6, 0.02, 0.62, DARK); for (let q = 0; q < 10; q++) B(-2.32 + q * 0.16, -0.915, 0, 0.05, 0.035, 0.6, CAP);
    [1, -1].forEach((sd) => { this.cylX(solid, 3.0, -3.25, -0.52, sd * 0.545, 0.04, 0.04, 8, COP, COP, COP); [2.0, 0.2, -1.2].forEach((x) => B(x, -0.52, sd * 0.53, 0.07, 0.12, 0.08, RAIL)); });
    B(3.0, -0.95, 0, 0.34, 0.12, 0.3, RAIL); B(3.175, -0.95, 0, 0.012, 0.07, 0.16, DARK); B(-3.0, -0.93, 0, 0.2, 0.06, 0.2, YELW);
    // tanks: hangers from the after beam, a drain valve under each; the sponsons' belly plates; the engine block's two drive hatches
    [1, -1].forEach((sd) => { B(-1.8, 0.17, sd * 1.25, 0.22, 0.1, 0.44, CAP); B(-1.7, -0.74, sd * 1.25, 0.16, 0.06, 0.16, YELW); this.cylX(solid, -1.2, -1.3, -0.28, sd * 1.25, 0.45, 0.45, 14, RUST, null, null);
      B(-3.95, -0.905, sd * 0.75, 0.5, 0.03, 0.8, this.shade(PALE, 0.8)); B(-3.95, -0.925, sd * 0.75, 0.06, 0.02, 0.3, RAIL); });
    [PZ, SZ].forEach((z) => { B(-0.75, -0.625, z, 1.3, 0.02, 0.4, this.shade(PALE, 0.8)); B(-0.75, -0.64, z, 0.06, 0.02, 0.2, RAIL); B(1.55, -0.625, z, 0.4, 0.02, 0.36, RUST); });
    // the shell's underside: a ring girder and a rib to every corner carry the plates; primer shows where the paint never went
    { const n = SH.length, r0 = sc(0.3), r6 = sc(0.62), r9 = sc(0.97);
      for (let i = 0; i < n; i++) { rib(r0[i], r9[i], 0.47, 0.08, 0.08, 0.09, CAP); rib(r6[i], r6[(i + 1) % n], 0.49, 0.06, 0.06, 0.08, RAIL); }
      [[2.6, 1.3, 0.7, 0.9], [-2.6, 2.4, 0.8, 0.6], [2.4, -2.4, 0.7, 0.6], [-3.3, -1.9, 0.6, 0.9], [0.2, 3.1, 1.0, 0.5]].forEach((q, k) => B(q[0], 0.545, q[1], q[2], 0.012, q[3], k % 2 ? RUST : RED)); }
    [solid, glow].forEach((b) => { for (let i = 0; i < b.p.length; i++) b.p[i] *= SC; });
    return { solid, glow };
  }
  buildFang(lift) { // the Collective's Fang (was the Needle): the fastest and most agile fighter there is, with the weakest gun. It lives by not being hit
    // Form: TWO ENGINES, EACH WITH A LONG FINGER OUT FRONT, THE PILOT SLUNG BETWEEN. Each side is one member bow to stern: a long curved blade, a shoulder, the engine nacelle.
    // The blades are the point: they carry the forward steering jets five metres ahead of the centre of mass, the stub wings carry the after ones. Jets that far apart turn the craft harder than anything else flying.
    // One small laser under the nose, on the centreline, firing down the open lane between the blades. Light plate on a dark frame, one faded accent.
    // Built at working size (1 unit = 1 m), drawn at ten times true size: about 10 x 6 x 1.5 m
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, SC = 10 / 45;
    const PL = this.lin('#8e928f'), PL2 = this.lin('#70747a'), FRAME = this.lin('#2b2d30'), DARK = this.lin('#141518'), ACC = this.lin('#3f7f78'), COP = this.lin('#8a5a3a'), GLS = this.lin('#1a2b3a'), ENG = this.lin('#3a3c3f'), JET = this.lin('#eef3ff'), CAP = this.lin('#6c6d6b'), YELW = this.lin('#a8892e'), RUST = this.lin('#6b4632');
    const oc = (y1, y0, w, c, zc) => [[y1 - c, -w], [y1, -(w - c)], [y1, w - c], [y1 - c, w], [y0 + c, w], [y0, w - c], [y0, -(w - c)], [y0 + c, -w], [y1 - c, -w]].map((p) => [p[0], p[1] + (zc || 0)]), S8 = [1.08, 1.0, 1.08, 0.94, 0.72, 0.58, 0.72, 0.94];
    const B = (x, y, z, sx, sy, sz, c) => this.box(solid, x, y, z, sx, sy, sz, c);
    const L = (xs, pf, col, cap) => this.loft(solid, xs, pf, (i, j) => this.shade(col, S8[j]), cap || this.shade(col, 0.7));
    const poly = (pts, map, n0, n1, cf, ce) => { const a = pts.map((p) => map(p[0], p[1], n0)), b = pts.map((p) => map(p[0], p[1], n1)), n = pts.length;
      for (let i = 1; i < n - 1; i++) { this.tri(solid, a[0], a[i], a[i + 1], this.shade(cf, 0.5)); this.tri(solid, b[0], b[i], b[i + 1], cf); }
      for (let i = 0; i < n; i++) this.quad(solid, a[i], a[(i + 1) % n], b[(i + 1) % n], b[i], ce); };
    const strut = (p, q, w, col) => { const d = [q[0] - p[0], q[1] - p[1], q[2] - p[2]], l = Math.hypot(d[0], d[1], d[2]), A = d.map((k) => k / l), u = Math.abs(A[1]) > 0.9 ? [1, 0, 0] : [0, 1, 0];
      let Bv = [A[1] * u[2] - A[2] * u[1], A[2] * u[0] - A[0] * u[2], A[0] * u[1] - A[1] * u[0]]; const bl = Math.hypot(Bv[0], Bv[1], Bv[2]); Bv = Bv.map((k) => k / bl); const N = [A[1] * Bv[2] - A[2] * Bv[1], A[2] * Bv[0] - A[0] * Bv[2], A[0] * Bv[1] - A[1] * Bv[0]];
      this.obox(solid, p, A, Bv, N, 0, l, -w / 2, w / 2, -w / 2, w / 2, col); };
    // a steering jet: a pale collar proud of the face, a dark mouth. d = unit direction it fires in
    const jet = (x, y, z, d, s) => { const k = s || 0.16; B(x + d[0] * 0.03, y + d[1] * 0.03, z + d[2] * 0.03, d[0] ? 0.06 : k, d[1] ? 0.06 : k, d[2] ? 0.06 : k, CAP); B(x + d[0] * 0.062, y + d[1] * 0.062, z + d[2] * 0.062, d[0] ? 0.01 : k * 0.62, d[1] ? 0.01 : k * 0.62, d[2] ? 0.01 : k * 0.62, DARK); };
    const BZ = 1.15;
    // ---- the pilot's hull: a short pod between the engines. Dark keel frame under it, a glazed canopy forward, a heat spine aft, the screen coil and one tiny engine in the tail
    L([2.5, 2.0, 0.6, -1.6, -2.3], (i) => [oc(0.0, -0.3, 0.16, 0.06), oc(0.2, -0.42, 0.36, 0.12), oc(0.42, -0.5, 0.5, 0.14), oc(0.42, -0.5, 0.5, 0.14), oc(0.25, -0.35, 0.34, 0.1)][i], PL, FRAME);
    B(-0.3, -0.52, 0, 3.2, 0.1, 0.56, FRAME); [1.2, 0.2, -0.8].forEach((x) => B(x, -0.585, 0, 0.5, 0.03, 0.4, PL2));
    L([1.95, 1.5, 0.7, 0.25], (i) => [oc(0.24, 0.17, 0.2, 0.02), oc(0.62, 0.3, 0.3, 0.1), oc(0.68, 0.38, 0.32, 0.1), oc(0.5, 0.4, 0.26, 0.04)][i], GLS, GLS);
    [[1.53, 1.47, 0.635, 0.315], [0.73, 0.67, 0.695, 0.335]].forEach((g) => this.loft(solid, [g[0], g[1]], () => oc(g[2], 0.3, g[3], 0.105), (i, j) => this.shade(PL, S8[j]), PL)); B(1.1, 0.665, 0, 0.84, 0.03, 0.05, PL);
    L([2.0, 1.9], () => oc(0.26, 0.1, 0.38, 0.08), ACC); B(1.2, 0.15, 0.505, 0.3, 0.1, 0.012, YELW); B(1.2, 0.15, -0.505, 0.3, 0.1, 0.012, YELW);
    L([0.25, -2.0], (i) => (i === 0 ? oc(0.56, 0.4, 0.24, 0.06) : oc(0.46, 0.3, 0.18, 0.05)), PL2, FRAME); for (let q = 0; q < 7; q++) B(-0.3 - q * 0.22, 0.52 - q * 0.011, 0, 0.08, 0.03, 0.3, DARK);
    [-1.75, -1.95].forEach((x) => this.cylX(solid, x + 0.06, x - 0.06, -0.05, 0, 0.47, 0.47, 12, COP, COP, COP)); this.cylX(solid, -2.3, -2.5, -0.05, 0, 0.22, 0.22, 10, FRAME, null, null); this.engine(solid, glow, -2.42, -0.05, 0, 0.16, 0.3, ENG, JET);
    // the centre body: one dark frame that the pod sits in and both nacelles are bolted to. Pale shoulder plates flare from the pod's nose out to the blade roots, so the plan is one hull, not three tubes
    L([1.3, 0.5, -2.4, -2.95], (i) => [oc(0.05, -0.25, 0.3, 0.1), oc(0.3, -0.42, 0.78, 0.12), oc(0.3, -0.42, 0.78, 0.12), oc(0.18, -0.3, 0.62, 0.1)][i], FRAME, DARK);
    [1, -1].forEach((sd) => { const Ms = (u, v, n) => [u, n, sd * v];
      poly([[2.0, 0.3], [0.85, 0.66], [0.3, 0.66], [0.3, 0.42], [1.4, 0.3]], Ms, -0.12, 0.13, PL, PL2); poly([[1.6, 0.36], [0.9, 0.6], [0.5, 0.6], [0.5, 0.46]], Ms, 0.13, 0.145, PL2, PL2);
      B(-0.75, 0.31, sd * 0.56, 1.5, 0.04, 0.16, PL2); B(-1.95, 0.31, sd * 0.56, 0.6, 0.04, 0.16, PL2); for (let q = 0; q < 4; q++) B(-1.4 - q * 0.001, 0.31, sd * 0.56, 0.02, 0.05, 0.16, DARK);
      B(0.05, 0.325, sd * 0.56, 0.3, 0.03, 0.12, DARK); B(-2.5, 0.2, sd * 0.45, 0.5, 0.06, 0.2, CAP); });
    B(-2.8, -0.05, 0, 0.16, 0.34, 1.5, FRAME); [0.42, -0.42].forEach((z) => B(-2.9, -0.05, z, 0.1, 0.2, 0.1, CAP));
    // pod fittings: an equipment hump with one flush search plate behind the canopy, a whip aerial, the fuelling point, boarding rungs to port, panel seams
    L([0.2, -0.5], (i) => (i === 0 ? oc(0.64, 0.5, 0.2, 0.05) : oc(0.58, 0.44, 0.16, 0.04)), PL, PL2); B(-0.15, 0.645, 0, 0.3, 0.012, 0.2, DARK); strut([-0.45, 0.58, 0.08], [-1.1, 1.05, 0.08], 0.025, FRAME);
    B(0.9, 0.05, 0.505, 0.14, 0.14, 0.014, FRAME); B(0.9, 0.05, 0.512, 0.08, 0.08, 0.014, YELW); for (let q = 0; q < 3; q++) B(1.55, -0.2 + q * 0.17, -0.47 + q * 0.012, 0.2, 0.03, 0.05, FRAME);
    [0.45, -0.6, -1.3].forEach((x) => B(x, 0.425, 0, 0.025, 0.012, 0.7, FRAME)); B(-0.95, 0.1, 0.505, 0.5, 0.3, 0.012, PL2); B(-0.95, 0.1, -0.505, 0.5, 0.3, 0.012, PL2);
    // the laser: one, under the nose, on the centreline
    // A chin fairing grown out of the keel holds the laser's body; two capacitors lie beside it with their copper feed; a finned cooling jacket; a slim barrel; the emitter head with one dark lens in a copper ring and three focus claws
    { const gy = -0.56;
      L([2.75, 2.45, 1.3, 0.9], (i) => [oc(gy + 0.1, gy - 0.1, 0.1, 0.04), oc(gy + 0.16, gy - 0.14, 0.17, 0.06), oc(gy + 0.18, gy - 0.16, 0.2, 0.07), oc(gy + 0.12, gy - 0.06, 0.14, 0.05)][i], PL, FRAME); L([2.2, 2.08], () => oc(gy + 0.19, gy - 0.17, 0.21, 0.07), ACC); B(1.7, gy - 0.165, 0, 0.5, 0.012, 0.2, PL2);
      [1, -1].forEach((sd) => { this.cylX(solid, 2.0, 1.25, gy + 0.02, sd * 0.27, 0.07, 0.07, 10, FRAME, CAP, CAP); [1.85, 1.6, 1.38].forEach((x) => this.cylX(solid, x + 0.03, x - 0.03, gy + 0.02, sd * 0.27, 0.08, 0.08, 10, COP, null, null)); strut([1.25, gy + 0.02, sd * 0.27], [1.0, gy + 0.1, sd * 0.2], 0.035, COP); B(1.62, gy + 0.02, sd * 0.215, 0.5, 0.05, 0.05, FRAME); });
      this.cylX(solid, 3.3, 2.7, gy, 0, 0.07, 0.075, 10, FRAME, FRAME, null); for (let q = 0; q < 6; q++) this.cylX(solid, 3.24 - q * 0.09, 3.21 - q * 0.09, gy, 0, 0.105, 0.105, 10, CAP, CAP, CAP);
      this.cylX(solid, 3.95, 3.3, gy, 0, 0.038, 0.038, 8, FRAME, null, null); this.cylX(solid, 3.62, 3.55, gy, 0, 0.055, 0.055, 8, CAP, CAP, CAP);
      this.cylX(solid, 4.1, 3.93, gy, 0, 0.075, 0.065, 10, CAP, null, null); this.cylX(solid, 4.105, 4.07, gy, 0, 0.08, 0.08, 10, COP, null, null); this.cylX(solid, 4.1, 4.09, gy, 0, 0.055, 0.055, 10, DARK, DARK, DARK);
      [0, 2.0944, 4.1888].forEach((a) => B(4.14, gy + Math.cos(a) * 0.075, Math.sin(a) * 0.075, 0.12, 0.025, 0.025, FRAME)); }
    // ---- the belly: the keel's frames and plates, one flush ranging plate, three yellow cradle lugs (how a Nest's rack holds it), the centre body's coolers either side of the keel, a short ventral strake aft for flying in air
    [0.75, -0.3, -1.35].forEach((x) => B(x, -0.55, 0, 0.06, 0.13, 0.6, FRAME)); B(-1.6, -0.585, 0, 0.3, 0.02, 0.3, DARK); B(-1.6, -0.6, 0, 0.2, 0.012, 0.2, CAP);
    [[0.75, 0], [-1.9, 0.5], [-1.9, -0.5]].forEach((q) => { B(q[0], q[1] ? -0.46 : -0.63, q[1], 0.16, 0.1, 0.12, YELW); B(q[0], q[1] ? -0.5 : -0.67, q[1], 0.06, 0.05, 0.18, FRAME); });
    [1, -1].forEach((sd) => { B(-0.55, -0.43, sd * 0.47, 1.5, 0.02, 0.24, DARK); for (let q = 0; q < 9; q++) B(-1.2 + q * 0.16, -0.445, sd * 0.47, 0.05, 0.035, 0.22, CAP); B(0.6, -0.43, sd * 0.5, 0.5, 0.025, 0.26, PL2); B(-2.3, -0.36, sd * 0.4, 0.5, 0.03, 0.3, PL2); });
    poly([[-1.5, -0.58], [-2.5, -0.58], [-2.75, -0.86], [-2.35, -0.86]], (u, v, n) => [u, v, n], -0.03, 0.03, PL, FRAME); B(-2.55, -0.875, 0, 0.44, 0.03, 0.08, FRAME);
    // ---- each side: boom, shoulder, nacelle, engine, stub wing
    [1, -1].forEach((sd) => { const z = sd * BZ;
      // the nacelle: light shell on a dark thrust frame, the accent band, a heat grille on top, an access hatch outboard
      L([0.9, 0.3, -2.6, -3.0], (i) => [oc(0.2, -0.2, 0.56, 0.08, z + sd * 0.03), oc(0.5, -0.5, 0.56, 0.16, z), oc(0.56, -0.56, 0.62, 0.18, z), oc(0.5, -0.5, 0.56, 0.16, z)][i], PL, FRAME);
      L([-0.3, -0.62], () => oc(0.535, -0.535, 0.595, 0.172, z), ACC); [-1.55, -2.45].forEach((x) => L([x + 0.04, x - 0.04], () => oc(0.575, -0.575, 0.635, 0.185, z), FRAME));
      B(-2.0, 0.555, z, 0.7, 0.02, 0.6, DARK); for (let q = 0; q < 6; q++) B(-2.28 + q * 0.11, 0.57, z, 0.04, 0.03, 0.56, CAP);
      B(-1.1, 0, z + sd * 0.615, 0.6, 0.44, 0.02, PL2); B(-2.75, 0.2, z + sd * 0.565, 0.3, 0.3, 0.02, DARK); B(-0.05, 0.545, z + sd * 0.1, 0.3, 0.012, 0.24, RUST); B(-0.9, 0, z + sd * 0.63, 0.05, 0.16, 0.02, FRAME); B(-1.1, -0.57, z, 0.7, 0.02, 0.6, PL2);
      B(-0.75, 0.345, sd * 0.47, 1.9, 0.05, 0.05, COP);
      this.cylX(solid, -2.95, -3.2, 0, z, 0.6, 0.6, 14, FRAME, null, null); this.engine(solid, glow, -3.1, 0, z, 0.52, 0.95, ENG, JET); [[0.47, 0.47], [0.47, -0.47], [-0.47, 0.47], [-0.47, -0.47]].forEach((q) => B(-3.2, q[0], z + q[1], 0.34, 0.07, 0.07, CAP));
      // the blade: the nacelle flattens forward into a long curved fang. A dark frame with a light plate bolted on each face, so the frame shows as a dark edge all round.
      // It is a lever, not a weapon: the jet knuckle near its tip sits five metres ahead of the centre of mass; the propellant line runs up its inner edge
      const BP = [[0.6, -0.56], [6.4, -0.42], [6.4, -0.34], [5.2, -0.05], [3.4, 0.3], [1.6, 0.56], [0.6, 0.62]], hh = (x) => 0.2 - (x - 0.6) * 0.0293, bc = [3.2, 0.02];
      const blade = (pts, dy, col, ce) => { const n = pts.length, T = pts.map((p) => [p[0], hh(p[0]) + dy, sd * (BZ + p[1])]), U = pts.map((p) => [p[0], -hh(p[0]) - dy, sd * (BZ + p[1])]);
        for (let i = 1; i < n - 1; i++) { this.tri(solid, T[0], T[i], T[i + 1], col); this.tri(solid, U[0], U[i], U[i + 1], this.shade(col, 0.6)); } for (let i = 0; i < n; i++) this.quad(solid, U[i], U[(i + 1) % n], T[(i + 1) % n], T[i], ce); };
      const span = (x) => { let lo = 9, hi = -9; for (let i = 0; i < BP.length; i++) { const p = BP[i], q = BP[(i + 1) % BP.length]; if ((p[0] - x) * (q[0] - x) <= 0 && p[0] !== q[0]) { const v = p[1] + (q[1] - p[1]) * (x - p[0]) / (q[0] - p[0]); lo = Math.min(lo, v); hi = Math.max(hi, v); } } return [lo, hi]; };
      blade(BP, 0, FRAME, this.shade(FRAME, 0.8)); blade(BP.map((p) => [bc[0] + (p[0] - bc[0]) * 0.93, bc[1] + (p[1] - bc[1]) * 0.8]), 0.022, PL, PL2);
      [2.0, 3.3, 4.5].forEach((x) => { const v = span(x), w = (v[1] - v[0]) * 0.8, c = bc[1] + ((v[0] + v[1]) / 2 - bc[1]) * 0.8; [1, -1].forEach((u) => B(x, u * (hh(x) + 0.024), sd * (BZ + c), 0.035, 0.012, w, FRAME)); });
      { const v = span(1.35), w = (v[1] - v[0]) * 0.8, c = bc[1] + ((v[0] + v[1]) / 2 - bc[1]) * 0.8; [1, -1].forEach((u) => B(1.35, u * (hh(1.35) + 0.025), sd * (BZ + c), 0.3, 0.012, w, ACC)); B(3.85, hh(3.85) + 0.026, sd * (BZ - 0.12), 0.4, 0.012, 0.2, PL2); B(4.0, hh(4.0) + 0.026, sd * (BZ - 0.2), 0.1, 0.012, 0.1, YELW); }
      L([1.0, 0.82], () => oc(0.235, -0.235, 0.61, 0.09, z + sd * 0.03), FRAME);
      [1, -1].forEach((u) => { strut([1.05, u * (hh(1.05) + 0.045), sd * (BZ + 0.08)], [5.05, u * (hh(5.05) + 0.04), sd * (BZ - 0.27)], 0.07, FRAME); strut([1.05, u * (hh(1.05) + 0.06), sd * (BZ + 0.08)], [3.0, u * (hh(3.0) + 0.055), sd * (BZ - 0.09)], 0.035, CAP); });
      blade([[5.72, -0.335], [6.15, -0.33], [6.15, -0.275], [5.72, -0.18]], 0.03, ACC, ACC); blade([[1.0, 0.2], [1.75, 0.16], [1.75, 0.4], [1.0, 0.49]], 0.034, PL2, FRAME);
      B(5.0, hh(5.0) + 0.026, sd * (BZ - 0.2), 0.3, 0.012, 0.16, DARK); B(3.65, hh(3.65) + 0.026, sd * (BZ + 0.1), 0.26, 0.012, 0.1, RUST);
      strut([0.95, hh(0.95) + 0.05, sd * (BZ - 0.44)], [5.1, hh(5.1) + 0.05, sd * (BZ - 0.385)], 0.045, COP); [1.8, 2.9, 4.0].forEach((x) => B(x, hh(x) + 0.05, sd * (BZ - 0.44 + (x - 0.95) * 0.0133), 0.07, 0.07, 0.08, FRAME));
      { const kz = sd * (BZ - 0.265); B(5.35, 0, kz, 0.46, 0.2, 0.32, FRAME); B(5.6, 0, kz, 0.06, 0.14, 0.24, CAP); jet(5.35, 0.1, kz, [0, 1, 0]); jet(5.35, -0.1, kz, [0, -1, 0]); jet(5.35, 0, kz + 0.16, [0, 0, 1], 0.13); jet(5.35, 0, kz - 0.16, [0, 0, -1], 0.13); }
      // the stub wing: a radiator with the after steering jets in a pod at its tip, as far outboard as the forward ones are far ahead
      const M = (u, v, n) => [u, n, sd * (BZ + v)];
      poly([[-0.7, 0.6], [-1.75, 1.75], [-2.45, 1.75], [-2.6, 0.6]], M, -0.05, 0.05, PL, PL2); poly([[-1.05, 0.72], [-1.8, 1.55], [-2.3, 1.55], [-2.4, 0.72]], M, 0.05, 0.062, DARK, DARK);
      for (let q = 0; q < 4; q++) strut([-1.0 - q * 0.02, 0.07, sd * (BZ + 0.86 + q * 0.2)], [-2.4 + q * 0.03, 0.07, sd * (BZ + 0.86 + q * 0.2)], 0.035, CAP);
      const tz = sd * (BZ + 1.82); B(-2.1, 0, tz, 0.9, 0.22, 0.2, FRAME); B(-1.6, 0, tz, 0.14, 0.16, 0.16, PL);
      jet(-2.1, 0.11, tz, [0, 1, 0]); jet(-2.1, -0.11, tz, [0, -1, 0]); jet(-2.25, 0, tz + sd * 0.1, [0, 0, sd]); jet(-2.55, 0, tz, [-1, 0, 0], 0.13);
      this.box(glow, -1.52, 0, tz, 0.04, 0.07, 0.07, this.lin(sd > 0 ? '#5aff8a' : '#ff5a4a'));
      // under the nacelle: a second heat grille, the engine's drain, soot aft; under the wing: the radiator's lower face; under the blade tip: soot round the down jet
      B(-2.0, -0.565, z, 0.7, 0.02, 0.6, DARK); for (let q = 0; q < 6; q++) B(-2.28 + q * 0.11, -0.58, z, 0.04, 0.03, 0.56, CAP); B(-0.1, -0.555, z, 0.5, 0.02, 0.5, PL2); B(-0.1, -0.57, z, 0.05, 0.02, 0.2, FRAME); B(-2.8, -0.545, z, 0.26, 0.02, 0.5, DARK); B(-1.45, -0.585, z + sd * 0.3, 0.1, 0.03, 0.1, YELW);
      poly([[-1.05, 0.72], [-1.8, 1.55], [-2.3, 1.55], [-2.4, 0.72]], M, -0.062, -0.05, DARK, DARK); for (let q = 0; q < 4; q++) strut([-1.0 - q * 0.02, -0.07, sd * (BZ + 0.86 + q * 0.2)], [-2.4 + q * 0.03, -0.07, sd * (BZ + 0.86 + q * 0.2)], 0.035, CAP);
      B(5.0, -hh(5.0) - 0.026, sd * (BZ - 0.2), 0.3, 0.012, 0.16, DARK); B(3.0, -hh(3.0) - 0.026, sd * (BZ + 0.12), 0.5, 0.012, 0.2, PL2); B(4.2, -hh(4.2) - 0.026, sd * (BZ - 0.02), 0.12, 0.012, 0.1, YELW);
      strut([-0.35, -0.76, z], [-0.8, -0.56, z], 0.05, CAP); strut([-2.2, -0.76, z], [-1.8, -0.56, z], 0.05, CAP); B(-2.08, -0.76, z, 0.14, 0.07, 0.1, FRAME);
      // skid under the nacelle
      B(-1.3, -0.78, z, 1.5, 0.05, 0.1, FRAME); B(-0.5, -0.76, z, 0.14, 0.07, 0.1, FRAME); [-0.8, -1.8].forEach((x) => B(x, -0.66, z, 0.08, 0.22, 0.08, CAP)); });
    [1, -1].forEach((sd) => { B(0.35, -0.68, sd * 0.2, 0.07, 0.2, 0.07, CAP); B(0.35, -0.78, sd * 0.2, 0.5, 0.05, 0.1, FRAME); B(0.63, -0.76, sd * 0.2, 0.1, 0.07, 0.1, FRAME); });
    // marks: the number on the port nacelle, kill ticks by the canopy, a patch
    this.lettering(solid, '03', [-1.45, 0.562, -BZ + 0.3], [1, 0, 0], [0, 0, -1], [0, 1, 0], 0.6, FRAME);
    this.lettering(solid, 'FANG', [2.1, 0.2 - 1.5 * 0.0293 + 0.024, BZ + 0.275], [1, -0.0293, 0], [0, 0, -1], [0.0293, 1, 0], 0.24, FRAME);
    for (let q = 0; q < 4; q++) B(0.1 - q * 0.09, 0.2, 0.505, 0.04, 0.14, 0.012, FRAME); B(-0.9, 0.425, 0.3, 0.4, 0.012, 0.2, RUST);
    [solid, glow].forEach((b) => { for (let i = 0; i < b.p.length; i++) b.p[i] *= SC; });
    return { solid, glow };
  }
  buildSnare(lift) { // the Collective's Snare: the trap. A broken ring of gravity-projector segments taken off Subpoenas, laid flat and carried ahead of a short, thick, heavily framed hull.
    // The gap in the ring points up the lane; whatever comes down it is pulled out of the Deep into the open jaw. The hull behind is a power house with a crew in it: built to stay alive, guns to keep fighters off its back
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, rnd = this.rng(9157);
    const ARM = this.lin('#a3a5a4'), ARM2 = this.lin('#8b8e90'), CORE = this.lin('#2f3236'), CORE2 = this.lin('#3d4146'), SKY = this.lin('#5aa9d6'), COP = this.lin('#8a5a3c');
    const DARK = this.lin('#16181b'), RAIL = this.lin('#494b4d'), PALE = this.lin('#b9bbb8'), GUN = this.lin('#74777a'), ENG = this.lin('#3a3c3f'), JET = this.lin('#eef3ff'), COLD = this.lin('#dfe9ff'), YEL = this.lin('#b9952a');
    const NEW = this.lin('#7d838d'), NEWD = this.lin('#565b64'); // the ring segments keep their Hand steel: they were not made here
    const o = { riv: 1, course: 1 };
    const oc = (y1, y0, w, c) => [[y1 - c, -w], [y1, -(w - c)], [y1, w - c], [y1 - c, w], [y0 + c, w], [y0, w - c], [y0, -(w - c)], [y0 + c, -w], [y1 - c, -w]], S8 = [1.08, 1.0, 1.08, 0.94, 0.72, 0.58, 0.72, 0.94];
    const poly = (pts, map, n0, n1, cf, ce) => { const a = pts.map((p) => map(p[0], p[1], n0)), b = pts.map((p) => map(p[0], p[1], n1)), n = pts.length;
      for (let i = 1; i < n - 1; i++) { this.tri(solid, a[0], a[i], a[i + 1], this.shade(cf, 0.6)); this.tri(solid, b[0], b[i], b[i + 1], cf); }
      for (let i = 0; i < n; i++) this.quad(solid, a[i], a[(i + 1) % n], b[(i + 1) % n], b[i], ce); };
    const oct = (r) => { const p = []; for (let q = 0; q < 8; q++) p.push([Math.cos(q * 0.7854 + 0.3927) * r, Math.sin(q * 0.7854 + 0.3927) * r]); return p; };
    const tub = (x, y, z, sg, up, h) => { poly(oct(0.24), (u, v, n) => [x + u, y + up * n, z + v], -0.06, h, ARM2, this.shade(ARM2, 0.75)); poly(oct(0.18), (u, v, n) => [x + u, y + up * n, z + v], h, h + 0.04, RAIL, this.shade(RAIL, 0.8));
      this.mountGun(solid, glow, 'claser', x, y + up * (h + 0.04), z, 'x', sg, 0.055, GUN, up); };
    const sjet = (x, y, zf, sd, k, n) => { const w = (n * 1.24 + 0.9) * k; this.box(solid, x, y, zf + sd * 0.03, w, 2.3 * k, 0.14, ARM2); this.wthr(solid, x, y, zf + sd * 0.1, sd, k, n, ARM2); };
    const vjet = (x, y, z, up, k) => { this.box(solid, x, y + up * 0.03, z, 2.8 * k, 0.14, 1.6 * k, ARM2); this.vthr(solid, x, y + up * 0.1, z, up, k, ARM2); };
    // ---- the ring. Same radius and section as the Subpoena's, because it is the Subpoena's. Ten segments of thirty degrees; the two that would close the bow are left out
    const XR = 3.2, RO = 3.333, RI = 2.778, RH = 0.25, D = Math.PI / 180;
    const P = (t, r, y) => [XR + r * Math.cos(t * D), y, r * Math.sin(t * D)];
    const arc = (buf, a0, a1, ri, ro, y0, y1, col, n, ends) => { n = n || 3;
      for (let i = 0; i < n; i++) { const t0 = a0 + (a1 - a0) * i / n, t1 = a0 + (a1 - a0) * (i + 1) / n;
        this.quad(buf, P(t0, ri, y1), P(t1, ri, y1), P(t1, ro, y1), P(t0, ro, y1), col); this.quad(buf, P(t0, ri, y0), P(t1, ri, y0), P(t1, ro, y0), P(t0, ro, y0), this.shade(col, 0.55));
        this.quad(buf, P(t0, ro, y0), P(t1, ro, y0), P(t1, ro, y1), P(t0, ro, y1), this.shade(col, 0.85)); this.quad(buf, P(t0, ri, y0), P(t1, ri, y0), P(t1, ri, y1), P(t0, ri, y1), this.shade(col, 0.7)); }
      if (ends !== false) [a0, a1].forEach((t) => this.quad(buf, P(t, ri, y0), P(t, ro, y0), P(t, ro, y1), P(t, ri, y1), this.shade(col, 0.75))); };
    for (let i = 1; i <= 10; i++) { const c = 15 + 30 * i, a0 = c - 13.5, a1 = c + 13.5;
      arc(solid, a0, a1, RI, RO, -RH, RH, NEWD, 4); // the segment's body
      [1, -1].forEach((up) => arc(solid, a0 + 1, a1 - 1, RI + 0.09, RO - 0.09, up > 0 ? RH - 0.02 : -RH - 0.05, up > 0 ? RH + 0.05 : -RH + 0.02, NEW, 4)); // its own Hand armour, top and bottom
      [-8.5, 0, 8.5].forEach((d) => arc(solid, c + d - 0.9, c + d + 0.9, RI - 0.035, RO + 0.035, -RH - 0.085, RH + 0.085, COP, 1)); // three field coils wound right round the section
      arc(solid, a0 + 0.6, a1 - 0.6, RI - 0.02, RI + 0.01, -0.13, 0.13, DARK, 4); arc(glow, a0 + 1.5, a1 - 1.5, RI - 0.028, RI - 0.015, -0.022, 0.022, COLD, 4); // the emitter face looks inward
      // the Collective's part: a light armour cheek bolted on the outer face, where the shooting comes from
      [[c - 11.5, c - 0.4], [c + 0.4, c + 11.5]].forEach((q) => arc(solid, q[0], q[1], RO - 0.01, RO + 0.075, -0.2, 0.2, ARM, 2));
      for (let b = 0; b < 6; b++) [0.15, -0.15].forEach((y) => { const p = P(c - 10 + b * 4, RO + 0.08, y); this.box(solid, p[0], p[1], p[2], 0.03, 0.03, 0.03, this.shade(ARM, 0.6)); });
      // the joint to the next segment: the bus spine runs through, strapped top and bottom with a clamp plate
      if (i < 10) { arc(solid, a1 - 0.5, a1 + 3.5, RI + 0.12, RO - 0.12, -0.17, 0.17, RAIL, 1, false);
        [1, -1].forEach((up) => arc(solid, a1 - 3, a1 + 6, RI + 0.16, RO - 0.16, up > 0 ? RH + 0.03 : -RH - 0.1, up > 0 ? RH + 0.1 : -RH - 0.03, ARM2, 2)); } }
    arc(solid, 34, 326, RI + 0.17, RI + 0.26, RH + 0.02, RH + 0.15, COP, 40); // the power main, right round the top
    [60, 300].forEach((c) => arc(solid, c - 2.2, c + 2.2, RO + 0.06, RO + 0.09, -0.2, 0.2, SKY, 1));
    // the two free ends: an armoured terminal cap on each, its end face a tuning plate. The field closes across the gap between them
    [1, -1].forEach((sd) => { const t = sd > 0 ? 31.5 : 328.5, O = P(t, (RI + RO) / 2, 0), A = [sd * Math.sin(t * D), 0, -sd * Math.cos(t * D)], B = [Math.cos(t * D), 0, Math.sin(t * D)], N = [0, 1, 0];
      this.obox(solid, O, A, B, N, -0.25, 0.42, -0.36, 0.36, -0.36, 0.36, ARM); this.obox(solid, O, A, B, N, -0.32, -0.2, -0.4, 0.4, -0.4, 0.4, RAIL);
      this.obox(solid, O, A, B, N, 0.4, 0.47, -0.27, 0.27, -0.25, 0.25, DARK); [-0.13, 0, 0.13].forEach((b) => this.obox(glow, O, A, B, N, 0.465, 0.48, b - 0.035, b + 0.035, -0.19, 0.19, COLD));
      this.obox(solid, O, A, B, N, 0.0, 0.12, -0.375, 0.375, -0.375, 0.375, YEL); });
    // a turning jet on each beam, where the lever is longest: its block is the clamp of that joint
    [1, -1].forEach((sd) => { const a = sd > 0 ? 90 : 270; arc(solid, a - 5, a + 5, RI - 0.05, RO + 0.02, -RH - 0.12, RH + 0.12, ARM2, 2); this.box(solid, XR, 0, sd * (RO + 0.02), 0.56, 0.5, 0.12, ARM2); this.wthr(solid, XR, 0, sd * (RO + 0.08), sd, 0.13, 2, ARM2);
      [1, -1].forEach((up) => this.vthr(solid, XR, up * (RH + 0.12), sd * (RO - 0.17), up, 0.12, ARM2)); });
    // ---- the hull. A head that clamps the ring's after arc, a short thick body, the drive
    const HW = 1.0, HY = 0.8, XH = -1.05, XD = -4.2;
    const XS = [0.9, 0.35, -0.55, XH, XD], SEC = [oc(0.46, -0.46, 1.0, 0.16), oc(0.62, -0.62, 1.32, 0.2), oc(0.62, -0.62, 1.32, 0.2), oc(HY, -HY, HW, 0.2), oc(HY, -HY, HW, 0.2)], SC = [ARM, ARM, ARM2, CORE];
    this.loft(solid, XS, (i) => SEC[i], (i, j) => this.shade(SC[i], S8[j] * 0.95), this.shade(CORE, 1));
    // where the ring enters the head: a gland collar a side
    [[146, 155], [205, 214]].forEach((q) => { arc(solid, q[0], q[1], RI - 0.09, RO + 0.09, -0.4, 0.4, ARM2, 2); arc(solid, q[0] + 2.5, q[1] - 2.5, RI - 0.12, RO + 0.12, -0.43, 0.43, RAIL, 1); });
    [0.35, -0.55].forEach((x) => this.loft(solid, [x + 0.05, x - 0.05], () => oc(0.67, -0.67, 1.37, 0.22), () => RAIL, this.shade(RAIL, 0.8)));
    [1, -1].forEach((up) => this.panels(solid, glow, rnd, [-0.5, up * 0.62, -1.1], [1, 0, 0], [0, 0, 1], [0, up, 0], 0.8, 2.2, 0.4, 0.55, ARM, o));
    // the head's face looks into the ring: the tuning array that keeps ten stolen segments in phase, and a braking bell either side of it. The ship stops by firing through its own noose
    this.box(solid, 0.91, 0, 0, 0.06, 0.62, 0.84, RAIL); for (let a = 0; a < 4; a++) for (let b = 0; b < 2; b++) this.box(solid, 0.945, -0.14 + b * 0.28, -0.285 + a * 0.19, 0.02, 0.23, 0.15, this.shade(PALE, 0.5));
    [0.68, -0.68].forEach((z) => { this.box(solid, 0.9, 0, z, 0.1, 0.5, 0.42, ARM2); this.bthr(solid, 0.95 + 0.6 * 0.3, 0, z, 1, 0.3, 1, ARM2); });
    // ---- the body: a dark core with light armour hung on it in two strakes a flank, three ring frames outside everything, and the laser trench between the strakes
    [-1.5, -2.8, -4.08].forEach((x) => this.loft(solid, [x + 0.07, x - 0.07], () => oc(HY + 0.07, -HY - 0.07, HW + 0.24, 0.24), () => ARM2, this.shade(ARM2, 0.75)));
    [1, -1].forEach((sd) => { [0.44, -0.44].forEach((y, k) => { [[-1.57, -2.73], [-2.87, -4.01]].forEach((q, m) => { const xc = (q[0] + q[1]) / 2, L = q[0] - q[1];
          this.box(solid, xc, y, sd * (HW + 0.04), L, 0.5, 0.16, k ? ARM2 : ARM);
          this.panels(solid, glow, rnd, [q[1] + 0.03, y - 0.22, sd * (HW + 0.12)], [1, 0, 0], [0, 1, 0], [0, 0, sd], L - 0.06, 0.44, 0.4, 0.44, k ? ARM2 : ARM, o);
          this.box(solid, xc, y - Math.sign(y) * 0.27, sd * (HW + 0.07), L, 0.05, 0.2, RAIL);
          if (k) sjet(m ? -3.75 : -1.9, y, sd * (HW + 0.12), sd, 0.1, 2); }); });
      this.box(solid, -2.8, 0.12, sd * (HW + 0.02), 2.4, 0.045, 0.07, COP); // the battery's power bus
      [-2.15, -3.45].forEach((x) => { poly(oct(0.16), (u, v, n) => [x + u, v, sd * (HW - 0.02 + n)], 0, 0.08, RAIL, this.shade(RAIL, 0.8)); this.mountGun(solid, glow, 'wclaser', x, 0, sd * (HW + 0.06), 'z', sd, 0.055, GUN); });
      this.box(solid, -3.3, 0.44, sd * (HW + 0.215), 0.1, 0.4, 0.012, SKY); });
    this.registry(solid, 'SNARE', -2.52, 0.36, HW + 0.215, 0.17, '#2f3236');
    // ---- the sway braces: a box girder a side from the body's shoulder out to the ring. It stops the ring swinging on the head, and the ring's power feed runs along its top
    [1, -1].forEach((sd) => { const s = [-1.28, 0, sd * (HW + 0.02)], e = P(sd > 0 ? 120 : 240, RO + 0.02, 0), dx = e[0] - s[0], dz = e[2] - s[2], L = Math.hypot(dx, dz), A = [dx / L, 0, dz / L], B = [-A[2], 0, A[0]], N = [0, 1, 0];
      this.obox(solid, s, A, B, N, -0.1, L, -0.1, 0.1, -0.16, 0.16, RAIL);
      for (let q = 0; q < 6; q++) this.obox(solid, s, A, B, N, 0.3 + q * (L - 0.5) / 6, 0.36 + q * (L - 0.5) / 6, -0.13, 0.13, -0.19, 0.19, ARM2); // stiffener bands
      this.obox(solid, s, A, B, N, 0.0, L, -0.035, 0.035, 0.15, 0.23, COP);
      this.box(solid, -1.28, 0, sd * (HW + 0.03), 0.5, 0.7, 0.14, ARM2); this.box(solid, -1.28, 0.5, sd * (HW - 0.05), 0.1, 0.62, 0.1, COP); // foot plate; the feed drops from the roof main
      const a = sd > 0 ? 120 : 240; arc(solid, a - 4.5, a + 4.5, RO - 0.02, RO + 0.11, -0.3, 0.3, ARM2, 2); });
    // ---- the roof. One heavy twin on a roller path at the head of an armoured ridge: it fires ahead over the ring and out to both sides, never aft. Then the conning ridge, then the power house
    // the helm stands right forward on the head, ahead of every gun: nothing between the pilot and the ring. One slit band under a brow, the small search array on its roof
    this.wedge(solid, 0.2, -0.95, 0.6, 1.02, 0.42, { f: 0.4, r: 0.08, s: 0.08 }, ARM);
    this.box(solid, -0.104, 0.9, 0, 0.03, 0.06, 0.62, DARK); this.box(glow, -0.086, 0.9, 0, 0.008, 0.02, 0.54, COLD); this.box(solid, -0.122, 0.945, 0, 0.07, 0.03, 0.72, ARM2);
    [1, -1].forEach((sd) => { this.box(solid, -0.39, 0.9, sd * 0.354, 0.5, 0.06, 0.02, DARK); this.box(glow, -0.37, 0.9, sd * 0.366, 0.4, 0.02, 0.008, COLD); this.box(solid, -0.4, 0.945, sd * 0.364, 0.54, 0.03, 0.04, ARM2); });
    this.box(solid, -0.6, 1.025, 0, 0.36, 0.02, 0.3, DARK); [-0.69, -0.51].forEach((x) => [0.075, -0.075].forEach((z) => this.box(solid, x, 1.04, z, 0.13, 0.012, 0.11, this.shade(PALE, 0.55))));
    // the gun ridge behind it, a deck higher: one heavy twin on a roller path, firing ahead over the helm and the ring, and out to both sides
    this.wedge(solid, -0.9, -2.55, 0.6, 1.14, 0.52, { f: 0.3, r: 0.1, s: 0.1 }, ARM);
    poly(oct(0.34), (u, v, n) => [-1.75 + u, 1.1 + n, v], 0, 0.18, ARM2, this.shade(ARM2, 0.75)); poly(oct(0.27), (u, v, n) => [-1.75 + u, 1.1 + n, v], 0.18, 0.22, RAIL, this.shade(RAIL, 0.8));
    this.mountGun(solid, glow, 'cheavy', -1.75, 1.32, 0, 'x', 1, 0.055, GUN);
    this.box(solid, -2.27, 1.16, 0, 0.3, 0.06, 0.16, COP); this.box(solid, -1.3, 1.145, 0, 0.14, 0.02, 0.7, DARK); this.hazard(solid, [-1.25, 1.158, -0.33], [0, 0, 1], [-1, 0, 0], [0, 1, 0], 0.66, 0.04, 8, YEL, DARK); // shell hoist trunk aft of the gun; blast apron ahead of it
    // the power house: the projector's reactor shield stands through the roof, capacitor banks along both sides of it, radiators outboard, two copper mains forward to the brace feet
    this.wedge(solid, -2.68, -4.0, 0.78, 1.1, 0.5, { f: 0.14, r: 0.14, s: 0.1 }, ARM2);
    [-2.95, -3.34, -3.73].forEach((x) => { this.box(solid, x, 1.12, 0, 0.26, 0.06, 0.6, RAIL); [1, -1].forEach((sd) => this.box(solid, x, 0.9, sd * 0.6, 0.28, 0.24, 0.2, CORE2)); });
    [1, -1].forEach((sd) => { this.box(solid, -3.34, 0.815, sd * 0.8, 1.2, 0.05, 0.22, DARK); for (let q = 0; q < 8; q++) this.box(solid, -3.86 + q * 0.15, 0.87, sd * 0.8, 0.04, 0.14, 0.2, PALE);
      this.box(solid, -2.0, 0.84, sd * 0.86, 1.6, 0.09, 0.09, COP); });
    // ---- the keel: the mirror of the ridge with a chin laser at its head, the hold beam projector slung behind it, radiators under the power house
    this.wedge(solid, 0.25, -1.5, -0.58, -0.94, 0.5, { f: 0.5, r: 0.0, s: 0.1 }, ARM2);
    tub(-0.45, -0.94, 0, 1, -1, 0.07);
    this.box(solid, -2.0, -0.9, 0, 0.9, 0.24, 0.5, CORE2); this.cylX(solid, -1.5, -2.5, -1.06, 0, 0.17, 0.17, 12, RAIL, this.shade(DARK, 1.2), this.shade(RAIL, 0.7));
    [-1.75, -2.0, -2.25].forEach((x) => this.cylX(solid, x + 0.04, x - 0.04, -1.06, 0, 0.2, 0.2, 12, COP, COP, COP)); [-1.58, -2.42].forEach((x) => this.box(solid, x, -1.0, 0, 0.08, 0.3, 0.46, ARM2));
    [1, -1].forEach((sd) => { this.box(solid, -3.34, -0.815, sd * 0.5, 1.2, 0.05, 0.6, DARK); for (let q = 0; q < 8; q++) this.box(solid, -3.86 + q * 0.15, -0.87, sd * 0.5, 0.04, 0.14, 0.56, PALE); });
    vjet(-1.2, HY, 0.62, 1, 0.11); vjet(-1.2, HY, -0.62, 1, 0.11); vjet(-1.25, -HY, 0.62, -1, 0.11); vjet(-1.25, -HY, -0.62, -1, 0.11);
    // ---- the drive: quick in the Deep, so more engine than a hull this size needs. Two stacked, two tiny ones beside the hatch. A laser above and one below: its back is where the fighters come
    { const x0 = XD, x1 = -5.3, hy = 1.02, hw = 0.86, xm = (x0 + x1) / 2;
      this.loft(solid, [x0, x1], () => oc(hy, -hy, hw, 0.22), (i, j) => this.shade(CORE, S8[j] * 1.05), this.shade(ENG, 0.9));
      [x0 - 0.12, x1 + 0.14].forEach((x) => this.loft(solid, [x + 0.06, x - 0.06], () => oc(hy + 0.07, -hy - 0.07, hw + 0.07, 0.25), () => ARM, this.shade(ARM2, 0.75)));
      [1, -1].forEach((sd) => { this.box(solid, xm, 0, sd * (hw + 0.005), 0.62, 1.3, 0.08, DARK);
        for (let q = 0; q < 7; q++) this.box(solid, xm - 0.27 + q * 0.09, 0, sd * (hw + 0.1), 0.036, 1.2, 0.16, PALE);
        [0.64, -0.64].forEach((y) => this.box(solid, xm, y, sd * (hw + 0.08), 0.68, 0.07, 0.16, RAIL));
        });
      [1, -1].forEach((up) => { this.box(solid, xm, up * (hy + 0.03), 0, 0.66, 0.14, 0.62, ARM2); tub(xm, up * (hy + 0.1), 0, -1, up, 0.07);
        [0.6, -0.6].forEach((z) => vjet(xm, up * (hy - 0.07), z, up, 0.1)); });
      [hy - 0.1, -hy + 0.1].forEach((y) => this.box(solid, x1 - 0.03, y, 0, 0.14, 0.14, 2 * hw - 0.5, ARM2)); [1, -1].forEach((sd) => this.box(solid, x1 - 0.03, 0, sd * (hw - 0.09), 0.14, 2 * hy - 0.6, 0.11, ARM2));
      [0.52, -0.52].forEach((z) => { this.box(solid, x1 - 0.04, 0, z, 0.2, 0.3, 0.3, RAIL); this.engine(solid, glow, x1 - 0.14, 0, z, 0.14, 0.36, ENG, JET); this.cylX(solid, x1 - 0.14, x1 - 0.24, 0, z, 0.17, 0.17, 10, ARM2, null, null); });
      this.box(solid, x1 - 0.03, 0, 0, 0.14, 0.28, 0.42, RAIL); this.box(solid, x1 - 0.105, 0, 0, 0.03, 0.17, 0.28, DARK); this.hazard(solid, [x1 - 0.123, -0.12, -0.18], [0, 0, 1], [0, 1, 0], [-1, 0, 0], 0.36, 0.035, 6, YEL, DARK);
      [0.53, -0.53].forEach((y) => { this.box(solid, x1 - 0.04, y, 0, 0.2, 0.74, 0.86, RAIL); this.engine(solid, glow, x1 - 0.14, y, 0, 0.41, 0.58, ENG, JET); this.cylX(solid, x1 - 0.14, x1 - 0.3, y, 0, 0.47, 0.47, 16, ARM2, null, null);
        [[1, 1], [1, -1], [-1, 1], [-1, -1]].forEach((q) => { this.box(solid, x1 - 0.28, y + q[0] * 0.32, q[1] * 0.35, 0.36, 0.06, 0.06, PALE); this.box(solid, x1 - 0.14, y + q[0] * 0.32, q[1] * 0.35, 0.11, 0.12, 0.12, CORE2); }); }); }
    return { solid, glow };
  }

  buildThresher() {
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, TI = this.lin('#8b9097'), TID = this.lin('#5d6269'), CER = this.lin('#16181c');
    const add = (e, f) => [['solid', solid], ['glow', glow]].forEach((q) => { const p = e[q[0]].p; for (let i = 0; i < p.length; i += 3) { const r = f(p[i], p[i + 1], p[i + 2]); p[i] = r[0]; p[i + 1] = r[1]; p[i + 2] = r[2]; } q[1].p = q[1].p.concat(p); q[1].c = q[1].c.concat(e[q[0]].c); });
    const DZ = 1.5, DY = -0.87, Y0 = 0.3, XC = 0.8, XO = -0.5;
    add(this.buildDrone(true, false), (x, y, z) => [x + XC, y + Y0, z]);
    [1, -1].forEach((sd) => add(this.buildDrone(true, true), (x, y, z) => [x + XO, -y + DY + Y0, -z + sd * DZ]));
    // the yokes that lock the three together: at two stations a keel beam under the centre pod and a clamp strut over each seam
    [-1.7, 1.1].forEach((x) => {
      this.box(solid, x, Y0 - 1.36, 0, 0.5, 0.2, 2.5, this.shade(TI, 0.85)); this.box(solid, x, Y0 - 1.25, 0, 0.3, 0.1, 2.1, this.shade(TID, 0.7));
      [1, -1].forEach((sd) => { const a = [x, Y0 + 0.62, sd * 0.98], b = [x, Y0 + DY + 1.2, sd * DZ], d = [0, b[1] - a[1], b[2] - a[2]], L = Math.hypot(d[1], d[2]), Av = [0, d[1] / L, d[2] / L], Bv = [1, 0, 0], Nv = [0, Av[2], -Av[1]];
        this.obox(solid, a, Av, Bv, Nv, -0.25, L + 0.25, -0.26, 0.26, -0.07, 0.09, this.shade(TI, 0.9)); this.obox(solid, a, Av, Bv, Nv, -0.1, L + 0.1, -0.14, 0.14, 0.09, 0.14, this.shade(TID, 0.7));
        [-0.2, L + 0.2].forEach((t) => this.obox(solid, a, Av, Bv, Nv, t - 0.08, t + 0.08, -0.3, 0.3, -0.1, 0.16, this.shade(CER, 1.8))); });
    });
    // seen from above (the game's view): four ordnance hatches along each bomb pod's ridge, red bars at both ends of every lid; and the second
    // gun type the stats give it, the pulse gun: a short fat barrel in the nose of each bomb pod, red ring at the muzzle
    const RED = this.lin('#c0352b'), GRID = this.lin('#0b0c0e'), ry = Y0 + DY + 1.2;
    [1, -1].forEach((sd) => { const z = sd * DZ;
      this.box(solid, -1.05, ry - 0.02, z, 4.0, 0.12, 0.5, this.shade(TID, 0.85));
      [-2.55, -1.0, -0.3, 0.4].forEach((x) => { this.box(solid, x, ry + 0.05, z, 0.56, 0.04, 0.4, GRID); this.box(solid, x, ry + 0.075, z, 0.4, 0.03, 0.3, this.shade(TID, 0.6));
        [-0.25, 0.25].forEach((dx) => this.box(solid, x + dx, ry + 0.078, z, 0.06, 0.03, 0.4, RED)); });
      const gy = Y0 + DY, x0 = 3.0;
      this.cylX(solid, x0 + 0.25, x0 - 0.2, gy, z, 0.3, 0.34, 8, this.shade(TID, 0.9), this.shade(TID, 0.7), null);
      this.cylX(solid, x0 + 0.85, x0 + 0.25, gy, z, 0.21, 0.21, 10, this.shade(TI, 0.75), null, null);
      this.cylX(solid, x0 + 0.72, x0 + 0.62, gy, z, 0.28, 0.28, 10, RED, RED, RED);
      this.cylX(solid, x0 + 1.0, x0 + 0.85, gy, z, 0.27, 0.25, 10, this.shade(TI, 1.0), this.shade(CER, 0.6), this.shade(TI, 0.7));
      this.cylX(glow, x0 + 1.004, x0 + 1.004, gy, z, 0.15, 0.15, 10, this.shade(RED, 0.9), this.shade(RED, 0.9), null); });
    return { solid, glow };
  }

  // ---------- the Winnower (draft 2, on Paul's five-circle sketch of 2026-12-08, read as the front view: a core in the middle, a pod on each diagonal) ----------
  // About 11 m long, 7 m wide, 5 m tall. Drone scale, 1 unit = 1 m. A six-sided core runs the whole length: red ring at the nose, shield emitters and the
  // boxy Deep drive housing on its top face, one oversized engine. Four Gleaner gun pods lock onto its four slanted faces: the upper pair white field up and
  // set ahead, the lower pair turned over and set back, so their tails show from above. Four cannons. (Draft 1, five pods in a flat strip, is set aside.)
  buildWinnower() {
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, TI = this.lin('#8b9097'), TID = this.lin('#5d6269'), CER = this.lin('#16181c'), RED = this.lin('#c0352b'), COLD = this.lin('#e6ecff'), GRID = this.lin('#0b0c0e'), ENG = this.lin('#2a2d33'), JET = this.lin('#f4f7ff');
    const add = (e, f) => [['solid', solid], ['glow', glow]].forEach((q) => { const p = e[q[0]].p; for (let i = 0; i < p.length; i += 3) { const r = f(p[i], p[i + 1], p[i + 2]); p[i] = r[0]; p[i + 1] = r[1]; p[i + 2] = r[2]; } q[1].p = q[1].p.concat(p); q[1].c = q[1].c.concat(e[q[0]].c); });
    const D = 2.75, PZ = D * Math.cos(Math.PI / 6), PY = D * 0.5, XU = 0.5, XL = -1.3, RH = 0.8 / Math.cos(Math.PI / 6);
    [1, -1].forEach((sd) => { add(this.buildDrone(true, false), (x, y, z) => [x + XU, y + PY, z + sd * PZ]); add(this.buildDrone(true, 'gun'), (x, y, z) => [x + XL, -y - PY, -z + sd * PZ]); });
    // ---- the core: a six-sided ceramic bar, flats top and bottom, tapered nose, flared tail
    const seg = (x1, x0, r1, r0, c, cap1, cap0) => this.cylX(solid, x1, x0, 0, 0, r1, r0, 6, c, cap1 || null, cap0 || null);
    seg(5.3, 4.2, 0.42, RH, this.shade(CER, 1.5), this.shade(CER, 1.0)); seg(4.2, -3.9, RH, RH, CER); seg(-3.9, -4.9, RH, RH * 1.18, this.shade(CER, 1.3), null, this.shade(CER, 0.7));
    [3.9, -3.7].forEach((x) => seg(x + 0.2, x - 0.2, RH * 1.07, RH * 1.07, this.shade(TID, 0.9), this.shade(TID, 0.7), this.shade(TID, 0.7)));
    this.cylX(solid, 5.46, 5.28, 0, 0, 0.4, 0.44, 10, RED, RED, RED); this.cylX(solid, 5.6, 5.46, 0, 0, 0.28, 0.33, 10, this.shade(CER, 1.6), this.shade(CER, 1.0), null); this.cylX(glow, 5.602, 5.602, 0, 0, 0.15, 0.15, 10, COLD, COLD, null);
    this.engine(solid, glow, -4.7, 0, 0, 0.7, 1.3, ENG, JET);
    // top face, the part the game's camera sees between the upper pods: sensor grids forward, three shield emitters, then the Deep drive housing aft
    for (let i = 0; i < 4; i++) this.box(solid, 3.4 - i * 0.3, 0.81, 0, 0.2, 0.03, 0.6, GRID);
    [2.5, 0.6, -1.4].forEach((x) => { this.box(solid, x, 0.86, 0, 0.6, 0.12, 0.56, this.shade(TI, 0.9)); this.box(solid, x, 0.94, 0, 0.5, 0.05, 0.4, this.shade(CER, 1.6)); this.box(glow, x, 0.97, 0, 0.36, 0.01, 0.24, COLD); });
    this.wedge(solid, -2.8, -4.6, 0.8, 1.32, 0.46, { f: 0.35, r: 0.2, s: 0.1 }, this.shade(TI, 0.8)); this.box(solid, -3.65, 1.34, 0, 1.2, 0.05, 0.5, this.shade(TID, 0.7));
    this.box(glow, -3.65, 1.372, 0, 1.0, 0.01, 0.06, COLD); [-3.2, -4.1].forEach((x) => this.box(solid, x, 1.36, 0, 0.1, 0.06, 0.6, this.shade(CER, 1.8)));
    [0.47, -0.47].forEach((z) => { for (let i = 0; i < 4; i++) this.box(solid, -3.3 - i * 0.3, 1.06, z, 0.18, 0.2, 0.03, GRID); });
    // belly face: the same emitters, so its screens cover it all round
    [2.5, -1.4].forEach((x) => { this.box(solid, x, -0.86, 0, 0.6, 0.12, 0.56, this.shade(TI, 0.8)); this.box(glow, x, -0.925, 0, 0.36, 0.01, 0.24, COLD); });
    // ---- supports (Paul 2026-12-08: "Separate the pods, link them via a few supports"): the pods stand about a metre off the core;
    // at two stations a support arm runs from a collar on the core to each pod: a socket at both ends, a box beam, a thin feed line beside it
    [1.6, -0.4, -2.4].forEach((x) => { this.cylX(solid, x + 0.36, x - 0.36, 0, 0, RH * 1.12, RH * 1.12, 6, this.shade(TI, 0.85), this.shade(TID, 0.7), this.shade(TID, 0.7));
      [[1, 1], [-1, 1], [1, -1], [-1, -1]].forEach((q) => { const Av = [0, q[1] * 0.5, q[0] * Math.cos(Math.PI / 6)], Bv = [1, 0, 0], Nv = [0, Av[2], -Av[1]], O = [x, 0, 0], a0 = 0.84, a1 = D - 0.8;
        this.obox(solid, O, Av, Bv, Nv, a0, a1, -0.27, 0.27, -0.2, 0.2, this.shade(TI, 0.9));
        this.obox(solid, O, Av, Bv, Nv, a0, a0 + 0.22, -0.4, 0.4, -0.38, 0.38, this.shade(CER, 1.8)); this.obox(solid, O, Av, Bv, Nv, a1 - 0.22, a1 + 0.04, -0.4, 0.4, -0.42, 0.42, this.shade(CER, 1.8));
        this.obox(solid, O, Av, Bv, Nv, a0 + 0.2, a1 - 0.2, 0.3, 0.37, -0.04, 0.04, this.shade(TID, 0.7)); this.obox(solid, O, Av, Bv, Nv, (a0 + a1) / 2 - 0.1, (a0 + a1) / 2 + 0.1, -0.31, 0.31, -0.24, 0.24, this.shade(TID, 0.8)); }); });
    return { solid, glow };
  }

  // ---------- the Sickle (was Gleaner draft 2; Paul's idea of 2026-12-08: one centre cannon; the opening petals of draft 1 are dropped, it stays sealed) ----------
  // 8 m long. NOT at the warships' scale: here 1 unit = 1 m. Three identical armour shells round a core: one cannon on the centreline,
  // one main engine and three small ones, six manoeuvre clusters at the corners (nose and tail), three braking nozzles at the nose.
  // Praevisio's language (16): machined titanium and black ceramic, one framed white field, sensor grids instead of an eye, red only at the muzzle, no text.
  buildSickle() { return this.buildDrone(false); }
  // the Gleaner (draft 3): the plain sibling. Same sealed pod and centre cannon, shorter (8 m), a straight tail with one ordinary engine, three manoeuvre clusters at the nose only
  buildGleaner() { return this.buildDrone(true); }
  buildDrone(gl, pod) { // pod = a Thresher bomb pod: no cannon, no white field, bomb doors on its flat face
    const solid = { p: [], c: [] }, glow = { p: [], c: [] };
    const TI = this.lin('#8b9097'), TID = this.lin('#5d6269'), CER = this.lin('#16181c'), WHITE = this.lin('#e8eaec'), GRID = this.lin('#0b0c0e'), MECH = this.lin('#3a3e45');
    const RED = this.lin('#c0352b'), ENG = this.lin('#2a2d33'), JET = this.lin('#f4f7ff'), COLD = this.lin('#e6ecff');
    const R = 0.8, A = 0.95, T = 0.2, C = Math.cos(2 * Math.PI / 3), S = Math.sin(2 * Math.PI / 3);
    // lip: half of the corner face a petal shares with its neighbour
    const lipTo = (sg) => { const y = R, z = -sg * A, ny = y * C - z * S * sg, nz = (y * S * sg + z * C); return [(R + ny) / 2, (sg * A + nz) / 2]; };
    const ST = [[-4, gl ? 0.8 : 1.12], [-2.6, 1], [1.4, 1], [4, 0.46]], T0 = ST[0][1]; // the tail flares round oversized engines
    const drone = (zOff, open) => {
      // ---- the core: ceramic body, hinge knuckles, the cannon, the engine
      this.cylX(solid, 1.3, -3.3, 0, zOff, 0.46, 0.5, 8, CER, this.shade(CER, 1.4), this.shade(CER, 0.8));
      [-2.4, -1.2, 0.2].forEach((x) => this.cylX(solid, x + 0.12, x - 0.12, 0, zOff, 0.54, 0.54, 8, this.shade(TID, 0.9), this.shade(TID, 0.7), this.shade(TID, 0.7)));
      this.cylX(solid, 2.3, 1.3, 0, zOff, 0.3, 0.38, 8, this.shade(TID, 1.0), this.shade(TID, 0.8), null);
      if (pod === true || pod === 'core') { this.cylX(solid, 4.06, 3.9, 0, zOff, 0.3, 0.34, 6, this.shade(TID, 0.8), this.shade(CER, 1.5), null); } else {
      this.cylX(solid, 4.52, 2.3, 0, zOff, 0.17, 0.17, 10, this.shade(TI, 0.8), null, null);
      [2.6, 2.9, 3.2, 4.12].forEach((x) => this.cylX(solid, x + 0.05, x - 0.05, 0, zOff, 0.21, 0.21, 10, this.shade(TID, 0.8), this.shade(TID, 0.6), this.shade(TID, 0.6)));
      this.cylX(solid, 4.4, 4.3, 0, zOff, 0.25, 0.25, 10, RED, RED, RED);
      this.cylX(solid, 4.8, 4.52, 0, zOff, 0.24, 0.22, 10, this.shade(TI, 1.0), this.shade(CER, 0.6), this.shade(TI, 0.7));
      this.cylX(glow, 4.804, 4.804, 0, zOff, 0.11, 0.11, 10, this.shade(RED, 0.9), this.shade(RED, 0.9), null); }
      if (gl) this.engine(solid, glow, -3.3, 0, zOff, 0.42, 0.95, ENG, JET); else this.engine(solid, glow, -3.6, 0, zOff, 0.6, 1.25, ENG, JET);
      // ---- three petals
      for (let k = 0; k < 3; k++) {
        const s0 = solid.p.length, g0 = glow.p.length, top = k === 0 && !pod, bay = k === 0 && pod === true, OUT = top ? TI : CER;
        const prof = (i, f) => { const s = ST[i][1], lp = lipTo(1), ln = lipTo(-1), q = (R - T) / R;
          return f === 0 ? [[R - T, -A], [R, -A], [R, A], [R - T, A], [R - T, -A]].map((p) => [p[0] * s, p[1] * s])
            : (f > 0 ? [[R, A], lp, [lp[0] * q, lp[1] * q], [R - T, A], [R, A]] : [[R, -A], ln, [ln[0] * q, ln[1] * q], [R - T, -A], [R, -A]]).map((p) => [p[0] * s, p[1] * s]); };
        const xs = ST.map((u) => u[0]);
        this.loft(solid, xs, (i) => prof(i, 0), (i, j) => this.shade(j === 1 ? OUT : j === 3 ? MECH : TID, j === 1 ? 1 : 0.8), this.shade(TID, 0.7));
        [1, -1].forEach((f) => this.loft(solid, xs, (i) => prof(i, f), (i, j) => this.shade(j === 0 ? (top ? TID : CER) : MECH, j === 0 ? 1.05 : 0.7), this.shade(TID, 0.6)));
        // outer face, mid section: the top petal carries the white field in a bare-metal frame; the two lower petals carry sensor grids on black ceramic
        if (top) { this.box(solid, -0.6, R + 0.015, 0, 3.7, 0.03, 1.62, this.shade(TI, 1.25)); this.box(solid, -0.6, R + 0.04, 0, 3.4, 0.03, 1.34, this.shade(TID, 0.8)); this.box(solid, -0.6, R + 0.06, 0, 3.0, 0.03, 0.8, WHITE); [-1.35, -0.1, 1.15].forEach((x) => this.box(solid, x, R + 0.062, 0, 0.03, 0.03, 0.8, this.shade(TID, 0.7))); [-0.54, 0.54].forEach((z) => { for (let i = 0; i < 8; i++) this.box(solid, -1.9 + i * 0.38, R + 0.06, z, 0.26, 0.02, 0.14, GRID); });
          this.box(solid, -1.85, R + 0.078, 0.22, 0.14, 0.01, 0.14, this.shade(TID, 0.9)); } // the engraved mark, small
        else if (bay) { // bomb doors: two long leaves with a seam, hinge lines, red marks at the corners where the ordnance leaves
          this.box(solid, -0.6, R + 0.015, 0, 4.3, 0.03, 1.7, this.shade(TID, 0.6));
          [-1, 1].forEach((sd) => { this.box(solid, -0.6, R + 0.045, sd * 0.4, 4.0, 0.04, 0.72, this.shade(TI, 0.7)); this.box(solid, -0.6, R + 0.07, sd * 0.79, 4.0, 0.05, 0.07, this.shade(TID, 1.1));
            [-2.45, 1.25].forEach((x) => this.box(solid, x, R + 0.07, sd * 0.4, 0.14, 0.02, 0.6, RED)); for (let i = 0; i < 5; i++) this.box(solid, -2.0 + i * 0.7, R + 0.068, sd * 0.4, 0.05, 0.02, 0.6, this.shade(TID, 0.55)); }); }
        else { this.box(solid, -0.6, R + 0.015, 0, 3.7, 0.03, 1.62, this.shade(TID, 0.75));
          for (let i = 0; i < 9; i++) for (let j = 0; j < 4; j++) this.box(solid, -2.2 + i * 0.4, R + 0.035, -0.54 + j * 0.36, 0.3, 0.02, 0.26, (i + j) % 3 ? GRID : this.shade(TID, 0.5)); }
        // nose taper: seam lines and a small sensor grid on every petal; tail: vent slots
        for (let i = 0; i < 4; i++) { const x = 1.75 + i * 0.5, s = 1 + (0.46 - 1) * ((x - 1.4) / 2.6); this.box(solid, x, R * s + 0.012, 0, 0.3, 0.02, 2 * A * s * 0.62, top ? GRID : this.shade(TID, 0.55)); }
        for (let i = 0; i < 3; i++) { const x = -3.75 + i * 0.3, s = T0 + (1 - T0) * ((x + 4) / 1.4); this.box(solid, x, R * s + 0.012, 0, 0.14, 0.02, 2 * A * s * 0.7, GRID); }
        // inner face: actuator rail, two cable runs, a manoeuvre thruster near the tip, the hinge arm at the root
        this.box(solid, -0.4, R - T - 0.06, 0, 4.6, 0.12, 0.3, this.shade(MECH, 1.3)); this.box(solid, -0.4, R - T - 0.14, 0, 3.6, 0.05, 0.16, this.shade(TI, 0.8));
        [-0.5, 0.5].forEach((z) => { this.box(solid, -0.3, R - T - 0.04, z, 4.2, 0.07, 0.09, this.shade(MECH, 0.7)); [-1.8, -0.4, 1.0].forEach((x) => this.box(solid, x, R - T - 0.05, z, 0.16, 0.1, 0.16, this.shade(TID, 1.1))); });
        { const s = 0.72; this.box(solid, 2.7, (R - T) * s - 0.08, 0, 0.5, 0.16, 0.5, this.shade(MECH, 1.2)); this.box(solid, 2.7, (R - T) * s - 0.18, 0, 0.26, 0.06, 0.26, this.shade(CER, 0.8)); this.box(glow, 2.7, (R - T) * s - 0.215, 0, 0.14, 0.01, 0.14, COLD); }
        this.box(solid, -3.05, 0.6, 0, 0.3, 0.3, 0.5, this.shade(TID, 1.1)); this.cylX(solid, -2.9, -3.2, 0.62, 0, 0.001, 0.001, 3, TID, null, null);
        [-0.3, 0.3].forEach((z) => this.box(solid, -3.05, 0.62, z, 0.42, 0.2, 0.08, this.shade(TI, 1.1)));
        // place it: swing open on the rear hinge, turn to its station round the core, move to its side of the view
        const th = open ? 0.42 : 0, ct = Math.cos(th), sn = Math.sin(th), hx = -3.05, hy = 0.6, ph = (k * 2 * Math.PI) / 3, cp = Math.cos(ph), sp = Math.sin(ph);
        [[solid, s0], [glow, g0]].forEach((b) => { const p = b[0].p; for (let i = b[1]; i < p.length; i += 3) {
          let x = p[i] - hx, y = p[i + 1] - hy; const z = p[i + 2];
          const x2 = hx + x * ct - y * sn, y2 = hy + x * sn + y * ct;
          p[i] = x2; p[i + 1] = y2 * cp - z * sp; p[i + 2] = y2 * sp + z * cp + zOff; } });
        if (open) { // the strut that holds the petal open: from the core's forward collar to the petal's rail
          const pa = [0.2, 0.5 * cp, 0.5 * sp + zOff], lx = 1.6 - hx, ly = 0.5 - hy, y2 = hy + lx * sn + ly * ct, pb = [hx + lx * ct - ly * sn, y2 * cp, y2 * sp + zOff];
          const d = [pb[0] - pa[0], pb[1] - pa[1], pb[2] - pa[2]], L = Math.hypot(d[0], d[1], d[2]), Av = [d[0] / L, d[1] / L, d[2] / L], Bv = [0, -sp, cp], Nv = [Av[1] * Bv[2] - Av[2] * Bv[1], Av[2] * Bv[0] - Av[0] * Bv[2], Av[0] * Bv[1] - Av[1] * Bv[0]];
          this.obox(solid, pa, Av, Bv, Nv, 0, L * 0.55, -0.08, 0.08, -0.08, 0.08, this.shade(TID, 0.9)); this.obox(solid, pa, Av, Bv, Nv, L * 0.5, L, -0.045, 0.045, -0.045, 0.045, this.shade(TI, 1.2));
          this.obox(solid, pa, Av, Bv, Nv, -0.1, 0.1, -0.13, 0.13, -0.1, 0.1, this.shade(MECH, 1.4)); this.obox(solid, pb, Av, Bv, Nv, -0.1, 0.1, -0.13, 0.13, -0.1, 0.1, this.shade(MECH, 1.4)); }
      }
    };
    drone(0, false); // draft 2: sealed for good (Paul 2026-12-08: "Remove the opening feature. Let's keep it enclosed"); the open pose stays in the code, unused
    // ---- thrusters, so it can turn and slide in any direction: at each of the three corners a cluster near the nose and one near the tail
    // (one nozzle straight out, one to each side), a small engine beside the main one, and a braking nozzle at the nose
    const lp = lipTo(1), RC = Math.hypot(lp[0], lp[1]);
    for (let k = 0; k < 3; k++) {
      const ph = ((k + 0.5) * 2 * Math.PI) / 3, cp = Math.cos(ph), sp = Math.sin(ph), s0 = solid.p.length, g0 = glow.p.length;
      (gl ? [[2.2, 0.834]] : [[2.2, 0.834], [-3.1, 1.043]]).forEach((q) => { const x = q[0], y = RC * q[1] - 0.1;
        this.box(solid, x, y + 0.02, 0, 0.74, 0.2, 0.46, this.shade(TI, 0.95)); this.box(solid, x, y + 0.13, 0, 0.6, 0.06, 0.34, this.shade(TID, 0.8));
        this.box(solid, x, y + 0.2, 0, 0.24, 0.12, 0.2, this.shade(CER, 1.6)); this.box(glow, x, y + 0.265, 0, 0.15, 0.01, 0.12, COLD);
        [-1, 1].forEach((sd) => { this.box(solid, x, y + 0.04, sd * 0.27, 0.24, 0.13, 0.12, this.shade(CER, 1.6)); this.box(glow, x, y + 0.04, sd * 0.335, 0.15, 0.08, 0.01, COLD); });
        [x - 0.42, x + 0.42].forEach((xx) => this.box(solid, xx, y - 0.02, 0, 0.08, 0.14, 0.52, this.shade(TID, 0.6))); });
      if (!gl) this.box(solid, -0.45, RC - 0.07, 0, 4.4, 0.06, 0.1, this.shade(TID, 0.7)); // the feed line between the two clusters
      [[solid, s0], [glow, g0]].forEach((b) => { const p = b[0].p; for (let i = b[1]; i < p.length; i += 3) { const y = p[i + 1], z = p[i + 2]; p[i + 1] = y * cp - z * sp; p[i + 2] = y * sp + z * cp; } });
      if (gl) continue;
      this.engine(solid, glow, -3.8, 1.0 * cp, 1.0 * sp, 0.27, 0.75, ENG, JET);
      this.cylX(solid, 4.1, 3.9, 0.4 * cp, 0.4 * sp, 0.075, 0.06, 8, this.shade(CER, 1.6), this.shade(COLD, 0.9), null); this.cylX(glow, 4.102, 4.102, 0.4 * cp, 0.4 * sp, 0.05, 0.05, 8, COLD, COLD, null);
    }
    if (gl) [solid, glow].forEach((b) => { for (let i = 0; i < b.p.length; i += 3) b.p[i] = b.p[i] * 0.84 + 0.2; }); // 8 m overall
    return { solid, glow };
  }

  // ---------- ARK: the Collective's main heavy cruiser, an Ilmar city tower flown lying down (crown = bow, footing block = stern) ----------
  // 1,400 x 300 x 260 m. city = true strips the war modules (weapon, drive, hangar, troop) and leaves the base blocks.
  buildArk(city) {
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, mirror = { p: [], c: [] }, rnd = this.rng(1400);
    const MIR = this.lin('#e9eef4'), CORE = this.lin('#101114'), GUN = this.lin('#2b2e33'), CLAMP = this.lin('#1c1e22'), ENG = this.lin('#33302c'), JET = this.lin('#ffe6bd'), SKY = this.lin('#6fc3ee');
    const CITY = ['#2c2d31', '#3a3733', '#4a3b2e', '#5b4a33', '#33383d', '#262628'].map((h) => this.lin(h)), GREEN = this.lin('#4c7d3a'), AMB = ['#ffb057', '#ff9a3c', '#ffd49a'].map((h) => this.lin(h)), RAIL = this.lin('#5d4636');
    const blocks = [];
    const covered = (p) => blocks.some((b) => p[0] > b[0] && p[0] < b[1] && p[1] > b[2] && p[1] < b[3] && p[2] > b[4] && p[2] < b[5]);
    // one mirror block: flat faces only. rt / rb set the top / bottom edge of the bow end back, st / sb the same at the stern end (raked facets);
    // rib = fine lengthwise ribbing: 'y' on the top, 'z' on both flanks, 'yz' on all three; tint darkens the skin
    const mb = (xa, xb, ya, yb, za, zb, o) => {
      o = o || {};
      const x0 = Math.min(xa, xb), x1 = Math.max(xa, xb), y0 = Math.min(ya, yb), y1 = Math.max(ya, yb), z0 = Math.min(za, zb), z1 = Math.max(za, zb);
      const rt = o.rt || 0, rb = o.rb || 0, st = o.st || 0, sb = o.sb || 0;
      blocks.push([x0 + Math.max(st, sb), x1 - Math.max(rt, rb), y0, y1, z0, z1]);
      const t = this.shade(o.tint || MIR, 0.9 + rnd() * 0.1);
      const v = [[x0 + sb, y0, z0], [x1 - rb, y0, z0], [x1 - rt, y1, z0], [x0 + st, y1, z0], [x0 + sb, y0, z1], [x1 - rb, y0, z1], [x1 - rt, y1, z1], [x0 + st, y1, z1]];
      [[0, 1, 2, 3], [5, 4, 7, 6], [4, 0, 3, 7], [1, 5, 6, 2], [3, 2, 6, 7], [4, 5, 1, 0]].forEach((f) => this.quad(mirror, v[f[0]], v[f[1]], v[f[2]], v[f[3]], t));
      const rc = this.shade(t, 0.7), rib = o.rib || '', p = o.pitch || 0.2;
      if (rib.includes('y')) for (let z = z0 + p * 0.6; z < z1 - p * 0.3; z += p) this.box(mirror, (x0 + st + x1 - rt) / 2, y1 + 0.006, z, x1 - rt - x0 - st - 0.08, 0.014, p * 0.4, rc);
      if (rib.includes('z')) for (let y = y0 + p * 0.6; y < y1 - p * 0.3; y += p) { const f = (y - y0) / (y1 - y0), xs = x0 + sb + (st - sb) * f, xe = x1 - rb - (rt - rb) * f; [z0 - 0.006, z1 + 0.006].forEach((z) => this.box(mirror, (xs + xe) / 2, y, z, xe - xs - 0.08, p * 0.4, 0.014, rc)); }
      return [x0, x1, y0, y1, z0, z1];
    };
    // a faceted mirror body: closed profiles of [y, z] lofted between stations
    const facet = (xs, profs, tint) => { const t = tint || MIR; this.loft(mirror, xs, (i) => profs[i].concat([profs[i][0]]), (i, j) => this.shade(t, 0.78 + ((i * 3 + j * 5) % 7) * 0.04), this.shade(t, 0.9)); };
    // the dense city on one face of the core: stacked cells, pipes, terraces, warm slits; nothing is drawn where a mirror block covers it
    const P = 0.17;
    const face = (O, A, B, N, la, lb) => {
      const na = Math.floor(la / P), nb = Math.floor(lb / P), g = 0.012;
      for (let j = 0; j < nb; j++) for (let i = 0; i < na; i++) {
        const a = (i + 0.5) * P, b = (j + 0.5) * P, c = [O[0] + A[0] * a + B[0] * b + N[0] * 0.03, O[1] + A[1] * a + B[1] * b + N[1] * 0.03, O[2] + A[2] * a + B[2] * b + N[2] * 0.03];
        const r = rnd(), r2 = rnd(), r3 = rnd(), r4 = rnd();
        if (covered(c)) continue;
        if (r < 0.56) {
          const w = Math.min(na - i, 1 + Math.floor(r2 * 3)), h = 0.03 + r3 * r3 * 0.15, col = this.shade(CITY[Math.floor(r4 * CITY.length)], 0.8 + r2 * 0.5);
          this.obox(solid, O, A, B, N, i * P + g, (i + w) * P - g, j * P + g, (j + 1) * P - g, 0, h, col);
          if (rnd() < 0.42) this.obox(glow, O, A, B, N, i * P + 0.035, (i + w) * P - 0.035, b - 0.014, b + 0.014, h, h + 0.005, AMB[Math.floor(rnd() * 3)]);
          i += w - 1;
        } else if (r < 0.62) {
          const w = Math.min(na - i, 2 + Math.floor(r2 * 2));
          this.obox(solid, O, A, B, N, i * P + 0.03, (i + w) * P - 0.03, j * P + 0.03, (j + 1) * P - 0.03, 0, 0.06, this.shade(GREEN, 0.6 + r3 * 0.4));
          i += w - 1;
        } else if (r < 0.72) {
          const w = Math.min(na - i, 3 + Math.floor(r2 * 5));
          this.obox(solid, O, A, B, N, i * P, (i + w) * P, b - 0.02, b + 0.02, 0.02, 0.06, this.shade(RAIL, 0.7 + r3 * 0.6));
        } else if (r < 0.78) this.obox(glow, O, A, B, N, a - 0.03, a + 0.03, b - 0.012, b + 0.012, 0.0, 0.006, this.shade(AMB[0], 0.8));
      }
    };
    const DARK = this.lin('#17181b'), SMOKE = this.lin('#8d98a8'), X0 = -14.75;
    // ---- the tower, laid on its side. Seen from above it is the tower's long face: z is across, x runs from the folded base (stern) to the crown (bow).
    // the crown: one very long, slim, ribbed slab in two leaves that meet at a shallow fold, 37 % of the ship
    mb(3.2, 15.35, -1.25, 1.35, -0.96, 0.48, { rib: 'yz', rt: 0.15, rb: 0.9 });
    mb(3.2, 15.55, -1.5, 1.05, 0.48, 1.69, { rib: 'yz', rt: 0.1, rb: 1.1 });
    // the upper block: wider to port, standing proud of the slab's root
    const B1 = mb(0.54, 5.76, -1.8, 2.0, -1.8, 0.96, { rib: 'yz', rt: 0.25 });
    // the lower block: the biggest, its stern end cut on a slant
    const D1 = mb(-8.2, 0.3, -2.2, 2.4, -1.93, 0.72, { rib: 'yz', st: 1.1, sb: 0.1 });
    // the dark smoked blade down the starboard side of the core, and the long folded one that grows out of it into the base
    const C1 = mb(-4.8, 3.2, -2.3, 1.85, 1.57, 2.77, { tint: SMOKE, rt: 0.9, rb: 0.0, rib: 'z', pitch: 0.52 });
    facet([-4.6, -7.4, X0], [[[0.7, 1.6], [0.75, 1.75], [0.3, 1.9], [-0.8, 1.9], [-0.8, 1.6]], [[1.9, 1.57], [2.15, 2.4], [0.4, 3.25], [-2.3, 3.25], [-2.3, 1.57]], [[1.9, 1.57], [2.3, 2.5], [0.7, 3.3], [-2.3, 3.3], [-2.3, 1.57]]], SMOKE);
    blocks.push([X0, -7.4, -2.3, 1.9, 1.57, 3.25]);
    // the base block, ribbed, between the blades
    const E1 = mb(-14.1, -8.6, -2.0, 2.2, -0.48, 1.57, { rib: 'yz', rt: 0.8, rb: 0.1 });
    // the folded blades on the port side of the base: two faceted fins that start as points
    facet([-8.4, -10.9, -13.7], [[[0.1, -2.3], [0.0, -2.4], [-0.1, -2.35], [-0.05, -2.25]], [[1.6, -2.5], [0.4, -3.37], [-2.2, -3.0], [-1.7, -1.9]], [[0.9, -2.6], [0.0, -3.25], [-2.1, -2.9], [-1.4, -2.1]]]);
    facet([-9.4, -12.0, -14.5], [[[1.4, -1.5], [1.35, -1.6], [1.25, -1.55], [1.3, -1.45]], [[2.5, -1.6], [1.7, -2.6], [0.3, -2.2], [0.8, -1.2]], [[2.1, -1.6], [1.5, -2.4], [0.4, -2.1], [0.8, -1.3]]]);
    // lit window bands across the blocks, at right angles to the ribs, where the tower's floors catch the light
    [[B1, 4.9, 3.6], [D1, -0.2, -1.9]].forEach((q) => { const b = q[0]; for (let x = q[1]; x > q[2]; x -= 0.19) for (let z = b[4] + 0.2; z < b[5] - 0.2; z += 0.16) if (rnd() < 0.42) this.box(glow, x, b[3] + 0.016, z, 0.03, 0.006, 0.11, this.shade(AMB[2], 0.8 + rnd() * 0.4)); });
    // ---- the core the blocks stand on, and the dense city on every face of it that no block covers
    const cores = [[X0, 5.5, -1.9, 1.5, -1.5, 2.0], [-13.9, -9.0, -1.8, 1.2, -2.7, -1.5]];
    cores.forEach((c) => this.box(solid, (c[0] + c[1]) / 2, (c[2] + c[3]) / 2, (c[4] + c[5]) / 2, c[1] - c[0], c[3] - c[2], c[5] - c[4], CORE));
    cores.forEach((c) => { const lx = c[1] - c[0], ly = c[3] - c[2], lz = c[5] - c[4];
      face([c[0], c[3], c[4]], [1, 0, 0], [0, 0, 1], [0, 1, 0], lx, lz); face([c[0], c[2], c[4]], [1, 0, 0], [0, 0, 1], [0, -1, 0], lx, lz);
      face([c[0], c[2], c[5]], [1, 0, 0], [0, 1, 0], [0, 0, 1], lx, ly); face([c[0], c[2], c[4]], [1, 0, 0], [0, 1, 0], [0, 0, -1], lx, ly);
      face([c[1], c[2], c[4]], [0, 0, 1], [0, 1, 0], [1, 0, 0], lz, ly); });
    // the open floors of the base, between the blades and the base block: bare floor plates one behind the other, warm light between them
    for (let x = -9.3; x > -14.4; x -= 0.34) { this.box(solid, x, 0, -1.15, 0.05, 3.5, 1.3, this.shade(CITY[0], 0.9 + rnd() * 0.4)); if (rnd() < 0.7) this.box(glow, x - 0.17, 1.5 + rnd() * 0.1, -1.15 + (rnd() - 0.5) * 0.4, 0.2, 0.01, 0.4 + rnd() * 0.5, AMB[Math.floor(rnd() * 3)]); }
    [[-0.55, 1.7], [-1.75, 1.7], [-0.55, -1.7], [-1.75, -1.7]].forEach((q) => this.box(solid, -11.8, q[1], q[0], 5.2, 0.08, 0.08, RAIL));
    // footbridges and box rails across the canyon between the blocks and the smoked blade
    for (let x = -7.6; x < 3.0; x += 0.7 + rnd() * 0.6) this.box(solid, x, 1.6 + rnd() * 0.2, 1.15, 0.06, 0.04, 0.95, this.shade(RAIL, 0.9 + rnd() * 0.4));
    [0.95, 1.35].forEach((z) => this.box(solid, -2.4, 1.8, z, 10.8, 0.05, 0.05, this.shade(RAIL, 0.8)));
    // ---- the footing: the old foundation plate and four lift engines of different makes
    this.box(solid, X0 - 0.12, -0.05, 0.3, 0.3, 4.1, 5.8, this.shade(CITY[1], 0.8));
    for (let k = -6; k <= 6; k++) this.box(solid, X0 - 0.29, -0.05, 0.3 + k * 0.45, 0.06, 4.1, 0.05, this.shade(CITY[1], 0.5));
    [[1.1, 1.45, 0.86], [1.05, -1.25, 0.76], [-1.1, 1.45, 0.78], [-1.1, -1.25, 0.88]].forEach((q) => this.engine(solid, glow, X0 - 0.2, q[0], q[1], q[2], 0.6, ENG, JET));
    // the one hand-painted sky-blue mark, on the base block's top: a cluster of cells
    { const cx = -10.5, cz = 0.55, y = E1[3] + 0.03;
      const disc = (x, z, r) => { for (let k = 0; k < 9; k++) { const a0 = k / 9 * 6.2832, a1 = (k + 1) / 9 * 6.2832, w = (t) => 1 + 0.12 * Math.sin(t * 3 + x * 7); this.tri(solid, [x, y, z], [x + Math.cos(a0) * r * w(a0), y, z + Math.sin(a0) * r * w(a0)], [x + Math.cos(a1) * r * w(a1), y, z + Math.sin(a1) * r * w(a1)], this.shade(SKY, 0.9 + 0.2 * rnd())); } };
      disc(cx, cz, 0.36); [[0.52, 0.1, 0.2], [0.2, 0.5, 0.17], [-0.38, 0.36, 0.22], [-0.5, -0.2, 0.15], [-0.05, -0.52, 0.19], [0.42, -0.4, 0.13], [0.78, -0.22, 0.09]].forEach((q) => disc(cx + q[0], cz + q[1], q[2])); }
    if (city) return { solid, glow, mirror };
    // ---- WAR FIT: modules clamped on, same ribbed mirror skin; dark gun decks, barrels and engine bells say what they are
    const clamp = (x, y, z, sx, sy, sz) => this.box(solid, x, y, z, sx, sy, sz, CLAMP);
    const pulse = (O, A, B, N) => { // a pulse cluster: a dark ring plate and four short fat barrels
      this.obox(solid, O, A, B, N, -0.2, 0.2, -0.2, 0.2, 0, 0.06, GUN);
      [[-0.09, -0.09], [0.09, -0.09], [-0.09, 0.09], [0.09, 0.09]].forEach((q) => { this.obox(solid, O, A, B, N, q[0] - 0.05, q[0] + 0.05, q[1] - 0.05, q[1] + 0.05, 0.06, 0.3, this.shade(GUN, 0.7)); this.obox(glow, O, A, B, N, q[0] - 0.025, q[0] + 0.025, q[1] - 0.025, q[1] + 0.025, 0.3, 0.304, AMB[1]); });
    };
    // four flank weapon modules: port on the upper and lower blocks, starboard on the smoked blade and on the crown slab
    [[-1, 3.1, -1.8, 0.2], [-1, -3.0, -1.93, 0.15], [1, -1.2, 2.77, -0.1], [1, 8.0, 1.69, -0.15]].forEach((w) => {
      const sz = w[0], xm = w[1], zi = w[2], y = w[3], L = 2.5, T = 0.55, H = 0.62;
      mb(xm - L / 2, xm + L / 2, y - H, y + H, zi + sz * 0.06, zi + sz * (0.06 + T), { rib: 'z' });
      [-0.95, 0, 0.95].forEach((dx) => clamp(xm + dx, y, zi + sz * 0.03, 0.14, H * 2 + 0.18, 0.3));
      this.box(solid, xm, y + H + 0.012, zi + sz * (0.06 + T / 2), L - 0.3, 0.024, T - 0.1, DARK);
      [-0.6, 0.6].forEach((dx) => this.mountGun(solid, glow, 'cheavy', xm + dx, y + H + 0.02, zi + sz * (0.06 + T / 2 - 0.04), 'z', sz, 0.0365, GUN));
      pulse([xm, y, zi + sz * (0.06 + T)], [1, 0, 0], [0, 1, 0], [0, 0, sz]);
    });
    // the crown module, firing forward, on the slab near the bow; the footing module, firing aft, on the base block
    [[1, 11.2, 1.05, 1.08], [-1, -14.0, E1[3], 0.6]].forEach((w) => { const sg = w[0], x0 = w[1], y = w[2], z = w[3], x1 = x0 + 2.3;
      mb(x0, x1, y + 0.05, y + 0.42, z - 0.5, z + 0.5, sg > 0 ? { rt: 0.3 } : { st: 0.3 });
      [x0 + 0.5, x1 - 0.5].forEach((x) => clamp(x, y + 0.03, z, 0.14, 0.24, 1.16));
      this.box(solid, (x0 + x1) / 2 - sg * 0.15, y + 0.432, z, 1.7, 0.024, 0.8, DARK);
      [x0 + 0.6, x0 + 1.5].forEach((x) => this.mountGun(solid, glow, 'cheavy', x - (sg > 0 ? 0.1 : -0.1), y + 0.44, z, 'x', sg, 0.0365, GUN));
      pulse([sg > 0 ? x0 + 0.5 : x1 - 0.5, y + 0.24, z + 0.5], [1, 0, 0], [0, 1, 0], [0, 0, 1]); });
    // two drive modules round the lift engines: one over the open floors, one under the footing, two bells each
    mb(X0 - 0.1, X0 + 3.0, 1.78, 2.4, -2.5, -0.62, { rib: 'y' });
    [0.6, 1.6, 2.6].forEach((dx) => clamp(X0 + dx, 1.76, -1.55, 0.14, 0.3, 2.0));
    [-2.05, -1.1].forEach((z) => this.engine(solid, glow, X0 - 0.1, 2.09, z, 0.26, 0.6, ENG, JET));
    mb(X0 - 0.1, X0 + 3.0, -1.96, -2.56, -1.3, 1.4);
    [0.6, 1.6, 2.6].forEach((dx) => clamp(X0 + dx, -1.93, 0.05, 0.14, 0.3, 2.8));
    [0.75, -0.55].forEach((z) => this.engine(solid, glow, X0 - 0.1, -2.26, z, 0.25, 0.6, ENG, JET));
    // the hangar module (a 150 m bay for three squadrons) on the port flank of the lower block, open and lit at the outboard face
    { const zi = -1.93, x0 = -8.0, L = 3.4, y = 0.0;
      mb(x0, x0 + L, y + 0.34, y + 0.62, zi - 0.06, zi - 0.8); mb(x0, x0 + L, y - 0.34, y - 0.62, zi - 0.06, zi - 0.8);
      mb(x0, x0 + 0.3, y - 0.34, y + 0.34, zi - 0.06, zi - 0.8); mb(x0 + L - 0.3, x0 + L, y - 0.34, y + 0.34, zi - 0.06, zi - 0.8);
      this.box(solid, x0 + L / 2, y, zi - 0.2, L - 0.6, 0.68, 0.2, CORE);
      for (let x = x0 + 0.5; x < x0 + L - 0.4; x += 0.42) { this.box(solid, x, y, zi - 0.45, 0.04, 0.68, 0.6, this.shade(RAIL, 0.8)); this.box(glow, x + 0.21, y + 0.2, zi - 0.305, 0.2, 0.03, 0.01, AMB[0]); }
      this.box(solid, x0 + L / 2, y - 0.32, zi - 0.5, L - 0.6, 0.03, 0.6, this.shade(CITY[0], 1.2));
      [0.5, 1.7, 2.9].forEach((dx) => clamp(x0 + dx, y, zi - 0.03, 0.14, 1.4, 0.3)); }
    // the troop module (75 m, one regiment) on the starboard flank of the crown slab's root
    { const zi = 1.69, x0 = 4.3, L = 1.7, y = -0.15;
      mb(x0, x0 + L, y - 0.5, y + 0.5, zi + 0.06, zi + 0.6);
      [0.4, 1.3].forEach((dx) => clamp(x0 + dx, y, zi + 0.03, 0.14, 1.18, 0.3));
      this.box(solid, x0 + L / 2, y - 0.1, zi + 0.605, 0.7, 0.6, 0.02, CLAMP); this.box(glow, x0 + L / 2, y + 0.26, zi + 0.607, 0.7, 0.03, 0.02, AMB[2]); }
    return { solid, glow, mirror };
  }

  // ---------- SHIP GUNS: the gun types every warship mounts, Hand pattern. One model each, built in metres round its own centre (barrels along +x). ----------
  // kind: 'twin' / 'triple' (triangle) / 'quad' (2 x 2) heavy, 'wtwin' / 'wtriple' / 'wquad' the same on a wall bracket, 'pulse', 'laser' (twin light laser), 'rotary' (the Warrant's laser pod). col = the hull's turret grey; lo = the lighter copy the hulls carry.
  gunModel(kind, col, lo, nopost) {
    const solid = { p: [], c: [] }, glow = { p: [], c: [] };
    const HULL = col, LITE = this.shade(col, 1.22), DARK = this.shade(col, 0.42), BAR = this.shade(col, 0.24), RED = this.lin('#b3362c'), COLD = this.lin('#e4ecff'), ION = this.lin('#a9d8ff'), LAS = this.lin('#ff7a52');
    const S = (n) => (lo ? Math.max(6, n >> 1) : n), PALE2 = () => this.shade(LITE, 1.1);
    const B = (x, y, z, sx, sy, sz, c) => this.box(solid, x, y, z, sx, sy, sz, c);
    const CX = (x0, x1, y, z, r0, r1, n, c, c0, c1) => this.cylX(solid, x0, x1, y, z, r0, r1, S(n), c, c0, c1), CG = (x0, x1, y, z, r0, r1, n, c, c0, c1) => this.cylX(glow, x0, x1, y, z, r0, r1, S(n), c, c0, c1);
    const cylY = (cx, y0, y1, cz, r0, r1, n0, c, cap) => { const n = S(n0); for (let i = 0; i < n; i++) { const a = (i + 0.5) / n * 6.2832, b = (i + 1.5) / n * 6.2832, p = (y, r, t) => [cx + Math.cos(t) * r, y, cz + Math.sin(t) * r];
      this.quad(solid, p(y0, r0, a), p(y1, r1, a), p(y1, r1, b), p(y0, r0, b), this.shade(c, 0.88 + 0.2 * (i % 2))); if (cap) this.tri(solid, [cx, y1, cz], p(y1, r1, a), p(y1, r1, b), cap); } };
    const bolts = (cx, y, cz, r, n, s) => { if (lo) return; for (let i = 0; i < n; i++) { const a = i / n * 6.2832; B(cx + Math.cos(a) * r, y, cz + Math.sin(a) * r, s, s, s, BAR); } };
    // ===== HEAVY GUN: the main battery. One armoured turret on every hull: twin (housing 24 m across) or triple (32 m across), short 18 m barrels =====
    const wall = kind[0] === 'w', bk = wall ? kind.slice(1) : kind, XW = 9.2; // w... = the same gun on a wall bracket
    if (!wall && (bk === 'twin' || bk === 'triple' || bk === 'quad')) { const E = bk === 'triple' ? 1.9 : bk === 'quad' ? 2.6 : 0, W = 1, z = 0, R = 1; // E = how much taller the housing stands for the second tier of barrels
      cylY(0, -0.1, 1.2, z, 6.4 * R, 6.2 * R, 24, DARK, null); cylY(0, 1.2, 1.7, z, 5.8 * R, 5.6 * R, 24, HULL, this.shade(HULL, 0.8)); bolts(0, 1.3, z, 6.05 * R, 24, 0.3);
      this.wedge(solid, 5.2, -6, 1.7, 5.3 + E, 4.6 * W, { f: 2.2 + E * 0.25, r: 0.7, s: 0.8, zc: z }, HULL);
      this.wedge(solid, 2.2 - E * 0.25, -4.6, 5.3 + E, 6.0 + E, 3.1 * W, { f: 1.0, r: 0.4, s: 0.5, zc: z }, LITE);
      [1, -1].forEach((s) => { // cheek armour, bolted on, and the rangefinder ears
        B(-0.6, 3.4 + E / 2, z + s * (4.6 * W - 0.05), 7.2, 2.3 + E, 0.4, LITE); if (!lo) for (let x = -3.6; x <= 2.4; x += 1.5) [2.6, 4.2 + E].forEach((y) => B(x, y, z + s * (4.6 * W + 0.18), 0.22, 0.22, 0.12, BAR));
        B(-1.6, 4.9 + E, z + s * (4.6 * W + 0.7), 1.5, 0.9, 1.9, DARK); this.box(glow, -0.84, 4.9 + E, z + s * (4.6 * W + 0.95), 0.02, 0.5, 0.9, COLD);
        B(-3.2, 2.2, z + s * (4.6 * W + 0.3), 2.2, 0.5, 0.5, BAR); });
      B(-6.9, 3.5 + E / 2, z, 1.8, 2.6 + E, 6.6 * W, this.shade(HULL, 0.9)); for (let k = -4 * W; k <= 4 * W; k++) B(-7.82, 3.5 + E / 2, z + k * 0.66, 0.1, 2.0 + E, 0.3, BAR); // the bustle and its vents
      B(-2.6, 6.08 + E, z - 1.2, 1.3, 0.16, 1.3, DARK); B(-2.6, 6.2 + E, z - 1.2, 0.9, 0.1, 0.9, this.shade(HULL, 1.1)); B(-3.3, 6.12 + E, z - 1.2, 0.2, 0.2, 1.0, BAR); // hatch
      B(0.4 - E * 0.25, 6.15 + E, z + 1.4, 1.6, 0.3, 0.8, DARK); for (let y = 0.8; y < 3.4 + E; y += 0.8) B(-7.9, y, z + 2.6, 0.12, 0.1, 0.9, LITE); // sight hood, ladder
      this.wedge(solid, 6.6, 3.6, 2.3, 4.9 + E, 3.5 * W, { f: 0.5 + E * 0.2, r: 0, s: 0.3, zc: z }, DARK); // the mantlet
      if (E) B(5.0, 4.45, z, 2.6, 0.24, 6.6, BAR); // the seam between the two tiers
      (bk === 'twin' ? [[3.5, 1.7], [3.5, -1.7]] : bk === 'triple' ? [[3.3, 1.7], [3.3, -1.7], [5.75, 0]] : [[3.3, 1.7], [3.3, -1.7], [5.95, 1.7], [5.95, -1.7]]).forEach((b) => { const y = b[0], zz = z + b[1]; // short fat barrels: nothing to gain from length in a vacuum
        CX(9.4, 6.0, y, zz, 0.95, 1.05, 14, this.shade(HULL, 0.8), null, null); CX(9.8, 9.4, y, zz, 0.72, 0.95, 14, DARK, null, null);
        CX(11.6, 9.7, y, zz, 0.58, 0.66, 14, BAR, null, null); CX(10.9, 10.4, y, zz, 0.76, 0.76, 14, DARK, DARK, DARK);
        CX(13.8, 11.6, y, zz, 0.88, 0.88, 14, DARK, this.shade(BAR, 0.5), DARK); CX(12.6, 12.2, y, zz, 0.93, 0.93, 14, RED, RED, RED); CX(13.4, 13.1, y, zz, 0.93, 0.93, 14, BAR, BAR, BAR);
        CG(13.82, 13.82, y, zz, 0.3, 0.3, 10, this.shade(LAS, 0.5), this.shade(LAS, 0.5), null); if (y < 4) B(7.9, y - 1.1, zz, 2.8, 0.3, 0.5, BAR); });
    }
    // ===== THE WALL MOUNT: the turning ring lies flat ON the wall. The gun hangs in a yoke that stands out from the ring and tips about its trunnions.
    // Ring spin plus yoke tilt covers the whole half-sphere outside the wall: fore, aft, up, down, straight out. Tipped flat it stows against the wall.
    // Drawn pointing straight out. Origin = the wall face at the ring's centre; +x = out of the wall. Carries a twin, triangle or quad heavy, or the pulse emitters =====
    if (wall && (bk === 'twin' || bk === 'triple' || bk === 'quad' || bk === 'pulse')) { const H = bk === 'twin' ? 3.4 : bk === 'pulse' ? 3.6 : 5.9;
      CX(0.5, 0, 0, 0, 7.1, 7.3, 24, DARK, this.shade(DARK, 1.15), null); if (!lo) for (let k = 0; k < 20; k++) { const a = k / 20 * 6.2832; B(0.55, Math.sin(a) * 6.7, Math.cos(a) * 6.7, 0.3, 0.3, 0.3, BAR); }
      CX(1.7, 0.5, 0, 0, 6.0, 6.2, 24, HULL, this.shade(HULL, 0.8), null); CX(2.1, 1.7, 0, 0, 5.2, 5.2, 20, BAR, null, null); CX(3.0, 2.1, 0, 0, 5.8, 6.0, 24, HULL, this.shade(LITE, 0.95), null); // fixed ring, roller gap, turning table
      [1, -1].forEach((s) => { // the yoke: two arms off the table, a trunnion at the end of each
        this.wedge(solid, 9.6, 3.0, -3.0, 3.0, 0.7, { f: 1.2, r: -1.4, s: 0, zc: s * 4.75 }, LITE); this.wedge(solid, 9.6, 3.0, -3.0, -6.0 + 3.0, 0.7, { f: 0, r: 0, s: 0, zc: s * 4.75 }, LITE);
        B(5.0, 0, s * 4.75, 4.0, 8.4, 1.5, HULL); B(7.6, 0, s * 5.6, 2.6, 2.6, 0.5, DARK); B(7.6, 0, s * 5.9, 1.5, 1.5, 0.3, BAR); if (!lo) [[6.6, 1.0], [8.6, 1.0], [6.6, -1.0], [8.6, -1.0]].forEach((q) => B(q[0], q[1], s * 5.9, 0.24, 0.24, 0.2, BAR));
        B(4.4, -3.2, s * 3.2, 0.5, 0.5, 2.0, BAR); CX(7.2, 3.4, -3.3, s * 3.2, 0.34, 0.34, 8, PALE2(), BAR, BAR); }); // tilt ram
      B(6.9, 0, 0, 6.6, H, 8.0, HULL); B(6.9, H / 2 + 0.12, 0, 5.4, 0.24, 6.6, LITE); B(6.9, -H / 2 - 0.12, 0, 5.4, 0.24, 6.6, this.shade(HULL, 0.8)); // the gun block between the arms
      B(3.75, 0, 0, 0.5, H - 0.6, 6.4, this.shade(HULL, 0.9)); for (let k = -4; k <= 4; k++) B(3.46, 0, k * 0.66, 0.1, H - 1.0, 0.3, BAR); // breech vents face the wall
      this.wedge(solid, 11.6, 10.2, -H / 2 + 0.1, H / 2 - 0.1, 3.5, { f: 0.5, r: 0, s: 0.3, zc: 0 }, DARK); this.wedge(solid, 11.6, 10.2, -H / 2 + 0.1, -H + H / 2 + 0.2, 3.5, { f: 0, r: 0, s: 0, zc: 0 }, DARK);
      B(8.6, H / 2 + 0.45, 2.2, 1.5, 0.5, 1.6, DARK); this.box(glow, 9.36, H / 2 + 0.45, 2.2, 0.02, 0.3, 1.0, COLD); // sight
      B(3.4, 0, 0, 1.2, 1.8, 2.4, DARK); // the shell trunk comes up through the middle of the ring, so it never twists
      if (bk === 'pulse') [-2.2, 0, 2.2].forEach((zz) => { const y = 0, o = 5;
        CX(6.2 + o, 4.6 + o, y, zz, 0.8, 0.95, 12, DARK, null, null); CX(10.6 + o, 6.2 + o, y, zz, 0.42, 0.42, 10, BAR, null, null);
        for (let k = 0; k < 6; k++) { const x = 6.5 + o + k * 0.72; CX(x + 0.2, x - 0.2, y, zz, 0.92, 0.92, 12, k % 2 ? this.shade(HULL, 0.9) : DARK, BAR, BAR); CG(x + 0.36, x + 0.34, y, zz, 0.6, 0.6, 10, this.shade(ION, 0.7), null, null); }
        CX(11.9 + o, 10.6 + o, y, zz, 0.5, 0.85, 12, this.shade(HULL, 0.9), null, DARK); CG(11.92 + o, 11.92 + o, y, zz, 0.42, 0.42, 10, ION, ION, null); CX(11.5 + o, 11.3 + o, y, zz, 0.66, 0.72, 12, RED, null, null); });
      else (bk === 'twin' ? [[0, 1.7], [0, -1.7]] : bk === 'triple' ? [[-1.25, 1.7], [-1.25, -1.7], [1.35, 0]] : [[-1.35, 1.7], [-1.35, -1.7], [1.35, 1.7], [1.35, -1.7]]).forEach((b) => { const y = b[0], zz = b[1], o = 4.6;
        CX(9.4 + o, 6.0 + o, y, zz, 0.95, 1.05, 14, this.shade(HULL, 0.8), null, null); CX(9.8 + o, 9.4 + o, y, zz, 0.72, 0.95, 14, DARK, null, null);
        CX(11.6 + o, 9.7 + o, y, zz, 0.58, 0.66, 14, BAR, null, null); CX(10.9 + o, 10.4 + o, y, zz, 0.76, 0.76, 14, DARK, DARK, DARK);
        CX(13.8 + o, 11.6 + o, y, zz, 0.88, 0.88, 14, DARK, this.shade(BAR, 0.5), DARK); CX(12.6 + o, 12.2 + o, y, zz, 0.93, 0.93, 14, RED, RED, RED); CX(13.4 + o, 13.1 + o, y, zz, 0.93, 0.93, 14, BAR, BAR, BAR);
        CG(13.82 + o, 13.82 + o, y, zz, 0.3, 0.3, 10, this.shade(LAS, 0.5), this.shade(LAS, 0.5), null); });
    }
    // ===== PULSE GUN: the second battery. A squat drum with three coiled emitters and capacitor banks, about 16 m =====
    if (kind === 'pulse') { const z = 0;
      cylY(0, -0.1, 1.0, z, 4.9, 4.7, 20, DARK, null); bolts(0, 1.05, z, 4.45, 20, 0.26);
      cylY(0, 1.0, 3.2, z, 3.9, 3.7, 12, HULL, null); cylY(0, 3.2, 4.2, z, 3.7, 2.9, 12, LITE, null); cylY(0, 4.2, 4.7, z, 2.9, 1.6, 12, this.shade(LITE, 1.08), this.shade(LITE, 0.95)); cylY(0, 4.7, 4.95, z, 0.9, 0.8, 8, DARK, BAR);
      [1, -1].forEach((s) => { // capacitor banks with cooling fins and a cold seam
        B(-0.4, 2.5, z + s * 4.25, 4.2, 2.6, 1.3, DARK); for (let x = -2.2; x <= 1.4; x += 0.45) B(x, 2.5, z + s * 4.95, 0.16, 2.2, 0.3, this.shade(HULL, 0.8));
        this.box(glow, -0.4, 3.86, z + s * 4.25, 3.6, 0.06, 0.16, ION); B(2.3, 2.0, z + s * 3.5, 1.6, 0.4, 0.4, BAR); B(2.3, 3.0, z + s * 3.5, 1.6, 0.3, 0.3, BAR); });
      for (let k = -3; k <= 3; k++) B(-3.95, 2.6, z + k * 0.7, 1.0, 2.6, 0.24, this.shade(DARK, 1.2)); // rear heat sink
      this.wedge(solid, 4.8, 2.4, 1.6, 4.4, 3.3, { f: 0.4, r: 0, s: 0.3, zc: z }, this.shade(HULL, 0.85));
      [-2.0, 0, 2.0].forEach((dz) => { const y = 3.0, zz = z + dz;
        CX(6.2, 4.6, y, zz, 0.8, 0.95, 12, DARK, null, null); CX(10.6, 6.2, y, zz, 0.42, 0.42, 10, BAR, null, null);
        for (let k = 0; k < 6; k++) { const x = 6.5 + k * 0.72; CX(x + 0.2, x - 0.2, y, zz, 0.92, 0.92, 12, k % 2 ? this.shade(HULL, 0.9) : DARK, BAR, BAR); CG(x + 0.36, x + 0.34, y, zz, 0.6, 0.6, 10, this.shade(ION, 0.7), null, null); }
        CX(11.9, 10.6, y, zz, 0.5, 0.85, 12, this.shade(HULL, 0.9), null, DARK); CG(11.92, 11.92, y, zz, 0.42, 0.42, 10, ION, ION, null); CX(11.5, 11.3, y, zz, 0.66, 0.72, 12, RED, null, null); });
    }
    // ===== LIGHT LASER: the close-in gun. A fast twin mount on a fork, about 9 m with barrels =====
    if (kind === 'laser') { const z = 0;
      cylY(0, -0.1, 0.5, z, 2.2, 2.0, 16, DARK, null); cylY(0, 0.5, 1.5, z, 1.6, 1.5, 12, HULL, this.shade(HULL, 0.8)); bolts(0, 0.55, z, 1.85, 12, 0.18);
      B(0, 1.75, z, 2.6, 0.5, 4.2, HULL); [1, -1].forEach((s) => { B(0, 3.1, z + s * 1.85, 1.7, 2.3, 0.45, LITE); B(0.2, 3.3, z + s * 2.12, 0.7, 0.7, 0.14, BAR); B(-0.6, 2.2, z + s * 1.85, 0.5, 0.6, 0.6, DARK); });
      B(0.1, 3.3, z, 3.4, 1.3, 2.9, DARK); B(-2.1, 3.3, z, 1.0, 1.0, 2.2, this.shade(HULL, 0.8)); B(0.3, 4.2, z, 1.4, 0.5, 1.0, HULL); this.box(glow, 1.02, 4.2, z, 0.02, 0.26, 0.6, COLD);
      [0.7, -0.7].forEach((dz) => { const y = 3.3, zz = z + dz;
        CX(3.4, 1.8, y, zz, 0.42, 0.48, 10, HULL, null, null);
        for (let k = 0; k < 6; k++) { const x = 3.6 + k * 0.3; CX(x + 0.06, x - 0.06, y, zz, 0.6, 0.6, 10, this.shade(DARK, 1.2), BAR, BAR); }
        CX(8.2, 3.4, y, zz, 0.17, 0.22, 8, BAR, null, null); CX(8.7, 8.2, y, zz, 0.3, 0.3, 8, DARK, null, DARK); CG(8.72, 8.72, y, zz, 0.16, 0.16, 8, LAS, LAS, null); CX(8.45, 8.3, y, zz, 0.33, 0.33, 8, RED, RED, RED); });
    }
    // ===== LIGHT LASER ON A WALL: a one-armed wrist. A turning table lies flat on the wall, one cranked arm stands off it, and the gun block swings on a trunnion beside the arm.
    // Table spin + swing covers the whole half-sphere; one arm, not a yoke, because the gun is light and has to slew fast. It draws power, not shells, so an armoured cable enters through the wall plate. Origin = wall face at the table's centre, +x out of the wall =====
    if (kind === 'wlaser') { const o = 4.2;
      B(0.15, 0, 0, 0.3, 5.4, 5.4, DARK); if (!lo) [[2.3, 2.3], [2.3, -2.3], [-2.3, 2.3], [-2.3, -2.3]].forEach((q) => B(0.34, q[0], q[1], 0.14, 0.4, 0.4, BAR));
      CX(0.9, 0.3, 0, 0, 2.3, 2.4, 16, HULL, this.shade(HULL, 0.8), null); CX(1.1, 0.9, 0, 0, 1.9, 1.9, 14, BAR, null, null); CX(1.7, 1.1, 0, 0, 2.1, 2.2, 16, HULL, this.shade(LITE, 0.95), null);
      B(0.8, -2.5, -1.2, 1.3, 0.7, 0.7, BAR); B(1.3, -2.0, -1.2, 0.5, 0.5, 0.5, DARK); // power cable gland
      B(2.2, 0, 1.75, 1.2, 2.0, 0.7, LITE); B(3.5, 0, 1.75, 2.6, 1.3, 0.6, LITE); B(4.3, 0, 2.12, 1.1, 1.1, 0.16, BAR); B(4.3, 0, 2.22, 0.5, 0.5, 0.12, DARK); // the one arm and its trunnion cap
      B(2.5, 0, 2.3, 1.0, 1.0, 0.5, DARK); // swing motor on the arm's root
      B(4.3, 0, 0, 3.2, 1.5, 2.9, DARK); B(2.45, 0, -0.1, 0.6, 1.1, 2.0, this.shade(HULL, 0.8)); for (let k = -2; k <= 2; k++) B(2.12, 0, -0.1 + k * 0.4, 0.08, 0.9, 0.16, BAR); // gun block, cooler facing the wall
      B(4.5, 1.0, 0, 1.4, 0.5, 1.0, HULL); this.box(glow, 5.22, 1.0, 0, 0.02, 0.26, 0.6, COLD); // sight
      [0.7, -0.7].forEach((zz) => { const y = 0;
        CX(3.4 + o, 1.8 + o, y, zz, 0.42, 0.48, 10, HULL, null, null);
        for (let k = 0; k < 6; k++) { const x = 3.6 + o + k * 0.3; CX(x + 0.06, x - 0.06, y, zz, 0.6, 0.6, 10, this.shade(DARK, 1.2), BAR, BAR); }
        CX(8.2 + o, 3.4 + o, y, zz, 0.17, 0.22, 8, BAR, null, null); CX(8.7 + o, 8.2 + o, y, zz, 0.3, 0.3, 8, DARK, null, DARK); CG(8.72 + o, 8.72 + o, y, zz, 0.16, 0.16, 8, LAS, LAS, null); CX(8.45 + o, 8.3 + o, y, zz, 0.33, 0.33, 8, RED, RED, RED); });
    }
    // ===== ROTARY ON A WALL: the same one-armed wrist as the wall laser, a size up. Wall plate, turning table flat on the wall, one cranked arm, the pod on a trunnion beside it, feed drum on the pod's far side =====
    if (kind === 'wrotary') {
      B(0.15, 0, 0, 0.3, 6.6, 6.6, DARK); if (!lo) [[2.9, 2.9], [2.9, -2.9], [-2.9, 2.9], [-2.9, -2.9]].forEach((q) => B(0.34, q[0], q[1], 0.14, 0.45, 0.45, BAR));
      CX(0.9, 0.3, 0, 0, 2.8, 2.9, 16, HULL, this.shade(HULL, 0.8), null); CX(1.1, 0.9, 0, 0, 2.3, 2.3, 14, BAR, null, null); CX(1.7, 1.1, 0, 0, 2.6, 2.7, 16, HULL, this.shade(LITE, 0.95), null);
      B(0.8, -3.0, -1.5, 1.3, 0.8, 0.8, BAR); B(1.3, -2.45, -1.5, 0.5, 0.6, 0.6, DARK); // power cable gland
      B(2.3, 0, 2.15, 1.3, 2.4, 0.8, LITE); B(3.9, 0, 2.15, 3.2, 1.6, 0.7, LITE); B(4.9, 0, 2.58, 1.3, 1.3, 0.16, BAR); B(4.9, 0, 2.68, 0.6, 0.6, 0.12, DARK); // the one arm and its trunnion cap
      B(2.6, 0, 2.75, 1.1, 1.1, 0.5, DARK); // swing motor on the arm's root
      B(4.9, 0, 0, 3.8, 2.4, 3.5, HULL); B(6.95, 0, 0, 0.4, 2.4, 3.3, DARK); [1, -1].forEach((s) => B(4.7, s * 1.26, 0, 3.2, 0.14, 3.0, LITE)); // the pod and the armoured face the cluster turns in
      B(2.75, 0, -0.1, 0.6, 1.7, 2.6, this.shade(HULL, 0.8)); for (let k = -3; k <= 3; k++) B(2.42, 0, -0.1 + k * 0.36, 0.08, 1.4, 0.16, BAR); // cooler facing the wall
      B(4.4, -0.2, -2.2, 2.2, 1.3, 0.9, DARK); CX(5.4, 3.4, -0.2, -2.2, 0.62, 0.62, 10, this.shade(HULL, 0.8), BAR, BAR); // feed drum
      B(5.2, 1.5, 0.6, 1.4, 0.5, 1.0, DARK); this.box(glow, 5.92, 1.5, 0.6, 0.02, 0.26, 0.6, COLD); // sight
      CX(8.2, 7.1, 0, 0, 1.0, 1.05, 14, DARK, BAR, null); CX(12.2, 8.2, 0, 0, 0.22, 0.22, 8, BAR, null, null);
      for (let k = 0; k < 6; k++) { const a = k / 6 * 6.2832 + 0.26, by = Math.sin(a) * 0.62, bz = Math.cos(a) * 0.62; CX(12.5, 8.2, by, bz, 0.16, 0.2, 8, k % 2 ? BAR : this.shade(DARK, 1.2), null, DARK); CG(12.52, 12.52, by, bz, 0.1, 0.1, 6, LAS, LAS, null); }
      [9.2, 10.6].forEach((x) => CX(x + 0.1, x - 0.1, 0, 0, 0.9, 0.9, 14, this.shade(HULL, 0.8), DARK, DARK)); CX(12.1, 11.85, 0, 0, 0.92, 0.92, 14, RED, DARK, DARK);
    }
    // ===== LIGHT LASER, ROTARY: the Warrant's form. Six barrels turning in a boxy armoured pod on a post, about 10 m =====
    if (kind === 'rotary') { const z = 0;
      if (!nopost) { cylY(0, -0.1, 0.5, z, 2.3, 2.1, 16, DARK, null); cylY(0, 0.5, 1.9, z, 1.5, 1.3, 12, HULL, this.shade(HULL, 0.8)); bolts(0, 0.55, z, 1.9, 12, 0.18); }
      this.wedge(solid, 2.4, -2.6, 1.9, 5.0, 1.9, { f: 0.5, r: 0.3, s: 0.3, zc: z }, HULL); // the pod
      [1, -1].forEach((s) => { B(-0.2, 3.4, z + s * 1.86, 3.6, 2.0, 0.24, LITE); if (!lo) for (let x = -1.6; x <= 1.2; x += 1.4) [2.7, 4.1].forEach((y) => B(x, y, z + s * 2.0, 0.16, 0.16, 0.08, BAR)); });
      B(-3.0, 3.3, z, 0.9, 1.9, 2.6, this.shade(HULL, 0.85)); for (let k = -3; k <= 3; k++) B(-3.48, 3.3, z + k * 0.36, 0.08, 1.5, 0.16, BAR); // cooling at the back
      B(-0.4, 5.15, z + 0.7, 1.2, 0.4, 0.8, DARK); this.box(glow, 0.22, 5.15, z + 0.7, 0.02, 0.2, 0.5, COLD); B(-1.2, 5.06, z - 0.8, 0.8, 0.14, 0.8, DARK); // sight, hatch
      B(1.0, 2.2, z + 2.3, 2.2, 1.3, 0.9, DARK); CX(2.0, 0, 2.2, z + 2.3, 0.62, 0.62, 10, this.shade(HULL, 0.8), BAR, BAR); // feed drum on the flank
      B(2.5, 3.4, z, 0.5, 2.3, 2.9, DARK); // the armoured face the cluster turns in
      const y = 3.4; CX(3.6, 2.6, y, z, 1.0, 1.05, 14, DARK, BAR, null); CX(7.6, 3.6, y, z, 0.22, 0.22, 8, BAR, null, null);
      for (let k = 0; k < 6; k++) { const a = k / 6 * 6.2832 + 0.26, by = y + Math.sin(a) * 0.62, bz = z + Math.cos(a) * 0.62; CX(7.9, 3.6, by, bz, 0.16, 0.2, 8, k % 2 ? BAR : this.shade(DARK, 1.2), null, DARK); CG(7.92, 7.92, by, bz, 0.1, 0.1, 6, LAS, LAS, null); }
      [4.6, 6.0].forEach((x) => CX(x + 0.1, x - 0.1, y, z, 0.9, 0.9, 14, this.shade(HULL, 0.8), DARK, DARK)); CX(7.5, 7.25, y, z, 0.92, 0.92, 14, RED, DARK, DARK);
    }
    // ===== THE COLLECTIVE'S GUNS: stolen, cut down and rebuilt. Open frames on a truss node, a crew you can see, the ammunition cell right behind =====
    const IRON = this.lin('#4a4d51'), RUST = this.lin('#75533f'), PATCH = this.lin('#63625d'), PALE = this.lin('#8b9391'), BRASS = this.lin('#8c7a4e'), SKY = this.lin('#6ec3f0'), WARM = this.lin('#ffd9a0'), MAN = this.lin('#d8d2c4'), RAIL = this.shade(IRON, 0.72);
    const rivets = (x0, x1, y, z, st) => { if (lo) return; for (let x = x0; x <= x1; x += st) B(x, y, z, 0.2, 0.2, 0.2, BAR); };
    const corr = (x, y, z, sx, sy, sz, c, ax) => { B(x, y, z, sx, sy, sz, c); if (lo) return; // a corrugated cut plate: ribs along its long face
      if (ax === 'x') for (let k = -sx / 2 + 0.3; k < sx / 2; k += 0.6) B(x + k, y, z, 0.22, sy * 0.94, sz + 0.14, this.shade(c, 0.78)); else for (let k = -sz / 2 + 0.3; k < sz / 2; k += 0.6) B(x, y, z + k, sx + 0.14, sy * 0.94, 0.22, this.shade(c, 0.78)); };
    const node = (hx, hz, h) => { // the truss node a gun stands on: four box rails locked at the corners, cross beams under the turntable
      [1, -1].forEach((s) => { B(0, h / 2, s * hz, hx * 2, h, 0.8, RAIL); B(s * hx, h / 2, 0, 0.8, h, hz * 2, RAIL); [1, -1].forEach((t) => B(s * hx, h / 2 + 0.05, t * hz, 1.2, h + 0.1, 1.2, BAR)); });
      B(0, h * 0.4, 0, hx * 2, h * 0.7, 0.6, this.shade(RAIL, 0.8)); B(0, h * 0.4, 0, 0.6, h * 0.7, hz * 2, this.shade(RAIL, 0.8)); };
    const man = (x, y, z, sit) => { B(x, y + 0.45, z, 0.34, 0.9, 0.5, MAN); B(x, y + 1.08, z, 0.26, 0.28, 0.26, MAN); [0.13, -0.13].forEach((d) => sit ? B(x + 0.45, y + 0.05, z + d, 0.9, 0.22, 0.2, this.shade(MAN, 0.6)) : B(x, y - 0.3, z + d, 0.3, 0.6, 0.2, this.shade(MAN, 0.6))); };
    // ===== COLLECTIVE GUNS, second design (Paul 2026-12-10: the first were "way too exposed", "we didn't bother design something armoured"). Same engineers as the Hand's,
    // other means: no pressed armour shells, so they ROLL and WELD. Every Collective mount is a closed drum of thick rolled plate with slabs bolted over it; nothing that
    // matters is outside the armour. Round where the Hand is a wedge, so the two fleets' guns never read alike from above. =====
    const slab = (a, r, hw, y0, y1, t, c) => { const A = [-Math.sin(a), 0, Math.cos(a)], N = [Math.cos(a), 0, Math.sin(a)], O = [N[0] * r, 0, N[2] * r]; this.obox(solid, O, A, [0, 1, 0], N, -hw, hw, y0, y1, 0, t, c);
      if (!lo) [[-hw + 0.3, y0 + 0.3], [hw - 0.3, y0 + 0.3], [-hw + 0.3, y1 - 0.3], [hw - 0.3, y1 - 0.3]].forEach((q) => this.obox(solid, O, A, [0, 1, 0], N, q[0] - 0.13, q[0] + 0.13, q[1] - 0.13, q[1] + 0.13, t, t + 0.12, BAR)); };
    // ----- HEAVY: twin, three in a row, or four in two rows, in a rolled drum. Skirt ring over the roller path, drum, coned roof; a slab mantlet with the barrels in armoured
    // recoil sleeves; the loader in an armoured bustle. The Hand stacks its third barrel in a triangle; the Collective lays three abreast, because a wider slab is easier to roll than a taller drum -----
    const cb = wall ? bk : kind, CN = { cheavy: 2, ctriple: 3, cquad: 4 }[cb];
    const hbar = (xm, y, dz, rs) => { // one heavy barrel from the mantlet face out: port block, recoil sleeve in two bolted lengths, barrel, muzzle brake
      B(xm + 0.2, y, dz, 0.7, 2.7 * rs, 2.7 * rs, DARK); CX(xm + 3.3, xm, y, dz, 1.2 * rs, 1.4 * rs, 12, IRON, null, null); [xm + 0.9, xm + 2.5].forEach((x) => CX(x + 0.3, x - 0.3, y, dz, 1.52 * rs, 1.52 * rs, 12, PATCH, BAR, BAR));
      CX(xm + 6.9, xm + 3.3, y, dz, 0.68 * rs, 0.8 * rs, 12, this.shade(IRON, 0.8), null, null); CX(xm + 3.8, xm + 3.3, y, dz, 0.95 * rs, 1.2 * rs, 12, BAR, null, null);
      CX(xm + 7.8, xm + 6.9, y, dz, 0.95 * rs, 0.95 * rs, 12, PALE, this.shade(BAR, 0.5), BAR); CX(xm + 7.4, xm + 7.25, y, dz, 1.0 * rs, 1.0 * rs, 12, BAR, BAR, BAR); CG(xm + 7.82, xm + 7.82, y, dz, 0.36 * rs, 0.36 * rs, 10, this.shade(LAS, 0.5), this.shade(LAS, 0.5), null); };
    const hpos = (n) => (n === 2 ? [[0, 1.75], [0, -1.75]] : n === 3 ? [[0, 2.5], [0, 0], [0, -2.5]] : [[1.25, 1.75], [1.25, -1.75], [-1.25, 1.75], [-1.25, -1.75]]);
    if (!wall && CN) { const E = CN === 4 ? 2.3 : 0, rs = CN === 3 ? 0.86 : 1;
      cylY(0, -0.1, 1.0, 0, 6.1, 5.9, 20, RAIL, null); bolts(0, 1.05, 0, 5.7, 20, 0.3);
      cylY(0, 1.0, 4.9 + E, 0, 5.2, 5.0, 16, HULL, null); cylY(0, 4.9 + E, 5.8 + E, 0, 5.0, 3.4, 16, this.shade(HULL, 1.12), this.shade(HULL, 0.95)); cylY(0, 4.75 + E, 5.0 + E, 0, 5.25, 5.25, 16, IRON, null);
      for (let k = 2; k < 15; k++) { if (k === 8) continue; const a = k / 16 * 6.2832; slab(a, 5.1, 0.92, 1.5, 4.5 + E, 0.42, [PATCH, IRON, HULL, RUST][k % 4]); } // slabs of rock-filled plate bolted round the drum; none on the gun face
      B(4.9, 3.2 + E / 2, 0, 1.5, 3.6 + E, CN === 3 ? 7.8 : 7.2, IRON); this.wedge(solid, 5.65, 4.1, 5.0 + E, 5.75 + E, CN === 3 ? 3.9 : 3.6, { f: 0.9, r: 0, s: 0.5 }, this.shade(IRON, 1.1)); rivets(4.3, 5.5, 5.06 + E, 3.3, 0.6); rivets(4.3, 5.5, 5.06 + E, -3.3, 0.6); // the mantlet: one slab, a sloped brow over it
      hpos(CN).forEach((q) => hbar(5.7, 3.2 + E / 2 + q[0], q[1], rs));
      B(-5.7, 3.1 + E / 2, 0, 2.6, 3.4 + E, 6.4, HULL); this.wedge(solid, -4.4, -7.0, 4.8 + E, 5.5 + E, 3.2, { f: 0, r: 0.9, s: 0.4 }, this.shade(HULL, 1.1)); B(-7.05, 3.1 + E / 2, 0, 0.3, 2.8 + E, 5.6, IRON); // the bustle: the autoloaders behind plate
      if (!lo) for (let k = -3; k <= 3; k++) B(-7.25, 3.1 + E / 2, k * 0.7, 0.14, 2.2 + E, 0.3, BAR);
      [3.35, -3.35].forEach((z) => { B(-5.7, 3.1 + E / 2, z, 2.0, 2.6 + E, 0.3, PATCH); rivets(-6.5, -4.9, 4.2 + E, z + Math.sign(z) * 0.16, 0.8); });
      cylY(1.2, 5.6 + E, 6.3 + E, 2.0, 1.0, 0.85, 8, IRON, this.shade(IRON, 0.8)); B(2.05, 5.95 + E, 2.0, 0.3, 0.3, 1.1, DARK); this.box(glow, 2.22, 5.95 + E, 2.0, 0.02, 0.16, 0.8, COLD); // the director cupola: fire control under armour, one slit
      B(-1.6, 5.9 + E, -1.4, 1.5, 0.16, 1.5, DARK); B(-1.6, 6.02 + E, -1.4, 1.1, 0.1, 1.1, this.shade(HULL, 1.1)); [2.6, -2.6].forEach((z) => B(-0.2, 5.45 + E, z, 0.5, 0.5, 0.2, BAR)); // hatch, lifting lugs
      B(0.6, 3.3, 5.56, 1.2, 1.2, 0.06, SKY); B(0.6, 3.3, 5.6, 0.5, 0.5, 0.06, this.shade(SKY, 0.5)); // the hand-painted mark
    }
    // ===== THE COLLECTIVE WALL MOUNT: the same drum, laid on its side. A short stub of rolled plate stands out of the wall and the drum turns on the end of it, so the drum's
    // axis is the wall's normal; the gun cradle tips in a slot across the drum's nose, from flat along the wall to straight out. Spin plus tip covers the half-sphere, and
    // shells, power and crew all come through the stub, inside the armour: nothing runs outside. Origin = wall face at the stub's centre, +x out of the wall. (The Hand hangs a
    // gun block in a yoke on a flat ring; this is one closed tube instead.) =====
    const slabX = (a, r, hw, x0, x1, t, c) => { const A = [0, -Math.sin(a), Math.cos(a)], N = [0, Math.cos(a), Math.sin(a)], O = [0, N[1] * r, N[2] * r]; this.obox(solid, O, A, [1, 0, 0], N, -hw, hw, x0, x1, 0, t, c);
      if (!lo) [[-hw + 0.3, x0 + 0.3], [hw - 0.3, x0 + 0.3], [-hw + 0.3, x1 - 0.3], [hw - 0.3, x1 - 0.3]].forEach((q) => this.obox(solid, O, A, [1, 0, 0], N, q[0] - 0.13, q[0] + 0.13, q[1] - 0.13, q[1] + 0.13, t, t + 0.12, BAR)); };
    const wdrum = (R, x1, hy, hz) => { // wall plate, stub, drum, coned nose, the slotted nose slab the cradle tips in; returns the x of the gun face
      const P = R * 1.45; B(0.3, 0, 0, 0.6, 2 * P, 2 * P, RAIL); if (!lo) [-1, 1].forEach((sy) => [-1, 1].forEach((sz) => { B(0.7, sy * (P - 0.6), sz * (P - 0.6), 0.3, 0.6, 0.6, BAR); }));
      [0.79, 2.36, 3.93, 5.5].forEach((a) => { const c = Math.cos(a), n = Math.sin(a); this.obox(solid, [0.6, 0, 0], [1, 0, 0], [0, -n, c], [0, c, n], 0, R * 0.42, -R * 0.07, R * 0.07, R * 0.9, R * 1.36, IRON); }); // four welded gussets from the plate to the stub
      CX(0.6, R * 0.36, 0, 0, R * 1.17, R * 1.13, 20, RAIL, null, null); CX(R * 0.36, R * 0.42, 0, 0, R * 0.9, R * 0.9, 16, BAR, null, null); // the stub, then the dark gap the roller ring runs in
      CX(R * 0.42, x1, 0, 0, R, R * 0.96, 16, HULL, this.shade(HULL, 0.7), null); CX(x1, x1 + R * 0.24, 0, 0, R * 0.96, R * 0.66, 16, this.shade(HULL, 1.12), null, this.shade(HULL, 0.95)); CX(x1 - R * 0.05, x1 + 0.02, 0, 0, R * 1.01, R * 1.01, 16, IRON, null, null);
      for (let k = 0; k < 16; k++) { const a = (k + 0.5) / 16 * 6.2832; slabX(a, R * 0.98, R * 0.176, R * 0.5, x1 - R * 0.12, R * 0.08, [PATCH, IRON, HULL, RUST, HULL, IRON, PATCH, HULL][k % 8]); }
      const xf = x1 + R * 0.24; B(xf + 0.1, 0, 0, 1.5, 2 * hy, 2 * hz, IRON); [1, -1].forEach((s) => { B(xf - 0.2, 0, s * (hz + 0.3), 1.6, 1.5, 0.6, BAR); B(xf + 0.1, s * (hy + 0.25), 0, 1.3, 0.5, 2 * hz - 0.6, this.shade(IRON, 1.1)); }); // nose slab, trunnion bosses, slot lips
      B(xf - 0.9, R * 0.75, R * 0.32, 1.0, 0.7, 1.1, IRON); this.box(glow, xf - 0.38, R * 0.75, R * 0.32, 0.02, 0.16, 0.8, COLD); B(xf - 2.6, R * 0.2, R * 0.99, 1.2, 1.2, 0.06, SKY); return xf + 0.85; };
    if (wall && CN) { const E = CN === 4 ? 1.15 : 0, xm = wdrum(5.2, 5.4, 1.75 + E, CN === 3 ? 3.9 : 3.6); hpos(CN).forEach((q) => hbar(xm, q[0], q[1], CN === 3 ? 0.86 : 1)); }
    if (kind === 'wcpulse') { const xm = wdrum(4.0, 4.4, 1.7, 2.3), y = 0; // the pulse emitter straight out of the nose slab, shroud and bell as on the deck mount
      CX(xm + 5.0, xm - 0.2, y, 0, 1.45, 1.75, 12, IRON, null, null); [xm + 0.8, xm + 2.4, xm + 4.0].forEach((x) => { CX(x + 0.32, x - 0.32, y, 0, 1.95, 1.95, 12, PATCH, BAR, BAR); CG(x + 0.5, x + 0.44, y, 0, 1.62, 1.62, 12, this.shade(ION, 0.7), null, null); });
      CX(xm + 6.4, xm + 5.0, y, 0, 2.2, 1.5, 14, HULL, null, null); CX(xm + 6.4, xm + 5.2, y, 0, 1.95, 1.2, 14, DARK, null, DARK); CX(xm + 6.5, xm + 6.3, y, 0, 2.3, 2.3, 14, PALE, null, null); CG(xm + 5.25, xm + 5.25, y, 0, 0.9, 0.9, 10, ION, ION, null); }
    if (kind === 'wclaser') { const xm = wdrum(1.5, 1.7, 0.95, 1.25); // four barrels through the nose slab
      [[0.4, 0.5], [0.4, -0.5], [-0.4, 0.5], [-0.4, -0.5]].forEach((b) => { CX(xm + 1.9, xm - 0.2, b[0], b[1], 0.36, 0.42, 8, IRON, null, null); CX(xm + 4.5, xm + 1.9, b[0], b[1], 0.17, 0.21, 8, BAR, null, DARK); CG(xm + 4.52, xm + 4.52, b[0], b[1], 0.12, 0.12, 6, LAS, LAS, null); });
      B(xm + 3.1, 0, 0, 0.16, 1.3, 1.5, IRON); }
    // ----- PULSE: a Lode rock cutter under armour. One emitter in a thick shroud with a flared muzzle bell, in an eight-sided drum; capacitor banks boxed in on both sides, heat out of the back -----
    if (kind === 'cpulse') { const y = 3.0;
      cylY(0, -0.1, 0.9, 0, 4.8, 4.6, 16, RAIL, null); bolts(0, 0.95, 0, 4.4, 16, 0.26);
      cylY(0, 0.9, 4.2, 0, 4.0, 3.7, 8, HULL, null); cylY(0, 4.2, 5.0, 0, 3.7, 2.3, 8, this.shade(HULL, 1.12), this.shade(HULL, 0.95)); cylY(0, 4.05, 4.3, 0, 3.95, 3.95, 8, IRON, null);
      [1, -1].forEach((s) => { B(-0.5, 2.5, s * 4.2, 4.6, 2.9, 1.5, s > 0 ? PATCH : IRON); B(-0.5, 2.5, s * 5.02, 4.0, 2.3, 0.2, s > 0 ? IRON : RUST); rivets(-2.2, 1.2, 3.75, s * 5.14, 0.85); this.box(glow, -0.5, 4.0, s * 4.2, 3.6, 0.05, 0.14, ION); }); // capacitor banks, boxed
      for (let k = -3; k <= 3; k++) B(-4.0, 2.6, k * 0.7, 1.0, 2.6, 0.24, this.shade(IRON, 0.8)); // heat sink, aft, where nothing shoots at it
      B(3.6, y, 0, 1.2, 3.4, 4.6, IRON); this.wedge(solid, 4.2, 3.0, 4.7, 5.2, 2.3, { f: 0.6, r: 0, s: 0.3 }, this.shade(IRON, 1.1));
      CX(9.2, 4.0, y, 0, 1.45, 1.75, 12, IRON, null, null); [5.0, 6.6, 8.2].forEach((x) => { CX(x + 0.32, x - 0.32, y, 0, 1.95, 1.95, 12, PATCH, BAR, BAR); CG(x + 0.5, x + 0.44, y, 0, 1.62, 1.62, 12, this.shade(ION, 0.7), null, null); }); // the shroud, three clamp rings; the coils show only as a seam of light
      CX(10.6, 9.2, y, 0, 2.2, 1.5, 14, HULL, null, null); CX(10.6, 9.4, y, 0, 1.95, 1.2, 14, DARK, null, DARK); CX(10.7, 10.5, y, 0, 2.3, 2.3, 14, PALE, null, null); CG(9.45, 9.45, y, 0, 0.9, 0.9, 10, ION, ION, null);
      cylY(-0.6, 4.8, 5.4, -1.3, 0.9, 0.75, 8, IRON, this.shade(IRON, 0.8)); B(0.25, 5.1, -1.3, 0.3, 0.26, 1.0, DARK); this.box(glow, 0.42, 5.1, -1.3, 0.02, 0.14, 0.7, COLD);
      B(-1.2, 2.8, 5.16, 1.0, 1.0, 0.06, SKY);
    }
    // ----- LIGHT LASER: four barrels in one armoured box that tips between two cheeks, on a short drum. Fast, small, shut -----
    if (kind === 'claser') {
      cylY(0, -0.05, 0.5, 0, 2.1, 2.0, 12, RAIL, null); bolts(0, 0.55, 0, 1.8, 10, 0.16); cylY(0, 0.5, 1.6, 0, 1.5, 1.4, 10, HULL, this.shade(HULL, 0.8));
      B(0, 1.8, 0, 2.6, 0.4, 4.0, IRON); [1, -1].forEach((s) => { this.wedge(solid, 1.2, -1.4, 2.0, 4.4, 0.24, { f: 0.5, r: 0.3, s: 0, zc: s * 1.8 }, s > 0 ? PATCH : HULL); B(0, 3.2, s * 2.08, 0.8, 0.8, 0.14, BAR); });
      this.wedge(solid, 2.2, -2.2, 2.3, 4.2, 1.5, { f: 0.5, r: 0.4, s: 0.15 }, HULL); B(2.25, 3.2, 0, 0.3, 1.9, 2.9, IRON); B(-2.3, 3.2, 0, 0.5, 1.4, 2.4, this.shade(IRON, 0.8)); if (!lo) for (let k = -2; k <= 2; k++) B(-2.6, 3.2, k * 0.45, 0.14, 1.2, 0.2, BAR);
      [[0.4, 0.5], [0.4, -0.5], [-0.4, 0.5], [-0.4, -0.5]].forEach((b) => { const yy = 3.2 + b[0];
        CX(4.2, 2.3, yy, b[1], 0.36, 0.42, 8, IRON, null, null); CX(6.8, 4.2, yy, b[1], 0.17, 0.21, 8, BAR, null, DARK); CG(6.82, 6.82, yy, b[1], 0.12, 0.12, 6, LAS, LAS, null); });
      B(5.4, 3.2, 0, 0.16, 1.3, 1.5, IRON); B(0.2, 4.35, 0, 1.0, 0.3, 0.8, DARK); this.box(glow, 0.72, 4.35, 0, 0.02, 0.14, 0.5, COLD); B(-0.4, 3.3, 2.06, 0.6, 0.6, 0.05, SKY);
    }
    // ===== THE BARBETTE: every mount stands on a raised drum so the gun clears the deck and has room to swing. From the deck up: a bolted flange,
    // the drum, then a dark gap where the roller ring runs; two traverse drives sit on the flange. The Collective's is an open girder cage round a drive core =====
    const PED = { twin: [5.9, 2.4], triple: [5.9, 2.4], quad: [5.9, 2.4], pulse: [4.4, 2.0], laser: [1.8, 1.5], rotary: [1.9, 1.5], cheavy: [5.6, 2.6], ctriple: [5.6, 2.6], cquad: [5.6, 2.6], cpulse: [4.2, 2.2], claser: [1.5, 1.6] }[kind];
    if (PED && !nopost) { const R = PED[0], H = PED[1], coll = kind[0] === 'c'; const FL = Math.min(0.9, R * 0.22);
      [solid, glow].forEach((b) => { for (let i = 1; i < b.p.length; i += 3) b.p[i] += H; });
      if (!coll) { cylY(0, -0.05, 0.35, 0, R + FL, R + FL - 0.1, 24, DARK, this.shade(DARK, 1.15)); bolts(0, 0.4, 0, R + FL * 0.55, 20, R * 0.045);
        cylY(0, 0.35, H - 0.4, 0, R + 0.15, R, 24, HULL, this.shade(HULL, 0.8)); cylY(0, H * 0.5, H * 0.5 + 0.18, 0, R + 0.16, R + 0.16, 24, LITE, null);
        cylY(0, H - 0.4, H, 0, R - 0.5, R - 0.5, 20, BAR, null); // the gap the roller ring runs in
        [0.6, 3.74].forEach((a) => { const dx = Math.cos(a) * (R + 0.35), dz = Math.sin(a) * (R + 0.35), w = R * 0.24; B(dx, 0.35 + H * 0.32, dz, w * 1.5, H * 0.64, w * 1.5, DARK); B(dx, 0.4 + H * 0.66, dz, w, 0.14, w, LITE); }); }
      else { cylY(0, -0.05, 0.35, 0, R + FL, R + FL - 0.1, 16, RAIL, this.shade(RAIL, 1.15)); bolts(0, 0.4, 0, R + FL * 0.55, 12, R * 0.05); // the Collective's barbette: a closed drum of rolled plate with welded gussets
        cylY(0, 0.35, H - 0.35, 0, R + 0.1, R - 0.1, 16, IRON, this.shade(IRON, 0.8)); cylY(0, H - 0.35, H, 0, R - 0.5, R - 0.5, 14, BAR, null);
        for (let i = 0; i < 8; i++) { const a = i / 8 * 6.2832 + 0.39, c = Math.cos(a), n = Math.sin(a), t = R * 0.09; this.wedge(solid, c * (R + 0.05) + t, c * (R + 0.05) - t, 0.35, H - 0.4, t, { f: 0, r: 0, s: 0, zc: n * (R + 0.05) }, RAIL); } } }
    return { solid, glow };
  }
  // set a gun model down on a hull: f = hull units per metre of model, ax / sg = which way the barrels point, up = -1 hangs it under the hull, mz mirrors it
  // a Hand gun well: the turret stands at deck level inside a machined eight-sided coaming, on a roller ring, a ceramic blast apron and a red line ahead of it, a flush shell-hoist hatch behind
  gunWell(buf, x, y, z, r, ax, sg, u, lite) { const s = r / 0.56, nd = 1 / (this._D || 0.5), wm = (c) => [c[0] * nd, c[0] * nd * 1.0123, c[2] * nd], ROOF = wm(this.lin('#4c5057')), FRM = wm(this.lin('#30343a')), CER = wm(this.lin('#101215')), // the green channel carries a mark so the Hand pass darkens the well although it lies inside the gun's box
      RED = this.lin('#a8443c'), TUR = this.lin('#7f858e');
    const V = (lx, ly, lz) => (ax === 'x' ? [x + sg * lx, y + u * ly, z + sg * lz] : [x - sg * lz, y + u * ly, z + sg * lx]), o8 = (rr) => { const p = []; for (let q = 0; q < 8; q++) p.push([Math.cos(q * 0.7854 + 0.3927) * rr, Math.sin(q * 0.7854 + 0.3927) * rr]); return p; };
    const LB = (cx, cy, cz, a, b, c, col) => (ax === 'x' ? this.box(buf, x + sg * cx, y + u * cy, z + sg * cz, a, b, c, col) : this.box(buf, x - sg * cz, y + u * cy, z + sg * cx, c, b, a, col));
    const i8 = o8(r), e8 = o8(r + (lite ? 0.11 : 0.16) * s), h = 0.15 * s, dn = lite ? 0.4 * s : 0.02; // on a narrow roof the coaming's wall runs down into the hull as a collar, so it can never hang in the air
    for (let q = 0; q < 8; q++) { const n = (q + 1) % 8; this.quad(buf, V(i8[q][0], h, i8[q][1]), V(i8[n][0], h, i8[n][1]), V(e8[n][0], h, e8[n][1]), V(e8[q][0], h, e8[q][1]), this.shade(ROOF, 1.06));
      this.quad(buf, V(e8[q][0], -dn, e8[q][1]), V(e8[n][0], -dn, e8[n][1]), V(e8[n][0], h, e8[n][1]), V(e8[q][0], h, e8[q][1]), this.shade(FRM, 1.5)); this.quad(buf, V(i8[q][0], -0.02, i8[q][1]), V(i8[n][0], -0.02, i8[n][1]), V(i8[n][0], h, i8[n][1]), V(i8[q][0], h, i8[q][1]), FRM); }
    const f8 = o8(r - 0.005), c8 = o8(r - 0.09 * s); for (let q = 1; q < 7; q++) { this.tri(buf, V(f8[0][0], 0.012, f8[0][1]), V(f8[q][0], 0.012, f8[q][1]), V(f8[q + 1][0], 0.012, f8[q + 1][1]), CER); this.tri(buf, V(c8[0][0], 0.03 * s, c8[0][1]), V(c8[q][0], 0.03 * s, c8[q][1]), V(c8[q + 1][0], 0.03 * s, c8[q + 1][1]), this.shade(TUR, 0.7)); }
    if (lite) return; // a mount on a narrow roof keeps the coaming and roller ring only
    LB(r + 0.31 * s, 0.012, 0, 0.3 * s, 0.024, 2 * r, CER); LB(r + 0.49 * s, 0.02, 0, 0.05 * s, 0.04, 2 * r + 0.12 * s, RED);
    LB(-(r + 0.42 * s), 0.02, 0, 0.4 * s, 0.04, 0.62 * s, FRM); [-0.14, 0.14].forEach((d) => LB(-(r + 0.42 * s), 0.045, d * s, 0.3 * s, 0.02, 0.24 * s, this.shade(ROOF, 0.8))); }
  mountGun(buf, gbuf, kind, x, y, z, ax, sg, f, col, up, nopost, mz) {
    if (this._hand && !this._nowell && (kind === 'twin' || kind === 'triple' || kind === 'quad')) this.gunWell(buf, x, y, z, 10.4 * f, ax, sg, up || 1, true);
    const m = this.gunModel(kind, col, true, nopost), u = up || 1, q = mz ? -1 : 1, bb = [9e9, -9e9, 9e9, -9e9, 9e9, -9e9], s0 = buf.p.length;
    [[m.solid, buf], [m.glow, gbuf]].forEach((pr) => { if (!pr[1]) return; const p = pr[0].p, o = pr[1];
      for (let i = 0; i < p.length; i += 3) { const lx = p[i] * f, ly = p[i + 1] * f * u, lz = p[i + 2] * f * q;
        if (ax === 'x') o.p.push(x + sg * lx, y + ly, z + sg * lz); else o.p.push(x - sg * lz, y + ly, z + sg * lx); }
      for (let i = 0; i < pr[0].c.length; i++) o.c.push(pr[0].c[i]); });
    if (this._hand && this._gunSet) for (let i = s0; i + 8 < buf.p.length; i += 9) this._gunSet.add(Math.round((buf.p[i] + buf.p[i + 3] + buf.p[i + 6]) * 2000) + ',' + Math.round((buf.p[i + 1] + buf.p[i + 4] + buf.p[i + 7]) * 2000) + ',' + Math.round((buf.p[i + 2] + buf.p[i + 5] + buf.p[i + 8]) * 2000)); // the Hand pass keeps exactly these triangles light
    for (let i = s0; i < buf.p.length; i += 3) for (let a = 0; a < 3; a++) { bb[2 * a] = Math.min(bb[2 * a], buf.p[i + a]); bb[2 * a + 1] = Math.max(bb[2 * a + 1], buf.p[i + a]); }
    (this.mounts = this.mounts || []).push({ kind, bb });
  }
  wlaser(buf, gbuf, x, y, z, ax, sg, k, col) { this.mountGun(buf, gbuf, 'wlaser', x, y, z, ax, sg, 0.33 * k, col); }
  laser(buf, x, y, z, ax, sg, k, n, col, up) { this.mountGun(buf, null, 'laser', x, y, z, ax, sg, 0.33 * k, col, up); }
  buildGuns(coll) {
    const solid = { p: [], c: [] }, glow = { p: [], c: [] }, rnd = this.rng(303), HULL = this.lin(coll ? '#74777a' : '#7d838c'), DECK = this.lin(coll ? '#474a4e' : '#4b5058'), YEL = this.lin(coll ? '#cfd6d8' : '#c9a227'), MAN = this.lin('#d8d2c4');
    const B = (x, y, z, sx, sy, sz, c) => this.box(solid, x, y, z, sx, sy, sz, c);
    // a piece of deck under each mount: plates with seams, a hazard line round the swing circle, and a crewman for scale (1.8 m)
    const deck = (z, lx, lz, r) => { B(2, -0.5, z, lx, 0.6, lz, this.shade(DECK, 0.45)); const nx = Math.round(lx / 5), nz = Math.round(lz / 5), dx = lx / nx, dz = lz / nz;
      for (let i = 0; i < nx; i++) for (let j = 0; j < nz; j++) B(2 - lx / 2 + (i + 0.5) * dx, -0.16, z - lz / 2 + (j + 0.5) * dz, dx - 0.14, 0.12, dz - 0.14, this.shade(DECK, 0.85 + rnd() * 0.3));
      for (let i = 0; i < 40; i++) { const a = i / 40 * 6.2832; if (i % 2) B(Math.cos(a) * r, -0.08, z + Math.sin(a) * r, 0.5, 0.06, 0.5, YEL); }
      const mx = -lx / 2 + 4.5, mz = z + lz / 2 - 1.6; B(mx, 0.85, mz, 0.34, 1.0, 0.5, MAN); B(mx, 1.58, mz, 0.26, 0.28, 0.26, MAN); B(mx, 0.2, mz - 0.13, 0.3, 0.6, 0.2, this.shade(MAN, 0.6)); B(mx, 0.2, mz + 0.13, 0.3, 0.6, 0.2, this.shade(MAN, 0.6)); };
    // five mounts in a row at their true sizes: [kind, metres per model unit, where, deck length, deck width, swing circle]
    (coll ? [['cquad', 2.4, -104, 70, 40, 17], ['ctriple', 2.4, -56, 70, 40, 17], ['cheavy', 2.4, -8, 70, 40, 17], ['wcquad', 2.4, -104, 0, 0, 0, -72, 24], ['wctriple', 2.4, -56, 0, 0, 0, -72, 24], ['wcheavy', 2.4, -8, 0, 0, 0, -72, 24], ['wcpulse', 1.9, 34, 0, 0, 0, -72, 24], ['cpulse', 1.9, 34, 56, 28, 11.5], ['claser', 1, 60, 22, 12, 3.2], ['wclaser', 1, 60, 0, 0, 0, -72, 9]] : [['quad', 2.4, -104, 70, 40, 17], ['triple', 2.4, -56, 70, 40, 17], ['twin', 2.4, -8, 70, 40, 17], ['wquad', 2.4, -104, 0, 0, 0, -72, 24], ['wtriple', 2.4, -56, 0, 0, 0, -72, 24], ['wtwin', 2.4, -8, 0, 0, 0, -72, 24], ['wpulse', 2.4, 34, 0, 0, 0, -72, 24], ['pulse', 1.9, 34, 52, 28, 11.5], ['laser', 1, 60, 22, 12, 3.2], ['rotary', 1, 76, 22, 12, 3.4], ['wlaser', 1, 60, 0, 0, 0, -72, 9], ['wrotary', 1, 76, 0, 0, 0, -72, 9]]).forEach((q) => {
      const m = this.gunModel(q[0], HULL, false);
      [[m.solid, solid], [m.glow, glow]].forEach((pr) => { const p = pr[0].p; for (let i = 0; i < p.length; i += 3) pr[1].p.push(p[i] * q[1] + (q[6] || 0), p[i + 1] * q[1] + (q[7] || 0), p[i + 2] * q[1] + q[2]); for (let i = 0; i < pr[0].c.length; i++) pr[1].c.push(pr[0].c[i]); });
      if (q[3]) deck(q[2], q[3], q[4], q[5]); });
    { B(-78, 22, -22.5, 12, 56, 221, this.shade(DECK, 0.7)); for (let k = 0; k < 9; k++) B(-71.9, 22, -120.75 + k * 24.5, 0.2, 55, 24, this.shade(DECK, 0.85 + rnd() * 0.3)); } // a piece of hull wall for the wall mounts
    return { solid, glow };
  }

  // Hand craft: a row of lit ports reads as a string of windows. Each short row of three or more small lit boxes on one line becomes one slit band
  slits(b) { const P = b.p, C = b.c, boxes = [], keep = []; let i = 0;
    while (i < P.length) { let ok = i + 108 <= P.length, mn = [9e9, 9e9, 9e9], mx = [-9e9, -9e9, -9e9];
      if (ok) { for (let k = i; k < i + 108; k += 3) for (let a = 0; a < 3; a++) { mn[a] = Math.min(mn[a], P[k + a]); mx[a] = Math.max(mx[a], P[k + a]); }
        for (let k = i; k < i + 108 && ok; k += 3) for (let a = 0; a < 3; a++) { const v = P[k + a]; if (Math.abs(v - mn[a]) > 1e-6 && Math.abs(v - mx[a]) > 1e-6) { ok = false; break; } }
        if (ok && Math.max(mx[0] - mn[0], mx[1] - mn[1], mx[2] - mn[2]) > 0.2) ok = false; }
      if (ok) { boxes.push({ i, mn, mx, col: [C[i], C[i + 1], C[i + 2]] }); i += 108; } else { keep.push(i); i += 9; } }
    const used = new Set(), out = { p: [], c: [] }, r3 = (v) => Math.round(v * 500);
    [0, 2].forEach((ax) => { const o1 = 1, o2 = 2 - ax, g = {};
      boxes.forEach((q, n) => { if (used.has(n)) return; const key = [r3(q.mn[o1]), r3(q.mx[o1]), r3(q.mn[o2]), r3(q.mx[o2]), r3(q.mx[ax] - q.mn[ax])].join(','); (g[key] = g[key] || []).push(n); });
      Object.keys(g).forEach((k) => { const a = g[k].sort((u, v) => boxes[u].mn[ax] - boxes[v].mn[ax]); let run = [a[0]];
        const flush = () => { if (run.length >= 3) { const f = boxes[run[0]], l = boxes[run[run.length - 1]], len = l.mx[ax] - f.mn[ax]; if (len <= 3.2) { run.forEach((n) => used.add(n)); const c = [(f.mn[0] + l.mx[0]) / 2, (f.mn[1] + l.mx[1]) / 2, (f.mn[2] + l.mx[2]) / 2]; this.box(out, c[0], c[1], c[2], l.mx[0] - f.mn[0], l.mx[1] - f.mn[1], l.mx[2] - f.mn[2], f.col); } } };
        for (let n = 1; n < a.length; n++) { const w = boxes[a[n]].mx[ax] - boxes[a[n]].mn[ax]; if (boxes[a[n]].mn[ax] - boxes[run[run.length - 1]].mx[ax] < 2.5 * w + 0.02) run.push(a[n]); else { flush(); run = [a[n]]; } } flush(); }); });
    const np = [], nc = []; keep.forEach((k) => { for (let q = 0; q < 9; q++) { np.push(P[k + q]); nc.push(C[k + q]); } });
    boxes.forEach((q, n) => { if (used.has(n)) return; for (let k = q.i; k < q.i + 108; k++) { np.push(P[k]); nc.push(C[k]); } });
    b.p = np.concat(out.p); b.c = nc.concat(out.c); }
  mesh(buf, mat) {
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute(buf.p, 3));
    g.setAttribute('color', new THREE.Float32BufferAttribute(buf.c, 3));
    return new THREE.Mesh(g, mat);
  }

  rebuild() {
    if (!this.scene) return;
    if (this.ship) { this.scene.remove(this.ship); this.ship.traverse((o) => { if (o.geometry) o.geometry.dispose(); }); }
    const which = this.state.ship; let tris = 0;
    this.builtKey = this.state.ship + '|' + this.state.lift;
    this.ship = new THREE.Group(); this.mounts = [];
    this.rings = [];
    const put = (e, z) => { const g = new THREE.Group(); g.add(this.mesh(e.solid, this.matSolid), this.mesh(e.glow, this.matGlow)); if (e.mirror) { g.add(this.mesh(e.mirror, this.matMirror)); tris += e.mirror.p.length / 9; } g.position.z = z; this.ship.add(g); tris += (e.solid.p.length + e.glow.p.length) / 9;
      if (e.ring) { const rg = new THREE.Group(); rg.add(this.mesh(e.ring.solid, this.matSolid), this.mesh(e.ring.glow, this.matGlow)); rg.position.x = e.ring.x; g.add(rg); this.rings.push(rg); tris += (e.ring.solid.p.length + e.ring.glow.p.length) / 9; } };
    const all = which === 'both';
    // the Hand pass: machined plating, gun wells, small jets and a near-black trench while the hull is built; then every armour colour is halved. Guns, red and hazard yellow keep their value
    const H = (fn, D, nw, rv) => { D = D || 0.5; this._nowell = !!nw; this._rivet = !!rv; // rv = the old-yard hulls (Statute, Subpoena, Bond II) keep their riveted courses, dark
      this._gunSet = new Set(); this._hand = true; this._D = D; this._tk = 0.36; const e = fn(); this._hand = false; this._tk = 0;
      const gs = this._gunSet, dys = this.state.lift ? [0, 5, 3, 2, 1.5, 1.2, 1.6, 1.4, 1] : [0]; this._gunSet = null;
      [e.solid, e.ring && e.ring.solid].forEach((b) => { if (!b) return; const c = b.c, p = b.p;
        for (let i = 0; i < c.length; i += 9) { const mx = Math.max(c[i], c[i + 1], c[i + 2]), mn = Math.min(c[i], c[i + 1], c[i + 2]); if (mx > 1e-4 && (mx - mn) / mx > 0.4) continue;
          const kx = Math.round((p[i] + p[i + 3] + p[i + 6]) * 2000), sy = p[i + 1] + p[i + 4] + p[i + 7], kz = Math.round((p[i + 2] + p[i + 5] + p[i + 8]) * 2000);
          if (dys.some((d) => gs.has(kx + ',' + Math.round((sy - 3 * d) * 2000) + ',' + kz))) continue;
          for (let k = 0; k < 9; k++) c[i + k] *= D; } });
      [e.glow, e.ring && e.ring.glow].forEach((b) => { if (b) this.slits(b); });
      return e; };
    const lf = this.state.lift;
    if (all || which === 'edict') put(H(() => this.buildEdict(lf)), all ? -40.3 : 0);
    if (all || which === 'mandate2') put(this.buildMandate(lf, true), all ? -24 : 0);
    if (all || which === 'mandate') put(this.buildMandate(lf), all ? -15.4 : 0);
    if (all || which === 'warrant') put(H(() => this.buildWarrant(lf), 0.32), all ? -7.65 : 0);
    if (all || which === 'decree2') put(H(() => this.buildDecree(lf, true), 0.45), all ? -0.85 : 0);
    if (all || which === 'decree') put(H(() => this.buildDecree(lf), 0.47), all ? 5 : 0);
    if (all || which === 'statute') put(H(() => this.buildStatute(lf), 0.41, false, true), all ? 10.7 : 0);
    if (all || which === 'subpoena') put(H(() => this.buildStatute(lf, true), 0.39, false, true), all ? 18.45 : 0);
    if (all || which === 'injunction') put(H(() => this.buildInjunction(lf), 0.35, true), all ? 26 : 0);
    if (all || which === 'tender') put(H(() => this.buildTender(lf), 0.47), all ? 32.6 : 0);
    if (all || which === 'writ') put(H(() => this.buildWrit(lf), 0.25), all ? 38.4 : 0);
    if (all || which === 'indenture') put(H(() => this.buildIndenture(lf), 1.2), all ? 42.8 : 0);
    if (all || which === 'bond') put(H(() => this.buildBond(lf), 0.4), all ? 46.8 : 0);
    if (all || which === 'bond2') put(H(() => this.buildBond(lf, true), 0.39, false, true), all ? 51.2 : 0);
    if (which === 'sickle') put(this.buildSickle(), 0);
    if (which === 'gleaner') put(this.buildGleaner(), 0);
    if (which === 'thresher') put(this.buildThresher(), 0);
    if (which === 'winnower') put(this.buildWinnower(), 0); // drone scale, never in the line-up
    if (which === 'cguns') put(this.buildGuns(true), 0);
    if (which === 'guns') put(this.buildGuns(), 0); // detail scale, never in the line-up
    if (which === 'rake') put(this.buildRake(lf), 0); // the Collective's Rake
    if (which === 'mender') put(this.buildMender(lf), 0);
    if (which === 'hauler') put(this.buildHauler(lf), 0);
    if (which === 'grudge') put(this.buildStatute(lf, false, true), 0);
    if (which === 'jubilee') put(this.buildJubilee(lf), 0);
    if (which === 'barricade') put(this.buildBarricade(lf), 0);
    if (which === 'nest') put(this.buildNest(lf), 0);
    if (which === 'dodger') put(this.buildDodger(lf), 0);
    if (which === 'wasp') put(this.buildWasp(lf), 0);
    if (which === 'snare') put(this.buildSnare(lf), 0);
    if (which === 'mule') put(this.buildMule(lf), 0);
    if (which === 'barge') put(this.buildBarge(lf), 0);
    if (which === 'shiv') put(this.buildShiv(lf), 0);
    if (which === 'homeward') put(this.buildHomeward(lf), 0);
    if (which === 'breaker') put(this.buildBreaker(lf), 0);
    if (which === 'swift') put(this.buildSwift(lf), 0);
    if (which === 'ox') put(this.buildOx(lf), 0);
    if (which === 'fang') put(this.buildFang(lf), 0);
    if (which === 'ark') put(this.buildArk(lf), 0); // the Collective's Ark; the lift switch strips its war modules
    if (which === 'arkm') { put(this.buildArk(lf), -4.5); put(this.buildMandate(false), 5.5); }
    this.scene.add(this.ship);
    if (tris !== this.state.tris) this.setState({ tris });
    this.dirty = true;
  }

  componentDidMount() {
    const el = this.canvas || document.querySelector('canvas[data-edict]');
    if (!el || typeof THREE === 'undefined') return;
    this.canvas = el;
    const r = this.renderer = new THREE.WebGLRenderer({ canvas: el, antialias: true, preserveDrawingBuffer: true });
    r.outputEncoding = THREE.sRGBEncoding;
    r.setPixelRatio(Math.min(2, window.devicePixelRatio || 1));
    r.setClearColor(0x0b0d12, 1);
    this.scene = new THREE.Scene();
    this.camera = new THREE.PerspectiveCamera(26, 1, 1, 2000);
    this.scene.add(new THREE.HemisphereLight(0xaebfe0, 0x1a1c22, 0.5));
    const key = new THREE.DirectionalLight(0xffffff, 1.25); key.position.set(60, 120, 80); this.scene.add(key);
    const rim = new THREE.DirectionalLight(0x8fb4ff, 0.5); rim.position.set(-80, -30, -90); this.scene.add(rim);
    this.matSolid = new THREE.MeshStandardMaterial({ vertexColors: true, flatShading: true, roughness: 0.78, metalness: 0.15, side: THREE.DoubleSide });
    this.matGlow = new THREE.MeshBasicMaterial({ vertexColors: true, side: THREE.DoubleSide });
    // the Ark's mirror skin: a polished metal that reflects a painted sky (only this material sees it)
    this.matMirror = new THREE.MeshStandardMaterial({ vertexColors: true, flatShading: true, roughness: 0.3, metalness: 0.6, side: THREE.DoubleSide });
    try {
      const cv = document.createElement('canvas'); cv.width = 1024; cv.height = 512; const cx = cv.getContext('2d');
      const gr = cx.createLinearGradient(0, 0, 0, 512);
      [[0, '#6f86bd'], [0.28, '#9fb2dc'], [0.44, '#dbe4f5'], [0.497, '#ffffff'], [0.503, '#3d4358'], [0.7, '#2a2f3e'], [1, '#12151d']].forEach((q) => gr.addColorStop(q[0], q[1]));
      cx.fillStyle = gr; cx.fillRect(0, 0, 1024, 512);
      const er = this.rng(77); // clouds, hard-edged bars and a world with a sharp rim, so a flat mirror face shows a reflection that slides as the ship turns
      for (let k = 0; k < 70; k++) { const x = er() * 1024, y = er() * 512, w = 30 + er() * 140, h = 5 + er() * 22, lt = er() < 0.55; cx.fillStyle = lt ? 'rgba(255,252,246,' + (0.12 + er() * 0.3) + ')' : 'rgba(20,26,44,' + (0.12 + er() * 0.3) + ')'; cx.beginPath(); cx.ellipse(x, y, w, h, 0, 0, 6.2832); cx.fill(); if (x + w > 1024) { cx.beginPath(); cx.ellipse(x - 1024, y, w, h, 0, 0, 6.2832); cx.fill(); } }
      for (let k = 0; k < 26; k++) { const x = er() * 1024, w = 4 + er() * 26, y = 20 + er() * 440, h = 40 + er() * 160; cx.fillStyle = er() < 0.5 ? 'rgba(255,255,255,' + (0.1 + er() * 0.22) + ')' : 'rgba(14,18,32,' + (0.12 + er() * 0.25) + ')'; cx.fillRect(x, y, w, h); }
      [[720, 330, 62, '#31456e', '#8fb0e6'], [300, 400, 40, '#3b2f2a', '#d59a66']].forEach((q) => { const pg = cx.createRadialGradient(q[0] - q[2] * 0.4, q[1] - q[2] * 0.4, q[2] * 0.1, q[0], q[1], q[2]); pg.addColorStop(0, q[4]); pg.addColorStop(1, q[3]); cx.fillStyle = pg; cx.beginPath(); cx.arc(q[0], q[1], q[2], 0, 6.2832); cx.fill(); });
      [[180, 150, 110, 'rgba(255,248,230,1)'], [900, 120, 60, 'rgba(255,255,255,0.8)']].forEach((q) => { const rg = cx.createRadialGradient(q[0], q[1], 0, q[0], q[1], q[2]); rg.addColorStop(0, q[3]); rg.addColorStop(0.25, q[3]); rg.addColorStop(1, 'rgba(255,255,255,0)'); cx.fillStyle = rg; cx.fillRect(0, 0, 1024, 512); });
      const tex = new THREE.CanvasTexture(cv); tex.mapping = THREE.EquirectangularReflectionMapping; tex.encoding = THREE.sRGBEncoding;
      const pm = new THREE.PMREMGenerator(r); this.matMirror.envMap = pm.fromEquirectangular(tex).texture; pm.dispose(); tex.dispose();
      this.matMirror.metalness = 1; this.matMirror.roughness = 0.03; this.matMirror.envMapIntensity = 1.15;
    } catch (err) { /* no sky map: the blocks fall back to a pale brushed metal */ }
    // ---- THE DITHER-FIRST SHIP MATERIAL (the game kit's ship_dither.gdshader is this same code; change one, change both).
    // Every colour on a ship is the MID tone of its own four-tone ramp: shadow, half, mid, shine, the dark end pulled cold and the bright end warm (the pixel icons' rule).
    // The light on a face picks a place on the ramp; a fixed 8 by 8 pattern locked to the screen decides between the two nearest tones. So a face only ever mixes two tones of ONE colour:
    // no speckle of stray colours, and a dark hull keeps four readable tones. The ship is drawn one pixel per dot and blown up without smoothing.
    const SRGB = 'vec3 toLin(vec3 c){ return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c)); }\nvec3 toSrgb(vec3 c){ c = clamp(c, 0.0, 1.0); return mix(c * 12.92, 1.055 * pow(c, vec3(1.0 / 2.4)) - 0.055, step(0.0031308, c)); }\n';
    this.ditherMat = new THREE.ShaderMaterial({ vertexColors: true, side: THREE.DoubleSide,
      uniforms: { uKey: { value: new THREE.Vector3(60, 120, 80).normalize() }, uRim: { value: new THREE.Vector3(-80, -30, -90).normalize() }, uTone: { value: new THREE.Vector4(0.3, 0.62, 1.0, 1.38) }, uAmb: { value: 0.16 } },
      vertexShader: 'varying vec3 vCol; varying vec3 vW; void main(){ vCol = color; vec4 w = modelMatrix * vec4(position, 1.0); vW = w.xyz; gl_Position = projectionMatrix * viewMatrix * w; }',
      fragmentShader: 'uniform vec3 uKey, uRim; uniform vec4 uTone; uniform float uAmb; varying vec3 vCol; varying vec3 vW;\n' + SRGB +
        'float b2(vec2 a){ a = floor(a); return fract(a.x / 2.0 + a.y * a.y * 0.75); }\nfloat b4(vec2 a){ return b2(0.5 * a) * 0.25 + b2(a); }\nfloat b8(vec2 a){ return b4(0.5 * a) * 0.25 + b2(a); }\n' +
        'void main(){\n vec3 n = normalize(cross(dFdx(vW), dFdy(vW))); if (dot(n, cameraPosition - vW) < 0.0) n = -n;\n' +
        ' float t = uAmb + 0.14 * (0.5 + 0.5 * n.y) + 0.74 * max(dot(n, uKey), 0.0) + 0.2 * max(dot(n, uRim), 0.0);\n' +
        ' vec3 c = toSrgb(vCol);\n vec3 T0 = c * uTone.x * vec3(0.84, 0.93, 1.16), T1 = c * uTone.y * vec3(0.93, 0.97, 1.07), T2 = c * uTone.z, T3 = min(c * uTone.w * vec3(1.05, 1.02, 0.93) + 0.05, vec3(1.0));\n' +
        ' float p = clamp(t, 0.0, 0.999) * 3.0, i = floor(p); if (fract(p) > b8(gl_FragCoord.xy) + 1.0 / 128.0) i += 1.0;\n' +
        ' vec3 o = i < 0.5 ? T0 : (i < 1.5 ? T1 : (i < 2.5 ? T2 : T3));\n gl_FragColor = vec4(toLin(o), 1.0); }' });
    this.postScene = new THREE.Scene(); this.postCam = new THREE.OrthographicCamera(-1, 1, 1, -1, 0, 1);
    this.postMat = new THREE.ShaderMaterial({ depthTest: false, depthWrite: false, uniforms: { tD: { value: null }, uBg: { value: new THREE.Vector3(0x0b / 255, 0x0d / 255, 0x12 / 255) } },
      vertexShader: 'varying vec2 vUv; void main(){ vUv = uv; gl_Position = vec4(position.xy, 0.0, 1.0); }',
      fragmentShader: 'uniform sampler2D tD; uniform vec3 uBg; varying vec2 vUv;\n' + SRGB + 'void main(){ vec4 s = texture2D(tD, vUv); gl_FragColor = s.a < 0.5 ? vec4(uBg, 1.0) : vec4(toSrgb(s.rgb), 1.0); }' });
    this.postScene.add(new THREE.Mesh(new THREE.PlaneGeometry(2, 2), this.postMat));
    this.rebuild();
    let drag = null;
    el.addEventListener('pointerdown', (ev) => { drag = { x: ev.clientX, y: ev.clientY }; el.setPointerCapture(ev.pointerId); });
    el.addEventListener('pointermove', (ev) => { if (!drag) return; this.cam.theta -= (ev.clientX - drag.x) * 0.006; this.cam.phi = Math.min(3.0, Math.max(0.12, this.cam.phi - (ev.clientY - drag.y) * 0.006)); drag = { x: ev.clientX, y: ev.clientY }; this.dirty = true; });
    el.addEventListener('pointerup', () => { drag = null; });
    el.addEventListener('wheel', (ev) => { ev.preventDefault(); this.cam.r = Math.min(520, Math.max(6, this.cam.r * (1 + ev.deltaY * 0.001))); this.dirty = true; }, { passive: false });
    const loop = () => {
      this.raf = requestAnimationFrame(loop);
      const w = el.clientWidth, h = el.clientHeight;
      if (w && h && (w !== this.w || h !== this.h)) { this.w = w; this.h = h; r.setSize(w, h, false); this.camera.aspect = w / h; this.camera.updateProjectionMatrix(); this.dirty = true; }
      if (this.state.spin) { this.cam.theta += 0.004; this.dirty = true; }
      if (this.rings && this.rings.length) { this.rings.forEach((g) => { g.rotation.x += 0.0025; }); this.dirty = true; } // the Subpoena's ring turns slowly
      if (!this.dirty) return;
      this.dirty = false;
      const c = this.cam, s = Math.sin(c.phi);
      this.camera.position.set(c.r * s * Math.sin(c.theta), c.r * Math.cos(c.phi), c.r * s * Math.cos(c.theta));
      this.camera.up.set(0, 1, 0);
      this.camera.lookAt(0, 0, 0);
      const dot = this.state.dither | 0;
      // with the dither on every hull surface wears the dither material (the Ark's mirror too); the glowing parts keep their flat colour
      this.scene.traverse((o) => { if (!o.isMesh) return; if (o.userData.m0 === undefined) o.userData.m0 = o.material; const m0 = o.userData.m0, want = (dot && (m0 === this.matSolid || m0 === this.matMirror)) ? this.ditherMat : m0; if (o.material !== want) o.material = want; });
      if (!dot) { r.render(this.scene, this.camera); return; }
      const pr = r.getPixelRatio(), tw = Math.max(2, Math.round(w * pr / dot)), th = Math.max(2, Math.round(h * pr / dot));
      if (!this.rt || this.rt.width !== tw || this.rt.height !== th) { if (this.rt) this.rt.dispose(); this.rt = new THREE.WebGLRenderTarget(tw, th, { minFilter: THREE.NearestFilter, magFilter: THREE.NearestFilter, depthBuffer: true, encoding: THREE.sRGBEncoding }); }
      r.setRenderTarget(this.rt); r.setClearColor(0x000000, 0); r.clear(); r.render(this.scene, this.camera);
      r.setRenderTarget(null); r.setClearColor(0x0b0d12, 1); this.postMat.uniforms.tD.value = this.rt.texture; r.render(this.postScene, this.postCam);
    };
    loop();
  }

  componentDidUpdate() {
    // the canvas runtime passes no previous state, so remember what was last built
    const key = this.state.ship + '|' + this.state.lift;
    if (key !== this.builtKey) this.rebuild();
    if (this.matSolid && this.matSolid.wireframe !== this.state.wire) { this.matSolid.wireframe = this.state.wire; if (this.ditherMat) this.ditherMat.wireframe = this.state.wire; this.dirty = true; }
    if (this.lastDither !== this.state.dither) { this.lastDither = this.state.dither; this.dirty = true; }
  }

  componentWillUnmount() { cancelAnimationFrame(this.raf); if (this.renderer) this.renderer.dispose(); }

  setView(name, ship) {
    const v = { bow: [0.5, 1.25, 150], stern: [-2.3, 1.2, 175], side: [0, 1.5708, 165], top: [0.0001, 0.12, 175], front: [1.5708, 1.5708, 112], rear: [-1.5708, 1.5708, 118], under: [0.8, 2.1, 150] }[name];
    const k = { mandate2: 0.26, decree2: 0.19, indenture: 0.11, writ: 0.11, warrant: 0.2, statute: 0.2, decree: 0.18, mandate: 0.26, edict: 0.62, injunction: 0.15, subpoena: 0.24, tender: 0.17, bond: 0.15, bond2: 0.15, sickle: 0.17, gleaner: 0.17, thresher: 0.2, winnower: 0.26, rake: 0.17, mender: 0.14, hauler: 0.19, grudge: 0.2, jubilee: 0.2, barricade: 0.34, nest: 0.19, dodger: 0.12, wasp: 0.1, snare: 0.26, mule: 0.09, barge: 0.17, shiv: 0.25, homeward: 0.3, breaker: 0.17, swift: 0.13, ox: 0.15, fang: 0.13, ark: 0.3, arkm: 0.46, guns: 2.3, cguns: 2.3, both: 1.6 }[ship || this.state.ship];
    this.cam = { theta: v[0], phi: v[1], r: v[2] * k };
    this.dirty = true;
    this.setState(ship ? { view: name, ship } : { view: name });
  }

  renderVals() {
    const s = this.state;
    const on = 'background:#b8c2e0;color:#10141e;border-color:#b8c2e0', off = 'background:#182139;color:#b8c2e0;border-color:#54638a';
    const views = [['bow', 'Bow 3/4'], ['stern', 'Stern 3/4'], ['side', 'Side'], ['top', 'Top'], ['front', 'Front'], ['rear', 'Rear'], ['under', 'Under']]
      .map((v) => ({ id: v[0], label: v[1], style: s.view === v[0] ? on : off, pick: () => this.setView(v[0]) }));
    const ships = [['edict', 'Edict'], ['mandate', 'Mandate'], ['mandate2', 'Mandate II'], ['decree', 'Decree'], ['decree2', 'Decree II'], ['statute', 'Statute'], ['warrant', 'Warrant'], ['writ', 'Writ'], ['subpoena', 'Subpoena'], ['injunction', 'Injunction'], ['tender', 'Tender'], ['indenture', 'Indenture'], ['bond', 'Bond'], ['bond2', 'Bond II'], ['gleaner', 'Gleaner'], ['sickle', 'Sickle'], ['thresher', 'Thresher'], ['winnower', 'Winnower'], ['both', 'All fourteen, true scale'], ['guns', 'Hand guns'], ['cguns', 'Collective guns'], ['rake', 'Rake (Collective)'], ['mender', 'Mender (Collective)'], ['hauler', 'Hauler (Collective)'], ['grudge', 'Grudge (Collective)'], ['jubilee', 'Jubilee (Collective)'], ['barricade', 'Barricade (Collective)'], ['nest', 'Nest (Collective)'], ['dodger', 'Dodger (Collective)'], ['wasp', 'Wasp (Collective)'], ['snare', 'Snare (Collective)'], ['mule', 'Mule (Collective)'], ['barge', 'Barge (Collective)'], ['shiv', 'Shiv (Collective)'], ['homeward', 'Homeward (Collective)'], ['breaker', 'Breaker (Collective fighter)'], ['swift', 'Swift (Collective fighter)'], ['ox', 'Ox (Collective fighter)'], ['fang', 'Fang (Collective fighter)'], ['ark', 'Ark (Collective)'], ['arkm', 'Ark beside the Mandate']]
      .map((v) => ({ id: v[0], full: v[1], label: v[1].replace(/ \(Collective( fighter)?\)/, ''), style: s.ship === v[0] ? on : off, pick: () => { this.setState({ menu: false }); this.setView(s.view, v[0]); } }));
    // one control line: the ship list lives in a menu that opens above the bar, grouped by side
    const LINE = { both: 1, guns: 1, cguns: 1, arkm: 1 }, grp = (sh) => (LINE[sh.id] ? 'line' : / fighter\)/.test(sh.full) ? 'fight' : /\(Collective\)/.test(sh.full) ? 'coll' : 'hand');
    const cur = ships.find((sh) => sh.id === s.ship);
    return {
      shipsHand: ships.filter((sh) => grp(sh) === 'hand'), shipsColl: ships.filter((sh) => grp(sh) === 'coll'), shipsFight: ships.filter((sh) => grp(sh) === 'fight'), shipsLine: ships.filter((sh) => grp(sh) === 'line'),
      shipLabel: (cur ? cur.full : 'Ship') + (s.menu ? '  ▴' : '  ▾'), menuStyle: s.menu ? 'display:flex' : 'display:none', menuBtnStyle: s.menu ? on : off, toggleMenu: () => this.setState({ menu: !s.menu }),
      setCanvas: this.setCanvas, views, tris: s.tris ? s.tris.toLocaleString('en-US') : '…',
      spinStyle: s.spin ? on : off, liftStyle: s.lift ? on : off, wireStyle: s.wire ? on : off, ditherStyle: s.dither ? on : off, ditherLabel: s.dither ? 'Dither ' + s.dither + ' px' : 'Dither off', toggleDither: () => this.setState({ dither: ({ 2: 3, 3: 4, 4: 0, 0: 2 })[s.dither | 0] }),
      ships, isEdict: s.ship === 'edict', isMandate: s.ship === 'mandate', isDecree: s.ship === 'decree', isStatute: s.ship === 'statute', isWarrant: s.ship === 'warrant', isWrit: s.ship === 'writ', isIndenture: s.ship === 'indenture', isInjunction: s.ship === 'injunction', isSubpoena: s.ship === 'subpoena', isTender: s.ship === 'tender', isBond: s.ship === 'bond', isBond2: s.ship === 'bond2', isSickle: s.ship === 'sickle', isGleaner: s.ship === 'gleaner', isThresher: s.ship === 'thresher', isWinnower: s.ship === 'winnower', isGuns: s.ship === 'guns', isCGuns: s.ship === 'cguns', isArk: s.ship === 'ark' || s.ship === 'arkm', liftLabel: s.ship === 'ark' || s.ship === 'arkm' ? (s.lift ? 'City fit (war modules off)' : 'Strip the war modules') : 'Lift the carapace', isMandate2: s.ship === 'mandate2', isDecree2: s.ship === 'decree2', isBoth: s.ship === 'both',
      toggleSpin: () => this.setState({ spin: !s.spin }), toggleLift: () => this.setState({ lift: !s.lift }),
      toggleWire: () => this.setState({ wire: !s.wire }),
    };
  }
}
