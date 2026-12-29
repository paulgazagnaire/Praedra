using System.Collections.Immutable;
using Praedra.Core.Data;
using Praedra.Core.SpaceBattle;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>One ship more on Hard: the column <c>hard_also</c> of space-fights.csv. Rule sheet: m7-space-battle §31.1.</summary>
public class SpaceHardAlsoTests
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));
    private static readonly SpaceFight[] Led = SpaceFight.All(Design).Where(f => !f.Fleets.IsEmpty).ToArray();
    private static string[] Ships(SpaceFight f, int side) => f.Fleets[side].Ships.Concat(f.Later[side]).Select(s => new SpaceFleet([s]).Line).ToArray();

    // m7-space-battle T702: on Hard one ship of the enemy's more comes in the fights that say so, and nothing else is another; on Easy and Normal, and in all others, nothing is. Where the row says so it comes on Normal already (order 241). It stands in the first eight while there is room,
    // else it is the last of those that wait. The ship is one of theirs with no more aboard than it holds, and the fight that was counted with it is no lottery: 25 to 60 of 100 (the Admiral, 2026-12-27 17:08)
    [Fact]
    public void OneMoreOnHard()
    {
        Assert.Contains(Led, f => !f.HardAlso.IsEmpty); Assert.Contains(Led, f => f.HardAlso.IsEmpty);
        foreach (var f in Led)
        {
            Assert.Same(f, f.On(AdmiralGrade.Easy)); var hard = f.On(AdmiralGrade.Hard); if (f.AlsoFrom == AdmiralGrade.Normal) Assert.Equal(Ships(hard, 1 - f.Side), Ships(f.On(AdmiralGrade.Normal), 1 - f.Side)); else Assert.Same(f, f.On(AdmiralGrade.Normal));
            if (f.HardAlso.IsEmpty) { Assert.Same(f, hard); continue; }
            var ship = Assert.Single(f.HardAlso); int foe = 1 - f.Side; var c = Real[ship.Class]; Assert.Equal(foe, c.Side); Assert.InRange(ship.Squadrons.Length, 0, c.Hangar); Assert.InRange(f.Counted[(int)AdmiralGrade.Hard], 25, 60);
            Assert.Equal(Ships(f, f.Side), Ships(hard, f.Side)); Assert.Equal(Ships(f, foe).Append(new SpaceFleet(f.HardAlso).Line).Order(StringComparer.Ordinal), Ships(hard, foe).Order(StringComparer.Ordinal));
            bool full = f.Fleets[foe].Ships.Length == SpaceFleet.MostShips; Assert.Equal(full ? (0, 1) : (1, 0), (hard.Fleets[foe].Ships.Length - f.Fleets[foe].Ships.Length, hard.Later[foe].Length - f.Later[foe].Length));
            Assert.Equal(f with { Fleets = hard.Fleets, Later = hard.Later, HardAlso = hard.HardAlso }, hard); Assert.Same(hard, hard.On(AdmiralGrade.Hard)); // once, not twice

            // the battle has it, from every start, and it starts where it can stand
            for (ulong n = 0; n < 12; n++)
            {
                var scene = hard.Scene(Design, Real, n); Assert.Null(SB.NoStart(scene, Real)); var plain = f.Scene(Design, Real, n);
                Assert.Equal(plain.Ships.Length + 1, scene.Ships.Length); Assert.Equal(plain.Ships.Count(s => s.Waits) + (full ? 1 : 0), scene.Ships.Count(s => s.Waits)); if (full) Assert.Equal((ship.Class, true), (scene.Ships[^1].Class, scene.Ships[^1].Waits));
            }
            Assert.NotEqual(f.Print, (f with { HardAlso = [] }).Print); // it makes another fight of it for the count (31.11)
        }
    }

    // m7-space-battle T702: where there is room it stands behind its like, else behind all others
    [Theory, InlineData("Rake+Wasp+Dodger*2", "Wasp", "Rake+Wasp*2+Dodger*2", ""), InlineData("Rake+Wasp", "Ark(Fang Ox)", "Rake+Wasp+Ark(Fang Ox)", ""), InlineData("Rake*8", "Wasp", "Rake*8", "Wasp")]
    public void WhereItStands(string fleet, string also, string first, string later)
    {
        var none = ImmutableArray<FleetShip>.Empty; var fight = Led[0] with { Side = 0, Fleets = [SpaceFleet.Parse("Mandate"), SpaceFleet.Parse(fleet)], Later = [none, none], HardAlso = SpaceFleet.Parse(also).Ships };
        var hard = fight.On(AdmiralGrade.Hard); Assert.Equal((first, later), (hard.Fleets[1].Line, hard.Later[1].IsEmpty ? "" : new SpaceFleet(hard.Later[1]).Line));
    }

    // m7-space-battle T702: the file itself: one ship, and only in a fight that has fleets
    [Theory, InlineData("river-of-stone", "Wasp", true), InlineData("river-of-stone", "", true), InlineData("river-of-stone", "Normal:Wasp", true), InlineData("river-of-stone", "Normal:", false), InlineData("river-of-stone", "normal:Wasp", false), InlineData("river-of-stone", "Hard:Wasp", false), InlineData("river-of-stone", "Wasp*2", false), InlineData("river-of-stone", "Wasp+Dodger", false), InlineData("five-wasps", "Wasp", false)]
    public void TheCellInTheFile(string id, string also, bool good)
    {
        string dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            string[] rows = File.ReadAllLines(Path.Combine(Design, SpaceFight.File)); int column = Array.IndexOf(rows[0].Split(','), "hard_also"); string[] cells = rows.Single(r => r.StartsWith(id + ",", StringComparison.Ordinal)).Split('"');
            // the line of the fight is in quotes and has commas of its own; every other cell before this one has none
            string[] after = cells[2].Split(','); after[column - 2] = also; cells[2] = string.Join(',', after); File.WriteAllLines(Path.Combine(dir, SpaceFight.File), [rows[0], string.Join('"', cells)]);
            if (!good) { Assert.Throws<DataLoadException>(() => SpaceFight.All(dir)); return; }
            var fight = Assert.Single(SpaceFight.All(dir)); Assert.Equal(also, fight.HardAlso.IsEmpty ? "" : (fight.AlsoFrom == AdmiralGrade.Normal ? "Normal:" : "") + new SpaceFleet(fight.HardAlso).Line);
        }
        finally { Directory.Delete(dir, true); }
    }
}
