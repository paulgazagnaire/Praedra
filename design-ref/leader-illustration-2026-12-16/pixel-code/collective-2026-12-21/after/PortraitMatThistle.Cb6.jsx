// Mat Thistle's portrait (Lore Master's painting, Paul approved 2026-12-21): drawn in code only, no images. Same pixel data as
// the game (godot/art/leaders/leader-pictures.json, key MatThistle): palette + run-length rows, 120 x 72. CardLeader draws it.
const PIC = {pal: ['#B4B2AC','#E4E2DC','#807E7A','#26140D','#E3CEB1','#9B8A77','#776A5F','#F6EBD3','#C9B495','#473D36','#6D4C41','#C29272','#E3BA92','#93725E','#C5A481','#8A2C24'],
  rows: "_120/_120/_60a_59/_56abcdcac_57/_50ec3afg2fagfeac_55/_50a2cgfacfebhbafac_c_52/_49bifjebeca2gcajdfac2d_51/_47eb2akacaeahjd3gjacd2ga_50/_47ik2gfgfacdfgabcdcjg2c2a2_49/_46fkjdeh2a3ifk2ha2bcdgb2c2g_48/_44e2abdchbceh2a2gcbebhbg2jca2gd_47/_44aehgjhajch2fdg2agdagcjdg2acfj_47/_44ah2b2fglh2jdgefgjfbjd3gbagcj_47/_44h3bdflehbaebaf2a2j2kgjcfj5_46/_43eh2adcm2egcfhagjfej3fknfd2cajc_46/_43c2edjm2an3fcj2nofg2kgnk2j3cdj_46/_43gfagme2lnmhlnl2oifnpnm2klgj3dj_46/_43aea2ememe2h5eomlnm3nlgj2cdj_46/_43gebe2omh2eh6mlmh2bilncdjadj_46/_43jhabmoheheh2m2h2l3h2bfnagpgcj2_46/_44bebl2helm6l4mlpdnhj2fcj2k_45/_44beamehmlem2hm2l2m2lpnpoej2c2j2_46/_44bf2ehmehmhem3l2ml3n2ogpjdgcj_46/_44eakeh3elh3m5e2lpl2kdkdjgd_46/_44ej2mheml2m2l3m3lhlno2njkjdj3_45/_42mhejnmh2m2lem2el2h2m2pnl2mfjkd2jkp_44/_42plhdnehm2hm2lm2lmel4m3eik2dj2p2_44/_42pnmjnh8ml2mlm3eiea2c2kdgk2p_44/_42lm2gfhckjfacankplpl2c3kd3kndjk2d_44/_43mpjmed9kmpd9jnj2dp_45/_43l2cehkdkfdjd3lhnd3jdj2d2kfj2dp_45/_43mhfehlol3np2kehed2k2np2jdpnkdjk_45/_44embhmlonp2dneh2md2pn2j2dpngjdp_46/_44m2ceh2mofpnmhlepdknk3jnmagjk2_46/_45mlm2hmlnom2lmhndkl2nlnmojgkp_47/_45moebmpm2lh2lmhlpdl2nplokjkjk_47/_47iel2mhm2pm2hend2lel2pdk2_49/_47modplm2pehmheknjpmpdpkjkj_48/_47eijdlhp2mlh2mp2jdl2djk2jdj_47/_45me3n2elphldnlpd3p2lkjdk2d2kg_45/_42e2heofel2eplh2ojd5nkpkj2nkd2j2gkg_42/_39ie3m2lmjioimneh3ed4jcfjkjknjd2j4k2g_40/_36eh3emio2imdgmem2ehbhegn2k2gcjkjkgjd2j5djgk3_36/_34iemlimom3lo2jke2med5pkd4jgkjkjd3j3dkjdj4k2_34/_32me2ml2oio2emo2mnjcemkjnp2lp3d4kgjkjd3jdjdj4djk5_32/_29imehe3if2lo2m2o2iljnefkmhplhml2p2ngkj4d3jdj6d2kg2c2g2_30/_28mh2e2m2einko3m3oi2k2lcgnlp2d6pjgkjkd3j5dj5k3gcfcfc_28/_26e2h2e2o3l2eh2e2hbfmimgdlgcegd2f2njd3jkj2kd3j3djdj2djgk5caf2c_27/_25mh2boeil2e3he2io2ndom2idnljahlmh2mlnpg2j2pkd2j2djdj6gkg2cg2f4cg_25/_24hemeinimlehe2i2fckj3kim2gkmnkbhm2l4fcjdjpd3jd2j4dj2k2gc2gn2ofcfcfg_24/_23e2iemikomehioe2ilomo2hekifigolpcef2gk2agjdj2d3jd3j4djkg3c2nfnfacg5_23/_22ihloe2iklmi2h3biomh4ejkcfeflkpkjdj2dj2d7j2d2kj5g2cgncnf2o2fgfg2fj_22/_22ehliei2gnoi2h2eco2eag2k2d3jmonjnknjd5jd5jdjd2kj4gcfong2nflo2nkonfgj_22/_22ememi2efkle2beakfiog2k2jd3o2l2dkl2kj2d2j2d4jdj2dj5kgkgfangnliognjif2g2j_21/_21meoei2lmojohbofe2om2o2f2ebklhflofn3d5kd7jd2j5gck2fangflifkfjlgfcnj_21/_21hm2i2ofoikiebf2h2ileomhemeaomlfin2cljd3kjd3jd2j2d2j3k2g2k2oag2fimgkokfnocgkj_20/_20ielmo2fo2ini3lobhfgfnmegkgdfmicfof2lfgj3dj4d2j2dj2k3gngjnf3nfildgifnfoj2gj_20/_20emo2filfl2omeioi2ei2f2lgd4o2mflig4k2g2kd2jd2j2d2kg3knfkjf5lmfdgmfk2ed2nj_20/_19iemofonigfnei3e2oah2iafgfoagmlo3jk3gklfgdj2d2kj2djg5nfjgflcnoiojdgongkijdgj2_19/_19e2monenlnlfi2fmeo3h2eiol2fifilfmoj3gfofj5dg2jd2kg2n2gnkjf3no3fjdknfo2fjdkj2_19/_18fhem2fomgn2filnhafimh2cngfhij2ilnmfdjcmifknokjdkfnjdjg2f2gkndkf2n2f2lokdn2fcind2kj2_19/_18oe2m2ofenknfigoecfmeocgljghjdjmfgondgjkgkfmoj3lfgjdkg2ofgkj2n2flf2oiljdnknfhnd2j3k_18/_18m2ofomoiljmeonif2li2fjkhndjd2gongfcdk2gnfimjdgnongj2n2fofgkg2nfofnfo2fd2njne2gjdjgj2_18/_17iemofgnm2gohio2jolnemfgdfnd3gin2k2gdkcf2omgdkolfn2j2f2ofngk3n2iofnlindjnkfhokjdjnj2_18/_17emomomk2l2emi2okelneogcd4oeofgnkjkj3gfonj2loifnjdnoeackgkgokgoifno2gdjgkomnkd2jnkj_18/_16meonimoinkmoe3omcnflfkgkd2omong2k2j3djgnfkjolfmlndnlibagnfkonkf2alnl2kd2gnifngd2jngj2_17/_16emf2nielfkefoefoinlflogj2dgmf3ngj7n2gjgmf2ilgjkfo2fnlkdmkflfil3gd3gfenlgd2kngj2_17/_15im3flfoenjefo3hkljcgfkjd2lf4g2kjdj4g2jgolgf2njdjf2oif2dkmjo2nif3gjd2komifjd2jn2j2_17/_15iefm2oilimkm2ioehgfglj3d2fmf2glgjgjdj2djk2jnlnkngjgnglfaifndflkiogflo2njd2kojofjd2jncj3_16/_15ohmnomimohngheoihomgjd4lmon4gjkj2dj5knfin3lo2glni2f2kfgnlf3of2kjd2g2jenjd2kgfkj2_16/_15mom2olo2e2d2i2l2ckofckd2jmofgng2kj4dj5gfo2kfo2fjflfi2f2k3fo3nf2nkjd2j2lekjdj2gfkj2_16/_15hl2miole2md2kfo2kjgkcgjdgif2gck2j4d2j5kf2kjn2lkjoloi2fgjf2o2longlgjd3j2mfdjd2jfgkjkj_15"};

export default function PortraitMatThistle() {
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
