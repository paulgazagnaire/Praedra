using System.Collections.Immutable;
using Praedra.Core.Clock;
using Praedra.Core.Economy;
using Praedra.Core.SpaceBattle;

namespace Praedra.Core.Battle;

/// <summary>
/// The outcome of a battle in free flight that somebody has fought: the day takes it instead of working it out. Only the outcome, no record of the battle, so it stays right when the battle's own
/// rules change. rule: m7-campaign-battles §How the day waits
/// </summary>
/// <param name="Day">The day the battle belongs to, the K of its Step.</param>
/// <param name="Mark">Who fought it, and how they were before it: <see cref="CampaignForce.Mark"/>. (Never call a field of a save "Force": loading renames it.)</param>
public sealed record BattleFoughtOrder(long Sequence, Side Side, int Day, string System, ulong Mark, CampaignOutcome Outcome) : Order(Sequence, Side);

/// <summary>The outcome somebody handed in was not taken, and the battle was worked out instead (or there was none). rule: m7-campaign-battles §How the day waits</summary>
/// <param name="Reason">A <see cref="BattleRefused"/> code.</param>
public sealed record BattleOutcomeRefused(int Index, int Day, string System, string Reason) : GameEvent(Index, Day, nameof(BattleOutcomeRefused));

/// <summary>Why an outcome is not taken.</summary>
public static class BattleRefused
{
    /// <summary>The game's battles are not fought in free flight.</summary>
    public const string OtherRules = "OtherRules";
    public const string WrongDay = "WrongDay";
    /// <summary>No battle there on that day.</summary>
    public const string NoBattle = "NoBattle";
    /// <summary>Others met there than those who fought it, or they were in another state.</summary>
    public const string OtherForces = "OtherForces";
    /// <summary>Something in it cannot be: more hull than before, a squadron aboard a ship that is lost.</summary>
    public const string Impossible = "Impossible";
}

// The battles in free flight: who meets, who fights them, and how the day waits for a player. rule: m7-campaign-battles
public sealed partial class BattleModule
{
    /// <summary>Who fights a battle in free flight to its end: two computer admirals of the same grade. The simulator puts itself in between to look on. rule: m7-campaign-battles §Who computes</summary>
    public Func<CampaignFight, SpaceBattle.SpaceBattle> SpaceFighter { get; set; }
    /// <summary>
    /// Does somebody want to fight this battle himself? Then the day stops before its battles (<see cref="Game.Waits"/>), all such battles stand in <see cref="Waiting"/>, and the next Step goes on:
    /// with the outcomes that were handed in, and those of the computer admirals for the rest. Null, as in every game without a screen: the day never waits. Not part of a save.
    /// rule: m7-campaign-battles §How the day waits
    /// </summary>
    public Func<CampaignFight, bool>? Asks { get; set; }
    /// <summary>The battles the day waits for, by system name; empty when it does not wait.</summary>
    public IReadOnlyList<CampaignFight> Waiting { get; private set; } = Array.Empty<CampaignFight>();
    /// <summary>This side holds the system and has a shipyard there; wired by GameHost to the repairs. rule: m7-campaign-battles §Where</summary>
    internal Func<string, Side, bool> HasShipyard { get; set; } = (_, _) => false;

    /// <summary>What a side knows about a system that is not on the field: enemies it has seen there, its leaders, its capital; wired by GameHost. rule: m7-campaign-battles §What the card says</summary>
    internal Func<string, Side, CampaignKnows> Knows { get; set; } = (_, _) => CampaignKnows.Nothing;
    /// <summary>All that a card before this battle can say to this side, and whether it is worth its time. rule: m7-campaign-battles §What the card says, §When the player is asked</summary>
    public CampaignBrief Brief(CampaignFight fight, Side side) => CampaignBrief.Of(fight, Places, side, Knows(fight.Force.System, side), _fleets.ClassOf);

    private readonly Lazy<CampaignPlaces>? _space;
    private readonly SortedDictionary<string, BattleFoughtOrder> _fought = new(StringComparer.Ordinal); // handed in for this day, by system; empty between Steps
    private static readonly Side[] Sides = { Side.Collective, Side.Hand };

    private bool Space => Params.Ruleset == BattleRuleset.Space;
    private CampaignPlaces Places => (_space ?? throw new InvalidOperationException("The game was made without the data of the battle in free flight.")).Value;

    // ---- the day waits. rule: m7-campaign-battles §How the day waits

    /// <summary>
    /// May the coming Step stop for a battle? Asked when all orders of the morning are given: ships of both sides stand at one system, or come there within the day. Then the morning is to be saved,
    /// for the day itself cannot be while it waits. It may say yes for nothing.
    /// </summary>
    public bool MayWaitToday()
    {
        if (!Space || Asks == null || _game.Waits) return false;
        var there = Sides.Select(s => _fleets.PlacesOfTheDay(s).Concat(_game.Queue.OfType<PursueOrder>().Where(o => o.Side == s).Select(o => o.To)).ToHashSet(StringComparer.Ordinal)).ToArray(); // membership test only
        return there[0].Overlaps(there[1]);
    }

    /// <summary>The outcome of a battle of this day, as it ended on the field; whoever led the ships. The next Step takes it. rule: m7-campaign-battles §How the day waits</summary>
    public long HandIn(CampaignFight fight, SpaceBattle.SpaceBattle ended, Side by) => HandIn(fight, fight.Outcome(ended), by);
    public long HandIn(CampaignFight fight, CampaignOutcome outcome, Side by)
    {
        int day = _game.Day;
        return _game.Submit(seq => new BattleFoughtOrder(seq, by, day, fight.Force.System, fight.Force.Mark, outcome));
    }

    private OrderResult HandleFought(StepContext ctx, BattleFoughtOrder o)
    {
        if (!Space) return OrderResult.Reject(BattleRefused.OtherRules);
        if (o.Day != ctx.Day) return OrderResult.Reject(BattleRefused.WrongDay);
        if (!_fought.TryAdd(o.System, o)) return OrderResult.Reject(RejectReason.AlreadyChanged);
        return OrderResult.Accept((i, d) => new OrderAccepted(i, d, o.Sequence));
    }

    /// <summary>Asked right before the battles of the day: they are drawn on a copy of the generator, so that each has the number it will have.</summary>
    private bool Waits(StepContext ctx)
    {
        Waiting = Array.Empty<CampaignFight>();
        if (!Space || Asks is not { } asks) return false;
        var waiting = new List<CampaignFight>();
        foreach (var force in Forces(GameRng.Import(ctx.Rng.Export())))
        {
            if (_fought.ContainsKey(force.System)) continue; // the morning's orders brought it along: a game that is played again
            var (alert, _, has, stood) = Look(force);
            var meeting = Meeting(force, stood, has, alert);
            if (CampaignFight.Unguarded(meeting, Places.Data) != null) continue; // nothing to fight about
            var fight = CampaignFight.Of(meeting, Places);
            if (fight.SquadronsOnly) continue; // a side without a ship leads nobody, and the other can only run
            if (asks(fight)) waiting.Add(fight);
        }
        Waiting = waiting;
        return waiting.Count > 0;
    }

    /// <summary>The battles of the day are over: what was handed in for a battle that never was is told, and nothing stays for tomorrow.</summary>
    private void ForgetAnswers(StepContext ctx)
    {
        foreach (string sys in _fought.Keys.ToList()) Refuse(ctx, sys, BattleRefused.NoBattle);
        Waiting = Array.Empty<CampaignFight>();
    }

    private void Refuse(StepContext ctx, string sys, string why)
    {
        _fought.Remove(sys);
        ctx.Emit((i, _) => new BattleOutcomeRefused(i, ctx.Day + 1, sys, why));
    }

    // ---- one battle

    private IEnumerable<string> ShipsAt(string system, Side side) => State.Fleets.Values.Where(f => f.At == system && f.Side == side).SelectMany(f => f.Ships).Select(id => E.Objects[id].Class);

    /// <summary>The squadrons of this side that are at a system and have no ship that can carry them into a battle: those of the planet, those that flew there alone, those of a harvester.</summary>
    private IEnumerable<string> LoneSquadronsAt(string system, Side side)
    {
        var fleets = State.Fleets.Values.Where(f => f.At == system && f.Side == side).ToList();
        var ships = fleets.SelectMany(f => f.Ships).ToHashSet(); // lookup only
        return E.Objects.Values.Where(o => o.Category == ObjectCategory.Fighter && o.Completed && o.Side == side && (o.AboardShip == 0 ? o.System == system : ships.Contains(o.AboardShip))).Select(o => o.Class)
            .Concat(fleets.SelectMany(f => f.Squadrons).Select(id => E.Objects[id].Class));
    }

    /// <summary>The numbers the battles in free flight are fought with.</summary>
    public SpaceData SpaceRules => Places.Data;

    /// <summary>
    /// Somebody is there on both sides; is it something for a battle day? Ships on both sides; or a harvester without a guard and a warship; or squadrons without a ship and enemies that nobody covers against them.
    /// A harvester alone cannot do anything, a troop ship cannot do anything to it, and squadrons cannot do anything to a warship: then nothing happens. rule: m7-campaign-battles §What is a battle, §The harvester
    /// </summary>
    private bool MeetInSpace(string system) => Sides.All(s => ShipsAt(system, s).Any(Places.Knows))
        || Sides.Any(s => ShipsAt(system, s).Any(c => Places.Knows(c) && CampaignFight.CanDestroyIt(Places.Data[c])) && ShipsAt(system, s == Side.Hand ? Side.Collective : Side.Hand).Any())
        || Sides.Any(s => CampaignFight.OpenToSquadrons(ShipsAt(system, s), Places.Data) && LoneSquadronsAt(system, s == Side.Hand ? Side.Collective : Side.Hand).Any(Places.Knows));

    /// <summary>The outcome that was handed in, or else two computer admirals of the same grade fight it to its end. rule: m7-campaign-battles §Who computes</summary>
    private ClassicBattleResult FightInSpace(StepContext ctx, ArmedForce force, bool[] stood, bool[] hasRefuge, OnContactMode[] alert)
    {
        var meeting = Meeting(force, stood, hasRefuge, alert);
        if (_fought.TryGetValue(force.System, out var fought))
        {
            string? why = fought.Mark != meeting.Mark ? BattleRefused.OtherForces : fought.Outcome.Fits(meeting) && fought.Outcome.Leaves(meeting, Places.Data) ? null : BattleRefused.Impossible;
            if (why == null) { _fought.Remove(force.System); Remember(force.System, fought.Outcome.Wrecks.Items); return fought.Outcome.Write(meeting); }
            Refuse(ctx, force.System, why);
        }
        if (CampaignFight.Unguarded(meeting, Places.Data) is { } lost) return lost.Write(meeting);
        var fight = CampaignFight.Of(meeting, Places);
        var outcome = fight.IsForTable(Params.SpaceTable) ? fight.AtOnce() : fight.Outcome(SpaceFighter(fight));
        Remember(force.System, outcome.Wrecks.Items);
        return outcome.Write(meeting);
    }

    /// <summary>
    /// Who meets there, and how. Who was there first defends; both came today, or both have stood there since yesterday: the holder of the system, if any does. rule: m7-campaign-battles §What goes in
    /// </summary>
    private CampaignForce Meeting(ArmedForce force, bool[] stood, bool[] hasRefuge, OnContactMode[] alert)
    {
        string sys = force.System;
        int owner = _fleets.OwnerOf(sys) is { } holder ? (int)holder : -1, defender = -1;
        foreach (var s in Sides) if (stood[(int)s] || _fleets.BasedSquadrons(sys, s).Any()) defender = defender < 0 ? (int)s : owner;
        return new CampaignForce(sys, force.Seed, force.Units)
        {
            Defender = defender, Owner = owner,
            Hunted = Sides.Where(s => force.Units.Any(u => u.Side == s && u.IsCapital && HotSeconds(u.ObjectId, sys) > 0)).Select(s => (int)s).DefaultIfEmpty(-1).First(),
            Shipyard = defender >= 0 && defender == owner && HasShipyard(sys, (Side)defender),
            Trapped = ImmutableArray.Create(!hasRefuge[0], !hasRefuge[1]),
            Leaves = ImmutableArray.Create(alert[0] == OnContactMode.Retreat, alert[1] == OnContactMode.Retreat),
            Leadership = Sides.OrderBy(s => (int)s).Select(s => force.Fleets.Where(State.Fleets.ContainsKey).Select(f => State.Fleets[f]).Where(f => f.Side == s).Select(AdmiralLeadership).DefaultIfEmpty(0).Max() is > 0 and var l ? l : -1).ToImmutableArray(),
            Played = Sides.Any(s => !IsAi(s)), Wrecks = LyingAt(sys),
        };
    }

    // ---- the field remembers. rule: m7-campaign-battles §The field remembers

    private const int WrecksKept = 12; // of one system: twice as many as can lie there. DEFAULT
    private bool Lies(LeftWreck w) => _game.Day - w.Day < Params.WreckDays;

    private ImmutableArray<OldWreck> LyingAt(string system) =>
        B.Wrecks != null && B.Wrecks.TryGetValue(system, out var left) ? left.Where(Lies).Select(w => OldWreck.Parse(w.Wreck)).ToImmutableArray() : ImmutableArray<OldWreck>.Empty;

    /// <summary>The wrecks of today's battle come before the older ones of that system; whatever has lain long enough is gone, everywhere.</summary>
    private void Remember(string system, IReadOnlyList<string> wrecks)
    {
        if (B.Wrecks == null && (wrecks.Count == 0 || Params.WreckDays <= 0)) return;
        var all = new SortedDictionary<string, List<LeftWreck>>(B.Wrecks ?? new(), StringComparer.Ordinal);
        all[system] = wrecks.Select(w => new LeftWreck(_game.Day, w)).Concat(all.TryGetValue(system, out var older) ? older : new()).Take(WrecksKept).ToList();
        var lying = all.Select(s => (s.Key, Left: s.Value.Where(Lies).ToList())).Where(s => s.Left.Count > 0).ToList();
        B.Wrecks = lying.Count == 0 ? null : new(lying.ToDictionary(s => s.Key, s => s.Left), StringComparer.Ordinal);
    }
}
