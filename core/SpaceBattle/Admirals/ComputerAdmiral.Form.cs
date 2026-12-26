namespace Praedra.Core.SpaceBattle;

/// <summary>
/// This part: a line that lies still and lets it come. From the front all their guns reach whoever comes, so it forms up beside the end of the line where the fewest of them do, and takes one
/// ship after the other from there. Whoever moves his ships has it back in an ordinary fight. rule: m7-space-battle §30.12
/// </summary>
public sealed partial class ComputerAdmiral
{
    private static int T(string n, int d) => int.TryParse(Environment.GetEnvironmentVariable(n), out int v) ? v : d;
    private static readonly int LookS = T("LOOKS", 30), FormS = T("FORMS", 150);    // so long it looks for such an end, out of their reach, before it goes straight in; and so long at most until all of its ships are there
    private static readonly int EndPercent = T("ENDP", 60);             // of their guns, by cost: an end that more of them reach is no end worth the way
    private const int Sides = 16;                  // it looks at so many ways to come at each of them
    private const int Abreast = 4;                 // more than so many stand in two rows, or the ends of its own line are in their reach
    private const long RowMm = 1_100_000;
    private const long FormSpareMm = 400_000;      // so far out of the reach of all of them it forms up
    private const long FormStepMm = 100_000, FormFarMm = 9_000_000;
    private const long FormedMm = 700_000;         // this near to his place a ship counts as there
    private static readonly int WayPerPoint = T("WAYP", 20);             // metres of way that weigh as much as a thousandth of their guns: of two ends that are as good it takes the nearer one

    private int _formsAt = -1, _lineOf, _end = -1; // since when it forms up, against how many big ships, and which of them it takes first
    private bool _formed, _rolls, _weak;           // it has been there; now all of its big ships go for one of theirs, then for the next; and whether it has found such an end

    /// <summary>True while it forms up: until then nobody goes in.</summary>
    private bool Forms()
    {
        if (!_d.AtTheEnd || Defends || Goal != null || Prey || Plan == AdmiralPlan.Raid) return false;
        var line = _p.Foes.Where(f => !f.Class.Small).ToList(); // whoever it has not seen yet is taken to lie where he came out, as the others do
        bool still = line.Exists(f => f.StillFrom >= 0) && !line.Exists(f => f.SeenAt > 0 && f.StillFrom < 0);
        if (_rolls) { _rolls = still; return false; }
        if (_formed) return false;
        var ships = _p.Big.Where(s => !Picture.Drifts(s)).ToList();
        if (!still || ships.Count < 2) return Done(false); // the stronger side too: with one of them in sight and three behind him everybody thinks he is the stronger one
        if (_formsAt < 0 || _lineOf != line.Count || _p.Foe(_end) == null)
        {
            if (_formsAt < 0) _formsAt = _p.Tick;
            _lineOf = line.Count; _sentTo.Clear(); _flank.Clear();
            if (!WeakEnd(ships, line)) return Done(false);
        }
        int since = (_p.Tick - _formsAt) / 10;
        if (!_weak && since > LookS) return Done(false);
        for (int row = 0; row * Abreast < ships.Count; row++) Line(ships.Skip(row * Abreast).Take(Abreast).ToList(), -row * RowMm, 0);
        Screen(-ScoutAheadMm);
        if (!_weak || since <= FormS && ships.Exists(s => !_sentTo.TryGetValue(s.Id, out var to) || Picture.Far(s.Motion, to) >= FormedMm)) return true;
        return Done(true);

        bool Done(bool goes)
        {
            if (_formsAt < 0) return false;
            (_formed, _rolls, _formsAt) = (true, goes, -1);
            if (goes) { _at = _end; _story.Add($"{_p.Tick / 10} AtTheEnd {_say}"); }
            _sentTo.Clear(); _toldAt.Clear(); // nobody is bound to his place in the line
            return false;
        }
    }
    string _say = "";

    /// <summary>The ship of theirs, and the side of it, where the fewest of their guns reach whoever stands within good range of it. It lays its way from outside their reach to that ship.</summary>
    private bool WeakEnd(List<ShipView> ships, List<Known> line)
    {
        var from = Picture.Middle(ships.Select(s => s.Motion));
        long all = Math.Max(1, line.Sum(f => (long)f.Class.Cost)), near = ships.Min(s => (long)s.Class.GoodRangeMm), wide = (Math.Min(Abreast, ships.Count) - 1) * BesideMm / 2, best = long.MaxValue;
        foreach (var f in line)
            for (int k = 0; k < Sides; k++)
            {
                int h = SpaceMath.Turn / Sides * k;
                // so far out from it, and so far aside: its own line stands across the way in
                (long X, long Y) Out(long d, long aside = 0) => (f.M.Xmm + SpaceMath.Scale(d, SpaceMath.Sin(h)) + SpaceMath.Scale(aside, SpaceMath.Cos(h)), f.M.Ymm + SpaceMath.Scale(d, SpaceMath.Cos(h)) - SpaceMath.Scale(aside, SpaceMath.Sin(h)));
                long Guns(long d) => new[] { -wide, 0, wide }.Sum(aside => line.Where(x => Picture.Far(x.M, Out(d, aside)) <= x.Class.LongReachMm).Sum(x => (long)x.Class.Cost)) * 1000 / (3 * all);
                if (!Free(ships[0].Class, Out(near))) continue;
                long far = near;
                while (far < FormFarMm && line.Exists(x => Picture.Far(x.M, Out(far)) < x.Class.LongReachMm + FormSpareMm)) far += FormStepMm;
                var form = Out(far);
                if (SpaceMath.Length(form.X, form.Y) > _p.View.Scene.RadiusMm - 2 * EdgeSpareMm) continue;
                long guns = Guns(near), costs = guns + SpaceMath.Length(form.X - from.X, form.Y - from.Y) / 1000 / WayPerPoint;
                if (costs >= best) continue;
                best = costs; _end = f.Id; _weak = guns <= EndPercent * 10; Aim(form, (f.M.Xmm, f.M.Ymm)); _say = $"{f.Class.Name} {k} {guns} {costs}";
            }
        return best < long.MaxValue;
    }
}
