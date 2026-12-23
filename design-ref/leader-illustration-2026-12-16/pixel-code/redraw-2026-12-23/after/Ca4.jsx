import LeaderIllustration from 'paper:components/Ca3';

// Built from Paul's "card-leader" frame (UIs---V2--human, 2026-12-17). Drawn entirely in code: the picture is
// LeaderIllustration (pixel art as SVG paths), the name is live text. No images, URLs or data URIs anywhere.
// 2026-12-19 (Paul's card-leader-reference): every card is 128 x 133. The name area is a fixed 40 px (two 20 px lines);
// one-line names are centred in it.
// 2026-12-20 (Paul): onMission shows an hourglass in the same corner box as injured. With both on, the hourglass keeps
// the corner and the injured box moves 36 px left.
// 2026-12-23: every portrait is in LeaderIllustration again (all redrawn).
const NAMES = {
  CassiaRavilla: 'Cassia\nRavilla',
  LucanMordant: 'Lucan\nMordant',
  DecimusVaro: 'Decimus\nVaro',
  IlianVenia: 'Ilian\nVenia',
  QuintusFerro: 'Quintus\nFerro',
  JuniaArca: 'Junia\nArca',
  SpuriusCato: 'Spurius\nCato',
  HostiliaSaxa: 'Hostilia\nSaxa',
  FidelisCensor: 'Fidelis\nCensor',
  AureliaQuell: 'Aurelia\nQuell',
  Colonel8812: 'Colonel\n8812',
  ConstansOrdo: 'Constans\nOrdo',
  TerminusRade: 'Terminus\nRade',
  PerpetuaStabil: 'Perpetua\nStabil',
  CyprianGalena: 'Cyprian\nGalena',
  TulliaCinnabar: 'Tullia\nCinnabar',
  PlacidaRen: 'Placida\nRen',
  PythiaKallos: 'Pythia\nKallos',
  MantisDoran: 'Mantis\nDoran',
  DaedalaVoss: 'Daedala\nVoss',
  Nine: 'Nine',
  LucrioVance: 'Lucrio\nVance',
  ClementiaNoll: 'Clementia\nNoll',
  Lethe: 'Lethe',
  Obol: 'Obol',
  Usura: 'Usura',
  Mora: 'Mora',
  Damnum: 'Damnum',
  Pignus: 'Pignus',
  TheChair: 'The Chair',
  MaeAbara: 'Mae\nAbara',
  Ledger: 'Ledger',
  Nobody: 'Nobody',
  Midwife: 'Midwife',
  Keth: 'Keth',
  FortyOne: 'Forty-One',
  Foreman: 'Foreman',
  OtiVarsk: 'Oti\nVarsk',
  OldDebt: 'Old\nDebt',
  SisterWake: 'Sister\nWake',
  JuneHalvey: 'June\nHalvey',
  OzGantry: 'Oz\nGantry',
  MaraKeel: 'Mara\nKeel',
  DayAfter: 'Day\nAfter',
  Static: 'Static',
  RowanFurrow: 'Rowan\nFurrow',
  Kettle: 'Kettle',
  TayLinnet: 'Tay\nLinnet',
  Isse: 'Isse',
  Jackdaw: 'Jackdaw',
  Sefa: 'Sefa',
  Gran: 'Gran',
  BrotherNail: 'Brother\nNail',
  IdaHush: 'Ida\nHush',
  PipOkkel: 'Pip\nOkkel',
  AnselBatten: 'Ansel\nBatten',
  NikanSev: 'Nikan\nSev',
  IvesHart: 'Ives\nHart',
  RyBastow: 'Ry\nBastow',
  TaviVarsk: 'Tavi\nVarsk',
  MatThistle: 'Mat\nThistle',
  Sunday: 'Sunday',
  Wick: 'Wick',
  VessaLisk: 'Vessa\nLisk',
  Ushe: 'Ushe',
};

export default function CardLeader({
  leader = 'CassiaRavilla',
  setting = 'ShipWindow',
  name = NAMES[leader] || '',
  injured = false,
  onMission = false,
}: {
  /** The leader drawn in the picture. Also sets the default name.
   * @option CassiaRavilla Cassia Ravilla
   * @option LucanMordant Lucan Mordant
   * @option DecimusVaro Decimus Varo
   * @option IlianVenia Ilian Venia
   * @option QuintusFerro Quintus Ferro
   * @option JuniaArca Junia Arca
   * @option SpuriusCato Spurius Cato
   * @option HostiliaSaxa Hostilia Saxa
   * @option FidelisCensor Fidelis Censor
   * @option AureliaQuell Aurelia Quell
   * @option Colonel8812 Colonel 8812
   * @option ConstansOrdo Constans Ordo
   * @option TerminusRade Terminus Rade
   * @option PerpetuaStabil Perpetua Stabil
   * @option CyprianGalena Cyprian Galena
   * @option TulliaCinnabar Tullia Cinnabar
   * @option PlacidaRen Placida Ren
   * @option PythiaKallos Pythia Kallos
   * @option MantisDoran Mantis Doran
   * @option DaedalaVoss Daedala Voss
   * @option Nine Nine
   * @option LucrioVance Lucrio Vance
   * @option ClementiaNoll Clementia Noll
   * @option Lethe Lethe
   * @option Obol Obol
   * @option Usura Usura
   * @option Mora Mora
   * @option Damnum Damnum
   * @option Pignus Pignus
   * @option TheChair The Chair
   * @option MaeAbara Mae Abara
   * @option Ledger Ledger
   * @option Nobody Nobody
   * @option Midwife Midwife
   * @option Keth Keth
   * @option FortyOne Forty-One
   * @option Foreman Foreman
   * @option OtiVarsk Oti Varsk
   * @option OldDebt Old Debt
   * @option SisterWake Sister Wake
   * @option JuneHalvey June Halvey
   * @option OzGantry Oz Gantry
   * @option MaraKeel Mara Keel
   * @option DayAfter Day After
   * @option Static Static
   * @option RowanFurrow Rowan Furrow
   * @option Kettle Kettle
   * @option TayLinnet Tay Linnet
   * @option Isse Isse
   * @option Jackdaw Jackdaw
   * @option Sefa Sefa
   * @option Gran Gran
   * @option BrotherNail Brother Nail
   * @option IdaHush Ida Hush
   * @option PipOkkel Pip Okkel
   * @option AnselBatten Ansel Batten
   * @option NikanSev Nikan Sev
   * @option IvesHart Ives Hart
   * @option RyBastow Ry Bastow
   * @option TaviVarsk Tavi Varsk
   * @option MatThistle Mat Thistle
   * @option Sunday Sunday
   * @option Wick Wick
   * @option VessaLisk Vessa Lisk
   * @option Ushe Ushe */
  leader?: 'CassiaRavilla' | 'LucanMordant' | 'DecimusVaro' | 'IlianVenia' | 'QuintusFerro' | 'JuniaArca' | 'SpuriusCato' | 'HostiliaSaxa' | 'FidelisCensor' | 'AureliaQuell' | 'Colonel8812' | 'ConstansOrdo' | 'TerminusRade' | 'PerpetuaStabil' | 'CyprianGalena' | 'TulliaCinnabar' | 'PlacidaRen' | 'PythiaKallos' | 'MantisDoran' | 'DaedalaVoss' | 'Nine' | 'LucrioVance' | 'ClementiaNoll' | 'Lethe' | 'Obol' | 'Usura' | 'Mora' | 'Damnum' | 'Pignus' | 'TheChair' | 'MaeAbara' | 'Ledger' | 'Nobody' | 'Midwife' | 'Keth' | 'FortyOne' | 'Foreman' | 'OtiVarsk' | 'OldDebt' | 'SisterWake' | 'JuneHalvey' | 'OzGantry' | 'MaraKeel' | 'DayAfter' | 'Static' | 'RowanFurrow' | 'Kettle' | 'TayLinnet' | 'Isse' | 'Jackdaw' | 'Sefa' | 'Gran' | 'BrotherNail' | 'IdaHush' | 'PipOkkel' | 'AnselBatten' | 'NikanSev' | 'IvesHart' | 'RyBastow' | 'TaviVarsk' | 'MatThistle' | 'Sunday' | 'Wick' | 'VessaLisk' | 'Ushe';
  /** The background behind the leader. None leaves it transparent (portrait only).
   * @option None None
   * @option ShipWindow Ship window
   * @option ShipWindowMoving Ship window, moving
   * @option City City
   * @option Office Office
   * @option Hospital Hospital
   * @option Captured Captured */
  setting?: 'None' | 'ShipWindow' | 'ShipWindowMoving' | 'City' | 'Office' | 'Hospital' | 'Captured';
  /** Name under the picture. Defaults to the leader's name on two lines; a line break splits it. */
  name?: string;
  /** Shows the injured icon in the bottom-right corner of the picture.
   * @label Injured */
  injured?: boolean;
  /** Shows the hourglass in the bottom-right corner of the picture. The injured icon moves to its left when both are on.
   * @label On a mission */
  onMission?: boolean;
}) {
  return (
    <div layer-name="card-leader" style={{ alignItems: 'center', backgroundColor: '#0C0F17', borderColor: '#182139', borderRadius: '2px', borderStyle: 'solid', borderWidth: '1px', boxSizing: 'border-box', display: 'flex', flexDirection: 'column', fontSize: '12px', fontSynthesis: 'none', gap: 8, lineHeight: '16px', MozOsxFontSmoothing: 'grayscale', overflowWrap: 'anywhere', paddingBottom: '8px', paddingInline: '4px', paddingTop: '3px', WebkitFontSmoothing: 'antialiased', width: '128px', ...(injured || onMission ? { position: 'relative' } : {}) }} $id="a">
      <LeaderIllustration layer-name="picture" leader={leader} setting={setting} shade={60} style={{ borderRadius: '1px' }} $id="b" />
      <div layer-name="name" style={{ alignContent: 'unsafe center', alignSelf: 'stretch', boxSizing: 'border-box', color: '#B8C2E0', flexShrink: 0, fontFamily: '"PixelOperator", "Pixel Operator", system-ui', fontSize: '16px', height: '40px', lineHeight: '20px', textAlign: 'center', whiteSpace: 'pre-wrap' }} $id="c">{name}</div>
      {injured ? (
        <div layer-name="icon-leaders-injured-good" style={{ backgroundColor: '#0C0F17B3', borderRadius: '1px', boxSizing: 'border-box', height: '32px', left: onMission ? '51px' : '87px', overflow: 'visible', position: 'absolute', top: '39px', width: '32px' }} $id="d">
          <div style={{ backgroundColor: '#6DBA8D', boxSizing: 'border-box', height: '6px', left: '18px', position: 'absolute', top: '4px', width: '2px' }} $id="e" />
          <div style={{ backgroundColor: '#6DBA8D', boxSizing: 'border-box', height: '8px', left: '16px', position: 'absolute', top: '10px', width: '2px' }} $id="f" />
          <div style={{ backgroundColor: '#6DBA8D', boxSizing: 'border-box', height: '12px', left: '20px', position: 'absolute', top: '10px', width: '2px' }} $id="g" />
          <div style={{ backgroundColor: '#6DBA8D', boxSizing: 'border-box', height: '2px', left: '10px', position: 'absolute', top: '12px', width: '2px' }} $id="h" />
          <div style={{ backgroundColor: '#6DBA8D', boxSizing: 'border-box', height: '2px', left: '8px', position: 'absolute', top: '14px', width: '4px' }} $id="i" />
          <div style={{ backgroundColor: '#6DBA8D', boxSizing: 'border-box', height: '2px', left: '8px', position: 'absolute', top: '16px', width: '2px' }} $id="j" />
          <div style={{ backgroundColor: '#6DBA8D', boxSizing: 'border-box', height: '2px', left: '12px', position: 'absolute', top: '16px', width: '2px' }} $id="k" />
          <div style={{ backgroundColor: '#6DBA8D', boxSizing: 'border-box', height: '2px', left: '2px', position: 'absolute', top: '18px', width: '6px' }} $id="l" />
          <div style={{ backgroundColor: '#6DBA8D', boxSizing: 'border-box', height: '2px', left: '12px', position: 'absolute', top: '18px', width: '4px' }} $id="m" />
          <div style={{ backgroundColor: '#6DBA8D', boxSizing: 'border-box', height: '2px', left: '24px', position: 'absolute', top: '18px', width: '6px' }} $id="n" />
          <div style={{ backgroundColor: '#6DBA8D', boxSizing: 'border-box', height: '4px', left: '14px', position: 'absolute', top: '20px', width: '2px' }} $id="o" />
          <div style={{ backgroundColor: '#6DBA8D', boxSizing: 'border-box', height: '2px', left: '24px', position: 'absolute', top: '20px', width: '2px' }} $id="p" />
          <div style={{ backgroundColor: '#6DBA8D', boxSizing: 'border-box', height: '2px', left: '22px', position: 'absolute', top: '22px', width: '4px' }} $id="q" />
          <div style={{ backgroundColor: '#6DBA8D', boxSizing: 'border-box', height: '6px', left: '22px', position: 'absolute', top: '24px', width: '2px' }} $id="r" />
        </div>
      ) : null}
      {onMission ? (
        <div layer-name="icon-leaders-on-mission" style={{ backgroundColor: '#0C0F17B3', borderRadius: '1px', boxSizing: 'border-box', height: '32px', left: '87px', overflow: 'visible', position: 'absolute', top: '39px', width: '32px' }} $id="s">
          <svg layer-name="hourglass" width="32" height="32" viewBox="0 0 16 16" shapeRendering="crispEdges" style={{ height: '32px', left: '0px', position: 'absolute', top: '0px', width: '32px' }} $id="t">
            <path fill="#3F4E78" d="M12 2h1v1h-1zM12 3h1v1h-1zM10 4h2v1h-2zM9 5h2v1h-2zM9 6h1v1h-1zM8 7h1v1h-1zM8 8h1v1h-1zM12 13h1v1h-1zM3 14h10v1h-10z" $id="u" />
            <path fill="#A1ADCE" d="M4 2h3v1h-3zM8 2h4v1h-4zM4 3h8v1h-8zM5 4h5v1h-5zM6 5h3v1h-3zM7 6h2v1h-2zM7 12h2v1h-2zM5 13h6v1h-6z" $id="v" />
            <path fill="#B6BED8" d="M2 1h12v1h-12zM3 2h1v1h-1zM7 2h1v1h-1zM3 3h1v1h-1zM4 4h1v1h-1zM5 5h1v1h-1zM6 6h1v1h-1zM7 7h1v1h-1zM7 8h1v1h-1zM6 9h1v1h-1zM9 9h1v1h-1zM5 10h1v1h-1zM10 10h1v1h-1zM4 11h1v1h-1zM7 11h2v1h-2zM11 11h1v1h-1zM3 12h1v1h-1zM5 12h2v1h-2zM9 12h2v1h-2zM12 12h1v1h-1zM3 13h2v1h-2zM11 13h1v1h-1zM2 14h1v1h-1zM13 14h1v1h-1z" $id="w" />
          </svg>
        </div>
      ) : null}
    </div>
  );
}
