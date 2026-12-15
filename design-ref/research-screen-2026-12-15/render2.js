// node render2.js <dir> <tag>: renders check-<tag>.html at 2x -> check-<tag>.png; writes layout2.json (overflow + where the picker goes)
const { chromium } = require('playwright'); const fs = require('fs'); const [dir, tag] = process.argv.slice(2);
(async () => {
  const b = await chromium.launch(); const p = await b.newPage({ viewport: { width: 1440, height: 860 }, deviceScaleFactor: 2 });
  await p.goto('file://' + dir + '/check-' + tag + '.html'); await p.evaluate(() => document.fonts.ready);
  const info = await p.evaluate(() => {
    const board = document.body.firstElementChild, br = board.getBoundingClientRect();
    const s = document.querySelector('[data-name="branch Commandos"] [data-name="slot empty"]').getBoundingClientRect();
    const out = { picker: [Math.round(s.left - br.left), Math.round(s.bottom - br.top + 4)], overflow: [] };
    for (const e of document.querySelectorAll('[data-name]')) { const r = e.getBoundingClientRect(); if (r.right > br.right + 0.5 || r.bottom > br.bottom + 0.5) out.overflow.push(e.dataset.name + ' ' + Math.round(r.right) + ',' + Math.round(r.bottom)); }
    for (const e of document.querySelectorAll('div')) if (e.scrollWidth > e.clientWidth + 1 && e.style.whiteSpace === 'nowrap') out.overflow.push('text ' + e.textContent.slice(0, 40));
    const box = n => { const e = document.querySelector('[data-name="' + n + '"]'); const r = e.getBoundingClientRect(); return [Math.round(r.left), Math.round(r.top), Math.round(r.right), Math.round(r.bottom)]; };
    out.boxes = { facs: box('track Facilities'), ships: box('track Ships'), troops: box('track Troops'), detail: box('selected tech'), roster: box('researchers') };
    return out; });
  await p.screenshot({ path: dir + '/check-' + tag + '.png' });
  if (tag === 'v2') fs.writeFileSync(dir + '/layout2.json', JSON.stringify(info, null, 1)); console.log(JSON.stringify(info)); await b.close();
})();
