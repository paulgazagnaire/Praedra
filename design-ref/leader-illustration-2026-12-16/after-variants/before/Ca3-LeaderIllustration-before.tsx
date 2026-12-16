export default function LeaderIllustration({
  portrait = 'https://app.paper.design/file-assets/01M4XB1NAX45Y7V9FT3DQMTQK1/0NB17Q44A4KCZ9TR1QF8WPRGV6.png',
  background = 'https://app.paper.design/file-assets/01M4XB1NAX45Y7V9FT3DQMTQK1/6KP96WRHRPC78CQAG5MGFJXYB8.png',
}: {
  /** The leader on a transparent background, 120x72 PNG. Drawn on top of the background.
   * @control image */
  portrait?: string;
  /** The setting behind the leader, 120x72 opaque PNG. Leave empty for a transparent background (portrait only).
   * @control image */
  background?: string;
}) {
  const layer = (src) => ({ position: 'absolute', left: 0, top: 0, width: '100%', height: '100%',
    backgroundImage: `url(${src})`, backgroundSize: '100% 100%', backgroundPosition: '0 0',
    backgroundRepeat: 'no-repeat', imageRendering: 'pixelated' });
  return (
    <div layer-name="leader-illustration" style={{ position: 'relative', width: 120, height: 72, overflow: 'hidden', flexShrink: 0 }} $id="a">
      {background ? <div layer-name="Background" style={layer(background)} $id="b" /> : null}
      {portrait ? <div layer-name="Portrait" style={layer(portrait)} $id="c" /> : null}
    </div>
  );
}
