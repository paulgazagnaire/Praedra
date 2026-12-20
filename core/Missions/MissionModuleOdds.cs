using Praedra.Core.Characters;
using Praedra.Core.Clock;
using Praedra.Core.Economy;
using Praedra.Core.Fog;

namespace Praedra.Core.Missions;

/// <summary>
/// A mission's odds for the Mission window (Paul 2026-12-20: "a word with a range"): the chance that one try succeeds and the team is not caught,
/// as a range, read from what the side can know. <see cref="GuardsKnown"/> is false when the side has never looked at the target (the guards are
/// then left out and <see cref="Low"/> is 0). <see cref="Guards"/> is the number of guards in the side's picture, <see cref="SeenDay"/> the day
/// of that picture (null: the target is the side's own, or has no picture).
/// </summary>
public sealed record MissionOdds(int Low, int High, bool GuardsKnown, int Guards, int? SeenDay);

/// <summary>The Mission window's odds estimate (screens only: no rule reads it, and it draws nothing).</summary>
public sealed partial class MissionModule
{
    /// <summary>
    /// An enemy skill the side cannot see (a guard's commander's espionage, a target leader's combat) is taken at both ends of this range.
    /// DEFAULT (UI designer 2026-12-20, Mission window odds): 0 to 60, a strong leader's skill.
    /// </summary>
    public const int OddsUnknownSkillHigh = 60;

    /// <summary>
    /// The estimate for <paramref name="o"/>, or null when it has no odds (the order is refused, or Train Talent, which rolls Talent, not success).
    /// Built on the side's picture of the target (m5-fog-and-hq §N8), never on the truth of the enemy:
    /// <list type="bullet">
    /// <item>one try's success: each team member's table chance (§2 step 2: one draw each, any success counts), or the best member's capped roll
    /// for a key target; Reconnaissance always succeeds; Research rolls the skill itself. The target leader's combat is unknown: 0 to
    /// <see cref="OddsUnknownSkillHigh"/>. Support comes from the picture.</item>
    /// <item>not caught: the job check's guards as last seen (§3 Guards: the other side's special forces on its planet, the capital ships of its
    /// fleets in orbit; regiments aboard are not in a picture and not counted), each either distracted by the best decoy (§3 decoy pass) or
    /// missing the team (§3 detection walk); an orbit guard's commander's espionage is unknown, 0 to <see cref="OddsUnknownSkillHigh"/>.</item>
    /// </list>
    /// Left out, as hidden rules: Talent sensing, betrayal, the checks on leaving and arriving. rule: m5-missions §2, §3 (read only).
    /// </summary>
    public MissionOdds? Odds(StartMissionOrder o, SystemPicture? picture)
    {
        var (reason, plan) = Validate(o);
        if (reason != null || plan is not { } p || o.Kind == MissionKind.TrainTalent) return null;
        var rec = Data.Get(o.Kind);
        var m = new MissionGroup
        {
            Kind = o.Kind, Side = o.Side, Characters = p.Chars.OrderBy(x => x).ToList(), SpecialForces = p.Sfs.OrderBy(x => x).ToList(),
            DecoyCharacters = p.DChars.OrderBy(x => x).ToList(), DecoySpecialForces = p.DSfs.OrderBy(x => x).ToList(),
            Home = p.Home, Target = p.Target, TargetCharacter = p.CharTarget ? o.TargetCharacter : null, Facility = p.Facility,
        };
        var team = Team(m);
        if (team.Count == 0) return null;

        // one try's success, at the two ends of what the side can't see
        int? support = SupportSeen(o.Side, p.Target, picture);
        int? defences = m.Kind == MissionKind.BurnTheBooks ? BooksDefencesSeen(o.Side, p.Target, picture) : 0;
        int Try(int targetCombat)
        {
            if (m.Kind == MissionKind.Reconnaissance) return 100;
            var research = ResearchSkill(m.Kind);
            bool key = IsKeyTarget(m.Kind, m.TargetCharacter, out int cap), books = m.Kind == MissionKind.BurnTheBooks;
            var table = rec.Table != null ? Data.Table(rec.Table) : null;
            int InputOf(Agent a) => research is Skill rs ? (a.C is { } c ? _ch.EffectiveSkill(c, rs) : 0) : SeenInput(m, a, support, targetCombat, defences ?? 0);
            if (key || books)
            {
                if (books && !BooksTalentMet(team)) return 0;
                int best = team.Max(InputOf);
                return Math.Min(Lookup(table!, best), books ? Params.BooksCapPercent : cap);
            }
            // any member's success counts: 1 - the product of the misses, kept in millionths so a team of any size cannot overflow
            long miss = 1_000_000;
            foreach (var a in team)
            {
                int x = InputOf(a);
                int chance = Math.Clamp(research != null ? x : Lookup(table!, x), 0, 100);
                miss = miss * (100 - chance) / 100;
            }
            return (int)(100 - miss / 10_000);
        }
        bool leader = m.Kind is MissionKind.Abduction or MissionKind.Assassination;
        int tryHigh = Try(0), tryLow = leader ? Try(OddsUnknownSkillHigh) : defences == null ? 0 : tryHigh;   // unseen defences: the low end is 0

        // not caught: the guards as last seen
        if (!rec.GuardChecks || !rec.Foilable || _fleets.OwnerOf(p.Target) == o.Side && !EnemyFleetsSeen(o.Side, p.Target, picture))
            return new MissionOdds(tryLow, tryHigh, true, 0, null);
        if (picture == null) return new MissionOdds(0, tryHigh, false, 0, null);
        var (planet, orbit) = GuardsSeen(o.Side, p.Target, picture);
        int avg = team.Sum(a => a.Espionage) / team.Count, sfs = team.Count(a => !a.IsCharacter);
        int bestDecoy = Decoys(m).Select(a => a.Espionage).DefaultIfEmpty(-1).Max();
        int Pass(int detection, int officerEsp)
        {
            int caught = FoilChance(DetectionX(avg, detection, sfs, officerEsp));
            int decoyed = bestDecoy < 0 || Data.DecoyTable == null ? 0 : Math.Clamp(Lookup(Data.DecoyTable, DecoyX(bestDecoy, detection, officerEsp)), 0, 100);
            return decoyed + (100 - decoyed) * (100 - Math.Clamp(caught, 0, 100)) / 100;   // distracted, or not seen
        }
        int Free(int officerEsp)
        {
            long free = 100;
            foreach (var _ in Enumerable.Range(0, planet)) free = free * Pass(0, 0) / 100;   // §3 Guards: a special force has no detection, no officer
            foreach (int det in orbit) free = free * Pass(det, officerEsp) / 100;
            return (int)free;
        }
        int seen = new[] { picture.Ground?.Stamp, picture.Fleets?.Stamp }.Where(s => s != null).Select(s => s!.Value).DefaultIfEmpty(0).Max();
        return new MissionOdds(tryLow * Free(OddsUnknownSkillHigh) / 100, tryHigh * Free(0) / 100, true, planet + orbit.Count, seen > 0 ? seen : null);
    }

    /// <summary>The side's support at the target as its picture shows it (group B), or the truth for its own world; null when never seen.</summary>
    private int? SupportSeen(Side side, string target, SystemPicture? pic)
    {
        if (_fleets.OwnerOf(target) == side) return _eco.SupportOf(target, side);
        if (pic?.Owner is not { } b) return null;
        return side == Side.Collective ? b.Value.CollectiveSupport : 100 - b.Value.CollectiveSupport;
    }

    /// <summary>A member's table input as <see cref="Input"/>, with the support and the target's combat as the side sees them.</summary>
    private int SeenInput(MissionGroup m, Agent a, int? support, int targetCombat, int booksDefences)
    {
        int s = support ?? 50;
        switch (m.Kind)
        {
            case MissionKind.Diplomacy: return (s - (100 - s)) + (a.C is { } ac ? _ch.EffectiveSkill(ac, Skill.Diplomacy) : 0);
            case MissionKind.Abduction or MissionKind.Assassination: return a.Combat - targetCombat;
            case MissionKind.InciteUprising:
                if (Params.InciteInputMode == InciteInputMode.Documented) return (a.Leadership - (100 - s)) - s;
                return a.Leadership - (100 - s);
            case MissionKind.SubdueUprising: return ((100 - s) - s) + a.Leadership;
            case MissionKind.BurnTheBooks: return BooksInput(a.Combat, a.Espionage, booksDefences);   // the defences as seen, never BooksDefences (the truth)
            default: return Input(m, a);
        }
    }

    /// <summary>The Hand's defence facilities and shields at the target as the side's picture shows them (group C), the truth for its own world,
    /// or null when the side has never seen the target's facilities. rule: m5-missions §6b Success roll, m5-fog-and-hq §N8.</summary>
    private int? BooksDefencesSeen(Side side, string target, SystemPicture? pic)
    {
        if (_fleets.OwnerOf(target) == side) return BooksDefences(target);
        if (pic?.Facilities?.Value is not { } fac) return null;
        if (FacilityFamily == null || pic.Owner?.Value.Owner != Side.Hand) return 0;
        return fac.Where(kv => FacilityFamily(kv.Key) != 0).Sum(kv => kv.Value);
    }

    private bool EnemyFleetsSeen(Side side, string target, SystemPicture? pic) =>
        _fleets.OwnerOf(target) == side
            ? _game.State.Fleets.Values.Any(f => f.At == target && f.Side != side && f.Ships.Count > 0)
            : pic?.Fleets?.Value.Any(f => f.Side != side && f.ShipCount > 0) == true;

    /// <summary>The job check's guards in the side's picture: the other side's special forces on its planet, and each capital ship's detection in
    /// the other side's fleets there. rule: m5-missions §3 Guards.</summary>
    private (int Planet, List<int> Orbit) GuardsSeen(Side side, string target, SystemPicture pic)
    {
        Side e = Other(side);
        int planet = 0;
        if (pic.Owner?.Value.Owner == e && pic.Ground?.Value is { } ground)
            planet = ground.Where(g => g.Side == e).SelectMany(g => g.Units).Where(kv => _troops.Data.SpecialForce(kv.Key) != null).Sum(kv => kv.Value);
        var orbit = new List<int>();
        if (pic.Fleets?.Value is { } fleets)
            foreach (var f in fleets.Where(f => f.Side == e))
                foreach (var (cls, n) in f.Ships)
                    if (_fleets.ClassNamed(cls) is { IsCapital: true } k) orbit.AddRange(Enumerable.Repeat(k.Detection, n));
        return (planet, orbit);
    }
}
