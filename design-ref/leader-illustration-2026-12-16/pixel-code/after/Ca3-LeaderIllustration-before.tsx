// To add a leader: upload their 120x72 PNG (transparent around the figure) to this file, then add one option to the
// `leader` type below and one line `Name: '<image URL>',` to LEADERS. It then shows in the Leader dropdown of every instance.
// To add a setting: upload its 120x72 opaque PNG to this file, then add one option to the `setting` type below
// and one line `Name: '<image URL>',` to SETTINGS. It then shows in the Setting dropdown of every instance.
// Every setting except None gets Paul's shade (test-gradient frame, 2026-12-16) between the background and the portrait:
// bottom 32 of 72 px, linear 180deg in oklab, black 0% alpha at its top to black 40% alpha (#00000066) at the bottom edge.
export default function LeaderIllustration({
  leader = 'CassiaRavilla',
  setting = 'ShipWindow',
}: {
  /** The leader drawn on top of the setting.
   * @option CassiaRavilla Cassia Ravilla
   * @option LucanMordant Lucan Mordant
   * @option DecimusVaro Decimus Varo
   * @option IlianVenia Ilian Venia
   * @option QuintusFerro Quintus Ferro
   * @option JuniaArca Junia Arca
   * @option SpuriusCato Spurius Cato
   * @option HostiliaSaxa Hostilia Saxa
   * @option FidelisCensor Fidelis Censor
   * @option AureliaQuell Aurelia Quell */
  leader?: 'CassiaRavilla' | 'LucanMordant' | 'DecimusVaro' | 'IlianVenia' | 'QuintusFerro' | 'JuniaArca' | 'SpuriusCato' | 'HostiliaSaxa' | 'FidelisCensor' | 'AureliaQuell';
  /** The background behind the leader. None leaves it transparent (portrait only).
   * @option None None
   * @option ShipWindow Ship window
   * @option ShipWindowMoving Ship window, moving
   * @option City City
   * @option Office Office */
  setting?: 'None' | 'ShipWindow' | 'ShipWindowMoving' | 'City' | 'Office';
}) {
  const LEADERS = {
    CassiaRavilla: 'https://app.paper.design/file-assets/01M4XB1NAX45Y7V9FT3DQMTQK1/0NB17Q44A4KCZ9TR1QF8WPRGV6.png',
    LucanMordant: 'https://app.paper.design/file-assets/01M4XB1NAX45Y7V9FT3DQMTQK1/2JRXW9T3PKYJCVMVZ04QV7QZ61.png',
    DecimusVaro: 'https://app.paper.design/file-assets/01M4XB1NAX45Y7V9FT3DQMTQK1/7CRDV9BC0QVBWG9YWEHP4CY4PH.png',
    IlianVenia: 'https://app.paper.design/file-assets/01M4XB1NAX45Y7V9FT3DQMTQK1/3E5DABK8NF52PPC0XCA5X6F875.png',
    QuintusFerro: 'https://app.paper.design/file-assets/01M4XB1NAX45Y7V9FT3DQMTQK1/7ZYA0G80W6YNWEEYK95H5WXQB0.png',
    JuniaArca: 'https://app.paper.design/file-assets/01M4XB1NAX45Y7V9FT3DQMTQK1/5E14T3ZRPXS3SRCGDCAYD1BR0B.png',
    SpuriusCato: 'https://app.paper.design/file-assets/01M4XB1NAX45Y7V9FT3DQMTQK1/24YXBE2T4BX9JMR7YYX48B64JD.png',
    HostiliaSaxa: 'https://app.paper.design/file-assets/01M4XB1NAX45Y7V9FT3DQMTQK1/2W2QS47M3SYR3S8BAAKEM533QZ.png',
    FidelisCensor: 'https://app.paper.design/file-assets/01M4XB1NAX45Y7V9FT3DQMTQK1/74GX78240K596SR7Z67448QRG5.png',
    AureliaQuell: 'https://app.paper.design/file-assets/01M4XB1NAX45Y7V9FT3DQMTQK1/48V47DEF2DM9XJ0CB69ZA4BPPK.png',
  };
  const SETTINGS = {
    None: '',
    ShipWindow: 'https://app.paper.design/file-assets/01M4XB1NAX45Y7V9FT3DQMTQK1/6KP96WRHRPC78CQAG5MGFJXYB8.png',
    ShipWindowMoving: 'https://app.paper.design/file-assets/01M4XB1NAX45Y7V9FT3DQMTQK1/3M87B5784D2B7NSTEYZFM5BEMQ.png',
    City: 'https://app.paper.design/file-assets/01M4XB1NAX45Y7V9FT3DQMTQK1/6Q6TEKSMS2X7CBZ7H5GHXMMWA0.png',
    Office: 'https://app.paper.design/file-assets/01M4XB1NAX45Y7V9FT3DQMTQK1/0K3T4RRXVJ3M8APXG1MHQJNND8.png',
  };
  const bg = SETTINGS[setting];
  const face = LEADERS[leader];
  const layer = (src) => ({ position: 'absolute', left: 0, top: 0, width: '100%', height: '100%',
    backgroundImage: `url(${src})`, backgroundSize: '100% 100%', backgroundPosition: '0 0',
    backgroundRepeat: 'no-repeat', imageRendering: 'pixelated' });
  // 40/72 and 32/72 of the illustration, so the shade scales with the instance (2x = top 80, height 64).
  const shade = { position: 'absolute', left: 0, top: '55.5556%', width: '100%', height: '44.4444%',
    backgroundImage: 'linear-gradient(in oklab 180deg, #00000000 0%, #00000066 100%)' };
  return (
    <div layer-name="leader-illustration" style={{ position: 'relative', width: 120, height: 72, overflow: 'hidden', flexShrink: 0 }} $id="a">
      {bg ? <div layer-name="Background" style={layer(bg)} $id="b" /> : null}
      {bg ? <div layer-name="Shade" style={shade} $id="d" /> : null}
      {face ? <div layer-name="Portrait" style={layer(face)} $id="c" /> : null}
    </div>
  );
}
