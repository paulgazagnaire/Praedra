using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The card after the battle (78-before-and-after-the-battle, D): the camera stays, and over the lower half stand who won and why, the ship that decided it, both fleets with what is left of them, and what the player can do now.
/// First of all, when somebody ran: go after them. No box: the shade of the battle screen under everything, only the buttons have a line. Written on a <see cref="SpacePane"/> like all else in the battle.
/// </summary>
public sealed partial class SpaceAfter : Control
{
    /// <summary>Title, why, what it cost: one line each; the last one may be empty.</summary>
    public string Title = "", Why = "", More = ""; public bool Lesson; /* what decided it, not a count */ public bool Beaten; /* he has lost: then the skull stands at the enemy that hurt him most (order 209) */ public Color Ink = Look.Text; public SpaceAccount Account; public int Side; public (string Own, string Other) Sides = ("You", "Enemy");
    /// <summary>"Two ran. You come out right behind them, and for 2 min they cannot jump.": then there is somebody to go after. Empty: nobody.</summary>
    public string Runs = ""; /// <summary>What the button says that leads there: "Pursue", or when it is they who come after him "Fight on", "Try to get away" when nothing he has left can hurt them, and "See how it ends" when it is over before he could give an order.</summary>
    public string Go = "Pursue";
    /// <summary>"Only your Writ can follow: the Mandate's engines are dead." Empty: all of them can.</summary>
    public string Follow = ""; /// <summary>The chase is being fought to its end in the background: room is kept for what comes of it, which then stands before the line above.</summary>
    public bool Foretells; /// <summary>What came of it: who of them can be caught has an amber arrow, who gets away a grey one. Null: not known yet, or nobody goes after them. rule: m7-pursuit §C13</summary>
    public Rules.ChaseOutlook Outlook; /// <summary>Gold, and Enter, lead him after them only when that is worth it: not while nobody can be caught or they would beat him, and not before the answer is there. Then no other button takes Enter, so that nobody runs into it by habit.</summary>
    bool Urges => Comes ? Known && !NoFight && Go == FightOn : !Foretells || Outlook is { Sure.Length: var sure, Maybe.Length: var maybe } o && sure + maybe > 0 && !(o.Turn && o.Beaten);
    /// <summary>They come after him: whether it is known what comes of it, and whether all of his are dead before he could give an order. Then the line says so and nothing is gold: a press on it would only turn the card over. rule: m7-pursuit §C11</summary>
    public bool Known { get; private set; } public bool NoFight { get; private set; } public const string FightOn = "Fight on", GetAway = "Try to get away", Ends = "See how it ends"; public bool Comes => Go is FightOn or GetAway or Ends; public void Knows(string lost) { Known = true; if (lost != "") { NoFight = true; Foretells = false; Runs = lost; Go = Ends; if (_keys.FindIndex(k => k.Name == "pursue") is >= 0 and var i) _keys[i] = _keys[i] with { Text = Ends }; } }
    /// <summary>Somebody ran, and why nobody goes after him: "Two ran. Your Mandate could hurt them, but its engines are dead." The button is there and grey. Empty: there is nothing to explain.</summary>
    public string Stays = "";
    /// <summary>He has lost a named fight and nobody is to be chased: what helps in this one, the same line as on the page that he waited at, where he decides whether to try it again (the critic of the two convoys, 29 December: "whoever loses has no way to read it again, and that is the moment he wants it").</summary>
    public string Helps = "";
    /// <summary>The Admiral of the side that has won, and what they say; null: nobody anybody has heard of. rule: 79-the-admiral-has-a-face 5</summary>
    public (string Name, string Line)? Victor;
    /// <summary>What was pressed: "pursue", "again", "another", "keep", "new", "watch", "leave".</summary>
    public event Action<string> Does; /// <summary>A battle of the campaign: the only way on is back to the map.</summary>
    public bool Map;
    /// <summary>A battle of the player's own can be kept: "" not yet, else the name it is kept by; null: there is nothing to keep. rule: 69-the-big-night board, order 138</summary>
    public string Kept;
    /// <summary>The battle can be shown once more from its record; Seen: it has been on the screen, a chase that was over at once has not. rule: 69-the-big-night board, order 133</summary>
    public bool Film; public bool Seen = true;

    static readonly Color Amber = new("e0b34f"), Bright = new("e6eaf6"), Line1 = new("2a3a66"), Lost = new("8a8a8a"); // a real grey: blue is the player's
    const string Cannot = "cannot"; // nobody can go after them: the button is grey
    public const float High = 380; const float Deciding = 300, Winning = 188, Slot = 96, Key = 40; SpacePane _all, _tag; SpaceShade _shade; float _real, _pop; Vector2 _mouse = new(-1, -1); string _over = ""; int _overOf;
    readonly List<(string Name, string Text, string Hint)> _keys = new();
    /// <summary>The upper edge of the card, also before it can be seen.</summary>
    public float Top => GetViewportRect().Size.Y - High;
    /// <summary>For the checks: everything that is written on it, and where its buttons are.</summary>
    public string Says => string.Join(" | ", new[] { Title, Why, More, Victor is var (name, line) ? $"{name}: {line}" : "" }.Concat(Account.Ships.Select(d => $"{d.Class}: {d.State}, {d.Says()}")).Append(Runs).Append(Follow).Append(Helps).Append(Stays).Append(KeptAs).Where(t => t != "")); public string[] Buttons => _keys.Select(k => k.Text).ToArray();
    public Vector2? At(string name) => _all.Named(name)?.Box.GetCenter() is { } p ? GetGlobalTransform() * p : null;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; _all = new SpacePane { Holds = true, Pressed = (_, s, b) => { if (b is { Pressed: true, ButtonIndex: MouseButton.Left } && s is { Name: not "ship" and not "best" } on) Does?.Invoke(on.Name); } }; _tag = new SpacePane(); AddChild(_shade = new SpaceShade(_all)); AddChild(_all); AddChild(_tag);
        if (Runs != "") _keys.Add(("pursue", Go, "Enter")); else if (Stays != "") _keys.Add((Cannot, Go, "")); var film = ("watch", Seen ? "Watch it again" : "Watch it", "R"); if (Map) { _keys.Add(("leave", "Back to the map", "Enter")); if (Film) _keys.Add(film); } else { _keys.Add(("again", "Again", "")); _keys.Add(("another", "Another start", "")); if (Kept != null) _keys.Add(("keep", "Keep it", "")); _keys.Add(("new", "New battle", "")); if (Film) _keys.Add(film); _keys.Add(("leave", "Main menu", "")); } Write();
    }
    public override void _Input(InputEvent e) { if (e is InputEventMouse && MakeInputLocal(e) is InputEventMouse m) _mouse = m.Position; }
    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (!Visible || e is not InputEventKey { Pressed: true, Echo: false } k) return; string what = k.PhysicalKeycode is Godot.Key.Enter or Godot.Key.KpEnter ? Runs != "" && !Urges ? "" : _keys.First(q => q.Name != Cannot).Name : k.Keycode == Godot.Key.P && Runs != "" ? "pursue" : k.Keycode == Godot.Key.R && Film ? "watch" : ""; if (what == "") return; GetViewport().SetInputAsHandled(); Does?.Invoke(what);
    }
    public override void _Process(double delta)
    {
        if (!Visible) return; _real += (float)delta; var at = _all.At(_mouse); (_over, _overOf) = at is { } s ? (s.Name, s.Of) : ("", 0); _all.MouseDefaultCursorShape = at is { Name: not "ship" and not "best" } ? CursorShape.PointingHand : CursorShape.Arrow; _pop = Mathf.MoveToward(_pop, 1, (float)delta / 0.45f); Write();
    }
    void Write()
    {
        float points = GetWindow().Size.X / Math.Max(1, GetViewportRect().Size.X); _all.Tell(true, 0.05f, points, WriteAll); var deed = _over == "ship" ? Account.Ships[_overOf] : null; _tag.Tell(deed != null, 1, points, p => WriteTag(p, deed)); _shade.Lay(points);
    }

    void WriteAll(SpacePane p)
    {
        var size = GetViewportRect().Size; float mid = MathF.Round(size.X / 2), y = MathF.Round(size.Y - High + 24 * MathF.Pow(1 - _pop, 3)); p.Box = new Rect2(0, y, size.X, High); p.Dark = new Rect2(-10, y + 26, size.X + 20, High + 40); p.Fades = new Vector4(0, 110, 0, 0);
        p.Words(mid, y, Title, Ink, 32, middle: true); p.Words(mid, y + 40, Why, Lesson ? Look.Muted : Look.Text, middle: true); if (More != "") p.Words(mid, y + 60, More, Lesson ? Look.Text : Look.Muted, middle: true);
        // the ship that decided it, first and larger; then both fleets, the enemy above and the player below, as on the page before the battle
        int most = Math.Max(3, Account.Ships.GroupBy(d => d.Side).Max(g => g.Count())); bool told = Account.Best != null; float who = Victor == null ? 0 : Winning, slot = Math.Min(Slot, (size.X - 80 - who - (told ? Deciding + 40 : 0) - 110) / most), wide = who + (told ? Deciding + 40 : 0) + 110 + slot * most, x = MathF.Round(mid - wide / 2); if (Victor is var (name, line)) { Winner(p, x, y + 96, name, line); x += who; } SkullsDrawn.Clear(); if (told) { Decider(p, x, y + 96); x += Deciding; p.Fill(x, y + 100, 1, 150, Line1); x += 40; }
        NamesDrawn.Clear(); PicturesDrawn.Clear(); Row(p, 1 - Side, x, y + 92, slot * most); Row(p, Side, x, y + 172, slot * most);
        // what to do now
        float at = 0, all = _keys.Sum(k => WideOf(k)) + 12 * (_keys.Count - 1), left = MathF.Round(mid - all / 2), top = size.Y - 24 - Key; p.Words(mid, top - (Foretells || Follow != "" ? 48 : 28), Runs != "" ? Runs : Stays != "" ? Stays : Helps, Runs != "" && Urges ? Amber : Bright, middle: true); if (Follow != "") p.Words(mid, top - 28, Follow, Bright, middle: true);
        foreach (var k in _keys) { Button(p, k, new Rect2(left + at, top, WideOf(k), Key)); if (k.Name == "keep" && KeptAs != "") p.Words(Math.Max(left + at + WideOf(k) / 2, 0), top + Key + 2, KeptAs, Look.Muted, middle: true); at += WideOf(k) + 12; }
    }
    /// <summary>Under the button, where it went.</summary>
    string KeptAs => Kept is null or "" ? "" : $"Under \"Your own battle\": {Kept}";
    static float WideOf((string Name, string Text, string Hint) k) => k.Name is "pursue" or Cannot ? 220 : MathF.Round(SpacePane.Wide(k.Text)) + (k.Hint == "" ? 48 : MathF.Round(SpacePane.Wide(k.Hint)) + 40);
    void Button(SpacePane p, (string Name, string Text, string Hint) k, Rect2 r)
    {
        if (k.Name == Cannot) { p.Frame(r, Look.Line); p.Words(r.GetCenter().X, r.Position.Y + 11, k.Text, Look.Dim, middle: true); return; } // it says that there is such a thing, and the line above why not now
        if (k.Name == "keep" && Kept != "") { p.Frame(r, Look.Line); p.Words(r.GetCenter().X, r.Position.Y + 11, "Kept", Look.Muted, middle: true); return; }
        if (k.Name == "pursue" && !Urges) k.Hint = "";
        bool first = k.Name == "pursue" && Urges, over = _over == k.Name; var ink = first ? Amber : Ui.You; p.Fill(r.Position.X, r.Position.Y, r.Size.X, r.Size.Y, first ? new Color(Amber, over ? 0.34f : 0.18f + 0.06f * MathF.Sin(_real * 3)) : new Color(over ? Line1 : Look.Band, 0.85f)); p.Frame(r, first || over ? ink : Line1); p.Words(k.Hint != "" ? (r.Position.X + r.End.X - 10 - SpacePane.Wide(k.Hint)) / 2 : r.GetCenter().X, r.Position.Y + 11, k.Text, first ? over ? Colors.White : Amber : over ? Bright : Look.Text, middle: true); if (k.Hint != "") p.Words(r.End.X - 10, r.Position.Y + 11, k.Hint, new Color(ink, 0.7f), right: true);
        p.Spots.Add(new(r, k.Name, 0));
    }

    /// <summary>Who has won, beside the ship that decided it.</summary>
    static void Winner(SpacePane p, float x, float y, string name, string line)
    {
        p.Picture(x, y, LeaderArt.For(name, LeaderArt.Setting.ShipWindow) as ImageTexture); y += LeaderArt.H + 6; p.Words(x, y, name, Bright); foreach (string part in SpaceCommand.Broken(line, Winning - 24)) p.Words(x, y += 20, part, Look.Muted);
    }
    /// <summary>The enemy that hurt him most in a battle he has lost; null: he has not, or nobody did.</summary>
    public SpaceDeed Hurt => Beaten ? Account.Worst : null; /// <summary>For the check: where the skull stands in this picture, in its row and at the name of the one that decided it.</summary>
    public readonly List<Vector2> SkullsDrawn = [];
    void SkullBy(SpacePane p, float x, float y) { SpaceCommand.Star(p, MathF.Round(x), MathF.Round(y), new Color("e98181"), SpaceCommand.Skull); SkullsDrawn.Add(new(MathF.Round(x), MathF.Round(y))); }
    void Decider(SpacePane p, float x, float y)
    {
        var d = Account.Best; bool own = d.Side == Side; p.Words(x, y, "It decided the battle", Look.Muted); var of = SpaceIcons.Class(d.Class, own ? "you" : "enemy"); p.Picture(x, y + 26, of, 3, 1, !own); float under = y + 34 + of.GetHeight() * 3; p.Words(x, under, d.Class, own ? Ui.You : Ui.Enemy, 32); under += 38;
        string line = ""; foreach (string word in (Sides.Item1 == "You" ? Account.Line : Account.Line.Replace("your ", "their ")) /* nobody's battle has no "your" */ .Split(' ')) { string more = line == "" ? char.ToUpperInvariant(word[0]) + word[1..] : line + " " + word; if (line != "" && SpacePane.Wide(more) > Deciding - 10) { p.Words(x, under, line, Look.Text); under += 20; line = word; } else line = more; } p.Words(x, under, line, Look.Text);
    }

    /// <summary>Where the names in the two rows stand: a check looks whether one runs into another.</summary>
    public readonly List<Rect2> NamesDrawn = [], PicturesDrawn = []; const float Apart = 3; // so far at least from one picture to the next
    /// <summary>One side in a row: who is there with a bar of what is left of it, dim when it is destroyed, with an arrow when it got away. Each side has the whole width for its own ships: with eight of his against fourteen of theirs "Decree" and "Injunction" stood in one another. A name that would still touch the one before it stands a little lower.</summary>
    void Row(SpacePane p, int side, float x, float y, float room)
    {
        bool own = side == Side; var ink = own ? Ui.You : Ui.Enemy; var all = Account.Ships.Select((d, i) => (d, i)).Where(q => q.d.Side == side).ToArray(); p.Words(x, y + 6, own ? Sides.Own : Sides.Other, ink); int lost = all.Count(q => q.d.Gone); p.Words(x, y + 26, lost == 0 ? "none lost" : $"{lost} of {all.Length} lost", Look.Muted); if (!own && Hurt != null) { SpaceCommand.Star(p, MathF.Round(x), MathF.Round(y + 48), new Color("e98181"), SpaceCommand.Skull); p.Words(x + 14, y + 46, "hurt you most", Look.Muted); } /* what the skull means: between dead ships it read as "this one is dead" */ x += 110; float each = Math.Min(Slot, room / Math.Max(1, all.Length)), end = float.MinValue;
        // Fourteen ships in a row: a Barricade and four Arks hung together like one chain, nobody could count them (the critic). So whoever is long gets more room than a Wasp, and where that is not enough their pictures are half as big.
        float needs(string cls, int times) => Math.Max(SpaceIcons.Class(cls, own ? "you" : "enemy").GetWidth() * times, SpacePane.Wide(cls)); int big = all.Sum(q => needs(q.d.Class, 2) + Apart) <= each * all.Length ? 2 : 1; bool same = all.All(q => needs(q.d.Class, big) + Apart <= each); float spare = (each * all.Length - all.Sum(q => needs(q.d.Class, big))) / Math.Max(1, all.Length);

        foreach (var (d, i) in all)
        {
            float slot = same ? each : needs(d.Class, big) + spare; bool over = _over == "ship" && _overOf == i; var of = SpaceIcons.Class(d.Class, own ? "you" : "enemy"); float mid = x + slot / 2, dark = d.Gone ? 0.26f : d.Away || d.Stayed ? 0.7f : 1; int w = of.GetWidth() * big, h = of.GetHeight() * big; if (d == Hurt) SkullBy(p, mid - 4.5f, y + 16 - h / 2f - 12); p.Picture(mid - w / 2f, y + 16 - h / 2f, of, big, dark, !own); PicturesDrawn.Add(new(mid - w / 2f, y + 16 - h / 2f, w, h)); if (d.Away) Arrow(p, mid + 30, y - 2, own ? Look.Text : Escapes(d) ? Lost : Amber);
            float bar = Math.Min(64, MathF.Floor(slot / 2 - 7) * 2) /* fourteen ships in a row: their bars ran into one line (What the Hand Left, the Computer admiral lead's critic) */; if (!d.Gone) p.Bar(mid - bar / 2, y + 38, bar, 4, d.Hull, d.Hull < 0.35f ? new Color("e98181") : ink); else p.Fill(mid - bar / 2, y + 39, bar, 1, Look.Line); string name = d.Class; float half = SpacePane.Wide(name) / 2; bool low = mid - half < end + 4; if (!low) end = mid + half; NamesDrawn.Add(new(mid - half, y + (low ? 57 : 44), half * 2, 13)); p.Words(mid, y + (low ? 57 : 44), name, over ? Bright : d.Gone ? Look.Dim : Look.Text, middle: true); p.Spots.Add(new(new Rect2(x, y - 6, slot, 72), "ship", i)); x += slot;
        }
    }
    /// <summary>It got away, and going after it would not change that.</summary>
    bool Escapes(SpaceDeed d) => Outlook?.Gone.Contains(d.Id) == true;
    /// <summary>Up and away: 9 by 9.</summary>
    static void Arrow(SpacePane p, float x, float y, Color ink) { for (int i = 0; i < 7; i++) p.Fill(x + i, y + 8 - i, 2, 2, ink); p.Fill(x + 2, y, 7, 2, ink); p.Fill(x + 7, y, 2, 7, ink); }

    void WriteTag(SpacePane p, SpaceDeed d)
    {
        string first = $"{d.Class}, {d.State}{(d == Hurt ? ", hurt you most" : "")}{(Outlook == null || !d.Away ? "" : Outlook.Turn && Outlook.Beaten ? ", it will turn round and fight" : Escapes(d) ? Outlook.Turn ? ", you will hardly destroy it" : ", you will hardly catch it" : Outlook.Sure.Contains(d.Id) ? ", you will probably catch it" : ", you may catch it")}", then = char.ToUpperInvariant(d.Says()[0]) + d.Says()[1..], wings = d.Wings == 0 ? "" : $"{d.WingsLeft} of {d.Wings} squadrons left"; float wide = 16 + new[] { first, then, wings }.Max(t => SpacePane.Wide(t)), high = wings == "" ? 48 : 68; var size = GetViewportRect().Size; var at = (_mouse + new Vector2(16, -high - 12)).Round(); if (at.X + wide > size.X - 4) at.X = size.X - 4 - wide;
        p.Fill(at.X, at.Y, wide, high, new Color(Look.Band, 0.96f)); p.Fill(at.X, at.Y, 2, high, d.Side == Side ? Ui.You : Ui.Enemy); p.Words(at.X + 10, at.Y + 4, first, Bright); p.Words(at.X + 10, at.Y + 24, then, Look.Text); if (wings != "") p.Words(at.X + 10, at.Y + 44, wings, Look.Muted); p.Box = new Rect2(at, new Vector2(wide, high));
    }
}
