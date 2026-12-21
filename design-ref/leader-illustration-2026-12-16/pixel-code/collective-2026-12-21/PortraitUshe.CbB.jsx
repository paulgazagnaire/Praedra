// Ushe's portrait (Lore Master's painting, Paul approved 2026-12-21; single name, Ilmar shipwright): drawn in code only, no images.
// Same pixel data as the game (godot/art/leaders/leader-pictures.json, key Ushe): palette + run-length rows, 120 x 72. CardLeader draws it.
const PIC = {pal: ['#363940','#25272C','#4A4E55','#60656C','#15161A','#7A8086','#979CA1','#B8BCBF','#3A3E35','#2A2D27','#D6D9DA','#050506','#62503C','#47382A','#2E241B','#1C1E1A','#7E6A52','#4C5045','#7A2420','#5E1A16','#62665A','#7A7E70'],
  rows: "_120/_120/_55a3ba2_59/_52a12_56/_50a10b5a_54/_49baba4c4ab6_53/_48baba4c4a3b6a_51/_46a6c6dca3bab4a_50/_45a6c6dca2b4ab5_49/_45a4c10a2b10c_48/_44aca3c4dc4a2b5ab6_48/_43a5c3d7c3ab2a3eb4_48/_43a4c4d4fd2c2a4b4eb4_47/_43a3c2a2d2f2gf2d2c4abeb3eb3_47/_43a2ca3cdfg4f2dc5b2ebe2b3_47/_42a6cd2fgh2gf2dcd3cb5eb3_47/_42a3cac2d2g2h2gf2d2cd2cbe2be3bec_46/_42a3c4dfg3hgfd2cd2c2ae2be2beba_46/_42bcbc2acdfgf2gf2dc4a3bebe4ba_46/_42babadad2gf6dc2d2ababebe3b3_46/_42babadacd6fdc2dcab2e3be3b3_46/_42a2badc3d7c5ab4e4b3_46/_42baba2dcd2fd4c3a2ca2babe4b3_46/_42ba3c2dcd3cdc4a2ca2babe3bea2_46/_39idcba3c3f3d3cd3c4a2b2e2bebac_b2_43/_39jbdc2a2cacd6c2d2c2a4b2e3bacb3ec_42/_39ieacfc3adfdf2d5fd3a2b3e2a4b2e2c_42/_40a3f2g2f2dfdfdcd3fd2cac2ac4acae3b_43/_40a2ef2h4khgf3df2gfd2f6c2acbe2be_43/_40cabfg6h3g2dgfh2g4fd3c4ae2ba_43/_41abf2dc5d4cfdgd3cab2ea3c2ae2b_44/_41caf2cbe6b2dfcabe8bac2ae2b_44/_41acdfdcal3e2bedfde4l3e3bac2be2a_44/_42adg2f2ca2b3afkge2b8a2c2e3_45/_42a2fhg2fca2cdfhkhbebc3a3bc2a2eba_45/_43afh2g3fd2g2hkhca2cd3cad2cab3_46/_43acfghgfdfhg2hkga3d3cdfgdbebec_46/_44a2df3g3f2dgab3cd5abeb_49/_45ba4cfdc3dbe3ba5be2b_49/_45bebacd2cbacdb2e2ba3b2e2b2e3c_45/_45be3ac2ecacdab2e2bae5b2e4beb_42/_43a2b3eacbadcdfcb3ebae6be5b2a_41/_42b6a3bfc2dgcb2e3be5be9c_40/_40mn2o2eb2a3cfdacdae4bebe7p2o2p2on_40/_39non2opebababd4abe4b3e8p4o5_39/_35n2o3mnop2aba4c2d3be5b2e8p4o3po4n_35/_34no3nmn2opobeacaca2c2dbae5bebe6pop2o3p2o2p2o_34/_33n4m3n2opne2bca2eb3ac2be6b2e5pop2o4po2p2o4_31/_33n2o2nmnonopne2ba2bac2d2c2abe5be6o2p2o14_30/_30n2o3nqm3no3ne2bab2a3cab5ebebebe5o2p2o8po5n_29/_28n4o3mn2ono2pone2b3a2bab3e8be6o2po16_29/_28nono3n2on2o3pjre2b3ac2a2cdcabe3b2e7p4on2ono10_29/_27nm3no2no2mno3pi2e2b2ab2cd4ca2bab2e8p4o15_29/_26n3onon3onm2op2ojie3ba2bac3a3b4e7bep4o9po6_28/_26nonmo3no2mnop3oije3ba3eabab2ebebe10p4opo4po2p2o6n_26/_26nomn2pmno2m2op2onire3ba2cbe16be2p5on2opono2pn2o2p2o3_24/_24n4mnopn2o2no2ponimie4aba2be15ae2p5ono2ponop2n2o2p2o4n_22/_22n5mnopnqonsnsno2irnie3ba2bab2e13bae2p3opon2opono2pn2op2o4joji_20/_20n3mnmnm2opn3tsno4m3jbe3a2ba3ebe11bae2p3o2n3o6pn2op2onj6pr_18/_19imn3r2mn2opn3snsno3nm2ib2e2a2b2caebe10ac2e2p3os2n3opno3nmnopoi4jij3i_17/_17i3n3r3nmoponos2to4ponmib3ebacbcbe6be4bc2e3p2o3so5no2nqn2o3i4njij2pj_16/_16i2rin2r4nmnopn2ono7m2ra2b2eac3aeb5ae4ace4p3os2n3o5mn2o4iri2ni3j2pj_15/_15iji3nmrunmqmno2mn2on2o4nm2ur2j2piruvrp2iririp3i3p6o2nsono6m4o2pji3nj2i2j2p2i_13/_14i3r3mr3mn4o2n2o2mnop3nmiur2jij2uvur2pjr2u2rir2ip5jpon2o5pon4ono2p2i2rnijrijpip2i_12/_13i3jriurmrmonm3nonmo2m2op2onmnr2i3jpivuiuj2iurur5p3ji2po3mo7no3po2p2irn2ji3j2pjp2_12/_12ir2ir3urmurn3ono2mnonqo2ponrur3ir2j2pi2ru6irur3jp2irijno2m2o8n2o3p2r2m2i2rj4ijpj_11/_12irir4u4rono5nmo2nmopomr5ir2ijpjri2r3ij2r5ip2irj2n2oqonp2nmopomnop3oirmrjirjipirp3_11/_11irur3iu3murjpnmnpomno2mnopom2uruiriurjp2ji2r3j2rur5p2r2i2mn3mopon3pn2op3onr2mrijrjiji2jp2j_10/_11i2urur2u2mu2rnom2npon3ts2no2nmrmir3urijpjir3ijrur3uiujpirjrn5o3nmopn2op2onmrmnrji2rjrjpjp3_10/_10riru3r2u2qmurum2n2pon2os2o4nm3r4ur2jp2i5rur3ur4pi2jrns3ono2no3m2op2omr2n2i2jr2iripjp3j_9/_10i2rur3u2rmqr4nqoponons3no2pm2nur5i2p2ji4u2rir6p2ijros2no5no2mo2p2nr3norj2rir2jp2jp3_9/_9ri2r3iu3imu2nrm2n2p2n3s2nso2pm3ur6i2p2ji2u3r3i2r3jpji2ns2tn2o6m2op2ir3oprj2uiurjpj2p3i_8"};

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
