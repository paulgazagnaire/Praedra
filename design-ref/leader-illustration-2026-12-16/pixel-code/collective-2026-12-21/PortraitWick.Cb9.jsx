// Wick's portrait (Lore Master's painting, Paul approved 2026-12-21; single name): drawn in code only, no images.
// Same pixel data as the game (godot/art/leaders/leader-pictures.json, key Wick): palette + run-length rows, 120 x 72. CardLeader draws it.
const PIC = {pal: ['#3A302B','#2B2421','#3C2519','#1E1A18','#4F3E32','#725A44','#2A241E','#A27657','#CB8E6A','#A68964','#D4A37B','#976245','#EFC59A','#6E442C','#C87B6C','#4D413A','#9A4C43','#522B19','#DE9A86','#B5655A','#141416','#1C1C21','#101013','#060607','#0C0503','#3A2418','#2A1A12','#BFA894','#5A3522','#F2E8DC','#A88C78','#1F140E','#3A2216','#4A2C1C','#7A3B34','#5E4E3E','#7A6650','#B09A74','#968060','#C9B48E'],
  rows: "_120/_120/_55abac_61/_52abd8b2_56/_50ad14b_54/_48cd8b2d8_53/_46ebd5b3fab2a2d6e_51/_46bd5bab2fa2f2bd7a_50/_46d6babd3baef2ad7_49/_45d5b4ebd5afbd7a_48/_44d6ba2gf2e2ad3b2d7b_48/_43ed6aef2hijk2feaba2bd6_48/_43ad4aflh2ikm2kmijnead8b_47/_43d4alk2hik2m5ojn2adpad4b_47/_43d3blhk2ik3m5o2qrf2gab2d3_47/_42ad2bplhi4k3sm3sotqchkfad4g_46/_42d3an2li4k2iom2soso2trjinfbd2b_46/_41cad2ln2lhi6s2ms2ostojh2f2hadb_46/_43d2urniki5kosms3o3tilf2jfd2_46/_43dbau3nim3k2s6osot2vhnjfd2_46/_43dbl2inu3nim2omi2k2i2t3hf2hnd2_46/_43dalimkm2hu2v2w2vwvf2vw2lth3ed2_46/_43b2adarnlm2hwxw3v5w3i2l2adb_46/_43yblnzA2zclivxwxw2v4w4u3aih_46/_43ybhaBCDEaniwx4w4vw3ihFnuiu_46/_43ganbfGHb2rm2xwxw4vw4o2rh2ln2_45/_44anbha2fbam2vw2xw7vo2lIlmln_45/_43yplrcrl2aphmiw3xw6o3q2yik_46/_43an3l4crm2kvwx3w4ko2t2olik_46/_44nli2l3rnm2kskwxw2vwko2tqtokmn_46/_44nliki2lclmk2s3tv2qso2qvrtokic_46/_45nlhi2ncim2io2s3o2toq2It2oml_47/_45n3lin2im2iot2o3qtqrIq2otny_47/_46Jrlhra2J2aqo3tqtIrqt2Jd3_48/_46J2l2nrJ2KLos4otqIt3ad2b_48/_46KJnl2n2KMms2ms2ot2qtotad2b_48/_47J2l3imkms2msot4otMd3a_48/_47J2nJ4KJqto5tot2Kd3b_48/_47KJ2b2apJKqJI2totot2IKd3aJ_47/_48J5i2m2km2hi4rK2y3ge_47/_48J5yFJnil4iklJMKygy3_47/_49J5K2lhlhki2KJMmJyeJy2J_46/_50J3im6klJyKmkKyFKyge_46/_50J2ni2km2k2JFyJhmkKyJKgygJ_45/_50yFJ3KhiKJycJikimMJ2K2y2J_45/_49ry2nr2F3y2JKMkmiMJ3MKy2c_45/_49ry2r3cy2FJMihk2KcFJ2K2Jyg_45/_49ny2r6JKMihkMJyJ3K2MFy2_44/_49neFycr3JK2MiMKJFycyJMK3Jy2_43/_47r2JenryFrJ2KM3KJ2yFyJMLK2MK2J2_42/_44JecyrJrJ2cFcJ2K3M2KJFJFJMJKMK4J2K_40/_43JeFgycnreJecrJK2JM3J2KJKMK2MK4J4eJ_38/_39Je4gF2yFe2rnJFJ5K3JM2KMKMLKMKJ5geg2cJ_35/_38Jrc4yFcyc2rJeJFKJ2FJMKM2LMK3LM3JKJ2rJgF2crc2J_33/_36J2egFc2FyFcFc3rJ3MKJyJKLM2KMKLKM2LMKJ3yJ2crcgceceJ_31/_33J5rF2gcFyFcycegF2JKiMFyKMK3L2ML2M5KJ2eKJre2g2FrnecJ_29/_32J6rFg2c2F2c3JrJFcKMKJ2K2M2L3M3LMKMJ6cyJ3ceJ2eceg_28/_31J3KJ3c6gycJ2K5M5KML2ML5K2MJ6y2J3rgJ3egyc2_27/_30eJ2K2JKJc2r2cFeFcJ2KJKJM2L4ML2M2L3NLM2KJgJ3FygJKJFJKJ3yJe2_27/_29J4KMJMKJrnc2FJcFJ2K2MK2M3L2MLM2LNL3MKJ3MJg2F2JKJFgJK2JgJ2g2c_26/_29eJ3M2KM2JFJcrFJ2yJ2K2M2K2M2L3M2LN2MLMJ2y2J3gFygJ3gJ3eFJKJyceJ_25/_29nKcJM2KMKJFJgrc2Jc2J2K2M4L3ML2NL2MKJK3g4Jg2FcJg2JKgJ2KJ2g2ce_25/_28J2KFJK4MJrJgrc2J2yJ3KM3L3ML5K4M2KJygeJgFeJ2eFgJ2gJ5cFr_25/_28cJMyJK3M2J3crc2J2FJ3KM4L2M2L3M2KMKMK2Jg2FJeFJ3FJeg2yJKJgJ2FcJ_24/_27JecKF2M2KMKJyJr2ceyJ5K2M5KML2M2K6J5egFJKFge2gyJ7ceJ_24/_27eJ2KJyKMJMK2FrecgeF2J4KM6LM7K2J6KJ2gJ2FJ2gFgJ5K2J3_24/_27rJK2JyK3M2J2cJcge3yJ3M2LML3ML5MK2J2F2J13g2F2J4K2J2_24/_26JrJ2KJyKJKLMK2FJcgr2JF2J2KM3L4NLML2KJ3cJFJK2J10FcgFJ3KMJ3K_23/_26J2cJ2KyJcKM2K2J2eFr2J2yFJ2K2L2M2L2ML3K2JKJ2K2JKJ2FJKJ2K2J2eycJ2KMK5_23/_26eJF2JKyJgKLMK2J3crJcJFyrJK2M7LM3K2J2KM2K3JyK3JMJ6KJM2LK3M_23/_25KnJ2FJKyJgKLMK2JyJrcJcJ2y2J2K5JK3JK3J3K6J2M2K2MKJ3gJK2L3K4_23/_25JrJKJFJy2cKLK2MJFJ2cJ3KgyFJKM4LML2M5K7MKMLMKMK2J2K4M3LMK2MK_22"};

export default function PortraitWick() {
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
