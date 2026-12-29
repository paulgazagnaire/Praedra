using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>How the page before the battle looks: no boxes, a shade behind the words that dissolves into dots, Pixel Operator 16 with names in 32, icons before words, a line only round what is a button. rule: 78-before-and-after-the-battle A, B</summary>
public partial class SpaceBefore
{
    const float Edge = 16, Tiny = 72, TinyStep = 80, RightWide = 360, RowHigh = 24, FleetHigh = HeadHigh + Rules.SpaceFleet.MostShips * RowHigh + 8 + 2 * RowHigh; static readonly Color White = new("e6eaf6"), Dim = Look.Soft;
    float TinyTop => Size.Y - 2 * TinyStep - 8; float Mid => Size.X / 2; float ChartSize => ChartOf(Size); Vector2 ChartMid => ChartMidOf(Size);
    /// <summary>How wide the field is on the big chart, and where its middle lies; the picture while the battle loads has it at the same place.</summary>
    public static float ChartOf(Vector2 page) => MathF.Floor(Math.Clamp(page.Y - 2 * TinyStep - 8 - 30 - 112, 200, 640)); public static Vector2 ChartMidOf(Vector2 page) => new(MathF.Round(page.X / 2), 112 + MathF.Round(ChartOf(page) / 2));
    (int Side, ulong At) _full; Texture2D _left, _right;

    // ---------------------------------------------------------------- the ground everything stands on

    ShaderMaterial _shade; Control _paper;
    void Backdrop()
    {
        _shade = new ShaderMaterial { Shader = GD.Load<Shader>("res://Scripts/Battle/Space/space_before.gdshader") }; var under = new ColorRect { Material = _shade, MouseFilter = MouseFilterEnum.Ignore, ShowBehindParent = true }; AddChild(under); under.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); _left = Arrow(true); _right = Arrow(false);
    }
    static Texture2D Arrow(bool left) { var im = Image.CreateEmpty(8, 14, false, Image.Format.Rgba8); for (int i = 0; i < 7; i++) for (int k = 0; k < 2; k++) foreach (int y in new[] { i, 13 - i }) im.SetPixel((left ? 6 - i : i) + k, y, Colors.White); return ImageTexture.CreateFromImage(im); }

    // ---------------------------------------------------------------- how something is written

    static Font Face => Ui.WinFace; static float Wide(string text, int size = 16) => Face.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
    /// <summary>One line of words; y is the top of its line of 20 points (for 16).</summary>
    void Put(string text, float x, float y, Color ink, int size = 16) => DrawString(Face, new Vector2(MathF.Round(x), MathF.Round(y + Face.GetAscent(size))), text, HorizontalAlignment.Left, -1, size, ink);
    void Centred(string text, float x, float y, Color ink, int size = 16) => Put(text, x - Wide(text, size) / 2, y, ink, size);
    void ToRight(string text, float x, float y, Color ink, int size = 16) => Put(text, x - Wide(text, size), y, ink, size);
    /// <summary>The nearest whole pixel of the screen.</summary>
    Vector2 Whole(Vector2 at) => (at * Per).Round() / Per;
    static string N(long n) => n.ToString("#,0", CultureInfo.InvariantCulture);
    void Take(string name, Rect2 box, Action press, Action twice = null) => _spots.Add(new Spot(name, box, press, twice));

    /// <summary>A button: the only thing with a line round it.</summary>
    void Push(string name, string text, Rect2 box, bool on, Action press, int size = 16)
    {
        bool over = Over(name); var line = on ? Ui.You : over ? Look.Muted : new Color("2a3a66"); DrawRect(box, on ? new Color(0.106f, 0.192f, 0.286f, over ? 1 : 0.85f) : new Color(0.035f, 0.043f, 0.067f, over ? 0.95f : 0.62f)); Frame(box, line); Centred(text, box.GetCenter().X, box.GetCenter().Y - Face.GetHeight(size) / 2, on || over ? White : Look.Text, size); Take(name, box, press);
    }
    /// <summary>A cross of ten points: a click takes this away.</summary>
    void Cross(float x, float y, Color c) { for (int i = 0; i < 5; i++) { DrawRect(new Rect2(x + i * 2, y + i * 2, 2, 2), c); DrawRect(new Rect2(x + 8 - i * 2, y + i * 2, 2, 2), c); } }
    void Frame(Rect2 b, Color c) { DrawRect(new Rect2(b.Position, b.Size.X, 1), c); DrawRect(new Rect2(b.Position.X, b.End.Y - 1, b.Size.X, 1), c); DrawRect(new Rect2(b.Position, 1, b.Size.Y), c); DrawRect(new Rect2(b.End.X - 1, b.Position.Y, 1, b.Size.Y), c); }
    void Icon(string name, bool craft, bool hand, float x, float y, Color ink, float alpha = 1, bool flip = false)
    {
        var grid = PixelIcons.Unit(craft ? UnitIcon.Kind.Fighter : UnitIcon.Kind.Ship, hand, 1, name); if (grid == null) return; if (flip) grid = grid.Select(l => new string(l.Reverse().ToArray())).ToArray(); var ramp = PixelIcons.RampOf(ink); if (alpha < 1) ramp = ramp.Select(c => c with { A = alpha }).ToArray(); PixelIcons.Draw(this, grid, new Vector2(MathF.Round(x), MathF.Round(y + (12 - grid.Length) / 2f)), 1, ramp, ink);
    }

    public override void _Draw()
    {
        _spots.Clear(); var place = _page.Of(_now.Place).Over(_now.Over); _shade.Put("page", Size); _shade.Put("dot", (float)Dots); _shade.Put("per", Per); _shade.Put("gas", new Vector3(place.Ground.R, place.Ground.G, place.Ground.B)); _shade.Put("solid", new Vector3(place.Solid.R, place.Solid.G, place.Solid.B));
        Plan(); Fights(); Middle(place); var helps = Helps(); float room = Size.Y - 92 - 44 - 14 - 2 * FleetHigh, gap = Math.Clamp(room - Math.Max(0, helps.Length - 2) * HelpHigh, 8, 48), second = 14 + FleetHigh + gap; One(14, _now.Side); One(second, 1 - _now.Side); Enemy(second + FleetHigh + 12); Help(helps, second + FleetHigh + 12 + 30); Below(); Tip(); List(_list == _now.Side ? 14 : second);
    }

    // ---------------------------------------------------------------- left: the fights

    const float LinesWide = 372; // points: up to the big chart
    /// <summary>The line of the fight under the pointer, over the chart and not under it: 8 of 14 could not be read to their end (QA-253).</summary>
    (string Text, Vector2 At, Color Ink) _read;
    void Fights()
    {
        Put("The new battle", Edge, 10, White, 32); var rows = new List<(string Name, string Title, (string Word, bool Warn) Hard, string Words, bool On, Action Press, Action Twice)>();
        foreach (var f in _fights) rows.Add(($"fight {f.Id}", f.Name, HowHard(f), f.Line.TrimEnd('.').Contains('.') ? f.Line : f.Line.TrimEnd('.') /* two sentences keep their last full stop */, _now.Fight == f.Id, () => Show(Of(f)), () => { Show(Of(f)); Start(); }));
        rows.Add(("surprise", "Surprise me", default, _surprise ? "Click again for another one" : "A place and a fair enemy you do not expect", _surprise, Surprise, null)); rows.Add(("own", "Your own battle", default, Plain ? PlainSays : Alone ? AloneSays : "Your ships, their ships, your place", _now is { Fight: SpaceChoice.Own, Kept: 0 } && !_surprise, () => Show(_own), null));
        float hardAt = Edge + _fights.Max(f => Wide(f.Name)) + 22; const float Two = 40; float y = 70, room = Size.Y - 176 - y - 14, high = Math.Min(56, MathF.Floor(room / (rows.Count + _kept.All.Count))); bool all = high >= Two; if (!all) high = Math.Max(KeptLeast, MathF.Floor((room - Two) / (rows.Count + _kept.All.Count - 1))); // no room for two lines each: only the chosen one has both, and the one under the pointer says its line beside its name
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i]; bool two = all || r.On; float tall = all ? high : two ? Two : high; if (_plan != null && y + tall > PlanTop - 6) break; bool over = Over(r.Name); var box = new Rect2(0, y, LinesWide + Edge, tall); if (r.On) DrawRect(new Rect2(0, y, 3, two ? 38 : 22), Ui.You); Put(r.Title, Edge, y + 2, r.On || over ? White : Look.Text); float ends = Edge + Wide(r.Title); if (r.Hard.Word != null) { Put(r.Hard.Word, hardAt, y + 2, r.Hard.Warn ? Ui.Warn : Look.Muted); ends = hardAt + Wide(r.Hard.Word); } if (two && over && Wide(r.Words) > LinesWide) _read = (r.Words, new Vector2(Edge, y + 20), White); else if (two) Put(Short(r.Words, LinesWide), Edge, y + 20, over || r.Words is PlainSays or AloneSays ? Look.Text : Look.Muted); else if (over) _read = (r.Words, new Vector2(ends + 14, y + 2), White); Take(r.Name, box, r.Press, r.Twice); if (r.On && two && CanKeep) Push("keep", "Keep it", new Rect2(LinesWide - 70, y + 5, 78, 28), false, KeepIt); y += tall; if (i == _fights.Length - 1) { DrawRect(new Rect2(Edge, y + 5, 300, 1), Look.Line); y += 14; }
        }
        KeptRows(y, high, all);
    }
    // ---------------------------------------------------------------- left, below: the ship under the pointer

    const int PlanLong = 320, PlanWide = 96, PlanHigh = 236; float PlanTop => Size.Y - 176 - PlanHigh;
    Rules.SpaceClass _plan; readonly HashSet<string> _planned = new(StringComparer.Ordinal); readonly System.Collections.Concurrent.ConcurrentDictionary<string, SpaceIcons.Plan> _plans = new(StringComparer.Ordinal);
    /// <summary>A ship from above is worked out beside the window, once for each class: the one the pointer is on before all others.</summary>
    void Sketch(string cls, bool now = false)
    {
        lock (_wanted) { if (_planned.Contains(cls)) return; _wanted.Remove(cls); if (now) _wanted.Insert(0, cls); else _wanted.Add(cls); if (_sketching) return; _sketching = true; }
        Task.Run(() =>
        {
            while (true)
            {
                string next; lock (_wanted) { if (_wanted.Count == 0 || _gone) { _sketching = false; return; } next = _wanted[0]; _wanted.RemoveAt(0); _planned.Add(next); }
                try { _plans[next] = SpaceWork.Works(() => SpaceIcons.From(SpaceShips.Get(next), PlanLong, PlanWide)); } catch (OperationCanceledException) { return; /* the game closes */ } catch (Exception e) { GD.PushWarning($"no picture of the {next}: {e.Message}"); }
                Callable.From(() => { if (!_gone) QueueRedraw(); }).CallDeferred();
            }
        });
    }
    readonly List<string> _wanted = new(); bool _sketching; volatile bool _gone; public override void _ExitTree() => _gone = true;
    /// <summary>The class the pointer is on, in either fleet or in what a side has: seen from above, what it is good for, and its numbers. It stands over the last lines of the list, which make room for it.</summary>
    void Plan()
    {
        var at = _over.Split(' ', 3); string cls = at is ["add", _, _] ? at[2] : at is ["ship", _, _] && _now.Fleets[at[1][0] - '0'].Ships is var ships && int.Parse(at[2]) is var i && i < ships.Length ? ships[i].Class : null; _plan = cls == null ? null : _data[cls]; if (_plan == null) return; var c = _plan; bool you = c.Side == _now.Side; float y = PlanTop, right = Edge + PlanLong;
        Sketch(cls, true);
        Put(cls, Edge, y, you ? Ui.You : Ui.Enemy, 32); Icon(cls, false, c.Side == 0, right - 32, y + 12, you ? Ui.You : Ui.Enemy, flip: !you); if (_plans.TryGetValue(cls, out var plan)) { var size = plan.Of.GetSize(); DrawTextureRect(plan.Of, new Rect2((new Vector2(Edge + PlanLong / 2, y + 44 + PlanWide / 2) - size / 2).Round(), size), false); }
        float line = y + 44 + PlanWide + 10; Put(_page.Class(cls), Edge, line, Look.Text); line += 24; float x = Edge; foreach (var (what, much) in new (string, long)[] { ("Hull", c.HullMilli / 1000), ("Shield", c.ShieldMilli / 1000), ("Squadrons", c.Hangar), ("Strength", c.Worth) }) if (much > 0 || what is "Shield") { Put(what, x, line, Look.Muted); x += Wide(what) + 6; Put(N(much), x, line, White); x += Wide(N(much)) + 16; }
    }
    static string Short(string text, float room) { if (Wide(text) <= room) return text; while (text.Length > 0 && Wide(text + "...") > room) text = text[..^1]; return text.TrimEnd() + "..."; }

    // ---------------------------------------------------------------- the middle: the place

    /// <summary>A chart of this place in the colours of the world it lies over (<see cref="SpaceDye"/>): the painted one is only coloured anew, so the next system is there at once. Those of the world before are thrown away.</summary>
    ImageTexture InItsColours(ImageTexture chart)
    {
        if (PlanetLook.Of(_now.Over) is not { } world || SpaceMap.Of(_now.Place).ChartDye(world) is var dye && dye == Basis.Identity) return chart; if (_dye != dye) { _dye = dye; _dyed.Clear(); }
        if (!_dyed.TryGetValue(chart, out var its)) _dyed[chart] = its = ImageTexture.CreateFromImage(chart.GetImage().Dyed(dye, Ui.You, Ui.Enemy)); return its;
    }
    Basis _dye = Basis.Identity; readonly Dictionary<ImageTexture, ImageTexture> _dyed = new();
    void Middle(SpacePage.Place place)
    {
        bool vast = Vast; int which = Array.FindIndex(_places, p => p.Id == _now.Place); var map = _places[which]; float size = ChartSize; int lies = Lies;
        var hung = _charts.Keys.Where(k => k.Big && k.Id == map.Id).OrderBy(k => k.Wide == vast ? 0 : 1).ThenBy(k => k.Turn == lies ? 0 : 1).ThenBy(k => k.Turn).FirstOrDefault(); // until the right one is painted another one stands in for it, turned to where it has to look
        if (hung.Id != null) { var chart = InItsColours(_charts[hung]); var wide = chart.GetSize() / Fine; DrawSetTransform(Whole(ChartMid), Mathf.DegToRad(lies - hung.Turn)); DrawTextureRect(chart, new Rect2(Whole(-wide / 2), wide), false); DrawSetTransform(Vector2.Zero); }
        Centred(map.Title, Mid, 8, White, 48); var stuck = Stuck; if (stuck.Length == 0) Centred(place.Words == "" ? SpaceMap.Of(map.Id).Words : place.Words, Mid, 62, Look.Text); else Centred($"The {string.Join(" and the ", stuck)} {(stuck.Length == 1 ? "is" : "are")} too long for the lanes in here.", Mid, 62, Ui.Warn); Above();
        float aside = Math.Max(184, _places.Max(p => Wide(p.Title, 48)) / 2 + 24); /* the same for all places: the next click hits the arrow again */ foreach (var (name, x, pic, step) in new[] { ("before", MathF.Round(Mid - aside - 16), _left, -1), ("next", MathF.Round(Mid + aside), _right, 1) }) { DrawTextureRect(pic, new Rect2(x, 26, 16, 28), false, Over(name) ? White : Look.Text); Take(name, new Rect2(x - 22, 10, 60, 60), () => Place(step)); }
        
        SpaceChart.Marks(this, Here, ChartMid, size, _fights.FirstOrDefault(f => f.Id == _now.Fight) is { } fight ? Rules.SpaceTask.Prize(fight.Task, Here) : null);
        int row1 = Math.Max(6, (_places.Length + 1) / 2); for (int i = 0; i < _places.Length; i++)
        {
            int down = i / row1, many = Math.Min(row1, _places.Length - down * row1); var box = new Rect2(MathF.Round(Mid - many * TinyStep / 2) + i % row1 * TinyStep, TinyTop + down * TinyStep, TinyStep, TinyStep); string name = $"place {_places[i].Id}", id = _places[i].Id; bool on = i == which, over = Over(name);
            if (_charts.TryGetValue((id, false, false, 0), out var tiny)) { var wide = tiny.GetSize() / Fine; DrawTextureRect(on ? InItsColours(tiny) : tiny, new Rect2(Whole(box.GetCenter() - wide / 2), wide), false, on || over ? Colors.White : new Color(0.74f, 0.74f, 0.8f)); }
            if (on || over) DrawArc(box.GetCenter(), Tiny / 2 + 2, 0, MathF.Tau, 72, on ? Ui.You : Look.Muted, on ? 2 : 1, true); Take(name, box, () => Go(id)); if (over && !on) Centred(_worlds[id] == "" ? _places[i].Title : $"{_places[i].Title}: {_worlds[id]}", Mid, TinyTop - 24, White);
        }
    }

    /// <summary>"Over Charter": the system whose planet hangs behind the field, with a small live picture of it, what kind of world it is, and an arrow to each side. A click on the name draws another one. The arrows stand still whatever the name is.</summary>
    void Above()
    {
        _ball.Visible = Homes.Length > 0 && _now.Over != ""; if (Homes.Length == 0) return; const float Y = 88, Aside = 118; bool own = _now.Over == ""; string name = own ? "a world of its own" : _now.Over; float wide = Wide("Over ") + Wide(name) + (own ? 0 : Ball + 8), x = MathF.Round(Mid - wide / 2); bool over = Over("over");
        Put("Over ", x, Y, Look.Muted); x += Wide("Over "); if (!own && _planets.Of(_now.Over, false) is { } ball) { _ball.Texture = ball; _ball.Position = new Vector2(x, Y + 11 - Ball / 2); x += Ball + 8; } Put(name, x, Y, over ? White : own ? Look.Text : White); _planets.KeepOnly(own ? [] : [PlanetLiveSet.Key(_now.Over, false)]);
        if ((own ? _worlds[_now.Place] is { Length: > 0 } many ? "the place of " + many : "" : One(_now.Over)) is { Length: > 0 } kind) Centred(kind, Mid, Y + 25, Look.Muted); // under the small planet; the place goes by the kind of the planet
        Take("over", new Rect2(Mid - Aside + 14, Y - 4, 2 * Aside - 28, 28), () => Home(Homes[_dice.Next(Homes.Length)]));
        foreach (var (what, at, pic, step) in new[] { ("over before", Mid - Aside - 8, _left, -1), ("over next", Mid + Aside, _right, 1) }) { DrawTextureRect(pic, new Rect2(MathF.Round(at), Y + 3, 8, 14), false, Over(what) ? White : Look.Muted); Take(what, new Rect2(MathF.Round(at) - 10, Y - 5, 28, 30), () => Next(step)); }
    }
    /// <summary>The small planet: smooth, unlike everything else on the page, because it is drawn at half its size.</summary>
    readonly TextureRect _ball = new() { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Size = Vector2.One * Ball, TextureFilter = TextureFilterEnum.Linear, MouseFilter = MouseFilterEnum.Ignore, Visible = false }; const float Ball = 44;

    // ---------------------------------------------------------------- right: the fleets

    string _tip = ""; Vector2 _tipAt;
    /// <summary>One fleet: its ships, one line each, and under them everything its side has. The lists stand still while ships come and go, so that the next click hits what the last one hit.</summary>
    void One(float top, int side)
    {
        bool hand = side == 0, mine = side == _now.Side; var ink = mine ? Ui.You : Ui.Enemy; float left = Size.X - Edge - RightWide, right = Size.X - Edge; var fleet = _now.Fleets[side]; Head(top, side); float y = top + HeadHigh;
        for (int i = 0; i < fleet.Ships.Length; i++, y += RowHigh)
        {
            var s = fleet.Ships[i]; int which = i; string name = $"ship {side} {i}"; bool over = Over(name); Take(name, new Rect2(left - 4, y - 2, RightWide + 4, RowHigh), () => Drop(side, which)); Icon(s.Class, false, hand, left, y + 4, ink, flip: !hand); Put(s.Class, left + 42, y, over ? White : Look.Text);
            float x = left + 148, step = Math.Min(17, 184f / Math.Max(1, s.Squadrons.Length)); for (int k = 0; k < s.Squadrons.Length; k++) { int place = k; string wing = $"wing {side} {i} {k}"; if (Over(wing)) DrawRect(new Rect2(x - 1, y + 18, Math.Min(step, 16), 1), White); Icon(s.Squadrons[k], true, hand, x, y + 4, ink, flip: !hand); Take(wing, new Rect2(x - 1, y - 2, step, RowHigh), () => Turn(side, which, place)); if (Over(wing)) Say($"{s.Squadrons[k]}. {_page.Class(s.Squadrons[k])} Click for the next kind.", y); x += step; }
            if (over) Cross(right - 12, y + 5, Ui.Warn); else ToRight(N(_data[s.Class].Worth), right, y, Dim);
        }
        for (int i = fleet.Ships.Length; i < Rules.SpaceFleet.MostShips; i++, y += RowHigh) DrawRect(new Rect2(left + 12, y + 9, 8, 2), Look.Line);
        bool full = _full.At > 0 && _full.Side == side; y += 8; if (fleet.Ships.Length == 0) Put("Click ships below to add them.", left + 42, top + HeadHigh, Look.Muted); if (full) Say("Eight is the most.", y - 8);
        var all = _data.Classes.Where(c => c.Side == side && c.Size != Praedra.Core.Battle.SizeClass.Fighter && PixelIcons.Unit(UnitIcon.Kind.Ship, hand, 1, c.Name) != null).OrderBy(c => c.Troops > 0 && c.Batteries.IsEmpty || c.Small && c.Troops > 0).ThenByDescending(c => c.Cost).ThenBy(c => c.Name, StringComparer.Ordinal).ToArray(); int across = 8; float each = RightWide / across;
        for (int i = 0; i < all.Length; i++)
        {
            var c = all[i]; string name = $"add {side} {c.Name}"; var box = new Rect2(left - 4 + i % across * each, y + i / across * RowHigh, each, RowHigh); bool over = Over(name); Icon(c.Name, false, hand, box.Position.X + 4, box.Position.Y + 6, ink, over ? 1 : 0.62f, !hand); Take(name, box, () => Add(side, c.Name)); if (over) DrawRect(new Rect2(box.Position + new Vector2(4, RowHigh - 2), each - 8, 1), White);
        }
    }
    /// <summary>What the thing under the pointer is, in one line to the left of the fleets.</summary>
    void Say(string text, float y) { _tip = text; _tipAt = new Vector2(Size.X - Edge - RightWide - 16, y); }
    void Tip()
    {
        if (_read.Text != null) { Cloud(new Rect2(_read.At, Wide(_read.Text) + 4, 20)); Put(_read.Text, _read.At.X, _read.At.Y, _read.Ink); _read = default; }
        if (_tip == "") return; float wide = Wide(_tip) + 24, x = _tipAt.X - wide, y = _tipAt.Y - 2; Cloud(new Rect2(x, y, wide, 26)); Put(_tip, x + 12, y + 3, White); _tip = "";
    }
    /// <summary>A shade behind words that ends in dots, not in a line.</summary>
    void Cloud(Rect2 box)
    {
        var dark = new Color(0.035f, 0.043f, 0.067f, 0.94f); DrawRect(box, dark); int ring = 8; int x0 = (int)(box.Position.X / 2) - ring, x1 = (int)(box.End.X / 2) + ring, y0 = (int)(box.Position.Y / 2) - ring, y1 = (int)(box.End.Y / 2) + ring;
        for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { var p = new Vector2(x * 2, y * 2); if (box.HasPoint(p)) continue; float d = (p - p.Clamp(box.Position, box.End)).Length() / (ring * 2); if (1 - d > (SpaceIcons.Sieve(x, y) + 0.5f) / 64) DrawRect(new Rect2(p, 2, 2), dark); }
    }

    /// <summary>What helps in the fight that is chosen, as space-fight-tips.csv says it, in lines as wide as the fleets: what lies ahead first, then what to do. Nothing for one without a tip, and nothing for whoever only watches. The same words stand in the battle until its first Space. (69-the-big-night board, order 245: they could be read only while the battle loaded)</summary>
    (string Text, bool Do)[] Helps() { if (_tipOf.Fight != _now.Fight) _tipOf = (_now.Fight, SpaceHelp.TipOf(SpaceRecords.Design, _now.Fight)); var (what, how) = _tipOf.Tip; return _now.Watch || what == null ? [] : [.. SpaceCommand.Broken(what, RightWide).Select(l => (l, false)), .. SpaceCommand.Broken(how, RightWide).Select(l => (l, true))]; } (string Fight, (string What, string How) Tip) _tipOf; const float HelpHigh = 18;
    void Help((string Text, bool Do)[] lines, float from) { float foot = Size.Y - 76 - 8, y = foot - lines.Length * HelpHigh; HelpSays = ""; if (lines.Length == 0 || y < from) return; /* a low window has no room for them */ foreach (var (text, does) in lines) { Put(text, Size.X - Edge - RightWide, y, does ? White : Look.Text); y += HelpHigh; } HelpSays = string.Join(" ", lines.Select(l => l.Text)); }
    /// <summary>For the check: the tip that stands on the page.</summary>
    public string HelpSays { get; private set; } = "";
    void Enemy(float y)
    {
        float left = Size.X - Edge - RightWide; int mine = Strength(_now.Side), theirs = Strength(1 - _now.Side); Push("fair", "Another fair enemy", new Rect2(left, y, 156, 30), false, Fair); if (mine == 0 || theirs == 0) return; var (words, warn) = Odds(mine, theirs); var known = _fights.FirstOrDefault(f => f.Id == _now.Fight); if (known != null && HowHard(known) is { Word: { } hard } h) (words, warn) = ($"{(hard[0] == 'e' ? "An" : "A")} {hard} fight.", h.Warn); /* what was counted, not what the ships are worth: in a fight about a place that says nothing (order 159) */ if (_now.Watch) (words, warn) = (!words.Contains("stronger") && !words.Contains("strong") ? words : $"The {((theirs > mine) == (_now.Side == 0) ? "Collective" : "Hand")} is stronger.", false); if (Bites(_now) is { } none) (words, warn) = none; OddsSay = words; Put(words, Math.Min(left + 170, left + RightWide - Wide(words)), y + 5, warn ? Ui.Warn : Look.Muted);
    }
    /// <summary>One word for how hard a named fight is against this enemy, out of the battles that were counted for it (data/design/space-fights.csv); nothing for one that was not counted, or when nobody is led. rule: 69-the-big-night board, order 159</summary>
    internal (string Word, bool Warn) HowHard(Rules.SpaceFight f) => _now.Watch ? default : f.Against(_now.Grade) switch { Rules.HowHard.VeryEasy => ("very easy", false), Rules.HowHard.Easy => ("easy", false), Rules.HowHard.Even => ("even", false), Rules.HowHard.Hard => ("hard", true), Rules.HowHard.VeryHard => ("very hard", true), _ => default };
    /// <summary>For the check: what stands beside "Another fair enemy", and the word of a fight in the list.</summary>
    public string OddsSay { get; private set; } = ""; public string HardOf(string fight) => _fights.FirstOrDefault(f => f.Id == fight) is { } f ? HowHard(f).Word : null;
    (SpaceChoice Of, (string, bool)? Says) _bites;
    /// <summary>Somebody here has nothing that breaks a shield: then it is no question of who is stronger (QA-215). Null: everybody can hurt somebody. Worked out once for each choice.</summary>
    internal (string Words, bool Warn)? Bites(SpaceChoice now)
    {
        if (ReferenceEquals(_bites.Of, now)) return _bites.Says; var (mine, theirs) = now.Helpless(SpaceRecords.Design, _data); string Side(int side) => side == 0 ? "The Hand" : "The Collective";
        _bites = (now, !mine && !theirs ? null : mine && theirs ? ("Nobody can break a shield.", true) : now.Watch ? ($"{Side(mine ? now.Side : 1 - now.Side)} is helpless.", false) : mine ? ("You cannot break a shield.", true) : ("They cannot break a shield.", false)); return _bites.Says;
    }
    /// <summary>What the difference means, in words: within a tenth it is even.</summary>
    public static (string Words, bool Warn) Odds(int mine, int theirs)
    {
        bool they = theirs > mine; float more = they ? (float)theirs / mine : (float)mine / theirs; string who = they ? "They are" : "You are"; return more <= 1.1f ? ("An even fight.", false) : ((more < 1.2f ? $"{who} a little stronger." : more < 1.38f ? $"{who} a quarter stronger." : more < 1.75f ? $"{who} much stronger." : more < 2.5f ? $"{who} twice as strong." : $"{who} far stronger."), they);
    }

    // ---------------------------------------------------------------- below: who, how, how hard

    void Below()
    {
        float y = Size.Y - 164; void Row(string label, string what, (string Text, bool On, Action Press)[] keys) { Put(label, Edge, y + 6, Look.Muted); float x = Edge + 92; for (int i = 0; i < keys.Length; i++) { float wide = MathF.Round(Wide(keys[i].Text)) + 26; Push($"{what} {i}", keys[i].Text, new Rect2(x, y, wide, 32), keys[i].On, keys[i].Press); x += wide + 3; } y += 40; }
        Row("You lead", "lead", new[] { "The Hand", "The Collective", "Neither" }.Select((t, i) => (t, _now.Watch ? i == 2 : _now.Side == i, (Action)(() => Lead(i)))).ToArray()); Row(!_now.Watch ? "You" : _now.Side == 0 ? "The Hand" : "Collective", "comes", (_now.Watch ? new[] { "Defends", "Attacks", "Both arrive" } : ["Defend", "Attack", "Both arrive"]).Select((t, i) => (t, (int)_now.Comes == i, (Action)(() => Comes((SpaceChoice.Role)i)))).ToArray()); if (Raid) Put("The enemy", Edge, y + 6, Look.Muted); if (Raid) Put("has a plan of its own", Edge + 92, y + 6, Look.Text); else Row(_now.Watch ? "Both play" : "The enemy", "enemy", new[] { "Easy", "Normal", "Hard" }.Select((t, i) => (t, (int)_now.Grade == i, (Action)(() => Grade((Rules.AdmiralGrade)i)))).ToArray());
        if (_now.Grade == Rules.AdmiralGrade.Hard && _fights.FirstOrDefault(f => f.Id == _now.Fight) is { HardAlso.IsEmpty: false } harder) Put($"One {harder.HardAlso[0].Class} more", Edge + 92 + new[] { "Easy", "Normal", "Hard" }.Sum(t => MathF.Round(Wide(t)) + 29) + 8, y - 34, Ui.Enemy); // who comes on Hard only, said where he chooses it. rule: m7-space-battle §31.1
        float x = Edge; foreach (var (name, text, key, press) in new (string, string, string, Action)[] { ("back", "Back", "Esc", () => Back?.Invoke()), ("help", "Controls", "", Help), ("old", "The old battle", "", () => Old?.Invoke()) }) { bool over = Over(name); Put(text, x, Size.Y - 32, over ? White : Look.Text); float wide = Wide(text); if (key != "") { Put(key, x + wide + 8, Size.Y - 32, Dim); wide += 8 + Wide(key); } Take(name, new Rect2(x - 8, Size.Y - 38, wide + 16, 32), press); x += wide + 28; }
        var go = new Rect2(Size.X - Edge - RightWide, Size.Y - 76, RightWide, 62); bool ready = _now.Ready; Push("start", ready ? _now.Watch ? "Watch" : "To battle" : "Both sides need a ship", go, ready, Start, ready ? 32 : 16); if (ready) ToRight("Enter", go.End.X - 10, go.End.Y - 24, Look.Muted);
    }
}
