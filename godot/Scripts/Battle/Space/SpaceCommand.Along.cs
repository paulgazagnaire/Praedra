using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The view goes with a chase (order 114). Both fleets fly off over the field, so from the first moment on the nearest of those who run and the nearest of those who hunt stay in the middle of the picture, as near as that allows. The last seconds of a ship, before it jumps or breaks, belong to it:
// it is seen to go. The first slide, pinch or turn takes the view for good; "Follow" under the clock, or its key, gives it back. The same in every other battle, where it says "To the fight", and there a second press of 0 does it too.
public partial class SpaceCommand
{
    const float InMiddle = 0.66f, LastWide = 9000; // share of the picture both stay inside, a little less than the 70 of 100 that were ordered, for the view comes a moment later; metres across at the most while it belongs to one that jumps
    const float LastSeconds = 7.5f, Lingers = 2, Hastes = 0.9f, StaysWith = 4, ClearlyNearer = 0.7f, OtherHunter = 0.8f; // seconds: before a jump, with one that is gone, the same when another one is about to jump, with one before a nearer one counts; so much nearer another one must be
    const float AlongQuick = 2.6f, AlongFastest = 1.4f, UnderHand = 0.3f; // 1/s, there in about two seconds; pictures a second at the most, and while the pointer moves
    int _runner = -1, _hunter = -1; float _pairAt = -99, _runnerSeen = -99;

    /// <summary>The view goes with the chase by itself; the player has taken it and may give it back.</summary>
    public bool GoesAlong => Chased && !Watching && _ours; public bool CanFollow => GivesBack && (Chased || _fightsOutside); bool GivesBack => !Watching && !_ours && !Over && !Opening; // he has the view, and could give it back
    /// <summary>For the check: whom it keeps in the picture.</summary>
    public (int Runner, int Hunter) Pair => (_runner, _hunter); public (bool Both, bool Clear, float Across) AlongCan => _alongCan; (bool Both, bool Clear, float Across) _alongCan; /* one picture can hold both, and clear of what is written; how wide it wants to be */ public bool LastsNow => _runner >= 0 && (float.IsFinite(JumpsIn(_runner)) || _clock > _runnerSeen); // it jumps, or is gone: the picture is the runner's alone

    /// <summary>In every picture of the running chase. While a button is held it stands still; while the pointer moves it goes slowly and stays with the same two, so that nothing flees from under a hand that is about to give an order.</summary>
    void GoAlong(float dt)
    {
        if (!_ours || _wreck >= 0 || Over || Opening || dt <= 0) return; bool held = _left || _right, moves = _real - _movedAt < _screen.CameraRestsMs / 1000f; Pairs(held || moves); _eye.Drift(held ? null : AlongView(), AlongQuick, moves ? UnderHand : AlongFastest, dt);
    }
    /// <summary>The player gives the view back: it goes there at once, also while the battle stands.</summary>
    void FollowAgain()
    {
        if (!GivesBack) return; Sends(); _ours = true; _fightsOutside = false; _outside = 0; if (Chased) { Pairs(false); if (AlongView() is { } to) _eye.Go(look: to.Look, across: to.Across); return; }
        _goal = null; _width = 0; _soughtAt = -99; var those = Fighters(); if (those.Length == 0) { those = [.. Own().Select(s => s.Id)]; _coming = -1; _reaches = _screen.CameraWidest; if (those.Length > 0) _first = those[0]; } if (those.Length == 0) { _eye.Free(); return; } // nobody is near yet: back to his own ships. The whole field stayed, and the second 0 was a key that does nothing (its critic, before the start and until the first contact)
        var all = Held(those); var blocks = Blocks(); var from = (_eye.Look, _screen.CameraNearest); /* as near as all of it allows, and not the picture there is because they are all in it somewhere */ if ((Frame(all, from, _reaches, blocks) ?? Frame(all, from, _screen.CameraWidestBig, blocks)) is { } fight) _eye.Go(look: fight.Look, across: fight.Across); else _eye.Go(look: Known(_first), across: _reaches); // at once, also while the battle stands: a key that does nothing is pressed again
    }
    bool _fightsOutside; float _outside; const float OutFor = 3; // seconds, on the clock on the wall
    /// <summary>In every picture: he has the view, and somebody who shoots is not in it. River of Stone as a stranger: one press of 0, and for almost four minutes the view followed nobody, the enemy he was shooting at lay under the ship's card and then outside, and nothing said how to hand it back.</summary>
    void LooksOutside(float dt)
    {
        if (!GivesBack || Chased || _eye.Rides || !_begun) { _outside = 0; _fightsOutside = false; return; }
        var shoot = _view.Ships.Where(s => Fires(s.Id)).Select(s => s.Id).ToArray(); bool outside = _eye.Follows ? shoot.Length > 0 && !shoot.Any(InPicture) /* he went to this ship himself (its number twice): only when nobody at all who shoots is beside it. A Statute and a Writ died outside the picture, and no button told him how to get there (its critic) */
            : shoot.Any(i => !InPicture(i)) || _chosen.Any(i => OrderOf(i) is { Kind: Rules.SpaceOrderKind.Attack } o && _view.Ship(o.Target) != null && !InPicture(o.Target));
        _outside = Math.Clamp(_outside + (outside ? dt : -dt), 0, OutFor); if (_outside >= OutFor) _fightsOutside = true; else if (_outside <= 0) _fightsOutside = false;
    }

    /// <summary>Seconds until this ship jumps, if they belong to it already.</summary>
    float JumpsIn(int ship) => Goes(ship) is { Kept: false } g && g.Seconds <= LastSeconds ? g.Seconds : float.PositiveInfinity;
    /// <summary>Seconds until this ship breaks, if it goes on losing as much as in the last ones, and if that is soon.</summary>
    float BreaksIn(int ship)
    {
        if (_view.Ship(ship) is not { } s || s.Hull * 2 > s.Class.HullMilli || !_drains.TryGetValue(ship, out var was) || was.Count < 2) return float.PositiveInfinity; float left = s.Hull + s.Shield, rate = (was[0].Left - left) / Math.Max(1, _clock - was[0].At); return rate > 0 && left / rate is var soon && soon <= BreaksSoon ? soon : float.PositiveInfinity;
    }
    readonly Dictionary<int, List<(float At, float Left)>> _drains = new(); const float Remembers = 9, BreaksSoon = 9; // what each ship had left in the last seconds, for a look every half second; seconds, seconds
    void Remember(int[] ships)
    {
        foreach (int i in ships) { if (!_drains.TryGetValue(i, out var was)) _drains[i] = was = []; if (was.Count > 0 && _clock - was[^1].At < 0.5f) continue; var s = _view.Ship(i); was.Add((_clock, s.Hull + s.Shield)); was.RemoveAll(w => _clock - w.At > Remembers); }
    }
    /// <summary>The seconds that belong to this ship: until it jumps or breaks.</summary>
    float LastOf(int ship) => Math.Min(JumpsIn(ship), BreaksIn(ship));
    /// <summary>Of those who hunt, the ones who follow: with guns, and under way or sent somewhere. Whoever stays behind, like the troop ships of a convoy, does not hold the view; if nobody follows yet, they all count.</summary>
    int[] Follow(Rules.ShipView[] hunt)
    {
        var armed = hunt.Where(s => s.Class.Batteries.Any(b => b.Gun != Rules.GunKind.Ciws)).ToArray(); if (armed.Length == 0) armed = hunt; var go = armed.Where(s => s.Order is { Kind: not Rules.SpaceOrderKind.Stop } || new Vector2(s.Motion.VX, s.Motion.VY).Length() / 1e5f > UnderWay).ToArray(); return (go.Length > 0 ? go : armed).Select(s => s.Id).ToArray();
    }
    const float UnderWay = 25; // m/s
    /// <summary>Who runs and who hunts there: one that is about to jump or to break, or else the two that are nearest to each other. With one that is gone it stays for a moment.</summary>
    void Pairs(bool busy)
    {
        var run = _view.Ships.Where(s => Yours(s.Id) == HuntsMe).Select(s => s.Id).ToArray(); var hunt = Follow(_view.Ships.Where(s => Yours(s.Id) != HuntsMe).ToArray()); float Off(int ship) => hunt.Select(h => Apart(ship, h)).DefaultIfEmpty(0).Min();
        Remember(run); int nearest = run.OrderBy(Off).ThenBy(i => i).FirstOrDefault(-1), last = run.Where(i => float.IsFinite(LastOf(i))).OrderBy(i => MathF.Round(LastOf(i))).ThenBy(Off).ThenBy(i => i).FirstOrDefault(-1), to = _runner; if (run.Contains(_runner)) _runnerSeen = _clock; float gone = _clock - _runnerSeen;
        if (_runner < 0) to = last >= 0 ? last : nearest; else if (gone > 0) { if (gone >= (_view.Marks.Any(m => m.Id == _runner) ? 0 : last >= 0 ? Hastes : Lingers) /* out of sight, not dead and not away: nothing to look at there */ && (nearest >= 0 || hunt.Length > 0)) to = last >= 0 ? last : nearest; }
        else if (last >= 0) { if (!float.IsFinite(LastOf(_runner))) to = last; } else if (!busy && _clock - _pairAt >= StaysWith && Off(nearest) < Off(_runner) * ClearlyNearer) to = nearest;
        if (to != _runner) { _runner = to; _pairAt = _runnerSeen = _clock; _hunter = -1; } if (_runner < 0) { if (!hunt.Contains(_hunter)) _hunter = hunt.OrderBy(h => LastSeen(h) is { } at ? At1(h).DistanceTo(at) : 0).ThenBy(h => h).FirstOrDefault(-1); return; } // nobody who runs is in sight: with those who look for them
        int near = hunt.OrderBy(h => Apart(_runner, h)).ThenBy(h => h).FirstOrDefault(-1); if (near >= 0 && (!hunt.Contains(_hunter) || Apart(_runner, near) < Apart(_runner, _hunter) * OtherHunter)) _hunter = near; else if (near < 0) _hunter = -1;
    }

    Vector3 At1(int ship) => _s.Ships[ship].Flight.Place(_clock) with { Y = 0 };
    /// <summary>Where the nearest of those who run was seen last, when none of them is in sight.</summary>
    Vector3? LastSeen(int hunter) => _view.Marks.Where(m => Yours(m.Id) == HuntsMe).Select(m => (Vector3?)(Place(m.Motion) with { Y = 0 })).OrderBy(p => p.Value.DistanceTo(At1(hunter))).FirstOrDefault();
    /// <summary>Where the view wants to be. Whoever jumps at the same time is in it if there is room; when hunter and runner are too far apart for one picture, it looks from the runner towards the hunter.</summary>
    (Vector3 Look, float Across)? AlongView()
    {
        if (_runner < 0 && _hunter < 0) return null; Vector3 At(int ship) => (_view.Ship(ship) is { } s ? _s.Ships[ship].Flight.Place(_clock) + SpaceLog.Back(s.Motion.VX / 1e5f, s.Motion.VY / 1e5f) * (2 / AlongQuick) /* the view comes so much later: it aims at where they will be */ : Broke(ship) ? _s.Ships[ship].Flight.Pose(_clock).Origin : _s.Ships[ship].Flight.Place(_clock)) with { Y = 0 };
        if (_runner < 0) { _alongCan.Both = false; return Leaning([At(_hunter)], LastSeen(_hunter), _screen.CameraWidestOwn); } bool goes = LastsNow; float most = goes ? LastWide : _screen.CameraWidestOwn; var all = new List<Vector3> { At(_runner) };
        if (goes) foreach (int other in _view.Ships.Select(s => s.Id).Where(i => i != _runner && Yours(i) == HuntsMe && float.IsFinite(LastOf(i))).OrderBy(LastOf).ThenBy(i => i)) if (Holding([.. all, At(other)], _screen.CameraWidestOwn) != null) { all.Add(At(other)); most = Math.Max(most, Holding(all, _screen.CameraWidestOwn)!.Value.Across); }
        return Leaning(all, _hunter < 0 ? null : At(_hunter), most);
    }
    /// <summary>The picture that holds these places and that one too; if none can, it looks from the first of these towards that one, as far as it goes.</summary>
    (Vector3 Look, float Across)? Leaning(List<Vector3> all, Vector3? also, float most)
    {
        _alongCan.Both = false; if (also is not { } from) return Clear1(all, most); if (Holding([.. all, from], most) != null) { _alongCan.Both = true; return Clear1([.. all, from], most); }
        float has = 0, not = 1; for (int i = 0; i < 9; i++) { float t = (has + not) / 2; if (Holding([.. all, all[0].Lerp(from, t)], most) != null) has = t; else not = t; } return Clear1([.. all, all[0].Lerp(from, has)], most);
    }
    /// <summary>The nearest picture with all these places in its middle; nothing when it would be wider than most. With blocks: and none of them under something written; the picture leans to one side for that, and stays with that side as long as it can.</summary>
    (Vector3 Look, float Across)? Holding(IReadOnlyList<Vector3> all, float most, float least = 0, Rect2[] blocks = null)
    {
        var size = GetViewportRect().Size; var mid = all.Aggregate(Vector3.Zero, (a, b) => a + b) / all.Count; var room = size * InMiddle; for (float across = Math.Max(least, _screen.CameraNearest), not = 0; ; not = across, across = Math.Min(most, across * 1.05f))
        {
            foreach (int side in blocks == null ? Middle1 : Sides1.Prepend(_leans)) if (Try(across, side) is { } look)
            {
                if (not > 0) for (int i = 0; i < 5; i++) { float half = (not + across) / 2; if (Try(half, side) is { } nearer) (across, look) = (half, nearer); else not = half; } if (blocks != null) _leans = side; return (look, across); // no steps: the picture grows and shrinks evenly
            }
            if (across >= most) return null;
        }
        Vector3? Try(float across, int side)
        {
            var lens = From(across, _eye.Turn); var look = mid; for (int i = 0; i < 3; i++) { var b = Around(lens, look); look += lens.On(b.GetCenter() - (room - b.Size).Max(Vector2.Zero) * 0.47f * new Vector2(side % 3 - 1, side / 3 - 1)); } look = _eye.Within(look, across); return Fits(lens, look) ? look : null; // what is far away is smaller, so the middle of the picture is not the middle between them
        }
        Rect2 Around(Lens lens, Vector3 look) { var box = new Rect2(lens.See(look, all[0]), Vector2.Zero); foreach (var p in all) box = box.Expand(lens.See(look, p)); return box; }
        bool Fits(Lens lens, Vector3 look) { var middle = new Rect2((size - room) / 2, room); foreach (var p in all) { var at = lens.See(look, p); if (!middle.HasPoint(at)) return false; if (blocks != null) foreach (var b in blocks) if (b.HasPoint(at)) return false; } return true; }
    }
    static readonly int[] Middle1 = [4], Sides1 = [4, 3, 1, 5, 7, 0, 2, 6, 8]; int _leans = 4; const float ForWords = 1.3f; // the middle of nine; left, up, right, down, the corners; so much wider the picture may be for the sake of what is written
    /// <summary>The same, and if it takes no much wider picture, clear of lists and panels.</summary>
    (Vector3 Look, float Across)? Clear1(IReadOnlyList<Vector3> all, float most)
    {
        if (Holding(all, most) is not { } plain) return null; var clear = Holding(all, Math.Min(Math.Max(most, plain.Across), plain.Across * ForWords), plain.Across, Taken().Select(b => b.Grow(18 * Tall)).ToArray()); var to = clear ?? plain; _alongCan = (_alongCan.Both, clear != null, to.Across); return to;
    }

    const float FollowWide = 84, FollowHigh = 24; /// <summary>The key that gives the view back, unless a chosen ship has a field, which has the same one.</summary>
    bool FollowKey => (Chased || GivesBack) && !Watching && !_chosen.Any(i => _view.Ship(i)?.Class.HasField == true);
    /// <summary>Under the clock, as long as the view stands where the player has left it, in a chase always, else when somebody who shoots is not in it; returns how much room it took.</summary>
    float WriteFollow(SpacePane p, float mid, float y)
    {
        if (!CanFollow) return 0; bool key = FollowKey; string says = Chased ? "Follow" : "To the fight"; float wide = SpacePane.Wide(says), all = wide + (key ? 10 + SpacePane.Wide("F") : 0), broad = Math.Max(FollowWide, all + 24); var box = new Rect2(MathF.Round(mid - broad / 2), y + 2, MathF.Round(broad), FollowHigh); bool on = box.HasPoint(Pointer); if (on) p.Fill(box.Position.X, box.Position.Y, box.Size.X, box.Size.Y, new Color(Ui.You, 0.25f)); p.Frame(box, on ? Ui.You : Look.Line);
        float x = MathF.Round(mid - all / 2); p.Words(x, box.Position.Y + 2, says, on ? Bright : Look.Text); if (key) p.Words(x + wide + 10, box.Position.Y + 2, "F", Look.Muted); p.Spots.Add(new(box, "follow", 0)); return FollowHigh + 6;
    }
}
