using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// An enemy nobody sees any more (order 143). A right click on its mark is an attack on that ship, not a flight to that place: whoever hunts it turns on it as soon as it is seen. And when a big one comes back near a ship of the player, a line says where, and the battle stops as at the first sight.
public partial class SpaceCommand
{
    /// <summary>Where the player's side saw this ship last; null: it sees it now, or has seen that nobody is there any more, or never knew it. rule: m7-space-battle §13.6</summary>
    Rules.MarkView LostAt(int ship) => ship < 0 || _view.Ship(ship) != null ? null : _view.Marks.FirstOrDefault(m => m.Id == ship);

    readonly Dictionary<int, (Vector3 At, float Half, float When)> _marked = new(); const float MarkMeant = 0.5f; bool _asPlace; /* what is asked for is a flight to the place itself, from the ring */ // the marks of the last half second: one that goes in the moment of the click, because its ship is seen again, was still meant
    /// <summary>The enemy whose mark lies under this point, or whose words do ("Ark, seen 50 s ago"); -1: none. It may have come into sight in this very moment.</summary>
    int MarkAt(Vector2 p)
    {
        if (_asPlace || Watching || Over || Nobody || _backing || _turns || _puts >= 0) return -1; foreach (var (ship, icon) in _markIcons) if (icon.HasPoint(p) && LostAt(ship) != null) return ship; /* the icon beside the outline is the ship too: under it stood "Move" (the critic of 28 December) */ float least = float.MaxValue; int best = -1; foreach (var (ship, (at, half, when)) in _marked) { if (_real - when > MarkMeant || Yours(ship) || LostAt(ship) == null && _view.Ship(ship) == null /* its place has been seen empty */) continue; float off = Screen(at).DistanceTo(p); if (off < Math.Max(16 * Tall, half / Pixel()) && off < least) (least, best) = (off, ship); }
        if (best >= 0) return best; foreach (var (ship, icon) in _markIcons) if (icon.Grow(4).HasPoint(p) && LostAt(ship) != null) return ship; foreach (var (ships, _, box) in _lost) if (box.HasPoint(p) && ships.Where(s => LostAt(s) != null).OrderByDescending(s => _log.Ships[s].Length).ThenBy(s => s).Select(s => (int?)s).FirstOrDefault() is int said) return said; return -1; // words for several of them mean the biggest
    }
    void KeepMarks() { foreach (var m in _view.Marks) _marked[m.Id] = (Place(m.Motion), m.Class.BoxLengthMm / 2000f, _real); }

    /// <summary>The chosen ships that can shoot go after it, together, at the pace of the slowest, and small ones cover the biggest of them (order 165); null: none of them can, so they only go there.</summary>
    Rules.SpaceOrder[] HuntOrders(int lost, Rules.AttackManner? how = null) { var those = _chosen.Where(i => _view.Ship(i)?.Class.LongReachMm > 0).ToArray(); return those.Length == 0 ? null : [.. Rules.SpaceBattle.HuntTogether(_view, those, lost, i => how ?? ClickManner(i, lost))]; }

    /// <summary>At the pointer: "Hunt the Ark", and how long the way is.</summary>
    (string, string, bool)? OnMark(int lost, string takes)
    {
        if (_view.Ship(lost) is { } seen) return OnFoe(seen); string name = _log.Ships[lost].Class; if (HuntOrders(lost) == null) return ("Move", takes, false); return (_chosen.All(c => Hunts(c) == lost || OrderOf(c)?.Until == lost) ? $"Hunting the {name}" : $"Hunt the {name}", takes, false);
    }
    /// <summary>The enemy out of sight that this ship is after, -1: none.</summary>
    int Hunts(int ship) => OrderOf(ship) is { } o && o.Target >= 0 && (o.Kind == Rules.SpaceOrderKind.Attack || o.HuntsOn) && _view.Ship(o.Target) == null ? o.Target : -1;
    /// <summary>In the list: "Hunting the Ark, seen 50 s ago"; once its place has been seen empty that it looks for it, and when it has come there that nobody is there.</summary>
    string HuntWords(Rules.ShipView s, int lost)
    {
        string name = _log.Ships[lost].Class; if (OrderOf(s.Id) is { HuntsOn: true }) return $"Hunting the {name}, something is there"; if (LostAt(lost) is not { } mark) return PlanOf(s.Id) != null || s.Motion.Speed > 5 ? $"Looking for the {name}" : $"The {name} is not here"; return $"Hunting the {name}" + (mark.Tick > 0 ? $", seen {Long(Math.Max(1, (_view.Tick - mark.Tick) / 10))} ago" : "");
    }

    readonly HashSet<int> _huntedNow = new(); /// <summary>For the check: the enemies out of sight that somebody hunts now.</summary>
    public IReadOnlyCollection<int> HuntedNow => _huntedNow;
    /// <summary>In every picture: the place where a hunted ship was seen last has been seen, and nobody is there. It says so once.</summary>
    void MindHunts()
    {
        if (Watching || Over) { _huntedNow.Clear(); return; } foreach (int lost in _huntedNow.ToArray()) if (LostAt(lost) == null && (_view.Ship(lost) != null || !Own().Any(s => OrderOf(s.Id) is { } o && o.Target == lost && (o.Hunts || o.HuntsOn)))) /* the hunt is over in the tick after the place was seen empty, or goes on to a "?" */ { _huntedNow.Remove(lost); if (_view.Ship(lost) == null && !_away.Contains(lost) && !_log.Deaths.Any(d => d.Ship == lost)) Put(-1, $"The {_log.Ships[lost].Class} is not here.", false); }
        foreach (var s in Own()) if (Hunts(s.Id) is >= 0 and int now && LostAt(now) != null) _huntedNow.Add(now);
    }

    // ---- a big one is back

    const float NearAgain = 8, StopsAgain = 60; /* order 143: kilometres from a ship of the player; seconds between two such stops */ float _sightStop = -999; (int Ship, float Last) _back = (-1, 0); // when the battle stopped last because of an enemy; the one it is to stop for now although it was seen before, and when that was
    /// <summary>For the check: when the battle stopped by itself last because an enemy came into sight.</summary>
    public float SightStop => _sightStop; /// <summary>And the words under the clock while it stands.</summary>
    public string WaitsSays => _waitsFor;
    /// <summary>It has been out of sight for twenty seconds or more, and it can break a shield: where it is, and near a ship of the player the battle stops, by the same switch as at the first sight.</summary>
    void ComesBack(int ship, float last)
    {
        if (_view.Ship(ship) is not { } foe || Own().MinBy(s => Gap(s, foe)) is not { } near) return; float far = Gap(near, foe) / 1e6f; string says = $"The {_log.Ships[ship].Class} again, {(far < 0.95f ? $"{Math.Max(100, Mathf.RoundToInt(far * 10) * 100)} m" : $"{Mathf.RoundToInt(far)} km")} off your {near.Class.Name}"; _sighted.Add(says); Put(ship, says, false); _closing.TryAdd(ship, -1); // a ring and time to read, also when the battle does not stop for it
        if (far < NearAgain && foe.Class.Worth >= _screen.ReturnWorth /* not for a Hauler */ && !foe.Leaving /* nor for one that is on its way out: it stood for an Ark with 7% of its hull left, two seconds after the space bar (the critic of build 31, Nowhere to Hide at 3:36) */ && _meets < 0 && _clock - _sightStop >= StopsAgain && StopsAtContact && _stopsSight && _screen.StopAtFirstContact && _ready) { (_meets, _meetsAt) = (ship, _clock + Appears); _back = (ship, last); }
    }
}
