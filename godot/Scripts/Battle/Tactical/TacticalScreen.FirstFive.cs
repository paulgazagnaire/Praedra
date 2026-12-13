using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.TacticalBattle;

namespace PraedraViewer.Battle;

// What the first-five-minutes film (FirstFiveFilm.cs) reads from the battle screen: facts only, nothing here changes the battle.
public partial class TacticalScreen
{
    internal IReadOnlyList<(int Tick, int Unit, int By)> FfKills => _killLog;

    internal Phase FfPhase => _b.Phase;
    internal int FfTick => _view.Tick;
    internal bool FfPaused => _paused;
    internal bool FfEnded => _ended;
    /// <summary>The film's seed runs play the hands-off part faster (FIRST_FIVE_FAST): the engine's ticks are the same at any speed.</summary>
    internal float FfSpeed { set => _speed = value; }
    internal bool FfReportOpen => ReportOpen;
    internal string FfEndBanner => EndBannerText;
    internal bool FfKeysShown => _keys.Visible;
    internal string FfKeysText => _keysText;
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
    internal string FfOrder(int id) => Unit(id) is UnitView u ? $"engine: {u.Order}{(u.OrderTarget >= 0 ? " on " + NameOf(u.OrderTarget) : "")}; panel says: \"{OrderWords(u)}\"" : "gone";
}
