using System.Collections.Immutable;
using System.Globalization;
using Praedra.Core.Battle;

namespace Praedra.Core.SpaceBattle;

/// <summary>
/// A big ship that an earlier battle left here: cold, in two parts, as good a cover as a rock. X and Y are thousandths of the field's radius and Heading is in whole degrees, both as the place lies in
/// its own file, so the same list fits the small and the wide field and a place that was turned since. BreakM: where it broke, in metres ahead of its middle; a ship of two hulls breaks between them,
/// and it is metres to starboard. rule: 78-the-campaign-fights §The rules 12, m7-space-battle §33
/// </summary>
public readonly record struct OldWreck(string Class, int X, int Y, int Heading, int BreakM)
{
    /// <summary>So many lie in a place at most: the first ones of the list that fit. rule: 78-the-campaign-fights §The rules 12</summary>
    public const int Most = 6;

    /// <summary>
    /// The weak lines of a class, in metres ahead of its middle: joints, necks, waists, the hole through a Homeward. It breaks at the one next to the wound that did it.
    /// Source: the models, 74-every-ship §C (Death); those of a class that is not here have none, and break at the wound.
    /// </summary>
    private static ReadOnlySpan<int> Weak(string cls) => cls switch
    {
        "Edict" => [-259, -778], "Warrant" => [-89], "Writ" => [12], "Subpoena" => [-150], "Tender" => [-126], "Statute" => [-154], "Decree II" => [44, -133], "Ark" => [100], "Barricade" => [300],
        "Homeward" => [75], "Hauler" => [-44, -108], "Grudge" => [-138], "Nest" => [-100], "Mender" => [105], "Snare" => [43], "Barge" => [-87], "Dodger" => [-30], "Wasp" => [-18], _ => [],
    };
    private const int RakeGapM = 47;                         // a Rake breaks between its two hulls: the pod in the middle stays with the port one. Source: 74-every-ship §C
    private const int WoundBackMilli = -160, WoundAheadMilli = 120; // without a weak line, the wound, but not so near to an end that only a tip comes off. Source: the screen of 74-every-ship §C

    /// <summary>It breaks along its length, not across it.</summary>
    public static bool Lengthwise(string cls) => cls == "Rake";

    /// <summary>Where a ship breaks whose worst wound is so far ahead of its middle, in thousandths of its length. rule: 74-every-ship §C, m7-space-battle §33.5</summary>
    public static int Breaks(SpaceClass c, int wound)
    {
        if (Lengthwise(c.Name)) return RakeGapM;
        int lengthM = c.LengthMm / 1000, at = lengthM * wound / 1000, best = int.MaxValue;
        foreach (int line in Weak(c.Name)) if (best == int.MaxValue || Math.Abs(line - at) < Math.Abs(best - at)) best = line;
        return best != int.MaxValue ? best : Math.Clamp(at, lengthM * WoundBackMilli / 1000, lengthM * WoundAheadMilli / 1000);
    }

    /// <summary>One word, the same in the record of a battle, in a save and on the command line: Decree_II:300:-200:45:-133.</summary>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Class.Replace(' ', '_')}:{X}:{Y}:{Heading}:{BreakM}");

    public static OldWreck Parse(string word) => TryParse(word) ?? throw new FormatException($"'{word}' is no old wreck: class:x:y:heading:break, as in Mandate:300:-200:45:80.");
    /// <summary>Null when it is none.</summary>
    public static OldWreck? TryParse(string word)
    {
        string[] w = word.Split(':');
        var n = new int[4];
        for (int i = 0; i < n.Length; i++) if (w.Length != n.Length + 1 || !int.TryParse(w[i + 1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n[i])) return null;
        return new OldWreck(w[0].Replace('_', ' '), n[0], n[1], n[2], n[3]);
    }

    // ---- as it lies there. rule: m7-space-battle §33.2

    private const int ApartMilli = 120;                      // each part has drifted so much of the ship's length away from the other. DEFAULT
    private const int TwistLeastDegrees = 6, TwistSpread = 15; // and has turned by so much, one to the left and one to the right. DEFAULT
    private const int CirclesMost = 4;                       // of one part

    /// <summary>One of its two parts: its middle and which way it points, how long and how wide it is. Millimetres, millionths of a degree.</summary>
    public readonly record struct Part(long X, long Y, int Heading, long Length, long Width)
    {
        /// <summary>The circles ships steer round, shells stop at and nobody looks through: as wide as the hull, more of them for a longer part.</summary>
        internal IEnumerable<Circle> Circles()
        {
            int n = (int)Math.Clamp((Length + Width - 1) / Width, 1, CirclesMost);
            long r = Math.Max(Width, Length / n) / 2;
            for (int i = 0; i < n; i++)
            {
                long ahead = Length * (2 * i + 1 - n) / (2 * n);
                yield return new Circle(X + SpaceMath.Scale(ahead, SpaceMath.Sin(Heading)), Y + SpaceMath.Scale(ahead, SpaceMath.Cos(Heading)), r);
            }
        }
    }

    /// <summary>The bow and the stern (or the starboard and the port hull) of this wreck in this place, turned and wide as it is.</summary>
    internal (Part One, Part Other) Lies(SpaceGround g, SpaceClass c)
    {
        var (x, y, h) = g.Here(this);
        long wide = c.WidthMm, apart = (long)c.LengthMm * ApartMilli / 1000, at = BreakM * 1000L;
        bool aside = Lengthwise(Class);
        long whole = aside ? wide : c.LengthMm; // what the break divides
        int twist = TwistLeastDegrees + (Math.Abs(X) + Math.Abs(Y) + Math.Abs(Heading)) % TwistSpread, way = (X + Y & 1) == 0 ? 1 : -1; // always the same for the same wreck
        Part Of(int sign)
        {
            long size = whole / 2 - sign * at, off = (at + sign * whole / 2) / 2 + sign * apart;
            var (px, py) = SpaceScene.Off(x, y, h, aside ? off : 0, aside ? 0 : off);
            int turned = SpaceMath.Wrap(h + sign * way * twist * (long)SpaceMath.Degree);
            return aside ? new Part(px, py, turned, c.LengthMm, size) : new Part(px, py, turned, size, wide);
        }
        return (Of(1), Of(-1));
    }
}

public sealed partial record SpaceScene
{
    // which of the wrecks lie there. rule: m7-space-battle §33.3, §33.4
    private const long WayStepM = 100, WaySpareM = 150;      // the biggest ship has a way where its middle stays so much further from everything than it must: with 5 m to spare it does not get through. Source: #765
    private const int WayPocket = 100;                       // so many squares of 100 m may be shut off: 1 square kilometre. DEFAULT

    private static bool Big(SpaceClass c) => c.Size != SizeClass.Small;

    /// <summary>The rocks of the place and its old wrecks behind them. rule: m7-space-battle §33.2</summary>
    private static ImmutableArray<SpaceShape> WithWrecks(SpaceGround g, SpaceData data)
    {
        if (g.Wrecks.IsEmpty) return g.Rocks;
        int id = g.Rocks.Select(r => r.Id).DefaultIfEmpty(0).Max();
        return g.Rocks.AddRange(g.Wrecks.Select(w =>
        {
            var (one, other) = w.Lies(g, data[w.Class]);
            static string Text(OldWreck.Part p) => string.Create(CultureInfo.InvariantCulture, $"[{p.X},{p.Y},{p.Heading / 1000}]");
            return new SpaceShape(++id, "wreck", one.Circles().Concat(other.Circles()).ToImmutableArray())
                { Look = string.Create(CultureInfo.InvariantCulture, $"{{\"wreck\":\"{w.Class}\",\"break\":{w.BreakM},\"parts\":[{Text(one)},{Text(other)}]}}") };
        }));
    }

    /// <summary>
    /// The place with those of its old wrecks that lie there, in the order of the list and <see cref="OldWreck.Most"/> of them: not one that lies in a rock or in another, and not one that shuts the way of the
    /// biggest ship of the two fleets. rule: 78-the-campaign-fights §The rules 12, m7-space-battle §33.3, §33.4
    /// </summary>
    private static SpaceGround Cleared(SpaceGround g, IEnumerable<SpaceFleet> fleets, SpaceData data)
    {
        if (g.Wrecks.IsEmpty) return g;
        foreach (var w in g.Wrecks) if (!Big(data[w.Class])) throw new ArgumentException($"A {w.Class} is too small to leave a wreck.");
        var ways = new Ways(g, fleets.SelectMany(f => f.Ships).Max(s => data[s.Class].StartRoomMm) + WaySpareM * 1000);
        var there = ImmutableArray.CreateBuilder<OldWreck>();
        var taken = new List<Circle>();
        foreach (var w in g.Wrecks)
        {
            if (there.Count == OldWreck.Most) break;
            var (one, other) = w.Lies(g, data[w.Class]);
            if (g.Rocks.Any(r => r.Circles.Any(c => In(c, one) || In(c, other)))) continue; // the wide field has bigger rocks, and one that was hit beside a rock drifts apart
            var own = one.Circles().Concat(other.Circles()).ToList();
            if (own.Any(a => taken.Any(b => SpaceMath.Length(a.X - b.X, a.Y - b.Y) < a.R + b.R)) || !ways.Leaves(own)) continue;
            there.Add(w); taken.AddRange(own);
        }
        return g with { Wrecks = there.ToImmutable() };
        static bool In(Circle c, OldWreck.Part p) => SpaceMath.Length(p.X - c.X, p.Y - c.Y) < c.R;
    }

    /// <summary>Where the middle of a ship can get to from start 0, on squares of 100 m.</summary>
    private sealed class Ways
    {
        private readonly SpaceGround _g;
        private readonly long _room, _step = WayStepM * 1000;
        private readonly int _half, _side;
        private readonly int[] _starts = new int[2];
        private bool[] _open, _there;

        public Ways(SpaceGround g, long room)
        {
            (_g, _room) = (g, room);
            _half = (int)(g.RadiusMm / _step); _side = 2 * _half + 1;
            _open = new bool[_side * _side];
            long edge = g.RadiusMm - room;
            for (int i = 0; i < _open.Length; i++) { var (x, y) = At(i); _open[i] = edge > 0 && x * x + y * y <= edge * edge; }
            foreach (var r in g.Rocks) foreach (var c in r.Circles) Shut(_open, c);
            // where the biggest ship cannot stand on the very start it stands beside it
            for (int k = 0; k < 2; k++) { var s = g.Sides[k]; _starts[k] = Enumerable.Range(0, _open.Length).Where(i => _open[i]).DefaultIfEmpty(-1).MinBy(i => i < 0 ? 0 : At(i) is var (x, y) ? (x - s.X) * (x - s.X) + (y - s.Y) * (y - s.Y) : 0); }
            _there = Flood(_open);
        }

        /// <summary>With these circles there as well it still gets everywhere, but for a pocket. If so they stay for the next question.</summary>
        public bool Leaves(List<Circle> circles)
        {
            var open = (bool[])_open.Clone();
            foreach (var c in circles) Shut(open, c);
            if (_starts.Any(s => s < 0 || !open[s])) return false; // nobody starts in a wreck
            var there = Flood(open);
            int lost = 0;
            for (int i = 0; i < open.Length; i++) if (_there[i] && open[i] && !there[i]) lost++;
            if (lost > WayPocket || _there[_starts[1]] && !there[_starts[1]]) return false;
            // what the fight may be about is still to be had. rule: m7-space-battle §31.9
            foreach (var m in _g.Marks) if (Reached(_there, m) && !Reached(there, m)) return false;
            (_open, _there) = (open, there);
            return true;
        }

        private bool Reached(bool[] there, GroundMark m) { for (int i = 0; i < there.Length; i++) if (there[i] && At(i) is var (x, y) && m.Has(x, y)) return true; return false; }
        private (long X, long Y) At(int i) => ((i % _side - _half) * _step, (i / _side - _half) * _step);

        private void Shut(bool[] open, Circle c)
        {
            long r = c.R + _room;
            int Square(long v) => (int)Math.Clamp(v / _step + _half, 0, _side - 1);
            for (int j = Square(c.Y - r); j <= Square(c.Y + r); j++)
                for (int i = Square(c.X - r); i <= Square(c.X + r); i++)
                {
                    long dx = (i - _half) * _step - c.X, dy = (j - _half) * _step - c.Y;
                    if (dx * dx + dy * dy < r * r) open[j * _side + i] = false;
                }
        }

        private bool[] Flood(bool[] open)
        {
            var there = new bool[open.Length];
            if (_starts[0] < 0 || !open[_starts[0]]) return there;
            var todo = new Queue<int>();
            void Go(int i, bool inside) { if (inside && open[i] && !there[i]) { there[i] = true; todo.Enqueue(i); } }
            Go(_starts[0], true);
            while (todo.TryDequeue(out int i)) { int x = i % _side; Go(i - 1, x > 0); Go(i + 1, x < _side - 1); Go(i - _side, i >= _side); Go(i + _side, i < open.Length - _side); }
            return there;
        }
    }
}

public sealed partial class SpaceBattle
{
    /// <summary>A destroyed ship keeps its way and loses it by and by: it comes to rest so many ticks of its last speed further on, and goes on turning for so long. The screen draws the same. rule: m7-space-battle §33.5</summary>
    public const int WreckGlideTicks = 140, WreckSwingTicks = 25;
    /// <summary>So long a destroyed ship burns before it breaks in two. The screen draws the same (`SpaceWar.Burns`), and as long as it is in one piece it stops shells. rule: m7-space-battle §12.15</summary>
    public static int BurnTicks(long lengthMm) => lengthMm > 1_500_000 ? 200 : lengthMm > 600_000 ? 60 : lengthMm > 350_000 ? 30 : 15;
    private const int WreckEdgeMilli = 950;                  // none comes to rest further out. DEFAULT

    /// <summary>
    /// What this battle leaves behind for the next one at the same system: its own destroyed ships of medium size and bigger, the longest first. Those that lay there before are not among them
    /// (<see cref="SpaceGround.Wrecks"/> of <see cref="SpaceScene.Ground"/>). rule: 78-the-campaign-fights §The rules 12, m7-space-battle §33.5
    /// </summary>
    public ImmutableArray<OldWreck> Wrecks => _ships.Where(s => s.Fate == ShipFate.Destroyed && s.Class.Size != SizeClass.Small)
        .OrderByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).Select(Wreck).ToImmutableArray();

    private OldWreck Wreck(SpaceShip s)
    {
        var (x, y, heading) = (s.Rest.Xmm, s.Rest.Ymm, s.Rest.H);
        foreach (var c in Scene.RockCircles) if (SpaceMath.Length(x - c.X, y - c.Y) < c.R) { (x, y) = (s.M.Xmm, s.M.Ymm); break; } // a rock stopped it: it lies where it was hit
        long edge = Scene.RadiusMm * WreckEdgeMilli / 1000;
        if (SpaceMath.Length(x, y) is var far && far > edge) (x, y) = (x * edge / far, y * edge / far);
        var g = Scene.Ground ?? new SpaceGround(Scene.Name, Scene.RadiusMm, Scene.Rocks, Scene.Gas, ImmutableArray<SideStart>.Empty); // a scene of the file lies as it stands there
        return g.Own(new OldWreck(s.Class.Name, 0, 0, 0, OldWreck.Breaks(s.Class, s.Wound)), x, y, heading);
    }

    // of its last speed, what a hulk flies in the next tick, and what it keeps of it, millionths: the way and the swing die down as a power of e over the ticks above
    private const long GlideStep = 996_439, GlideKeeps = 992_883, SwingStep = 980_264, SwingKeeps = 960_789, OfAll = 1_000_000;

    /// <summary>The hulks that still burn in one piece glide on, as the screen draws them. rule: m7-space-battle §12.15</summary>
    private void GlideHulks()
    {
        foreach (var s in _ships)
        {
            if (!s.Burns(Tick)) continue;
            ref var m = ref s.Hulk;
            m.X += m.VX * GlideStep / OfAll; m.Y += m.VY * GlideStep / OfAll; m.H = SpaceMath.Wrap(m.H + m.W * SwingStep / OfAll);
            m.VX = m.VX * GlideKeeps / OfAll; m.VY = m.VY * GlideKeeps / OfAll; m.W = (int)(m.W * SwingKeeps / OfAll);
        }
    }

    /// <summary>Where a ship that is destroyed now comes to rest. rule: m7-space-battle §33.5</summary>
    private static Motion Resting(in Motion m) => new() { X = m.X + m.VX * WreckGlideTicks, Y = m.Y + m.VY * WreckGlideTicks, H = SpaceMath.Wrap(m.H + (long)m.W * WreckSwingTicks) };
}
