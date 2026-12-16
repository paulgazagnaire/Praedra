import LeaderIllustration from 'paper:components/Ca3';

<div layer-name="test-gradient" style={{ boxSizing: 'border-box', position: 'relative', width: 120, height: 72 }}>
  <LeaderIllustration layer-name="cassia-city" portrait="https://app.paper.design/file-assets/01M4XB1NAX45Y7V9FT3DQMTQK1/0NB17Q44A4KCZ9TR1QF8WPRGV6.png" setting="Office" />
  <div layer-name="Rectangle" style={{ backgroundImage: 'linear-gradient(in oklab 180deg, #00000000 0%, #00000066 100%)', boxSizing: 'border-box', height: '32px', left: 0, position: 'absolute', top: 40, width: '120px' }} />
  <LeaderIllustration layer-name="cassia-no-background" portrait="https://app.paper.design/file-assets/01M4XB1NAX45Y7V9FT3DQMTQK1/0NB17Q44A4KCZ9TR1QF8WPRGV6.png" setting="None" />
</div>
// Computed styles of the gradient rectangle: left 0, top 40, width 120px, height 32px, position absolute,
// backgroundImage linear-gradient(in oklab 180deg, #00000000 0%, #00000066 100%). No blend mode, no opacity set.
