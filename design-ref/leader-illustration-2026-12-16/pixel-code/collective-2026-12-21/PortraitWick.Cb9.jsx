// Wick's portrait (Lore Master's painting, Paul approved 2026-12-21; single name): drawn in code only, no images.
// Same pixel data as the game (godot/art/leaders/leader-pictures.json, key Wick): palette + run-length rows, 120 x 72. CardLeader draws it.
const PIC = {pal: ['#3A302B','#2B2421','#3C2519','#1E1A18','#4F3E32','#725A44','#2A241E','#A27657','#CB8E6A','#A68964','#D4A37B','#976245','#EFC59A','#6E442C','#C87B6C','#4D413A','#9A4C43','#522B19','#DE9A86','#B5655A','#141416','#1C1C21','#101013','#060607','#0C0503','#3A2418','#2A1A12','#BFA894','#5A3522','#F2E8DC','#A88C78','#1F140E','#3A2216','#4A2C1C','#7A3B34'],
  rows: "_120/_120/_55abac_61/_52abd8b2_56/_50ad14b_54/_48cd8b2d8_53/_46ebd5b3fab2a2d6e_51/_46bd5bab2fa2f2bd7a_50/_46d6babd3baef2ad7_49/_45d5b4ebd5afbd7a_48/_44d6ba2gf2e2ad3b2d7b_48/_43ed6aef2hijk2feaba2bd6_48/_43ad4aflh2ikm2kmijnead8b_47/_43d4alk2hik2m5ojn2adpad4b_47/_43d3blhk2ik3m5o2qrf2gab2d3_47/_42ad2bplhi4k3sm3sotqchkfad4g_46/_42d3an2li4k2iom2soso2trjinfbd2b_46/_41cad2ln2lhi6s2ms2ostojh2f2hadb_46/_43d2urniki5kosms3o3tilf2jfd2_46/_43dbau3nim3k2s6osot2vhnjfd2_46/_43dbl2inu3nim2omi2k2i2t3hf2hnd2_46/_43dalimkm2hu2v2w2vwvf2vw2lth3ed2_46/_43b2adarnlm2hwxw3v5w3i2l2adb_46/_43yblnzA2zclivxwxw2v4w4u3aih_46/_43ybhaBCDEaniwx4w4vw3ihFnuiu_46/_43ganbfGHb2rm2xwxw4vw4o2rh2ln2_45/_44anbha2fbam2vw2xw7vo2lIlmln_45/_43yplrcrl2aphmiw3xw6o3q2yik_46/_43an3l4crm2kvwx3w4ko2t2olik_46/_44nli2l3rnm2kskwxw2vwko2tqtokmn_46/_44nliki2lclmk2s3tv2qso2qvrtokic_46/_45nlhi2ncim2io2s3o2toq2It2oml_47/_45n3lin2im2iot2o3qtqrIq2otny_47/_46nrlhra2r2aqo3tqtIrqt2rd3_48/_46n2l2nr2ynios4otqIt3ad2b_48/_46nlnl2n2hims2ms2ot2qtotad2b_48/_47lnl3imkms2msot4otid3a_48/_47ln2lnr2nrqto5tot2ld3b_48/_47flnb2aprlqrI2totot2Ihd3ae_47/_48ln4i2m2km2hi4rlid3ba_47/_48nln2ryFynil4iklrmlygy3_47/_49lnr3l3hlhki2lFimnyefy2F_46/_50l2nim6klrynmklyFkyge_46/_50rlni2km2k2nFyrhmkhynkgyge_45/_50yFnrnlhihcycnikiminfkhy2g_45/_49ry2nr2F3y2nlhkmi2nrnkhy2c_45/_49ry2r3cy2Fnkihk2lcFlrhjeyg_45/_49ny2r7lkihkiryelchjkFy2_44/_49neFycr3l2hi3lrFycyrmjljfy2_43/_47r2nenryFr2lhi2h2rnyFyFmkf2j3hf_42/_44e2cyrnrnfcFcrlhlfhkjrFfFhknhjl2j2lf2_40/_43e2Fgycnrefecr2ljfhj2echcjkflkfhlf5ec_38/_39e5gF2yFe2rn2Flrfnrjlfrkjfklhmfj2f3legeg2c2_35/_38nrc4yFcyc2rnefFilnFchljm2hlefmj2kef2r2egF2crc3_33/_36efegFc2FyFcFc3refri2rynjmjkfhnjlj2mjlfreyefcrcgcece2_31/_33nefn2rF2gcFyFcycegF2flikFyhj2f2jmjm2hjkjilre2klre2g2Frnece_29/_32nf3enrFg2c2F2c3fr2Fchihr2lfhjkmkj3kjfjfcefhncye3ce4ceg_28/_31nefhf2nc6gycnfhlhj5ijfjmkjk2j2kfhjrfe2fey2ef2rge4gyc2_27/_30eneh2nhlc2r2cFeFcrnjflnhk5jk2hjk3m2kj2nge3FygfjeFfjfe2ye3_27/_29rn2fhjnjir2nc2FecFnrij2lfhj2kmjkhjkmjm2jfecfjfg2F2fj2Fgfkfegheg2c_26/_29elefj2fk2eFncrFnfyf4jkjefk3j3km2jkfncy2h2egFygefegeje2Ffkeyce2_25/_29njcnjihjlcFngrc2hc2f3hikj4kj2kmkj2erlilg4fg2Fcfg2ejgfghf2g2ce_25/_28rfkFnjhfj2cregrc2lnyf3h2jk3mhjkm2jefjli2kfygefgFe4Fgfege4ncFr_25/_28cekyrhf2kjenecrc2nhFelnjh2jkmkfjm2kjflkhjhfeg2Fe2FfjeFgeg2yejfgfnFce_24/_27e2cjF2kjnkjnynr2ceyflrfnh2jhf2jfjk2fhfh2lh2f2rn2egFfjFge2gyef3gelcen_24/_27el3eyj2nkjfFrecgeF2hfe2hj2hlj2kj2hfj2khfnefecfhe2gf2FejgFge2fegjhn3_24/_27rfj2eyjhfkjf2cecge3yfenjmkjkmkjmkjmkhfjfeF2ge3fegf3nfng2F2fgefh2rf_24/_26erehjfyjnfkjhjFecgr2lF2fnfj3k3jmkjmkfcn2cgFfj2f2cefnenlfFcgFe2cfjfnfh_23/_26e2ceh2ylcfmjhjeneFr2f2yFf2jlkmj2k2hjkmjnflncljfhfnFfhnehjefeycfehkjf2hj_23/_26efF2ljynghmjhjcefcrnchFyrnhj2kj2kj2kjkjh2f2jkjf2lryh2fnkfrnref2nk3lfj2_23/_25enhlFekycghmhfjgyfrcfcf2y2enfnf2ncef2eflhfecflflfhn2k2flil2regf3k3lf2j_23/_25erfjfFhy2chkhlkeFn2cnerjgyFfljkj2k2jkh2jh2f2hlf3klhmkfj2enfhflhkj2k2fhmj_22"};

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
