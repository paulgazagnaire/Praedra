// Oti Varsk's portrait (Lore Master's repainted painting, Paul approved 2026-12-21: scarlet, hairless, blank eyes, steel hook): drawn in code only, no images.
// Same pixel data as the game (godot/art/leaders/leader-pictures.json, key OtiVarsk): palette + run-length rows, 120 x 72. CardLeader draws it.
const PIC = {pal: ['#B54D41','#80342D','#D6624D','#AD3729','#FC8564','#4D120D','#F4D4AB','#3A110C','#E19F7D','#1B0101','#EECBA2','#463021','#611A15','#33383F','#3A0E0B','#555C66','#84909A','#723B2B','#1C0706','#DEA887','#A68263','#875743'],
  rows: "_120/_120/_53ababab3_59/_51ba9b3_56/_48ba13b4_54/_47ba8caca4db3_53/_46ba6cac5a4b4_52/_45ba6cac7a4b4_51/_44b2a3cac6ec2aca2db3fb_50/_44a4c6e6c3a4bf2b_49/_43b4a2c4e7c2aca3bf3_49/_43badadac3e4ge4c2a4dbf3_48/_43b2a3dacece2g2e3c2a4dabf3_48/_42b2d2a3dc2e3g3ec4a4dbf3_48/_42bd2a5de7c4a2dad2bf3b_47/_42b2a6dce6cac3a2d2b2f3b_47/_42b3da4dae6c2aca2d3bf5_47/_42b4da4dce7ca3ca3bf3b_47/_42b3abada4ece5c2a2c2a2b2fhb_47/_42b3daba4ce2ge2c3a3c2ab2fbfb_47/_42b3dbd2adc2i3c3a3ba3b5fb_47/_42b4d2a3c3a3b3db2a2dab4fb_47/_40ac2b3da5b3f3jf2b5fjh4b_47/_39afb2c2bda4b2fb3j3fbabfj5hfb2_46/_39bfab2abdada2bfb2g2bf3aicfjfkifhlfb_46/_40bc2b3d2a2ec2a4b2a2cecbjfb3h2mb_46/_40acbf2abcac2i3ab4aic3bjfbf2h2f_47/_40a2b2acf2dc2ge3cabae2cecdjfb2f4_47/_41aba3fjbd2egecabce2c3ebf2b4f2_47/_41a5bj2da2ca2dc2ec4eafb2db2fb_47/_42ac2abf3bd4ac4a2cecbfb4fb_47/_32n2_8acacb3f2obfdac3ac3ecbob3f2_48/_28p2bpn5_6a3b3f2o2f2a2ca2c2aeabobfohf_48/_27q2pbp2njhn2_7jfbdbfo2b2acaeafob3o5l_49/_25qp4f3bfn5_5fjb2dbo2bdac2e2b2fo7f_49/_24qp6jhf2n6_4b3d3o2bac2e2c2abo6rb_49/_23qp5n12_4babfbdbfba4ba3fo2s2o3_50/_22qp4npfn4_4n4_4ab3ab4fbo2ab4os3o2_50/_21qnp6n3_9n2_3abfb2ob2foso3s8lo_50/_20qpn2p4n3_11n_3a2jfbofofoslo2bo4s3lf_50/_19qpn3p4n2_16a2bjfbfbo11sosl_51/_19p2n3p4n2_15bda2fjbobos2o3s4oshsb_51/_19np2n2p4n2_15b2cabjo2b2o3s2lfo2s3l_52/_20p3npn2pn2_15ba2caos2obo3b2ab2fosh_53/_20npnp5n3_14ba2cabos2o2sobob2o2s2l_53/_21np6n2p_13b2adca2o2s6o5sj_54/_22n3p4n3_11ada2da2b2o2sos4o2s3l_54/_23np2np2njbn_9a6dadb2obos6o3f_54/_24npnp3nfh_4tufb2da3dcadb2fo3s6o3b_54/_25np2np2j2h_3gtb2da3cacd3b2o6s2o4b_54/_25np2np2np2nu3gaba2caca3db2o2so3boso4lf_53/_26np7qnu3ga2caceaba2bfos2ob3o6fhfr_51/_27n2p7vuvuta3ceab2ab2os2ofbfoso6jflv_49/_27n2p7nu3tga2c3bad2bo3sob2o8sl2v2_48/_27gnp8lu2tg2baecbadfbobfofbfo8slflrfl_46/_25g3unpnpnp4vut3gbacdadfbob2o2bo9sjflfrlrl2_43/_22t2g3t2rnpn5pnut2utab2ca2ofobfo6bo4s2jrl2rl2frfv_41/_20g5t2g3p2n7but2ugabc2abo2fbo6bo5sol4rlf3bvr_39/_19tubfbg2t2g2tn6pbjbt2ut2aba3ofb2o2so2bao6slrl2fl2fbf2rfv_37/_18tbfjf3ag5un4b4nvgt3gao2bfbc2bosofa2o7l3hlvlf2rlbf2_37/_18bjfba3b2g5vn2b5n2tgu2tgb2fo2b3o3ba2of2ob2obl2h2f2lfvf2bfb_36/_17ufba2c3a3gtg3lb5fbjvg2u2gaobo3b2o3acad2b6lhf2bflfvb2vb3_35/_17b2a3c2aca3gug2ufb2ab4ftgvug2bofo2fbo3bca2cb2f2obf2b4hbvbfbf3b_34/_17ba2c8at2utgufb6flguagtgao6sobada2dbfo2afb5lbvb4fbfb_33/_16badac2e5cabgtg3bjb2ababjugbugtgaobo2so3bdcadbfo2afubab2fbuvbubvbf2b_32/_16bda2ceg2e3cabcgt2gtj2b2a3fjt2vgtgaof2bo5da2db2ob3ubtb4tubu2lujfb_32/_15bda2c2ege3ca3bgt2gu2jfb5fbgug2utao2bf3o2d3b2f2babtrtu2lbtvb2ubvhf2_32/_15ba3cege4a6gugugvjfb2ab2jvgtgu2ao2f2obfobdbdb3abruvuturbtulburbf3b_31/_15ba3c2e4a5dbgvt3glf2ba2bj2u2gtab2so3b2ob7ab2tv2tb3u2vluvuf3b_31/_14bda2c2e5acaca2btu2gug2f2b6fu2gababo3b2o2dbdb3abvtvutb3vu2lv2uf3b_31/_14bda2c3e3a3ca2db2tugutgujb6jba3b2gfo2fbo2bdb4abtubutb2v2u2lv3lf3_31/_14abcac2ececa2c2a3b2tvgtug2ljb2ab2fba4b4o2fo2b4db3tavbabtuvu2vbvlf4b_30"};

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
