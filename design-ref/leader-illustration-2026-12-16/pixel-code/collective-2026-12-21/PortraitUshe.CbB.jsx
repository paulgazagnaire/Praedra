// Ushe's portrait (Lore Master's painting, Paul approved 2026-12-21; single name, Ilmar shipwright): drawn in code only, no images.
// Same pixel data as the game (godot/art/leaders/leader-pictures.json, key Ushe): palette + run-length rows, 120 x 72. CardLeader draws it.
const PIC = {pal: ['#4A4E55','#363940','#25272C','#60656C','#7A8086','#15161A','#979CA1','#B8BCBF','#3A3E35','#2A2D27','#D6D9DA','#050506','#62503C','#47382A','#2E241B','#1C1E1A','#7E6A52','#4C5045','#7A2420','#5E1A16','#62665A','#7A7E70'],
  rows: "_120/_120/_55ab4a_59/_52ab11_56/_50b12c2b2_54/_49b7a4bc5b_53/_48b7a5b2c5ba_51/_46ab5a7b3c6b2_50/_45ab5a8b2c9b_49/_45b4a10b2c9ba_48/_44b5a4da5b2c10b_48/_43ab4a3d6a3b3c9_48/_43b5a3d4ed2a2b4c8b_47/_43b5a2d2e5d2a3b2c5fc2b_47/_43b5a2de2g3e2da4bc4f3cb_47/_42ab4a2d2eghg2e2d3a3bc3f3cb_47/_42b4a3deg2hg2e2d4a2bcf5c2a_46/_42b4a3deg5ed2ada3bcf6ca_46/_42b3a4degege3da5b2cf5c2a_46/_42b4a3de6d2a2dab2c3f4c2b_46/_42b4a3d8a5bc3f5c2b_46/_42b4a4d7a5bc4f4c2b_46/_42b4a3d7a6b2c3f4c2a_46/_42b4a3d6a4ba2b3c2f3c2ba_46/_39ia2b5a2d6a2da4b3c2f4cba_a2_43/_39jba4ba3d6ad4a3b2c2f2c2b4cba_42/_39ib2ad8e2d8a2b3c3b4c4a_42/_40b3e2g2e2dededad3ed2aba2ba4babf3c_43/_40b2fe2h4khge3de2ged2e6a2bacf2cf_43/_40abceg6h3g2dgeh2g4ed3a4bf2cb_43/_41bce2da5d4aedgd3abc2fb3a2bf2c_44/_41abe2acf6c2deabcf8cba2bf2c_44/_41badedabl3f2cfdedf4l3f3cba2cf2b_44/_42bdg2e2ab2c3bekgf2c8b2a2f3_45/_42b2ehg2eab2adehkhcfca3b3ca2b2fcb_45/_43beh2g3ed2g2hkhab2ad3abd2abc3_46/_43baeghgedehg2hkgb3d3adegdcfcfa_46/_44b2de3g3e2dgbc3ad5bcfc_49/_45cb4aeda3dcf3cb5cf2c_49/_45cfcbad2acbadc2f2cb3c2f2c2f3a_45/_45cf3ba2fabadbc2f2cbf5c2f4cfc_42/_43b2c3fbacbdadeac3fcbf6cf5c2b_41/_42c6b3cea2dgac2f3cf5cf9a_40/_40mn2o2fc2b3aedbadbf4cfcf7p2o2p2on_40/_39non2opfcbcbcd4bcf4c3f8p4o5_39/_35n2o3mnop2bcb4a2d3cf5c2f8p4o3po4n_35/_34no3nmn2opocfbabab2a2dcbf5cfcf6pop2o3p2o2p2o_34/_33n4m3n2opnf2cab2fc3ba2cf6c2f5pop2o4po2p2o4_31/_33n2o2nmnonopnf2cb2cba2d2a2bcf5cf6o2p2o14_30/_30n2o3nqm3no3nf2cbc2b3abc5fcfcfcf5o2p2o8po5n_29/_28n4o3mn2ono2ponf2c3b2cbc3f8cf6o2po16_29/_28nono3n2on2o3pjrf2c3ba2b2adabcf3c2f7p4on2ono10_29/_27nm3no2no2mno3pi2f2c2bc2ad4ab2cbc2f8p4o15_29/_26n3onon3onm2op2ojif3cb2cba3b3c4f7cfp4o9po6_28/_26nonmo3no2mnop3oijf3cb3fbcbc2fcfcf10p4opo4po2p2o6n_26/_26nomn2pmno2m2op2onirf3cb2acf16cf2p5on2opono2pn2o2p2o3_24/_24n4mnopn2o2no2ponimif4bcb2cf15bf2p5ono2ponop2n2o2p2o4n_22/_22n5mnopnqonsnsno2irnif3cb2cbc2f13cbf2p3opon2opono2pn2op2o4joji_20/_20n3mnmnm2opn3tsno4m3jcf3b2cb3fcf11cbf2p3o2n3o6pn2op2onj6pr_18/_19imn3r2mn2opn3snsno3nm2ic2f2b2c2abfcf10ba2f2p3os2n3opno3nmnopoi4jij3i_17/_17i3n3r3nmoponos2to4ponmic3fcbacacf6cf4ca2f3p2o3so5no2nqn2o3i4njij2pj_16/_16i2rin2r4nmnopn2ono7m2rb2c2fba3bfc5bf4baf4p3os2n3o5mn2o4iri2ni3j2pj_15/_15iji3nmrunmqmno2mn2on2o4nm2ur2j2piruvrp2iririp3i3p6o2nsono6m4o2pji3nj2i2j2p2i_13/_14i3r3mr3mn4o2n2o2mnop3nmiur2jij2uvur2pjr2u2rir2ip5jpon2o5pon4ono2p2i2rnijrijpip2i_12/_13i3jriurmrmonm3nonmo2m2op2onmnr2i3jpivuiuj2iurur5p3ji2po3mo7no3po2p2irn2ji3j2pjp2_12/_12ir2ir3urmurn3ono2mnonqo2ponrur3ir2j2pi2ru6irur3jp2irijno2m2o8n2o3p2r2m2i2rj4ijpj_11/_12irir4u4rono5nmo2nmopomr5ir2ijpjri2r3ij2r5ip2irj2n2oqonp2nmopomnop3oirmrjirjipirp3_11/_11irur3iu3murjpnmnpomno2mnopom2uruiriurjp2ji2r3j2rur5p2r2i2mn3mopon3pn2op3onr2mrijrjiji2jp2j_10/_11i2urur2u2mu2rnom2npon3ts2no2nmrmir3urijpjir3ijrur3uiujpirjrn5o3nmopn2op2onmrmnrji2rjrjpjp3_10/_10riru3r2u2qmurum2n2pon2os2o4nm3r4ur2jp2i5rur3ur4pi2jrns3ono2no3m2op2omr2n2i2jr2iripjp3j_9/_10i2rur3u2rmqr4nqoponons3no2pm2nur5i2p2ji4u2rir6p2ijros2no5no2mo2p2nr3norj2rir2jp2jp3_9/_9ri2r3iu3imu2nrm2n2p2n3s2nso2pm3ur6i2p2ji2u3r3i2r3jpji2ns2tn2o6m2op2ir3oprj2uiurjpj2p3i_8"};

export default function PortraitUshe() {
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
