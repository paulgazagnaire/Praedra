using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The enemy that does the most harm (order 209): "it is not five at one shield, it is which one they shoot at", and nobody could see which one. A small skull says it without a word: before its name on the field and at the edge, and on its card with two words. One quiet sign, no glow, no arrow, and it says what the ship does, never what to do (the Admiral, 21:46). Which one it is the rules say (View.Worst), and only what a good eye on this side could have seen. rule: m7-space-battle §17.7
public partial class SpaceCommand
{
    static readonly string[] Skull = ["..#####..", ".#######.", "#########", "#..###..#", "#..###..#", "####.####", ".#######.", "..#.#.#..", "..#.#.#.."]; const float SkullWide = 13;
    /// <summary>This is the enemy that carries the skull now.</summary>
    public bool MostHarm(int ship) => ship >= 0 && !Watching && !Over && _view.Worst == ship;

    /// <summary>What stands before its name, as far as it carries the skull: that much room the name needs beside other names.</summary>
    int SignsOf(int ship) => !MostHarm(ship) ? 0 : 1 + (HasStar(ship) ? 1 : 0) + (IsAbout(ship) ? 1 : 0);
    Vector2? _skullAlone; int _skullCorner;
    /// <summary>In the thick of a fight there is no room for its name (squadrons, a Wasp at its bow), and the skull went with it, just while all of his were at that ship (the critic of 27 December, What the Hand Left, 2:08 to 2:35). Then it stands alone in its ring, beside the hull.</summary>
    void SkullAlone()
    {
        _skullAlone = null; if (Over || Opening || Watching || _view.Worst is not (>= 0 and var ship) || _view.Ship(ship) == null || _starAt.Any(s => s.Ship == ship)) return; var node = _s.Ships[ship].Node.Position; if (!InFront(node) || !Legible(node)) return;
        Vector2 Ring(int of) { float w = _s.Ships[of].Long * RingWide / Pixel(); return new(w, w * Mathf.Sin(Mathf.DegToRad(SpaceLook.Slant))); }
        var mid = Screen(node); var half = (Ring(ship) * 0.5f).Max(new Vector2(14, 12)); var names = _s.Names().Where(n => n.Lit > 0.1f).SelectMany(n => n.Spots).Select(q => Screen(new Vector3(q.X, 0, q.Y))).ToArray(); var others = _view.Ships.Where(o => o.Id != ship).Select(o => (At: Screen(_s.Ships[o.Id].Node.Position), Ring: Ring(o.Id))).ToArray();
        foreach (bool lonely in new[] { true, false }) for (int k = 0; k < 5; k++) // inside its own ring and in nobody else's, if that can be: at a corner outside of it the skull stood between the Barricade and the Ark
        {
            int corner = k == 0 ? _skullCorner : k - 1; var at = mid + new Vector2(corner % 2 == 0 ? -half.X : half.X, corner < 2 ? -half.Y : half.Y); if (at.X < 20 || at.Y < 20 || at.X > Wide.X - 20 || at.Y > Wide.Y - 20 || Taken().Any(t => t.HasPoint(at)) || names.Any(q => q.DistanceTo(at) < 14)) continue; if (lonely && others.Any(o => ((at - o.At) / o.Ring).Length() < 1)) continue;
            _skullAlone = at; _skullCorner = corner; return;
        }
    }

    public bool SkullLone => _skullAlone != null;
    /// <summary>For the check: where the skull stands now, besides the card. "" : nowhere.</summary>
    public string SkullStands => _starAt.Any(s => MostHarm(s.Ship)) || _skullAlone != null ? "field" : _edge.Any(e => MostHarm(e.Ship)) ? "edge" : "";

    bool _worstTold, _skullTold; string _worstSays = ""; /// <summary>For the check: what the stop says about it.</summary>
    public string WorstSays => _host.Paused ? _worstSays : "";
    /// <summary>The battle has stopped because an enemy is in sight for the first time. While only one kind of them is there it says what the skull means; and at the first such stop with several, which one hurts most, or has the heaviest guns as long as nobody was hurt, and that the nearest is only the nearest. Each once in a battle, and never when one of them is back: the critic read it at 4:18, when all was over (27 December).</summary>
    void TellWorst(bool back)
    {
        _worstSays = ""; if (back || _worstTold || Watching || _view.Worst < 0 || _view.Ship(_view.Worst) is not { } worst) return; var foes = _view.Ships.Where(s => s.Side != Side).ToArray(); var own = _view.Ships.Where(s => s.Side == Side).ToArray(); if (own.Length == 0) return; bool hurt = _view.WorstHarm > 0;
        if (foes.All(f => f.Class.Name == worst.Class.Name)) { if (!_skullTold) { _skullTold = true; _worstSays = $"The skull marks {(hurt ? "who hurts you most" : "the heaviest guns")}."; } return; }
        float Far(Rules.ShipView s) => own.Min(o => Place(o.Motion).DistanceTo(Place(s.Motion))); var near = foes.OrderBy(Far).ThenBy(f => f.Id).First(); _worstTold = _skullTold = true;
        _worstSays = $"The {worst.Class.Name}{(hurt ? " hurts you most" : " has the heaviest guns")}.{(near.Class.Name == worst.Class.Name ? "" : foes.Count(f => f.Class.Name == near.Class.Name) > 1 ? $" The {near.Class.Name}s are only nearer." : $" The {near.Class.Name} is only nearer.")}";
    }
    /// <summary>On its card, before whatever is happening to it, and not while the same words stand under the clock.</summary>
    string WorstNow(int ship) => !MostHarm(ship) || WorstSays != "" ? null : _view.WorstHarm > 0 ? "Hurts you most" : "Heaviest guns";
}
