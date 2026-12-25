using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>How the page before the battle looks: no boxes, a shade behind the words that dissolves into dots, Pixel Operator 16 with names in 32, icons before words, a line only round what is a button. rule: 78-before-and-after-the-battle A, B</summary>
public partial class SpaceBefore
{
    const float Edge = 16, Tiny = 50, TinyStep = 56, RightWide = 360, RowHigh = 24, FleetHigh = 44 + Rules.SpaceFleet.MostShips * RowHigh + 8 + 2 * RowHigh; static readonly Color White = new("e6eaf6"), Dim = Look.Soft;
    float ChartSize => MathF.Floor(Math.Clamp(Size.Y - 128 - 100, 200, 560)); float Mid => Size.X / 2;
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
    static string N(long n) => n.ToString("#,0", CultureInfo.InvariantCulture);
    void Take(string name, Rect2 box, Action press, Action twice = null) => _spots.Add(new Spot(name, box, press, twice));

    /// <summary>A button: the only thing with a line round it.</summary>
    void Push(string name, string text, Rect2 box, bool on, Action press, int size = 16)
    {
        bool over = Over(name); var line = on ? Ui.You : over ? Look.Muted : new Color("2a3a66"); DrawRect(box, on ? new Color(0.106f, 0.192f, 0.286f, over ? 1 : 0.85f) : new Color(0.035f, 0.043f, 0.067f, over ? 0.95f : 0.62f)); Frame(box, line); Centred(text, box.GetCenter().X, box.GetCenter().Y - Face.GetHeight(size) / 2, on || over ? White : Look.Text, size); Take(name, box, press);
    }
    void Frame(Rect2 b, Color c) { DrawRect(new Rect2(b.Position, b.Size.X, 1), c); DrawRect(new Rect2(b.Position.X, b.End.Y - 1, b.Size.X, 1), c); DrawRect(new Rect2(b.Position, 1, b.Size.Y), c); DrawRect(new Rect2(b.End.X - 1, b.Position.Y, 1, b.Size.Y), c); }
    void Icon(string name, bool craft, bool hand, float x, float y, Color ink, float alpha = 1, bool flip = false)
    {
        var grid = PixelIcons.Unit(craft ? UnitIcon.Kind.Fighter : UnitIcon.Kind.Ship, hand, 1, name); if (grid == null) return; if (flip) grid = grid.Select(l => new string(l.Reverse().ToArray())).ToArray(); var ramp = PixelIcons.RampOf(ink); if (alpha < 1) ramp = ramp.Select(c => c with { A = alpha }).ToArray(); PixelIcons.Draw(this, grid, new Vector2(MathF.Round(x), MathF.Round(y + (12 - grid.Length) / 2f)), 1, ramp, ink);
    }

    public override void _Draw()
    {
        _spots.Clear(); var place = _page.Of(_now.Place); _shade.SetShaderParameter("page", Size); _shade.SetShaderParameter("dot", (float)Dots); _shade.SetShaderParameter("per", Per); _shade.SetShaderParameter("gas", new Vector3(place.Gas.R, place.Gas.G, place.Gas.B)); _shade.SetShaderParameter("solid", new Vector3(place.Solid.R, place.Solid.G, place.Solid.B));
        Fights(); Middle(place); float room = Size.Y - 92 - 44 - 14 - 2 * FleetHigh, gap = Math.Clamp(room, 8, 48), second = 14 + FleetHigh + gap; One(14, _now.Side); One(second, 1 - _now.Side); Enemy(second + FleetHigh + 12); Below(); Tip();
    }

    // ---------------------------------------------------------------- left: the fights

    void Fights()
    {
        Put("The new battle", Edge, 10, White, 32); var rows = new List<(string Name, string Title, string Words, bool On, Action Press, Action Twice)>
        {
            ("own", "Your own battle", "Your ships, their ships, your place", _now.Fight == SpaceChoice.Own && !_surprise, () => Show(_own), null), ("surprise", "Surprise me", "A place and a fair enemy you do not expect", _surprise, Surprise, null),
        };
        foreach (var f in _fights) rows.Add(($"fight {f.Id}", f.Name, f.Line.TrimEnd('.'), _now.Fight == f.Id, () => Show(Of(f)), () => { Show(Of(f)); Start(); }));
        float y = 70, high = Math.Min(56, MathF.Floor((Size.Y - 176 - y - 12) / rows.Count)); bool two = high >= 42;
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i]; bool over = Over(r.Name); var box = new Rect2(0, y, 340, high); if (r.On) DrawRect(new Rect2(0, y, 3, two ? 42 : 22), Ui.You); Put(r.Title, Edge, y + 2, r.On || over ? White : Look.Text); if (two) Put(Short(r.Words, 330), Edge, y + 20, over ? Look.Text : Look.Muted); Take(r.Name, box, r.Press, r.Twice); y += high; if (i == 1) { DrawRect(new Rect2(Edge, y - 2, 300, 1), Look.Line); y += 10; }
        }
    }
    static string Short(string text, float room) { if (Wide(text) <= room) return text; while (text.Length > 0 && Wide(text + "...") > room) text = text[..^1]; return text.TrimEnd() + "..."; }

    // ---------------------------------------------------------------- the middle: the place

    void Middle(SpacePage.Place place)
    {
        int which = Array.FindIndex(_places, p => p.Id == _now.Place); var map = _places[which]; Centred(map.Title, Mid, 8, White, 48); Centred(place.Words == "" ? SpaceMap.Of(map.Id).Words : place.Words, Mid, 62, Look.Text); Centred($"{which + 1} of {_places.Length}", Mid, 84, Look.Muted);
        float aside = Math.Max(184, _places.Max(p => Wide(p.Title, 48)) / 2 + 24); /* the same for all places: the next click hits the arrow again */ foreach (var (name, x, pic, step) in new[] { ("before", MathF.Round(Mid - aside - 16), _left, -1), ("next", MathF.Round(Mid + aside), _right, 1) }) { DrawTextureRect(pic, new Rect2(x, 26, 16, 28), false, Over(name) ? White : Look.Text); Take(name, new Rect2(x - 22, 10, 60, 60), () => Place(step)); }
        float size = ChartSize, top = 110; var ground = _grounds[map.Id]; var at = new Vector2(MathF.Round(Mid - size / 2), top); if (_charts.TryGetValue((map.Id, true), out var chart)) DrawTextureRect(chart, new Rect2(at, size, size), false);
        for (int side = 0; side < 2; side++) // yours always comes from the near end
        {
            var ink = side == 0 ? Ui.You : Ui.Enemy; var p = at + Vector2.One * size / 2 + SpaceBeforeChart.Start(ground, side, size); float up = side == 0 ? -1 : 1; if (p.Y < at.Y + size / 2 != (side == 1)) up = -up; float slow = 0; for (int row = 0; row < 7; row++) DrawRect(new Rect2(MathF.Round(p.X) - row * 2 - 1, MathF.Round(p.Y) - up * row * 2 + slow, 4 * row + 2, 2), ink);
            for (int k = 1; k <= 3; k++) for (int d = -k; d <= k; d++) if (((d + k) & 1) == 0) DrawRect(new Rect2(MathF.Round(p.X) + d * 4 - 1, MathF.Round(p.Y) - up * (14 + k * 5), 2, 2), ink with { A = 0.7f - k * 0.17f });
        }
        float left = MathF.Round(Mid - _places.Length * TinyStep / 2), low = Size.Y - 70; for (int i = 0; i < _places.Length; i++)
        {
            var box = new Rect2(left + i * TinyStep, low, TinyStep, TinyStep); string name = $"place {_places[i].Id}", id = _places[i].Id; bool on = i == which, over = Over(name); if (on) { DrawRect(box, new Color(0.106f, 0.192f, 0.286f, 0.6f)); Frame(box, Ui.You); } if (_charts.TryGetValue((id, false), out var tiny)) DrawTextureRect(tiny, new Rect2(box.Position + Vector2.One * (TinyStep - Tiny) / 2, Tiny, Tiny), false, Colors.White with { A = on || over ? 1 : 0.72f }); Take(name, box, () => Go(id)); if (over && !on) Centred(_places[i].Title, box.GetCenter().X, low - 22, Look.Text);
        }
    }

    // ---------------------------------------------------------------- right: the fleets

    string _tip = ""; Vector2 _tipAt;
    /// <summary>One fleet: its ships, one line each, and under them everything its side has. The lists stand still while ships come and go, so that the next click hits what the last one hit.</summary>
    void One(float top, int side)
    {
        bool hand = side == 0, mine = side == _now.Side; var ink = mine ? Ui.You : Ui.Enemy; float left = Size.X - Edge - RightWide, right = Size.X - Edge; var fleet = _now.Fleets[side]; Put(hand ? "The Hand" : "The Collective", left, top - 4, ink, 32); ToRight(N(fleet.Worth(_data)), right, top + 6, Look.Text); float y = top + 44;
        for (int i = 0; i < fleet.Ships.Length; i++, y += RowHigh)
        {
            var s = fleet.Ships[i]; int which = i; string name = $"ship {side} {i}"; bool over = Over(name); Take(name, new Rect2(left - 4, y - 2, RightWide + 4, RowHigh), () => Drop(side, which)); Icon(s.Class, false, hand, left, y + 4, ink, flip: !hand); Put(s.Class, left + 42, y, over ? White : Look.Text);
            float x = left + 148, step = Math.Min(17, 184f / Math.Max(1, s.Squadrons.Length)); for (int k = 0; k < s.Squadrons.Length; k++) { int place = k; string wing = $"wing {side} {i} {k}"; if (Over(wing)) DrawRect(new Rect2(x - 1, y + 18, Math.Min(step, 16), 1), White); Icon(s.Squadrons[k], true, hand, x, y + 4, ink, flip: !hand); Take(wing, new Rect2(x - 1, y - 2, step, RowHigh), () => Turn(side, which, place)); if (Over(wing)) Say($"{s.Squadrons[k]}. {_page.Class(s.Squadrons[k])} Click for the next kind.", y); x += step; }
            if (over) { ToRight("take away", right, y, Ui.Warn); } else ToRight(N(_data[s.Class].Worth), right, y, Dim);
        }
        for (int i = fleet.Ships.Length; i < Rules.SpaceFleet.MostShips; i++, y += RowHigh) DrawRect(new Rect2(left + 12, y + 9, 8, 2), Look.Line);
        bool full = _full.At > 0 && _full.Side == side; y += 8; if (fleet.Ships.Length == 0) Put("Click ships below to add them.", left + 42, top + 44, Look.Muted); if (full) ToRight("Eight is the most.", right, top + 24, Ui.Warn);
        var all = _data.Classes.Where(c => c.Side == side && c.Size != Praedra.Core.Battle.SizeClass.Fighter && PixelIcons.Unit(UnitIcon.Kind.Ship, hand, 1, c.Name) != null).OrderBy(c => c.Troops > 0 && c.Batteries.IsEmpty || c.Small && c.Troops > 0).ThenByDescending(c => c.Cost).ThenBy(c => c.Name, StringComparer.Ordinal).ToArray(); int across = 8; float each = RightWide / across;
        for (int i = 0; i < all.Length; i++)
        {
            var c = all[i]; string name = $"add {side} {c.Name}"; var box = new Rect2(left - 4 + i % across * each, y + i / across * RowHigh, each, RowHigh); bool over = Over(name); Icon(c.Name, false, hand, box.Position.X + 4, box.Position.Y + 6, ink, over ? 1 : 0.62f, !hand); Take(name, box, () => Add(side, c.Name)); if (over) { DrawRect(new Rect2(box.Position + new Vector2(4, RowHigh - 2), each - 8, 1), White); Say($"{c.Name}. {_page.Class(c.Name)} Strength {N(c.Worth)}, costs {N(c.Cost)}.", box.Position.Y); }
        }
    }
    /// <summary>What the thing under the pointer is, in one line to the left of the fleets.</summary>
    void Say(string text, float y) { _tip = text; _tipAt = new Vector2(Size.X - Edge - RightWide - 16, y); }
    void Tip()
    {
        if (_tip == "") return; float wide = Wide(_tip) + 24, x = _tipAt.X - wide, y = _tipAt.Y - 2; Cloud(new Rect2(x, y, wide, 26)); Put(_tip, x + 12, y + 3, White); _tip = "";
    }
    /// <summary>A shade behind words that ends in dots, not in a line.</summary>
    void Cloud(Rect2 box)
    {
        var dark = new Color(0.035f, 0.043f, 0.067f, 0.94f); DrawRect(box, dark); int ring = 8; int x0 = (int)(box.Position.X / 2) - ring, x1 = (int)(box.End.X / 2) + ring, y0 = (int)(box.Position.Y / 2) - ring, y1 = (int)(box.End.Y / 2) + ring;
        for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { var p = new Vector2(x * 2, y * 2); if (box.HasPoint(p)) continue; float d = (p - p.Clamp(box.Position, box.End)).Length() / (ring * 2); if (1 - d > SpaceBeforeChart.Dot(x, y)) DrawRect(new Rect2(p, 2, 2), dark); }
    }

    void Enemy(float y)
    {
        float left = Size.X - Edge - RightWide; int mine = _now.Mine.Worth(_data), theirs = _now.Theirs.Worth(_data); Push("fair", "Another fair enemy", new Rect2(left, y, 172, 30), false, Fair); if (mine == 0 || theirs == 0) return; var (words, warn) = Odds(mine, theirs); Put(words, left + 186, y + 5, warn ? Ui.Warn : Look.Muted);
    }
    /// <summary>What the difference means, in words: within a tenth it is even.</summary>
    public static (string Words, bool Warn) Odds(int mine, int theirs)
    {
        bool they = theirs > mine; float more = they ? (float)theirs / mine : (float)mine / theirs; string who = they ? "They are" : "You are"; return more <= 1.1f ? ("An even fight.", false) : ((more < 1.2f ? $"{who} a little stronger." : more < 1.38f ? $"{who} a quarter stronger." : more < 1.75f ? $"{who} half as strong again." : more < 2.5f ? $"{who} twice as strong." : $"{who} far stronger."), they);
    }

    // ---------------------------------------------------------------- below: who, how, how hard

    void Below()
    {
        float y = Size.Y - 164; void Row(string label, string what, (string Text, bool On, Action Press)[] keys) { Put(label, Edge, y + 6, Look.Muted); float x = Edge + 92; for (int i = 0; i < keys.Length; i++) { float wide = MathF.Round(Wide(keys[i].Text)) + 26; Push($"{what} {i}", keys[i].Text, new Rect2(x, y, wide, 32), keys[i].On, keys[i].Press); x += wide + 3; } y += 40; }
        Row("You lead", "lead", new[] { "The Hand", "The Collective" }.Select((t, i) => (t, _now.Side == i, (Action)(() => Lead(i)))).ToArray()); Row("You", "comes", new[] { "Defend", "Attack", "Both arrive" }.Select((t, i) => (t, (int)_now.Comes == i, (Action)(() => Comes((SpaceChoice.Role)i)))).ToArray()); if (Raid) Put("The enemy", Edge, y + 6, Look.Muted); if (Raid) Put("has a plan of its own", Edge + 92, y + 6, Look.Text); else Row("The enemy", "enemy", new[] { "Easy", "Normal", "Hard" }.Select((t, i) => (t, (int)_now.Grade == i, (Action)(() => Grade((Rules.AdmiralGrade)i)))).ToArray());
        float x = Edge; foreach (var (name, text, key, press) in new (string, string, string, Action)[] { ("back", "Back", "Esc", () => Back?.Invoke()), ("help", "Controls", "", Help) }) { bool over = Over(name); Put(text, x, Size.Y - 32, over ? White : Look.Text); float wide = Wide(text); if (key != "") { Put(key, x + wide + 8, Size.Y - 32, Dim); wide += 8 + Wide(key); } Take(name, new Rect2(x - 8, Size.Y - 38, wide + 16, 32), press); x += wide + 28; }
        var go = new Rect2(Size.X - Edge - RightWide, Size.Y - 76, RightWide, 62); bool ready = _now.Ready; Push("start", ready ? "To battle" : "Both sides need a ship", go, ready, Start, ready ? 32 : 16); if (ready) ToRight("Enter", go.End.X - 10, go.End.Y - 24, Look.Muted);
    }
}
