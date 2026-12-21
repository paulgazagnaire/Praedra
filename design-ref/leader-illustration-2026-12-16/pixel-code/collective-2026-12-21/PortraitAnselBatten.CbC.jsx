// Ansel Batten's portrait (Lore Master's new painting, Paul approved 2026-12-21; replaces his grey-coat art): drawn in code only, no images.
// Same pixel data as the game (godot/art/leaders/leader-pictures.json, key AnselBatten): palette + run-length rows, 120 x 72. CardLeader draws it.
const PIC = {pal: ['#2D251F','#241A14','#482C20','#110905','#1E120C','#3C2418','#4E3020','#2C1A12','#603C28','#744A32','#8A5A3E','#A06C4C','#B8845E','#C89A74','#B27C72','#96625A','#A87268','#5A3428','#3E2219','#766454','#4D3F36','#695040','#D0AA7F','#C69671','#AB8D69','#F0CFA4','#A47759','#965E44','#6E412E'],
  rows: "_120/_120/_55a2babac_58/_52abab2db4a2c_55/_50e16f_53/_48ge5he5he6h_52/_47fe5he2h2ehehehe5g_50/_46fe3he3hf2h3f3h4ehe_50/_45ge5heh2fhfh2fh5ehe3_49/_45e5h2f2g4igig2hfhfh2eh2_48/_44e4hf2gij5k2j3gf2hfh2e2_48/_44ehf2g2i2j2kjl3k4igf3h3eg_47/_43hf3g3ij2k2lmnmlk3jogpfh2e2h_47/_43hgfg4j2k3mn3l2k2p2g2ph3eh_47/_43f4g2i2j2kjln4mp3q4f2h2e_47/_43f2hg2i3jk3lm2n2lkoq2r3qf2h2_47/_42fgh2fg2i2j2k3lm2nlkq2rs3q2h2eg_46/_42f3hfg3ijk2l2m3l2kq2s4rqfh2f_46/_42f2hfgi4jk3l5kpq2rs3q2h2ef_46/_43f3ijkj3lkl2m3nmkpq2r3qpfh2f_46/_43f3ijkj4l3k2jklk2pq4pgf2eg_46/_43fgfi2jijg3fh3ig3jpjpjopf2h2g_46/_42he4fg2ife5fiji2gjpo3f3o2pi_45/_42he5h2gfhehef2i2g4kijg3o2ig2_45/_42ite5hgjgfehgh2ehf2j3ipfip2o2g_45/_43uh2e3hjmkjgfi2gi2klk2pkpi3fpoi_45/_43fgiehefjmk3fhfgikm2plpkop2ogfop_45/_43fif2h2glnl2mjijkln2oplp2igpo2p2j_45/_43f5hilml2m2kijlmo3poig2ipopoj_45/_43fgfg2fjm2l2m2lk3l2mpjog2i2pop2_46/_43g6kl2kl2ml2klkpkigpfpgip3k_46/_43tfgigikm2l3kl2kjkojgphp2ipo2j_47/_43kvfg2ikl3mk2jlk2igp2f2popfpi_48/_44tg3fgjgh2ilml2j2gfpfgigih2_49/_44jtfheh2fi2jm3lkjghpgipigh2_49/_45tgf2hgil3m3lkjifpjijig3_49/_45ivfhgkilk2l3k2ig2po2i2fpgj2_47/_46tg2ikjklmlk3j2gpigoig2pghf2ij_44/_46t2fh2gf3i3j2ipi3pg2pofhf2hfj_43/_46tahe3fgjg2fij3i4ghopgefh2ej_43/_47fhgj3l3kji2gi3f2epjpgeh2ehpk_42/_47g5i4ji2gipigfehp2jgeh3ok2_42/_47jfhe4hg3fg2igfe2gopjge2h2ojk_42/_46iefhe2h2f2g4if2ehfjoki2he2ok3_42/_45fe2huhgikl2kjigfhe2fgjo2pigeop2k2_42/_43ufehe2tf2gij3igfe3hi2op2oigpwjxyjv_41/_42vfh2e3bh3f2gf2he3hgpo2j2ogfzjywj2A_41/_41tgf2h2e5he6dhfgipopj2g2owjzAiAxt_40/_40ytg2h2e7he5hfp2j2opjigiztwzioxkyt_39/_39wjAyigfhe7he3hfgi3poj2igAwtzwizwxiva_38/_39zxyxytgh4e5hehfg2pgpo2i2gAjyjzjAzwyudau3_35/_39azw2zjgfhfhe2de5fgiogoipjgjyxtAyjz2yAau3cf2_34/_40bw2yi2f2h2ed2e5hg2io2i4wx2pyjwzwyuv3ucu2cu2_31/_41vwywti2fe2d2e5fg3ogifgAw3ty2xwzuavtvu8_30/_42izxzwjghed2e4h2fg2og3jyzyxtxtAztauvt2uvuau2cu3_28/_40uadtw2zwihed2e2h2ehfgp2g2jkyzxwyuvzvbauvtv2tu6cu3_26/_38u2ad2hAz2wjhede3fh2ehfopgikx2zxyjpy2cdut3vtvuv5u2cu3_24/_36u2cabdedhAzwjhe3hefif2hpfi2AyBx2yjtz2At2ut2uvt4u2vt2u7_22/_34vucd2b2dbehfwkjgeheh2gkigfg2ftAzwky2txzxtypwuvt5v2t4vu6v2_20/_32vu2abd5eh2eAjxih2gfiglkig2fitAwzwyA2z2vAz2yAa2u4vt4v4u5c2_19/_31u2abdb2d3behe2gz2xh2afg2ig3pi2jAxwzwtw2jtw2z2ty2davt7yt2vcvabu3_18/_30vcba2babd3eh3ehyz2gfa2u3afuyij2wyzwy2zAvxwz3y2wyauyt5yw2yaAuvtu2tu_17/_29uauaba3babeh3ehehwzyhvu2vadvxwvAxzyxzwx2vywzwzxyzwpwvut4w2y2tyt3uabav_17/_29ububdba2uf3hfh2ehefz2fgivcbAwywtw3yAwxwyAw5Bz3xA2tbuty3t4vyvua3u2_16/_28uabcbdbavtfgf4e2h2egzgfifbAwAwxAxy2xwxAw2yzwxw2yz2ywyAjtut5vyazyua2ucau_16/_28cb2a2tuatvg2ifg2hefhe2xifcaywxkwxy3wxw2xywyzwxwywz2y3zyjytutyayuywt2u3a2v_16/_27ucdbutyc2vugitfiAh2g2e2fxhgAw2yAw2A2yw3x3wywyw2yz2wxywAyzAyatu2vuzwu5a2u_16/_27uad2vtyvuvuvitgtwgfjwfehygjxwxyzyxytyw3xy2wx2w5zxyx2tyz2Ata2tdwzt2uva4u2_15/_27ubdbuAwvutci2tgtwtfjwyfeijyw2t2zA2xtxwxw3yw3z2wxwzxywAkwz3va4ytuvtvu2a2u2_15/_27ud2u2twu2AcvitgBw2gjxwg2Ay2w2k2z2yxy2xywxwAwxw4xzwxywkyzwxztcvdtvau2tvu2a3u_15/_26uadcuctwvuyvg2viAw2ijwtiAy2w2xwtz2y2Ayxwy2wAw4x2wzxywxBwzt2zAwvdtubvt3ua4u2_14/_26udu3atxCvxvifgiAxwvtyijAywxA2zwA2w2yjyw2xwAw9yzyAz2BjzAzcwtadu2t2uauabau_14"};

export default function PortraitAnselBatten() {
  const byColour = {};
  const rows = PIC.rows.split('/');
  for (let y = 0; y < rows.length; y++) {
    const re = /([A-Za-z_])(\d*)/g; let m, x = 0;
    while ((m = re.exec(rows[y]))) {
      const n = m[2] ? parseInt(m[2], 10) : 1;
      if (m[1] !== '_') {
        const c = PIC.pal['abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ'.indexOf(m[1])];
        (byColour[c] = byColour[c] || []).push(`M${x} ${y}h${n}v1h-${n}z`);
      }
      x += n;
    }
  }
  return (
    <svg layer-name="Portrait" viewBox="0 0 120 72" width="120" height="72" preserveAspectRatio="none" shapeRendering="crispEdges" style={{ display: 'block', width: '100%', height: '100%' }}>
      {Object.entries(byColour).map(([fill, d]) => <path key={fill} fill={fill} d={d.join('')} />)}
    </svg>
  );
}
