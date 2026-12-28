using Praedra.Core.Clock;
using Praedra.Core.Economy;
using Praedra.Core.Fleets;

namespace Praedra.Core.AI;

/// <summary>
/// The Collective commander's later plans (AI trainer "Rooster", from 2026-11-27; design specs/engine/ai-notes/2026-11-26-adaptive-commander.md
/// §3). Each plan is a switch in SimpleAiParams.Collective.cs, off by DEFAULT. rule: ai tuning.
/// </summary>
public sealed partial class SimpleAi
{
    // ================================================================== Neutralise (plan 11)

    private bool NeutraliseOn => _p.Neutralise && _side == Side.Collective;

    /// <summary>
    /// A Hand world the pile can shell bare (Neutralise): seen enemy-held, Collective support seen at NeutraliseMinSupport or more, 1 to
    /// NeutraliseMaxDefenders regiments believed there, no enemy fleet seen, the pile's bombardment power above the shields seen (m3-bombardment
    /// §2: hits = P - S), and fewer than NeutraliseShellsPer30Days shellings of it lately. rule: m2-control-and-capture §Control (no regiments:
    /// support decides, 60 joins, 41 to 59 neutral).
    /// </summary>
    private bool ShakeTarget(string system, int power, bool wreck = false)
    {
        if (!NeutraliseOn || power <= 0 || !IsEnemyHeld(system) || GunsForbidShelling(system)) return false; // HeavyGunsSense
        if (SupportSeen(system) is not int sup || sup < _p.NeutraliseMinSupport) return false;
        int d = DefendersAt(system);
        if (d < 1 || d > _p.NeutraliseMaxDefenders) return false;
        if (TargetFleetsAt(system).Count > 0) return false;
        return ShieldsBeaten(system, power, wreck) && RecentBombardments(system) < _p.NeutraliseShellsPer30Days;
    }

    /// <summary>The fleets' combined bombardment power (m3-bombardment §1: the fleets of one side at a system shell together).</summary>
    private int ShellPower(IEnumerable<Fleet> fleets) => fleets.Sum(x => _h.Bombardment.Power(x));

    /// <summary>
    /// Neutralise in PickTarget: a world it can shell bare, worth a plain invasion target there times NeutraliseFrontPercent inside a Neutralise
    /// front, NeutraliseElsewherePercent elsewhere (0 = not a target). Needs no troops aboard: no landing follows.
    /// </summary>
    private long NeutraliseScore(Praedra.Core.Map.StarSystem sys, int power, int ticks, bool wreck = false)
    {
        string s = sys.Name;
        if (s == WinTarget() || !ShakeTarget(s, power, wreck)) return 0;
        int pct = CampaignOf(sys) is { Plan: AiFrontPlan.Neutralise } ? _p.NeutraliseFrontPercent : _p.NeutraliseElsewherePercent;
        if (pct <= 0) return 0;
        var slots = SlotsSeen(s);
        if (!slots.Populated) return 0;
        long value = (20 + slots.Energy + 2L * slots.Raw + 2L * FacilitiesAt(s)) * PlanLike(sys) / 100;
        return value * pct / 100 * 1000 / (ticks + 20);
    }

    /// <summary>
    /// Neutralise at the target: the fleets here shell the garrison (Military) while the world fits ShakeTarget; true when the order went in
    /// (or another fleet here already shells it today). Never the game-winning system (a neutral Charter counts for nothing). A world below 60
    /// support that the troops aboard could take now is left to the landing (shelled bare it would only go neutral, Ponytail on #416); at 60 or
    /// more the shelling is preferred, since the world then joins with no garrison to leave behind.
    /// </summary>
    private bool ShakeHere(Fleet f, string at, List<Fleet> mineHere, int aboard, int defenders)
    {
        if (!NeutraliseOn || _h.Bombardment.Power(f) <= 0 || at == WinTarget() || !ShakeTarget(at, ShellPower(mineHere))) return false;
        if (aboard >= 1 && aboard >= Need(defenders) && SupportSeen(at) is int sup && sup < Praedra.Core.Control.ControlModule.JoinSupport) return false;
        if (CampaignAt(at) is not { Plan: AiFrontPlan.Neutralise } && _p.NeutraliseElsewherePercent <= 0) return false;
        if (mineHere.Any(x => x.Id < f.Id && _h.Bombardment.Power(x) > 0 && _h.Bombardment.HasPending(x.Id))) return true; // one shelling a day per world is enough
        long seq = _h.Bombardment.SubmitBombard(_side, f.Id, at, Praedra.Core.Defenses.BombardCategory.Military);
        Note(seq, "Bombard", $"fleet {f.Id} shells the garrison of {at} bare (Neutralise)", at);
        return true;
    }

    /// <summary>
    /// Neutralise's fit for a new front in the sector (PickFrontPlan): 60 per Hand world there it could shell bare, as the picture shows it
    /// (support and regiments; no pile is at hand, so any shield seen rules the world out).
    /// </summary>
    private long NeutraliseFit(string sector)
    {
        long n = 0;
        foreach (var sys in _h.Data.Galaxy.Systems)
        {
            if (!InFront(sys, sector) || Destroyed(sys.Name) || !IsEnemyHeld(sys.Name) || !SlotsSeen(sys.Name).Populated) continue;
            if (ShieldStrengthSeen(sys.Name) > 0 || SupportSeen(sys.Name) is not int sup || sup < _p.NeutraliseMinSupport) continue;
            int d = DefendersAt(sys.Name);
            if (d >= 1 && d <= _p.NeutraliseMaxDefenders) n++;
        }
        return 60 * n;
    }

    // ================================================================== Refit away (keeps the navy renewing while Neutralise shells)

    /// <summary>RefitAway: a fleet on a world the side does not hold may lose a weak warship to the refit when no enemy fleet is seen there,
    /// no regiment is aboard, no landing of it is pending (m3-assault: the troops aboard need their ships) and the ship itself carries nothing
    /// (a scrapped ship sets its squadrons and special forces down where it stands, which away from home is enemy ground; Ponytail #421).
    /// rule: ai tuning, SimpleAiParams.RefitAway.</summary>
    private bool RefitAwayOk(Fleet f, int ship) => _p.RefitAway && _h.Economy.ObjectsAboard(ship).Count == 0 && !_h.Assault.HasPending(f.Id)
        && EnemyFleetsAt(f.At!).Count == 0 && _h.Troops.RegimentsAboard(f).Count == 0;

    // ================================================================== Heavy guns sense (Covenant batteries fire back, B7-bombardment §4)

    private bool HeavyGunsOn => _p.HeavyGunsSense && _side == Side.Collective;

    /// <summary>
    /// The heavy-cannon batteries (Covenant family) at a system not held, as the side sees them: no fog, the truth; fog, the facilities picture
    /// (group C; none when never seen). These are the batteries whose return fire destroys shelling ships (B7-bombardment §4: heavy cannon eats
    /// the shields then the hull; a Lien's ion only grounds a ship).
    /// </summary>
    internal int HeavyGunsSeen(string system)
    {
        if (_view == null)
            return _h.Defenses.DefensesOf(system).Count(d => d.Class.Family == Praedra.Core.Defenses.BombardmentModule.CovenantFamily);
        var fac = WallsSeen(system);
        int n = 0;
        if (fac != null)
            foreach (var (cls, count) in fac.Value)
                if (_h.Data.Defenses.TryGetClass(cls, out var c) && c.Family == Praedra.Core.Defenses.BombardmentModule.CovenantFamily) n += count;
        // fog: an own ship lost to heavy cannon there since the last look (GunsFelt, within ShieldsFeltDays) means one gun at least
        if (n == 0 && _p.ShieldsFeltDays > 0 && NotesSince(AiNoteKind.GunsFelt, Today - _p.ShieldsFeltDays).Any(x => x.System == system && (fac == null || x.Day > fac.Stamp)))
            n = 1;
        return n;
    }

    /// <summary>HeavyGunsSense: the side shells this world only to win the game there (a raid, a Neutralise or a garrison shelling elsewhere
    /// costs one ship per heavy gun a day). rule: ai tuning, SimpleAiParams.HeavyGunsSense.</summary>
    internal bool GunsForbidShelling(string system) => HeavyGunsOn && system != WinTarget() && HeavyGunsSeen(system) > 0;

    // ================================================================== Hearth walls (the best shields and heavy guns on the Hearth's world)

    private bool HearthWallsOn => _p.HearthCovenants > 0 && _side == Side.Collective && _view != null && !_advisor;

    // HearthWalls: wall pieces ordered today, by kind (reset each day with the other day scratch; lookups only)
    private readonly Dictionary<FacilityKind, int> _hearthOrdered = new();

    /// <summary>The Hearth's world while it stands on a held one (the Collective's own HQ, m5-fog-and-hq §N5); else null.</summary>
    private string? HearthWorld() => _view?.KnownHq?.System is { } hq && Held(hq) ? hq : null;

    /// <summary>The side's own defence facilities at the system by kind: finished and building (unfinished objects there).</summary>
    private Dictionary<FacilityKind, int> OwnDefenceKinds(string system)
    {
        var d = new Dictionary<FacilityKind, int>();
        foreach (var o in _h.Economy.ObjectsAt(system))
            if (o.Category == ObjectCategory.Facility && _h.Economy.OwnerOf(o) == _side && FacilityKinds.TryParse(o.Class, out var k)
                && k is FacilityKind.EscrowI or FacilityKind.EscrowII or FacilityKind.Lien150 or FacilityKind.CovenantII)
                d[k] = d.GetValueOrDefault(k) + 1;
        return d;
    }

    // ================================================================== FighterAnswer (Paul 2026-12-11)

    /// <summary>FighterAnswer: the Collective's, with fog (it answers only the line it has seen); never the advisor's.</summary>
    private bool FighterAnswerOn => _p.FighterAnswer && _side == Side.Collective && _view != null && !_advisor;

    /// <summary>
    /// FighterAnswer: the fighter with the best mean BattleScore (net price won per price fielded against the sighted line, fought to the end)
    /// in the bays of the side's own carriers, each class weighted by the bays it has in service; with no carrier yet, the buildable carrier
    /// with the most bays for its price. Ties: the first by name. Null when there is no fighter or no carrier. rule: ai tuning,
    /// SimpleAiParams.FighterAnswer; m4-battle-new (the trial battles, own GameRng per battle).
    /// </summary>
    internal string? AnswerFighter()
    {
        var classes = _h.Fleets.ShipClasses;
        var weights = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var o in _h.Economy.Objects)
            if (o.Completed && o.Category == ObjectCategory.CapitalShip && o.Class != EconomyModule.HarvesterClass && _h.Economy.OwnerOf(o) == _side
                && classes.TryGetValue(o.Class, out var sc) && sc.FighterCapacity > 0)
                weights[o.Class] = weights.GetValueOrDefault(o.Class) + sc.FighterCapacity;
        if (weights.Count == 0)
        {
            var c = ShipClassNames(ObjectCategory.CapitalShip).Where(n => n != EconomyModule.HarvesterClass && classes[n].FighterCapacity > 0)
                .OrderByDescending(n => (double)classes[n].FighterCapacity / Math.Max(1, PriceOf(n))).ThenBy(n => n, StringComparer.Ordinal).FirstOrDefault();
            if (c == null) return null;
            weights[c] = 1;
        }
        long total = weights.Values.Sum(v => (long)v);
        string? best = null; double bs = double.NegativeInfinity;
        foreach (var f in ShipClassNames(ObjectCategory.Fighter))
        {
            double s = weights.Sum(kv => kv.Value * BattleScore(kv.Key, f)) / total;
            if (s > bs + 1e-9) { bs = s; best = f; }
        }
        return best;
    }

    /// <summary>Tests: the next wall piece the Hearth's world wants (HearthCovenants).</summary>
    internal FacilityKind? HearthWallPieceAt(string w) => HearthWallPiece(w);

    /// <summary>Tests: one day of the Hearth walls' room making, today's view.</summary>
    internal void PlanHearthWallsNow() { _view = _p.UseFog ? _h.Fog.ViewFor(_side) : null; _hearthOrdered.Clear(); PlanHearthWalls(); }

    /// <summary>
    /// HearthWalls: the next wall piece the Hearth's world lacks, counting today's orders: shields of the best class up to FortifyShields
    /// (m3-assault check 4: two forbid a landing; m3-bombardment §2: each absorbs its strength), then FortifyBatteries Lien-150s, then
    /// HearthCovenants Covenant IIs; null when it has them all. rule: ai tuning, SimpleAiParams.HearthCovenants.
    /// </summary>
    private FacilityKind? HearthWallPiece(string w)
    {
        var have = OwnDefenceKinds(w);
        int N(FacilityKind k) => have.GetValueOrDefault(k) + _hearthOrdered.GetValueOrDefault(k);
        var best = ShieldKind();
        if (N(best) < ShieldsWanted(w)) return best;
        if (N(FacilityKind.Lien150) < _p.FortifyBatteries) return FacilityKind.Lien150;
        if (Available(FacilityKinds.ClassName(FacilityKind.CovenantII)) && N(FacilityKind.CovenantII) < _p.HearthCovenants) return FacilityKind.CovenantII;
        return null;
    }

    /// <summary>
    /// HearthWalls, daily: on the Hearth's world, an older shield goes once FortifyShields shields of the best class are finished there (its slot
    /// and upkeep go to the walls); while a wall piece is still wanted and no energy slot is free, one mine or refinery there is scrapped to make
    /// room (the more plentiful of the two side-wide, then the lowest id); with none left, an Escrow I goes for an Escrow II while ShieldsWanted
    /// finished shields stay (QA-148). One scrap a day. rule: ai tuning, SimpleAiParams.HearthCovenants;
    /// m2-slots-and-resources (a facility takes an energy slot).
    /// </summary>
    private void PlanHearthWalls()
    {
        if (HearthWorld() is not { } w || _h.Support.IsUprising(w)) return;
        var eco = _h.Economy;
        var best = ShieldKind();
        var mine = eco.ObjectsAt(w).Where(o => o.Category == ObjectCategory.Facility && eco.OwnerOf(o) == _side).OrderBy(o => o.Id).ToList();
        int bestDone = mine.Count(o => o.Completed && o.Class == FacilityKinds.ClassName(best));
        if (best == FacilityKind.EscrowII && bestDone >= ShieldsWanted(w) && mine.FirstOrDefault(o => o.Class == FacilityKinds.ClassName(FacilityKind.EscrowI)) is { } old)
        {
            long sq = _h.Game.Submit(q => new ScrapObjectOrder(q, _side, old.Id));
            Note(sq, "Scrap", $"object {old.Id} ({old.Class} at {w}: the Hearth's walls are Escrow IIs now)", w);
            return;
        }
        // a piece the side cannot pay for now makes no room (else a broke side scraps a mine and builds it again, day after day)
        if (HearthWallPiece(w) is not { } piece || !Available(FacilityKinds.ClassName(piece)) || !Affordable(piece) || eco.FreeEnergy(w) >= 1) return;
        int mines = eco.Objects.Count(o => o.Category == ObjectCategory.Facility && o.Class == "Mine" && eco.OwnerOf(o) == _side);
        int refs = eco.Objects.Count(o => o.Category == ObjectCategory.Facility && o.Class == "Refinery" && eco.OwnerOf(o) == _side);
        string first = mines >= refs ? "Mine" : "Refinery", second = first == "Mine" ? "Refinery" : "Mine";
        var room = mine.FirstOrDefault(o => o.Class == first) ?? mine.FirstOrDefault(o => o.Class == second);
        // QA-148: no mine or refinery left and an Escrow II wanted: an older Escrow I goes, while the shields still finished there stay at
        // least ShieldsWanted (m3-assault check 4: two shields forbid a landing), else the walls stall half-upgraded for good
        if (room == null && piece == FacilityKind.EscrowII
            && mine.Count(o => o.Completed && (o.Class == FacilityKinds.ClassName(FacilityKind.EscrowI) || o.Class == FacilityKinds.ClassName(FacilityKind.EscrowII))) - 1 >= ShieldsWanted(w))
            room = mine.FirstOrDefault(o => o.Class == FacilityKinds.ClassName(FacilityKind.EscrowI));
        if (room == null) return;
        long seq = _h.Game.Submit(q => new ScrapObjectOrder(q, _side, room.Id));
        Note(seq, "Scrap", $"object {room.Id} ({room.Class} at {w}: room for the Hearth's {FacilityKinds.ClassName(piece)})", w);
    }

    // ================================================================== Wreck the shields (special forces aboard fleets, #412)

    private bool WreckShieldsOn => _p.WreckShields && _side == Side.Collective && _p.UseCharactersAndMissions && _h.Missions.Params.OrbitMissions;
    private bool RaidShieldsOn => _p.RaidShieldsSeen && _side == Side.Collective;

    /// <summary>
    /// The pile's shelling gets through the shields seen (m3-bombardment §2: hits = max(0, P - S)), or the shields are no bar because the pile
    /// carries Wreckers to sabotage them from orbit first (<paramref name="wreck"/>, WreckShields).
    /// </summary>
    private bool ShieldsBeaten(string system, int power, bool wreck) { int sh = ShieldStrengthSeen(system); return power > sh || (wreck && sh > 0); }

    /// <summary>
    /// RaidShieldsSeen: a raid (Civilian shelling) is worth it only where the pile's power gets through the shields seen, or the pile carries
    /// Wreckers (WreckShields). Off = raids ignore the shields (DEFAULT, the AI before 2026-11-27: a pile under the shields shelled for no hits).
    /// </summary>
    internal bool RaidShieldsOk(string system, int power, bool wreck) => !RaidShieldsOn || ShieldsBeaten(system, power, wreck);

    /// <summary>A free special force of a class that can sabotage (its mission bit in Sabotage's special-force mask, m5-missions §Special forces).</summary>
    private bool IsWrecker(EconObject o) => _h.Troops.Data.SpecialForce(o.Class) is { } k && (k.MissionBit & _h.Missions.Data.Get(Praedra.Core.Missions.MissionKind.Sabotage).SpecialForceMask) != 0;

    /// <summary>The Wreckers aboard the fleets, out on a mission or not (m5-missions §Spying from orbit 1: a team out keeps its seat).</summary>
    private List<EconObject> WreckersAboard(IEnumerable<Fleet> fleets) =>
        fleets.SelectMany(x => _h.Missions.SpecialForcesAboard(x)).Where(IsWrecker).OrderBy(o => o.Id).ToList();

    /// <summary>WreckShields: the pile carries a Wrecker not out on a mission (it can be launched at the target).</summary>
    private bool PileWrecks(IEnumerable<Fleet> fleets) => WreckShieldsOn && WreckersAboard(fleets).Any(o => !_h.Missions.IsSpecialForceBusy(o.Id));

    /// <summary>
    /// WreckShields at the target, before any shelling or landing: the shields seen there stop what the fleets here came for (their power does
    /// not beat them, or two or more generators forbid the landing, m3-planetary-defenses), no enemy fleet is seen, and Wreckers ride the
    /// fleets here. One Wrecker is launched from orbit on a Sabotage (m5-missions §Spying from orbit 2 and 3: no travel, half the spot chance;
    /// §6 Sabotage, DefencesFirst: a shield or battery falls) and the fleets wait while one is out. True when the fleets wait (an order went
    /// in today, or a Wrecker is out). With no Wrecker left, or none that may start, false: the usual choices follow.
    /// </summary>
    private bool WreckHere(Fleet f, string at, List<Fleet> mineHere, int aboard)
    {
        if (!WreckShieldsOn || !IsEnemyHeld(at)) return false;
        int sh = ShieldStrengthSeen(at);
        // HeavyGunsSense: the Wreckers take the heavy guns out before any shelling (defences first); a fleet that can land at once needs no shelling
        bool guns = HeavyGunsOn && HeavyGunsSeen(at) > 0 && !(aboard >= 1 && aboard >= Need(DefendersAt(at)) && !AssaultForbiddenSeen(at));
        if (!guns && (sh <= 0 || (ShellPower(mineHere) > sh && !(aboard > 0 && AssaultForbiddenSeen(at))))) return false;
        var mi = _h.Missions;
        var all = WreckersAboard(mineHere);
        if (all.Count == 0) return false;
        if (all.Any(o => mi.IsSpecialForceBusy(o.Id))) return true; // one is out: wait for its end
        if (_wreckDay != Today) { _wreckDay = Today; _wreckAt.Clear(); }
        if (_wreckAt.Contains(at)) return true; // a fleet here launched one today: wait with it
        // one launch for the fleets here: the first Wrecker in id order that may start (any fleet here may order it: the team is launched from
        // the fleet it rides, m5-missions §Spying from orbit 2); none may start: the fleets do not wait (Ponytail #426)
        foreach (var o in all)
        {
            var order = new Praedra.Core.Missions.StartMissionOrder(0, _side, Praedra.Core.Missions.MissionKind.Sabotage, new List<int>(), new List<int> { o.Id }, new List<int>(), at);
            if (mi.CheckStart(order).Reason != null) continue;
            long seq = _h.Game.Submit(sq => order with { Sequence = sq });
            Note(seq, "MissionSabotage", $"{o.Class} {o.Id} from fleet {f.Id} over {at}, shields {sh} (wreck the shields)", at);
            _wreckAt.Add(at);
            return true;
        }
        return false;
    }

    // WreckHere: the worlds where a Wrecker was ordered today (reset each day; lookups only, never iterated, so no memory between days)
    private int _wreckDay = int.MinValue;
    private readonly HashSet<string> _wreckAt = new(StringComparer.Ordinal);

    /// <summary>
    /// WreckShields, daily before the fleet review: (1) each armed own fleet standing still on a held world takes aboard the free Wreckers
    /// standing there, up to WreckShieldsForces aboard (m5-missions §Spying from orbit 1, one load order per fleet); (2) every
    /// WreckGatherEveryDays, while fewer than WreckShieldsPool Wreckers ride fleets or stand at the rally world, free Wreckers elsewhere walk
    /// to the rally, where the strike fleets gather (a MoveGroup, m5-missions §Orders). Fleets and forces in id order.
    /// </summary>
    private void PlanWreckers()
    {
        var mi = _h.Missions;
        var free = FreeAgentForces().Where(t => IsWrecker(t.O)).Select(t => t.O).ToList();
        if (free.Count == 0) return;
        var taken = new HashSet<int>(); // lookup only, never iterated
        int cap = Math.Min(_p.WreckShieldsForces, mi.Params.FleetSpecialForcesMax);
        foreach (var f in S.Fleets.Values.Where(f => f.Side == _side && f.Ships.Count > 0 && f.Transit == null && f.At != null && Held(f.At)).OrderBy(f => f.Id))
        {
            if (Str(f) <= 0 || _h.Bombardment.Power(f) <= 0) continue;
            int room = Math.Min(cap - WreckersAboard(new[] { f }).Count, mi.Params.FleetSpecialForcesMax - mi.SpecialForcesAboard(f).Count);
            if (room <= 0) continue;
            var load = free.Where(o => o.System == f.At && !taken.Contains(o.Id)).Take(room).Select(o => o.Id).ToList();
            if (load.Count == 0) continue;
            var order = new Praedra.Core.Missions.LoadSpecialForcesOrder(0, _side, f.Id, load);
            if (mi.CheckLoadSpecialForces(order) != null) continue;
            long seq = _h.Game.Submit(sq => order with { Sequence = sq });
            Note(seq, "LoadSpecialForces", $"{load.Count} Wreckers board fleet {f.Id} at {f.At} (wreck the shields)");
            taken.UnionWith(load);
        }
        if (_p.WreckShieldsPool <= 0 || Today % WreckGatherEveryDays != 0 || Rally() is not { } rally) return;
        int have = S.Fleets.Values.Where(f => f.Side == _side && f.Ships.Count > 0).Sum(f => WreckersAboard(new[] { f }).Count)
            + free.Count(o => o.System == rally && !taken.Contains(o.Id));
        var send = free.Where(o => o.System != rally && !taken.Contains(o.Id)).Take(Math.Max(0, _p.WreckShieldsPool - have)).Select(o => o.Id).ToList();
        if (send.Count == 0) return;
        var walk = new Praedra.Core.Missions.MoveGroupOrder(0, _side, new List<int>(), send, rally);
        long ws = _h.Game.Submit(sq => walk with { Sequence = sq });
        Note(ws, "MoveGroup", $"{send.Count} Wreckers walk to the rally {rally} (wreck the shields)");
    }

    /// <summary>Days between two Wrecker walks to the rally (AI tuning; keeps no memory, so a loaded game walks as the uninterrupted one).</summary>
    private const int WreckGatherEveryDays = 10;

    // ================================================================== Shields felt (the fog hides the shields from a fleet in orbit)

    /// <summary>
    /// ShieldsFeltDays (fog): the shields the side's own last shelling of <paramref name="system"/> met as its player would read them
    /// (m3-bombardment §2, hits = max(0, P - S): with hits the shields were P - hits = S; with none, fleets of the shelling fleets' power do
    /// nothing there, so that power is noted and only a stronger pile tries again), when that shelling is newer than the picture's facilities (<paramref name="pictureStamp"/>,
    /// m5-fog-and-hq §F2: a fleet in orbit sees no facilities) and within ShieldsFeltDays; 0 after an own Sabotage there succeeded since (a shield
    /// may have fallen: the next shelling tells). Null = the picture stands.
    /// </summary>
    /// <summary>ShieldsFelt: the bombardment power of these own fleets now (gone fleets count 0), read when a strike with no hits is noted.</summary>
    private int FleetsShellPower(IReadOnlyList<int> fleets) => fleets.Sum(id => S.Fleets.TryGetValue(id, out var f) && f.Side == _side ? _h.Bombardment.Power(f) : 0);

    private bool ShieldsFeltOn => _p.ShieldsFeltDays > 0 && _view != null && SiegeReadsOn; // SiegeReadsOn: the Collective, or the Hand pinning the Hearth (SimpleAiHandPlans.cs)

    private int? ShieldsFelt(string system, int? pictureStamp)
    {
        if (!ShieldsFeltOn) return null;
        foreach (var n in NotesSince(AiNoteKind.ShieldsFelt, Today - _p.ShieldsFeltDays))
        {
            if (n.System != system) continue;
            if (pictureStamp is int ps && n.Day < ps) return null; // a look since then: the picture is newer
            return Math.Max(0, n.Value);
        }
        return null;
    }

    // ================================================================== Fighters wait aboard (no squadrons left on the ground at the yards)

    /// <summary>
    /// FighterWaitMax: a new fighter order only while fewer than FighterWaitMax of the side's squadrons wait on the ground, based on a world
    /// and not aboard a ship (m3-fleets: a squadron moves only aboard a carrier, so one built for carriers that are out raiding waits at the
    /// yard, and a based squadron with no ship there fights any enemy fleet that comes, m4-battle-classic §1.3). Only squadrons set down within
    /// the last FighterWaitDays count (a FighterGrounded note): nothing fetches a squadron left at a yard the fleets never visit, so without the
    /// window two strays would stop every fighter order for the rest of the game (Ponytail #432). The Hand reads FighterWaitMaxHand instead.
    /// Off (0) = no cap.
    /// </summary>
    private bool FightersMayWait()
    {
        int max = FighterWaitCap;
        if (max <= 0) return true;
        var recent = new HashSet<int>(); // lookups only
        foreach (var n in NotesSince(AiNoteKind.FighterGrounded, Today - FighterWaitDays)) if (n.Day >= Today - FighterWaitDays) recent.Add(n.Value);
        if (recent.Count < max) return true;
        int waiting = _h.Economy.Objects.Count(o => o.Category == ObjectCategory.Fighter && o.Side == _side && o.AboardShip == 0 && o.System != null && recent.Contains(o.Id));
        return waiting < max;
    }

    private int FighterWaitCap => _side == Side.Collective ? _p.FighterWaitMax : _p.FighterWaitMaxHand;

    /// <summary>
    /// FighterWaitMax: days a squadron set down on the ground counts as waiting for a carrier (AI tuning, Rooster 2026-11-28, Ponytail #432:
    /// Medium mirror, 96 seeds: 86% of the Collective's squadron waits on the ground ended (boarded or lost) within 120 days (6672 of 7716); one left longer is a
    /// stray that no longer holds back new orders).
    /// </summary>
    private const int FighterWaitDays = 120;

    // ================================================================== Forget Charter's walls

    private bool WallsForgetOn => _p.WinWallsForgetDays > 0 && SiegeReadsOn && _view != null;

    /// <summary>
    /// The facilities picture (group C) the AI reads walls from: with WinWallsForgetDays (the Collective, fog), a look at the system that wins
    /// the game older than that many days reads as none (unknown), unless an own landing there was refused for the shields since that look
    /// (WallsRefused: the walls stand, Ponytail #436). Otherwise the picture as it is.
    /// </summary>
    private Praedra.Core.Fog.Seen<IReadOnlyDictionary<string, int>>? WallsSeen(string system)
    {
        var fac = _view!.Picture(system)?.Facilities;
        if (fac != null && WallsForgetOn && system == WinTarget() && AgeOf(fac) > _p.WinWallsForgetDays && !WallsRefusedSince(system, fac.Stamp)) return null;
        return fac;
    }

    /// <summary>
    /// RefusedWallsFloor: a landing refused for the shields since the last look (WallsRefused) proves AssaultGateShields (2) shield generators or
    /// more (m3-assault check 4), so the shields seen are at least that many of the weakest class (GateShieldsLeast); 0 without such a refusal
    /// or with the switch off.
    /// </summary>
    private int RefusedWallsFloor(string system, int? lookStamp)
    {
        if (!_p.RefusedWallsFloor || !WallsRefusedSince(system, lookStamp)) return 0;
        return GateShieldsLeast(); // rule: m3-assault check 4 (AssaultGateShields generators forbid a landing), m3-bombardment §2 Shields
    }

    /// <summary>
    /// WinWallsForgetDays: an own assault at the system was refused because it is fully shielded (AiNoteKind.WallsRefused, m3-assault check 4)
    /// after <paramref name="lookStamp"/> (the day of the side's last look at its facilities; null = never looked) and within WinWallsForgetDays.
    /// A refused landing teaches the AI as a shelling does; without it a fleet would land, be refused and land again every day.
    /// </summary>
    private bool WallsRefusedSince(string system, int? lookStamp)
    {
        if (!WallsForgetOn) return false;
        int since = Today - _p.WinWallsForgetDays;
        foreach (var n in NotesSince(AiNoteKind.WallsRefused, since))
            if (n.System == system && n.Day >= since && (lookStamp == null || n.Day > lookStamp)) return true;
        return false;
    }

    private string? AssaultAt(long sequence) => _assaultAt.TryGetValue(sequence, out var s) ? s : null;
    // Not saved, and need not be (Ponytail #436): filled in PlanDay, read back by the next Remember or by CatchUp before a save; the game takes
    // no save between PlanDay and its Step, so a loaded game never misses a refusal of an order it holds.
    private readonly Dictionary<long, string> _assaultAt = new(); // WallsRefused: own assault orders not yet read back (lookup only, never iterated)

    // ================================================================== Siege Charter (the walled win target)

    private bool WinSiegeOn => _p.WinSiege && _p.SiegeShields && _view != null && _side == Side.Collective;

    /// <summary>WinSiege in PickTarget: the walled win target may be picked by a pile whose shelling beats the shields seen there by the margin.</summary>
    internal bool WinSiegeFits(string system, int shellPower) =>
        WinSiegeOn && system == WinTarget() && shellPower > ShieldStrengthSeen(system) + _p.WinSiegeMarginPower;

    /// <summary>
    /// SiegeMusterPercent: the rally and the shelling power the siege needs while the muster is on (the win target walled as seen, the armed
    /// fleets the side can call together shell SiegeMusterPercent of the need), else null. Cached per day (<paramref name="fresh"/>: worked out
    /// again, for a test that has changed the picture since the day's review).
    /// </summary>
    internal (string Rally, int Need)? SiegeMuster(bool fresh = false)
    {
        if (fresh) { _siegeMusterDone = _rallyDone = false; _finishing = null; }
        if (_siegeMusterDone) return _siegeMuster;
        _siegeMusterDone = true;
        _siegeMuster = null;
        if (!WinSiegeOn || _p.SiegeMusterPercent <= 0 || WinTarget() is not { } win || !AssaultForbiddenSeen(win)) return null;
        if (_p.SiegeMusterFinishing && !Finishing()) return null; // rule: ai tuning, SimpleAiParams.SiegeMusterFinishing
        if (Rally() is not { } rally || rally == win || !Held(rally)) return null;
        int need = ShieldStrengthSeen(win) + _p.WinSiegeMarginPower + 1;
        // only the fleets the muster can call count (Ponytail #473): armed, not due for repair, idle on a held world other than the guard world
        // (its home guard stays), or on the way to the rally; fleets out at targets, repairing or guarding home never come, so a total that
        // counted them could hold a pile at the rally for ever
        long total = MusterCallablePower(rally);
        if (total * 100 < (long)need * _p.SiegeMusterPercent) return null;
        if (SiegeMusterReleased()) return null; // rule: ai tuning, SimpleAiParams.SiegeMusterCycleDays: the release window
        return _siegeMuster = (rally, need);
    }
    /// <summary>
    /// SiegeMusterCycleDays: today falls in the release window, the last CycleDays - MaxDays days of each cycle. The cycle starts at an offset
    /// drawn from the side's game plan number (AiMemory.Plan), so the window falls on other days in every game and a player cannot learn to
    /// time strikes to it (Paul: the enemy must not be predictable); stateless. MaxDays is held below CycleDays, so a data edit cannot bring
    /// back a muster that holds for good.
    /// </summary>
    internal bool SiegeMusterReleased() => SiegeMusterReleasedOn(Today, PlanNumber(), _p.SiegeMusterCycleDays, _p.SiegeMusterMaxDays);

    /// <summary>
    /// SiegeMusterReleased on a given day for a given game plan number (0 with the game plan off: no offset). The plan number's low bit is
    /// always set (SimpleAi.PlanNumber), so it is shifted off first and every offset in the cycle can come up, not only odd ones.
    /// </summary>
    internal static bool SiegeMusterReleasedOn(int day, ulong plan, int cycle, int maxDays)
    {
        if (cycle <= 0) return false;
        int hold = Math.Clamp(maxDays, 0, cycle - 1);
        int offset = (int)((plan >> 1) % (ulong)cycle);
        return (day + offset) % cycle >= hold;
    }

    /// <summary>
    /// SiegeMusterStrike: a pile that shells the muster's whole need and carries the regiments Charter wants (WinTroopsWanted) goes to Charter,
    /// from any held world, not only the rally. The muster gathered it for that siege; PickTarget's tie-break among targets within 5% could send
    /// it to a campaign world next door instead. The strike is not counted against MaxOffensives (only Easy sets one, and Easy has no muster).
    /// </summary>
    internal bool SiegeMusterStrikes(Fleet leader, List<Fleet> members, string at) { var p = MakePile(leader, members); return SiegeMusterStrikes(p, p.Aboard, at); }
    private bool SiegeMusterStrikes(Pile p, int aboard, string at)
    {
        if (!_p.SiegeMusterStrike || SiegeMuster() is not { } sm || WinTarget() is not { } win || ShellPower(p.Members) < sm.Need) return false;
        int want = WinTroopsWanted(p, at);
        return want > 0 && aboard >= want && Move(p.Leader, win);
    }

    /// <summary>
    /// SiegeStrikeFirst: a pile ready for Charter (SiegeMusterStrikes) strikes before it relieves a threatened world, unless the world to relieve
    /// is the side's critical one (the Hearth's).
    /// </summary>
    private bool SiegeStrikeBeforeRelief(Pile p, int aboard, string at) =>
        _p.SiegeStrikeFirst && p.Strength >= _p.LaunchStrength && PickRelief(p, at) != CriticalSystem() && SiegeMusterStrikes(p, aboard, at);

    /// <summary>SiegeMusterFinishing: whoever can relieve the side's critical world (the Hearth's) does that first, then the gathering goes on.</summary>
    private bool HearthBeforeFinishing(Pile p, string at) => _p.SiegeMusterFinishing && PickRelief(p, at) is { } threatened && threatened == CriticalSystem();

    /// <summary>SiegeMusterPercent: the shelling power of the side's fleets the muster can call to the rally (a sum: order does not matter).</summary>
    internal long MusterCallablePower(string rally)
    {
        string? guard = GuardSystem();
        return S.Fleets.Values.Where(f => f.Side == _side && f.Ships.Count > 0 && Str(f) > 0 && MusterCallable(f, rally, guard)).Sum(f => (long)_h.Bombardment.Power(f));
    }

    /// <summary>SiegeMusterPercent: a fleet the muster can call (see SiegeMuster).</summary>
    internal bool MusterCallable(Fleet f, string rally, string? guard)
    {
        if (_h.Bombardment.Power(f) <= 0 || HullPercent(f) < _p.RepairBelowPercent) return false;
        // rule: ai tuning, SimpleAiParams.SiegeMusterCountAll: a fleet flying to the guard world joins the home guard there, so it never comes (Ponytail #484)
        if (_p.SiegeMusterCountAll) return f.Transit is { } ct ? ct.Path.Count == 0 || ct.Path[^1] == rally || ct.Path[^1] != guard : f.At == rally || f.At != guard;
        if (f.Transit is { } t) return t.Path.Count > 0 && t.Path[^1] == rally;
        return f.At != null && Held(f.At) && (f.At == rally || f.At != guard);
    }

    /// <summary>A fleet's mean hull percent over its ships, as the fleet review's piles count it (100 for none).</summary>
    private double HullPercent(Fleet f)
    {
        double sum = 0; int n = 0;
        foreach (var id in f.Ships)
        {
            var o = _h.Economy.Find(id); var c = o == null ? null : _h.Fleets.ClassOf(o);
            if (o == null || c == null) continue;
            sum += c.Hull > 0 ? Math.Min(100.0, 100.0 * o.Hull / c.Hull) : 100; n++;
        }
        return n > 0 ? sum / n : 100;
    }

    private (string Rally, int Need)? _siegeMuster;
    private bool _siegeMusterDone;

    /// <summary>SiegeMusterPercent at the rally: the strike fleets there form one pile (no task forces), the siege pile.</summary>
    private bool SiegeMusterAt(string system) => SiegeMuster() is { } sm && sm.Rally == system;

    /// <summary>
    /// SiegeMusterPercent in DecideOwn, once the pile has loaded: a pile at the rally too weak to siege waits there; an armed pile elsewhere too
    /// weak to siege alone flies to the rally. True when it was held or sent.
    /// </summary>
    private bool SiegeMusterHolds(Pile p, string at) => SiegeMusterHolds(p.Leader, p.Members, p.Strength, at);

    /// <summary>SiegeMusterHolds for a pile given by its leader, members and strength (the scenario tests call this one).</summary>
    internal bool SiegeMusterHolds(Fleet leader, IReadOnlyCollection<Fleet> members, double strength, string at)
    {
        if (SiegeMuster() is not { } sm || strength <= 0 || ShellPower(members) >= sm.Need) return false;
        if (at == sm.Rally) return true;
        return Move(leader, sm.Rally);
    }

    /// <summary>
    /// WinSiege: the walls of the win target are believed down. An own shelling there that got hits (ShieldsHit, within ShieldsFeltDays) and
    /// is newer than the last look at its facilities met shields below the least that the assault gate's generators give (m3-assault check 4,
    /// m3-bombardment §2: S sums the completed generators), and no own landing there was refused for the shields since that shelling
    /// (WallsRefused, so WinWallsForgetDays must be on). Only a shelling with hits tells the true S; one with none tells only the power that
    /// failed (ShieldsFelt), which is no proof the walls fell.
    /// </summary>
    internal bool WinWallsFeltDown(string system, int? lookStamp)
    {
        if (!(WinSiegeOn || HandReadsOn) || !WallsForgetOn || system != WinTarget()) return false; // HandReadsOn: the Hand reads it too (SimpleAiHandPlans.cs)
        int since = Today - _p.ShieldsFeltDays;
        AiNote? hit = null;
        foreach (var n in NotesSince(AiNoteKind.ShieldsHit, since))
            if (n.System == system && n.Day >= since) { hit = n; break; }
        if (hit == null || (lookStamp is int ls && hit.Day < ls) || hit.Value >= GateShieldsLeast()) return false;
        foreach (var n in NotesSince(AiNoteKind.WallsRefused, hit.Day))
            if (n.System == system && n.Day >= hit.Day) return false;
        // a later own shelling there that got no hits with power the gate's walls would stop (a ShieldsFelt note after the newest hit, its value
        // the power that failed: the shields are at least that) reads the walls back up; a weak raid that failed proves nothing (Ponytail #444, #448)
        int gate = GateShieldsLeast();
        foreach (var n in NotesSince(AiNoteKind.ShieldsFelt, hit.Day + 1))
            if (n.System == system && n.Day > hit.Day && n.Value >= gate) return false;
        return true;
    }

    /// <summary>
    /// The least shields the assault gate's number of shield generators can give (the weakest generator class, that many times; rule: m3-assault
    /// check 4). Today's data has two shield generator classes, Lode Escrow I (40) and Lode Escrow II (80), the same for both sides, so this is 80.
    /// </summary>
    internal int GateShieldsLeast()
    {
        int least = int.MaxValue;
        foreach (var c in _h.Data.Defenses.Classes)
            if (c.Job == Praedra.Core.Defenses.DefenseJob.ShieldGenerator && c.Shield > 0) least = Math.Min(least, c.Shield);
        return least == int.MaxValue ? 0 : least * Math.Max(1, _h.Defenses.Params.AssaultGateShields);
    }

    // ================================================================== Guarded origin (QA-136: no team leaves past enemy ships)

    private bool GuardedOriginOn => _p.GuardedOriginWait && _side == Side.Collective;

    /// <summary>
    /// GuardedOriginWait: the side sees an enemy fleet at the system (its picture's fleets; a held world's orbit is in view) and owns no completed
    /// Lien-150 there, so a team setting out from it to another system meets the orbit leaving check (m5-missions §Guards: enemyFleets and not
    /// ownIon). Cached per day.
    /// </summary>
    private bool OriginGuarded(string system)
    {
        if (!GuardedOriginOn) return false;
        if (_guardedDay != Today) { _guarded.Clear(); _guardedDay = Today; }
        if (_guarded.TryGetValue(system, out bool g)) return g;
        var fam = _h.Missions.FacilityFamily;
        bool ion = fam != null && _h.Economy.Objects.Any(o => o.Category == ObjectCategory.Facility && o.Completed && o.Side == _side && o.System == system
            && fam(o.Class) == Praedra.Core.Missions.MissionModule.IonCannonFamily);
        return _guarded[system] = !ion && EnemyFleetsAt(system).Count > 0;
    }
    private readonly Dictionary<string, bool> _guarded = new(StringComparer.Ordinal); // lookup only, cleared each day
    private int _guardedDay = int.MinValue;
}
