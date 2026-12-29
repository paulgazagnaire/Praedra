using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>The head of each fleet on the page before the battle: the window with its Admiral, and the list of those who could be it instead. rule: 79-the-admiral-has-a-face 1</summary>
public partial class SpaceBefore
{
    const float HeadHigh = 80, FaceGap = 12, ListGap = 12, ListName = 24; const float ListTop = 124, ListHighest = 90, ListEnd = 12, SheetEdge = 16; const int ListAcross = 3, WideAcross = 5, MostNarrow = 12; const string Nobody1 = "No Admiral"; // one of the Collective's leaders is called Nobody
    Rules.SpaceLeaders _leaders; int _list = -1; // whose list is open
    /// <summary>Who leads the two fleets that are shown.</summary>
    public (string Hand, string Collective) Admirals => _now.Pair(_leaders); string AdmiralOf(int side) => side == 0 ? Admirals.Hand : Admirals.Collective;

    void Appoint(int side, string name)
    {
        _list = -1; var pair = Admirals; pair = side == 0 ? (name, pair.Collective) : (pair.Hand, name); if (_now.Kept != 0) { Change(_now with { Admirals = pair }); return; } _now = _now with { Admirals = pair }; if (_now.Fight == SpaceChoice.Own) _own = _now; Keep();
    }
    /// <summary>One of each side by chance, for a surprise.</summary>
    (string, string) ByChance() { string One(int side) { var all = Who(side); return all[_dice.Next(all.Length)].Name; } return (One(0), One(1)); }
    Rules.SpaceLeader[] Who(int side) => _leaders.All.Where(l => l.Side == side && LeaderArt.Has(l.Name)).ToArray();

    /// <summary>The window, the name of the side, who leads it, and what that is worth, or which ship it is.</summary>
    void Head(float top, int side)
    {
        bool mine = side == _now.Side; float left = Size.X - Edge - RightWide, x = left + LeaderArt.W + FaceGap; string name = AdmiralOf(side), spot = $"admiral {side}"; var fleet = _now.Fleets[side]; bool over = Over(spot) || _list == side; var box = new Rect2(left, top, LeaderArt.W, LeaderArt.H); Portrait(name, box, over);
        Put(side == 0 ? "The Hand" : "The Collective", x, top - 4, mine ? Ui.You : Ui.Enemy, 32); Put(name, x, top + 32, over ? White : Look.Text); Put(Worth(name, side), x, top + 52, Look.Muted); ToRight(N(fleet.Worth(_data)), Size.X - Edge, top + 52, Look.Text); Take(spot, new Rect2(left, top, x - left + Math.Max(180, Wide(name)), LeaderArt.H), () => { _list = _list == side ? -1 : side; QueueRedraw(); }); OnTheWay(top, side);
    }
    /// <summary>How many of this side are still on their way, beside the name of its Admiral; the pointer on it says who, in the order in which they come. rule: m7-space-battle §31.1, §32</summary>
    void OnTheWay(float top, int side)
    {
        var all = Later(side); if (all.IsEmpty) return; string words = $"{all.Length} to come", name = $"later {side}"; var box = new Rect2(Size.X - Edge - Wide(words), top + 32, Wide(words), 20); bool over = Over(name);
        Put(words, box.Position.X, box.Position.Y, over ? White : side == _now.Side ? Ui.You : Ui.Enemy); Take(name, box, null); if (over) Say($"One for each that {(side == _now.Side ? "leaves or is lost" : "is lost")}: {string.Join(", ", all.Select(s => s.Class))}.", box.Position.Y);
    }
    /// <summary>For the checks: what stands under the name.</summary>
    public string WorthOf(int side) => Worth(AdmiralOf(side), side);
    /// <summary>"All guns hit 22% harder.", when the rules count it, else the ship. And what it means to go without one against somebody who has one.</summary>
    string Worth(string name, int side)
    {
        var fleet = _now.Fleets[side]; if (name == "") return !_data.Params.FightAdmirals || AdmiralOf(1 - side) == "" ? "" : side == _now.Side ? "This makes it harder." : "This makes it easier."; int more = Harder(name); if (more > 0) return $"All guns hit {more}% harder."; return fleet.Ships.IsEmpty ? "" : $"Aboard the {Flag(fleet, _data)}.";
    }
    /// <summary>So many per cent harder do all guns of this Admiral's side hit. rule: m7-space-battle §28.5</summary>
    int Harder(string name) => name != "" && _data.Params.FightAdmirals ? _leaders[name].Leadership / _data.Params.AdmiralStep : 0;
    /// <summary>What a fleet is worth with its Admiral aboard, only for the words that weigh the two: twice as many ships shoot twice as much AND last twice as long, an Admiral does only the first, so it counts half.</summary>
    internal int Strength(int side) => _now.Fleets[side].Worth(_data) * (200 + Harder(AdmiralOf(side))) / 200;
    /// <summary>The class of the flagship; of two equal ones the first, as in the rules. rule: m7-space-battle §28.1</summary>
    public static string Flag(Rules.SpaceFleet fleet, Rules.SpaceData data) => fleet.Ships.MaxBy(s => data[s.Class].Cost).Class;
    /// <summary>Whole points, so that all its dots are alike; a line under it while the pointer is there.</summary>
    void Portrait(string name, Rect2 box, bool over)
    {
        if (name != "" && LeaderArt.For(name, LeaderArt.Setting.ShipWindow) is { } face) DrawTextureRect(face, box, false, over ? Colors.White : new Color(0.92f, 0.92f, 0.95f)); else { DrawRect(box, new Color(0.035f, 0.043f, 0.067f, 0.62f)); Frame(box, over ? Look.Muted : new Color("2a3a66")); Centred(Nobody1, box.GetCenter().X, box.GetCenter().Y - 10, over ? White : Look.Muted); }
        if (over && name != "") DrawRect(new Rect2(box.Position.X, box.End.Y + 2, box.Size.X, 1), White);
    }

    /// <summary>Everybody who can lead this side, over the chart and under the name of the place; a click anywhere else closes it.</summary>
    void List(float top)
    {
        if (_list < 0) return; int side = _list; string now = AdmiralOf(side); var all = Who(side).Select(l => l.Name).Append("").ToArray();
        // as many across as the page is too low for (a large "Interface size"): it begins higher then, and last of all it lies over the fleets
        float step = LeaderArt.H + ListName + ListGap; int fit = Math.Max(1, (int)((Size.Y - ListHighest - ListEnd + ListGap) / step)), across = Math.Max(all.Length > MostNarrow ? WideAcross : ListAcross, (all.Length + fit - 1) / fit), rows = (all.Length + across - 1) / across;
        float wide = across * (LeaderArt.W + ListGap) - ListGap, high = rows * step - ListGap, most = Size.Y - high - ListEnd, least = Math.Min(ListTop, Math.Max(ListHighest, most)), x0 = Math.Max(2 * SheetEdge, Size.X - Edge - RightWide - (across > ListAcross ? 32 : 44) - wide), y0 = Math.Clamp(top, least, Math.Max(least, most));
        var sheet = new Rect2(x0 - SheetEdge, y0 - SheetEdge, wide + 2 * SheetEdge, high + 28); _spots.RemoveAll(s => !s.Name.StartsWith("admiral ", StringComparison.Ordinal) || sheet.Intersects(s.Box)); _spots.Insert(0, new Spot("admirals close", new Rect2(Vector2.Zero, Size), () => { _list = -1; QueueRedraw(); })); Cloud(sheet);
        for (int i = 0; i < all.Length; i++)
        {
            string name = all[i], spot = $"admiral {side} {(name == "" ? Nobody1 : name)}"; var box = new Rect2(x0 + i % across * (LeaderArt.W + ListGap), y0 + i / across * step, LeaderArt.W, LeaderArt.H); bool over = Over(spot), on = name == now; Portrait(name, box, over); if (name != "") Put(name, box.Position.X, box.End.Y + 4, on ? side == _now.Side ? Ui.You : Ui.Enemy : over ? White : Look.Text);
            if (name != "" && _data.Params.FightAdmirals) ToRight($"{_leaders[name].Leadership / _data.Params.AdmiralStep}%", box.End.X, box.End.Y + 4, Dim); Take(spot, new Rect2(box.Position, new Vector2(LeaderArt.W, LeaderArt.H + ListName)), () => Appoint(side, name));
        }
    }
}
