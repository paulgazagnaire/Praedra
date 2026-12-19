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
  /** The pixel ship shown in the dark box. */
  picture?: JSX.Element;
}) {
  return (
    <div layer-name="card-ship" style={{ alignItems: 'center', boxSizing: 'border-box', display: 'flex', flexDirection: 'column', fontSynthesis: 'none', gap: 4, MozOsxFontSmoothing: 'grayscale', overflowWrap: 'anywhere', WebkitFontSmoothing: 'antialiased' }} $id="B">
      <div layer-name="picture" style={{ alignContent: 'center', backgroundColor: '#0C0F17', boxSizing: 'border-box', flexShrink: 0, height: '80px', justifyItems: 'center', width: '136px' }} $id="C">
        {picture}
      </div>
      <div layer-name="info" style={{ alignItems: 'start', alignSelf: 'stretch', boxSizing: 'border-box', display: 'flex', flexDirection: 'column' }} $id="D">
        <div layer-name="name" style={{ alignSelf: 'stretch', boxSizing: 'border-box', color: '#B8C2E0', fontFamily: '"PixelOperator", "Pixel Operator", system-ui', fontSize: '16px', lineHeight: '20px', textAlign: 'center', whiteSpace: 'pre' }} $id="E">{name}</div>
        <div layer-name="stats" style={{ alignItems: 'center', alignSelf: 'stretch', boxSizing: 'border-box', display: 'flex', flexDirection: 'column' }} $id="F">
          <div layer-name="cargo" style={{ alignItems: 'start', boxSizing: 'border-box', display: 'flex', gap: 11, justifyContent: 'space-between', width: '92px' }} $id="G">
            <div layer-name="fighters-group" style={{ alignItems: 'center', boxSizing: 'border-box', display: 'flex', gap: 3 }} $id="H">
            <div layer-name="game-icon-cargo-fighter" style={{ boxSizing: 'border-box', flexShrink: 0, height: '16px', overflow: 'visible', position: 'relative', width: '16px' }} $id="I">
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 5, position: 'absolute', top: 3, width: '1px' }} $id="J" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 6, position: 'absolute', top: 3, width: '1px' }} $id="K" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 5, position: 'absolute', top: 4, width: '1px' }} $id="L" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 6, position: 'absolute', top: 4, width: '1px' }} $id="M" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 7, position: 'absolute', top: 4, width: '1px' }} $id="N" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 6, position: 'absolute', top: 5, width: '1px' }} $id="O" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 7, position: 'absolute', top: 5, width: '1px' }} $id="P" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 8, position: 'absolute', top: 5, width: '1px' }} $id="Q" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 3, position: 'absolute', top: 6, width: '3px' }} $id="R" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 6, position: 'absolute', top: 6, width: '2px' }} $id="S" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 8, position: 'absolute', top: 6, width: '3px' }} $id="T" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '2px', left: 2, position: 'absolute', top: 7, width: '1px' }} $id="U" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '2px', left: 3, position: 'absolute', top: 7, width: '8px' }} $id="V" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '2px', left: 11, position: 'absolute', top: 7, width: '3px' }} $id="W" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 3, position: 'absolute', top: 9, width: '1px' }} $id="X" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 4, position: 'absolute', top: 9, width: '2px' }} $id="Y" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 6, position: 'absolute', top: 9, width: '2px' }} $id="Z" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 8, position: 'absolute', top: 9, width: '3px' }} $id="aa" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 6, position: 'absolute', top: 10, width: '1px' }} $id="ab" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 7, position: 'absolute', top: 10, width: '1px' }} $id="ac" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 8, position: 'absolute', top: 10, width: '1px' }} $id="ad" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 5, position: 'absolute', top: 11, width: '1px' }} $id="ae" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 6, position: 'absolute', top: 11, width: '1px' }} $id="af" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 7, position: 'absolute', top: 11, width: '1px' }} $id="ag" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 5, position: 'absolute', top: 12, width: '1px' }} $id="ah" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 6, position: 'absolute', top: 12, width: '1px' }} $id="ai" />
            </div>
              <div layer-name="fighters" style={{ boxSizing: 'border-box', color: '#54638A', flexShrink: 0, fontFamily: '"PixelOperator", "Pixel Operator", system-ui', fontSize: '16px', lineHeight: '20px', whiteSpace: 'pre', width: 'max-content' }} $id="aj">{`${fighters}/${fightersMax}`}</div>
            </div>
            <div layer-name="troops-group" style={{ alignItems: 'center', boxSizing: 'border-box', display: 'flex', gap: 3 }} $id="ak">
            <div layer-name="game-icon-cargo-regiment" style={{ boxSizing: 'border-box', flexShrink: 0, height: '16px', overflow: 'visible', position: 'relative', width: '16px' }} $id="al">
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 6, position: 'absolute', top: 2, width: '1px' }} $id="am" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 7, position: 'absolute', top: 2, width: '3px' }} $id="an" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 5, position: 'absolute', top: 3, width: '2px' }} $id="ao" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 7, position: 'absolute', top: 3, width: '3px' }} $id="ap" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 10, position: 'absolute', top: 3, width: '1px' }} $id="aq" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 4, position: 'absolute', top: 4, width: '1px' }} $id="ar" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 5, position: 'absolute', top: 4, width: '6px' }} $id="as" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 11, position: 'absolute', top: 4, width: '1px' }} $id="at" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 4, position: 'absolute', top: 5, width: '1px' }} $id="au" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 5, position: 'absolute', top: 5, width: '7px' }} $id="av" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 4, position: 'absolute', top: 6, width: '8px' }} $id="aw" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 5, position: 'absolute', top: 7, width: '2px' }} $id="ax" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 7, position: 'absolute', top: 7, width: '3px' }} $id="ay" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 10, position: 'absolute', top: 7, width: '1px' }} $id="az" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 6, position: 'absolute', top: 8, width: '1px' }} $id="aA" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 7, position: 'absolute', top: 8, width: '2px' }} $id="aB" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 9, position: 'absolute', top: 8, width: '1px' }} $id="aC" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 6, position: 'absolute', top: 8, width: '4px' }} $id="aD" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 4, position: 'absolute', top: 9, width: '8px' }} $id="aE" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 3, position: 'absolute', top: 10, width: '10px' }} $id="aF" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 3, position: 'absolute', top: 11, width: '1px' }} $id="aG" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 4, position: 'absolute', top: 11, width: '1px' }} $id="aH" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 5, position: 'absolute', top: 11, width: '2px' }} $id="aI" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 7, position: 'absolute', top: 11, width: '3px' }} $id="aJ" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 10, position: 'absolute', top: 11, width: '1px' }} $id="aK" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 11, position: 'absolute', top: 11, width: '1px' }} $id="aL" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 12, position: 'absolute', top: 11, width: '1px' }} $id="aM" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 3, position: 'absolute', top: 12, width: '2px' }} $id="aN" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 5, position: 'absolute', top: 12, width: '1px' }} $id="aO" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 6, position: 'absolute', top: 12, width: '2px' }} $id="aP" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 8, position: 'absolute', top: 12, width: '4px' }} $id="aQ" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 12, position: 'absolute', top: 12, width: '1px' }} $id="aR" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 3, position: 'absolute', top: 13, width: '2px' }} $id="aS" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 5, position: 'absolute', top: 13, width: '6px' }} $id="aT" />
              <div style={{ backgroundColor: '#54638A', boxSizing: 'border-box', height: '1px', left: 11, position: 'absolute', top: 13, width: '2px' }} $id="aU" />
            </div>
              <div layer-name="troops" style={{ boxSizing: 'border-box', color: '#54638A', flexShrink: 0, fontFamily: '"PixelOperator", "Pixel Operator", system-ui', fontSize: '16px', lineHeight: '20px', whiteSpace: 'pre', width: 'max-content' }} $id="aV">{`${troops}/${troopsMax}`}</div>
            </div>
          </div>
          <div layer-name="hull-group" style={{ alignItems: 'start', boxSizing: 'border-box', display: 'flex' }} $id="aW">
            <div layer-name="hull" style={{ boxSizing: 'border-box', color: '#54638A', flexShrink: 0, fontFamily: '"PixelOperator", "Pixel Operator", system-ui', fontSize: '16px', lineHeight: '20px', whiteSpace: 'pre', width: 'max-content' }} $id="aX">{String(hull)}</div>
            <div layer-name="hull-max" style={{ boxSizing: 'border-box', color: '#54638A', flexShrink: 0, fontFamily: '"PixelOperator", "Pixel Operator", system-ui', fontSize: '16px', lineHeight: '20px', whiteSpace: 'pre', width: 'max-content' }} $id="aY">{`/${hullMax}`}</div>
          </div>
        </div>
      </div>
    </div>
  );
}
