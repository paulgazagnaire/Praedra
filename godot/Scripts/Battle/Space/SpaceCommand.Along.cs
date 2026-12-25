using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

// The view goes with a chase (order 114). Both fleets fly off over the field, so from the first moment on the nearest of those who run and the nearest of those who hunt stay in the middle of the picture, as near as that allows. The last seconds before a ship jumps belong to it:
// it is seen to die or to go. The first slide, pinch or turn takes the view for good; "Follow" under the clock, or its key, gives it back.
public partial class SpaceCommand
{
    const float InMiddle = 0.66f, LastWide = 9000; // share of the picture both stay inside, a little less than the 70 of 100 that were ordered, for the view comes a moment later; metres across at the most while it belongs to one that jumps
    const float LastSeconds = 7.5f, Lingers = 2, Hastes = 0.9f, StaysWith = 4, ClearlyNearer = 0.7f, OtherHunter = 0.8f; // seconds: before a jump, with one that is gone, the same when another one is about to jump, with one before a nearer one counts; so much nearer another one must be
    const float AlongQuick = 2.6f, AlongFastest = 1.4f, UnderHand = 0.3f; // 1/s, there in about two seconds; pictures a second at the most, and while the pointer moves
    int _runner = -1, _hunter = -1; float _pairAt = -99, _runnerSeen = -99;

    /// <summary>The view goes with the chase by itself; the player has taken it and may give it back.</summary>
    public bool GoesAlong => Chase != null && !Watching && _ours; public bool CanFollow => Chase != null && !Watching && !_ours && !Over && !Opening;
    /// <summary>For the check: whom it keeps in the picture.</summary>
    public (int Runner, int Hunter) Pair => (_runner, _hunter);

    /// <summary>In every picture of the running chase. While a button is held it stands still; while the pointer moves it goes slowly and stays with the same two, so that nothing flees from under a hand that is about to give an order.</summary>
    void GoAlong(float dt)
    {
        if (!_ours || _wreck >= 0 || Over || Opening || dt <= 0) return; bool held = _left || _right, moves = _real - _movedAt < _screen.CameraRestsMs / 1000f; Pairs(held || moves); _eye.Drift(held ? null : AlongView(), AlongQuick, moves ? UnderHand : AlongFastest, dt);
    }
    /// <summary>The player gives the view back: it goes there at once, also while the battle stands.</summary>
    void FollowAgain() { if (!CanFollow) return; Sends(); _ours = true; Pairs(false); if (AlongView() is { } to) _eye.Go(look: to.Look, across: to.Across); }

    /// <summary>Seconds until this ship jumps, if they belong to it already.</summary>
    float JumpsIn(int ship) => Goes(ship) is { Kept: false } g && g.Seconds <= LastSeconds ? g.Seconds : float.PositiveInfinity;
    /// <summary>Who runs and who hunts there: one that is about to jump, or else the two that are nearest to each other. With one that is gone it stays for a moment.</summary>
    void Pairs(bool busy)
    {
        var run = _view.Ships.Where(s => Yours(s.Id) == HuntsMe).Select(s => s.Id).ToArray(); var hunt = _view.Ships.Where(s => Yours(s.Id) != HuntsMe).Select(s => s.Id).ToArray(); float Off(int ship) => hunt.Select(h => Apart(ship, h)).DefaultIfEmpty(0).Min();
        int nearest = run.OrderBy(Off).ThenBy(i => i).FirstOrDefault(-1), last = run.Where(i => float.IsFinite(JumpsIn(i))).OrderBy(i => MathF.Round(JumpsIn(i))).ThenBy(Off).ThenBy(i => i).FirstOrDefault(-1), to = _runner; if (run.Contains(_runner)) _runnerSeen = _clock; float gone = _clock - _runnerSeen;
        if (_runner < 0) to = last >= 0 ? last : nearest; else if (gone > 0) { if (gone >= (last >= 0 ? Hastes : Lingers) && nearest >= 0) to = last >= 0 ? last : nearest; }
        else if (last >= 0) { if (!float.IsFinite(JumpsIn(_runner))) to = last; } else if (!busy && _clock - _pairAt >= StaysWith && Off(nearest) < Off(_runner) * ClearlyNearer) to = nearest;
        if (to != _runner) { _runner = to; _pairAt = _runnerSeen = _clock; _hunter = -1; } if (_runner < 0) return;
        int near = hunt.OrderBy(h => Apart(_runner, h)).ThenBy(h => h).FirstOrDefault(-1); if (near >= 0 && (!hunt.Contains(_hunter) || Apart(_runner, near) < Apart(_runner, _hunter) * OtherHunter)) _hunter = near; else if (near < 0) _hunter = -1;
    }

    /// <summary>Where the view wants to be. Whoever jumps at the same time is in it if there is room; when hunter and runner are too far apart for one picture, it looks from the runner towards the hunter.</summary>
    (Vector3 Look, float Across)? AlongView()
    {
        if (_runner < 0) return null; Vector3 At(int ship) => (_view.Ship(ship) is { } s ? _s.Ships[ship].Flight.Place(_clock) + new Vector3(s.Motion.VX, 0, -s.Motion.VY) / 1e5f * (2 / AlongQuick) /* the view comes so much later: it aims at where they will be */ : Broke(ship) ? _s.Ships[ship].Flight.Pose(_clock).Origin : _s.Ships[ship].Flight.Place(_clock)) with { Y = 0 };
        bool goes = float.IsFinite(JumpsIn(_runner)) || _clock > _runnerSeen; float most = goes ? LastWide : _screen.CameraWidestOwn; var all = new List<Vector3> { At(_runner) };
        if (goes) foreach (int other in _view.Ships.Select(s => s.Id).Where(i => i != _runner && float.IsFinite(JumpsIn(i))).OrderBy(JumpsIn).ThenBy(i => i)) if (Holding([.. all, At(other)], _screen.CameraWidestOwn) != null) { all.Add(At(other)); most = Math.Max(most, Holding(all, _screen.CameraWidestOwn)!.Value.Across); }
        if (_hunter < 0) return Holding(all, most); var from = At(_hunter); if (Holding([.. all, from], most) is { } both) return both; float has = 0, not = 1; for (int i = 0; i < 6; i++) { float t = (has + not) / 2; if (Holding([.. all, all[0].Lerp(from, t)], most) != null) has = t; else not = t; } return Holding([.. all, all[0].Lerp(from, has)], most);
    }
    /// <summary>The nearest picture with all these places in its middle; nothing when it would be wider than most.</summary>
    (Vector3 Look, float Across)? Holding(IReadOnlyList<Vector3> all, float most)
    {
        var size = GetViewportRect().Size; var mid = all.Aggregate(Vector3.Zero, (a, b) => a + b) / all.Count; for (float across = _screen.CameraNearest; ; across = Math.Min(most, across * 1.05f))
        {
            var lens = From(across, _eye.Turn); var look = mid; for (int i = 0; i < 3; i++) look += lens.On(Around(lens, look).GetCenter()); look = _eye.Within(look, across); var box = Around(lens, look); // what is far away is smaller, so the middle of the picture is not the middle between them
            if (box.Position.X >= size.X * (1 - InMiddle) / 2 && box.End.X <= size.X * (1 + InMiddle) / 2 && box.Position.Y >= size.Y * (1 - InMiddle) / 2 && box.End.Y <= size.Y * (1 + InMiddle) / 2) return (look, across); if (across >= most) return null;
        }
        Rect2 Around(Lens lens, Vector3 look) { var box = new Rect2(lens.See(look, all[0]), Vector2.Zero); foreach (var p in all) box = box.Expand(lens.See(look, p)); return box; }
    }

    const float FollowWide = 84, FollowHigh = 24; /// <summary>The key that gives the view back, unless a chosen ship has a field, which has the same one.</summary>
    bool FollowKey => Chase != null && !Watching && !_chosen.Any(i => _view.Ship(i)?.Class.HasField == true);
    /// <summary>Under the clock, as long as the view stands where the player has left it; returns how much room it took.</summary>
    float WriteFollow(SpacePane p, float mid, float y)
    {
        if (!CanFollow) return 0; var box = new Rect2(mid - FollowWide / 2, y + 2, FollowWide, FollowHigh); bool on = box.HasPoint(Pointer), key = FollowKey; if (on) p.Fill(box.Position.X, box.Position.Y, box.Size.X, box.Size.Y, new Color(Ui.You, 0.25f)); p.Frame(box, on ? Ui.You : Look.Line);
        float wide = SpacePane.Wide("Follow"), all = wide + (key ? 10 + SpacePane.Wide("F") : 0), x = MathF.Round(mid - all / 2); p.Words(x, box.Position.Y + 2, "Follow", on ? Bright : Look.Text); if (key) p.Words(x + wide + 10, box.Position.Y + 2, "F", Look.Muted); p.Spots.Add(new(box, "follow", 0)); return FollowHigh + 6;
    }
}
