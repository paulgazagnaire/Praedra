// To add a setting: upload its 120x72 opaque PNG to this file, then add one option to the `setting` type below
// and one line `Name: '<image URL>',` to SETTINGS. It then shows in the Setting dropdown of every instance.
export default function LeaderIllustration({
  portrait = 'https://app.paper.design/file-assets/01M4XB1NAX45Y7V9FT3DQMTQK1/0NB17Q44A4KCZ9TR1QF8WPRGV6.png',
  setting = 'ShipWindow',
}: {
  /** The leader on a transparent background, 120x72 PNG. Drawn on top of the setting.
   * @control image */
  portrait?: string;
  /** The background behind the leader. None leaves it transparent (portrait only).
   * @option None None
   * @option ShipWindow Ship window
   * @option ShipWindowMoving Ship window, moving
   * @option City City
   * @option Office Office */
  setting?: 'None' | 'ShipWindow' | 'ShipWindowMoving' | 'City' | 'Office';
}) {
  const SETTINGS = {
    None: '',
    ShipWindow: 'https://app.paper.design/file-assets/01M4XB1NAX45Y7V9FT3DQMTQK1/6KP96WRHRPC78CQAG5MGFJXYB8.png',
    ShipWindowMoving: 'https://app.paper.design/file-assets/01M4XB1NAX45Y7V9FT3DQMTQK1/3M87B5784D2B7NSTEYZFM5BEMQ.png',
    City: 'https://app.paper.design/file-assets/01M4XB1NAX45Y7V9FT3DQMTQK1/6Q6TEKSMS2X7CBZ7H5GHXMMWA0.png',
    Office: 'https://app.paper.design/file-assets/01M4XB1NAX45Y7V9FT3DQMTQK1/0K3T4RRXVJ3M8APXG1MHQJNND8.png',
  };
  const bg = SETTINGS[setting];
  const layer = (src) => ({ position: 'absolute', left: 0, top: 0, width: '100%', height: '100%',
    backgroundImage: `url(${src})`, backgroundSize: '100% 100%', backgroundPosition: '0 0',
    backgroundRepeat: 'no-repeat', imageRendering: 'pixelated' });
  return (
    <div layer-name="leader-illustration" style={{ position: 'relative', width: 120, height: 72, overflow: 'hidden', flexShrink: 0 }} $id="a">
      {bg ? <div layer-name="Background" style={layer(bg)} $id="b" /> : null}
      {portrait ? <div layer-name="Portrait" style={layer(portrait)} $id="c" /> : null}
    </div>
  );
}
