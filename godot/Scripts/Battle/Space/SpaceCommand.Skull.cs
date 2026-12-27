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

    /// <summary>For the check: where the skull stands now, besides the card. "" : nowhere.</summary>
    public string SkullStands => _starAt.Any(s => MostHarm(s.Ship)) ? "field" : _edge.Any(e => MostHarm(e.Ship)) ? "edge" : "";

    bool _worstTold; string _worstSays = ""; /// <summary>For the check: what the stop says about it.</summary>
    public string WorstSays => _host.Paused ? _worstSays : "";
    /// <summary>The battle has stopped because an enemy is in sight, and more than one kind of them is there: once in a battle it says which one hurts most, or has the heaviest guns as long as nobody was hurt, and that the nearest is only the nearest.</summary>
    void TellWorst()
    {
        _worstSays = ""; if (_worstTold || Watching || _view.Worst < 0 || _view.Ship(_view.Worst) is not { } worst) return; var foes = _view.Ships.Where(s => s.Side != Side).ToArray(); var own = _view.Ships.Where(s => s.Side == Side).ToArray(); if (own.Length == 0 || foes.All(f => f.Class.Name == worst.Class.Name)) return;
        float Far(Rules.ShipView s) => own.Min(o => Place(o.Motion).DistanceTo(Place(s.Motion))); var near = foes.OrderBy(Far).ThenBy(f => f.Id).First(); _worstTold = true;
        _worstSays = $"The {worst.Class.Name}{(_view.WorstHarm > 0 ? " hurts you most" : " has the heaviest guns")}.{(near.Class.Name == worst.Class.Name ? "" : foes.Count(f => f.Class.Name == near.Class.Name) > 1 ? $" The {near.Class.Name}s are only nearer." : $" The {near.Class.Name} is only nearer.")}";
    }
    /// <summary>On its card, when nothing graver is happening to it, and not while the same words stand under the clock.</summary>
    string WorstNow(int ship) => !MostHarm(ship) || WorstSays != "" ? null : _view.WorstHarm > 0 ? "Hurts you most" : "Heaviest guns";
}
