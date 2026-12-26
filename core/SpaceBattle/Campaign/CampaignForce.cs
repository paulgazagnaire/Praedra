using System.Collections.Immutable;
using Praedra.Core.Battle;
using Praedra.Core.Clock;

namespace Praedra.Core.SpaceBattle;

/// <summary>Who meets at a system, as the campaign has it the moment before the battle. Arrays go by side: 0 the Hand, 1 the Collective. rule: m7-campaign-battles §What goes in</summary>
/// <param name="Units">Ships and squadrons of both sides; the battle writes into them what became of them.</param>
public sealed record CampaignForce(string System, ulong Seed, IReadOnlyList<BattleUnit> Units)
{
    /// <summary>The side that was there first: it stands at the near end of the place. -1: both came today. rule: m7-campaign-battles §Who stands where</summary>
    public int Defender { get; init; } = -1;
    /// <summary>The side whose ships are hunted here, -1 = none: their drives are hot, and the others come out right behind them. rule: m7-campaign-battles §The chase</summary>
    public int Hunted { get; init; } = -1;
    /// <summary>The side that holds the system, -1 = none: a squadron that has lost its ship lands there.</summary>
    public int Owner { get; init; } = -1;
    /// <summary>The defender has a shipyard here.</summary>
    public bool Shipyard { get; init; }
    /// <summary>There is no system this side could flee to: none of its ships jumps.</summary>
    public ImmutableArray<bool> Trapped { get; init; } = ImmutableArray.Create(false, false);
    /// <summary>Every fleet of this side is set to leave at once.</summary>
    public ImmutableArray<bool> Leaves { get; init; } = ImmutableArray.Create(false, false);
    /// <summary>Of the best Admiral of this side, -1 = it has none. rule: m7-space-battle §28.1</summary>
    public ImmutableArray<int> Leadership { get; init; } = ImmutableArray.Create(-1, -1);
    /// <summary>
    /// A person plays one of the two sides, whether he leads its ships here himself or leaves them to his Admiral: then nobody jumps before the jump drives are charged, so that who runs from him runs before
    /// his eyes. Two computers among themselves are not held up. rule: m7-campaign-battles §Who runs
    /// </summary>
    public bool Played { get; init; }
    /// <summary>The big ships that earlier battles left at this system, the newest battle first; the battle takes those that fit. rule: m7-campaign-battles §The field remembers</summary>
    public ImmutableArray<OldWreck> Wrecks { get; init; } = ImmutableArray<OldWreck>.Empty;

    /// <summary>
    /// One number for who met and in what state: ids, sides, classes, hull, hits and carriers, in the order of the campaign. The seed is not in it: whoever fought them, they are lost or not.
    /// rule: m7-campaign-battles §How the day waits
    /// </summary>
    public ulong Mark
    {
        get
        {
            ulong mark = Offset;
            void Add(long v) { for (int i = 0; i < 8; i++) { mark = unchecked((mark ^ (byte)(v >> 8 * i)) * Prime); } }
            foreach (var u in Units)
            {
                Add(u.ObjectId); Add((int)u.Side); Add(u.IsCapital ? (long)u.Hull : 0); Add(u.Carrier);
                foreach (char c in u.Class.Name) Add(c);
                foreach (int h in u.Hits) Add(h);
            }
            return mark;
        }
    }
    private const ulong Offset = 14695981039346656037, Prime = 1099511628211; // FNV-1a
}

/// <summary>What became of one ship or squadron. rule: m7-campaign-battles §What comes out</summary>
/// <param name="Hull">Points left, as the campaign counts them; 0 = it is lost.</param>
/// <param name="Hits">The six counters of the campaign; empty for a squadron.</param>
/// <param name="Left">It jumped to where its side fled.</param>
/// <param name="Carrier">A squadron: the ship it is aboard now, 0 = the planet.</param>
/// <param name="Second">When it was lost or left.</param>
public sealed record UnitAfter(int Unit, int Hull, ValueList<int> Hits, bool Left, int Carrier, UnitLossReason? Loss, int Second);

/// <summary>The outcome of one battle: all that the day needs of it, whoever fought it. rule: m7-campaign-battles §What comes out</summary>
public sealed record CampaignOutcome(int Seconds, ValueList<UnitAfter> Units)
{
    /// <summary>The big ships that this battle leaves at the system, each as <see cref="OldWreck.ToString"/> writes it. rule: m7-campaign-battles §The field remembers</summary>
    public ValueList<string> Wrecks { get; init; } = new(Array.Empty<string>());

    /// <summary>
    /// Can this have come of a battle between them? Everybody is in it once; nobody has more hull than before; a squadron is aboard a ship of its side that lives and went the same way, with a berth
    /// for it, or lands where it may. An outcome that somebody else worked out is looked at before it is taken. rule: m7-campaign-battles §How the day waits
    /// </summary>
    public bool Fits(CampaignForce force)
    {
        if (Units.Items.Count != force.Units.Count || !Units.Items.Select(a => a.Unit).OrderBy(i => i).SequenceEqual(force.Units.Select(u => u.ObjectId).OrderBy(i => i))) return false;
        var after = Units.Items.ToDictionary(a => a.Unit); // lookup only
        foreach (var u in force.Units)
        {
            var a = after[u.ObjectId];
            if (a.Loss != null) { if (a.Left) return false; continue; }
            if (u.IsCapital) { if (a.Hull < 1 || a.Hull > Math.Ceiling(u.Hull) || a.Hits.Items.Count != u.Hits.Length || a.Hits.Items.Any(h => h is < 0 or > SpaceDamage.Broken)) return false; continue; }
            if (a.Carrier == 0) { if (a.Left || u.Carrier != 0 && force.Owner != (int)u.Side) return false; continue; }
            var ship = force.Units.FirstOrDefault(s => s.IsCapital && s.ObjectId == a.Carrier);
            if (ship == null || ship.Side != u.Side || after[ship.ObjectId] is not { Loss: null } on || on.Left != a.Left) return false;
        }
        return true;
    }

    /// <summary>Are these wrecks some that such a battle leaves? No more of a class than ships of it were destroyed, big ones, and inside the field. rule: m7-campaign-battles §The field remembers</summary>
    public bool Leaves(CampaignForce force, SpaceData data)
    {
        var left = Wrecks.Items.Select(OldWreck.TryParse).ToList();
        var lost = Units.Items.Where(a => a.Loss != null).Select(a => a.Unit).ToHashSet(); // membership test only
        return left.All(w => w is { X: >= -1000 and <= 1000, Y: >= -1000 and <= 1000 } o && data.Has(o.Class) && data[o.Class].Size != SizeClass.Small
            && left.Count(l => l?.Class == o.Class) <= force.Units.Count(u => u.IsCapital && u.Class.Name == o.Class && lost.Contains(u.ObjectId)));
    }

    /// <summary>Writes it into the units and gives the steps that the day goes through, the same as those of the other two rulesets.</summary>
    public ClassicBattleResult Write(CampaignForce force)
    {
        var after = Units.Items.ToDictionary(u => u.Unit); // lookup only
        var steps = new List<BattleStep>();
        foreach (var u in force.Units)
        {
            var a = after[u.ObjectId];
            if (a.Loss is { } why) { u.Hull = 0; u.Alive = false; u.Loss = why; u.LostAt = a.Second; steps.Add(new UnitDestroyedStep(u, a.Second, why)); continue; }
            if (u.IsCapital) { u.Hull = a.Hull; for (int i = 0; i < u.Hits.Length; i++) u.Hits[i] = a.Hits.Items[i]; }
            else if (a.Carrier != u.Carrier) { u.Carrier = u.NewCarrier = a.Carrier; u.Lands = a.Carrier == 0; }
            // with nowhere to flee to it is still there; only an outcome from outside can say otherwise, when another battle of the same day has taken the refuge
            if (a.Left && !force.Trapped[(int)u.Side]) { u.Alive = false; u.Left = true; }
        }
        steps = steps.Cast<UnitDestroyedStep>().OrderBy(s => s.Second).ThenBy(s => s.Unit.Index).Cast<BattleStep>().ToList();
        // squadrons that came without a ship hold it themselves. rule: m7-campaign-battles §What is a battle
        bool Stays(Side s) { bool ships = force.Units.Any(u => u.IsCapital && u.Side == s); return force.Units.Any(u => u.IsCapital == ships && u.Side == s && u.Alive); }
        bool Went(Side s) => force.Units.Any(u => u.IsCapital && u.Side == s && u.Left);
        foreach (var s in new[] { Side.Collective, Side.Hand })
            if (Went(s)) steps.Add(Stays(s) ? new ElusiveLeftStep(s, Seconds) : new SideRetreatedStep(s, Seconds));
        BattleOutcome Outcome(Side s, Side other) => Stays(s) == Stays(other) ? BattleOutcome.Indecisive : Stays(s) ? BattleOutcome.Victorious : Went(s) ? BattleOutcome.Retreated : BattleOutcome.Annihilated;
        int Count(Side s, bool lost) => force.Units.Count(u => u.Side == s && u.Destroyed == lost);
        return new ClassicBattleResult
        {
            Seconds = Seconds, Steps = steps,
            CollectiveOutcome = Outcome(Side.Collective, Side.Hand), HandOutcome = Outcome(Side.Hand, Side.Collective),
            CollectiveLosses = Count(Side.Collective, true), HandLosses = Count(Side.Hand, true),
            CollectiveSurvivors = Count(Side.Collective, false), HandSurvivors = Count(Side.Hand, false),
            CollectiveRetreated = Went(Side.Collective), HandRetreated = Went(Side.Hand),
        };
    }
}
