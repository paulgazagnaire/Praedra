using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Where the camera goes by itself (59-played-again, points 1, 3 and 5): at the first contact so that everybody is in the picture, with the ship that is followed, and to the ship whose end ends the battle. What it does during the fight is in SpaceCommand.Fight.cs. A hand on the trackpad always wins.
public partial class SpaceCommand
{
    // ---------------------------------------------------------------- what a camera would see

    /// <summary>A camera that looks at a place from so many metres across, turned as it is now: its three axes, how far away it stands, and what a unit away from its middle is worth.</summary>
    readonly record struct Lens(Vector3 Right, Vector3 Up, Vector3 Back, float Away, float Half, float Aspect, Vector2 Size)
    {
        /// <summary>Where a place shows. from: the camera's place less the one it looks at is always Back × Away, so only the difference to that one counts.</summary>
        public Vector2 See(Vector3 look, Vector3 at) { var d = at - look; float deep = Math.Max(1, Away - d.Dot(Back)); return Size / 2 * new Vector2(1 + d.Dot(Right) / (deep * Half * Aspect), 1 - d.Dot(Up) / (deep * Half)); }
        /// <summary>The place on the field that shows there, less the one the camera looks at.</summary>
        public Vector3 On(Vector2 p) { var n = p / (Size / 2) - Vector2.One; var way = Right * (n.X * Half * Aspect) - Up * (n.Y * Half) - Back; var from = Back * Away; return from + way * (from.Y / Math.Max(1e-3f, -way.Y)); }
    }
    Lens From(float across, float turn, float slant = SpaceLook.Slant)
    {
        var size = GetViewportRect().Size; float aspect = size.X / Math.Max(1, size.Y), half = Mathf.Tan(Mathf.DegToRad(SpaceLook.Fov / 2)), s = Mathf.DegToRad(slant), a = Mathf.DegToRad(turn); var back = new Vector3(Mathf.Sin(a) * Mathf.Cos(s), Mathf.Sin(s), Mathf.Cos(a) * Mathf.Cos(s)); var right = new Vector3(Mathf.Cos(a), 0, -Mathf.Sin(a));
        return new Lens(right, back.Cross(right), back, across / (2 * half * aspect), half, aspect, size);
    }

    /// <summary>The camera that has all these ships in the free part of the picture, circle and name, no nearer than now and no farther than most, with a good margin if there can be one; nothing when there is none.</summary>
    (Vector3 Look, float Across)? Frame(IReadOnlyCollection<int> ships, (Vector3 Look, float Across) from, float most) => Frame(Circles(ships), from, most, Blocks());
    (Vector3 At, float Reach)[] Circles(IReadOnlyCollection<int> ships) => ships.Select(i => (_s.Ships[i].Flight.Place(_clock) with { Y = 0 }, _s.Ships[i].Long * RingWide)).ToArray(); bool _panels; /* a ship is about to be chosen: the panels that come with it count already */ Rect2[] Blocks() { var taken = Places(_panels).ToArray(); return taken.Length == 0 ? taken : [.. taken, new Rect2(0, 0, GetViewportRect().Size.X, Math.Max(TopRow * GetViewportRect().Size.Y / 810, ClockFoot()))]; } /* all that is written over the field, and nobody stands beside the clock either */ /// <summary>The list, the panel, the enemy's card, the news and the face that speaks, as far as their shade is more than half dark: it reaches farther than they do, and a Rake that stood just beside the panel was half gone in it (the critic of build 28).</summary>
    public IEnumerable<Rect2> Shades() => new[] { _fleet, _ship, _foe, _wire, _face }.Where(p => p != null).Where(p => p.On && p.Dark.HasArea()).Select(p => p.Dark.GrowIndividual(p.Fades.X / 2, p.Fades.Y / 2, p.Fades.Z / 2, p.Fades.W / 2).Intersection(new Rect2(Vector2.Zero, GetViewportRect().Size)));
    const float LeastRoom = 32; // pixels at 810 high
    (Vector3 Look, float Across)? Frame((Vector3 At, float Reach)[] all, (Vector3 Look, float Across) from, float most, Rect2[] blocks) => Frame(all, from, most, blocks, LeastRoom) ?? Frame(all, from, most, blocks, 10);
    (Vector3 Look, float Across)? Frame((Vector3 At, float Reach)[] all, (Vector3 Look, float Across) from, float most, Rect2[] blocks, float enough) // enough: pixels at 810 high between a circle with its name and the picture's edge or whatever is written
    {
        if (all.Length == 0) return null; if (Spare(all, blocks, From(from.Across, _eye.Turn), from.Look, from.Across, enough * Tall) >= enough * Tall) return from;
        for (float across = Math.Min(from.Across, most); ; across = Math.Min(most, across * 1.06f)) { if (Best(all, blocks, across, enough * Tall) is { } look) return (look, across); if (across >= most) return null; }
    }
    /// <summary>The best place to look at from so wide, with all of them in the free part; nothing when there is none.</summary>
    Vector3? Best((Vector3 At, float Reach)[] all, Rect2[] blocks, float across, float enough, (Vector3 At, float Reach)[] free = null) // free: they need not be in the picture, but not under a panel either
    {
        var size = GetViewportRect().Size; var mid = all.Aggregate(Vector3.Zero, (sum, s) => sum + s.At) / all.Length; const float Good = 60; var lens = From(across, _eye.Turn); (float Worth, Vector3 Look) best = (float.NegativeInfinity, default); var away = new Vector3(-lens.Right.Z, 0, lens.Right.X) * -1;
        for (int x = -12; x <= 12; x++) for (int z = -12; z <= 12; z++)
        {
            var look = _eye.Within(mid + lens.Right * (across * 0.035f * x) + away * (across * 0.03f * z), across); float room = Spare(all, blocks, lens, look, across, enough); if (room < enough) continue;
            float worth = Math.Min(room, Good * Tall) - 0.2f * lens.See(look, mid).DistanceTo(size / 2) - (free is { Length: > 0 } ? size.X * Covered(free, blocks, lens, look, across) : 0); if (worth > best.Worth) best = (worth, look);
        }
        return best.Worth > float.NegativeInfinity ? best.Look : null;
    }
    /// <summary>The least distance of any circle with its name to the picture's edge or to something that is written; below nothing: it lies under it. Once it is less than enough nobody needs it exactly.</summary>
    float Spare((Vector3 At, float Reach)[] all, Rect2[] blocks, Lens lens, Vector3 look, float across, float enough, bool hulls = false, bool names = true) // hulls: not the rings; names: with room for them under the rings
    {
        var size = lens.Size; float k = Tall, flat = Mathf.Sin(Mathf.DegToRad(SpaceLook.Slant)), least = 1e9f, metre = size.X / across; foreach (var (at, reach) in all)
        {
            var p = lens.See(look, at); float r = reach * metre * (hulls ? 0.5f / RingWide : 1); var box = new Rect2(p.X - r, p.Y - r * flat, 2 * r, 2 * r * flat).GrowSide(Godot.Side.Bottom, names ? 34 * k : 0); least = Math.Min(least, Math.Min(Math.Min(box.Position.X, box.Position.Y), Math.Min(size.X - box.End.X, size.Y - box.End.Y)));
            foreach (var b in blocks) least = Math.Min(least, Math.Max(Math.Max(b.Position.X - box.End.X, box.Position.X - b.End.X), Math.Max(b.Position.Y - box.End.Y, box.Position.Y - b.End.Y))); if (least < enough) return least;
        }
        return least;
    }

    // ---------------------------------------------------------------- the ship that is followed

    int[] _with = []; int _alone = -1; /* of several that are followed, the one the view is with while they are too far apart, -1: with all of them */ Vector3 _lean, _leanSpeed, _leanHome; int _against = -1; float _againstGone;
    const float LeanFrom = 5000, LeanTo = 5500, LeanShare = 0.4f, LeanQuick = 2.9f, LeanStays = 5; // metres, metres, share of the way to the target, 1/s (there in about 2 s), seconds

    /// <summary>The camera goes to the chosen ships and stays with them, until the player slides it.</summary>
    void Follow()
    {
        if (_chosen.Count == 0) return; Sends(); _withShip = true; Did("follow"); _with = _chosen.ToArray(); _alone = -1; _leanHome = _leanSpeed = Vector3.Zero; _against = -1; _lean = Vector3.Zero; if (Duel() is Vector3 goal) _lean = goal; _aside = _asideTo = Vector3.Zero; _asideAt = -9; _lean += _aside = Aside1(_lean); _eye.Go(follow: Followed);
    }
    /// <summary>For the check: whom the camera follows, and the place it wants to look at for that.</summary>
    public (int[] Ships, Vector3? At) Following => _eye.Follows ? (_with, Followed()) : ([], null);
    Vector3? Followed() => Middle() is Vector3 m ? m + _lean : null;
    /// <summary>In every picture of the running battle: when those it goes with are further apart than the picture, it goes with one of them and never keeps the place between, where nobody is (the Admiral, 26 December, 15:21): the biggest of those that are chosen now, or else of them all, one that fights before the others. It stays with that one until he chooses another of them, or until they are together again.</summary>
    void Parts(float dt)
    {
        if (dt <= 0 || !_eye.Follows || _wreck >= 0 || Over || _with.Length < 2) return; var there = _with.Where(i => _view.Ship(i) != null).ToArray(); if (there.Length == 0) return; int one = -1;
        if (there.Length > 1) { var at = there.Select(i => _s.Ships[i].Flight.Place(_clock)).ToArray(); var mid = at.Aggregate(Vector3.Zero, (a, b) => a + b) / at.Length; var lens = From(_eye.Wanted, _eye.Turn); var room = new Rect2(Vector2.Zero, lens.Size).Grow(-lens.Size.Y * (_alone < 0 ? Leaves1 : Returns1)); if (at.Any(p => !room.HasPoint(lens.See(mid, p)))) { var picked = there.Where(_chosen.Contains).ToArray(); if (picked.Length == 0) picked = there; one = picked.Contains(_alone) ? _alone : picked.OrderByDescending(i => _view.Ships.Any(s => s.Side != Side && Apart(i, s.Id) < _screen.CameraReach)).ThenByDescending(i => _log.Ships[i].Length).ThenBy(i => i).First(); } }
        if (one == _alone) return; _alone = one; _leanHome = _leanSpeed = _lean = Vector3.Zero; _against = -1; if (Duel() is Vector3 goal) _lean = goal; _aside = _asideTo = Vector3.Zero; _asideAt = -9; _lean += _aside = Aside1(_lean); _eye.Go(follow: Followed);
    }
    const float Leaves1 = 0.05f, Returns1 = 0.15f; // of the picture's height: so near its rim one of them may come before the view goes to one alone, and so far inside all must be before it goes with all again
    IEnumerable<int> With1 => _alone >= 0 && _view.Ship(_alone) != null ? [_alone] : _with;
    Vector3? Middle() { var there = With1.Where(i => _view.Ship(i) != null).Select(i => _s.Ships[i].Flight.Place(_clock)).ToArray(); return there.Length == 0 ? null : there.Aggregate(Vector3.Zero, (a, b) => a + b) / there.Length; }

    /// <summary>Whom the followed ship fights, the target of its attack or else the enemy it already fought or the nearest one: then the middle of the picture lies between the two, 60 to 40 (point 5). A target that has just died is looked at for a moment longer.</summary>
    Vector3? Duel()
    {
        if (Middle() is not Vector3 mid) return null; int foe = With1.Select(i => _view.Ship(i) != null && OrderOf(i) is { Kind: Rules.SpaceOrderKind.Attack } o && _view.Ship(o.Target) != null ? o.Target : -1).FirstOrDefault(t => t >= 0, -1);
        if (foe >= 0 && !Near(foe)) foe = -1; bool dies = _against >= 0 && _view.Ship(_against) == null && _log.Deaths.Any(d => d.Ship == _against) && _clock - _againstGone < LeanStays;
        if (foe < 0 && dies) return (_s.Ships[_against].Flight.Place(_clock) - mid) * LeanShare; if (foe < 0 && _against >= 0 && _view.Ship(_against) != null && Near(_against)) foe = _against; if (foe < 0) foe = _view.Ships.Where(s => s.Side != Side && Near(s.Id)).OrderBy(s => Apart(s.Id)).Select(s => s.Id).FirstOrDefault(-1);
        if (foe >= 0) (_against, _againstGone, _leanHome) = (foe, _clock, Vector3.Zero); else _against = -1;
        return foe < 0 ? null : (_s.Ships[foe].Flight.Place(_clock) - mid) * LeanShare; bool Near(int ship) => Apart(ship) < (ship == _against ? LeanTo : LeanFrom); float Apart(int ship) => _s.Ships[ship].Flight.Place(_clock).DistanceTo(mid);
    }

    /// <summary>In every picture of the running battle: the middle glides to where the duel wants it, soft at both ends, and never jumps. While the battle stands still it stays, so that nothing moves away under the pointer.</summary>
    void Lean(float dt)
    {
        if (!_eye.Follows || Over || dt <= 0) return; var goal = Duel() ?? _leanHome; if (!UnderHisHand) _aside = _aside.MoveToward(Aside1(goal), _eye.Across * AsideQuick * dt); /* never while he holds a ship or a way under the pointer (order 233) */ goal += _aside; for (float left = dt; left > 0; left -= 0.02f) { float step = Math.Min(left, 0.02f); _leanSpeed += ((goal - _lean) * LeanQuick * LeanQuick - _leanSpeed * 2 * LeanQuick) * step; _lean += _leanSpeed * step; }
    }

    /// <summary>For the check: how far aside it looks, and where that goes.</summary>
    public (Vector3 Now, Vector3 To) AsideNow => (_aside, _asideTo);
    Vector3 _aside, _asideTo; float _asideAt = -9; const float AsideQuick = 0.08f, AsideMost = 0.3f, AsideRoom = 24; // so far the view with a ship looks past the place between the two, and where that goes; shares of the picture's width: a second, at the most; pixels at 810 high that a new place leaves free beside a panel
    /// <summary>Whoever shoots at the ship the view goes with, and whom it shoots at, does not lie under a panel. Nobody else: for a Wasp behind the buttons that shot at a Writ the picture slid a twelfth aside, and then the Writ lay under the card (the critic, The Canyon at 2:26). So: it looks past the place it would look at, just so far that he is seen; the ship itself stays free. (A stranger, 29 December: his Rake in the middle, and the two who shot it to pieces under its own card.) A place is kept until somebody lies under a panel there too, and a new one has some room to spare, so it never goes to and fro.</summary>
    Vector3 Aside1(Vector3 lean)
    {
        if (_clock >= _asideAt && _clock - _asideAt < 0.5f) return _asideTo; _asideAt = _clock; if (Middle() is not Vector3 mid) return _asideTo = Vector3.Zero; float across = _eye.Wanted; var lens = From(across, _eye.Turn); var screen = new Rect2(Vector2.Zero, lens.Size); var blocks = Blocks(); var panes = Places(_panels).ToArray(); Vector3 Look1(Vector3 aside) => _eye.Within(mid + lean + aside, across);
        var on = With1.Where(i => _view.Ship(i) != null).SelectMany(Tormentors).ToHashSet(); var them = Circles([.. _view.Ships.Where(s => s.Side != Side && (on.Contains(s.Id) || s.Id == _against)).Select(s => s.Id)]).Where(c => screen.HasPoint(lens.See(Look1(Vector3.Zero), c.At)) || screen.HasPoint(lens.See(Look1(_asideTo), c.At))).ToArray(); if (them.Length == 0) return _asideTo;
        int Hidden(Vector3 look, bool wholly) => them.Count(c => { var p = lens.See(look, c.At); float r = wholly ? c.Reach * lens.Size.X / across + AsideRoom * Tall : 0; return !screen.Grow(-r).HasPoint(p) || (wholly ? blocks : panes).Any(b => b.Grow(r).HasPoint(p)); }); // where it is: does its middle lie under a panel; where it might go: is all of it free, with room to spare
        int now = Hidden(Look1(_asideTo), false); if (now == 0 && _asideTo == Vector3.Zero) return _asideTo; var own = Circles([.. With1.Where(i => _view.Ship(i) != null)]); var away = new Vector3(-lens.Right.Z, 0, lens.Right.X) * -1; (float Costs, Vector3 Aside) best = (now + _asideTo.Length() / across, _asideTo);
        for (int x = -10; x <= 10; x++) for (int z = -10; z <= 10; z++)
        {
            var aside = (lens.Right * x + away * z) * (across * AsideMost / 10); if (aside.Length() > across * AsideMost) continue; var look = Look1(aside); float costs = Hidden(look, true) + aside.Length() / across; if (costs < best.Costs - 0.02f && Spare(own, blocks, lens, look, across, 10 * Tall) >= 10 * Tall) best = (costs, aside);
        }
        return _asideTo = best.Aside;
    }

    float _leftFor, _leftUntil = -9; bool _leftTold;
    /// <summary>The first time one of the player's ships leaves the picture, the help line says once how the camera stays with it (point 5); whoever has used the key knows it.</summary>
    void Leaves(float dt)
    {
        if (_leftTold || Over || Opening || _chosen.Count == 0 || _eye.Follows || _done.ContainsKey("follow") || !_edge.Any(e => Mine(e.Ship))) { _leftFor = 0; return; } if ((_leftFor += dt) > 0.7f) { _leftTold = true; _leftUntil = _real + 8; }
    }

    // ---------------------------------------------------------------- the first contact

    /// <summary>All ships of the player and the enemies in sight, in the part of the picture that is free; if that takes more than fifteen kilometres, the new enemy and as many of those round it as there is room for, the nearest first (point 3 and order 140). A ship that was followed is followed on from there. As wide as the battle opened it is no choice of the player's: from there the camera goes nearer.</summary>
    void ShowAll(int foe)
    {
        var foes = _view.Ships.Where(s => s.Side != Side).Select(s => s.Id).ToArray(); var own = Own().Select(s => s.Id).ToArray(); if (own.Length == 0) return; /* the last one went down between the sight and this picture */ int one = _chosen.FirstOrDefault(i => _view.Ship(i) != null, own[0]); var from = (_eye.Look, _eye.Across); if (_home is { } opened && Math.Abs(opened.Across - _eye.Wanted) < opened.Across * 0.001f /* the drift works with its logarithm: after a moment it is no longer the very same number */ || (_ours || !_again /* the first sight of the battle, whoever has the view: two turns of the wheel at the opening are no wish to see the first enemy from 20 km */) && from.Across > _screen.CameraWidestBig) from.Across = Math.Min(from.Across, SpaceEye.Fighting); float most = Math.Min(Math.Max(_screen.CameraWidestBig, from.Across), _eye.Whole.Across);
        int big = own.MaxBy(i => _log.Ships[i].Length); int[] all = [.. own, .. foes];
        bool Roomy1(int[] those) => Stands(Gather(those), most, LeastRoom * Tall, true) != null; bool Tight1(int[] those) => Tight(those, most, true) != null; bool tight = false;
        (Vector3 Look, float Across)? Some(int[] with) { var party = Party(foe, with, big, all, tight ? Tight1 : Roomy1); if (tight) return Tight(party, most); var to = With(party); if (to is not { } most1 || party.Contains(big) || !UnderPanel(most1)) return to; return With(party[..2]) is { } fewer && !UnderPanel(fewer) ? fewer : to; /* rather a Rake less in the picture than his biggest ship under the list */
            (Vector3 Look, float Across)? With(int[] those) => Meeting(those, from, most, [.. all.Except(those)], 1, those.Contains(big) ? -1 : big); bool UnderPanel((Vector3 Look, float Across) p) => Covered(Circles([big]), Blocks(), From(p.Across, _eye.Turn), p.Look, p.Across) > 0; }
        var found = Meeting(all, from, most) ?? (Stands(Gather(all) with { Names = false }, most, 3 * Tall) is { } at ? (at.Look, most) : null); /* rather no room for names than one of them left out */ if (found == null) { tight = !Roomy1([foe, big]) && Tight1([foe, big]); if (!tight && (!_eye.Follows || one == big) && !Roomy1([foe, big])) found = Beside1(foe, big, most, 1) ?? Beside1(foe, big, most, MostOfIt); found ??= Some(_eye.Follows ? [one] : own); } bool stays = _eye.Follows; if (found == null && stays) { found = Some(own); stays = found == null; } /* the followed one is too far from that enemy for one picture: the fight goes first */ var to = found ?? Frame([one, foe], from, most) ?? Frame([one, foe], from, _eye.Whole.Across) ?? _eye.Whole; if (to.Look == _eye.Look && to.Across == _eye.Across) return;
        if (stays && Middle() is Vector3 mid) { _lean = _leanHome = to.Look - mid; _leanSpeed = Vector3.Zero; _eye.Go(across: to.Across, follow: Followed); } else _eye.Go(look: to.Look, across: to.Across);
    }

    /// <summary>From here down the picture is free: above it stand both fleets, the clock and what it says. Points at 810 high.</summary>
    public const float TopRow = 96; public const float OffMiddle = 0.2f; const float Settled1 = 0.13f, Beyond = 1.15f; // so much of the picture's width the middle of the fight may lie off its middle; nearer than this nothing has to move; and so much wider than usual it may get when they only just go into the widest picture, all of them on one side of it
    /// <summary>
    /// A picture in which a stranger sees who stands against whom (order 140): everybody whole and free, nobody beside the clock, and the fight in the middle. The closest view that just holds everybody has its best place in a gap between the panels, with half of the picture
    /// empty; so it goes a few steps wider when that brings the fight nearer to the middle, and it does not take a place where the fight is more than a fifth of the width off. Nothing: there is no such picture.
    /// </summary>
    (Vector3 Look, float Across)? Meeting(int[] ships, (Vector3 Look, float Across) from, float most, int[] free = null, float beyond = Beyond, int never = -1) // free: they need not be in the picture, but better not under a panel either; never: this one least of all, his biggest ship when it does not go into one picture with that enemy: outside of the picture it has a mark at the edge, under the list it has nothing (What the Hand Left, 27 December: the Barricade 7 km north of the Edict)
    {
        var those = Gather(ships) with { Free = Circles(free ?? []), Never = never < 0 ? [] : Circles([never]) }; var beside = those with { Blocks = [.. those.Blocks, .. Shades()] }; foreach (var (room, all) in new[] { (LeastRoom, beside), (10, beside), (10, those) })
        {
            float enough = room * Tall; if (Stands(all, most, enough, true) == null) continue; /* not even in the widest picture: no search for a nearer one */ if (Stand(all, From(from.Across, _eye.Turn), from.Look, from.Across, enough) <= Settled1) return from; (float Price, Vector3 Look, float Across) best = (float.PositiveInfinity, default, 0); float first = 0;
            float widest = most; for (float across = Math.Min(from.Across, most); ; across = Math.Min(widest, across * 1.06f))
            {
                if (Stands(all, across, enough) is var (look, off)) { if (first == 0) first = across; float price = off + 0.5f * MathF.Log(across / first); if (price < best.Price) best = (price, look, across); } if (first > 0 && (across > first * Widened || best.Price < Settled1 / 2)) break; if (across >= widest) { if (first == 0 || widest > most) break; widest = Math.Max(most, Math.Min(most * beyond, Math.Min(_eye.Whole.Across, _screen.CameraWidestBig))); /* 15.5 km is the mark for this picture (the Admiral, 26 December, 19:51): No Way Out opened its first sight 16.4 km wide */ if (across >= widest) break; }
            }
            if (first > 0) return (best.Look, best.Across);
        }
        return null;
    }
    /// <summary>The new enemy, the ship that is followed or else the biggest one of the player, then the other of these two, the one nearest to that enemy, and then whoever is nearest to it, as long as all of them go into one such picture. Without the biggest one when it does not go into one with that enemy.</summary>
    int[] Party(int foe, int[] with, int big, int[] all, Func<int[], bool> fits)
    {
        int near = with.MinBy(i => Apart(i, foe)); var party = new List<int> { foe }; if (with.Length > 1 && fits([foe, big])) party.Add(big); else party.Add(near); foreach (int i in all.Except(party).OrderBy(i => i == big ? 0 : i == near ? 1 : 2).ThenBy(i => Apart(i, foe)).ThenBy(i => i).ToArray()) if (fits([.. party, i])) party.Add(i); return [.. party];
    }
    /// <summary>The widest picture that has them all whole and free by a hair's breadth: their hulls and not their rings, and no room is kept for names. Before the biggest ship of the player lies half under the buttons (the Admiral, 26 December, 19:51). Nothing: there is none.</summary>
    (Vector3 Look, float Across)? Tight(int[] ships, float most, bool any = false) => Stands(Gather(ships) with { Tight = true, Names = false }, most, 3 * Tall, any) is { } at ? (at.Look, most) : null;

    /// <summary>One step further, for the biggest ship of the player and the enemy for whom the battle has just stopped: somebody may stand beside the words under the clock, up to the strip of ships above them. The Barricade came 7.2 km north of the Edict; the view left the Edict, and the ship he was fighting with lay under the list (What the Hand Left, 27 December). share: when even that is not enough, his ship's stern or bow may lie under the buttons, but no more than a fifth of it.</summary>
    const float MostOfIt = 0.6f; (Vector3 Look, float Across)? Beside1(int foe, int big, float most, float share) => Stands(Gather([foe, big]) is var all ? all with { All = [all.All[0], (all.All[1].At, all.All[1].Reach * share)], Blocks = [.. Places(_panels), new Rect2(Wide.X / 2 - 170, 44, 340, 28)], Tight = true, Names = false } : default, most, 3 * Tall) is { } at ? (at.Look, most) : null;

    /// <summary>Ships that are to be in one picture: their circles, what is written over the field, the middle of them all, and half way between those who are farthest apart.</summary>
    readonly record struct Gathered((Vector3 At, float Reach)[] All, Rect2[] Blocks, Vector3 Middle, Vector3 Halfway, Vector3 Right, Vector3 Away) { public (Vector3 At, float Reach)[] Free { get; init; } = []; public (Vector3 At, float Reach)[] Never { get; init; } = []; public bool Tight { get; init; } public bool Names { get; init; } = true; }
    Gathered Gather(int[] ships)
    {
        var all = Circles(ships); var right = From(1, _eye.Turn).Right; var away = new Vector3(right.Z, 0, -right.X); float Half(Vector3 along) => (all.Min(c => c.At.Dot(along)) + all.Max(c => c.At.Dot(along))) / 2;
        return new(all, Blocks(), all.Aggregate(Vector3.Zero, (sum, c) => sum + c.At) / all.Length, right * Half(right) + away * Half(away), right, away);
    }
    /// <summary>The place to look at from so wide that has the fight nearest to the picture's middle, and how far off that still is; any: the first one that will do. Nothing: there is none.</summary>
    (Vector3 Look, float Off)? Stands(Gathered all, float across, float enough, bool any = false)
    {
        var lens = From(across, _eye.Turn); (Vector3 Look, float Off)? best = null; int finer = all.Names ? 1 : 8; /* it only just goes between the clock and the buttons: the steps up and down are small ones */ for (int x = -12; x <= 12; x++) for (int z = -12 * finer; z <= 12 * finer; z++)
        {
            var look = _eye.Within(all.Halfway + all.Right * (across * 0.03f * x) + all.Away * (across * 0.03f / finer * z), across); float off = Stand(all, lens, look, across, enough, best?.Off ?? float.PositiveInfinity); if (off < (best?.Off ?? float.PositiveInfinity)) { best = (look, off); if (any) return best; }
        }
        return best;
    }
    /// <summary>How far the fight is off the picture's middle, as a share of its width; endless when somebody is not free or stands beside the clock, when most of them are in a corner, and when it is no better than that.</summary>
    float Stand(Gathered all, Lens lens, Vector3 look, float across, float enough, float than = float.PositiveInfinity)
    {
        float Off(Vector3 of) => lens.See(look, of).DistanceTo(lens.Size / 2) / lens.Size.X; float off = Off(all.Halfway); return off >= than || Off(all.Middle) > OffMiddle || Spare(all.All, all.Blocks, lens, look, across, enough, all.Tight, all.Names) < enough ? float.PositiveInfinity : off + (all.Free.Length > 0 ? 0.25f * Covered(all.Free, all.Blocks, lens, look, across) : 0) + (all.Never.Length > 0 ? 2 * Covered(all.Never, all.Blocks, lens, look, across) : 0);
    }

    // ---------------------------------------------------------------- the last ship

    int _last1 = -1; float _cardAt = float.PositiveInfinity; const float JumpShows = 1.8f, Glides = 1.5f, Rises = 1.6f, Bursts = 0.42f, LeastWide = 0.31f, MostWide = 0.45f; // seconds; seconds; share of the picture's height the ship stands at while it bursts; share of the picture's width a ship is long: lying across the picture's depth it still shows a fifth
    /// <summary>For the check: the ship the camera went to when the battle was decided, and when the card comes.</summary>
    public int LastShip => _last1; public float CardAt => _cardAt; public float CardTop => CardFrom;

    /// <summary>The battle is decided (point 1): list and panel are gone, nobody gives orders any more, and the camera glides to the ship that counted: the biggest one that has fallen within the last quarter of a minute, whatever ended the battle: a side that can hurt nobody any more gives up so long after its last big ship (68-camera-and-last-points, A3 and A7).</summary>
    void Finale()
    {
        float at = _view.Result.Tick * SpaceLog.Tenth; _chosen.Clear(); if (_from == null) Lay(); _ours = false; int shown = _wreck; _wreck = -1; _last1 = _log.Deaths.Where(d => at - d.At < _screen.KillLastsMs / 1000f && !(Chased && _log.Lefts.Any(l => l.At > d.At + 1)) /* in a chase the one that got away last is looked after, not the wreck of before */).OrderByDescending(d => _log.Ships[d.Ship].Length).ThenByDescending(d => d.At).Select(d => d.Ship).FirstOrDefault(shown); if (Stuck(_view.Result) is { Length: > 0 } stuck) { _last1 = stuck[^1]; _cardAt = at + EndWaits + Glides; if (_last1 != shown) ToWreck(_last1); return; } /* it hangs there and burns, and that is what he came for */
        _cardAt = at + EndWaits; foreach (float jumps in _log.Jumps.Values) if (jumps > at - 2 && jumps < at + 10) _cardAt = Math.Max(_cardAt, jumps + JumpShows); /* the last one out is seen to go */ if (Called1(_view.Result)) { _last1 = -1; _cardAt = Math.Max(_cardAt, at + RollEnds); if (_from == null) _s.NoNames(); /* nothing but the wreck, its lamps and the last name */ ToRoll(); return; } if (_last1 < 0) return; _cardAt = Math.Max(_cardAt, _log.Deaths.First(d => d.Ship == _last1).At + SpaceWar.Burns(_log.Ships[_last1].Length) /* how long a hulk burns goes by the hull of the class, in the rules and in the picture */ + EndWaits); if (_last1 != shown) ToWreck(_last1);
    }

    const float HomeAfter = 7, HomeQuick = 0.25f; // seconds the card has stood over the wreck; pictures a second
    int _turned1 = -1; /// <summary>For the check: the ship the view has turned to under the end card, -1 before.</summary>
    public int TurnedTo => _turned1;
    /// <summary>The wreck burns out and sinks from under the card, and half a minute later the card lay over nothing but clouds (The Convoy and Two Lamps, played by the Maps lead on 29 December). So the view turns slowly to whoever is left: his flagship, else the biggest of his, else the biggest of theirs that he sees. Not when a hand has the camera, not after The Roll Call, whose last picture is the wreck itself, and not from a ship that lies there and still burns.</summary>
    void TurnsHome()
    {
        if (_turned1 >= 0 || _last1 < 0 || !_eye.Follows || _clock < _cardAt + HomeAfter || _view.Result is not { } r || Stuck(r) is { Length: > 0 } || _view.Ship(_last1) != null) return;
        var left = _view.Ships.Where(s => Here(_s.Ships[s.Id])).OrderByDescending(s => Yours(s.Id)).ThenByDescending(s => s.Flagship).ThenByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).FirstOrDefault(); if (left == null) return;
        _turned1 = left.Id; ToWreck(_turned1, Math.Clamp(_s.Ships[_turned1].Flight.Pose(_clock).Origin.DistanceTo(_eye.Look) / _eye.Across / HomeQuick, 4, 12));
    }
}
