using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.TacticalBattle;

namespace PraedraViewer.Battle;

// What the first-five-minutes film (FirstFiveFilm.cs) reads from the battle screen: facts only, nothing here changes the battle.
public partial class TacticalScreen
{
    /// <summary>Every kill as the engine reported it (tick, ship, by whom; -1 = no shooter, e.g. the closing field).</summary>
    internal readonly List<(int Tick, int Unit, int By)> FfKills = new();

    internal Phase FfPhase => _b.Phase;
    internal int FfTick => _view.Tick;
    internal bool FfPaused => _paused;
    internal bool FfEnded => _ended;
    internal bool FfKeysShown => _keys.Visible;
    internal string FfKeysText => _keys.Text;
    internal IReadOnlyList<string> FfSaid => _said;
    internal TacticalResult FfResult => _b.Result;
    internal Praedra.Core.Clock.Side FfEyes => _eyes;
    internal string FfName(int id) => NameOf(id);

    /// <summary>Your capital ships with their markers on screen (id, name, class, where).</summary>
    internal List<(int Id, string Name, string Class, Vector2 At)> FfOwnShips() =>
        _own.Where(u => !u.IsSquadron).Select(u => (u.Id, NameOf(u.Id), u.ClassName, MarkerOf(u.Id))).ToList();

    /// <summary>Enemy ships you see now (id, name, where on screen).</summary>
    internal List<(int Id, string Name, Vector2 At)> FfEnemiesSeen() =>
        _view.Enemies.Where(u => !u.IsSquadron).Select(u => (u.Id, NameOf(u.Id), MarkerOf(u.Id))).ToList();

    internal Vector2 FfScreenOf(Tile t) => ScreenOf(t);
    internal Tile FfAnchor(int id) => Unit(id)?.Anchor ?? new Tile(0, 0);
    internal bool FfIn(Tile t) => _b.Field.In(t);
    internal string FfOrder(int id) => Unit(id) is UnitView u ? $"{u.Order}{(u.OrderTarget >= 0 ? " on " + NameOf(u.OrderTarget) : "")}" : "gone";
}
