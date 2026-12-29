using System;
using System.Collections.Generic;
using System.Linq;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>What one ship did and what became of it, its squadrons counted with it. A chase is told together with the battle before it. rule: 78-before-and-after-the-battle D</summary>
public sealed class SpaceDeed
{
    public string Class; public int Side, Id; public Rules.ShipFate Fate; public bool Stayed, Armoured;
    /// <summary>What is left of its hull, 1 to 0; points of damage it did; hits on engines; shields it brought down.</summary>
    public float Hull; public long Damage, HullDamage; public int Engines, Shields;
    /// <summary>The classes of the ships it destroyed, and how many squadrons.</summary>
    public readonly List<string> Kills = new(); public int Fighters, Torpedoes;
    /// <summary>Ships that are gone and that somebody else finished, after this one had shot away at least half of their hull: which class, and how many of a hundred.</summary>
    public readonly List<(string Class, int Of100)> Broke = new();
    /// <summary>Its squadrons: how many came, and how many are left.</summary>
    public int Wings, WingsLeft;
    public bool Gone => Fate == Rules.ShipFate.Destroyed; public bool Away => Fate is Rules.ShipFate.Left or Rules.ShipFate.GotAway;

    /// <summary>All of it in a line: "Destroyed a Wasp, 2,226 damage".</summary>
    public string Says()
    {
        var all = new List<string>(); if (Kills.Count > 0) all.Add($"destroyed {Many(Kills)}"); if (Fighters > 0 || Torpedoes > 0) all.Add("shot down " + string.Join(" and ", new[] { Fighters > 0 ? Count(Fighters, "squadron") : "", Torpedoes > 0 ? $"{Torpedoes} torpedoes" : "" }.Where(w => w != ""))); if (Damage > 0) all.Add($"{Damage.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture)} damage"); if (Engines > 0) all.Add(Count(Engines, "engine hit")); if (Shields > 1) all.Add($"broke {Count(Shields, "shield")}");
        return all.Count == 0 ? "did no damage" : string.Join(", ", all);
    }
    /// <summary>Who destroyed it, "the Decree II", "a Rake" when there were several: whoever pointed at his own Hauler read "destroyed" and had to try every enemy on the card to learn by whom (the critic of 29 December).</summary>
    public string By;
    public bool GaveUp; public string State => GaveUp ? "its crew gave up" : Gone ? By == null ? "destroyed" : $"destroyed by {By}" : (Away ? "got away" : Stayed ? "stayed behind" : "") is { Length: > 0 } where ? $"{where}, hull {Percent}%" : $"hull {Percent}%"; int Percent => Math.Max(1, (int)(Hull * 100));

    /// <summary>"3 Wasps", "2 Bond IIs", "a Wasp", "an Edict": as the news says it.</summary>
    public static string Many(IEnumerable<string> classes) { var all = classes.GroupBy(c => c).Select(g => g.Count() == 1 ? $"{("AEIOU".Contains(g.Key[0]) ? "an" : "a")} {g.Key}" : $"{g.Count()} {g.Key}s").ToArray(); return all.Length < 2 ? string.Concat(all) : string.Join(", ", all[..^1]) + " and " + all[^1]; }
    static string Count(int n, string what) => n == 1 ? $"{(what[0] == 'e' ? "an" : "a")} {what}" : $"{n} {what}s";
}

/// <summary>The account of a battle that is over, for the card: every ship with what it did, and the one that decided it.</summary>
public sealed class SpaceAccount
{
    public readonly List<SpaceDeed> Ships = new(); public SpaceDeed Best { get; private set; } /// <summary>The enemy that took the most hull from this side's ships, its squadrons counted with it; null: nobody took any (order 209).</summary>
    public SpaceDeed Worst { get; private set; } public string Line { get; private set; } = "";

    /// <summary>second: the chase after it, with <paramref name="chase"/>; whoever was in both is one ship here.</summary>
    public SpaceAccount(Rules.SpaceBattle first, int side, Rules.SpaceChase chase = null, Rules.SpaceBattle second = null, float began = 0)
    {
        var data = first.Data; var all = first.Ships.Select(s => Of(first, s)).ToArray(); int winner = (second ?? first).Result?.Winner ?? -1; if (second != null)
        {
            var went = Rules.SpaceChase.Hunters(first, chase.Hunter).Concat(Rules.SpaceChase.Hunted(first, chase.Hunter)).Select(s => all[s.Id]).ToArray(); foreach (var d in all) d.Stayed = d.Side == chase.Hunter && !d.Gone && !d.Away && !went.Contains(d);
            for (int i = 0; i < went.Length; i++) { var (d, now) = (went[i], Of(second, second.Ships[i])); (d.Fate, d.Hull, d.WingsLeft) = (now.Fate, now.Hull, now.WingsLeft); d.By = now.By ?? d.By; d.Damage += now.Damage; d.HullDamage += now.HullDamage; d.Engines += now.Engines; d.Shields += now.Shields; d.Fighters += now.Fighters; d.Torpedoes += now.Torpedoes; d.Kills.AddRange(now.Kills); d.Broke.AddRange(now.Broke); }
        }
        Ships.AddRange(all.Where(d => d.Fate != Rules.ShipFate.Waiting) /* they never came */.OrderByDescending(d => data[d.Class].LengthMm).ThenBy(d => d.Class, StringComparer.Ordinal).ThenBy(d => d.Id)); if (all.Length == 0) return; Worst = Ships.Where(d => d.Side != side && d.HullDamage > 0).MaxBy(d => d.HullDamage);
        // whose battle it was: whose guns took most of what the other side has lost, and what a ship does that no gun shows: it shoots down who comes, and lames who wants to leave
        long Score(SpaceDeed d) => d.HullDamage + d.Damage / 4 + d.Kills.Sum(k => (long)data[k].Cost) * 25 + d.Fighters * 220L + d.Engines * 260L + d.Shields * 120L; var task = first.Scene.Task; Best = Ships.Where(d => d.Side == (winner < 0 ? side : winner)).MaxBy(Score) /* the ships the task is about too, when they fought (QA-254) */; if (Best == null) return; if (Score(Best) == 0) { Best = null; return; }
        // a place that is taken was taken by the ship that stood there, whatever the others shot meanwhile ("It decided the battle: Jubilee, destroyed a Warrant" stood under "Your Hauler held it for 2 minutes"). rule: m7-space-battle §31.9
        if (second == null && first.Result?.Reason == Rules.SpaceEndReason.Task && task is { Kind: Rules.SpaceTaskKind.Hold, Place: { } place } && winner != task.Side && Ships.Where(d => d.Side == winner).MaxBy(d => first.Ships[d.Id].Holds) is { } stood) { Best = stood; int s = task.Ready / 10; Line = task.OneCount ? $"heard the last name{(stood.Hull < 0.995f ? $", with {Math.Max(1, (int)(stood.Hull * 100))}% of its hull left" : "")}." : $"stood at the {place.Name} for {(s % 60 == 0 ? $"{s / 60} min" : s < 60 ? $"{s} s" : $"{s / 60} min {s % 60} s")}{(stood.Hull < 0.995f ? $", with {Math.Max(1, (int)(stood.Hull * 100))}% of its hull left" : "")}."; return; }
        // whoever came for certain ships won by what was done to these: who shot their engines out, else who shot the hull off them, and not who shot most at their guards. rule: m7-space-battle §31.7
        if (second == null && first.Result?.Reason == Rules.SpaceEndReason.Task && task is { Kind: Rules.SpaceTaskKind.Escort } && winner != task.Side && Caught(first, task) is { } caught) { (Best, Line) = caught; return; }
        string you = Best.Side == side ? "your" : "the", its = Best.Class; var b = Best; string foes = b.Side == side ? "their" : "your";
        // who held the enemy off until the convoy was away has decided it, and all the more when it paid for it. rule: m7-space-battle §31.7
        if (task?.Side == winner && b.Gone && !task.Ships.Contains(b.Id)) { int held = Math.Max(1, (int)(first.Ships[b.Id].Tally.GoneAt * SpaceLog.Tenth - began)); Line = $"held them for {(held < 60 ? $"{held} s" : $"{held / 60} min {held % 60} s")} and is lost."; return; }
        // no shell of its own did it. rule: m7-space-battle §31.8
        if (second == null && first.Ships.FirstOrDefault(s => s.GaveUp) is { } gave && gave.DestroyedBy == b.Id && b.Kills.Count == 1) { Line = $"the {gave.Class.Name} gave up to it."; return; }
        // the biggest thing it did, also when somebody else fired the last shell: "took 92 of 100 of the Homeward's hull and destroyed a Grudge"
        if (b.Broke.OrderByDescending(x => data[x.Class].Cost).ThenByDescending(x => x.Of100).FirstOrDefault() is { Class: not null } most && b.Kills.All(k => data[k].Cost < data[most.Class].Cost)) { Line = $"took {most.Of100} of 100 of the {most.Class}'s hull{(b.Kills.Count > 0 ? $" and destroyed {SpaceDeed.Many(b.Kills)}" : "")}."; return; }
        Line = b.Kills.Count > 0 ? $"destroyed {SpaceDeed.Many(b.Kills)}{(b.Fighters > 1 ? $" and shot down {b.Fighters} squadrons" : "")}." : b.Fighters > 2 ? $"shot down {b.Fighters} squadrons." : b.Engines > 2 ? $"hit {foes} engines {b.Engines} times." : b.Shields > 1 ? $"broke {foes} shields {b.Shields} times." : $"did {b.Damage.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture)} damage, more than any other.";
    }

    (SpaceDeed, string)? Caught(Rules.SpaceBattle b, Rules.SpaceTask task)
    {
        if (task.Ships.Select(i => b.Ships[i]).LastOrDefault(s => s.Fate == Rules.ShipFate.OnField && s.EnginesOut) is { } lame)
        {
            // three Wasps and a Rake with an engine each: the Wasps did it, and the picture is that of the last one to hit
            var hits = b.EnginesShotBy(lame.Id); if (hits.GroupBy(i => b.Ships[i].Class.Name).OrderByDescending(g => g.Count()).ThenByDescending(g => hits.ToList().LastIndexOf(g.Last())).FirstOrDefault() is not { } most || Ships.FirstOrDefault(d => d.Id == most.Last()) is not { } shot) return null;
            int with = most.Distinct().Count() - 1, all = Rules.Flight.EnginesOut, shots = Math.Min(all, most.Count()); return (shot, $"shot out {(shots == all ? $"all {all}" : $"{shots} of the {all}")} engines of the {lame.Class.Name}{(with == 0 ? "" : $", with {(with == 1 ? $"another {shot.Class}" : $"{with} other {shot.Class}s")}")}.");
        }
        if (task.Ships.Length != 1) return null; var prey = b.Ships[task.Ships[0]]; if (Ships.Where(d => d.Side != task.Side).MaxBy(d => Took(b, b.Ships[d.Id], prey)) is not { } best || Took(b, b.Ships[best.Id], prey) is not (> 0 and var took)) return null;
        return (best, $"took {took} of 100 of the {prey.Class.Name}'s hull{(best.Kills.Contains(prey.Class.Name) ? " and destroyed it" : "")}.");
    }

    /// <summary>How many of a hundred of this ship's hull another one took, its squadrons counted with it: one number for the whole card (QA-258: 37 with its guns above, 63 with everything below).</summary>
    public static int Took(Rules.SpaceBattle b, Rules.SpaceShip by, Rules.SpaceShip from) => (int)Math.Min(99, 100 * Shot(b, by, from) / Math.Max(1, from.Class.HullMilli));
    static long Shot(Rules.SpaceBattle b, Rules.SpaceShip by, Rules.SpaceShip from) => b.Fighters.Where(f => Launched(b, f) == by.Id).Select(f => f.Id).Append(by.Id).Sum(i => b.HullShot(i, from.Id));
    /// <summary>
    /// The ship a squadron came with. Not <see cref="Rules.SpaceShip.Carrier"/>: whoever loses his mother ship lands on another one and belongs to that one from then on, and all he had done before went over with him. What the Hand Left, seed 2: the Barricade
    /// took 54 of 100 of the Edict and the news said so; it fell, its squadrons landed on an Ark, and the card counted the Edict for the Ark (the critic of 29 December).
    /// </summary>
    public static int Launched(Rules.SpaceBattle b, Rules.SpaceShip craft) => craft.Id < b.Ships.Count ? craft.Id : _starts.GetValue(b, b => [.. b.Scene.AllSquadrons.Select(q => q.Carrier)]) is var from && craft.Id - b.Ships.Count is var i && i < from.Length && from[i] >= 0 ? from[i] : craft.Carrier;
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Rules.SpaceBattle, int[]> _starts = new(); // the list is sorted anew whenever it is asked for
    /// <summary>
    /// Who destroyed this ship: whoever took the most of its hull, its squadrons counted with it, as the news says it, and not whose shell was the last one: "Your Rake: lost to the Decree" stood in the news and "Mandate, destroyed a Rake" on the card (QA-264).
    /// Of two that took as much the one with the last shell; one whose hull nobody took goes to the last shell too.
    /// </summary>
    public static int Killer(Rules.SpaceBattle b, Rules.SpaceShip dead)
    {
        int last = dead.DestroyedBy < b.Ships.Count ? dead.DestroyedBy : b.Fighters.FirstOrDefault(f => f.Id == dead.DestroyedBy) is { } craft ? Launched(b, craft) : -1; var by = b.Ships.Where(s => s.Side != dead.Side).Select(s => (s.Id, Of: Shot(b, s, dead))).OrderByDescending(s => s.Of).ThenByDescending(s => s.Id == last).ThenBy(s => s.Id).FirstOrDefault((Id: -1, Of: 0)); return by.Of > 0 ? by.Id : last;
    }

    static SpaceDeed Of(Rules.SpaceBattle b, Rules.SpaceShip s)
    {
        var own = b.Fighters.Where(f => Launched(b, f) == s.Id).ToArray(); var ids = own.Select(f => f.Id).Append(s.Id).ToHashSet(); var d = new SpaceDeed { Class = s.Class.Name, Side = s.Side, Id = s.Id, Fate = s.Fate, GaveUp = s.GaveUp, Armoured = s.Class.Armoured, Hull = Math.Max(0, s.Hull) / (float)Math.Max(1, s.Class.HullMilli), Wings = own.Length, WingsLeft = own.Count(f => f.Fate != Rules.ShipFate.Destroyed) };
        foreach (var x in own.Append(s)) { d.Damage += (x.Tally.HullDone + x.Tally.ShieldDone) / 1000; d.HullDamage += x.Tally.HullDone / 1000; d.Engines += x.Tally.EngineHits; d.Shields += x.Tally.ShieldsBroken; d.Torpedoes += x.Tally.Torpedoes; }
        d.Fighters = b.Fighters.Count(f => f.Side != s.Side && ids.Contains(f.DestroyedBy)); var fell = b.Ships.Where(o => o.Side != s.Side && o.Fate == Rules.ShipFate.Destroyed).Select(o => (Ship: o, By: Killer(b, o))).ToArray(); d.Kills.AddRange(fell.Where(f => f.By == s.Id).Select(f => f.Ship.Class.Name));
        foreach (var (dead, by) in fell) if (by != s.Id && Took(b, s, dead) is >= 50 and var share) d.Broke.Add((dead.Class.Name, share));
        if (d.Gone && Killer(b, s) is >= 0 and var by1 && b.Ships.FirstOrDefault(o => o.Id == by1)?.Class.Name is { } cls) d.By = b.Ships.Count(o => o.Side != s.Side && o.Class.Name == cls) == 1 ? $"the {cls}" : SpaceDeed.Many([cls]);
        return d;
    }
}
