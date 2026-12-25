using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The places: the small charts on the left, the chosen one large behind the whole page, and the ships' marks on it where the rules will put them.
public partial class SpaceDoor
{
    Rules.SpaceGround Ground(int place) => _grounds.FirstOrDefault(g => g.Id == DoorStandIns.Places[place].Id);
    /// <summary>The places on the page, by their number in the list.</summary>
    static IEnumerable<int> Shown => Enumerable.Range(0, DoorStandIns.Places.Length);
    float MapSide => MathF.Floor(Math.Clamp((Wide.Y - 100) / 4 - 34, 88, 106)); float CellHigh => MapSide + 34; const float WhereTop = 48;
    Rect2 Cell(int n) => new(Edge + n % 3 * CellWide, WhereTop + n / 3 * CellHigh, CellWide, CellHigh);

    void WriteWhere(SpacePane p)
    {
        p.Box = new Rect2(Edge, 0, 3 * CellWide, WhereTop + 4 * CellHigh); p.Words(Edge + 4, 18, "Where", Look.Muted); int n = 0; foreach (int i in Shown)
        {
            var look = DoorStandIns.Places[i]; var cell = Cell(n++); bool there = Ground(i) != null, chosen = look.Id == _show.Place, over = _over == "place" && _overOf == i; var mid = new Vector2(cell.GetCenter().X, cell.Position.Y + MapSide / 2);
            if (!there) p.Arc(mid, Vector2.One * (MapSide / 2 - 3), 0, 360, 7, Look.Line, true); if (chosen) p.Arc(mid, Vector2.One * (MapSide / 2 + 3), 0, 360, 2, Ui.You); else if (over && there) p.Arc(mid, Vector2.One * (MapSide / 2 + 3), 0, 360, 1, Look.Muted);
            string name = look.Name.StartsWith("The ", StringComparison.Ordinal) && SpacePane.Wide(look.Name) > CellWide - 2 ? look.Name[4..] : look.Name; p.Words(mid.X, cell.Position.Y + MapSide + 5, name, !there ? Look.Dim : chosen || over ? Bright : Look.Muted, middle: true); p.Spots.Add(new(cell, "place", i));
        }
    }

    // ---------------------------------------------------------------- drawing them, beside the window

    readonly Dictionary<string, ImageTexture> _made = new(); (string Key, Task<Image> Work)? _painting; Task<(int, Image)[]> _small12; string _shown, _smallKey; float _stale = 0, _turn = 1; ImageTexture _from, _to;
    /// <summary>One unit of a chart is so many pixels of the screen; all dots stay alike.</summary>
    int Unit => Math.Max(1, (int)MathF.Round(Points));

    /// <summary>In every picture: what is missing is ordered, what is ready is hung up, and one place dissolves into the next.</summary>
    void Draws(float dt)
    {
        if (_placing is { IsCompleted: true } done) { _placing = null; if (done.IsFaulted) { _stand = null; _why = "This battle can not be laid out."; GD.PushWarning(done.Exception.ToString()); } else if (done.Result.Asked == _asked) { (_stand, _helpless) = (done.Result.Scene, done.Result.Helpless); if (_stand == null) { _why = "There is no room for all of them here."; GD.Print($"     no room: {done.Result.Why}"); } } }
        if (_turn < 1) { _turn = Math.Min(1, _turn + dt / 0.35f); _backInk.SetShaderParameter("turn", _turn); } if (_real < _stale && _shown != null) return; float px = Points; int unit = Unit; var pixels = GetWindow().Size; bool wide = _show.You.Concat(_show.Foe).Any(s => _data[s.Class].Size == Praedra.Core.Battle.SizeClass.Huge); string size = $"{pixels.X}x{pixels.Y} {px:0.000}", key = $"{_show.Place} {wide} {size}";
        if (_smallKey != size && _small12 == null)
        {
            _smallKey = size; float r = MapSide / 2 * px / unit; int side = (int)MathF.Ceiling(r * 2); var all = Shown.Select(i => (i, Ground(i))).Where(g => g.Item2 != null).ToArray();
            _small12 = Task.Run(() => all.AsParallel().WithDegreeOfParallelism(2).Select(g => (g.i, Arrows(SpaceChart.Paint(DoorStandIns.Places[g.i], g.Item2, new Vector2I(side, side), Vector2.One * (side / 2f), side / 2f - 1, 1, 0), g.Item2, side / 2f - 1))).ToArray());
        }
        if (_small12 is { IsCompleted: true } small) { _small12 = null; if (small.IsFaulted) GD.PushError(small.Exception.ToString()); else foreach (var (i, im) in small.Result) { var c = Cell(i); _maps[i].Texture = ImageTexture.CreateFromImage(im); _maps[i].Size = new Vector2(im.GetWidth(), im.GetHeight()) * unit / px; _maps[i].Position = ((new Vector2(c.GetCenter().X, c.Position.Y + MapSide / 2) * px - new Vector2(im.GetWidth(), im.GetHeight()) * unit / 2f) / unit).Round() * unit / px; } }
        foreach (int i in Shown) _maps[i].Modulate = DoorStandIns.Places[i].Id == _show.Place || _over == "place" && _overOf == i ? Colors.White : new Color(0.72f, 0.72f, 0.78f);
        if (_painting is { } work && work.Work.IsCompleted) { _painting = null; if (work.Work.IsFaulted) GD.PushError(work.Work.Exception.ToString()); else { if (_made.Count >= 14) _made.Clear(); _made[work.Key] = ImageTexture.CreateFromImage(work.Work.Result); } }
        if (_shown != key && _made.TryGetValue(key, out var ready)) { _from = _to ?? ready; _to = ready; _turn = _shown == null ? 0.999f : 0; _shown = key; _backInk.SetShaderParameter("was", _from); _backInk.SetShaderParameter("now", _to); _backInk.SetShaderParameter("unit", (float)unit); }
        else if (_shown != key && _painting == null)
        {
            var look = DoorStandIns.Look(_show.Place); var ground = _grounds.FirstOrDefault(g => g.Id == _show.Place); if (ground != null)
            {
                if (wide) ground = ground.Wide; float s = px / unit; var im = new Vector2I(Mathf.CeilToInt(pixels.X / (float)unit), Mathf.CeilToInt(pixels.Y / (float)unit)); var mid = Field * s; float radius = Radius * s; Rect2 On(float x, float y, float w, float h) => new(x * s, y * s, w * s, h * s);
                SpaceChart.Quiet[] quiet = [new(On(-60, -60, Edge + 3 * CellWide + 40, Wide.Y + 120), 90 * s), new(On(ListX - 4, -60, Wide.X - ListX + 60, Wide.Y + 120), 90 * s), new(On(Mid - RowWide / 2 + 40, 0, RowWide - 80, OverField - 24), 46 * s), new(On(Mid - RowWide / 2 + 40, Wide.Y - UnderField + 22, RowWide - 80, UnderField), 46 * s),
                    new(On(Mid - RowWide / 2, OverField + 4, 112, 38), 30 * s), new(On(Mid + RowWide / 2 - 62, OverField + 4, 62, 38), 30 * s), new(On(Mid - RowWide / 2, Wide.Y - UnderField - 38, 112, 38), 30 * s), new(On(Mid + RowWide / 2 - 62, Wide.Y - UnderField - 38, 62, 38), 30 * s)]; // and under the words in the corners
                int dot = Math.Max(1, (int)MathF.Round(2 * px / unit));
                _painting = (key, Task.Run(() => SpaceChart.Paint(look, ground, im, mid, radius, dot, 1.5f, quiet)));
            }
        }
        if (_shown == key && _smallKey == size && _small12 == null) _stale = 1e9f; else _stale = Math.Min(_stale, _real);
    }

    /// <summary>On a small chart: from where the two sides come, the player's below in blue.</summary>
    static Image Arrows(Image im, Rules.SpaceGround g, float radius)
    {
        float mid = im.GetWidth() / 2f; for (int side = 0; side < 2; side++)
        {
            var s = g.Sides[side]; float k = radius / (g.RadiusMm / 1000f), a = s.Heading / 1e6f * Mathf.Pi / 180; var to = new Vector2(MathF.Sin(a), -MathF.Cos(a)); var at = new Vector2(mid + s.X / 1000f * k, mid - s.Y / 1000f * k); var ink = side == 0 ? Ui.You : Ui.Enemy;
            for (int y = 0; y < im.GetHeight(); y++) for (int x = 0; x < im.GetWidth(); x++) { var p = new Vector2(x + 0.5f, y + 0.5f) - at; float along = p.Dot(to), across = Math.Abs(p.Dot(to.Orthogonal())); if (along is > -4 and < 5 && across < (5 - along) * 0.62f) im.SetPixel(x, y, ink); else if (along is > -5.5f and < 7.5f && across < (7.5f - along) * 0.62f) im.SetPixel(x, y, new Color("07080d")); }
        }
        return im;
    }

    // ---------------------------------------------------------------- who stands where

    /// <summary>The ships as the rules will place them, each as an arrowhead of its size, and how far across it is.</summary>
    void DrawMarks(Overlay on)
    {
        var mid = Field; float r = Radius; if (_stand is { } s)
        {
            float k = r / (s.RadiusMm / 1000f); int you = 0, foe = 0; if (s.Ground != null) foreach (int side in new[] { 0, 1 }) { var g = s.Ground.Sides[side]; Way(On(g.X, g.Y), g.Heading, side == 0 ? Ui.You : Ui.Enemy); }
            foreach (var ship in s.Ships)
            {
                var c = _data[ship.Class]; bool mine = c.Side == _show.Side; int n = mine ? you++ : foe++; float size = c.LengthMm switch { < 350_000 => 6, < 800_000 => 8, < 2_000_000 => 11, _ => 16 }; var at = On(ship.X, ship.Y); float a = Mathf.DegToRad(ship.Heading / 1e6f); var to = new Vector2(MathF.Sin(a), -MathF.Cos(a)); var side = to.Orthogonal(); Vector2[] head = [at + to * size, at - to * size * 0.8f + side * size * 0.62f, at - to * size * 0.45f, at - to * size * 0.8f - side * size * 0.62f];
                bool over = _over == (mine ? "you" : "foe") && Same(n, mine, ship.Class); on.DrawColoredPolygon(head.Select(q => at + (q - at) * 1.0f + (q - at).Normalized() * 2.2f).ToArray(), new Color(0.02f, 0.025f, 0.05f, 0.85f)); on.DrawColoredPolygon(head, over ? Colors.White : mine ? Ui.You : Ui.Enemy); if (over) on.DrawArc(at, size + 7, 0, Mathf.Tau, 32, Colors.White, 1);
            }
            string far = $"{s.RadiusMm / 500_000} km across"; var f = Ui.WinFace; var by = new Vector2(mid.X + r * 0.72f + 8, mid.Y + r * 0.72f); if (by.X + SpacePane.Wide(far) < ListX - 6) { on.DrawStringOutline(f, by.Round(), far, HorizontalAlignment.Left, -1, 16, 6, new Color(0.02f, 0.025f, 0.05f, 0.9f)); on.DrawString(f, by.Round(), far, HorizontalAlignment.Left, -1, 16, Look.Muted); }
            Vector2 On(long x, long y) => mid + new Vector2(x / 1000f, -y / 1000f) * k;
        }
        void Way(Vector2 from, int heading, Color ink)
        {
            float a = Mathf.DegToRad(heading / 1e6f), far = r * 0.42f; var to = new Vector2(MathF.Sin(a), -MathF.Cos(a)); for (float d = 30; d < far; d += 7) on.DrawRect(new Rect2((from + to * d - Vector2.One).Round(), Vector2.One * 2), new Color(ink, 0.75f)); var tip = from + to * (far + 10); var side = to.Orthogonal(); on.DrawColoredPolygon([tip, tip - to * 13 + side * 7, tip - to * 13 - side * 7], new Color(ink, 0.9f));
        }
    }
    /// <summary>The ship of the row under the pointer is this one: the rows stand in the order of the fleet, as the scene does, unless the set-up has its own order.</summary>
    bool Same(int n, bool mine, string cls) { var fleet = mine ? _show.You : _show.Foe; if (_overOf >= fleet.Length || fleet[_overOf].Class != cls) return false; if (_show.Setup == null) return n == _overOf; int nth = fleet.Take(_overOf).Count(s => s.Class == cls); var same = _stand.Ships.Where(s => (_data[s.Class].Side == _show.Side) == mine).ToArray(); return same.Take(n).Count(s => s.Class == cls) == nth; }
}
