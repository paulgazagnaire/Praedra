using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Small fights with everybody nailed down, and whole battles written down tick by tick, for the tests of sight, guns and the end.</summary>
internal static class SpaceFights
{
    private static readonly string Data = Path.Combine(TestData.RepoRoot, "data");
    private static readonly SpaceParams Numbers = SpaceParams.Load(Path.Combine(Data, "design"));

    public static SpaceScene Scene(string name) => SpaceScene.Load(Path.Combine(Data, "design"), name);
    /// <summary>The numbers of the data file, some of them changed. A side that can hurt nobody has not lost here (§15.3), so that one ship can be looked at for as long as it takes. Where no shield can fall no small ship waits for that (§19.6).</summary>
    public static SpaceData With(Func<SpaceParams, SpaceParams> change)
    {
        var p = Dialled(change(Numbers with { HelplessTicks = 0 }));
        return SpaceData.Load(Data, p.Guns && p.DamagePercent > 0 ? p : p with { GoInShieldPercent = 100 });
    }
    /// <summary>A test that turns all guns up or down means the shells as well, unless it says otherwise.</summary>
    public static SpaceParams Dialled(SpaceParams p) => p.DamagePercent == Numbers.DamagePercent || p.ShellDamagePercent != Numbers.ShellDamagePercent ? p : p with { ShellDamagePercent = p.DamagePercent };
    /// <summary>
    /// The same numbers with the hulls that these four had until every row took the size of its model (T742): for scenes that were built round them to the metre. Beside each of those scenes stands one
    /// that asks the same of today's hulls.
    /// </summary>
    public static SpaceData OldHulls(SpaceData data) => data.With("Mandate", c => Hull(data, c, 900, 216)).With("Rake", c => Hull(data, c, 480, 175)).With("Decree", c => Hull(data, c, 600, 191)).With("Grudge", c => Hull(data, c, 700, 195));
    private static SpaceClass Hull(SpaceData data, SpaceClass c, int length, int width) => c with
    {
        LengthMm = length * 1000, WidthMm = width * 1000, BoxLengthMm = length * 10 * data.Params.BoxPercent, BoxWidthMm = width * 10 * data.Params.BoxPercent,
        StartRoomMm = length * 500 + data.Params.RockMarginM * 1000, RockRoomMm = length * 5 * data.Params.BoxPercent + data.Params.RockMarginM * 1000, OverStoneMm = c.OverStoneMm == 0 ? 0 : length * 10 * data.Params.OverStonePercent,
    };
    /// <summary>Everybody sees everybody.</summary>
    public static readonly SpaceData Clear = With(p => p with { Fog = false });
    /// <summary>And every gun does all of its damage: for tests that weigh a single hit, or time a weapon by what it takes away. How much of it counts in a battle is `DamagePercent` (T520). rule: m7-space-battle §12.6</summary>
    public static readonly SpaceData Full = With(p => p with { Fog = false, DamagePercent = 100 });
    /// <summary>Everybody sees everybody, and shells are drawn against the table of hits when they are fired, as before order 162: for the tests of that rule, which holds with `RealShells` off. rule: m7-space-battle §12.1, §12.3, §12.5</summary>
    public static readonly SpaceData Drawn = With(p => p with { Fog = false, RealShells = false });
    /// <summary>And no shell does damage.</summary>
    public static readonly SpaceData Harmless = With(p => p with { Fog = false, DamagePercent = 0 });

    public static SpaceStart At(string name, long xM, long yM, int heading) => new(name, xM * M, yM * M, SpaceMath.Wrap(heading * (long)Deg));
    public static SB Fight(SpaceData data, ulong seed, SpaceScene scene, params SpaceStart[] ships) => SB.Create(scene with { Ships = ships.ToImmutableArray() }, data, seed, false, true);

    /// <summary>Steps with every ship nailed to its place and heading; what happened in the ticks.</summary>
    public static List<SpaceEvent> Nailed(SB b, int ticks, Action? each = null)
    {
        var at = b.Ships.Select(s => s.M).ToArray();
        var all = new List<SpaceEvent>();
        for (int k = 0; k < ticks && b.Result == null; k++)
        {
            b.Step();
            foreach (var s in b.Ships) { s.M = at[s.Id]; }
            all.AddRange(b.DrainEvents());
            each?.Invoke();
        }
        return all;
    }

    public static void Put(SpaceShip s, long xM, long yM) { s.M.X = xM * M * 1000; s.M.Y = yM * M * 1000; }

    /// <summary>What a tick of a battle left behind.</summary>
    public sealed record Moment(Motion[] Where, long[] Hull, long[] Shield, int[] SeenBy, long[] SinceRoll, bool[] Gone, bool[] Ordered);

    /// <summary>A whole battle; Moments[t] is the state after tick t. Lines: what <see cref="SB.FireLines"/> said in the tick in which a turn was fired.</summary>
    public sealed class Record
    {
        public required SB B;
        public readonly List<SpaceEvent> All = new();
        public readonly List<SpaceEvent>[] Side = { new(), new() };
        public readonly List<Moment> Moments = new();
        public readonly List<(TurnFired Fired, FireLine Line)> Lines = new();
        public readonly List<string> Leaks = new();
    }

    public static Moment Now(SB b) => new(b.Ships.Select(s => s.Motion).ToArray(), b.Ships.Select(s => s.Hull).ToArray(), b.Ships.Select(s => s.Shield).ToArray(),
        b.Ships.Select(s => s.SeenBy).ToArray(), b.Ships.Select(s => s.HullSinceRoll).ToArray(), b.Ships.Select(s => s.Gone).ToArray(), b.Ships.Select(s => s.CurrentOrder != null).ToArray());

    /// <summary>Both sides led by the script.</summary>
    public static Record Battle(string scene, ulong seed, SpaceData data)
    {
        // from the places that the other starts are drawn round, where the scene has them: its own start is picked again from time to time, and these tests are about something else. The same
        // for how long its small ships wait (§18.7), a dial of the first fight that has its own test, T319
        var at = Scene(scene) with { SmallWaitTicks = 0 };
        var o = new Record { B = SB.Create(at.About.IsDefaultOrEmpty ? at : at with { Ships = at.About }, data, seed, false, true) };
        var b = o.B;
        var led = new ISpaceCommander[] { new SimpleEnemy(0), new SimpleEnemy(1) };
        o.Moments.Add(Now(b));
        while (b.Result == null)
        {
            b.Step();
            o.Moments.Add(Now(b));
            var all = b.DrainEvents();
            o.All.AddRange(all);
            for (int side = 0; side < 2; side++)
            {
                o.Side[side].AddRange(b.DrainEvents(side));
                var v = b.View(side);
                foreach (var s in v.Ships)
                    if (s.Side != side && ((s.SeenBy >> side & 1) == 0 || s.Order != null || s.Plan != null || s.Behaviour != null || s.Guns.Length > 0)) o.Leaks.Add($"tick {b.Tick}: side {side} knows too much of ship {s.Id}");
                foreach (var order in led[side].Think(v)) b.Submit(order);
            }
            foreach (var f in all.OfType<TurnFired>())
                if (!b.Ships[f.Ship].Gone && !b.Ships[f.Target].Gone)
                {
                    var s = b.Ships[f.Ship];
                    o.Lines.Add((f, b.FireLines(s.Id, s.Motion.Xmm, s.Motion.Ymm, s.Motion.H).Single(l => l.Enemy == f.Target)));
                }
        }
        return o;
    }

    private static readonly Lazy<Record[]> _whole = new(() => Four(true)), _wholeDrawn = new(() => Four(false));
    private static Record[] Four(bool realShells)
    {
        var plans = new (string Scene, ulong Seed, bool Volley)[] { ("three-rocks", 1, false), ("three-rocks", 2, true), ("five-wasps", 1, false), ("two-rakes", 1, false) };
        var all = new Record[plans.Length];
        Parallel.For(0, all.Length, i => all[i] = Battle(plans[i].Scene, plans[i].Seed, With(p => p with { VolleyFire = plans[i].Volley, RealShells = realShells, LeastFirePercent = realShells ? p.LeastFirePercent : 0 })));
        return all;
    }
    /// <summary>Four battles: the first scene in both rhythms, five Wasps, two Rakes.</summary>
    public static Record[] Whole => _whole.Value;
    /// <summary>The same four with shells that are drawn when they are fired (`RealShells` off).</summary>
    public static Record[] WholeDrawn => _wholeDrawn.Value;
}
