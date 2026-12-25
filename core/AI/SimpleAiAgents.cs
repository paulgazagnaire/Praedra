using Praedra.Core.Characters;
using Praedra.Core.Clock;
using Praedra.Core.Construction;
using Praedra.Core.Economy;
using Praedra.Core.Fleets;
using Praedra.Core.Missions;
using Praedra.Core.Research;
using Praedra.Core.Troops;

namespace Praedra.Core.AI;

/// <summary>
/// The simple AI's characters and missions (<see cref="SimpleAiParams.UseCharactersAndMissions"/>, DEFAULT on; off = the AI of before, byte for
/// byte). Every few days (AgentsEvery) it:
/// <list type="number">
/// <item>cancels Diplomacy whose target has reached DiplomacyStopSupport, and takes the passengers (post None riders) off idle fleets;</item>
/// <item>Hand with fog: keeps its best spies (HqSpies) off the posts while the Hearth is unknown or due a re-check;</item>
/// <item>posts the best leader as General of the system whose loss ends the game (Charter, the Hearth), moving him or her there first;</item>
/// <item>posts leaders as Admiral (fleets that can bombard) and General (fleets that carry troops) of the strongest fleets (OfficerFleets), the
/// officers waiting at the rally system for their fleet (m5-characters-and-talent §Posts; the bonuses are m3-bombardment and m3-assault's);</item>
/// <item>sends one-member missions by expected value: value x chance / (travel days + MissionTravelBias), chance = P(not detected) x P(success)
/// from the core's own tables (MissionModule.FoilChance, DetectionX, Lookup: m5-missions §3, §Mission tables) against the defenders the side
/// believes are there. Kinds: Hand HQ hunt (Espionage or Reconnaissance on the highest HQ-belief systems, then a re-check of a known HQ),
/// the Collective's key hunt (Espionage for The Chair and Ravilla while it is ahead, KeyHunt),
/// the blind hunt (Espionage at the oldest looks while the picture shows no enemy system, BlindHunt),
/// Subdue on own systems in uprising, Rescue of own prisoners, Abduction of enemy characters the side has seen, Diplomacy on own low-support
/// systems and neutral border systems, Collective Spike the Harvester on a harvester seen under construction (HarvesterYardValue), Collective Incite and
/// Sabotage on enemy systems where no defender is believed (Cells: farther and defended too, plus Spike the Harvester and the watch
/// looks), and Research. With SpecialForceAgents (DEFAULT off, QA-6) or Cells
/// (Collective) its free special forces go alone on the same jobs where their class bit is in the kind's mask.</item>
/// </list>
/// It reads the other side only through the "what the AI may see" block of SimpleAi.cs (MissionDefendersAt, SupportSeen, OwnerSeen,
/// EnemyCharactersSeen, the belief map and the picture), so with UseFog it reads only its side's knowledge (m5-fog-and-hq §N8). Own characters,
/// own missions and own systems are the side's own state. Like the rest of the AI it keeps no memory between days and draws no random number.
/// Not used (refused by the core with RuleMissing, or impossible today): decoys (the Classic AI's, B6c §7: the decoy table is Missing), Train Talent;
/// Spike the Harvester only with Cells; not planned: Assassination (a kill of a major
/// becomes an injury; the AI prefers Abduction).
/// </summary>
public sealed partial class SimpleAi
{
    private static readonly MissionKind[] NoKeyKinds = { MissionKind.Rescue, MissionKind.Abduction, MissionKind.Sabotage, MissionKind.InciteUprising };

    private sealed record Job(MissionKind Kind, string System, int? TargetCharacter, int Value, string Group);
    private const string HarvesterYardGroup = "harvester yard ";
    private const string HarvesterLookGroup = "yard look "; // a re-look at a harvester build already seen (HarvesterYardMinOddsPercent)

    private void PlanAgents()
    {
        _spyTargets = null; _foiledLooks = null; _looksToday.Clear();
        var mine = _h.Characters.InPlay.Where(c => c.Side == _side).ToList(); // own characters, id order
        var busy = new HashSet<int>();
        PlanMissionCancels();
        DetachRiders(busy);
        ChairHome(mine, busy);
        // BooksTalentWindow (rule: ai tuning, AI trainer 2026-11-07): an agent of known Talent goes on Burn the Books before any other job takes it
        bool booksSent = _p.BooksTalentWindow && PlanBurnTheBooks(mine, busy, awareOnly: true);
        var spies = ReserveSpies(mine, busy);
        PlanSystemGeneral(mine, busy, spies);
        PlanFleetOfficers(mine, busy, spies);
        if (_p.StrandedAgentsHome) BringStrandedHome(mine, busy);
        PlanMissions(mine, busy);
        if (!booksSent) PlanBurnTheBooks(mine, busy, awareOnly: false); // last: only characters no other mission wanted today
        if (_p.HuntSpeculators > 0) PlanSpeculatorLooks();
    }

    /// <summary>Free to take an order today: placed, Free, not attached, no system post, not on a mission, standing on a system (m5-characters §Availability).</summary>
    private bool Standing(CharacterRecord c) => _h.Characters.IsAvailable(c) && c.Transit == null && c.System != null;
    private bool IsKey(CharacterRecord c) => _h.Characters.ClassOf(c).Kind == CharacterKind.Major;
    private int Skill(CharacterRecord c, Skill s) => _h.Characters.EffectiveSkill(c, s); // m5-characters-and-talent §Talent (B2e §1: every reader takes the effective skill)

    private int CharTicks(string from, string to) => TicksCached(from, to, _h.Characters.Params.CharacterSpeed);

    // ================================================================== cancels and riders

    /// <summary>
    /// InciteMinSupport: an Incite Uprising may go to this world only when the side's own support there, as last seen, is at least the floor
    /// (unknown support allows it). rule: ai tuning, SimpleAiParams.InciteMinSupport (AI trainer 2026-11-30); m2-uprisings-and-garrison.
    /// </summary>
    internal bool InciteAllowedAt(string system) => _p.InciteMinSupport <= 0 || SupportSeen(system) is not int sup || sup >= _p.InciteMinSupport;

    /// <summary>Diplomacy is cancelled once its target's own support reaches DiplomacyStopSupport (the diplomat is wanted elsewhere). m5-missions §Orders (CancelMission).</summary>
    private void PlanMissionCancels()
    {
        foreach (var m in OwnMissions())
        {
            if (m.Kind != MissionKind.Diplomacy || m.Phase != MissionPhase.Working) continue;
            if (SupportSeen(m.Target) is int s && s >= _p.DiplomacyStopSupport)
            {
                long seq = _h.Game.Submit(sq => new CancelMissionOrder(sq, _side, m.Id));
                Note(seq, "CancelMission", $"Diplomacy {m.Id} at {m.Target} (support {s})");
            }
        }
    }

    /// <summary>Passengers (post None) of own fleets standing at a system get off (they cannot take a post or a mission aboard). m5-characters §Posts (DetachCharacter).</summary>
    private void DetachRiders(HashSet<int> busy)
    {
        foreach (var f in S.Fleets.Values.Where(f => f.Side == _side && f.Transit == null && f.At != null).OrderBy(f => f.Id))
            foreach (var c in _h.Characters.AttachedTo(f.Id).Where(c => c.Post == CharacterPost.None && c.Side == _side).OrderBy(c => c.Id))
            {
                long seq = _h.Game.Submit(sq => new DetachCharacterOrder(sq, _side, c.Id));
                Note(seq, "DetachCharacter", $"{_h.Characters.ClassOf(c).Name} off fleet {f.Id} at {f.At}");
                busy.Add(c.Id);
            }
    }

    // ================================================================== the leaders and The Chair (LeaderMarks; B6c §7)

    /// <summary>B6c §7 leaders (0x4024d0): Nobody, Mae Abara, The Chair and Ravilla.</summary>
    private bool IsLeader(CharacterRecord c)
    {
        var cp = _h.Characters.Params;
        return c.Id == cp.Nobody || c.Id == _p.MaeAbaraId || c.Id == cp.Chair || c.Id == cp.Ravilla;
    }

    /// <summary>The fleet carries fighters: a squadron member or one aboard its ships (only when the New battle's Admiral boost is on).</summary>
    private bool HasFighters(Fleet f)
    {
        if (_h.Battles.Params.Ruleset == Praedra.Core.Battle.BattleRuleset.Classic || _h.Battles.Params.New.AdmiralFighterStep <= 0) return false;
        if (f.Squadrons.Count > 0) return true;
        var ships = f.Ships.ToHashSet();
        return _h.Economy.Objects.Any(o => o.Category == ObjectCategory.Fighter && o.AboardShip != 0 && ships.Contains(o.AboardShip));
    }

    /// <summary>B6c §7 story characters (0x4025f0): the four leaders plus Ledger and Midwife. With LeaderMarks the AI never makes them fleet or army commanders.</summary>
    private bool NeverCommands(CharacterRecord c) =>
        _p.LeaderMarks && (IsLeader(c) || c.Id == _h.Characters.Params.Ledger || c.Id == _h.Missions.Data.Numbers.MidwifeCharacterId);

    /// <summary>
    /// The Chair home (B6c §7, planner kind 6, Hand only): while the Hand holds the Seat of Power system (Charter, which is in its own
    /// sector, so the "holds a system in Charter's sector" start test holds too), The Chair is taken off every other job, brought there and
    /// kept there; the Seat of Power (m5-characters-and-talent §Seat of Power) stays on. With ChairHomeAfterRecruiting the planner, as in Classic,
    /// starts only once the side has nobody left to recruit (the recruitment count ctrl+0xa4 is 0: the pool-empty flag, or an empty pool), so
    /// until then The Chair recruits and subdues like any leader (QA-12). QA-8 measured The Chair on Charter on 1-7% of days without the
    /// planner, and captured on missions.
    /// </summary>
    private void ChairHome(List<CharacterRecord> mine, HashSet<int> busy)
    {
        var cp = _h.Characters.Params;
        if (!_p.LeaderMarks || _side != Side.Hand || !Held(cp.SeatOfPowerSystem)) return;
        if (_p.ChairHomeAfterRecruiting && !NobodyToRecruit) return; // B6c §7: starts when ctrl+0xa4 == 0
        var e = mine.FirstOrDefault(c => c.Id == cp.Chair);
        if (e == null) return;
        busy.Add(e.Id);
        if (e.AttachedFleet != 0 && e.Post != CharacterPost.None && e.Transit == null)
        {
            long seq = _h.Game.Submit(sq => new DetachCharacterOrder(sq, _side, e.Id));
            Note(seq, "DetachCharacter", $"{_h.Characters.ClassOf(e).Name} off fleet {e.AttachedFleet} (Chair home)");
            return;
        }
        if (Standing(e)) MoveCharacter(e, cp.SeatOfPowerSystem);
    }

    /// <summary>The side has nobody left to recruit: its pool-empty flag is set, or its Recruitment pool is empty (m5-missions §6 Recruitment).</summary>
    private bool NobodyToRecruit => _h.Characters.PoolEmpty(_side) || _h.Characters.RecruitPoolOf(_side).Count == 0;

    /// <summary>The Hand hunts the HQ (fog only) while it is unknown, or known with a picture older than HqRecheckDays.</summary>
    private bool HqHuntOn => _view != null && _side == Side.Hand && (KnownEnemyHq == null || HqRecheckDue);
    private bool HqRecheckDue => _view?.KnownHq is { } k && (Today - k.Stamp >= _p.HqRecheckDays || HqGroundDue);
    /// <summary>
    /// The known HQ's ground forces are unseen or older than HqRecheckDays: only Espionage writes them (group D, m5-fog-and-hq §F2), and
    /// without them the military assumes FogUnknownWinDefenders there.
    /// </summary>
    private bool HqGroundDue
    {
        get
        {
            if (_view == null || KnownEnemyHq == null) return false;
            var g = _view.Picture(KnownEnemyHq)?.Ground;
            return g == null || AgeOf(g) >= _p.HqRecheckDays;
        }
    }

    /// <summary>Hand with fog: the best spies (espionage first, keys last) are kept off the posts while the HQ hunt is on; spies already out count.</summary>
    private HashSet<int> ReserveSpies(List<CharacterRecord> mine, HashSet<int> busy)
    {
        var set = new HashSet<int>();
        if (!HqHuntOn) return set;
        int out_ = OwnMissions().Count(m => m.Kind is MissionKind.Espionage or MissionKind.Reconnaissance);
        foreach (var c in mine.Where(c => Standing(c) && !busy.Contains(c.Id) && Skill(c, Characters.Skill.Espionage) >= _p.SpyMinEspionage)
                     .OrderBy(c => IsKey(c) ? 1 : 0).ThenByDescending(c => Skill(c, Characters.Skill.Espionage)).ThenBy(c => c.Id))
        {
            if (set.Count + out_ >= _p.HqSpies) break;
            set.Add(c.Id);
        }
        // a spy far from the hunting ground first moves to a held system near it (missions return to the system they left from)
        string? base_ = SpyBase();
        if (base_ != null)
            foreach (var c in mine.Where(c => set.Contains(c.Id)))
            {
                int t = CharTicks(c.System!, base_);
                if (t != int.MaxValue && t > _p.SpyBaseSlackTicks && MoveCharacter(c, base_)) busy.Add(c.Id);
            }
        return set;
    }

    private List<(string System, long Score)>? _spyTargets; // per review (reset in PlanAgents)
    private readonly HashSet<string> _looksToday = new(StringComparer.Ordinal); // per review: Espionage / Reconnaissance targets ordered today (lookup only)
    private Dictionary<string, int>? _foiledLooks; // per review (reset in PlanAgents)

    /// <summary>The Hand's HQ search targets as they stand (fog only; empty otherwise), best first: for logs and tests. Rebuilt on each call.</summary>
    public IReadOnlyList<(string System, long Score)> HqSearchTargets()
    {
        _view ??= _p.UseFog ? _h.Fog.ViewFor(_side) : null;
        _spyTargets = null; _foiledLooks = null; _hops = null;
        if (_view == null || _side != Side.Hand) return Array.Empty<(string, long)>();
        return SpyTargets();
    }

    /// <summary>Rank (1 = best) of a system in the Hand's full HQ search list as it stands, 0 when not listed: for logs (sim --trace).</summary>
    public int HqSearchRank(string system)
    {
        HqSearchTargets();
        var all = SearchTargets(int.MaxValue);
        return all.FindIndex(t => t.System == system) + 1;
    }

    /// <summary>
    /// Hand with fog: where to look for the Hearth. The belief map (SimpleAiFog) weighted by how the Collective hides it (ai/07 §7: far from
    /// the Hand, never in a dead end): with r = min(lanes from the nearest held system, SpyRoomCap), score = belief x (100 + SpyRoomPercent
    /// x r x r) / 100, times SpyDeadEndPercent / 100 for a system with fewer than HqMinLanes lanes; a system where an own look was foiled within
    /// SpyFoilMemoryDays is left out (it is defended: the next look would very likely be foiled too). A known HQ due a re-check is the only
    /// target. Best first, at most HqSearchTargets.
    /// </summary>
    private List<(string System, long Score)> SpyTargets() => _spyTargets ??= SearchTargets(_p.HqSearchTargets);

    private List<(string System, long Score)> SearchTargets(int take)
    {
        var list = new List<(string, long)>();
        if (KnownEnemyHq != null) { if (HqRecheckDue && !FoiledWithin(KnownEnemyHq, _p.HqRecheckFoilDays)) list.Add((KnownEnemyHq, 1)); return list; }
        var g = _h.Data.Galaxy; var hops = Hops();
        foreach (var (s, w) in HqBelief())
        {
            if (!g.TryFindSystem(s, out var i) || FoiledWithin(s, _p.SpyFoilMemoryDays)) continue;
            long r = Math.Min(hops[i], _p.SpyRoomCap);
            // a system whose owner the side has never seen counts at least SpyUnexploredBelief (deep Collective space is where nobody looked)
            long bw = _view!.Picture(s)?.Owner == null ? Math.Max(w, _p.SpyUnexploredBelief) : w;
            long sc = bw * (100 + _p.SpyRoomPercent * r * r) / 100;
            if (g.NearOf(i).Count < _p.HqMinLanes) sc = sc * _p.SpyDeadEndPercent / 100;
            if (sc > 0) list.Add((s, sc));
        }
        return list.OrderByDescending(t => t.Item2).ThenBy(t => t.Item1, StringComparer.Ordinal).Take(take).ToList();
    }

    /// <summary>
    /// True when an own Espionage or Reconnaissance at the system was foiled within the last <paramref name="days"/> days (the side's own
    /// MissionEnded events, m5-missions §Detection): it is defended, so the next look would very likely be foiled too. The last foiled day
    /// per system is gathered once a review (lookup only, never iterated).
    /// </summary>
    private bool FoiledWithin(string system, int days)
    {
        if (_foiledLooks == null)
        {
            _foiledLooks = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var me in NotesSince(AiNoteKind.LookFoiled, Today - Math.Max(_p.SpyFoilMemoryDays, _p.HqRecheckFoilDays)))
                _foiledLooks.TryAdd(me.System!, me.Day); // newest first: the first seen is the last foiled day
        }
        return days > 0 && _foiledLooks.TryGetValue(system, out int d) && d >= Today - days;
    }

    /// <summary>The held system with the least travel (group speed) to the SpyBaseTargets best HQ search targets, ties by name; null when none.</summary>
    private string? SpyBase()
    {
        var targets = SpyTargets().Take(_p.SpyBaseTargets).Select(t => t.System).ToList();
        if (targets.Count == 0) return null;
        int speed = _h.Missions.Data.Numbers.GroupSpeed;
        string? best = null; long bestSum = long.MaxValue;
        foreach (var s in HeldSystems())
        {
            long sum = 0;
            foreach (var t in targets) { int k = TicksCached(s, t, speed); if (k == int.MaxValue) { sum = long.MaxValue; break; } sum += k; }
            if (sum < bestSum) { bestSum = sum; best = s; }
        }
        return best;
    }

    // ================================================================== posts (m5-characters-and-talent §Posts)

    private bool MoveCharacter(CharacterRecord c, string dest)
    {
        if (c.System == null || c.System == dest || c.Transit != null) return false;
        if (!_h.Fleets.FindPath(c.System, dest, _h.Characters.Params.CharacterSpeed).Ok) return false;
        long seq = _h.Game.Submit(sq => new MoveCharacterOrder(sq, _side, c.Id, dest));
        Note(seq, "MoveCharacter", $"{_h.Characters.ClassOf(c).Name} {c.System} -> {dest}");
        return true;
    }

    /// <summary>
    /// StrandedAgentsHome: own characters standing free, off any fleet, in a system the enemy holds (where they stand they see its owner) walk
    /// to the nearest held system (character speed, ties by name) and take no other job today. rule: ai tuning; m5-missions §Foiled.
    /// </summary>
    private void BringStrandedHome(List<CharacterRecord> mine, HashSet<int> busy)
    {
        var held = HeldSystems().ToList();
        foreach (var c in mine)
        {
            if (!Standing(c) || busy.Contains(c.Id) || c.AttachedFleet != 0) continue;
            bool guarded = OriginGuarded(c.System!); // GuardedOriginWait (QA-136): leaders also leave a held world with enemy ships over it
            if (!guarded && (_h.Fleets.OwnerOf(c.System!) is not { } o || o == _side)) continue;
            string? best = null; int bestT = int.MaxValue;
            foreach (var s in held) { if (guarded && (s == c.System || OriginGuarded(s))) continue; int t = CharTicks(c.System!, s); if (t < bestT) { bestT = t; best = s; } }
            if (best != null && MoveCharacter(c, best)) busy.Add(c.Id);
        }
    }

    /// <summary>A character of the side on the way to the system (a lone trip).</summary>
    private bool Heading(List<CharacterRecord> mine, string dest, Func<CharacterRecord, bool> ok) =>
        mine.Any(c => c.Transit is { } t && t.Path[^1] == dest && c.Status == CharacterStatus.Free && ok(c));

    /// <summary>SpareDesigners: the Collective's (its facility designers are few and late; the Hand's are not measured).</summary>
    private bool SpareDesignersOn => _p.SpareDesigners > 0 && _side == Side.Collective;

    /// <summary>A character who could run a research mission in a track the side has not finished (SpareDesigners).</summary>
    internal bool IsDesigner(CharacterRecord c) =>
        new[] { (Characters.Skill.ShipDesign, ResearchKind.Ship), (Characters.Skill.TroopTraining, ResearchKind.Troop), (Characters.Skill.FacilityDesign, ResearchKind.Facility) }
            .Any(t => Skill(c, t.Item1) >= _p.ResearchMinSkill && !_h.Research.Exhausted(_side, t.Item2));

    /// <summary>
    /// The system whose loss ends the game gets the best General the side has (leadership, then nearness; the defenders' bonus L / 30 of
    /// m3-assault). One already on the way is waited for. When the post is empty, Generals left on other systems (the HQ moved) are released.
    /// </summary>
    private void PlanSystemGeneral(List<CharacterRecord> mine, HashSet<int> busy, HashSet<int> spies)
    {
        string? crit = GuardSystem();
        if (crit == null || _h.Characters.SystemGeneralOf(crit) != null) return;
        bool CanGen(CharacterRecord c) => _h.Characters.ClassOf(c).CanGeneral && Skill(c, Characters.Skill.Leadership) >= _p.OfficerMinLeadership && !NeverCommands(c);
        foreach (var s in HeldSystems())
            if (s != crit && _h.Characters.SystemGeneralOf(s) is { } g && g.Side == _side)
            {
                long seq = _h.Game.Submit(sq => new ReleaseSystemGeneralOrder(sq, _side, s));
                Note(seq, "ReleaseSystemGeneral", $"{_h.Characters.ClassOf(g).Name} at {s}");
            }
        if (Heading(mine, crit, CanGen)) return;
        CharacterRecord? best = null; long bestScore = long.MinValue;
        foreach (var c in mine)
        {
            if (!Standing(c) || busy.Contains(c.Id) || spies.Contains(c.Id) || !CanGen(c)) continue;
            int ticks = CharTicks(c.System!, crit);
            if (ticks == int.MaxValue) continue;
            long score = Skill(c, Characters.Skill.Leadership) * 1000L - ticks;
            if (SpareDesignersOn && IsDesigner(c)) score -= _p.SpareDesigners * 1000L;
            if (score > bestScore) { bestScore = score; best = c; }
        }
        if (best == null) return;
        busy.Add(best.Id);
        if (best.System == crit)
        {
            long seq = _h.Game.Submit(sq => new AssignSystemGeneralOrder(sq, _side, best.Id, crit));
            Note(seq, "AssignSystemGeneral", $"{_h.Characters.ClassOf(best).Name} at {crit}");
        }
        else MoveCharacter(best, crit);
    }

    /// <summary>
    /// Admirals (fleets that can bombard: m3-bombardment's L / 40 + 1) and Generals (fleets with troop room: m3-assault's L / 30) for the
    /// OfficerFleets strongest fleets (not scouts, not the home guard). The best leaders first; one standing where such a fleet lacks the post
    /// boards it, the others wait at (or go to) the rally system, where the strike piles gather.
    /// </summary>
    private void PlanFleetOfficers(List<CharacterRecord> mine, HashSet<int> busy, HashSet<int> spies)
    {
        string? guard = GuardSystem(), rally = Rally();
        var fleets = S.Fleets.Values.Where(f => f.Side == _side && f.Ships.Count > 0 && !IsScoutShape(f) && Str(f) >= _p.OfficerFleetStrength
                                               && !(f.At != null && f.At == guard && guard != rally))
            .OrderByDescending(f => Str(f)).ThenBy(f => f.Id).Take(_p.OfficerFleets).ToList();
        var open = new List<(Fleet Fleet, CharacterPost Post)>();
        foreach (var f in fleets)
        {
            // an Admiral multiplies bombardment and (New battle) boosts the fleet's fighters. rule: m4-battle-new §8 step 4
            if (_h.Characters.HolderOf(f.Id, CharacterPost.Admiral) == null && (_h.Bombardment.Power(f) > 0 || HasFighters(f))) open.Add((f, CharacterPost.Admiral));
            if (_h.Characters.HolderOf(f.Id, CharacterPost.General) == null && _h.Fleets.FreeTroopSlots(f) + _h.Troops.RegimentsAboard(f).Count > 0)
                open.Add((f, CharacterPost.General));
        }
        if (open.Count == 0) return;
        bool Fits(CharacterRecord c, CharacterPost p) => _h.Characters.CanHold(c, p) && !NeverCommands(c);
        int demand = open.Count;
        if (rally != null) demand -= mine.Count(c => c.Transit is { } t && t.Path[^1] == rally && c.Status == CharacterStatus.Free
                                                     && open.Any(o => Fits(c, o.Post)) && Skill(c, Characters.Skill.Leadership) >= _p.OfficerMinLeadership);
        var cands = mine.Where(c => Standing(c) && !busy.Contains(c.Id) && !spies.Contains(c.Id) && Skill(c, Characters.Skill.Leadership) >= _p.OfficerMinLeadership
                                    && open.Any(o => Fits(c, o.Post)))
            .OrderByDescending(c => Skill(c, Characters.Skill.Leadership) - (SpareDesignersOn && IsDesigner(c) ? _p.SpareDesigners : 0)).ThenBy(c => c.Id).ToList();
        foreach (var c in cands)
        {
            if (demand <= 0) break;
            // a fleet standing here that lacks a post this character can hold (Admiral first)
            var here = open.Where(o => o.Fleet.Transit == null && o.Fleet.At == c.System && Fits(c, o.Post))
                .OrderBy(o => o.Post == CharacterPost.Admiral ? 0 : 1).ThenByDescending(o => Str(o.Fleet)).ThenBy(o => o.Fleet.Id).ToList();
            if (here.Count > 0)
            {
                var (f, post) = here[0];
                long seq = _h.Game.Submit(sq => new AttachCharacterOrder(sq, _side, c.Id, f.Id, post));
                Note(seq, "AttachCharacter", $"{_h.Characters.ClassOf(c).Name} as {post} of fleet {f.Id} at {f.At}");
                open.Remove(here[0]); busy.Add(c.Id); demand--;
                continue;
            }
            if (rally == null) continue;
            if (SpareDesignersOn && IsDesigner(c)) continue; // SpareDesigners: a designer does not wait for a fleet, he researches
            busy.Add(c.Id); demand--; // waits at the rally system for a strike pile
            if (c.System != rally) MoveCharacter(c, rally);
        }
    }

    // ================================================================== missions (m5-missions §Orders; odds: §3 and §Mission tables)

    private void PlanMissions(List<CharacterRecord> mine, HashSet<int> busy)
    {
        var pool = mine.Where(c => Standing(c) && !busy.Contains(c.Id)).ToList();
        var forces = AgentForcesOn ? FreeAgentForces() : new List<(EconObject O, SpecialForceClass K)>();
        if (pool.Count == 0 && forces.Count == 0) return;
        var own = OwnMissions().ToList();
        var jobs = Jobs(own);
        if (jobs.Count == 0) return;
        var pairs = new List<(long Ev, CharacterRecord? C, EconObject? F, Job J)>();
        foreach (var c in pool)
            foreach (var j in jobs)
                if (Expected(c, j) is long ev && ev > 0) pairs.Add((ev, c, null, j));
        foreach (var (o, k) in forces)
            foreach (var j in jobs)
                if (ExpectedSf(o, k, j) is long ev && ev > 0) pairs.Add((ev, null, o, j));
        // greedy: best expected value first (a character before a special force on a tie); one mission per member, per job group (a target or a
        // cap), within the caps
        var usedChar = new HashSet<int>(); var usedSf = new HashSet<int>(); var usedGroup = new HashSet<string>(StringComparer.Ordinal);
        int diplomats = own.Count(m => m.Kind == MissionKind.Diplomacy);
        int subversion = own.Count(m => m.Kind is MissionKind.InciteUprising or MissionKind.Sabotage);
        foreach (var (ev, c, f, j) in pairs.OrderByDescending(p => p.Ev).ThenBy(p => p.C == null ? 1 : 0).ThenBy(p => p.C?.Id ?? p.F!.Id)
                     .ThenBy(p => p.J.Kind).ThenBy(p => p.J.System, StringComparer.Ordinal))
        {
            if ((c != null ? usedChar.Contains(c.Id) : usedSf.Contains(f!.Id)) || usedGroup.Contains(j.Group)) continue;
            if (j.Kind == MissionKind.Diplomacy && diplomats >= DiplomatsWanted()) continue;
            if (j.Kind is MissionKind.InciteUprising or MissionKind.Sabotage && subversion >= MaxSubversion) continue;
            var job = j;
            var chars = c != null ? new List<int> { c.Id } : new List<int>();
            var sfs = f != null ? new List<int> { f.Id } : new List<int>();
            // A key target behind the exposure gate (m5-missions §6a.1, TargetProtected) is skipped today instead of ordered again every day. The dry
            // run names the last sighting too, so with CharacterTargetWhereSeen it checks only what the side knows, never the leader's live position.
            if (job.TargetCharacter != null && _h.Missions.CheckStart(new StartMissionOrder(0, _side, job.Kind, chars, sfs, new List<int>(),
                    job.System, job.TargetCharacter)).Reason == MissionReject.TargetProtected) continue;
            // a character target names the system the side last saw him at (EnemyCharactersSeen), so with CharacterTargetWhereSeen the team flies
            // there, not to his live position (no cheats, Paul 2026-10-12; Dev lead 2026-11-27, PR 420)
            long seq = _h.Game.Submit(sq => new StartMissionOrder(sq, _side, job.Kind, chars, sfs, new List<int>(),
                job.System, job.TargetCharacter));
            string who = c != null ? $"{_h.Characters.ClassOf(c).Name} from {c.System}" : $"{f!.Class} {f.Id} from {f.System}";
            Note(seq, "Mission" + j.Kind, $"{who} to {j.System}{(j.TargetCharacter is int t ? $" (character {t})" : "")} ev {ev}",
                j.Kind is MissionKind.Sabotage or MissionKind.InciteUprising ? j.System : null); // CampaignIdleDays: the visible preparation
            if (c != null) usedChar.Add(c.Id); else usedSf.Add(f!.Id);
            usedGroup.Add(j.Group);
            if (j.Kind is MissionKind.Espionage or MissionKind.Reconnaissance) _looksToday.Add(j.System);
            if (j.Kind == MissionKind.Diplomacy) diplomats++;
            if (j.Kind is MissionKind.InciteUprising or MissionKind.Sabotage) subversion++;
        }
        busy.UnionWith(usedChar); // the characters sent today (Burn the Books plans after this)
    }

    /// <summary>
    /// rule: m5-missions §6b AI (SimpleAiParams.BurnTheBooks, DEFAULT on, AI trainer 2026-11-05 on the #254 rule): the Collective tries Burn the Books when it has a free team whose input
    /// gives a non-zero chance and Charter is Hand-held. The chance is the whole mission's, in basis points: P(not detected) by the guards the
    /// side believes are at Charter (UnseenBasisPoints, as every other mission the planner weighs; 10000 with BooksSkipDetection) times
    /// min(SBTGMSTB(input), BooksCapPercent), and 0 for a character with no Talent under BooksNeedsTalent. One mission at a time; one character, the best chance first, then the lowest id; majors
    /// never go. It plans after every other mission, with the characters left free; with BooksTalentWindow a first pass (awareOnly) sends an agent
    /// of known Talent before any other job, while no known senser is believed at Charter. The defence facilities and shields at Charter are the
    /// ones the side sees (fog) or the truth (no fog). The core judges the order. True when an order went in.
    /// </summary>
    private bool PlanBurnTheBooks(List<CharacterRecord> mine, HashSet<int> busy, bool awareOnly)
    {
        const MissionKind k = MissionKind.BurnTheBooks;
        const string charter = Praedra.Core.Control.ControlModule.CapitalSystem;
        var mi = _h.Missions;
        if (!BooksCouldStart()) return false;
        // BooksRetryDays: a failed try lately. The aware pass (BooksTalentWindow, QA-97) waits only after a foiled one: a failed roll says nothing
        // about a senser at Charter
        if (NotesSince(AiNoteKind.BooksFailed, Today - _p.BooksRetryDays).Any(n => !awareOnly || n.Value != 0)) return false;
        // BooksTalentWindow (rule: ai tuning, AI trainer 2026-11-07): known Talent goes first, but only while no known senser is believed at Charter
        bool window = _p.BooksTalentWindow && !BooksSenserBelievedAt(charter);
        if (awareOnly && !window) return false;
        int defences = DefencesSeenAt(charter);
        CharacterRecord? best = null; int bestChance = 0; bool bestAware = false;
        foreach (var c in mine) // id order
        {
            if (!Standing(c) || busy.Contains(c.Id) || IsKey(c) || !mi.CanDo(c, k)) continue;
            bool aware = _p.BooksTalentWindow && c.TalentHolder && c.TalentDiscovered;
            if (aware && !window) continue; // m5-missions §3a: a senser at Charter senses known Talent and foils the try
            if ((awareOnly || bestAware) && !aware) continue;
            int esp = Skill(c, Characters.Skill.Espionage);
            // rule: m5-missions §6b (Decided by Paul 2026-11-04 20:47): a one-character team with no Talent never succeeds (BooksNeedsTalent, a
            // hidden rule). BooksBlindPick (Decided by Paul 2026-11-06, QA-95): the AI does not know the hidden rule, as a player does not, and picks
            // by skill alone. Off: only Talent the character has discovered counts (AI fair fog, QA-93), which The Chair at Charter always senses.
            // With BooksSkipDetection no guard can stop it, so no detection factor (10000 bp unseen)
            bool counted = _p.BooksBlindPick || !mi.Params.BooksNeedsTalent || (c.TalentHolder && c.TalentDiscovered);
            int pct = counted ? mi.BooksChance(mi.BooksInput(Skill(c, Characters.Skill.Combat), esp, defences)) : 0;
            int unseen = mi.Params.BooksSkipDetection ? BasisPointsWhole : UnseenBasisPoints(esp, charter);
            int chance = pct == 0 ? 0 : (int)((long)unseen * pct / 100); // basis points
            if (chance > 0 && (aware && !bestAware || chance > bestChance)) { bestChance = chance; best = c; bestAware = aware; }
        }
        if (best == null) return false;
        var chars = new List<int> { best.Id };
        if (mi.CheckStart(new StartMissionOrder(0, _side, k, chars, new List<int>(), new List<int>(), charter)).Reason != null) return false;
        long seq = _h.Game.Submit(sq => new StartMissionOrder(sq, _side, k, chars, new List<int>(), new List<int>(), charter));
        Note(seq, "Mission" + k, $"{_h.Characters.ClassOf(best).Name} from {best.System} to {charter} chance {bestChance} bp");
        busy.Add(best.Id);
        return true;
    }

    /// <summary>
    /// BooksTalentWindow: does the side believe a known Talent senser of the enemy stands at the system? Known: a public talented character
    /// (its class's known Talent, m5-characters-and-talent) or one an own character discovered (Talent sensing, m5-missions §3a). Without fog
    /// the truth. With fog the side's latest word on each within BooksSenserInfoDays: its event feed (arrived, detached, made General or freed
    /// there, or gone), its pictures' group D showing him somewhere, and its picture of the system itself when it shows him absent. A public
    /// talented character with no word is believed at Charter, where the Hand's leaders sit.
    /// </summary>
    private bool BooksSenserBelievedAt(string system)
    {
        var discovered = new HashSet<int>(_h.Characters.InPlay.Where(c => c.Side == _side && c.DiscoveredTalentHolder != 0).Select(c => c.DiscoveredTalentHolder));
        var sensers = _h.Characters.InPlay.Where(e => e.Side != _side && !(e.Status == CharacterStatus.Captured && e.Captor == _side)
            && (discovered.Contains(e.Id) || _h.Characters.ClassOf(e).KnownTalent)).ToList(); // id order; an own prisoner is own state
        if (_view == null) return sensers.Any(e => e.Status == CharacterStatus.Free && e.System == system);
        var last = new Dictionary<int, (string? System, int Day)>(); // lookup only: the newest word on each enemy character
        var notes = _mem.Notes; int since = Today - _p.BooksSenserInfoDays;
        for (int i = notes.Count - 1; i >= 0 && notes[i].Floor >= since; i--)
            if (notes[i].Kind is AiNoteKind.EnemyCharacterAt or AiNoteKind.EnemyCharacterGone)
                last.TryAdd(notes[i].Value, (notes[i].Kind == AiNoteKind.EnemyCharacterAt ? notes[i].System : null, notes[i].Day));
        foreach (var (sys, c, stamp) in _view.CharactersSeen()) // m5-fog-and-hq §F1 group D; the feed wins on the same day
            if (c.Side == Enemy && stamp >= since && (!last.TryGetValue(c.Id, out var w) || stamp > w.Day))
                last[c.Id] = (c.Status == CharacterStatus.Free ? sys : null, stamp);
        // the side's own picture of the system: a senser it does not show was not there on that day (group D lists every character present)
        if (_view.Picture(system)?.Characters is { } here && here.Stamp >= since)
            foreach (var e in sensers)
                if (!here.Value.Any(x => x.Id == e.Id) && (!last.TryGetValue(e.Id, out var w) || here.Stamp > w.Day)) last[e.Id] = (null, here.Stamp);
        const string charter = Praedra.Core.Control.ControlModule.CapitalSystem;
        return sensers.Any(e => last.TryGetValue(e.Id, out var w) ? w.System == system
            : _h.Characters.ClassOf(e).KnownTalent && system == charter);
    }

    /// <summary>
    /// Burn the Books could start today (m5-missions §6b): the AI switch and the rule on, the Collective, the kind usable, the books not yet burned,
    /// Charter held by the enemy, and no own Books team out (one team at a time).
    /// </summary>
    private bool BooksCouldStart() => _p.BurnTheBooks && _side == Side.Collective && _h.Missions.Params.BurnTheBooks && KindUsable(MissionKind.BurnTheBooks)
        && !_h.Game.State.Missions.BooksBurned && IsEnemyHeld(Praedra.Core.Control.ControlModule.CapitalSystem) && !OwnMissions().Any(m => m.Kind == MissionKind.BurnTheBooks);

    /// <summary>
    /// BooksTalentWindow, fog: is a look at Charter due? Burn the Books could start today (on, Charter enemy-held, not burned, no own Books team
    /// out), an own non-major character of known Talent stands free, and the side's group D picture of Charter is older than BooksCharterLookDays.
    /// </summary>
    private bool BooksCharterLookDue()
    {
        const string charter = Praedra.Core.Control.ControlModule.CapitalSystem;
        if (!_p.BooksTalentWindow || _view == null || _p.BooksCharterLookDays <= 0 || !BooksCouldStart()) return false;
        if (!_h.Characters.InPlay.Any(c => c.Side == _side && c.TalentHolder && c.TalentDiscovered && Standing(c) && !IsKey(c))) return false;
        var seen = _view.Picture(charter)?.Characters;
        return seen == null || seen.Stamp < Today - _p.BooksCharterLookDays;
    }

    /// <summary>Completed defence facilities and shields (the DEFFACSD classes) at the system: the truth without fog, the side's picture with it.</summary>
    private int DefencesSeenAt(string system)
    {
        var def = _h.Data.Defenses;
        if (_view == null) return _h.Missions.BooksDefences(system);
        return _view.Picture(system)?.Facilities?.Value.Where(kv => def.IsDefense(kv.Key)).Sum(kv => kv.Value) ?? 0;
    }

    /// <summary>Cells: the Collective's guerrilla agents (SimpleAiParams.Cells). The Hand AI never uses it.</summary>
    private bool CellsOn => _p.Cells && _side == Side.Collective;
    private bool AgentForcesOn => _p.SpecialForceAgents || CellsOn;
    private int MaxSubversion => CellsOn ? _p.CellsSubversion : _p.MaxSubversion;

    private bool KindUsable(MissionKind k) => _h.Missions.Data.TryGet(k, out var r) && !r.Hidden && r.AvailableTo(_side);

    /// <summary>Every mission the side wants today, with its value. Targets already worked by an own mission of the same kind are left out.</summary>
    private List<Job> Jobs(List<MissionGroup> own)
    {
        var jobs = new List<Job>();
        var taken = new HashSet<(MissionKind, string)>();
        var takenChar = new HashSet<int>();
        foreach (var m in own)
        {
            taken.Add((m.Kind, m.Target));
            if (m.TargetCharacter is int tc) takenChar.Add(tc);
        }
        bool Free(MissionKind k, string s) => KindUsable(k) && !taken.Contains((k, s));

        // 1. the Hand's HQ hunt (fog): the highest HQ-belief systems while the HQ is unknown; a known HQ again when its picture is old
        if (_view != null && _side == Side.Hand)
        {
            bool recon = _h.Fog.Params.ReconRevealsFacilities; // m5-fog-and-hq §F2: a recon success writes HqHere only with this switch on
            var targets = new List<(string Sys, int Value)>();
            if (KnownEnemyHq == null)
            {
                var st = SpyTargets(); long max = st.Count > 0 ? st[0].Score : 0;
                foreach (var (s, sc) in st) targets.Add((s, (int)(_p.HqSearchValue * sc / Math.Max(1, max))));
            }
            else if (HqRecheckDue && !FoiledWithin(KnownEnemyHq, _p.HqRecheckFoilDays)) targets.Add((KnownEnemyHq, _p.HqRecheckValue));
            foreach (var (s, v) in targets)
            {
                if (taken.Contains((MissionKind.Espionage, s)) || taken.Contains((MissionKind.Reconnaissance, s))) continue;
                if (KindUsable(MissionKind.Espionage)) jobs.Add(new Job(MissionKind.Espionage, s, null, v * _p.EspionageOverReconPercent / 100, "look " + s));
                if (recon && !(s == KnownEnemyHq && HqGroundDue) && KindUsable(MissionKind.Reconnaissance)) jobs.Add(new Job(MissionKind.Reconnaissance, s, null, v, "look " + s));
            }
        }
        // 2. Recruitment (B6c §7 list item 1): while the side has anyone left to recruit, up to MaxRecruiters running (never more than the pool
        // holds), at the capital (the Classic gathering system is not read: B6c §12 item 5; DEFAULT the capital, where the recruit appears)
        if (_p.MaxRecruiters > 0 && KindUsable(MissionKind.Recruitment) && _h.Missions.Recruit != null && Capital() is { } cap && Held(cap))
        {
            int want = Math.Min(_p.MaxRecruiters, _h.Characters.RecruitPoolOf(_side).Count) - own.Count(m => m.Kind == MissionKind.Recruitment);
            for (int i = 0; i < want; i++) jobs.Add(new Job(MissionKind.Recruitment, cap, null, _p.RecruitValue, "recruit " + i));
        }
        // 3. Subdue own systems in uprising
        foreach (var s in HeldSystems())
            if (OwnUprising(s) && Free(MissionKind.SubdueUprising, s)) jobs.Add(new Job(MissionKind.SubdueUprising, s, null, _p.SubdueValue, "subdue " + s));
        // 4. Rescue own prisoners (own characters: the side knows where they are held). A prisoner held aboard his captor's fleet (QA-7) is
        // located where that fleet stands, and can be rescued only while it stands at a system (m5-missions TargetReason: LocationOf); the AI
        // leaves him there (QA-13: such tries practically never succeed, 3 rescues in 458 tries over 8 Medium mirrors).
        foreach (var c in _h.Characters.InPlay)
            if (c.Side == _side && c.Status == CharacterStatus.Captured && _h.Characters.LocationOf(c) is { } held && !takenChar.Contains(c.Id) && KindUsable(MissionKind.Rescue)
                && c.HeldAboard == 0)
                jobs.Add(new Job(MissionKind.Rescue, held, c.Id, _p.RescueValue * (IsKey(c) ? 2 : 1), "char " + c.Id));
        // 5. Abduction of enemy characters the side has seen
        if (KindUsable(MissionKind.Abduction))
            foreach (var (id, s) in EnemyCharactersSeen())
                if (!takenChar.Contains(id))
                    jobs.Add(new Job(MissionKind.Abduction, s, id, AbductionJobValue(id), "char " + id));
        // 5b. Key hunt (KeyHunt): ahead, spies look for the enemy keys the side must still capture; a look that finds one makes him a target of 5
        if (KeyHuntOn() && KindUsable(MissionKind.Espionage))
        {
            int want = _p.KeyHuntLooks - own.Count(m => m.Kind == MissionKind.Espionage);
            foreach (var (s, lastSeen) in KeyHuntTargets())
            {
                if (want <= 0) break;
                if (taken.Contains((MissionKind.Espionage, s))) continue;
                jobs.Add(new Job(MissionKind.Espionage, s, null, _p.KeyHuntValue * (lastSeen ? 2 : 1), "look " + s));
                want--;
            }
        }
        // 5c. blind hunt (QA-19): the picture shows no enemy system while the game goes on, so spies look where the side looked longest ago
        if (BlindOn() && KindUsable(MissionKind.Espionage))
        {
            int want = _p.BlindLooks - own.Count(m => m.Kind == MissionKind.Espionage);
            foreach (var s in BlindLookTargets())
            {
                if (want <= 0) break;
                if (taken.Contains((MissionKind.Espionage, s)) || jobs.Any(j => j.Kind == MissionKind.Espionage && j.System == s)) continue;
                jobs.Add(new Job(MissionKind.Espionage, s, null, _p.BlindLookValue, "look " + s));
                want--;
            }
        }
        // 5d. BooksTalentWindow (AI trainer 2026-11-07, QA-97): a known-Talent agent stands free and the Collective's picture of Charter is older
        // than BooksCharterLookDays, so a spy looks at Charter (group D shows who is there) before the agent goes
        const string booksCharter = Praedra.Core.Control.ControlModule.CapitalSystem;
        if (BooksCharterLookDue() && Free(MissionKind.Espionage, booksCharter) && !jobs.Any(j => j.Kind == MissionKind.Espionage && j.System == booksCharter))
            jobs.Add(new Job(MissionKind.Espionage, booksCharter, null, _p.BooksCharterLookValue, "look " + booksCharter));
        // 6. Diplomacy: own systems of low support, neutral systems on the border (picture's owner fresh enough)
        if (KindUsable(MissionKind.Diplomacy))
        {
            var hops = Hops(); var g = _h.Data.Galaxy;
            int stop = Math.Max(1, _p.DiplomacyStopSupport);
            foreach (var s in HeldSystems())
                if (!OwnUprising(s) && SupportSeen(s) is int sup && sup < _p.DiplomacyOwnBelow && Free(MissionKind.Diplomacy, s) && _h.Economy.SlotsOf(s).Populated)
                    jobs.Add(new Job(MissionKind.Diplomacy, s, null, _p.DiplomacyValue * (stop - sup) / stop, "diplomacy " + s));
            // SafeHearth: the Hearth's world is kept loyal first (a world below JoinSupport with no troops turns: m2-control-and-capture)
            if (_p.SafeHearth && OwnHearth() is { } hqw && Held(hqw) && !OwnUprising(hqw) && Free(MissionKind.Diplomacy, hqw)
                && SupportSeen(hqw) is int hs && hs < _p.HearthDiplomacyBelow && _h.Economy.SlotsOf(hqw).Populated)
                jobs.Add(new Job(MissionKind.Diplomacy, hqw, null, _p.HearthDiplomacyValue, "diplomacy " + hqw));
            foreach (var sys in g.Systems)
            {
                string s = sys.Name;
                if (hops[sys.Index] == 0 || hops[sys.Index] > _p.DiplomacyHops || !Free(MissionKind.Diplomacy, s) || Destroyed(s)) continue;
                if (!OwnerSeen(s, out var owner, out int age) || owner != null || age > _p.MissionOwnerTrustDays) continue;
                if (!SlotsSeen(s).Populated || SupportSeen(s) is not int sup || sup >= stop) continue;
                jobs.Add(new Job(MissionKind.Diplomacy, s, null, _p.DiplomacyValue * (stop - sup) / stop * _p.NeutralDiplomacyPercent / 100, "diplomacy " + s));
            }
        }
        // 7. Collective subversion: Incite and Sabotage on enemy systems near the border where no defender is believed; Cells: farther,
        // defended or not (the expected value weighs the detection), plus Spike the Harvester and the watch looks
        if (_side == Side.Collective)
        {
            // HarvesterYardValue (Paul 2026-10-27): a harvester seen under construction draws Spike teams, at any distance
            // rule: m5-missions §6 Spike the Harvester, m5-harvester §5 (SpikeInYard: an unfinished harvester in a yard is a target, Paul 2026-10-27)
            if (HarvesterYardHuntOn && KindUsable(MissionKind.SpikeTheHarvester) && _h.Harvester.Params.SpikeInYard)
                foreach (var s in HarvesterBuildSeenAt())
                    for (int k = own.Count(m => m.Kind == MissionKind.SpikeTheHarvester && m.Target == s); k < _p.HarvesterYardSaboteurs; k++)
                        jobs.Add(new Job(MissionKind.SpikeTheHarvester, s, null, _p.HarvesterYardValue, $"{HarvesterYardGroup}{s} #{k}"));
            var hops = Hops();
            int reach = CellsOn ? Math.Max(_p.TargetHops, _p.CellsHops) : _p.TargetHops;
            foreach (var sys in _h.Data.Galaxy.Systems)
            {
                string s = sys.Name;
                if (hops[sys.Index] == 0 || hops[sys.Index] > reach || Destroyed(s)) continue;
                if (!OwnerSeen(s, out var owner, out int age) || owner != Enemy || age > _p.MissionOwnerTrustDays) continue;
                if (!CellsOn && MissionDefendersAt(s).Count > 0) continue;
                // rule: ai tuning, SimpleAiParams.Campaign: worth more in the campaign's sector, its defences most of all
                bool inCampaign = CampaignOf(sys) != null;
                if (InciteAllowedAt(s) && SlotsSeen(s).Populated && Free(MissionKind.InciteUprising, s)) jobs.Add(new Job(MissionKind.InciteUprising, s, null, CampaignAgentValue(s, _p.InciteValue, MissionKind.InciteUprising), "subvert " + s));
                int fac = FacilitiesAt(s);
                int sab = _p.SabotageValuePerFacility * fac + (inCampaign ? _p.CampaignDefenceValue * DefencesSeenAt(s) : 0);
                if (fac > 0 && Free(MissionKind.Sabotage, s)) jobs.Add(new Job(MissionKind.Sabotage, s, null, CampaignAgentValue(s, sab, MissionKind.Sabotage), "subvert " + s));
            }
            if (CellsOn)
            {
                // rule: m5-missions §6 Spike the Harvester (target: a system holding a completed harvester of the other side), m5-harvester §5
                if (KindUsable(MissionKind.SpikeTheHarvester))
                    foreach (var s in HarvesterSeenAt())
                        if (Free(MissionKind.SpikeTheHarvester, s)) jobs.Add(new Job(MissionKind.SpikeTheHarvester, s, null, _p.SpikeValue, "spike " + s));
                // the watch: Espionage writes group C and D (m5-fog-and-hq §F2), so raids and subversion aim at what is there now
                if (KindUsable(MissionKind.Espionage) && HarvesterYardHuntOn)
                {
                    // HarvesterYardValue: the spies look for a harvester being built where the Hand stacks its shipyards, at any distance
                    var forges = HarvesterWatchTargets();
                    var building = HarvesterBuildSeenAt().ToHashSet(StringComparer.Ordinal);
                    int want = _p.WatchLooks - own.Count(m => m.Kind == MissionKind.Espionage && forges.Contains(m.Target));
                    foreach (var s in forges)
                    {
                        if (want <= 0) break;
                        if (!Free(MissionKind.Espionage, s)) continue;
                        jobs.Add(new Job(MissionKind.Espionage, s, null, Math.Max(_p.WatchValue, _p.HarvesterYardValue / 2), (building.Contains(s) ? HarvesterLookGroup : "look ") + s));
                        want--;
                    }
                }
                if (KindUsable(MissionKind.Espionage))
                {
                    int want = _p.WatchLooks - own.Count(m => m.Kind == MissionKind.Espionage);
                    foreach (var s in WatchTargets(hops, reach))
                    {
                        if (want <= 0) break;
                        if (!Free(MissionKind.Espionage, s) || jobs.Any(j => j.Kind == MissionKind.Espionage && j.System == s)) continue;
                        jobs.Add(new Job(MissionKind.Espionage, s, null, _p.WatchValue, "look " + s));
                        want--;
                    }
                }
            }
        }
        // 7b. Campaign preparation (SimpleAiParams.Campaign): looks at the sector's enemy worlds whose picture is old, so the sabotage and the
        // invasion aim at what is there now
        foreach (var prep in Campaigns().Where(c => c.Strike == 0).Select(c => c.Sector).ToList())
        {
            if (!KindUsable(MissionKind.Espionage)) break;
            int want = _p.CampaignLooks - own.Count(m => m.Kind == MissionKind.Espionage && _h.Data.Galaxy.TryFindSystem(m.Target, out int ti) && InFront(_h.Data.Galaxy.Systems[ti], prep));
            foreach (var sys in _h.Data.Galaxy.Systems)
            {
                if (want <= 0) break;
                string s = sys.Name;
                if (!InFront(sys, prep) || Destroyed(s) || !Free(MissionKind.Espionage, s) || jobs.Any(j => j.Kind == MissionKind.Espionage && j.System == s)) continue;
                if (!OwnerSeen(s, out var owner, out int age) || owner != Enemy || age <= _p.CampaignLookDays) continue;
                jobs.Add(new Job(MissionKind.Espionage, s, null, _p.CampaignLookValue, "campaign look " + s));
                want--;
            }
        }
        // 8. Research: one mission per track (ships: up to ShipResearchMissions, each at its own system), at a held system with a yard of the
        // track's family (m5-research CanResearch). rule: ai tuning, SimpleAiParams.ShipResearchMissions (AI trainer 2026-11-26)
        foreach (var (kind, track) in new[] { (MissionKind.ShipResearch, ResearchKind.Ship), (MissionKind.TroopResearch, ResearchKind.Troop), (MissionKind.FacilityResearch, ResearchKind.Facility) })
        {
            if (!KindUsable(kind)) continue;
            bool ships = track == ResearchKind.Ship;
            int want = (ships ? Math.Max(1, _p.ShipResearchMissions) : 1) - own.Count(m => m.Kind == kind);
            if (want <= 0 || _h.Research.Exhausted(_side, track)) continue;
            int value = ships && _p.ShipResearchValue > 0 ? _p.ShipResearchValue
                : track == ResearchKind.Facility && _p.FacilityResearchValue > 0 && _side == Side.Collective ? _p.FacilityResearchValue : _p.ResearchValue;
            // ships: several teams may work at one site (m5-missions §Targets: any held system with a shipyard), as shipyards stack on few systems
            var sites = HeldSystems().Where(s => (ships ? KindUsable(kind) : Free(kind, s)) && _h.Research.CanResearch(_side, track, s) == null).ToList();
            for (int k = 0; k < want && sites.Count > 0 && (ships || k < sites.Count); k++)
            {
                string site = sites[k % sites.Count];
                jobs.Add(new Job(kind, site, null, value, "research " + kind + " " + site + (ships ? " #" + k : "")));
            }
        }
        return jobs;
    }

    /// <summary>
    /// Cells watch: enemy-held systems within <paramref name="reach"/> lanes whose ground picture is missing or older than WatchStaleDays,
    /// most facilities seen first, then nearest, then name. Without fog the side sees everything, so there is nothing to watch.
    /// </summary>
    private List<string> WatchTargets(int[] hops, int reach)
    {
        if (_view == null) return new List<string>();
        var list = new List<(string S, int Fac, int Hops)>();
        foreach (var sys in _h.Data.Galaxy.Systems)
        {
            string s = sys.Name;
            if (hops[sys.Index] == 0 || hops[sys.Index] > reach || !IsEnemyHeld(s) || Destroyed(s)) continue;
            var g = _view.Picture(s)?.Ground;
            if (g != null && AgeOf(g) <= _p.WatchStaleDays) continue;
            list.Add((s, FacilitiesAt(s), hops[sys.Index]));
        }
        return list.OrderByDescending(t => t.Fac).ThenBy(t => t.Hops).ThenBy(t => t.S, StringComparer.Ordinal).Select(t => t.S).ToList();
    }

    /// <summary>
    /// HarvesterYardValue: Hand worlds at any distance with at least HarvesterWatchShipyards shipyards seen and a facility picture (group C, which
    /// carries HarvesterQueued) older than WatchStaleDays; most shipyards first, then name. Fog only.
    /// </summary>
    private List<string> HarvesterWatchTargets()
    {
        if (_view == null) return new List<string>();
        var list = new List<(string S, int Yards)>();
        var building = HarvesterBuildSeenAt().ToHashSet(StringComparer.Ordinal);
        foreach (var sys in _h.Data.Galaxy.Systems)
        {
            string s = sys.Name;
            if (!IsEnemyHeld(s) || Destroyed(s)) continue;
            if (building.Contains(s)) // QA-60: a build already seen is looked at again once the sighting is stale, first, whatever its shipyards
            {
                if (_view.Picture(s)?.HarvesterQueued is { } q && AgeOf(q) > _p.WatchStaleDays) list.Add((s, int.MaxValue));
                continue;
            }
            var c = _view.Picture(s)?.Facilities;
            if (c == null || AgeOf(c) <= _p.WatchStaleDays) continue;
            int yards = ShipyardsSeenAt(s);
            if (yards >= _p.HarvesterWatchShipyards) list.Add((s, yards));
        }
        return list.OrderByDescending(t => t.Yards).ThenBy(t => t.S, StringComparer.Ordinal).Select(t => t.S).ToList();
    }

    /// <summary>
    /// An Abduction's value: a major character is worth twice AbductionValue; one of the side's standard victory keys is worth VictoryKeyValue
    /// once the side is ahead (KeyAhead), when that is set.
    /// </summary>
    private int AbductionJobValue(int id)
    {
        if (_p.VictoryKeyValue > 0 && IsVictoryKey(id) && KeyAhead()) return _p.VictoryKeyValue;
        return _p.AbductionValue * (_h.Characters.Data.Get(id).Kind == CharacterKind.Major ? 2 : 1);
    }

    /// <summary>
    /// Most diplomats out at once: MaxDiplomats, and for the Collective holding Charter at least AfterCharterDiplomats (its fresh conquests need
    /// their people won over to free their garrisons, m2-uprisings-and-garrison §Required garrison N).
    /// </summary>
    internal int DiplomatsWanted() =>
        _side == Side.Collective && Held(Praedra.Core.Control.ControlModule.CapitalSystem) ? Math.Max(_p.MaxDiplomats, _p.AfterCharterDiplomats) : _p.MaxDiplomats;

    private static bool Repeats(MissionKind k) => k is MissionKind.Diplomacy or MissionKind.SubdueUprising or MissionKind.InciteUprising
        or MissionKind.ShipResearch or MissionKind.TroopResearch or MissionKind.FacilityResearch;

    private static Skill? ResearchSkillOf(MissionKind k) => k switch
    {
        MissionKind.ShipResearch => Characters.Skill.ShipDesign, MissionKind.FacilityResearch => Characters.Skill.FacilityDesign,
        MissionKind.TroopResearch => Characters.Skill.TroopTraining, _ => null,
    };

    /// <summary>Tests: the Abduction chance (percent) the planner reads for the character against the target at the system.</summary>
    internal int AbductionPercentEstimate(CharacterRecord c, int target, string system) =>
        SuccessPercent(s => Skill(c, s), new Job(MissionKind.Abduction, system, target, 0, "test"));

    /// <summary>
    /// The success chance (percent) of one member (its skills read through sk), from the core's table for the kind (m5-missions §Mission records: the table input). Recon
    /// succeeds by itself; Incite counts as a success while it works (its incident term, m5-missions §7, needs no roll); Research is the skill.
    /// </summary>
    private int SuccessPercent(Func<Skill, int> sk, Job j)
    {
        var mi = _h.Missions; var rec = mi.Data.Get(j.Kind);
        int Table(int x) => rec.Table == null ? 0 : mi.Lookup(mi.Data.Table(rec.Table), x);
        int sup = SupportSeen(j.System) ?? 50;
        switch (j.Kind)
        {
            case MissionKind.Reconnaissance: case MissionKind.InciteUprising: return 100;
            case MissionKind.Recruitment: return Table(sk(Characters.Skill.Leadership) - mi.Params.RecruitSystemTerm);
            case MissionKind.Espionage: return Table(sk(Characters.Skill.Espionage));
            case MissionKind.Diplomacy: return Table(sup - (100 - sup) + sk(Characters.Skill.Diplomacy));
            case MissionKind.SubdueUprising: return Table((100 - sup) - sup + sk(Characters.Skill.Leadership));
            case MissionKind.Rescue: return Table(sk(Characters.Skill.Combat));
            case MissionKind.Sabotage: case MissionKind.SpikeTheHarvester: // both read (combat + espionage) / 2 (m5-missions §Mission records)
                {
                    int com = sk(Characters.Skill.Combat), esp = sk(Characters.Skill.Espionage);
                    return Table(mi.Params.SabotageSkill == SabotageSkill.Combat ? com : (com + esp) / 2);
                }
            case MissionKind.Abduction:
                {
                    // the target's combat is not known: its record's base plus half its variance (static character data)
                    var k = _h.Characters.Data.Get(j.TargetCharacter!.Value);
                    int est = k.SkillBase[(int)Characters.Skill.Combat] + k.SkillVariance[(int)Characters.Skill.Combat] / 2;
                    int pct = Table(sk(Characters.Skill.Combat) - est);
                    // rule: m5-missions §6a.3: a key target's chance is min(table, cap_percent), a published rule (the key-target file), not hidden
                    // information; without it the AI believed 95% at The Chair where the real chance is 2% (PR #92 probe, seed 9: 20 tries, 0 captures)
                    return _p.AbductionKeyCap && mi.IsKeyTarget(j.Kind, j.TargetCharacter, out int cap) ? Math.Min(pct, cap) : pct;
                }
            default: return ResearchSkillOf(j.Kind) is Skill rs ? Math.Min(100, sk(rs)) : 0;
        }
    }

    /// <summary>A sure thing in basis points (the planner's unit for P(not detected)).</summary>
    private const int BasisPointsWhole = 10000;

    /// <summary>
    /// P(not detected) in basis points (10000 = sure) for a one-member team of this espionage against the defenders the side believes are at
    /// the system: the product over the defenders of (100 - FOILTB(x)) / 100, x = DetectionX with the team's special forces (0 or 1) (m5-missions
    /// §3; no decoys).
    /// </summary>
    private int UnseenBasisPoints(int espionage, string system, int specialForces = 0)
    {
        long p = BasisPointsWhole;
        foreach (var d in MissionDefendersAt(system))
        {
            int chance = _h.Missions.FoilChance(_h.Missions.DetectionX(espionage, d.Detection, specialForces, d.OfficerEspionage));
            p = p * Math.Max(0, 100 - chance) / 100;
            if (p == 0) break;
        }
        return (int)p;
    }

    /// <summary>The planner's floor for the kind (B6c §7 character filters, inclusive) and the skill it reads, through sk.</summary>
    private (int Floor, int Skill) FloorAndSkill(Func<Skill, int> sk, MissionKind k) => k switch
    {
        MissionKind.Diplomacy => (_p.DiplomacyMinSkill, sk(Characters.Skill.Diplomacy)),
        MissionKind.SubdueUprising or MissionKind.InciteUprising => (_p.LeadershipMinSkill, sk(Characters.Skill.Leadership)),
        MissionKind.Recruitment => (_p.RecruitMinLeadership, sk(Characters.Skill.Leadership)),
        MissionKind.Rescue or MissionKind.Abduction or MissionKind.Sabotage or MissionKind.SpikeTheHarvester => (_p.CombatMinSkill, sk(Characters.Skill.Combat)),
        MissionKind.Espionage or MissionKind.Reconnaissance => (_p.SpyMinEspionage, sk(Characters.Skill.Espionage)),
        _ => (_p.ResearchMinSkill, ResearchSkillOf(k) is Skill rs ? sk(rs) : 0),
    };

    /// <summary>The planner's expected value of sending the character on the job (null = not allowed or too poor a chance).</summary>
    private long? Expected(CharacterRecord c, Job j, int? risk = null)
    {
        var mi = _h.Missions;
        if (!mi.CanDo(c, j.Kind)) return null;
        if (c.System != j.System && OriginGuarded(c.System!)) return null; // GuardedOriginWait (QA-136): SimpleAiCollectivePlans.cs
        Func<Skill, int> sk = s => Skill(c, s);
        var (floor, skill) = FloorAndSkill(sk, j.Kind);
        if (skill < floor) return null;
        bool key = IsKey(c);
        var rec = mi.Data.Get(j.Kind);
        int defenders = rec.Foilable ? MissionDefendersAt(j.System).Count : 0;
        if (key && (NoKeyKinds.Contains(j.Kind) || (_h.Characters.Params.MajorsCanDie && defenders > 0))) return null;
        if (_p.LeaderMarks && j.Kind == MissionKind.Diplomacy && c.Id == _h.Characters.Params.Chair) return null; // B6c §7: The Chair is never a diplomat
        var n = mi.Data.Numbers;
        int speed = c.Id == n.MidwifeCharacterId ? n.RunnerLines : n.GroupSpeed; // m5-missions §1 group speed (a lone Midwife flies at 50)
        return Score(j, sk, c.System!, speed, 0, key ? _p.KeyCharacterValuePercent : 100, risk ?? LeaderRisk(c, j));
    }

    /// <summary>The planner's value of a job of this kind for the character (tests): its own LeaderRisk, or <paramref name="risk"/> in its place.</summary>
    internal long? ExpectedAt(CharacterRecord c, MissionKind kind, string system, int? targetCharacter, int value, int? risk = null) =>
        Expected(c, new Job(kind, system, targetCharacter, value, "test"), risk);

    /// <summary>
    /// MissionRiskPercent (Collective; Rooster 2026-11-28, after QA-136 and Maverick's #443 count): the chance, in percent, that the leader is
    /// lost on the job as the side can reckon it: foiled (100 - P(unseen), the defenders seen) and caught in the escape duel (m5-missions §4:
    /// RLEVADTB(combat - the guard's commander), the commander read as the best base combat among the enemy leaders the side has seen standing
    /// there (EnemyCharactersSeen, fog-only; base skill because Talent is hidden), 0 when it has seen none, as the duel itself takes 0 for no commander), plus seen coming by the target's guards (m5-fog-and-hq §N6e: a
    /// world the enemy holds, per regiment seen, capped; the General unknown) times MissionSeenLossPercent. Scaled by MissionRiskPercent;
    /// 0 = no such cost (DEFAULT).
    /// </summary>
    private int LeaderRisk(CharacterRecord c, Job j) => LeaderRiskAt(c, j.Kind, j.System);

    /// <summary>LeaderRisk for a job of this kind at this system (internal for the tests).</summary>
    internal int LeaderRiskAt(CharacterRecord c, MissionKind kind, string system)
    {
        if (_p.MissionRiskPercent <= 0 || _side != Side.Collective) return 0;
        var mi = _h.Missions;
        var rec = mi.Data.Get(kind);
        int foil = rec.Foilable ? 100 - UnseenBasisPoints(Skill(c, Characters.Skill.Espionage), system) / 100 : 0;
        int x = Skill(c, Characters.Skill.Combat) - SeenCaptorCombat(system); // m5-missions §4 escape duel: member combat - the guard's commander
        int escape = mi.Data.Evade is { } ev ? MissionModule.Lookup(ev, x, MstbLookupMode.Step, MstbBelowFirstRow.FirstRowValue) : 50;
        int lost = foil * (100 - escape) / 100;
        var fp = _h.Fog.Params;
        if (fp.GuardsSeeInbound && system != c.System && IsEnemyHeld(system))
            lost += Math.Min(fp.GuardRegimentCapPercent, fp.GuardRegimentPercent * DefendersAt(system)) * _p.MissionSeenLossPercent / 100;
        return Math.Min(100, lost) * _p.MissionRiskPercent / 100;
    }

    /// <summary>The best base combat among the enemy leaders the side has seen standing at the system (0 = none seen), once per pass.</summary>
    private int SeenCaptorCombat(string system)
    {
        var map = _pass?.CaptorCombat;
        if (map == null)
        {
            map = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var (id, s) in EnemyCharactersSeen())
                if (_h.Characters.Get(id) is { } e)
                    map[s] = Math.Max(map.TryGetValue(s, out var v) ? v : 0, e.BaseSkill(Characters.Skill.Combat));
            if (_pass != null) _pass.CaptorCombat = map;
        }
        return map.TryGetValue(system, out var best) ? best : 0;
    }

    /// <summary>
    /// The planner's expected value of sending the special force alone on the job (null = its class mission bit is not in the record's mask, a
    /// floor is missed or too poor a chance). It uses its class columns as skills (m5-missions §Special forces) and flies at the group speed.
    /// </summary>
    private long? ExpectedSf(EconObject o, SpecialForceClass k, Job j)
    {
        var mi = _h.Missions;
        if ((k.MissionBit & mi.Data.Get(j.Kind).SpecialForceMask) == 0) return null;
        if (o.System != j.System && OriginGuarded(o.System!)) return null; // GuardedOriginWait (QA-136): SimpleAiCollectivePlans.cs
        Func<Skill, int> sk = s => s switch
        {
            Characters.Skill.Espionage => k.Espionage, Characters.Skill.Combat => k.Combat, Characters.Skill.Leadership => k.Leadership, _ => 0,
        };
        var (floor, skill) = FloorAndSkill(sk, j.Kind);
        if (skill < floor) return null;
        return Score(j, sk, o.System!, mi.Data.Numbers.GroupSpeed, 1, 100);
    }

    /// <summary>value x chance / (travel ticks + MissionTravelBias) for a one-member team standing at <paramref name="at"/>.</summary>
    private long? Score(Job j, Func<Skill, int> sk, string at, int speed, int specialForces, int valuePercent, int risk = 0)
    {
        var rec = _h.Missions.Data.Get(j.Kind);
        int unseen = rec.Foilable ? UnseenBasisPoints(sk(Characters.Skill.Espionage), j.System, specialForces) : 10000;
        int pct = SuccessPercent(sk, j);
        int chance = (int)((long)unseen * pct / 10000) - risk; // percent; MissionRiskPercent: less the chance the leader is lost
        // a victory key (VictoryKeysSkipOddsFloor): no odds floor; it competes on value x honest chance, in basis points (a 2% cap rounds to 0 in percent)
        bool key = _p.VictoryKeysSkipOddsFloor && j.Kind == MissionKind.Abduction && j.TargetCharacter is int t && IsVictoryKey(t);
        // HarvesterYardMinOddsPercent (QA-60): a harvester seen in the yard is worth long odds, Spike teams and re-looks alike
        bool yard = j.Group.StartsWith(HarvesterYardGroup, StringComparison.Ordinal) || j.Group.StartsWith(HarvesterLookGroup, StringComparison.Ordinal);
        int floor = yard ? _p.HarvesterYardMinOddsPercent : Repeats(j.Kind) ? _p.RepeatMinOddsPercent : _p.MissionMinOddsPercent;
        if (!key && (chance < floor || chance <= 0)) return null;
        int ticks = TicksCached(at, j.System, speed);
        if (ticks == int.MaxValue) return null;
        long value = j.Value * valuePercent / 100;
        if (key) { long bp = (long)unseen * pct / 100 - risk * 100L; return bp > 0 ? value * bp / (ticks + _p.MissionTravelBias) : null; }
        return value * chance * 100 / (ticks + _p.MissionTravelBias);
    }

    // ================================================================== probe speculators on the HQ hunt (HuntSpeculators)

    /// <summary>The side's completed speculators of HuntSpeculatorClass, standing landed on a held system and not in a mission (object id order).</summary>
    private List<EconObject> FreeSpeculators() => _h.Economy.Objects
        .Where(o => o.Category == ObjectCategory.SpecialForce && o.Side == _side && o.Completed && o.Class == _p.HuntSpeculatorClass && o.AboardShip == 0
                    && o.System != null && Held(o.System) && !_h.Missions.IsSpecialForceBusy(o.Id))
        .OrderBy(o => o.Id).ToList();

    private bool SpeculatorHuntOn => HqHuntOn && KnownEnemyHq == null && KindUsable(MissionKind.Reconnaissance) && _h.Fog.Params.ReconRevealsFacilities;

    /// <summary>
    /// Every free speculator goes alone on a Reconnaissance (m5-missions §Orders StartMission: a special force whose bit is in the record's mask is a
    /// team on its own) of an HQ search target of the deeper list (SpeculatorSearchTargets) that no own Espionage or Reconnaissance works yet: best
    /// search score per day of travel first. Targets the characters were sent to today are taken (their orders come first in the queue).
    /// </summary>
    private void PlanSpeculatorLooks()
    {
        if (!SpeculatorHuntOn) return;
        var speculators = FreeSpeculators();
        if (speculators.Count == 0) return;
        var taken = new HashSet<string>(OwnMissions().Where(m => m.Kind is MissionKind.Espionage or MissionKind.Reconnaissance).Select(m => m.Target), StringComparer.Ordinal);
        taken.UnionWith(_looksToday);
        var targets = SearchTargets(_p.SpeculatorSearchTargets);
        int speed = _h.Missions.Data.Numbers.GroupSpeed;
        foreach (var d in speculators)
        {
            string? best = null; long bestScore = 0;
            foreach (var (s, sc) in targets)
            {
                if (taken.Contains(s)) continue;
                int ticks = TicksCached(d.System!, s, speed);
                if (ticks == int.MaxValue) continue;
                long score = sc * 1000 / (ticks + _p.MissionTravelBias);
                if (score > bestScore) { bestScore = score; best = s; }
            }
            if (best == null) return;
            var target = best; var id = d.Id;
            long seq = _h.Game.Submit(sq => new StartMissionOrder(sq, _side, MissionKind.Reconnaissance, new List<int>(), new List<int> { id }, new List<int>(), target));
            Note(seq, "MissionReconnaissance", $"speculator {id} from {d.System} to {target} ev {bestScore}");
            taken.Add(target);
        }
    }

    /// <summary>Production: keep HuntSpeculators speculators (built or queued) while the speculator hunt is on, built at the training yard nearest the spy base.</summary>
    private void PlanSpeculatorBuild()
    {
        if (_p.HuntSpeculators <= 0 || !SpeculatorHuntOn || !Available(_p.HuntSpeculatorClass)) return;
        int have = _h.Economy.Objects.Count(o => o.Category == ObjectCategory.SpecialForce && o.Side == _side && o.Class == _p.HuntSpeculatorClass);
        int want = _p.HuntSpeculators - have;
        if (want <= 0 || Budget < want * Maint(_p.HuntSpeculatorClass)) return;
        string dest = SpyBase() ?? Capital() ?? "";
        if (dest == "") return;
        var yard = TrainingYardNear(dest, ObjectCategory.SpecialForce);
        if (yard == null) return;
        long seq = _h.Construction.SubmitBuild(_side, yard, YardFamily.Training, _p.HuntSpeculatorClass, want, dest == yard ? null : dest);
        Note(seq, "Build", $"{want} x {_p.HuntSpeculatorClass} at {yard} for {dest} (HQ hunt)");
        _busy.Add((yard, YardFamily.Training));
        _plannedLoad += want * Maint(_p.HuntSpeculatorClass);
    }

    // ================================================================== special forces as mission agents (SpecialForceAgents, QA-6)

    /// <summary>
    /// The side's completed special forces free to go alone on a mission: landed on a held system, not in a mission, of a class with a mission
    /// bit; the HQ-hunt speculators (HuntSpeculatorClass, while HuntSpeculators is on) are the speculator planner's. Object id order.
    /// </summary>
    private List<(EconObject O, SpecialForceClass K)> FreeAgentForces()
    {
        var list = new List<(EconObject, SpecialForceClass)>();
        foreach (var o in _h.Economy.Objects.Where(o => o.Category == ObjectCategory.SpecialForce && o.Side == _side && o.Completed && o.AboardShip == 0
                     && o.System != null && Held(o.System) && !_h.Missions.IsSpecialForceBusy(o.Id)).OrderBy(o => o.Id))
        {
            if (_p.HuntSpeculators > 0 && o.Class == _p.HuntSpeculatorClass) continue;
            if (_h.Troops.Data.SpecialForce(o.Class) is { MissionBit: > 0 } k) list.Add((o, k));
        }
        return list;
    }

    /// <summary>
    /// Production (B6b §9, module 5): while the side has fewer than SpecialForcesWanted special forces of its agent classes (built or queued),
    /// one more of the class it has fewest of (list order on a tie), at the training yard nearest the capital. One order per production review.
    /// </summary>
    private void PlanAgentForceBuild()
    {
        int wanted = CellsOn ? _p.CellsForcesWanted : _p.SpecialForcesWanted;
        if (!_p.UseCharactersAndMissions || !AgentForcesOn || wanted <= 0) return;
        var classes = _p.AgentForceClasses(_side).Where(Available).ToList();
        if (classes.Count == 0) return;
        var have = classes.ToDictionary(c => c, c => 0, StringComparer.Ordinal);
        foreach (var o in _h.Economy.Objects)
            if (o.Category == ObjectCategory.SpecialForce && o.Side == _side && have.ContainsKey(o.Class)) have[o.Class]++;
        if (have.Values.Sum() >= wanted) return;
        string cls = classes.OrderBy(c => have[c]).First(); // OrderBy is stable: list order on a tie
        if (Budget < Maint(cls)) return;
        string dest = Capital() ?? "";
        if (dest == "") return;
        var yard = TrainingYardNear(dest, ObjectCategory.SpecialForce);
        if (yard == null) return;
        long seq = _h.Construction.SubmitBuild(_side, yard, YardFamily.Training, cls, 1, null);
        Note(seq, "Build", $"1 x {cls} at {yard} (mission agent)");
        _busy.Add((yard, YardFamily.Training));
        _plannedLoad += Maint(cls);
    }
}
