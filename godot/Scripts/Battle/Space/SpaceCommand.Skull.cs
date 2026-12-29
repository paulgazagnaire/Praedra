using System;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

// The enemy that does the most harm (order 209): a small skull, and on its card two words. It answers and does not play: counted over nine fights, whoever did nothing but follow it won 69 of 100, as many as whoever led (the Admiral, 28 December, 10:41). So it stands there only while the pointer rests on that very enemy, and beside it on the end card of a battle he has lost (SpaceAfter.Worst), nowhere else. Which one it is the rules say (View.Worst), the screen works out nothing.
public partial class SpaceCommand
{
    /// <summary>9 by 9.</summary>
    public static readonly string[] Skull = ["..#####..", ".#######.", "#########", "#..###..#", "#..###..#", "####.####", ".#######.", "..#.#.#..", "..#.#.#.."];
    /// <summary>This enemy hurts him most, and he asks: the pointer rests on it, or on its mark at the edge.</summary>
    public bool MostHarm(int ship) => ship >= 0 && !Watching && !Over && _view.Worst == ship && (_under == ship || _edgeOver == ship);

    Vector2? _skullAt; int _skullOf = -1, _skullCorner; const float SkullOut = 0.55f; // where it stands on the screen, for whom, at which of the four corners inside the ring; how far from its middle, each way
    /// <summary>Inside the ring of its ship, at the corner with the most room: not on the hull, not in somebody else's ring, not under anything written. There it stays as long as he asks. No room at all: then only the card has it.</summary>
    void LaySkull()
    {
        _skullAt = null; if (Opening || _view.Worst is not (>= 0 and var ship) || !MostHarm(ship) || _view.Ship(ship) == null || !_s.Ships[ship].Node.Visible) { _skullOf = -1; return; }
        var it = _s.Ships[ship]; var mid = it.Node.Position with { Y = 0 }; if (!InFront(mid)) return; float metre = Pixel(), half = Math.Max(it.Long * RingWide * SkullOut, 13 * metre), beam = it.Kind.Size.X * (it.Flight?.Scale ?? 1) * 0.5f + 8 * metre; var way = new Vector2(it.Forward.X, it.Forward.Z).Normalized();
        Vector3 Spot(int corner) => mid + new Vector3(corner % 2 == 0 ? -half : half, 0, corner < 2 ? -half : half).Rotated(Vector3.Up, Mathf.DegToRad(_s.Turn));
        int Worse(int corner)
        {
            var at = Spot(corner); var on = Screen(at); if (!Open(at)) return 9; var off = new Vector2(at.X - mid.X, at.Z - mid.Z); int bad = Math.Abs(off.Cross(way)) < beam && Math.Abs(off.Dot(way)) < it.Long * 0.5f + 8 * metre ? 2 : 0; if (_nameBoxes.Any(b => b.Grow(6).HasPoint(on))) bad += 2;
            return bad + (_view.Ships.Any(o => o.Id != ship && _s.Ships[o.Id].Node.Visible && (_s.Ships[o.Id].Node.Position with { Y = 0 }).DistanceTo(at) < _s.Ships[o.Id].Long * RingWide + 14 * metre) || _view.Contacts.Any(c => (At(c) with { Y = 0 }).DistanceTo(at) < Math.Max(Blur, 14 * metre) + 14 * metre) /* inside the broken ring of a "?" it was the "?" that hurt him most */ ? 1 : 0);
        }
        if (_skullOf != ship || Worse(_skullCorner) >= 9) (_skullOf, _skullCorner) = (ship, Enumerable.Range(0, 4).MinBy(c => (Worse(c), c))); if (Worse(_skullCorner) < 9) _skullAt = Screen(Spot(_skullCorner));
    }
    /// <summary>For the check: whether it stands on the field now.</summary>
    public bool SkullStands => _skullAt != null;
    /// <summary>On its card, before whatever is happening to it.</summary>
    string WorstNow(int ship) => !MostHarm(ship) ? null : _view.WorstHarm > 0 ? "Hurts you most" : "Heaviest guns in sight"; // the rules know only who is seen: it stood on a Grudge with 7 shells to a side while their Barricade with 60 was still on its way
}
