// Sunday's portrait (Lore Master's painting, Paul approved 2026-12-21; shown without her rank Captain): drawn in code only, no images.
// Same pixel data as the game (godot/art/leaders/leader-pictures.json, key Sunday): palette + run-length rows, 120 x 72. CardLeader draws it.
const PIC = {pal: ['#31150C','#3C2C21','#160804','#3F1F13','#603622','#74432B','#855237','#4D291A','#956042','#AE8064','#DDBD90','#C4A57C','#F5DAAC','#9E1A17','#555C66','#B28C66','#6A1410','#1E0C07','#62503F','#5D3322','#7C664F','#885335','#AB7651','#848C96','#B0B7C0','#877965','#DDE2E8'],
  rows: "_120/_120/_55a5b_59/_51ba2b2a2b2c2ba_56/_50a3b3cb3c4a2_54/_48b4c8bac4a_53/_47b2c2bc3d2c5bc5a_51/_46b2c2e4f2gehdc8a2_50/_46achf2gfg3f2e2hdabc6_50/_45acegfgi4g2ef3h3dc5a_49/_45cegfi2jklji2gehdh3dbc5b_48/_44chgfijk2m2kjiginh5dac5_5no_41/_44cefgilm3kljigfnahdhd2ac5_2f_2o3_40/_44df2gijk2lpji2gfn2h2dha2c6_geo3q_40/_43chf2i2jlkl2j2g2fnd2ad2abac5_gfqo3q_39/_43cf3gjk3lm2jig3fdadhca2c5ogfo6_38/_43ceg2im3klk2mi4f2hdh2ac6of2o4q2_38/_43cfgj8igfh3fe2dh2dac5o10_37/_43aefe2hfgi3fhcdhf2ghd2hdac5o9q_37/_43eig2eh2egifedhfjigh4dhdc5o10_37/_43f2ijife2gifh2f2i2hdadad2hc5o10_37/_43gfegfeheimgehfebc4ad2h2c5o9_38/_44hdbcahgimgef2i2hda2dhd2hc3adeo6_40/_43gehgefijijgf2i2fh3e2fnh2dcda2do5_41/_43g4i2jijif3gi5g2ehahd2a4o4_42/_43gi2j3i4gf2i2jij3gda2dh2dahdo2_44/_43gij4i2jighegj3i2nha2rhdhdadho_45/_43gi2jk2ijmigigfj2ijf2d2rdh4dhf_46/_43fgijki2fifehedijige2ha3hd2ahd_47/_43fgij2ihdehrad2gjige2d2ah3dh2e_47/_44egi2jigie3f2i3fed2rhdhdhdh_48/_44efi2j6igigigfh2a2dh3ah_49/_42dfefgi3j3igifgf2ehdard2hd_51/_42hbefgi2gigf3efefe2h2ad2h3_51/_38fh_2qb2f2gfe2fh2d2ad2h3dad3ed_51/_39a2ob3f3heij3ifeh3edhahdh2e_51/_35a2_2qbsb2aef3i2ji2e2h2ehd2adad4_51/_35qa2oqoqb4f2gf2eh3dhdh2dad5a2cd_49/_32a_3aq4ob3chf3ehd6ahd2ad2ardc3e_48/_32a3qao2qo2b5ef3ijige2dhd2ada2ca2c2h2_48/_32ha3o2qo3b5hefgi3f2h2d2a3c2aracdhe_48/_28qaq_ha2qoqo3qob3e2degfgf2h2d3arc2a3cdhe2f_47/_28tnaca2ch3o2qo5ucachth3a2hac5ac2bsbsvs_47/_25a_3aca4qoto7pcb2chtc2a3c9bfst2s2_47/_25nacqafofaqo9la2sactwhc11aut2s2b2hs_46/_21h_3qaqo2xo2ho10wcb3sawihac8fs3hfstb2us_45/_21aio_wqowxo3qo10lctcs2ciwtha3c3bpituahistb2s2b_44/_21oxyx2yx4o13mtacwbcfwf2vtacaupwu2saultacbhbs3_42/_17aq_2x2yfxyx5o12kmuclbcfv2f2hvp2u2suvh2lpacbtabs5_40/_17qo2x6y3x3o2xo8qm3bsbcafv2fl2z2pu2wtaslsatzb2us4u4_37/_17o4xo2x3y3x2o11qzmlmsac2hf3lwmkpwuscal2atlsauzsvuzu2zsu2_35/_13xo_3o2xo3x4y2x5o3xo4qzlwzk2lkplp2wzut2shaczkwapzhswuszuw3suw2zu_33/_12o5xo5xox4y3x4o6cump3fplkp2zuftbsupbcuk2putbizpvupzsuzupuz4us_30/_13o11x6y3x4o4cuk3pmwuwp3zst4upbcuwluabpul2uwpzwpsl2p2wzwzwus_28/_13o11x2ox3yxyx3o3qcul2pkulmk2lpzs2ts2uwpzcau2aszluplpzp4ukplkl2p2lz2u2_26/_14o10x3ox2y4x3oc2uklkupklkm2psts4fspl2cb2tlulpzlwzlkuwzlmw2l5pup2us_25/_14o13x4yx4oc2uk4lsklkphabh2ts2tul2kc2blw2mp2z2plkwluk2pwlkl3p2ls2pu_24/_15o12x4ox3oc2spkmk3zwl3klp2kmk2lklpmscup2kmpuvmpzlplwml2wlk2lp3ztwpts_23/_16o11x3o4qc2olpkmkl3p2u2k2m3k2mkm4bcpulm2zwpmzlp2l3plvk2p2il2ukszsbs_22/_16o10x2o6qcopml2k4p4uzw2zpwp2vtac3ululkplp2msl2zimp2kpk2zpwkuk2ts2as_22/_16oxo7xo6zqaqpkmkplmkmlpkl2k2p2l2uc4aspmpkmplkzk2vlp3mzlk2mkuilkwmlstb2t2_21/_10igf_2oxo3co3xo5pksqcuk3p2mklmklpk2pm2lpk3m3k6pl2plk2plsplmupmkmwufkpkp2ubasts_21/_10jif2_go3boco7kmzhq2wkl3pklkmlp2m2lpkmplwpk3phpmlwlklwilmlwiwlmspmk2twumzkwpubsubst_20/_9gimiefigo4qbo5m2ltq2up2lk3lk2lkmwpm2lzp2zpk2lmscwmpkm2kuw2mipkulmswm2kcwplzliws2vuts2_20/_6fg3ejifdge2ofo2bo3pkmluq2spzpmlkml4m2kl3kl3pl2klmc2pl2mkmpvkpulkpikmszm2lcwluklistzs3ts_20/_5i3je2gjgjfeho5bopmpkzhqtzlplklm2klmkm4kw2km2lpwpkmcukpk2plwipulkiw2m2fum2lcwlumlsbwps2ubs2_19/_4figfg2fefgi2e2hoqbo2_m2l2sq2upl4k7mkm2lpkm2lk2lkmpczm2pk3mwuk2pup2mkvsm2lczplmpsvkwbtubtu_19/_3gi3efjifheif4eosb_2m2l2tasp2kl4pkmklkmkwl2km2lpmkm2uc2lmk2wlmpvkmpiswlmkwtkmlczp2lptpkubsufbs2_18/_2gig2f2eigfdf3e2hdso_2omklpb2pwpk2l4mk2lmkpkmklmlpmkmpc3zm2kmkpkilm2lvsulmpztlmpcuwlmv2k2sbu2tb2u_18/_fgigei2geife2hdh2dh_4k2lp2aslzlk2pklkmk2lklkm2lpmklmkbc2lpm3lkmkvpk3pu2fkmtuspmpcszkt2lklsbi2sabs2_17/_2g_j_fif2hedacah2d_5ml2pubwpzlplkl2mkmkpkmkm2klpkmsc2wlpm4pk2iplplkpz2vk2aswpmpcapktvk2ps2ziuhas2_17/_3i_j_fgfhd3cae2h_4kmplzhsp4wk2pkmklplmkm2lklplacsmAkl2km2pkplmlpzkwuzulwcsp2mpc2k2ipklusi2u2sabs_17"};

export default function PortraitSunday() {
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
