using System.Reflection;
using Praedra.Core.Data;

namespace Praedra.Core.TacticalBattle;

/// <summary>
/// Every number and switch of the played space battle, with the sheet's value as the default. The data file <c>data/design/tactical-battle.csv</c>
/// (key, value, tag, source) carries the same values with their tags; <see cref="Load"/> reads it and a test pins it to these defaults.
/// rule: m7-battle-tactical §Numbers. No floating point: every value is an integer or a switch (m7-battle-tactical §Where it lives).
/// </summary>
public sealed record TacticalParams
{
    public const string File = "tactical-battle.csv";

    // ---- time. rule: m7-battle-tactical §1
    /// <summary>Ticks per combat beat (one battle second). DEFAULT. rule: m7-battle-tactical §1.2</summary>
    public int BeatTicks { get; init; } = 10;
    /// <summary>Hard cap in ticks (20 minutes); the battle ends indecisive. DEFAULT (Admiral Q7). rule: m7-battle-tactical §1.4</summary>
    public int TickCap { get; init; } = 12000;
    /// <summary>After this many ticks in which no unit on the field can hurt any enemy unit, the battle ends indecisive. Admiral (QA-154 B). rule: m7-battle-tactical §17.3</summary>
    public int NoFightTicks { get; init; } = 300;
    /// <summary>Backing astern costs this many times a forward step (half speed). Admiral (QA-154 A). rule: m7-battle-tactical §7.8</summary>
    public int BackStepFactor { get; init; } = 2;
    /// <summary>A side whose every remaining unit is a hulk (no working weapon, no working engines) loses once the other side could hurt one
    /// for HulkTicks: switch, Admiral (QA-155). rule: m7-battle-tactical §17.3</summary>
    public bool HulksEndBattle { get; init; } = true;
    /// <summary>Ticks the hulk side waits before it is counted destroyed (10 s). Admiral (QA-155). rule: m7-battle-tactical §17.3</summary>
    public int HulkTicks { get; init; } = 100;

    /// <summary>The outcome's exchange band: two costs lost are EVEN when they differ by no more than this percent of the larger (both zero is
    /// even); "costly", "driven off" and "winning the exchange" need more. Admiral (2026-12-13). rule: m7-battle-tactical §17.4</summary>
    public int ExchangeEvenPercent { get; init; } = 10;

    /// <summary>A Defensive ship hit by a seen enemy capital ship none of its sides can reach closes until one can reply, then holds; it goes back
    /// to where it stood once nobody has hit it for SelfDefenceQuietTicks. Switch, Admiral (2026-12-13: a ship never sits and dies without
    /// replying). rule: m7-battle-tactical §12</summary>
    public bool SelfDefence { get; init; } = true;
    public int SelfDefenceQuietTicks { get; init; } = 200;
    /// <summary>How far, in hex steps from where its defence began, a ship on self-defence may go (0 = no limit). At the limit it stops and waits
    /// for quiet, then goes back. Measured lever (rules lead, Ponytail on #609: a do-nothing defender on its home ground was drawn out ship by
    /// ship). rule: m7-battle-tactical §12</summary>
    public int SelfDefenceLeashSteps { get; init; } = 0;
    /// <summary>Self-defence also for the side fighting on its own home ground. Admiral DEFAULT off (2026-12-13, report 23 appendix D: a
    /// do-nothing Hand at home in the main matchup wins 57 keeping its posts, 36 drawn out by self-defence); the defender keeps its posts, the
    /// attacker and both sides in open battles keep the reflex. rule: m7-battle-tactical §12</summary>
    public bool SelfDefenceOnOwnGround { get; init; } = false;

    // ---- grid. rule: m7-battle-tactical §2
    /// <summary>Progress points of an edge step. Decided (1.4x), DEFAULT (integers). rule: m7-battle-tactical §2.3</summary>
    public int StepOrtho { get; init; } = 1200;
    /// <summary>Smallest field diameter. DEFAULT. rule: m7-battle-tactical §2.6</summary>
    public int FieldMin { get; init; } = 20;
    /// <summary>Largest field diameter, and the master debris layout's. DEFAULT. rule: m7-battle-tactical §2.6, §5.1</summary>
    public int FieldMax { get; init; } = 48;
    /// <summary>D = FieldBase + FieldPerRoot x isqrt(F). DEFAULT 14 + 3 (Admiral, deploy closer: first home-ground lever; F 17 gives 26). rule: m7-battle-tactical §2.6</summary>
    public int FieldBase { get; init; } = 14;
    /// <summary>FieldBase for a battle in an owned system (the defender has had time to choose where to meet the attacker); -1 = FieldBase.
    /// Measured in report 22 (Admiral: allowed as a rule to measure). rule: m7-battle-tactical §2.6</summary>
    public int FieldBaseOwned { get; init; } = -1;
    public int FieldPerRoot { get; init; } = 3;

    // ---- scale. rule: m7-battle-tactical §3
    /// <summary>reach tiles = max(1, floor(range_dat x RangeNum / RangeDen)): 7.5 range units per tile. Brief. rule: m7-battle-tactical §3</summary>
    public int RangeNum { get; init; } = 2;
    public int RangeDen { get; init; } = 15;
    /// <summary>Progress per tick = SpeedBase + SpeedPerSublight x sublight. Brief (30 s and 2 min across 30 tiles), DEFAULT. rule: m7-battle-tactical §3</summary>
    public int SpeedBase { get; init; } = 20;
    public int SpeedPerSublight { get; init; } = 10;
    /// <summary>The octagon grid's 45 degree turn, ceil(TurnTicks45 / maneuver) ticks; on hexes a 60 degree turn takes that times 4/3, rounded up (same angular rate). Today (10 s per 90 degrees at maneuver 1). rule: m7-battle-tactical §3</summary>
    public int TurnTicks45 { get; init; } = 50;
    /// <summary>Turn time of large hulls in percent of the table (Step 2b facing lever; Admiral experiment 200). DEFAULT 100 = today. rule: m7-battle-tactical §3</summary>
    public int TurnTicksPercentLarge { get; init; } = 100;
    /// <summary>Turn time of huge hulls in percent of the table (Step 2b facing lever; Admiral experiment 300). DEFAULT 100 = today. rule: m7-battle-tactical §3</summary>
    public int TurnTicksPercentHuge { get; init; } = 100;
    /// <summary>Sight tiles = SightBase + floor(detection / SightPerTile). DEFAULT. rule: m7-battle-tactical §3</summary>
    public int SightBase { get; init; } = 4;
    public int SightPerTile { get; init; } = 5;

    // ---- stacking. rule: m7-battle-tactical §4.5
    public int SquadronsWithCapital { get; init; } = 4;
    public int SquadronsAlone { get; init; } = 8;

    // ---- debris. rule: m7-battle-tactical §5
    /// <summary>Share of the master layout's tiles that are debris, percent. DEFAULT (test mode 0, 4, 8, 14). rule: m7-battle-tactical §5.2</summary>
    public int DebrisPercent { get; init; } = 8;
    public int PieceMin { get; init; } = 1;
    public int PieceMax { get; init; } = 7;
    public int DebrisAttempts { get; init; } = 400;
    /// <summary>Capital ships block lines like debris. Brief ("to be tried"), DEFAULT off. rule: m7-battle-tactical §5.4</summary>
    public bool ShipsBlockFire { get; init; }

    // ---- sight. rule: m7-battle-tactical §6
    /// <summary>A passive unit that has not fired for this many ticks is harder to see. DEFAULT. rule: m7-battle-tactical §6.3</summary>
    public int QuietTicks { get; init; } = 100;
    /// <summary>How many tiles closer a quiet passive unit must be to be seen. DEFAULT. rule: m7-battle-tactical §6.3</summary>
    public int StealthTiles { get; init; } = 3;
    /// <summary>Last-seen markers kept. Brief ("to be tried"), DEFAULT on. rule: m7-battle-tactical §6.5</summary>
    public bool LastSeenMarkers { get; init; } = true;

    // ---- movement. rule: m7-battle-tactical §7.5
    public int WaitTicks { get; init; } = 20;

    // ---- retreat by a chosen edge. rule: m7-battle-tactical §14.3 (Ponytail on #585)
    public int EdgeRetryBeats { get; init; } = 10;

    // ---- deployment. rule: m7-battle-tactical §9.3
    public int ZoneMin { get; init; } = 4;
    /// <summary>Zone depth = max(ZoneMin, ceil(D / ZoneDivisor)). DEFAULT. rule: m7-battle-tactical §9.3</summary>
    public int ZoneDivisor { get; init; } = 6;

    // ---- guns. rule: m7-battle-tactical §10 (today's values otherwise, NewBattleParams / battle-new-tables.csv)
    public int CommitBeats { get; init; } = 5;
    public int ExpectedHorizon { get; init; } = 10;
    /// <summary>Share (percent) of a side's dps that the batteries setting the best range must hold. Today. rule: m7-battle-tactical §11 (Attack)</summary>
    public int ReachDpsSharePercent { get; init; } = 90;
    /// <summary>A ship fires only its strongest side against its chosen target. Admiral (Q1 alternative), DEFAULT off. rule: m7-battle-tactical §8.4</summary>
    public bool StrongestSideOnly { get; init; }
    /// <summary>Damage of every firing side other than the ship's strongest side with a target this beat, in percent (round 2c experiment:
    /// 100 / 50 / 0; 0 = only the strongest side fires). Admiral 2026-12-12 (review of #578), DEFAULT 100 = today. rule: m7-battle-tactical §8.4</summary>
    public int SecondarySidePercent { get; init; } = 100;
    /// <summary>Target choice per weapon type: a side's lasers pick an enemy squadron in reach first (the one attacking this ship, else the nearest),
    /// a capital ship only without one; heavy and ion cannon never pick a squadron while a capital ship is in reach. Admiral (review of Step 3),
    /// DEFAULT on. rule: m7-battle-tactical §10.5</summary>
    public bool LasersPreferSquadrons { get; init; } = true;
    /// <summary>Damage of a shot that comes in on the target's aft side, in percent (Step 2b facing lever; Admiral experiment 150). DEFAULT 100 = today. rule: m7-battle-tactical §10.8</summary>
    public int AftHitDamagePercent { get; init; } = 100;
    /// <summary>Every weapon's damage in the played battle, in percent (Step 2b length lever; the number battle is untouched). Admiral 50 (2026-12-12, the only lever that met the 6-minute mark). rule: m7-battle-tactical §10.8</summary>
    public int TacticalDamagePercent { get; init; } = 50;
    /// <summary>Beats without a hit before shields regenerate. Today. rule: m7-battle-tactical §10.9</summary>
    public int ShieldRegenPause { get; init; } = 5;
    /// <summary>Shield regeneration in the played battle, in percent (pace report lever: follows TacticalDamagePercent when set to 50).
    /// Admiral 2026-12-13, DEFAULT 100 = today. rule: m7-battle-tactical §10.9</summary>
    public int ShieldRegenPercent { get; init; } = 100;
    /// <summary>Ticks a unit that fires stays seen by its target's side, on its tile, after each shot (then a last-seen marker). 0 = off.
    /// Admiral 2026-12-13 (pace and fairness report A), DEFAULT 30 (3 s). rule: m7-battle-tactical §6.7</summary>
    public int FiringRevealsTicks { get; init; } = 30;
    /// <summary>Today's switches. rule: m4-battle-new Lead updates 3, 4</summary>
    public bool LaserPenetratesShield { get; init; }
    public bool TorpedoesVsShields { get; init; }
    public bool SubsystemRolls { get; init; } = true;
    /// <summary>Fighter boost step (leadership / step percent). Today. rule: m4-battle-new §8 step 4</summary>
    public int AdmiralFighterStep { get; init; } = 4;

    /// <summary>Ships of one side attacking take their own firing positions (no shared goal tile, no parked ship's tile). Admiral 2026-12-12
    /// (Step 2b review, ask 1), DEFAULT on; off = the first slice's queueing approach, kept for comparison. rule: m7-battle-tactical §11 (Attack)</summary>
    public bool AttackSpread { get; init; } = true;

    /// <summary>Neither side plans, claims or moves first by unit id: units take turns side by side (one of each side in id order), and the side
    /// that leads is (tick + tick / BeatTicks) mod 2, so it changes every tick and also from one beat tick to the next; the admirals think in the same alternating order. Admiral 2026-12-12 (review of #578, round 2c),
    /// DEFAULT on; off = id order (the Collective first), kept for comparison. rule: m7-battle-tactical §Tick order</summary>
    public bool AlternateSideOrder { get; init; } = true;
    /// <summary>An Attack approach ends along the reach ring so the ship enters reach already showing its strongest side; a Move with an
    /// arrival facing turns on its last step where the path allows. Admiral 2026-12-12 (review of #578, round 2c), DEFAULT on;
    /// off = arrive, then turn. rule: m7-battle-tactical §7.4, §11 (Attack)</summary>
    public bool ArriveTurned { get; init; } = true;
    /// <summary>How much longer (in diagonal steps of path cost) an arrive-turned path may be than the plain path before the plain path is kept.
    /// Rules lead's DEFAULT 2 (round 2c). rule: m7-battle-tactical §7.4, §11 (Attack)</summary>
    public int ArriveTurnedDetourSteps { get; init; } = 2;

    /// <summary>Scripted admiral experiment (round 2c): for 30 s after its line engages, each ship attacks the nearest enemy it can hurt instead of
    /// the fleet's focus. Rules lead, DEFAULT off. rule: m7-battle-tactical §16.2</summary>
    public bool ScriptedSpreadOnContact { get; init; }

    // ---- fighters, carriers and wings. rule: m7-battle-tactical §13
    /// <summary>Ticks from a launch order (or automatic launch) until the carrier's docked squadrons appear (5 s). Today (launch second). rule: m7-battle-tactical §13.1</summary>
    public int LaunchTicks { get; init; } = 50;
    /// <summary>Ticks a squadron on its carrier's tile needs to dock (2 s). DEFAULT. rule: m7-battle-tactical §13.4</summary>
    public int DockTicks { get; init; } = 20;
    /// <summary>Hull a docked squadron repairs per beat, milli (1 hull point). DEFAULT. rule: m7-battle-tactical §13.4</summary>
    public int DockRepairPerBeat { get; init; } = 1000;
    /// <summary>Docked repair may rebuild lost craft (up to full hull). DEFAULT off (Admiral's proposal). rule: m7-battle-tactical §13.4</summary>
    public bool DockReplacesCraft { get; init; }
    /// <summary>Docking rearms torpedoes. DEFAULT off. rule: m7-battle-tactical §13.4</summary>
    public bool DockRearmsTorpedoes { get; init; }
    /// <summary>Hull of one craft, milli (a squadron's craft = ceil(hull / this)). Today (NewBattleParams.SquadronCraftHull 8). rule: m7-battle-tactical §10.8</summary>
    public int CraftHullMilli { get; init; } = 8000;
    /// <summary>Fighters with a hyperdrive may jump alone. Admiral (Q11), DEFAULT off. rule: m7-battle-tactical §13.6</summary>
    public bool FightersJumpAlone { get; init; }
    /// <summary>Scripted admiral: wings attack enemy squadrons seen within this many tiles of its capital ships. DEFAULT 6. rule: m7-battle-tactical §16.2</summary>
    public int ScriptedWingGuardTiles { get; init; } = 6;

    // ---- behaviour. rule: m7-battle-tactical §12
    /// <summary>0 aggressive, 1 defensive, 2 passive. DEFAULT defensive. rule: m7-battle-tactical §12</summary>
    public int DefaultBehaviour { get; init; } = (int)Behaviour.Defensive;

    // ---- retreat. rule: m7-battle-tactical §14
    /// <summary>Jump countdown in ticks (15 s). Decided (about 15 s). rule: m7-battle-tactical §14.3</summary>
    public int JumpTicks { get; init; } = 150;
    /// <summary>A retreating carrier's jump waits for recalled squadrons of its own still flying to it within this many steps. rule: m7-battle-tactical §14.3 (QA-152)</summary>
    public int JumpWaitTiles { get; init; } = 6;
    /// <summary>... for at most this many ticks after its countdown ends (10 s). rule: m7-battle-tactical §14.3 (QA-152)</summary>
    public int JumpWaitTicks { get; init; } = 100;
    /// <summary>Scripted admiral retreats when own strength x 100 &lt; this x enemy strength. Today (0.33). rule: m7-battle-tactical §16.2</summary>
    public int RetreatThresholdPercent { get; init; } = 33;

    // ---- specials. rule: m7-battle-tactical §15
    /// <summary>The trapped side's direction hint to an enemy interdictor is refreshed every this many ticks, not when the ship moves. DEFAULT 100 (10 s). rule: m7-battle-tactical §15.1</summary>
    public int HintTicks { get; init; } = 100;
    /// <summary>A Hold beam needs at least this power (Edict, Barricade, harvester). Today (Paul 2026-11-22, "fewer Hold beams"). rule: m7-battle-tactical §15.2</summary>
    public int HoldBeamMinPower { get; init; } = 6;
    /// <summary>A held ship is pulled one tile toward its holder every this many ticks. DEFAULT 30 (3 s). rule: m7-battle-tactical §15.2</summary>
    public int PullTicks { get; init; } = 30;

    // ---- closing field. rule: m7-battle-tactical §17.2
    public int ClosingQuietTicks { get; init; } = 900;
    public int ClosingStepTicks { get; init; } = 50;
    /// <summary>Ticks added to the travel allowance: the attacker's quiet clock starts at its first sighting of an enemy or after its slowest
    /// deployed ship's straight run to the centre tile plus this, whichever comes first. Admiral 2026-12-12 (closing defect a). rule: m7-battle-tactical §17.2</summary>
    public int ClosingTravelExtraTicks { get; init; } = 300;
    /// <summary>Hiding ends: once every attacker half has closed to the centre line and nobody has fired for ClosingQuietTicks, every unit on
    /// the field is seen by both sides to the end. Admiral 2026-12-12 (closing defect b), DEFAULT on. rule: m7-battle-tactical §17.2a</summary>
    public bool HidingEndsAfterClosing { get; init; } = true;
    /// <summary>An enemy interdiction field stops the closing clock. Admiral, DEFAULT on. rule: m7-battle-tactical §17.2</summary>
    public bool ClosingPausedByInterdiction { get; init; } = true;
    /// <summary>The closing field exists at all (fixtures may switch it off). DEFAULT on. rule: m7-battle-tactical §17.2</summary>
    public bool ClosingField { get; init; } = true;

    /// <summary>Reads <see cref="File"/>: every key must name a property of this record, every property must have a row. rule: m7-battle-tactical §Numbers.</summary>
    public static TacticalParams Load(string designDir)
    {
        var t = CsvTable.Load(Path.Combine(designDir, File));
        t.Require("key", "value", "tag", "source");
        var p = new TacticalParams();
        var props = Props();
        var seen = new SortedSet<string>(StringComparer.Ordinal);
        for (int r = 0; r < t.RowCount; r++)
        {
            string key = t.Get(r, "key").Trim();
            var prop = props.FirstOrDefault(x => x.Name == key) ?? throw new DataLoadException($"{t.Where(r)}: unknown key '{key}'.");
            if (!seen.Add(key)) throw new DataLoadException($"{t.Where(r)}: key '{key}' twice.");
            if (t.Get(r, "tag").Trim().Length == 0) throw new DataLoadException($"{t.Where(r)}: '{key}' has no tag.");
            string v = t.Get(r, "value").Trim();
            object val = prop.PropertyType == typeof(bool)
                ? v switch { "on" or "true" or "1" => true, "off" or "false" or "0" => false, _ => throw new DataLoadException($"{t.Where(r)}: '{key}' must be on or off.") }
                : int.TryParse(v, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var i) ? i
                : throw new DataLoadException($"{t.Where(r)}: '{key}' must be a whole number.");
            p = With(p, prop, val);
        }
        foreach (var prop in props)
            if (!seen.Contains(prop.Name)) throw new DataLoadException($"{File}: no row for '{prop.Name}'.");
        return p;
    }

    /// <summary>The settable properties in name order (for the loader and the pin test).</summary>
    public static IReadOnlyList<PropertyInfo> Props() => typeof(TacticalParams).GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(x => x.CanWrite && (x.PropertyType == typeof(int) || x.PropertyType == typeof(bool))).OrderBy(x => x.Name, StringComparer.Ordinal).ToList();

    private static TacticalParams With(TacticalParams p, PropertyInfo prop, object value)
    {
        var copy = p with { };
        prop.SetValue(copy, value);
        return copy;
    }
}
