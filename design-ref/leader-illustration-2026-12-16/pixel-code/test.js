const fs=require('fs'); eval(fs.readFileSync('art.js','utf8').replace('const ART','global.ART')); const {pixelPaths}=require('./draw.js');
const out={};
for (const g of ['leader','setting']) for (const [k,pic] of Object.entries(ART[g])) {
  const grid=Array.from({length:72},()=>Array(120).fill(null));
  for (const {fill,d} of pixelPaths(pic)) for (const m of d.matchAll(/M(\d+) (\d+)h(\d+)/g)) for (let i=0;i<+m[3];i++) grid[+m[2]][+m[1]+i]=fill;
  out[g+'/'+k]=grid;
}
fs.writeFileSync('grids.json',JSON.stringify(out));
