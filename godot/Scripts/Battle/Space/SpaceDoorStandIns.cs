using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Godot;
using Praedra.Core.Clock;
using Praedra.Core.Data;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// ================================================================================================================
// STAND-INS of the page before the battle (2026-12-25). Everything another lead is bringing stands here and nowhere else. Each says what takes its place.
// ================================================================================================================

/// <summary>Stand-in for Praedra.Core.SpaceBattle.AdmiralGrade (Computer admiral lead): delete it and add `using Praedra.Core.SpaceBattle`-style `Rules.AdmiralGrade` where it is named.</summary>
public enum AdmiralGrade { Easy, Normal, Hard }

/// <summary>One fight of the list, as the page needs it. Stand-in for Rules.SpaceFight (Computer admiral lead). Setup: a set-up of space-scenes.csv it is fought from as it stands there; null: its place and its fleets are all there is.</summary>
public sealed record DoorFight(string Id, string Name, string Line, string Ground, int Side, int Attacker, Rules.SpaceFleet[] Fleets, string Setup);

public static class DoorStandIns
{
    /// <summary>The enemy's admiral. Goes: `new Rules.ComputerAdmiral(side, grade, number)`. Until then the three grades think alike.</summary>
    public static Rules.ISpaceCommander Admiral(int side, AdmiralGrade grade, ulong number) => new Rules.SimpleEnemy(side);
    /// <summary>False until the rules listen to the grade: then the page says so.</summary>
    public const bool GradesDiffer = false;
    /// <summary>False until the rules know what an Admiral's leadership does (77-ground-and-specials, part I): until then the page does not ask for it.</summary>
    public const bool LeadershipCounts = false;

    /// <summary>What a fleet costs. Goes: `fleet.Worth(data)`.</summary>
    public static int Worth(ImmutableArray<Rules.FleetShip> fleet, Rules.SpaceData data) => fleet.Sum(s => data[s.Class].Cost);

    /// <summary>A fleet worth as much for the other side, another one for another number. Goes: `SpaceFleet.Against(fleet, side, number, data)`.</summary>
    public static ImmutableArray<Rules.FleetShip> Against(ImmutableArray<Rules.FleetShip> fleet, int side, ulong number, Rules.SpaceData data, IReadOnlyList<string> classes)
    {
        int worth = Worth(fleet, data); var some = classes.Where(c => data[c].Side == side).Select(c => data[c]).OrderByDescending(c => c.Cost).ThenBy(c => c.Name, StringComparer.Ordinal).ToArray(); var rng = new GameRng(number); Rules.SpaceClass[] best = null; long off = int.MaxValue; if (some.Length == 0) return [];
        for (int n = 0; n < 4000 && off * 20 > worth; n++)
        {
            var one = new List<Rules.SpaceClass>(); int left = worth; while (one.Count < Rules.SpaceFleet.MostShips) { var fits = some.Where(c => c.Cost <= left + worth / 20).ToArray(); if (fits.Length == 0) break; var c = fits[rng.NextInt(0, fits.Length - 1)]; one.Add(c); left -= c.Cost; }
            if (one.Count > 0 && Math.Abs(left) < off) (best, off) = (one.ToArray(), Math.Abs(left));
        }
        return (best ?? [some[^1]]).OrderByDescending(c => c.LengthMm).ThenBy(c => c.Name, StringComparer.Ordinal).Select(c => new Rules.FleetShip(c.Name)).ToImmutableArray();
    }

    /// <summary>The classes of squadrons a side can put aboard. Goes: `data.Names.Where(n => data[n].Fighter != null &amp;&amp; data[n].Side == side)` (Rules lead). Until then there are none, and the page shows none.</summary>
    public static IReadOnlyList<string> Squadrons(int side, Rules.SpaceData data) => Pretend ? side == 0 ? ["Sickle", "Gleaner", "Thresher", "Winnower"] : ["Swift", "Fang", "Ox", "Breaker"] : [];
    /// <summary>Of these, the ones that carry torpedoes. Goes: `data[name].Fighter.Bomber`.</summary>
    public static bool Bomber(string squadron) => squadron is "Thresher" or "Ox" or "Breaker";
    /// <summary>For our own check only: the page as it will be with squadrons.</summary>
    public static bool Pretend;

    /// <summary>
    /// The player's list in the order of its file. Goes: `Rules.SpaceFight.All(designDir)`. It reads both the new columns (id, name, line, ground, side, attacker, hand, collective, number, source), so the fights show as soon as that file is
    /// there, and today's (scene, words), whose fights are set-ups of space-scenes.csv.
    /// </summary>
    public static DoorFight[] Fights(string designDir, Rules.SpaceData data)
    {
        var t = CsvTable.Load(Path.Combine(designDir, "space-fights.csv")); bool now = File.ReadLines(Path.Combine(designDir, "space-fights.csv")).First().StartsWith("id,", StringComparison.Ordinal); string Of(int r, string column) => t.Get(r, column).Trim();
        return Enumerable.Range(0, t.RowCount).Select(r =>
        {
            if (now) return new DoorFight(Of(r, "id"), Of(r, "name"), Of(r, "line"), Of(r, "ground"), t.GetInt(r, "side"), t.GetInt(r, "attacker"), [new(SpaceChosen.Fleet(Of(r, "hand"))), new(SpaceChosen.Fleet(Of(r, "collective")))], null);
            var s = Rules.SpaceScene.Load(designDir, Of(r, "scene")); Rules.SpaceFleet Side(int side) => new(s.Ships.Where(q => data[q.Class].Side == side).OrderByDescending(q => data[q.Class].LengthMm).Select(q => new Rules.FleetShip(q.Class)).ToImmutableArray());
            string foe = SpaceDoor.Who(Side(1).Ships.Select(q => q.Class)); return new DoorFight(s.Name, char.ToUpperInvariant(foe[0]) + foe[1..], Of(r, "words"), "shallows", 0, -1, [Side(0), Side(1)], s.Name);
        }).Where(f => f.Fleets.All(l => l.Ships.Length > 0 && l.Ships.All(s => data.Names.Contains(s.Class)))).ToArray(); // a fight with a class that can not fly yet is not offered
    }

    /// <summary>
    /// The twelve places: names and lines from 73-twelve-maps.md, part A, colours from the board of 00:14. Goes: Title and Words of `SpaceMap.Of(id)` (Space lead, #709); its colours are light for shaders, so a chart keeps its own few here.
    /// The order is that of the order, not of the alphabet: from the open water to the darkest place.
    /// </summary>
    public static readonly PlaceLook[] Places =
    [
        new("shallows", "The Shallows", "Two great rocks, open water, one cloud. Learn here.", new("2f8f78"), new("c98a5e"), new("c39a78"), new("8ed6b4")),
        new("rings", "The Rings", "A river of stones with two fords. Hold one.", new("c9a870"), new("a0372f"), new("efe0bd"), new("d9c79a")),
        new("ice", "The Ice Field", "Five floes, streets between them. Mind the corners.", new("2a7f8c"), new("e6f6fa"), new("d9ecf2"), new("a9dbe2")),
        new("belt", "The Belt", "Sixty rocks. There is always cover, never a far view.", new("d09a35"), new("f3cf7c"), new("8b8794"), new("d9b565")),
        new("moon", "The Broken Moon", "A canyon between two halves: the short way, and a trap.", new("5c6480"), new("cf2f16"), new("a7a9bd"), new("9a90c0")),
        new("veil", "The Veil", "Six thick clouds. Whoever fires first is seen.", new("a03f78"), new("2c9a94"), new("7fb8b4"), new("e58bb4")),
        new("storm", "The Storm", "Two walls of cloud. They hide you, they stop no shell.", new("6d56a8"), new("e6cdb8"), new("d8cfe6"), new("eee2c4")),
        new("drain", "The Drain", "Three arms of rock wind to the middle. So do the fleets.", new("a82a22"), new("ffe2b0"), new("e0b9a4"), new("d86a4a")),
        new("night", "Night Side", "Open space over a sleeping world. Nowhere to hide.", new("1f9b86"), new("e8bd62"), new("d08d98"), new("7fc9b8")),
        new("graveyard", "The Graveyard", "Dead ships make walls and doors. Always one more corner.", new("5f7f9a"), new("a4542c"), new("a9c0d2"), new("8aa0b4")),
        new("yard", "The Yard", "Docks and a long spine. A dock is a shield and a grave.", new("2f4690"), new("f6c945"), new("e5c878"), new("8b9bd0")),
        new("harvested", "The Harvested World", "Five ribs. You see along your own lane, no other.", new("b5a63c"), new("e0482a"), new("77705c"), new("cfc37a")),
    ];
    public static PlaceLook Look(string id) => Places.FirstOrDefault(p => p.Id == id) ?? new(id, char.ToUpperInvariant(id[0]) + id[1..], "", new("4d6a8a"), new("b8c2e0"), new("9aa6c4"), new("8fa6c8"));
}
