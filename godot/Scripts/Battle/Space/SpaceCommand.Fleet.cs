using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Lower left: the player's fleet, one line a ship (70-the-battle-screen, B3): the number of its key, its icon, its name, hull and shield. A second line only for a ship that is chosen, under the pointer or in trouble.
// A click chooses, a second one brings the camera, a double click takes all of its class, Shift adds, a drag over the lines takes them all.
public partial class SpaceCommand
{
    const float FleetWide = 345, RowHigh = 26, RowTwo = 44, RowGap = 4, Dying = 0.12f, Weak1 = 0.25f; // points; share of the hull at which a ship is about to die, and is in danger
    const int Many1 = 4; readonly HashSet<int> _manyOf = new(), _two = new(); int _rowFrom = -1, _rowOver = -1, _rowWas = -1; float _rowRests; const float RowOpens = 0.25f; // the line a drag began on, and the one under the pointer; it opens after so many seconds: a pointer on its way up the list must not push the line away that it is going to

    /// <summary>More than four are chosen, or were until some of them were lost: then each has one line. When the fifth died every row of the other four opened its second line at once, in the worst moment of the fight (the critic of 29 December). It ends when he chooses anew.</summary>
    bool Many()
    {
        if (_chosen.Count > Many1) { if (!_manyOf.SetEquals(_chosen)) { _manyOf.Clear(); _manyOf.UnionWith(_chosen); } return true; }
        if (_manyOf.Count == 0) return false; if (_chosen.Count > 0 && _chosen.All(_manyOf.Contains) && _manyOf.All(i => _chosen.Contains(i) || _view.Ship(i) == null)) return true; _manyOf.Clear(); return false;
    }

    void WriteFleet(SpacePane p)
    {
        var size = Wide; bool many = Many(), inside = _overPanel && p.Box.HasPoint(Pointer); _rowRests = inside && _rowOver == _rowWas ? _rowRests + _step : 0; _rowWas = _rowOver; LayFlocks(inside); if (inside) { if (_rowOver >= 0 && _rowRests > RowOpens) _two.Add(_rowOver); } // while the pointer is on the list no line under it moves: what it opens grows upwards, and nothing closes until it has gone
        else { _two.Clear(); foreach (int i in _numbered) if (_chosen.Contains(i) && !many && !(_clock <= 0 && OrderOf(i) == null) /* "Holding its place" eight times before the start, "Attacking the Mandate" five times in the fight: the list was twice as high, lay over his ships, and said one thing over and over (The Roll Call by hand and the critic, 29 December). The ways on the field say where everybody goes, and the line under the pointer opens */ || Trouble(i) != null || many && _chosen.Contains(i) && PutAway(i) /* the one of all the chosen ones that does not go: its line says so (order 244) */ || OutRow(i) != null /* whoever he chooses: he picks out those that can (the critic of 29 December) */) _two.Add(i); _rowFrom = -1; }
        // too many for the height there is: the second line only where the player is looking
        float all = _numbered.Sum(i => (_two.Contains(i) ? RowTwo : RowHigh) + RowGap) + FlocksHigh; bool tight = all > size.Y * 0.62f; if (tight && !inside) _two.RemoveWhere(i => !_chosen.Contains(i) && OutRow(i) == null); float gap = _numbered.Length * (RowHigh + RowGap) > size.Y * 0.62f ? 0 : RowGap;
        float y = size.Y - 16 + gap; if (WhoWaits() is { Length: > 0 } wait) { y -= WaitHigh; p.Words(34, size.Y - 16 - WaitHigh + 4, wait, _view.NextAt >= 0 ? Look.Text : Look.Muted); } y = WriteFlocks(p, y, gap, tight); for (int n = _numbered.Length - 1; n >= 0; n--)
        {
            int id = _numbered[n]; var s = _view.Ship(id); bool two = _two.Contains(id), chosen = _chosen.Contains(id), over = inside && _rowOver == id; float high = two ? RowTwo : RowHigh; y -= high + gap;
            float hull = s == null ? 0 : s.Hull / (float)s.Class.HullMilli, shield = s == null || s.Class.ShieldMilli == 0 ? 0 : s.Shield / (float)s.Class.ShieldMilli; bool hurt = s != null && hull < Weak1; string name = _log.Ships[id].Class;
            if (chosen) p.Fill(0, y - 3, p.Half(3), high + 2, Ui.You); if (Answers(n)) p.Words(16, y, (n + 1).ToString(), chosen ? Bright : Look.Soft); KeptMarks(p, id, 67, y); Icon(p, 34, y + 3, name, s == null ? "words" : hurt ? "danger" : "you", s == null ? 0.3f : hull < Dying && _real % 0.8f > 0.5f ? 0.25f : 1);
            p.Words(76, y, name, s == null ? Look.Dim : chosen || over ? Bright : Look.Text); string outs = s == null || !two ? null : OutRow(id), more = outs != null ? outs : two ? s == null ? null : RowCall(id) is { } call /* also of one that is chosen */ ? call : LetsGo(s) is { } lets /* also of one that is chosen: it is the last call */ ? lets : HardlyHome(id) ? Doing(s) /* also of one that is not chosen: "Shield down" would hide it */ : BombRow(id) is { } bombs ? bombs : Trouble(id) is var (words, _) && (!chosen || many) /* of many it says why this one has a line of its own: "Attacking the Ark" stood there for a Mandate without a shield (the critic) */ && !over ? words : Doing(s) : null; if (more == null && s != null && (WingDoes(id) ?? FieldDoes(id)) is { } flies && two) more = flies; else if (more != null && outs == null && (WingDoes(id) ?? FieldDoes(id)) is { } also && (chosen || over || Trouble(id) == null) /* who is chosen reads what it does, hurt or not, and its squadrons belong to that */) more = Fits(also) ? $"{more}. {also}" : more == Stays(s) || _real - _toldWing.GetValueOrDefault(id, -99) < WingTells ? also : WingBrief(id) is { } brief && Fits(brief) ? $"{more}. {brief}" : more; /* both at once if there is room; else the squadrons alone, when the ship has nothing to tell or they have just been sent; else both, the squadrons in short (silent powers 3) */ bool Fits(string w) => SpacePane.Wide($"{more}. {w}") < FleetWide - 84; _rowLines[id] = more; if (more != null) p.Words(76, y + 18, more, outs != null ? _homeWho.Contains(id) ? Look.Text : Red : Trouble(id) is (_, true) || HardlyHome(id) ? Red : Look.Muted);
            bool quiet = s != null && BehaviourOf(s) == Rules.SpaceBehaviour.Passive; bool fierce = s != null && BehaviourOf(s) == Rules.SpaceBehaviour.Aggressive; if (fierce) p.Picture(218, y + 2, SpaceIcons.Of(SpaceIcons.Aggressive, "words"), strong: 0.7f); /* it leaves the line by itself */ if (quiet) p.Picture(218, y + 2, SpaceIcons.Of(SpaceIcons.Quiet, InReach(s) ? "idle" : "words"), strong: InReach(s) ? 1 : 0.45f); // it holds its fire: brighter while there is somebody it could hit (order 102)
            float after = SpacePane.Wide(name) + (HasStar(id) ? 13 : 0); if (HasStar(id)) Star(p, 81 + SpacePane.Wide(name), y + 7, chosen || over ? Bright : Look.Text); if (IsAbout(id)) { Star(p, 81 + after, y + 7, s == null ? Look.Dim : chosen || over ? Bright : Look.Text, About); after += 13; }
            if (s != null) WingMarks(p, id, 82 + after, y + 2, (quiet || fierce ? 132 : 150) - after); if (s == null) p.Words(336, y, _away.Contains(id) ? "got away" : "lost", Look.Dim, right: true); else { p.Bar(240, y + 6, 96, 4, hull, hurt ? Red : Look.Text); if (s.Class.ShieldMilli > 0) p.Bar(240, y + 12, 96, 3, shield, Ui.You); }
            _spots.Add(new(new Rect2(0, y - gap / 2, FleetWide, high + gap), "ship", id));
        }
        p.Spots.AddRange(_spots); _spots.Clear(); p.Box = new Rect2(0, y - 6, FleetWide, size.Y - y + 6); p.Dark = new Rect2(-10, y + 6, 300, size.Y - y + 10); p.Fades = new Vector4(0, 80, 110, 0);
    }
    readonly List<SpacePane.Spot> _spots = new(); bool InReach(Rules.ShipView s) => _view.Ships.Any(o => o.Side != s.Side && Gap(s, o) <= s.Class.LongReachMm);
    static void Icon(SpacePane p, float x, float y, string cls, string ramp, float strong = 1, bool mirrored = false, int scale = 1) => p.Picture(x, y, SpaceIcons.Class(cls, ramp), scale, strong, mirrored);

    /// <summary>What is wrong with a ship, in one line, and whether it is dangerous; null: nothing.</summary>
    (string Words, bool Bad)? Trouble(int ship)
    {
        if (_view.Ship(ship) is not { } s) return null; if (RowCall(ship) is { } call) return (call, true); if ((s.State & 4) != 0) return ("Engines dead", true); if (s.HeldBy is int by) return ($"Held by the {_log.Ships[by].Class}: break its shield", true); if (LetsGo(s) is { } lets) return (lets, true); if (BombRow(ship) is { } bombs) return (bombs, true); if (s.JumpHeld == Rules.JumpHold.Field) return (s.Side == Side && _view.FreeAt >= 0 ? $"Held, free in {Until(_view.FreeAt)} s" : "Cannot jump: a field holds it", true); if (WardRow(s) is { } fired) return (fired, OnWard(ship, true).Length > 0); if (Goes(ship) is { } going) return (going.Words, false); if (Suffers(s)) return ($"Shot at, holds its fire. {TacticalLook.KeyLabel(Key.C)}: shoot", true); if (s.Class.ShieldMilli > 0 && s.Shield == 0) return (ShieldWords(s), s.Class.HullMilli * Weak1 > s.Hull); if (s.Hull < s.Class.HullMilli * Weak1) return ("Hull " + s.Hull * 100 / s.Class.HullMilli + "%", true);
        string doing = Doing(s); return doing.StartsWith("Held up", StringComparison.Ordinal) || doing.StartsWith("Cannot catch", StringComparison.Ordinal) || ShutIn(ship) && doing.EndsWith("Turn it", StringComparison.Ordinal) ? (doing, false) : null;
    }
    readonly Dictionary<int, string> _rowLines = new(); /// <summary>For the check: the second line as it stands in the list, with its squadrons.</summary>
    public string LineOf(int ship) => _rowLines.GetValueOrDefault(ship) ?? ""; public bool NewsSays(string part) => _news.Any(n => n.Text.Contains(part));
    public string RowSays(int ship) => _view.Ship(ship) is { } s ? Doing(s) : _away.Contains(ship) ? "Got away" : "Lost";

    int _choices; (int Ship, int Choice) _rowTold = (-1, -1); // how often anybody was chosen, by him or by a stop; whom he chose by its row, and nobody has chosen anybody since: a second click there goes to it. Not the first one on a ship that the game had chosen for him
    void OnRow(int ship, InputEventMouseButton b)
    {
        if (b.ButtonIndex == MouseButton.Right) { if (_backing || _turns) Refuse("Click a place on the field", Pointer); else { _rightMark = ship; if (!SendLoose(Vector2.Zero, false) || _chosen.Count > 0) Give(OrdersAt(Vector2.Zero, false, null)); _rightMark = -2; } return; } _rowFrom = ship; if (!Mine(ship)) return; Restores(true);
        if (b.DoubleClick) { var kin = Own().Where(o => o.Class.Name == _log.Ships[ship].Class).Select(o => o.Id).ToArray(); Choose(kin, b.ShiftPressed); if (kin.Length == 1) Follow(); return; }
        if (b.ShiftPressed && _chosen.Contains(ship)) _chosen.Remove(ship); else if (!b.ShiftPressed && _chosen.Count == 1 && _loose.Count == 0 && _chosen[0] == ship && _rowTold == (ship, _choices)) Follow(); else { Choose([ship], b.ShiftPressed); _rowTold = (ship, _choices); }
    }
}
