using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The right side: the fights of the list, or the player's own battle put together class by class; below it the ship under the pointer, from above, and what it is good for.
public partial class SpaceDoor
{
    const float CardHigh = 222;
    void WriteList(SpacePane p)
    {
        float x = ListX, y = 18; p.Box = new Rect2(x - 8, 0, ListWide + 8, Wide.Y - CardHigh - 30); x += Tab("Fights", "fights", !_c.Mine, x) + 28; Tab("Your own battle", "own", _c.Mine, x); if (_c.Mine) WriteOwn(p, ListX, 56); else WriteFights(p, ListX, 56);
        float Tab(string text, string name, bool on, float at) { if (name == "fights" && _fights.Length == 0) return -28; float w = p.Words(at, y, text, on || _over == name ? Bright : Look.Muted); if (on) p.Fill(at, y + 22, w, 2, Ui.You); p.Spots.Add(new(new Rect2(at - 8, y - 6, w + 16, 34), name, 0)); return w; }
    }

    // ---------------------------------------------------------------- the fights

    void WriteFights(SpacePane p, float x, float y)
    {
        float most = Wide.Y - CardHigh - 90 - 70, step = Math.Clamp((most - y) / Math.Max(1, _fights.Length), 22, 30); for (int i = 0; i < _fights.Length; i++)
        {
            var f = _fights[i]; bool on = f.Id == _c.Fight, over = _over == "fight" && _overOf == i; float y0 = y; if (on) p.Fill(x - 12, y - 1, 3, 20, Ui.You); p.Words(x, y, f.Name, on || over ? Bright : Look.Text); string where = DoorStandIns.Look(on ? _show.Place : f.Ground).Name; p.Words(x + ListWide, y, where, on && _c.Elsewhere != "" ? Amber : Look.Soft, right: true); y += step;
            if (on) { y -= step - 20; foreach (string line in Broken(_c.Elsewhere == "" ? f.Line : "The same ships, but over there.", ListWide - 90)) { p.Words(x, y, line, Look.Muted); y += 18; } bool hot = _over == "change"; float w = SpacePane.Wide("Change it"); p.Words(x + ListWide, y - 18, "Change it", hot ? Bright : Look.Muted, right: true); p.Fill(x + ListWide - w, y + 1, w, 1, hot ? Look.Muted : Line1); p.Spots.Add(new(new Rect2(x, y0 - 4, ListWide - w - 16, y - y0 + 8), "fight", i)); p.Spots.Add(new(new Rect2(x + ListWide - w - 8, y - 22, w + 16, 28), "change", 0)); y += 12; }
            else p.Spots.Add(new(new Rect2(x - 8, y0 - 4, ListWide + 8, step), "fight", i));
        }
        Grades(p, x, y + 10);
    }

    /// <summary>How good the enemy's admiral is.</summary>
    void Grades(SpacePane p, float x, float y)
    {
        p.Words(x, y, "The enemy's admiral", Look.Muted); x += ListWide; foreach (var g in new[] { AdmiralGrade.Hard, AdmiralGrade.Normal, AdmiralGrade.Easy }) { bool on = _c.Grade == g, over = _over == "grade" && _overOf == (int)g; float w = p.Words(x, y, g.ToString(), on || over ? Bright : Look.Muted, right: true); if (on) p.Fill(x - w, y + 20, w, 2, Ui.Enemy); p.Spots.Add(new(new Rect2(x - w - 8, y - 5, w + 16, 32), "grade", (int)g)); x -= w + 20; }
    }

    static IEnumerable<string> Broken(string text, float wide)
    {
        string line = ""; foreach (string word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries)) { string more = line == "" ? word : line + " " + word; if (line != "" && SpacePane.Wide(more) > wide) { yield return line; line = word; } else line = more; } if (line != "") yield return line;
    }

    // ---------------------------------------------------------------- the player's own battle

    float NameHigh => Wide.Y >= 880 ? 26 : 22; // of a line of the lists of classes
    void WriteOwn(SpacePane p, float x, float y)
    {
        int side = _show.Side; y = Roster(p, 1 - side, x, y, "enemy", $"Against you: {Named(1 - side)[..1].ToLowerInvariant()}{Named(1 - side)[1..]}"); Button1("Fair enemy", "fair", x, y + 6, 104); Pair2(y + 11); y += 52;
        p.Words(x, y, "You lead", Look.Text); float at = x + ListWide; foreach (int s in new[] { 1, 0 }) at -= Pick1(Named(s), "side", s, side == s, at, y) + 20; y += 24; p.Words(x, y, "And you", Look.Text); at = x + ListWide; foreach (var (word, of) in new[] { ("Defend", 0), ("Attack", 1) }) at -= Pick1(word, "attack", of, _show.Attacker == side == (of == 1), at, y) + 20; y += 32; Roster(p, side, x, y, "you", "");
        void Pair2(float y1) { float a = x + ListWide; foreach (var g in new[] { AdmiralGrade.Hard, AdmiralGrade.Normal, AdmiralGrade.Easy }) a -= Pick1(g.ToString(), "grade", (int)g, _c.Grade == g, a, y1, Ui.Enemy) + 18; }
        float Pick1(string text, string name, int of, bool on, float right, float y1, Color? ink = null) { bool over = _over == name && _overOf == of; float w = p.Words(right, y1, text, on || over ? Bright : Look.Muted, right: true); if (on) p.Fill(right - w, y1 + 19, w, 2, ink ?? Ui.You); p.Spots.Add(new(new Rect2(right - w - 8, y1 - 3, w + 16, 26), name, of)); return w; }
        void Button1(string text, string name, float x1, float y1, float w) { bool over = _over == name; var box = new Rect2(x1, y1, w, 30); p.Fill(x1, y1, w, 30, new Color(0.035f, 0.043f, 0.067f, 0.62f)); p.Frame(box, over ? Look.Muted : Line1); p.Words(x1 + w / 2, y1 + 5, text, over ? Bright : Look.Text, middle: true); if (over) p.Words(x1 + w + 14, y1 + 5, "another one", Look.Muted); p.Spots.Add(new(box, name, 0)); }
    }

    /// <summary>The classes of a side, the biggest first, three in a line. Returns where it ends.</summary>
    float Roster(SpacePane p, int side, float x, float y, string ramp, string title)
    {
        if (title != "") { p.Words(x, y, title, Look.Text); y += 24; } bool full = (side == _show.Side ? _show.You : _show.Foe).Length >= Rules.SpaceFleet.MostShips; var all = _classes.Select((c, i) => (C: _data[c], I: i)).Where(c => c.C.Side == side).OrderByDescending(c => c.C.Size).ThenByDescending(c => c.C.Cost).ThenBy(c => c.C.Name, StringComparer.Ordinal).ToArray(); int rows = (all.Length + 2) / 3;
        for (int n = 0; n < all.Length; n++) { float cx = x + n / rows * 124, cy = y + n % rows * NameHigh; bool over = _over == "add" && _overOf == all[n].I; p.Picture(cx, cy + 2, SpaceIcons.Class(all[n].C.Name, ramp), 1, full ? 0.4f : over ? 1 : 0.85f, side != _show.Side); p.Words(cx + 37, cy, all[n].C.Name, full ? Look.Dim : over ? Bright : Look.Muted); p.Spots.Add(new(new Rect2(cx - 2, cy - 1, 122, NameHigh), "add", all[n].I)); }
        return y + rows * NameHigh;
    }

    void Set(bool you, ImmutableArray<Rules.FleetShip> fleet) { _c.Own = you ? _c.Own with { You = fleet } : _c.Own with { Foe = fleet }; Changed(); }
    /// <summary>A class is clicked: one more of it, beside those that are there already, the biggest first.</summary>
    void Add(string cls)
    {
        if (!_c.Mine) return; bool you = _data[cls].Side == _c.Own.Side; var fleet = you ? _c.Own.You : _c.Own.Foe; if (fleet.Length >= Rules.SpaceFleet.MostShips) return; int at = fleet.Length; while (at > 0 && Before(cls, fleet[at - 1].Class)) at--; Set(you, fleet.Insert(at, new Rules.FleetShip(cls) { Squadrons = Aboard(cls, 0) }));
        bool Before(string a, string b) => a != b && (_data[a].LengthMm, _data[a].Cost, b).CompareTo((_data[b].LengthMm, _data[b].Cost, a)) > 0;
    }
    /// <summary>A ship of a row is clicked: in the player's own battle it goes. In a fight nothing happens; what it is stands on the card.</summary>
    void Take(bool you, int of) { if (!_c.Mine) return; var fleet = you ? _c.Own.You : _c.Own.Foe; if (of < fleet.Length) Set(you, fleet.RemoveAt(of)); }
    /// <summary>The other side: the two fleets change places, so what was built is not lost.</summary>
    void Lead(int side) { var o = _c.Own; if (o.Side == side) return; _c.Own = o with { Side = side, You = o.Foe, Foe = o.You }; Changed(); }
    ulong _fair; public int FairTook { get; private set; } void Fair() { if (_c.Own.You.IsEmpty) return; ulong began = Time.GetTicksMsec(); if (_fair == 0) _fair = GD.Randi(); ImmutableArray<Rules.FleetShip> foe = []; for (int tries = 0; tries < 8; tries++) { foe = DoorStandIns.Against(_c.Own.You, 1 - _c.Own.Side, ++_fair, _data, _classes); try { if (SpaceChosen.Helpless((_c.Own with { Foe = foe, Number = 0 }).Scene(_design, _data, 0), _data) != 1 - _c.Own.Side) break; } catch (ArgumentException) { } } Set(false, foe.Select(s => s with { Squadrons = s.Squadrons.IsDefaultOrEmpty ? Aboard(s.Class, 0) : s.Squadrons }).ToImmutableArray()); FairTook = (int)(Time.GetTicksMsec() - began); }

    // ---------------------------------------------------------------- squadrons, as they fit

    /// <summary>So many squadrons as a ship has room for, in one of four mixes: 0 half against fighters and half with torpedoes, 1 all against fighters, 2 all with torpedoes, 3 none.</summary>
    ImmutableArray<string> Aboard(string cls, int mix)
    {
        var c = _data[cls]; var all = DoorStandIns.Squadrons(c.Side, _data); if (c.Hangar == 0 || all.Count == 0 || mix == 3) return []; var light = all.Where(q => !DoorStandIns.Bomber(q)).ToArray(); var heavy = all.Where(DoorStandIns.Bomber).ToArray(); int bombers = mix switch { 0 => c.Hangar / 2, 1 => 0, _ => c.Hangar }; if (heavy.Length == 0) bombers = 0; if (light.Length == 0) bombers = c.Hangar;
        return Enumerable.Repeat(light.FirstOrDefault(), c.Hangar - bombers).Concat(Enumerable.Range(0, bombers).Select(i => heavy[i * heavy.Length / bombers])).ToImmutableArray();
    }
    /// <summary>The ships of both rows with squadrons aboard: the player's first, then the enemy's.</summary>
    (bool You, int At) Carrier(int of) => of < 100 ? (true, of) : (false, of - 100);
    void Mix(int of) { var (you, at) = Carrier(of); var fleet = you ? _show.You : _show.Foe; if (!_c.Mine || at >= fleet.Length) return; int now = Enumerable.Range(0, 4).FirstOrDefault(m => Aboard(fleet[at].Class, m).SequenceEqual(fleet[at].Squadrons.IsDefault ? [] : fleet[at].Squadrons)); Set(you, fleet.SetItem(at, fleet[at] with { Squadrons = Aboard(fleet[at].Class, (now + 1) % 4) })); }
    string MixWords(int of) { var (you, at) = Carrier(of); var fleet = you ? _show.You : _show.Foe; if (at >= fleet.Length) return ""; var q = fleet[at].Squadrons; return q.IsDefaultOrEmpty ? "No squadrons" : Who(q); }

    // ---------------------------------------------------------------- the ship under the pointer

    string _card; readonly HashSet<string> _planned = new(StringComparer.Ordinal); const int PlanLong = 300, PlanWide = 84;
    /// <summary>The class that was pointed at last, and before that the player's biggest ship.</summary>
    string CardOf()
    {
        string now = _over switch { "you" => _overOf < _show.You.Length ? _show.You[_overOf].Class : null, "foe" => _overOf < _show.Foe.Length ? _show.Foe[_overOf].Class : null, "add" => _classes[_overOf], _ => null }; if (now != null) _card = now; string c = _card ?? _show.You.Concat(_show.Foe).OrderBy(s => _data[s.Class].Side != _show.Side).ThenByDescending(s => _data[s.Class].Cost).FirstOrDefault()?.Class;
        if (c != null && _planned.Add(c)) Task.Run(() => { try { SpaceIcons.From(SpaceShips.Get(c), PlanLong, PlanWide); lock (_ready) _ready.Add(c); } catch (Exception e) { GD.PushWarning($"no picture of the {c}: {e.Message}"); } }); return c;
    }
    readonly HashSet<string> _ready = new(StringComparer.Ordinal);

    void WriteShip(SpacePane p)
    {
        var c = _data[CardOf()]; bool you = c.Side == _show.Side; float x = ListX, y = Wide.Y - CardHigh - 8, right = x + ListWide; p.Box = new Rect2(x, y, ListWide, CardHigh); p.Words(x, y, c.Name, Bright, 32); var icon = SpaceIcons.Class(c.Name, you ? "you" : "enemy"); p.Picture(right - 32, y + 10, icon, 1, 1, !you);
        bool there; lock (_ready) there = _ready.Contains(c.Name); if (there) { var plan = SpaceIcons.From(SpaceShips.Get(c.Name), PlanLong, PlanWide); p.Picture(x + ListWide / 2 - plan.Of.GetWidth() / 2f, y + 84 - plan.Of.GetHeight() / 2f, plan.Of); }
        float ty = y + 134; if (_screen.ClassWords.TryGetValue(c.Name, out string words)) foreach (string line in Broken(words, ListWide)) { p.Words(x, ty, line, Look.Text); ty += 20; } ty += 4; float tx = x; foreach (var (what, much) in new[] { ("Hull", $"{c.HullMilli / 1000}"), ("Shield", $"{c.ShieldMilli / 1000}"), ("Squadrons", c.Hangar > 0 ? $"{c.Hangar}" : ""), ("Cost", $"{c.Cost}") }) if (much != "") { tx += p.Words(tx, ty, what, Look.Muted) + 6; tx += p.Words(tx, ty, much, Bright) + 18; }
    }
}
