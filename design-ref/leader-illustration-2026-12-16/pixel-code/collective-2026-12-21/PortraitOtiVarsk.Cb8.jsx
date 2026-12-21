// Oti Varsk's portrait (Lore Master's repainted painting, Paul approved 2026-12-21: scarlet, hairless, blank eyes, steel hook): drawn in code only, no images.
// Same pixel data as the game (godot/art/leaders/leader-pictures.json, key OtiVarsk): palette + run-length rows, 120 x 72. CardLeader draws it.
const PIC = {pal: ['#B54D41','#80342D','#D6624D','#AD3729','#FC8564','#4D120D','#F4D4AB','#3A110C','#E19F7D','#1B0101','#463021','#611A15','#33383F','#3A0E0B','#555C66','#84909A','#723B2B','#1C0706','#DEA887','#A68263','#875743'],
  rows: "_120/_120/_53ababab3_59/_51ba9b3_56/_48ba13b4_54/_47ba8caca4db3_53/_46ba6cac5a4b4_52/_45ba6cac7a4b4_51/_44b2a3cac6ec2aca2db3fb_50/_44a4c6e6c3a4bf2b_49/_43b4a2c4e7c2aca3bf3_49/_43badadac3e4ge4c2a4dbf3_48/_43b2a3dacece2g2e3c2a4dabf3_48/_42b2d2a3dc2e3g3ec4a4dbf3_48/_42bd2a5de7c4a2dad2bf3b_47/_42b2a6dce6cac3a2d2b2f3b_47/_42b3da4dae6c2aca2d3bf5_47/_42b4da4dce7ca3ca3bf3b_47/_42b3abada4ece5c2a2c2a2b2fhb_47/_42b3daba4ce2ge2c3a3c2ab2fbfb_47/_42b3dbd2adc2i3c3a3ba3b5fb_47/_42b4d2a3c3a3b3db2a2dab4fb_47/_40ac2b3da5b3f3jf2b5fjh4b_47/_39afb2c2bda4b2fb3j3fbabfj5hfb2_46/_39bfab2abdada2bfb2g2bf3aicfj2b2fhkfb_46/_40bc2b3d2a2ec2a4b2a2cecbjfbabh2lb_46/_40acbf2abcac2i3ab4aic3bjfbf2h2f_47/_40a2b2acf2dc2ge3cabae2cecdjfb2f4_47/_41aba3fjbd2egecabce2c3ebf2b4f2_47/_41a5bj2da2ca2dc2ec4eafb2db2fb_47/_42ac2abf3bd4ac4a2cecbfb4fb_47/_32m2_8acacb3f2nbfdac3ac3ecbnb3f2_48/_28o2bom5_6a3b3f2n2f2a2ca2c2aeabnbfnhf_48/_27p2obo2mjhm2_7jfbdbfn2b2acaeafnb3n5k_49/_25po4f3bfm5_5fjb2dbn2bdac2e2b2fn7f_49/_24po6jhf2m6_4b3d3n2bac2e2c2abn6qb_49/_23po5m12_4babfbdbfba4ba3fn2r2n3_50/_22po4mofm4_4m4_4ab3ab4fbn2ab4nr3n2_50/_21pmo6m3_9m2_3abfb2nb2fnrn3r8kn_50/_20pom2o4m3_11m_3a2jfbnfnfnrkn2bn4r3kf_50/_19pom3o4m2_16a2bjfbfbn11rnrk_51/_19o2m3o4m2_15bda2fjbnbnr2n3r4nrhrb_51/_19mo2m2o4m2_15b2cabjn2b2n3r2kfn2r3k_52/_20o3mom2om2_15ba2canr2nbn3b2ab2fnrh_53/_20momo5m3_14ba2cabnr2n2rnbnb2n2r2k_53/_21mo6m2o_13b2adca2n2r6n5rj_54/_22m3o4m3_11ada2da2b2n2rnr4n2r3k_54/_23mo2mo2mjbm_9a6dadb2nbnr6n3f_54/_24momo3mfh_4stfb2da3dcadb2fn3r6n3b_54/_25mo2mo2j2h_3gsb2da3cacd3b2n6r2n4b_54/_25mo2mo2mo2mt3gaba2caca3db2n2rn3bnrn4kf_53/_26mo7pmt3ga2caceaba2bfnr2nb3n6fhfq_51/_27m2o7ututsa3ceab2ab2nr2nfbfnrn6jfku_49/_27m2o7mt3sga2c3bad2bn3rnb2n8rk2u2_48/_27gmo8kt2sg2baecbadfbnbfnfbfn8rkfkqfk_46/_25g3tmomomo4uts3gbacdadfbnb2n2bn9rjfkfqkqk2_43/_22s2g3s2qmom5omts2tsab2ca2nfnbfn6bn4r2jqk2qk2fqfu_41/_20g5s2g3o2m7bts2tgabc2abn2fbn6bn5rnk4qkf3buq_39/_19stbfbg2s2g2sm6objbs2ts2aba3nfb2n2rn2ban6rkqk2fk2fbf2qfu_37/_18sbfjf3ag5tm4b4mugs3gan2bfbc2bnrnfa2n7k3hkukf2qkbf2_37/_18bjfba3b2g5um2b5m2sgt2sgb2fn2b3n3ba2nf2nb2nbk2h2f2kfuf2bfb_36/_17tfba2c3a3gsg3kb5fbjug2t2ganbn3b2n3acad2b6khf2bfkfub2ub3_35/_17b2a3c2aca3gtg2tfb2ab4fsgutg2bnfn2fbn3bca2cb2f2nbf2b4hbubfbf3b_34/_17ba2c8as2tsgtfb6fkgtagsgan6rnbada2dbfn2afb5kbub4fbfb_33/_16badac2e5cabgsg3bjb2ababjtgbtgsganbn2rn3bdcadbfn2aftbab2fbtubtbubf2b_32/_16bda2ceg2e3cabcgs2gsj2b2a3fjs2ugsganf2bn5da2db2nb3tbsb4stbt2ktjfb_32/_15bda2c2ege3ca3bgs2gt2jfb5fbgtg2tsan2bf3n2d3b2f2babsqst2kbsub2tbuhf2_32/_15ba3cege4a6gtgtgujfb2ab2jugsgt2an2f2nbfnbdbdb3abqtutstqbstkbtqbf3b_31/_15ba3c2e4a5dbgus3gkf2ba2bj2t2gsab2rn3b2nb7ab2su2sb3t2uktutf3b_31/_14bda2c2e5acaca2bst2gtg2f2b6ft2gababn3b2n2dbdb3abusutsb3ut2ku2tf3b_31/_14bda2c3e3a3ca2db2stgtsgtjb6jba3b2gfn2fbn2bdb4abstbtsb2u2t2ku3kf3_31/_14abcac2ececa2c2a3b2sugstg2kjb2ab2fba4b4n2fn2b4db3saubabstut2ubukf4b_30"};

export default function PortraitOtiVarsk() {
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
