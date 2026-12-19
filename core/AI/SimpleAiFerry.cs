using Praedra.Core.Clock;
using Praedra.Core.Construction;
using Praedra.Core.Economy;
using Praedra.Core.Fleets;

namespace Praedra.Core.AI;

/// <summary>
/// FerryShips (Rooster 2026-12-18, #636): the Collective carries regiments in its own troop ships to the held worlds its supply network does not
/// join to a training yard (rule: m6-supply-network §N-6: "when none is, the unit is trained at the nearest yard and waits for a ship (AI
/// transport work: AI trainers)"). No cheat: the ferries are ordinary transports, the regiments are trained, loaded, flown and landed by the
/// same orders a player gives. Params in SimpleAiParams.Collective.cs.
/// </summary>
public sealed partial class SimpleAi
{
    /// <summary>FerryShips for the Collective, HandFerryShips for the Hand: the side's own, never the advisor's, and only while the supply network is on.</summary>
    private bool FerryOn => FerryCount > 0 && !_advisor && _h.Network.On;

    /// <summary>How many ferries the side keeps: FerryShips (Collective), HandFerryShips (Hand). rule: ai tuning, SimpleAiParams.HandFerryShips.</summary>
    private int FerryCount => _side == Side.Collective ? _p.FerryShips : _p.HandFerryShips;

    /// <summary>Some training yard of the side reaches the world through the supply network (regiments travel there alone). rule: m6-supply-network §N-6.</summary>
    private bool YardReaches(string world) =>
        YardSystems(YardFamily.Training).Any(t => _h.Construction.NetworkAllows(_side, ObjectCategory.Regiment, t, world));

    /// <summary>A lone troop ship of the side (one transport, no squadrons): a pile's transports are merged with its warships, so never one.</summary>
    private bool IsFerryShape(Fleet f) =>
        f.Side == _side && f.Ships.Count == 1 && f.Squadrons.Count == 0 && _h.Economy.Find(f.Ships[0]) is { } o && o.Class == _p.Transport(_side)
        && !AtOrBoundFor(f, Rally()) // a lone transport at the rally or flying there is an invasion transport (Ponytail on #638): never a ferry
        && _h.Troops.RegimentsAboard(f).All(r => FerryLoaded(r.Regiment.Id)); // empty, or carrying only what a ferry loaded (Ponytail on #643)

    /// <summary>Did one of the side's ferries load this regiment (AiMemory.FerryRegiments).</summary>
    private bool FerryLoaded(int regiment) => _mem.FerryRegiments is { } l && l.BinarySearch(regiment) >= 0;

    /// <summary>
    /// Keep AiMemory.FerryRegiments to regiments still aboard a ship (a landed, lost or never-loaded one drops out), ascending; null when empty.
    /// Called once a day before the ferries plan. rule: m6-supply-network §N-6.
    /// </summary>
    private void PruneFerryRegiments()
    {
        if (_mem.FerryRegiments is not { } l) return;
        l.RemoveAll(id => _h.Economy.Find(id) is not { } o || o.AboardShip == 0);
        if (l.Count == 0) _mem.FerryRegiments = null;
    }

    private void NoteFerryLoad(IEnumerable<int> regiments)
    {
        var l = _mem.FerryRegiments ??= new();
        foreach (var id in regiments) { int i = l.BinarySearch(id); if (i < 0) l.Insert(~i, id); }
    }

    /// <summary>The fleet stands at the system or is flying to it.</summary>
    private static bool AtOrBoundFor(Fleet f, string? system) =>
        system != null && (f.At == system || (f.Transit != null && f.Transit.Path[^1] == system));

    /// <summary>The ferries: lone troop ships away from the rally (a ferry is ordered at its own yard), lowest fleet id first, up to FerryCount.</summary>
    private List<Fleet> Ferries() => S.Fleets.Values.Where(IsFerryShape).OrderBy(f => f.Id).Take(FerryCount).ToList();

    /// <summary>
    /// The worlds the ferries serve and the regiments each still needs: held worlds no training yard reaches, short of their garrison (regiments
    /// in training for them and aboard a ferry flying there counted), and the rally when no yard reaches it (InvasionReadyAtRally: its invasion
    /// regiments; the Hand's only with HandFerryRally). Worlds with an enemy fleet seen on them are left until it goes (a troop ship is unarmed), and the
    /// Hand's skip worlds shelled lately (HandFerryShelledDays). Ordinal order.
    /// </summary>
    private List<(string World, int Need, bool Rally)> FerryNeeds()
    {
        if (_ferryNeeds != null) return _ferryNeeds;
        var list = new List<(string, int, bool)>();
        if (!FerryOn) return _ferryNeeds = list;
        var pending = PendingRegiments();
        var inbound = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var f in Ferries())
            if (f.Transit != null) inbound[f.Transit.Path[^1]] = inbound.GetValueOrDefault(f.Transit.Path[^1]) + _h.Troops.RegimentsAboard(f).Count;
        var rally = Rally();
        var shelled = _side == Side.Hand && _p.HandFerryShelledDays > 0
            ? EnemyBombardmentsSince(Today - _p.HandFerryShelledDays).Where(n => n.System != null).Select(n => n.System!).ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
        foreach (var s in HeldSystems().OrderBy(s => s, StringComparer.Ordinal))
        {
            if (s == rally || YardReaches(s) || Threats().ContainsKey(s)) continue;
            if (shelled.Contains(s)) continue; // rule: ai tuning, SimpleAiParams.HandFerryShelledDays
            int need = RegimentsToOrder(s, pending.GetValueOrDefault(s)) - inbound.GetValueOrDefault(s);
            if (need > 0) list.Add((s, need, false));
        }
        if (rally != null && (_side == Side.Collective || _p.HandFerryRally) && _p.InvasionReadyAtRally && !YardReaches(rally) && !Threats().ContainsKey(rally)) // HandFerryRally: the Hand's rally only when on
        {
            // aboard ships at the rally or flying there, not aboard any ship anywhere (Ponytail on #638)
            int have = S.Fleets.Values.Where(f => f.Side == _side && AtOrBoundFor(f, rally)).OrderBy(f => f.Id).Sum(f => _h.Troops.RegimentsAboard(f).Count)
                + SpareRegimentsAt(rally);
            int need = _p.InvasionRegimentTarget - have - pending.GetValueOrDefault(rally).N;
            if (need > 0) list.Add((rally, need, true));
        }
        return _ferryNeeds = list;
    }
    private List<(string World, int Need, bool Rally)>? _ferryNeeds;

    /// <summary>Where the ferries load: held worlds with spare regiments (never the rally, whose spares are the piles', nor a world the ferries serve nor the Hearth's next world).</summary>
    private List<(string World, List<int> Spares)> FerrySources()
    {
        var needs = FerryNeeds().Select(n => n.World).ToHashSet(StringComparer.Ordinal);
        var rally = Rally();
        var list = new List<(string, List<int>)>();
        foreach (var s in HeldSystems().OrderBy(s => s, StringComparer.Ordinal))
        {
            if (s == rally || needs.Contains(s) || Threats().ContainsKey(s)) continue;
            var spare = SpareRegimentIds(s).Where(id => !_loading.Contains(id)).ToList();
            if (spare.Count > 0) list.Add((s, spare));
        }
        return list;
    }

    /// <summary>
    /// Production: when the spare regiments standing at the sources and those in training to stay at their yard fall short of the ferries' work,
    /// one batch (GarrisonBatch) trains at the free training yard nearest the neediest world, to stay there for a ferry. rule: m6-supply-network §N-6.
    /// </summary>
    private void PlanFerryTraining()
    {
        if (!FerryOn) return;
        var needs = FerryNeeds();
        int want = needs.Sum(n => n.Need);
        if (want <= 0) return;
        int ready = FerrySources().Sum(s => s.Spares.Count);
        var pending = PendingRegiments();
        foreach (var t in YardSystems(YardFamily.Training)) // queued to stay at their yard, above the yard world's own garrison need
            ready += Math.Max(0, pending.GetValueOrDefault(t).N - RegimentsToOrder(t, default));
        if (ready >= want) return;
        var (world, _, rally) = needs.OrderByDescending(n => n.Need).ThenBy(n => n.World, StringComparer.Ordinal).First();
        string cls = rally ? InvasionClass() : GarrisonClass(world);
        if (!Available(cls)) return;
        int count = Math.Min(want - ready, _p.GarrisonBatch);
        if (Budget < count * Maint(cls)) return;
        string? yard = null; int bt = int.MaxValue;
        foreach (var t in YardSystems(YardFamily.Training))
        {
            if (!CanOrderAt(t, YardFamily.Training)) continue;
            int ticks = Ticks(t, world, UnratedSpeed);
            if (ticks < bt) { bt = ticks; yard = t; }
        }
        if (yard == null) return;
        long seq = _h.Construction.SubmitBuild(_side, yard, YardFamily.Training, cls, count, null);
        Note(seq, "Build", $"{count} x {cls} at {yard} for {world} (ferry)");
        _busy.Add((yard, YardFamily.Training));
        _plannedLoad += count * Maint(cls);
    }

    /// <summary>
    /// Military: each idle ferry with regiments aboard lands them on the world it serves or flies to the nearest world still in need; an empty
    /// one loads spares at a source (as many as the needs and its room take) or flies to the nearest source. Returns the ferries' ids (the caller
    /// leaves them out of the piles). rule: m6-supply-network §N-6; m3-troops-and-special-forces (load and unload).
    /// </summary>
    private HashSet<int> PlanFerries(List<Fleet> idle)
    {
        PruneFerryRegiments();
        var ferries = Ferries();
        var ids = new HashSet<int>(ferries.Select(f => f.Id));
        var needs = FerryNeeds().ToDictionary(n => n.World, n => n.Need, StringComparer.Ordinal);
        var idleIds = new HashSet<int>(idle.Select(f => f.Id));
        foreach (var f in ferries)
        {
            if (!idleIds.Contains(f.Id) || f.At == null) continue;
            string at = f.At;
            var aboard = _h.Troops.RegimentsAboard(f).Select(r => r.Regiment.Id).ToList();
            int speed = _h.Fleets.SpeedOf(f);
            if (aboard.Count > 0)
            {
                if (Held(at) && needs.TryGetValue(at, out int here) && here > 0)
                {
                    var drop = aboard.Take(here).ToList();
                    long seq = _h.Troops.SubmitUnload(_side, f.Id, drop);
                    Note(seq, "UnloadRegiments", $"{drop.Count} off fleet {f.Id} at {at} (ferry)");
                    needs[at] = here - drop.Count;
                    continue;
                }
                var to = needs.Where(kv => kv.Value > 0).Select(kv => kv.Key).OrderBy(s => Ticks(at, s, speed)).ThenBy(s => s, StringComparer.Ordinal).FirstOrDefault();
                if (to != null && Move(f, to)) { needs[to] = Math.Max(0, needs[to] - aboard.Count); continue; }
                if (!Held(at) && Capital() is { } home) Move(f, home); // its world fell on the way: home with the cargo
                continue;
            }
            int want = needs.Values.Where(v => v > 0).Sum();
            if (want <= 0) continue;
            var sources = FerrySources();
            var src = sources.FirstOrDefault(s => s.World == at);
            if (src.World != null)
            {
                int take = Math.Min(Math.Min(src.Spares.Count, _h.Fleets.FreeTroopSlots(f)), want);
                if (take <= 0) continue;
                var load = src.Spares.Take(take).ToList();
                _loading.UnionWith(load);
                NoteFerryLoad(load);
                long seq = _h.Troops.SubmitLoad(_side, f.Id, load);
                Note(seq, "LoadRegiments", $"{take} onto fleet {f.Id} at {at} (ferry)");
                continue;
            }
            var go = sources.Select(s => s.World).OrderBy(s => Ticks(at, s, speed)).ThenBy(s => s, StringComparer.Ordinal).FirstOrDefault();
            if (go != null) Move(f, go);
        }
        return ids;
    }

    /// <summary>
    /// CutOffTrainingYards: a training facility for the side's critical world (the Collective's Hearth, the Hand's capital) when the supply network
    /// joins no training yard to it, its garrison is short and fewer than CutOffTrainingYards stand or are queued there, so its garrison trains on the spot; null otherwise. Facilities are built
    /// where a construction yard sends them, the network gates only units travelling alone. rule: m6-supply-network §N-2, §N-6.
    /// </summary>
    private (FacilityKind, string)? CutOffTrainingChoice(string from)
    {
        if (_p.CutOffTrainingYards <= 0 || _advisor || !_h.Network.On) return null;
        // under fog the Collective's Hearth is safe by hiding: yards on its world show the Hand where it is (Hard MedE mirror 5001-5128, 3000 days:
        // Hearths lost 58 -> 67 with them, paired 13 lost vs 4 saved, every lost Hearth with 0 regiments), so a fogged Collective never gets them; only a fog-off Collective (tests) and the Hand do
        if (_side == Side.Collective && _view != null) return null;
        if (CriticalSystem() is not { } w || !Held(w) || YardReaches(w) || RegimentsToOrder(w) <= 0) return null; // only while its garrison is short
        if (_h.Economy.ObjectsAt(w).Count(o => IsYardClass(o, YardFamily.Training)) >= _p.CutOffTrainingYards) return null;
        if (_h.Support.IsUprising(w) || _h.Economy.FreeEnergy(w) - _reservedEnergy.GetValueOrDefault(w) < 1) return null;
        if (Ticks(from, w, UnratedSpeed) == int.MaxValue) return null;
        var kind = TrainingKind();
        if (!Available(FacilityKinds.ClassName(kind)) || !Affordable(kind)) return null;
        return (kind, w);
    }
}
