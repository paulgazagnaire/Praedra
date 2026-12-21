// Vessa Lisk's portrait (Lore Master's painting, Paul approved 2026-12-21): drawn in code only, no images.
// Same pixel data as the game (godot/art/leaders/leader-pictures.json, key VessaLisk): palette + run-length rows, 120 x 72. CardLeader draws it.
const PIC = {pal: ['#3E2A20','#2A1C16','#5E4234','#7E5F52','#9C7766','#B9917C','#C99A8C','#D2AE98','#E6C6B2','#F2DCCB','#6B4C3E','#4A3428','#D9DDD6','#9AA8A2','#5E6E6A','#C9D2CC','#E2E6E0','#6A0E0C','#A31B16','#8E1512','#8C5E5B','#7A4A44','#B98278','#4A0807','#A97470','#C28C88','#E9C9B1','#6E4846','#F7E1C9','#D3A29E','#E4BB9F','#F0CFCB','#E2B8B4'],
  rows: "_120/_120/_55a3bac_59/_52aba3c2a4_57/_50ab2ac4aca2b4_54/_48cb2ac2dc2ab2aba2b3a_52/_47aba2cd2cab7a2b3a_51/_46cba2cd2c2ab6a2cb4c_50/_46b3acd2c3ab5ac2ab4_50/_45b3a2d5a2b4ac3b5a_49/_44b4ac2d3ca4c6ab5a_48/_44b4a2c6d2e5dca2b5_48/_43ab4a3cdf10edcab5a_47/_43b5a2egh2ih4g2f3edcb5a_47/_42ab4a2ehi5h4g2f2e2cab5_47/_42ab3a2ehi2j3i2h4g2f2edcab4_47/_42b3a2eh3i2ji2h4g2f2ed3cb4a_46/_42aba2egh2i7h2g2f3ed3cab3a_46/_42babdfh4i5h3g3f2e2d2c2b3a_46/_42ab2dfgh2i6h3ghg2f2e2dc2ab3_46/_42b3dfh3i6h4g3fe3dc2b4_46/_42abaeghi7h6g2f3edc2ab3_46/_42b2af2hgf4g2hghg3f2ed2c5b3_46/_42abcfgef2dc3efg3fedcac2dc4b3_46/_42abagfgf2d2cd2efgfec2ac2d3c3b3_46/_42fbcfgfeded4eh2fdc3dc7b2cd_45/_41edacgfekl3kd2egifcakl3kbac3b2c2_45/_42ecdghfmnopqdeh2ifc2mnopqcac3a2c2_45/_42f2dh2ige5fh2ifc2e3dcac5ac_46/_42f2eghi2gf4h4fcdefe2d4c5_46/_43f2ghi3h2gi2h2iecdef4e2d2c2ad_46/_43g2fh2i3hi3h2ifcd2f2g3edc2rcd_46/_43ghfgh2i5h4fdcdegf3ecrc3_47/_44hf2gh2i3h5gdc2f4esrc3d_47/_44f3g2h4g3fgec3ef2edtrc3_48/_46f2g2hg3hed3ac2de3src2d_49/_46f3g3fi2hgec2acde2drtcd_50/_46f2gfg2h2i2hefdc2d3c2rcd_50/_47gfgfg2h4ghed6c3d_50/_27us_18ghg2f4vew4cvcd3cd2_17ut_31/_21ut_4sr_18fg3fe2dev6acd2cdc_18t2r_3sr_25/_21str_2str_19g2hghg2f2g4cd3cd3_18s2r_3tru_24/_20usr_3stx_19ehg4f2d3c4dc3d_16su_tsr2_2sr2_24/_20s2r_2s2tr_t2_17fhghg2f2e2d4cdcd_17sr_tstr_2t2r_24/_20s2x_2s2r_2tr2_16gfg2h2i3gfedc3dc_17tr2_tst_2tsr_24/_19sytr_sztx_tsr_17fhf2gh2ihgfed2cdc2_17str_tysr_tsr2_23/_19sytr_syrx_str_17ghgef2g2f2ed4c3_17tsr_us2r_2str_23/_19ysr_2zsr_tstr_16f2h2ge6d4c6_15tstr_s3t_s2t_23/_19zsr_yzsr_s2x_2t2_11hfdfh3ge2dc10a2c_11ut_2s2tuszst_tsru_22/_19ysrusztrtstr_2sr_11id2fh5fed2c11d_10t2r_tzstuyst_tsru_22/_14st_2us2ruystrs2tr_rtr_10ihd2fh5f2ed2c10d_10str_2y2susysurstu_2r2_18/_14s2r_uysruzsrtzsr_2t2r_9Aihdefh6f2ed2c9d2_9s2r_2szsrszstrs2B_r3_18/_14tsr2uysryzsrsytx_tsr_9ACihdeh7f2edc9d4_9s2r_s3rtsutrstr_xrx_18/_15s2rsystz2sxystr_s2x_8C3i2e2fh7f2d4c4xcd4u_8syt_s3try2trs2r2xrB_18/_15s2ryz4ysrysr_usrx_7C4jifdh7f2e2d4c3xded3u2_7tzst_s3rsystsurx2r_19/_15s2tD3zDs5r_ysr_7ECFCAj2hdfh7f2e4c5fed3u4_6s2r_s4y2usuyux2r_19/_15ys2zGDzDzs3tx_stx_4zC5A2jiGf3h5f17u7_3str2ts4y2uy2ux2r_19/_15y2szD2zDyzystrs2rt_CG3FGCGFA2i2Gzf2h4f12zf5u10tsr2s4yz2suyux2r_19/_16y2sz3ysz2s2tsrxyCG3FG3FGA2iGihf3h3f6zf5hzf4u4y6ut2rs2ys2zyt2urxru_19/_16Dzsy2s3z2s4rxDGFGFG3F3CFGi2Gf3h3f5hf5GhDt2f2y2u2yzyz3yt2rtszysysr2Br3_20/_16Dzyzysts2ys3txrG3FG5FGFG3iGzf3h2f3h3f4ziGf5zy2uz4DzDt3s4tstr4Br_20/_16Dz4ytys6xrG2FGFG3FGFG2hG2ihf3zhf2hiG2hzf2Gihf5z2uyzD6s2zs2tr2st2r3ur_20/_16z2y2z2suysts2txuGFGFG2DG2FG2Dh2G3zf2hf3h4if2hihDf5DzuyD7srsr4stst2B2ut_20/_16yz2yDzs2ys2rsr2uFGFG5FG4Dh2i2Gf7h2ih2fi2hzf5z2uzDGD3GDyr2xtst4sruBtu_20/_17z5ys3ustxryG4D3G5D2zDhiGDf3hfh7iGz2f3DzDyuzD2GD3Gytr2tsr2stu2B2r_21/_17yz4y2s2ys2xrzG3D3G3DGD2zD2hGiGf4h7i2hDf3D2hDu2zDG3DG2ztysrst2ytu2B3_21/_18yz2DyzysystxrDG3DzD2G2D3z3D2G4y2f2h5GFGDz2yzD3zuz2GDGDG3zsy2rs3utu2rBu_21/_18z2DzszstyusxrDG3DzD3GD2z3D4G2FGDfh6FG2D2z3D2GuyzD2G4FGDszyt2yuyru2tB_22/_18yz2Dyzyty2rxrG3D2yz2D2z6D2G7D2h3G3D4zD3yuD4G6Duy2t2syu3r2B_22/_19D2z3ys3r2uG4z3Dz4yz3D3G11DGD7GDuDGD3G4FG2ysytrsuyu2r2u_22/_19z2DyzuyrsxtyGDGDzyz5y3z2D2GDG5DG5D4zD4y2G2D3G3FG2Dzs2rtsuyu2tr_23/_19D2z3sur3tDG2D2zy2z3y4zD2G4FG8DG5DGD2uG3D3G2FG3Dy2strsyu4r_23"};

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
