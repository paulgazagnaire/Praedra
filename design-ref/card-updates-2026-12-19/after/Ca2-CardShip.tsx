export default function CardShip({
  name = "Edict",
  fighters = 6,
  fightersMax = 12,
  troops = 4,
  troopsMax = 9,
  hull = 5000,
  hullMax = 5000,
  picture = (
    <div layer-name="game-icon-ship-edict" style={{ boxSizing: 'border-box', height: '32px', overflow: 'visible', position: 'relative', width: '64px' }} $id="a">
      <div style={{ backgroundColor: '#C5DDE7', boxSizing: 'border-box', height: '2px', left: '8px', position: 'absolute', top: '4px', width: '2px' }} $id="b" />
      <div style={{ backgroundColor: '#A9CFE5', boxSizing: 'border-box', height: '2px', left: '10px', position: 'absolute', top: '4px', width: '4px' }} $id="c" />
      <div style={{ backgroundColor: '#A9CFE5', boxSizing: 'border-box', height: '2px', left: '8px', position: 'absolute', top: '6px', width: '2px' }} $id="d" />
      <div style={{ backgroundColor: '#70A8DA', boxSizing: 'border-box', height: '2px', left: '10px', position: 'absolute', top: '6px', width: '4px' }} $id="e" />
      <div style={{ backgroundColor: '#A9CFE5', boxSizing: 'border-box', height: '2px', left: '2px', position: 'absolute', top: '8px', width: '6px' }} $id="f" />
      <div style={{ backgroundColor: '#70A8DA', boxSizing: 'border-box', height: '2px', left: '8px', position: 'absolute', top: '8px', width: '6px' }} $id="g" />
      <div style={{ backgroundColor: '#A9CFE5', boxSizing: 'border-box', height: '2px', left: '14px', position: 'absolute', top: '8px', width: '48px' }} $id="h" />
      <div style={{ backgroundColor: '#A9CFE5', boxSizing: 'border-box', height: '2px', left: '2px', position: 'absolute', top: '10px', width: '2px' }} $id="i" />
      <div style={{ backgroundColor: '#70A8DA', boxSizing: 'border-box', height: '2px', left: '4px', position: 'absolute', top: '10px', width: '54px' }} $id="j" />
      <div style={{ backgroundColor: '#2D5188', boxSizing: 'border-box', height: '2px', left: '58px', position: 'absolute', top: '10px', width: '4px' }} $id="k" />
      <div style={{ backgroundColor: '#A9CFE5', boxSizing: 'border-box', height: '2px', left: '2px', position: 'absolute', top: '12px', width: '2px' }} $id="l" />
      <div style={{ backgroundColor: '#70A8DA', boxSizing: 'border-box', height: '2px', left: '4px', position: 'absolute', top: '12px', width: '54px' }} $id="m" />
      <div style={{ backgroundColor: '#A9CFE5', boxSizing: 'border-box', height: '2px', left: '2px', position: 'absolute', top: '14px', width: '2px' }} $id="n" />
      <div style={{ backgroundColor: '#70A8DA', boxSizing: 'border-box', height: '2px', left: '4px', position: 'absolute', top: '14px', width: '50px' }} $id="o" />
      <div style={{ backgroundColor: '#2D5188', boxSizing: 'border-box', height: '2px', left: '54px', position: 'absolute', top: '14px', width: '4px' }} $id="p" />
      <div style={{ backgroundColor: '#A9CFE5', boxSizing: 'border-box', height: '2px', left: '2px', position: 'absolute', top: '16px', width: '2px' }} $id="q" />
      <div style={{ backgroundColor: '#70A8DA', boxSizing: 'border-box', height: '2px', left: '4px', position: 'absolute', top: '16px', width: '46px' }} $id="r" />
      <div style={{ backgroundColor: '#2D5188', boxSizing: 'border-box', height: '2px', left: '50px', position: 'absolute', top: '16px', width: '4px' }} $id="s" />
      <div style={{ backgroundColor: '#A9CFE5', boxSizing: 'border-box', height: '2px', left: '2px', position: 'absolute', top: '18px', width: '2px' }} $id="t" />
      <div style={{ backgroundColor: '#70A8DA', boxSizing: 'border-box', height: '2px', left: '4px', position: 'absolute', top: '18px', width: '40px' }} $id="u" />
      <div style={{ backgroundColor: '#2D5188', boxSizing: 'border-box', height: '2px', left: '44px', position: 'absolute', top: '18px', width: '10px' }} $id="v" />
      <div style={{ backgroundColor: '#2D5188', boxSizing: 'border-box', height: '2px', left: '2px', position: 'absolute', top: '20px', width: '2px' }} $id="w" />
      <div style={{ backgroundColor: '#70A8DA', boxSizing: 'border-box', height: '2px', left: '4px', position: 'absolute', top: '20px', width: '36px' }} $id="x" />
      <div style={{ backgroundColor: '#2D5188', boxSizing: 'border-box', height: '2px', left: '40px', position: 'absolute', top: '20px', width: '10px' }} $id="y" />
      <div style={{ backgroundColor: '#2D5188', boxSizing: 'border-box', height: '2px', left: '2px', position: 'absolute', top: '22px', width: '42px' }} $id="z" />
      <div style={{ backgroundColor: '#2D5188', boxSizing: 'border-box', height: '2px', left: '4px', position: 'absolute', top: '24px', width: '36px' }} $id="A" />
    </div>
  ),
}: {
  /** Ship class name. */
  name?: string;
  /** Fighters aboard. */
  fighters?: number;
  /** Fighter capacity. */
  fightersMax?: number;
  /** Troops aboard. */
  troops?: number;
  /** Troop capacity. */
  troopsMax?: number;
  /** Current hull, left of the slash. */
  hull?: number;
  /** Full hull, right of the slash. */
  hullMax?: number;
  /** The pixel ship, centred in the 120 x 72 picture box. */
  picture?: JSX.Element;
}) {
  return (
    <div layer-name="card-ship" style={{ alignItems: 'center', backgroundColor: '#0C0F17', borderColor: '#182139', borderRadius: '2px', borderStyle: 'solid', borderWidth: '1px', boxSizing: 'border-box', display: 'flex', flexDirection: 'column', fontSynthesis: 'none', gap: 8, MozOsxFontSmoothing: 'grayscale', overflowWrap: 'anywhere', paddingBottom: '8px', paddingInline: '4px', paddingTop: '3px', WebkitFontSmoothing: 'antialiased', width: '128px' }} $id="B">
      <div layer-name="picture" style={{ alignContent: 'center', backgroundColor: '#242424', boxSizing: 'border-box', flexShrink: 0, height: '72px', justifyItems: 'center', width: '120px' }} $id="C">
        {picture}
      </div>
      <div layer-name="info" style={{ alignItems: 'start', alignSelf: 'stretch', boxSizing: 'border-box', display: 'flex', flexDirection: 'column', paddingInline: '8px' }} $id="D">
        <div layer-name="name-row" style={{ alignItems: 'center', boxSizing: 'border-box', display: 'flex', gap: 8 }} $id="aZ">
          <div layer-name="icon-tile-arrow-right-words" style={{ boxSizing: 'border-box', flexShrink: 0, height: '10px', overflow: 'visible', position: 'relative', width: '6px' }} $id="ba">
            <div style={{ backgroundColor: '#A1ADCE', boxSizing: 'border-box', height: '2px', left: '0px', position: 'absolute', top: '0px', width: '2px' }} $id="bb" />
            <div style={{ backgroundColor: '#A1ADCE', boxSizing: 'border-box', height: '2px', left: '0px', position: 'absolute', top: '2px', width: '4px' }} $id="bc" />
            <div style={{ backgroundColor: '#A1ADCE', boxSizing: 'border-box', height: '2px', left: '0px', position: 'absolute', top: '4px', width: '6px' }} $id="bd" />
            <div style={{ backgroundColor: '#A1ADCE', boxSizing: 'border-box', height: '2px', left: '0px', position: 'absolute', top: '6px', width: '4px' }} $id="be" />
            <div style={{ backgroundColor: '#A1ADCE', boxSizing: 'border-box', height: '2px', left: '0px', position: 'absolute', top: '8px', width: '2px' }} $id="bf" />
          </div>
          <div layer-name="name" style={{ boxSizing: 'border-box', color: '#B8C2E0', flexShrink: 0, fontFamily: '"PixelOperator", "Pixel Operator", system-ui', fontSize: '16px', lineHeight: '20px', whiteSpace: 'pre', width: 'max-content' }} $id="E">{name}</div>
        </div>
        <div layer-name="stats" style={{ alignItems: 'start', alignSelf: 'stretch', boxSizing: 'border-box', display: 'flex', flexDirection: 'column' }} $id="F">
          <div layer-name="squadrons" style={{ alignItems: 'start', alignSelf: 'stretch', boxSizing: 'border-box', display: 'flex', justifyContent: 'space-between' }} $id="H">
            <div layer-name="squadrons-label" style={{ boxSizing: 'border-box', color: '#54638A', flexShrink: 0, fontFamily: '"PixelOperator", "Pixel Operator", system-ui', fontSize: '16px', lineHeight: '20px', whiteSpace: 'pre', width: 'max-content' }} $id="bg">Squadrons</div>
            <div layer-name="fighters" style={{ boxSizing: 'border-box', color: '#B8C2E0', flexShrink: 0, fontFamily: '"PixelOperator", "Pixel Operator", system-ui', fontSize: '16px', lineHeight: '20px', whiteSpace: 'pre', width: 'max-content' }} $id="aj">{`${fighters}/${fightersMax}`}</div>
          </div>
          <div layer-name="troops-group" style={{ alignItems: 'start', alignSelf: 'stretch', boxSizing: 'border-box', display: 'flex', justifyContent: 'space-between' }} $id="ak">
            <div layer-name="troops-group-label" style={{ boxSizing: 'border-box', color: '#54638A', flexShrink: 0, fontFamily: '"PixelOperator", "Pixel Operator", system-ui', fontSize: '16px', lineHeight: '20px', whiteSpace: 'pre', width: 'max-content' }} $id="bh">Troops</div>
            <div layer-name="troops" style={{ boxSizing: 'border-box', color: '#B8C2E0', flexShrink: 0, fontFamily: '"PixelOperator", "Pixel Operator", system-ui', fontSize: '16px', lineHeight: '20px', whiteSpace: 'pre', width: 'max-content' }} $id="aV">{`${troops}/${troopsMax}`}</div>
          </div>
          <div layer-name="hull-group" style={{ alignItems: 'start', alignSelf: 'stretch', boxSizing: 'border-box', display: 'flex', justifyContent: 'space-between' }} $id="aW">
            <div layer-name="hull-group-label" style={{ boxSizing: 'border-box', color: '#54638A', flexShrink: 0, fontFamily: '"PixelOperator", "Pixel Operator", system-ui', fontSize: '16px', lineHeight: '20px', whiteSpace: 'pre', width: 'max-content' }} $id="bi">Hull</div>
            <div layer-name="hull" style={{ boxSizing: 'border-box', color: '#B8C2E0', flexShrink: 0, fontFamily: '"PixelOperator", "Pixel Operator", system-ui', fontSize: '16px', lineHeight: '20px', whiteSpace: 'pre', width: 'max-content' }} $id="aX">{`${hull}/${hullMax}`}</div>
          </div>
        </div>
      </div>
    </div>
  );
}
