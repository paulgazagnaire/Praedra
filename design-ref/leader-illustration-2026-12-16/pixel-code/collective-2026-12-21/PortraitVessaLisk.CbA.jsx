// Vessa Lisk's portrait (Lore Master's painting, Paul approved 2026-12-21): drawn in code only, no images.
// Same pixel data as the game (godot/art/leaders/leader-pictures.json, key VessaLisk): palette + run-length rows, 120 x 72. CardLeader draws it.
const PIC = {pal: ['#3E2A20','#2A1C16','#5E4234','#7E5F52','#9C7766','#B9917C','#C99A8C','#D2AE98','#E6C6B2','#F2DCCB','#6B4C3E','#4A3428','#D9DDD6','#9AA8A2','#5E6E6A','#C9D2CC','#E2E6E0','#6A0E0C','#A31B16','#8E1512','#8C5E5B','#7A4A44','#B98278','#C28C88','#4A0807','#E2B8B4','#A97470','#E9C9B1','#6E4846','#F7E1C9','#D3A29E','#E4BB9F','#F0CFCB'],
  rows: "_120/_120/_55a3bac_59/_52aba3c2a4_57/_50ab2ac4aca2b4_54/_48cb2ac2dc2ab2aba2b3a_52/_47aba2cd2cab7a2b3a_51/_46cba2cd2c2ab6a2cb4c_50/_46b3acd2c3ab5ac2ab4_50/_45b3a2d5a2b4ac3b5a_49/_44b4ac2d3ca4c6ab5a_48/_44b4a2c6d2e5dca2b5_48/_43ab4a3cdf10edcab5a_47/_43b5a2egh2ih4g2f3edcb5a_47/_42ab4a2ehi5h4g2f2e2cab5_47/_42ab3a2ehi2j3i2h4g2f2edcab4_47/_42b3a2eh3i2ji2h4g2f2ed3cb4a_46/_42aba2egh2i7h2g2f3ed3cab3a_46/_42babdfh4i5h3g3f2e2d2c2b3a_46/_42ab2dfgh2i6h3ghg2f2e2dc2ab3_46/_42b3dfh3i6h4g3fe3dc2b4_46/_42abaeghi7h6g2f3edc2ab3_46/_42b2af2hgf4g2hghg3f2ed2c5b3_46/_42abcfgef2dc3efg3fedcac2dc4b3_46/_42abagfgf2d2cd2efgfec2ac2d3c3b3_46/_42fbcfgfeded4eh2fdc3dc7b2cd_45/_41edacgfekl3kd2egifcakl3kbac3b2c2_45/_42ecdghfmnopqdeh2ifc2mnopqcac3a2c2_45/_42f2dh2ige5fh2ifc2e3dcac5ac_46/_42f2eghi2gf4h4fcdefe2d4c5_46/_43f2ghi3h2gi2h2iecdef4e2d2c2ad_46/_43g2fh2i3hi3h2ifcd2f2g3edc2rcd_46/_43ghfgh2i5h4fdcdegf3ecrc3_47/_44hf2gh2i3h5gdc2f4esrc3d_47/_44f3g2h4g3fgec3ef2edtrc3_48/_46f2g2hg3hed3ac2de3src2d_49/_46f3g3fi2hgec2acde2drtcd_50/_46f2gfg2h2i2hefdc2d3c2rcd_50/_47gfgfg2h4ghed6c3d_50/_27us_18ghg2f4vew4cvcd3cd2_17ut_31/_21ut_4sr_18fh2f6v6f7_18t2r_3sr_25/_21str_2str_19h3fh2xfxg4f8_18s2r_3tru_24/_20usr_3sty_19fhf3hf14_16su_tsr2_2sr2_24/_20s2r_2s2tr_t2_17fh5f12_17sr_tstr_2t2r_24/_20s2y_2s2r_2tr2_16f4h2z3hf8_17tr2_tst_2tsr_24/_19sAtr_sxty_tsr_17fhf2h3ih2f8_17str_tAsr_tsr2_23/_19sAtr_sAry_str_17fh2f3hf11_17tsr_us2r_2str_23/_19Asr_2xsr_tstr_16f2h3f16_15tstr_s3t_s2t_23/_19xsr_Axsr_s2y_2t2_11hf3h3f17_11ut_2s2tusxst_tsru_22/_19Asrusxtrtstr_2sr_11zf3h5f16_10t2r_txstuAst_tsru_22/_14st_2us2ruAstrs2tr_rtr_10ihf3h5f16_10str_2A2susAsurstu_2r2_18/_14s2r_uAsruxsrtxsr_2t2r_9Bihf3h6f16_9s2r_2sxsrsxstrs2C_r3_18/_14tsr2uAsrAxsrsAty_tsr_9BDihf2h7f17_9s2r_s3rtsutrstr_yry_18/_15s2rsAstx2syAstr_s2y_8D3i2f3h7f10yf5u_8sAt_s3trA2trs2r2yrC_18/_15s2rAx4AsrAsr_usry_7D4jixfh7f11yf5u2_7txst_s3rsAstsury2r_19/_15s2tE3xEs5r_Asr_7FDGDBj2hf2h7f16u4_6s2r_s4A2usuAuy2r_19/_15As2xzExExs3ty_sty_4xD5B2jizf3h5f17u7_3str2ts4A2uA2uy2r_19/_15A2sxE2xEAxAstrs2rt_Dz3GzDzGB2i2zxf2h4f12xf5u10tsr2s4Ax2suAuy2r_19/_16A2sx3Asx2s2tsryADz3Gz3GzB2izihf3h3f6xf5hxf4u4A6ut2rs2As2xAt2uryru_19/_16ExsA2s3x2s4ryEzGzGz3G3DGzi2zf3h3f5hf5zhEt2f2A2u2AxAx3At2rtsxAsAsr2Cr3_20/_16ExAxAsts2As3tyrz3Gz5GzGz3izxf3h2f3h3f4xizf5xA2ux4ExEt3s4tstr4Cr_20/_16Ex4AtAs6yrz2GzGz3GzGz2hz2ihf3xhf2hiz2hxf2zihf5x2uAxE6s2xs2tr2st2r3ur_20/_16x2A2x2suAsts2tyuzGzGz2Ez2Gz2Eh2z3xf2hf3h4if2hihEf5ExuAE7srsr4stst2C2ut_20/_16Ax2AExs2As2rsr2uGzGz5Gz4Eh2i2zf7h2ih2fi2hxf5x2uxEzE3zEAr2ytst4sruCtu_20/_17x5As3ustyrAz4E3z5E2xEhizEf3hfh7izx2f3ExEAuxE2zE3zAtr2tsr2stu2C2r_21/_17Ax4A2s2As2yrxz3E3z3EzE2xE2hzizf4h7i2hEf3E2hEu2xEz3Ez2xtAsrst2Atu2C3_21/_18Ax2EAxAsAstyrEz3ExE2z2E3x3E2z4A2f2h5zGzEx2AxE3xux2zEzEz3xsA2rs3utu2rCu_21/_18x2ExsxstAusyrEz3ExE3zE2x3E4z2GzEfh6Gz2E2x3E2zuAxE2z4GzEsxAt2AuAru2tC_22/_18Ax2EAxAtA2ryrz3E2Ax2E2x6E2z7E2h3z3E4xE3AuE4z6EuA2t2sAu3r2C_22/_19E2x3As3r2uz4x3Ex4Ax3E3z11EzE7zEuEzE3z4Gz2AsAtrsuAu2r2u_22/_19x2EAxuArsytAzEzExAx5A3x2E2zEz5Ez5E4xE4A2z2E3z3Gz2Exs2rtsuAu2tr_23/_19E2x3sur3tEz2E2xA2x3A4xE2z4Gz8Ez5EzE2uz3E3z2Gz3EA2strsAu4r_23"};

export default function PortraitVessaLisk() {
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
