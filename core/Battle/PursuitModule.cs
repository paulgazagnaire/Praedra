using System.Text.Json.Serialization;
using Praedra.Core.Clock;
using Praedra.Core.Economy;
using Praedra.Core.Fleets;
using Praedra.Core.Travel;

namespace Praedra.Core.Battle;

/// <summary>Numbers of the pursuit. rule: m7-pursuit §Numbers.</summary>
public sealed record PursuitParams
{
    /// <summary>A pursuit is offered only to fleets that can be there within this many days, so nobody is held longer. DEFAULT 10 (Admiral 2026-12-24). rule: m7-pursuit §4.</summary>
    public int HoldDays { get; init; } = 10;
    /// <summary>
    /// Seconds at the start of a battle in which hunted ships cannot jump: their drives are still hot. DEFAULT 20 (Admiral 2026-12-24: a caught
    /// fleet loses about half of its ships; measured in the sheet). 0 = they may leave at once, as in any other battle. rule: m7-pursuit §5.
    /// </summary>
    public int HotSeconds { get; init; } = 20;
}

/// <summary>One system a beaten side fled to, and the ships that went there. rule: m7-pursuit §3.</summary>
public sealed class PursuitRefuge
{
    public string To { get; set; } = "";
    /// <summary>Capital ship object ids, ascending.</summary>
    public List<int> Ships { get; set; } = new();
}

/// <summary>A side may go after the enemy that fled from it; open for the orders of the one Step whose K is <see cref="Day"/>. rule: m7-pursuit §1.</summary>
public sealed class PursuitChance
{
    public Side Side { get; set; }
    public string From { get; set; } = "";
    public int Day { get; set; }
    /// <summary>The side's fleets that fought and stood their ground, by id.</summary>
    public List<int> Fleets { get; set; } = new();
    /// <summary>In ordinal order of the system's name.</summary>
    public List<PursuitRefuge> Refuges { get; set; } = new();
}

/// <summary>A running pursuit. The hunted ships cannot leave <see cref="To"/> while it runs. rule: m7-pursuit §2, §4.</summary>
public sealed class Pursuit
{
    /// <summary>The side that hunts.</summary>
    public Side Side { get; set; }
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    public List<int> Fleets { get; set; } = new();
    /// <summary>The hunted capital ships, ascending. By ship and not by fleet, so splitting or merging frees nobody.</summary>
    public List<int> Ships { get; set; } = new();
    public int StartDay { get; set; }
    public int ArrivalDay { get; set; }
}

/// <summary>Open chances and running pursuits. Null in the game state while there are none, so a game without a flight saves and hashes as before. rule: m7-pursuit §State.</summary>
public sealed class PursuitState
{
    public List<PursuitChance> Chances { get; set; } = new();
    public List<Pursuit> Running { get; set; } = new();
    [JsonIgnore] public bool Empty => Chances.Count == 0 && Running.Count == 0;
}

/// <summary>Pursue: every fleet that fought at <paramref name="From"/> and can catch them sets out for <paramref name="To"/>. Order (step 1), only on the day of the flight. rule: m7-pursuit §2.</summary>
public sealed record PursueOrder(long Sequence, Side Side, string From, string To) : Order(Sequence, Side);

/// <summary>CallOffPursuit: the pursuit this fleet belongs to turns back to where it came from; the hunted are free. Order (step 1). rule: m7-pursuit §6.</summary>
public sealed record CallOffPursuitOrder(long Sequence, Side Side, int Fleet) : Order(Sequence, Side);

public static class PursuitReject
{
    /// <summary>Nobody fled from there today, not to that system, or no fleet can catch them.</summary>
    public const string NoPursuit = "NoPursuit";
}

/// <summary>How a pursuit ended. rule: m7-pursuit §5, §6.</summary>
public enum PursuitEnd
{
    /// <summary>The pursuers met the hunted in battle.</summary>
    Caught,
    /// <summary>The pursuers arrived and the hunted were not there any more (destroyed or driven off by somebody else).</summary>
    NotThere,
    /// <summary>No pursuer got there: pulled out of the deep on the way, or lost.</summary>
    Stopped,
    CalledOff,
}

/// <summary>The enemy fled and this side may go after it today. Seen by <paramref name="Side"/> only. rule: m7-pursuit §1, §3.</summary>
public sealed record PursuitOffered(int Index, int Day, Side Side, string From, ValueList<string> Refuges) : GameEvent(Index, Day, nameof(PursuitOffered));

/// <summary>A pursuit set out; the hunted ships are stuck at <paramref name="To"/> until <paramref name="ArrivalDay"/>. Seen by both sides. rule: m7-pursuit §4.</summary>
public sealed record PursuitStarted(int Index, int Day, Side Side, string From, string To, ValueList<int> Fleets, ValueList<int> Ships, int ArrivalDay)
    : GameEvent(Index, Day, nameof(PursuitStarted));

/// <summary>A pursuit is over. Of the <paramref name="Hunted"/> ships, so many were destroyed or got away in the battle; <paramref name="OwnLost"/> ships of the pursuer. Seen by both sides. rule: m7-pursuit §5.</summary>
public sealed record PursuitEnded(int Index, int Day, Side Side, string From, string To, PursuitEnd How, ValueList<int> Ships, int Hunted, int Destroyed, int GotAway, int OwnLost)
    : GameEvent(Index, Day, nameof(PursuitEnded));

/// <summary>
/// What a pursuit would do if ordered now; the order does exactly this. Days is the trip, Going the fleets that set out, Staying the fleets that fought
/// but could not be there in time. rule: m7-pursuit §2.
/// </summary>
public sealed record PursuitPlan(string From, string To, IReadOnlyList<int> Going, IReadOnlyList<int> Staying, IReadOnlyList<string> Path, int Days, int ArrivalDay,
    IReadOnlyList<int> Ships);

/// <summary>What the pursuit rule needs to know about one battle that is over (nothing of it is saved).</summary>
/// <param name="Stood">Per side: one of its fleets already stood there before this day.</param>
/// <param name="Fled">Per fleet that jumped: where to.</param>
internal sealed record BattleAftermath(string System, IReadOnlyList<BattleUnit> Units, IReadOnlyCollection<int> Fleets, bool[] Stood,
    IReadOnlyList<(int Fleet, Side Side, string To)> Fled);

/// <summary>
/// Pursuit: the enemy fled, the side it attacked goes after it. Offers the chance after a battle (step 5), takes the Pursue order on the next day, keeps
/// the hunted ships in their refuge while the pursuers are on the way, and closes the chase with the battle there. Draws nothing.
/// rule: m7-pursuit (whole sheet).
/// </summary>
public sealed class PursuitModule
{
    private readonly Game _game;
    private readonly FleetModule _fleets;
    private readonly Dictionary<string, BattleAftermath> _today = new(StringComparer.Ordinal); // this Step's battles, by system; lookup only
    private readonly HashSet<Pursuit> _there = new(); // pursuits whose fleets reached the refuge this Step; membership only

    public PursuitParams Params { get; }
    /// <summary>The switch, and never in Classic. rule: m7-pursuit §Switch.</summary>
    public bool On { get; }

    private PursuitModule(Game game, FleetModule fleets, bool on, PursuitParams p) { _game = game; _fleets = fleets; On = on; Params = p; }

    /// <summary>Attach after <see cref="BattleModule.Attach"/>: its slot 5 hook must run after the battles.</summary>
    public static PursuitModule Attach(Game game, FleetModule fleets, BattleModule battles, bool on, PursuitParams? p = null)
    {
        var m = new PursuitModule(game, fleets, on && battles.Params.Ruleset != BattleRuleset.Classic, p ?? new PursuitParams());
        if (m.Params.HoldDays < 1 || m.Params.HotSeconds < 0) throw new ArgumentOutOfRangeException(nameof(p), "A pursuit needs HoldDays of at least 1 and HotSeconds of at least 0.");
        game.RegisterOrderHandler<PursueOrder>(m.HandlePursue);
        game.RegisterOrderHandler<CallOffPursuitOrder>(m.HandleCallOff);
        if (!m.On) return m;
        game.RegisterHook("2", m.CloseChances);
        game.RegisterHook("4", m.NoteArrivals);
        game.RegisterHook("5", m.CloseChases);
        fleets.DrivesHot = m.IsHunted;
        battles.HotSeconds = (id, at) => m.IsHunted(id, at) ? m.Params.HotSeconds : 0;
        battles.Fought += m.OnFought;
        return m;
    }

    private GameState State => _game.State;
    private EconomyState E => _game.State.Economy;
    private static Side Other(Side s) => s == Side.Hand ? Side.Collective : Side.Hand;

    // ================================================================== queries (screens and AI)

    /// <summary>The chances the side has today, in system-name order. What it saw: who fled, how hurt, and where to; not what waits there. rule: m7-pursuit §1, §3.</summary>
    public IReadOnlyList<PursuitChance> ChancesOf(Side side) =>
        State.Pursuits?.Chances.Where(c => c.Side == side && c.Day == _game.Day).ToList() ?? new List<PursuitChance>();

    /// <summary>Every running pursuit, oldest first. Both sides know of each: the hunted feel their drives, the hunters gave the order. rule: m7-pursuit §4.</summary>
    public IReadOnlyList<Pursuit> Running => State.Pursuits?.Running ?? (IReadOnlyList<Pursuit>)Array.Empty<Pursuit>();

    /// <summary>The pursuit a fleet flies in, or null.</summary>
    public Pursuit? PursuitOf(int fleet) => Running.FirstOrDefault(p => p.Fleets.Contains(fleet));

    /// <summary>The pursuit that keeps this fleet where it is, or null. rule: m7-pursuit §4.</summary>
    public Pursuit? HuntOf(Fleet f) => Running.FirstOrDefault(p => f.At == p.To && f.Ships.Any(p.Ships.Contains));

    /// <summary>Is this ship hunted at this system, its jump drives hot? Ships somebody else drove out of their refuge are not any more.</summary>
    public bool IsHunted(int ship, string at) => State.Pursuits is { } s && s.Running.Any(p => p.To == at && p.Ships.Contains(ship));

    /// <summary>What Pursue would do if ordered now, or null when it would be refused. The order uses this same function. rule: m7-pursuit §2.</summary>
    public PursuitPlan? Plan(Side side, string from, string to)
    {
        var c = ChancesOf(side).FirstOrDefault(c => c.From == from);
        return c?.Refuges.FirstOrDefault(r => r.To == to) is { } refuge ? Plan(c, refuge) : null;
    }

    private PursuitPlan? Plan(PursuitChance c, PursuitRefuge refuge)
    {
        var ships = refuge.Ships.Where(E.Objects.ContainsKey).ToList();
        if (ships.Count == 0) return null;
        // rule: m7-pursuit §2: the fleets that fought, still stand there and can be at the refuge within HoldDays; they fly together, at the speed of the slowest
        var going = new List<int>(); var staying = new List<int>(); int slowest = 0;
        foreach (var id in c.Fleets)
        {
            if (!State.Fleets.TryGetValue(id, out var f) || f.At != c.From || f.Transit != null || f.Ships.Count == 0) continue;
            int speed = _fleets.OrderSpeed(f);
            var own = _fleets.FindPath(c.From, refuge.To, speed);
            if (!own.Ok || own.TotalTicks > Params.HoldDays || f.Ships.Any(s => E.Objects[s].Class == EconomyModule.HarvesterClass)) { staying.Add(id); continue; }
            going.Add(id); slowest = Math.Max(slowest, speed); // a bigger rating is slower
        }
        if (going.Count == 0) return null;
        var path = _fleets.FindPath(c.From, refuge.To, slowest);
        return new PursuitPlan(c.From, refuge.To, going, staying, path.Names(_fleets.Galaxy), path.TotalTicks, c.Day + path.TotalTicks, ships);
    }

    public long SubmitPursue(Side side, string from, string to) => _game.Submit(seq => new PursueOrder(seq, side, from, to));
    public long SubmitCallOff(Side side, int fleet) => _game.Submit(seq => new CallOffPursuitOrder(seq, side, fleet));

    // ================================================================== step 1: orders

    private OrderResult HandlePursue(StepContext ctx, PursueOrder o)
    {
        if (!On || Plan(o.Side, o.From, o.To) is not { } plan) return OrderResult.Reject(PursuitReject.NoPursuit);
        var s = State.Pursuits!;
        s.Chances.RemoveAll(c => c.Side == o.Side && c.From == o.From);
        PathResult path = _fleets.FindPath(o.From, o.To, plan.Going.Max(id => _fleets.OrderSpeed(State.Fleets[id])));
        foreach (var id in plan.Going) _fleets.SetOut(ctx, State.Fleets[id], path);
        // rule: m7-pursuit §4: the hunted ships stay, also when their side sent them on earlier in this same Step
        foreach (var f in State.Fleets.Values)
            if (f.At == o.To && f.Transit != null && f.Ships.Any(plan.Ships.Contains)) { f.Transit = null; f.JoinFleet = 0; }
        s.Running.Add(new Pursuit
        {
            Side = o.Side, From = o.From, To = o.To, Fleets = plan.Going.ToList(), Ships = plan.Ships.ToList(), StartDay = ctx.Day, ArrivalDay = plan.ArrivalDay,
        });
        ctx.Emit((i, d) => new PursuitStarted(i, d, o.Side, o.From, o.To, new ValueList<int>(plan.Going.ToList()), new ValueList<int>(plan.Ships.ToList()), plan.ArrivalDay));
        return OrderResult.Accept((i, d) => new OrderAccepted(i, d, o.Sequence, plan.Going[0], new ValueList<string>(plan.Path.ToList()), plan.Days, plan.ArrivalDay));
    }

    private OrderResult HandleCallOff(StepContext ctx, CallOffPursuitOrder o)
    {
        if (!State.Fleets.TryGetValue(o.Fleet, out var fleet)) return OrderResult.Reject(RejectReason.UnknownFleet);
        if (fleet.Side != o.Side) return OrderResult.Reject(RejectReason.NotYours);
        if (PursuitOf(o.Fleet) is not { } p) return OrderResult.Reject(PursuitReject.NoPursuit);
        foreach (var id in p.Fleets)
            if (State.Fleets.TryGetValue(id, out var f)) _fleets.TurnBack(ctx, f);
        End(ctx, ctx.Day, p, PursuitEnd.CalledOff, null);
        Tidy();
        return OrderResult.Accept((i, d) => new OrderAccepted(i, d, o.Sequence, o.Fleet));
    }

    // ================================================================== steps 2 to 5

    // rule: m7-pursuit §1: the chance is open for one day's orders only
    private void CloseChances(StepContext ctx)
    {
        if (State.Pursuits is not { } s) return;
        s.Chances.RemoveAll(c => c.Day <= ctx.Day);
        Tidy();
    }

    private void NoteArrivals(StepContext ctx)
    {
        _today.Clear(); _there.Clear();
        foreach (var p in Running)
            if (p.Fleets.Any(id => State.Fleets.TryGetValue(id, out var f) && f.At == p.To)) _there.Add(p);
    }

    /// <summary>After each battle of the day: may the side that stood its ground go after the other? rule: m7-pursuit §1, §5.</summary>
    private void OnFought(StepContext ctx, BattleAftermath a)
    {
        _today[a.System] = a;
        // rule: m7-pursuit §5: one flight, one chase. A battle with hunters or hunted in it opens no new pursuit.
        if (a.Units.Any(u => u.IsCapital && IsHunted(u.ObjectId, a.System)) || Running.Any(p => p.Fleets.Any(a.Fleets.Contains))) return;
        foreach (var side in new[] { Side.Collective, Side.Hand })
        {
            var enemy = Other(side);
            // the whole enemy side is gone, and at least one of its fleets jumped
            if (a.Units.Any(u => u.Side == enemy && !u.Destroyed && !u.Left) || !a.Fled.Any(f => f.Side == enemy)) continue;
            // rule: m7-pursuit §1: not for the side that came to attack: it neither holds the system nor stood there first
            bool holds = _fleets.OwnerOf(a.System) == side, attacker = !holds && !a.Stood[(int)side] && (a.Stood[(int)enemy] || _fleets.OwnerOf(a.System) == enemy);
            if (attacker) continue;
            var c = new PursuitChance { Side = side, From = a.System, Day = ctx.Day + 1 };
            c.Fleets.AddRange(a.Fleets.Where(id => State.Fleets.TryGetValue(id, out var f) && f.Side == side && f.At == a.System
                && CombatStrength.IsArmed(_fleets.Classes(f))).OrderBy(id => id));
            foreach (var g in a.Fled.Where(f => f.Side == enemy).GroupBy(f => f.To).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                var refuge = new PursuitRefuge { To = g.Key, Ships = g.SelectMany(f => State.Fleets[f.Fleet].Ships).OrderBy(id => id).ToList() };
                if (Plan(c, refuge) != null) c.Refuges.Add(refuge);
            }
            if (c.Refuges.Count == 0) continue;
            (State.Pursuits ??= new PursuitState()).Chances.Add(c);
            ctx.Emit((i, _) => new PursuitOffered(i, c.Day, side, c.From, new ValueList<string>(c.Refuges.Select(r => r.To).ToList())));
        }
    }

    // rule: m7-pursuit §5: the chase is over with the day its fleets get there, or when none of them is on the way any more
    private void CloseChases(StepContext ctx)
    {
        if (State.Pursuits is not { } s) return;
        foreach (var p in s.Running.ToList())
        {
            if (_there.Contains(p))
            {
                _today.TryGetValue(p.To, out var a);
                End(ctx, ctx.Day + 1, p, a != null && a.Units.Any(u => p.Ships.Contains(u.ObjectId)) ? PursuitEnd.Caught : PursuitEnd.NotThere, a);
            }
            else if (!p.Fleets.Any(id => State.Fleets.TryGetValue(id, out var f) && f.Transit is { } t && t.Path[^1] == p.To))
                End(ctx, ctx.Day + 1, p, PursuitEnd.Stopped, null);
        }
        Tidy();
    }

    private void End(StepContext ctx, int day, Pursuit p, PursuitEnd how, BattleAftermath? a)
    {
        State.Pursuits!.Running.Remove(p);
        int destroyed = 0, away = 0, lost = 0;
        if (how == PursuitEnd.Caught && a != null)
            foreach (var u in a.Units.Where(u => u.IsCapital))
                if (p.Ships.Contains(u.ObjectId)) { if (u.Destroyed) destroyed++; else if (u.Left) away++; }
                else if (u.Side == p.Side && u.Destroyed) lost++;
        ctx.Emit((i, _) => new PursuitEnded(i, day, p.Side, p.From, p.To, how, new ValueList<int>(p.Ships.ToList()), p.Ships.Count, destroyed, away, lost));
    }

    private void Tidy() { if (State.Pursuits is { Empty: true }) State.Pursuits = null; }
}
