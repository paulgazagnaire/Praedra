// Turn one picture into one SVG path per colour (each run = a 1 px high rectangle). Nearest-neighbour by nature.
function pixelPaths(pic) {
  const byColour = {};
  const rows = pic.rows.split('/');
  for (let y = 0; y < rows.length; y++) {
    const re = /([A-Za-z_])(\d*)/g; let m, x = 0;
    while ((m = re.exec(rows[y]))) {
      const n = m[2] ? parseInt(m[2], 10) : 1;
      if (m[1] !== '_') {
        const i = 'abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ'.indexOf(m[1]);
        const c = pic.pal[i];
        (byColour[c] = byColour[c] || []).push(`M${x} ${y}h${n}v1h-${n}z`);
      }
      x += n;
    }
  }
  return Object.entries(byColour).map(([fill, d]) => ({ fill, d: d.join('') }));
}
if (typeof module !== 'undefined') module.exports = { pixelPaths };
