using System;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The enemy that does the most harm (order 209): "it is not five at one shield, it is which one they shoot at", and nobody could see which one. A small skull says it without a word: in its ring on the field, before its name at the edge, and on its card with two words. One quiet sign, no glow, no arrow, and it says what the ship does, never what to do (the Admiral, 21:46). Which one it is the rules say (View.Worst), and only what a good eye on this side could have seen. rule: m7-space-battle §17.7
public partial class SpaceCommand
{
    static readonly string[] Skull = ["..#####..", ".#######.", "#########", "#..###..#", "#..###..#", "####.####", ".#######.", "..#.#.#..", "..#.#.#.."]; const float SkullWide = 13;
    /// <summary>This is the enemy that carries the skull now.</summary>
    public bool MostHarm(int ship) => ship >= 0 && !Watching && !Over && _view.Worst == ship && (!SkullAsked || AsksWho);
    /// <summary>The quieter form (space-screen.csv, SkullAsked): the sign plays no battle for him, it answers. It stands there only while the pointer rests on one of them, on whichever, and no stop speaks of it (the Admiral, 27 December, 23:01).</summary>
    bool SkullAsked => (AskedSkull ?? _screen.SkullAsked > 0); public bool? AskedSkull; bool AsksWho => _under >= 0 && !Yours(_under) || _edgeOver >= 0 && !Yours(_edgeOver);

    Vector2? _skullAt; int _skullOf = -1, _skullCorner; float _skullWorse, _skullReal; const float SkullOut = 0.55f, SkullKeeps = 1.5f; // where it stands on the screen, for whom, at which of the four corners; since when another corner is better, seconds; how far from the middle of the ring, each way; so long a better corner has to be better
    /// <summary>It has a place of its own: inside the ring of its ship, at a corner beside the hull. Before the name it went whenever the name had no room (404 of 4243 pictures, just while all of his were at that ship), and with a place for that case beside it it jumped between the two 50 times in 200 seconds (the critic and the count of 27 December, What the Hand Left). A corner that lies on the hull or in somebody else's ring is left for a better one, but not at once; one under a panel at once. Names keep clear of it.</summary>
    void LaySkull()
    {
        float passed = Math.Clamp(_real - _skullReal, 0, 0.2f); _skullReal = _real; _skullAt = null; _s.KeepsClear(null, 0); if (Over || Opening || Watching || _view.Worst is not (>= 0 and var ship) || !MostHarm(ship) || _view.Ship(ship) == null || !_s.Ships[ship].Node.Visible) return;
        var it = _s.Ships[ship]; var mid = it.Node.Position with { Y = 0 }; if (!InFront(mid)) return; float metre = Pixel(), ring = it.Long * RingWide, half = Math.Max(ring * SkullOut, 13 * metre), turn = Mathf.DegToRad(_s.Turn); var way = new Vector2(it.Forward.X, it.Forward.Z).Normalized(); float beam = it.Kind.Size.X * (it.Flight?.Scale ?? 1) * 0.5f + 8 * metre;
        Vector3 Spot(int corner) => mid + new Vector3(corner % 2 == 0 ? -half : half, 0, corner < 2 ? -half : half).Rotated(Vector3.Up, turn);
        float Worse(int corner)
        {
            var at = Spot(corner); if (!Open(at)) return 99; var off = new Vector2(at.X - mid.X, at.Z - mid.Z); float bad = Math.Abs(off.Cross(way)) < beam && Math.Abs(off.Dot(way)) < it.Long * 0.5f + 8 * metre ? 2 : 0; if (_view.Contacts.Any(c => Screen(At(c)).DistanceTo(Screen(at)) < 26)) bad++; /* a "?" */ float near = 0; foreach (var o in _view.Ships) if (o.Id != ship && _s.Ships[o.Id].Node.Visible) { float far = (_s.Ships[o.Id].Node.Position with { Y = 0 }).DistanceTo(at) - 14 * metre, its = _s.Ships[o.Id].Long * RingWide; if (far < its) near = Math.Max(near, 2 - far / its); } return bad + near; /* in somebody else's ring, the nearer to that one the worse: beside the Rake it reads as the Rake's */
        }
        float now = Worse(_skullCorner); int best = Enumerable.Range(0, 4).MinBy(c => (Worse(c), c)); float least = Worse(best); if (least >= 99) { if (Screen(mid) is var on && new Rect2(Vector2.Zero, Wide).HasPoint(on) && !Taken().Any(t => t.HasPoint(on)) && !_edge.Any(e => e.Ship == ship)) _skullAt = on.Clamp(new Vector2(8, 8), Wide - new Vector2(8, 8)); return; } /* every corner under something written: on the hull itself, rather than nowhere */ _skullWorse = least < now - 0.3f ? _skullWorse + passed : 0; if (_skullOf != ship || now >= 99 || _skullWorse >= SkullKeeps) { (_skullCorner, _skullWorse, _skullOf) = (best, 0, ship); }
        var there = Spot(_skullCorner); _skullAt = Screen(there); _s.KeepsClear(new Vector2(there.X, there.Z), 9 * metre);
    }

    /// <summary>For the check: where the skull stands now, besides the card. "" : nowhere. And at which corner of the ring.</summary>
    public string SkullStands => _skullAt != null ? "field" : _edge.Any(e => MostHarm(e.Ship)) ? "edge" : ""; public int SkullCorner => _skullAt != null ? _skullCorner : -1; public Vector2 SkullSpot => _skullAt ?? default;

    bool _worstTold, _skullTold, _worstAgain; int _worstOf = -1; string _worstSays = ""; /// <summary>For the check: what the stop says about it.</summary>
    public string WorstSays => _host.Paused ? _worstSays : "";
    /// <summary>The battle has stopped because an enemy is in sight for the first time. While only one kind of them is there it says what the skull means; and at the first such stop with several, which one hurts most, or has the heaviest guns as long as nobody was hurt, and that the nearest is only the nearest. And once more when it goes to another one that has just come into sight: "The Grudge has the heaviest guns" stood there, twelve seconds later a Rake came and had it, and nobody said so (the second critic, Two Lamps). Each once in a battle, and never when one of them is back: the critic read it at 4:18, when all was over (27 December).</summary>
    void TellWorst(bool back)
    {
        _worstSays = ""; if (back || SkullAsked || Watching || _view.Worst < 0 || _view.Ship(_view.Worst) is not { } worst) return; var foes = _view.Ships.Where(s => s.Side != Side).ToArray(); var own = _view.Ships.Where(s => s.Side == Side).ToArray(); if (own.Length == 0) return; bool hurt = _view.WorstHarm > 0; string cls = worst.Class.Name;
        if (_worstTold) { if (_worstAgain || worst.Id == _worstOf || cls == _log.Ships[_worstOf].Class) return; _worstAgain = true; _worstSays = $"The skull marks the {cls} now: {(hurt ? "it hurts you most" : "the heaviest guns")}."; return; }
        if (foes.All(f => f.Class.Name == cls)) { if (!_skullTold) { _skullTold = true; _worstSays = $"The skull marks {(hurt ? "who hurts you most" : "the heaviest guns")}."; } return; }
        float Far(Rules.ShipView s) => own.Min(o => Place(o.Motion).DistanceTo(Place(s.Motion))); var near = foes.OrderBy(Far).ThenBy(f => f.Id).First(); _worstTold = _skullTold = true; _worstOf = worst.Id;
        _worstSays = $"The {cls}{(hurt ? " hurts you most" : " has the heaviest guns")}.{(near.Class.Name == cls ? "" : foes.Count(f => f.Class.Name == near.Class.Name) > 1 ? $" The {near.Class.Name}s are only nearer." : $" The {near.Class.Name} is only nearer.")}";
    }
    /// <summary>On its card, before whatever is happening to it, and not while the same words stand under the clock.</summary>
    string WorstNow(int ship) => !MostHarm(ship) || WorstSays != "" ? null : _view.WorstHarm > 0 ? "Hurts you most" : "Heaviest guns";
}
