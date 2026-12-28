using System;
using System.Collections.Generic;
using System.Linq;
using Praedra.Core.AI;
using Praedra.Core.Assault;
using Praedra.Core.Battle;
using Praedra.Core.Characters;
using Praedra.Core.Clock;
using Praedra.Core.Construction;
using Praedra.Core.Control;
using Praedra.Core.Defenses;
using Praedra.Core.Economy;
using Praedra.Core.Fleets;
using Praedra.Core.Fog;
using Praedra.Core.Setup;
using Praedra.Core.Support;
using Praedra.Core.Troops;

using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer;

/// <summary>The screens' bridge, part 2: the player's side's events become log messages, popups and pause reasons (moved unchanged from GameSession.cs).</summary>
public sealed partial class GameSession
{

    // Only the events the player's side may know: the fog's filtered feed (rule: m5-fog-and-hq §N8 event audience). A battle always has both
    // sides there, so its report still reaches the player.
    void ReadEvents(StepOutcome o)
    {
        var events = Fog.EventsFor(Player); _dayFrom = _printed;
        // QA-86: a fleet that merges on arrival is told once, as "joined", not as a fleet arriving
        _joinedNow.Clear();
        for (int k = _printed; k < events.Count; k++) if (events[k] is FleetJoined fj) _joinedNow.Add(fj.Fleet);
        for (; _printed < events.Count; _printed++)
        {
            bool combat = events[_printed] is Contact or ForcedStop or FleetRetreated or RetreatRefused or RetreatHeldByHoldBeam or BattleEnded or SystemCaptured
                or BombardmentStarted or BombardmentResolved or BombardCancelled or AssaultStarted or AssaultResolved or AssaultCancelled
                or Praedra.Core.Harvester.SystemDestroyed or Praedra.Core.Harvester.FleetDestroyedByHarvester or PursuitStarted or PursuitEnded;
            var cat = CategoryOf(events[_printed], combat);
            string tag = events[_printed].GetType().Name;
            foreach (var m0 in Describe(events[_printed], o))
            {
                var m = m0 with { Combat = combat || m0.Combat, Cat = cat, Tag = tag };
                Messages.Add(m);
                o.New.Add(m);
            }
        }
        if (Messages.Count > 3000) Messages.RemoveRange(0, Messages.Count - 2000);
    }

    readonly HashSet<int> _joinedNow = new();
    int _dayFrom; // where the events of the day being read begin in the player's feed

    bool Mine(Side? s) => s == Player;

    /// <summary>The log kind of an event (user story G4).</summary>
    static MsgCat CategoryOf(GameEvent e, bool combat)
    {
        if (combat) return MsgCat.Battles;
        switch (e)
        {
            case OrderRejected or OrderAccepted: return MsgCat.Orders;
            case FleetArrived or FleetJoined or FleetJoinFailed or ForcedStop or FleetRetreated or BlockadeStarted or BlockadeLifted or Contact or RegimentsLoaded or RegimentsUnloaded
                or SquadronsLoaded or SquadronsUnloaded or HqArrived: return MsgCat.Fleets;
            case FleetSighted or SensorReport or OwnerChangeSeen or HearthTipGiven or HarvesterQueuedSeen or HqSectorClueGiven or LeaderInboundSeen or TeamInboundSpotted: return MsgCat.Intel;
            case Praedra.Core.Research.ResearchLevelReached or AutoscrapWarning or ObjectScrapped or ProjectStarted or ProjectCancelled or UnitCompleted or UnitKeptAtYard
                or DeliveryArrived or DeliveryRefused: return MsgCat.Build;
        }
        string ns = e.GetType().Namespace ?? "";
        if (ns.EndsWith(".Characters", StringComparison.Ordinal) || ns.EndsWith(".Missions", StringComparison.Ordinal)) return MsgCat.Leaders;
        if (ns.EndsWith(".Harvester", StringComparison.Ordinal)) return MsgCat.Intel;
        return MsgCat.Systems;
    }

    IEnumerable<Message> Describe(GameEvent e, StepOutcome o)
    {
        int d = e.Day;
        switch (e)
        {
            case OrderRejected r when _pending.TryGetValue(r.Sequence, out var what):
            {
                _pending.Remove(r.Sequence);
                string why = _missionOrders.Contains(r.Sequence) ? WhyMission(r.Reason) : _charOrders.Contains(r.Sequence) ? WhyCharacter(r.Reason) : IsHqOrder(what) ? WhyHq(r.Reason) : Why(r.Reason);
                yield return new Message(d, $"Order refused: {what}. Reason: {why}.", null, MsgKind.Bad);
                break;
            }
            case OrderAccepted a when _pending.TryGetValue(a.Sequence, out var what) && IsHqOrder(what) && a.Path != null:
                _pending.Remove(a.Sequence);
                yield return new Message(d, $"HQ moving to {a.Path.Items[^1]}, arrives day {a.ArrivalDay} ({a.TotalTicks} days on the lanes).", a.Path.Items[^1], MsgKind.Info);
                break;
            case OrderAccepted a when _pending.TryGetValue(a.Sequence, out var what):
                _pending.Remove(a.Sequence);
                if (a.Path != null)
                    yield return new Message(d, $"{what}: {a.TotalTicks} days, arrives day {a.ArrivalDay}.", a.Path.Items[^1], MsgKind.Info);
                break;

            // ---- fleets
            case FleetArrived f when _joinedNow.Contains(f.Fleet):
                break;
            case FleetJoined j when Mine(j.Side):
            {
                string who = j.Ships.Items.Count() == 1 && Host.Economy.Find(j.Ships.Items.First()) is { } ship ? (ship.Name ?? ship.Class) : FleetName(j.Fleet);
                yield return new Message(d, $"{who} joined {FleetName(j.Into)} at {j.System}.", j.System, MsgKind.Info);
                break;
            }
            case FleetArrived f when Mine(FleetSide(f.Fleet)):
                yield return new Message(d, $"{FleetName(f.Fleet)} arrived at {f.System}.", f.System, MsgKind.Info);
                break;
            case FleetJoinFailed j when Mine(j.Side):
                yield return new Message(d, j.Reason == "gone"
                    ? $"{FleetName(j.Fleet)} reached {j.System}, but {FleetName(j.Into)} no longer exists: no merge."
                    : $"{FleetName(j.Fleet)} reached {j.System}, but {FleetName(j.Into)} {(j.Reason == "moving" ? "is moving" : "had left")}: no merge.", j.System, MsgKind.Warn);
                break;
            case FleetArrived f when OwnerOf(f.System) == Player:
                // red, as Needs you and the Trouble layer show an enemy fleet at your system (impeccable critique 2026-11-14)
                yield return new Message(d, $"Enemy fleet arrived at {f.System}.", f.System, MsgKind.Bad); // no enemy fleet names (§N8)
                break;
            case FleetSighted x when OwnerOf(x.System) != Player: // at your own systems FleetArrived already says it
                yield return new Message(d, $"Enemy fleet sighted at {x.System}: {x.Detail}.", x.System, MsgKind.Warn);
                break;
            case SensorReport x: // the core sends it to the station's owner only (rule: m5-fog-and-hq §N4)
                yield return new Message(d, $"Sensors: {SensorSizeWords(x.Size)} {(x.FleetSide == Side.Hand ? "Hand" : "Collective")} fleet heading for {x.System}, expected on day {x.ReachDay}.", x.System, MsgKind.Warn);
                break;
            case OwnerChangeSeen x:
                yield return new Message(d, $"News from {x.System}: now {(x.Now is Side n ? "held by the " + NameOf(n) : "neutral")} (was {(x.Was is Side was ? "the " + NameOf(was) + "'s" : "neutral")}).", x.System, MsgKind.Info);
                break;

            // ---- the Hearth (HqArrived reaches the Collective only; the departure is told by the accepted order above)
            case HqArrived h:
                yield return new Message(d, $"Your headquarters arrived at {h.System}.", h.System, MsgKind.Good);
                break;
            case HearthTipGiven x: // the core sends it to the spy's side only (rule: m5-fog-and-hq §N6a)
                yield return new Message(d, $"A spy heard where the Collective headquarters is: {x.System}.", x.System, MsgKind.Good);
                break;
            case LeaderInboundSeen x: // the spy's side only (rule: m5-fog-and-hq §N6d)
                yield return new Message(d, $"Spies report {CharName(x.Character)} travelling to {x.System}, arriving day {x.ReachDay}.", x.System, MsgKind.Good);
                break;
            case TeamInboundSpotted x: // the guards' side only (rule: m5-fog-and-hq §N6e)
                yield return new Message(d, x.Characters.Items.Count == 0
                    ? $"Guards at {x.System} see an enemy team on its way, arriving day {x.ReachDay}."
                    : $"Guards at {x.System} see an enemy team on its way: {string.Join(", ", x.Characters.Items.Select(CharName))}, arriving day {x.ReachDay}.", x.System, MsgKind.Good);
                break;
            case HarvesterQueuedSeen x: // the seeing side only (rule: m5-fog-and-hq §N6b)
                yield return new Message(d, $"Intelligence reports a harvester under construction at {x.System}.", x.System, MsgKind.Bad);
                break;
            case HqSectorClueGiven x: // the spy's side only (rule: m5-fog-and-hq §N6, §N6a)
                yield return x.Radius > 0 // influence zones on: an area around a world (rule: m6-influence-zones §Areas S5)
                    ? new Message(d, $"A spy heard the Collective headquarters is in the vicinity of {x.Sector}." /* Paul 2026-12-04 wording */, x.Sector, MsgKind.Good)
                    : new Message(d, $"A spy heard the Collective headquarters is somewhere in sector {x.Sector}.", null, MsgKind.Good);
                break;
            case HqDestroyed h:
                yield return new Message(d, $"The Collective headquarters was destroyed at {h.System} ({HqCauseWords(h.Cause)}).", h.System, Player == Side.Hand ? MsgKind.Good : MsgKind.Bad);
                break;
            case ForcedStop x when Mine(FleetSide(x.Fleet)):
                yield return new Message(d, $"{FleetName(x.Fleet)} was stopped at {x.System} by an enemy fleet.", x.System, MsgKind.Warn);
                break;
            case BlockadeStarted b when OwnerOf(b.System) == Player && b.Blockader != Player:
                // amber, as Needs you ("to watch"), the dashed map ring and the Trouble layer show a blockade (impeccable critique 2026-11-14)
                yield return new Message(d, $"{b.System} is blockaded by the enemy: mines and yards there stop.", b.System, MsgKind.Warn);
                break;
            case BlockadeLifted b when OwnerOf(b.System) == Player && b.Blockader != Player:
                yield return new Message(d, $"The blockade of {b.System} is over.", b.System, MsgKind.Good);
                break;
            case Contact c:
            {
                string key = $"{c.System}|{c.HandFleets}|{c.CollectiveFleets}";
                if (key != _lastContact)
                {
                    _lastContact = key;
                    yield return new Message(d, $"Enemy forces meet at {c.System}.", c.System, MsgKind.Warn);
                }
                break;
            }
            case FleetRetreated r:
                if (_battles.TryGetValue(r.From, out var rb))
                    rb.Retreats.Add($"{FleetCalled(r.Fleet, FleetSide(r.Fleet), true)} retreated to {r.To}");
                if (Mine(FleetSide(r.Fleet)))
                    yield return new Message(d, $"{FleetName(r.Fleet)} retreated from {r.From} to {r.To}.", r.From, MsgKind.Warn);
                break;

            case SquadronsLoaded q when Mine(FleetSide(q.Fleet)):
                yield return new Message(d, $"{q.Squadrons.Items.Count()} fighter squadron(s) loaded onto {FleetName(q.Fleet)} at {q.System}.", q.System, MsgKind.Info);
                break;
            case SquadronsUnloaded q when Mine(FleetSide(q.Fleet)):
                yield return new Message(d, $"{q.Squadrons.Items.Count()} fighter squadron(s) unloaded from {FleetName(q.Fleet)} at {q.System}.", q.System, MsgKind.Info);
                break;

            // ---- the win by control (rule: m5-setup-and-victory §Victory, capital and control): told to both sides
            case Praedra.Core.Victory.DominanceChanged x:
            {
                int pct = Host.Victory.Rules.DominanceSharePercent;
                if (x.Leader is not Side lead) yield return new Message(d, "Neither side holds enough of the galaxy for a win by control any more.", null, MsgKind.Info);
                else if (lead == Player) yield return new Message(d, $"You hold {pct}% of the claimed worlds and the enemy capital has fallen: keep it until day {x.DueDay} to win.", null, MsgKind.Good);
                else yield return new Message(d, $"The {NameOf(lead)} holds {pct}% of the claimed worlds: it wins on day {x.DueDay} unless you break its hold.", null, MsgKind.Bad);
                break;
            }

            // ---- battle
            case BattleStarted b:
                _battles[b.System] = new BattleDraft { Collective = b.CollectiveUnits.Items.ToList(), Hand = b.HandUnits.Items.ToList() };
                if (!_seen.Contains(b.System)) o.PauseReason ??= "battle";
                break;
            case UnitDestroyed u when _battles.TryGetValue(u.System, out var bd):
                // a unit aboard a ship (a regiment, a special force) is in neither list: whose it was comes from before the day ran
                bd.Lost.Add((u.Unit, bd.Collective.Contains(u.Unit) ? Side.Collective : bd.Hand.Contains(u.Unit) ? Side.Hand
                    : _sideOfUnit.TryGetValue(u.Unit, out var lostSide) ? lostSide : Side.Hand));
                break;
            // a special force of yours lost with its ship outside a battle (return fire on a bombardment): the battle report can't tell it
            // (Dev lead 2026-11-27; m5-missions §Spying from orbit 1, lost as regiments aboard)
            case UnitDestroyed u when u.Reason == UnitLossReason.ShipLost && _sfAboard.TryGetValue(u.Unit, out int sfFleet):
                yield return new Message(d, $"Your {SpecialForceName(u.Unit)} aboard {FleetName(sfFleet)} was lost with its ship at {u.System}.", u.System, MsgKind.Bad);
                break;
            // your special forces boarding and landing (m5-missions §Spying from orbit 1): yours only, a line for each order
            // the morning snapshot is kept current, so one that boards and is lost with its ship the same day still gets its line (Ponytail on #415)
            case Praedra.Core.Missions.SpecialForcesLoaded x when x.Side == Player:
                foreach (int id in x.SpecialForces.Items) _sfAboard[id] = x.Fleet;
                yield return new Message(d, $"{SpecialForcesWords(x.SpecialForces.Items)} boarded {FleetName(x.Fleet)} at {x.System}.", x.System, MsgKind.Info);
                break;
            case Praedra.Core.Missions.SpecialForcesUnloaded x when x.Side == Player:
                foreach (int id in x.SpecialForces.Items) _sfAboard.Remove(id);
                yield return new Message(d, $"{SpecialForcesWords(x.SpecialForces.Items)} landed from {FleetName(x.Fleet)} at {x.System}.", x.System, MsgKind.Info);
                break;
            case BattleEnded be:
                // QA round 204: the player's held ships are one news line per battle, not one per ship
                if (_battles.TryGetValue(be.Result.System, out var ebd) && ebd.MineHeld.Count > 0)
                    yield return new Message(d, ebd.MineHeld.Count == 1
                        ? $"At {be.Result.System}, your {Group(ebd.MineHeld)} was held by an enemy Hold beam and could not leave the battle."
                        : $"At {be.Result.System}, {ebd.MineHeld.Count} of your ships ({Group(ebd.MineHeld)}) were held by enemy Hold beams and could not leave the battle.", be.Result.System, MsgKind.Bad);
                yield return BattleReport(be, o);
                break;
            // QA-119: say why a fleet could not leave a battle (rule: m4-retreat-damage-repair §1 refusal, §6 Hold beam)
            case RetreatRefused rr:
            {
                string why = RefusalWords(rr.Reason);
                string who = rr.ElusiveOnly ? "Elusive fleets" : "ships"; // per fleet: often only the Elusive ones tried (m4-battle-classic §1.3)
                if (_battles.TryGetValue(rr.System, out var rbd) && rr.Reason == RetreatRefusal.HotDrives) rbd.Hot.Add(rr.Side); // often they get away later: the report tells both in one line
                else rbd?.Retreats.Add($"{You(rr.Side)}{(rr.ElusiveOnly ? " Elusive fleets" : "")} could not retreat: {why}");
                if (Mine(rr.Side)) yield return new Message(d, $"Your {who} at {rr.System} could not leave the battle: {why}.", rr.System, MsgKind.Bad);
                break;
            }
            case RetreatHeldByHoldBeam hb:
            {
                if (_battles.TryGetValue(hb.System, out var hbd) && !hbd.Held.Add(hb.Ship)) break; // told once per ship and battle
                // the event has no side: read it from the battle's unit lists, else from the ship itself; unknown = no news line
                Side? heldSide = hbd != null && hbd.Collective.Contains(hb.Ship) ? Side.Collective : hbd != null && hbd.Hand.Contains(hb.Ship) ? Side.Hand
                    : Host.Economy.Find(hb.Ship)?.Side;
                if (heldSide is not Side hs) break;
                string line = $"{ClassName(hb.Ship)} ({NameOf(hs)}) was held by the Hold beam of {ClassName(hb.Holder)} and could not jump";
                hbd?.Retreats.Add(line);
                if (Mine(hs) && hbd != null) hbd.MineHeld.Add(hb.Ship); // told at the battle's end
                else if (Mine(hs)) yield return new Message(d, $"At {hb.System}, your {ClassName(hb.Ship)} was held by an enemy {ClassName(hb.Holder)}'s Hold beam and could not leave the battle.", hb.System, MsgKind.Bad);
                break;
            }

            // ---- characters: only the feed the player's side may see (rule: m5-fog-and-hq §N8 event audience; m5-characters-and-talent §Events)
            case CharacterCreated c:
                yield return new Message(d, Mine(c.Side) ? $"{CharName(c.Character)} joined your side{At(c.System)}." : $"A new {NameOf(c.Side)} leader, {CharName(c.Character)}, appeared{At(c.System)}.", c.System, Mine(c.Side) ? MsgKind.Good : MsgKind.Info);
                break;
            case CharacterArrived c:
                yield return new Message(d, Mine(c.Side) ? $"{CharName(c.Character)} arrived at {c.System}." : $"Enemy leader {CharName(c.Character)} arrived at {c.System}.", c.System, Mine(c.Side) ? MsgKind.Info : MsgKind.Warn);
                break;
            case CharacterJoinFailed j when Mine(j.Side):
                yield return new Message(d, j.Reason switch
                {
                    "post taken" => $"{CharName(j.Character)} reached {j.System}, but the post was taken: they ride {FleetName(j.Fleet)} as a passenger.",
                    "not free" => $"{CharName(j.Character)} reached {j.System} but could not join {FleetName(j.Fleet)}: they are not free.",
                    "gone" => $"{CharName(j.Character)} reached {j.System}, but {FleetName(j.Fleet)} no longer exists. They wait on the ground.",
                    _ => $"{CharName(j.Character)} reached {j.System}, but {FleetName(j.Fleet)} had left. They wait on the ground.",
                }, j.System, MsgKind.Warn);
                break;
            case CharacterAttached c when Mine(c.Side):
                yield return new Message(d, c.Cause == CharacterCause.Merged
                    ? $"{CharName(c.Character)} moved to {FleetName(c.Fleet)} (the fleets merged){(c.Post == CharacterPost.None ? "" : $" as {PostWords(c.Post)}")}."
                    : c.Post == CharacterPost.None ? $"{CharName(c.Character)} boarded {FleetName(c.Fleet)} as a passenger."
                    : $"{CharName(c.Character)} joined {FleetName(c.Fleet)} as {PostWords(c.Post)}.", FleetSystem(c.Fleet), MsgKind.Info);
                break;
            case CharacterDetached c when c.Cause == CharacterCause.FleetDissolved && TakenAboard(c): break; // the capture's own line tells it
            case CharacterDetached c when Mine(c.Side) && c.Cause is not (CharacterCause.Injured or CharacterCause.Captured or CharacterCause.Killed):
                yield return new Message(d, $"{CharName(c.Character)} left {FleetName(c.Fleet)}{At(c.System)}{CauseWords(c.Cause)}.", c.System, c.Cause == CharacterCause.Order ? MsgKind.Info : MsgKind.Warn);
                break;
            case CharacterDetached c when c.Cause == CharacterCause.FleetDissolved && Today.OfType<BattleEnded>().Any(b => b.Result.System == c.System): // QA-257: theirs, and nobody said a word (a fleet scrapped in peace is nobody's news)
                yield return new Message(d, $"Enemy leader {CharName(c.Character)} was aboard a fleet destroyed{At(c.System)}, and got away.", c.System, MsgKind.Warn);
                break;
            case PostVacated p when Mine(p.Side) && (p.Post == PostKind.SystemGeneral || p.Cause is not (CharacterCause.Order or CharacterCause.Injured or CharacterCause.Captured or CharacterCause.Killed)):
                // a detach by order, an injury, a capture and a death have their own line; this tells the rest (a release, a merge, a lost system)
                yield return new Message(d, $"{CharName(p.Character)} is no longer {PostKindWords(p.Post)}{CauseWords(p.Cause)}.", null, p.Cause == CharacterCause.Order ? MsgKind.Info : MsgKind.Warn);
                break;
            case SystemGeneralAssigned g when Mine(g.Side):
                yield return new Message(d, $"{CharName(g.Character)} is now the General of {g.System}: the defenders there fight better in an invasion.", g.System, MsgKind.Info);
                break;
            case CharacterInjured c:
                yield return new Message(d, Mine(c.Side) ? $"{CharName(c.Character)} was injured{At(c.System)}{CauseWords(c.Cause)}." : $"Enemy leader {CharName(c.Character)} was injured{At(c.System)}.", c.System, Mine(c.Side) ? MsgKind.Bad : MsgKind.Good);
                break;
            case CharacterHealed c when Mine(c.Side):
                yield return new Message(d, $"{CharName(c.Character)} has recovered from the injuries.", null, MsgKind.Good);
                break;
            case CharacterCaptured c when c.Cause == CharacterCause.Intercept: // rule: m5-characters-and-talent §Moving a character alone (Caught on arrival)
                yield return new Message(d, Mine(c.Side) ? $"{CharName(c.Character)} arrived alone at {c.System} and was caught by an enemy fleet."
                    : c.Captor == Player ? $"Your fleet caught {CharName(c.Character)} of the {NameOf(c.Side)} arriving at {c.System}."
                    : $"{CharName(c.Character)} was caught by a fleet at {c.System}.", c.System, Mine(c.Side) ? MsgKind.Bad : MsgKind.Good);
                break;
            case CharacterCaptured c when c.Cause == CharacterCause.FleetLost: // rule: m5-characters-and-talent §Riding (Aboard a destroyed fleet)
                yield return new Message(d, Mine(c.Side) ? $"{CharName(c.Character)} was aboard a fleet destroyed{At(c.System)}, and is now a prisoner of the {NameOf(c.Captor)}."
                    : $"You captured {CharName(c.Character)} of the {NameOf(c.Side)}, aboard a fleet destroyed{At(c.System)}.", c.System, Mine(c.Side) ? MsgKind.Bad : MsgKind.Good);
                break;
            case CharacterCaptured c:
                yield return new Message(d, Mine(c.Side) ? $"{CharName(c.Character)} was captured by the {NameOf(c.Captor)}{At(c.System)}."
                    : c.Captor == Player ? $"You captured {CharName(c.Character)} of the {NameOf(c.Side)}{At(c.System)}."
                    : $"{CharName(c.Character)} was captured{At(c.System)}.", c.System, Mine(c.Side) ? MsgKind.Bad : MsgKind.Good);
                break;
            case PrisonerLanded c when Mine(c.Side) || c.Captor == Player:
                yield return new Message(d, Mine(c.Side) ? $"{CharName(c.Character)}, a prisoner, was taken off a ship and is now held on {c.System}."
                    : $"Your fleet put the prisoner {CharName(c.Character)} ashore on {c.System}.", c.System, Mine(c.Side) ? MsgKind.Info : MsgKind.Good);
                break;
            case CharacterFreed c:
                yield return new Message(d, Mine(c.Side) ? $"{CharName(c.Character)} was freed{At(c.System)}." : $"Enemy leader {CharName(c.Character)} was freed{At(c.System)}.", c.System, Mine(c.Side) ? MsgKind.Good : MsgKind.Bad);
                break;
            case CharacterEscaped c:
                yield return new Message(d, Mine(c.Side) ? $"{CharName(c.Character)} escaped from prison{At(c.System)}." : $"Enemy leader {CharName(c.Character)} escaped from your prison{At(c.System)}.", c.System, Mine(c.Side) ? MsgKind.Good : MsgKind.Bad);
                break;
            case CharacterKilled c:
                yield return new Message(d, Mine(c.Side) ? $"{CharName(c.Character)} was killed{At(c.System)}{CauseWords(c.Cause)}." : $"Enemy leader {CharName(c.Character)} was killed{At(c.System)}.", c.System, Mine(c.Side) ? MsgKind.Bad : MsgKind.Good);
                break;
            case TalentTrainingResult t when Mine(t.Side):
                yield return new Message(d, t.Success   // the trainer in brackets: "with Nobody" reads as "with no one" (review 28)
                    ? TrainWords.Grew(CharName(t.Student), t.NewTalent, CharName(t.Trainer))
                    : TrainWords.NoProgress(CharName(t.Student), CharName(t.Trainer)), null, t.Success ? MsgKind.Good : MsgKind.Info);
                break;
            case TalentRankChanged r when Mine(r.Side) && r.To is TalentRank to:
                yield return new Message(d, $"{CharName(r.Character)} is now {(to is TalentRank.Anomaly or TalentRank.Unforecastable ? "an" : "a")} {RankWords(to)}.", null, MsgKind.Good);
                break;
            case TalentDiscovered f:
                yield return new Message(d, Mine(f.Side) ? $"{CharName(f.Character)} shows Talent! Train Talent is now possible." : $"Enemy leader {CharName(f.Character)} shows Talent.", null, Mine(f.Side) ? MsgKind.Good : MsgKind.Warn);
                break;

            // ---- research
            case Praedra.Core.Research.ResearchLevelReached r when r.Side == Player && r.Classes.Items.Any():
                yield return new Message(d, $"Research: {r.ResearchKind} level {r.Level} reached. You can now build: {string.Join(", ", r.Classes.Items)}.", null, MsgKind.Good);
                break;

            // ---- control, support
            case SystemCaptured c:
            {
                // (B5a) a world can now go neutral (To = null) or join a side by support
                var kind = c.To == Player ? MsgKind.Good : (c.From == Player ? MsgKind.Bad : MsgKind.Info);
                var m = new Message(d, CaptureText(c), c.System, kind);
                if (c.To == Player || c.From == Player) { o.PauseReason ??= "captured"; o.Popup ??= m with { Title = "System captured", Detail = m.Text }; }
                yield return m;
                break;
            }
            case UprisingStarted u when u.Holder == Player:
                yield return new Message(d, $"Uprising on {u.System}! The people rise against you. Station more regiments there.", u.System, MsgKind.Bad);
                break;
            case UprisingStarted u:
                yield return new Message(d, $"Uprising against the {NameOf(u.Holder)} on {u.System}.", u.System, MsgKind.Info);
                break;
            case UprisingEnded u when OwnerOf(u.System) == Player:
                yield return new Message(d, $"The uprising on {u.System} is over.", u.System, MsgKind.Good);
                break;
            case RegimentDestroyed r when r.Side == Player && r.Reason == "CaughtAlone":
                yield return new Message(d, $"A {r.Class} travelling alone was caught and destroyed at {r.System} by an enemy interdictor.", r.System, MsgKind.Bad);
                break;
            case RegimentDestroyed r when r.Side != Player && r.Reason == "CaughtAlone":
                yield return new Message(d, $"Your fleet at {r.System} caught an enemy {r.Class} travelling alone and destroyed it.", r.System, MsgKind.Good);
                break;
            case RegimentDestroyed r when r.Side == Player:
                yield return new Message(d, $"A {r.Class} was destroyed on {r.System}.", r.System, MsgKind.Bad);
                break;
            case FacilityDestroyed f when OwnerOf(f.System) == Player:
                yield return new Message(d, $"A facility was destroyed on {f.System} ({ReasonWords(f.Reason)}).", f.System, MsgKind.Bad);
                break;
            case Disaster x when OwnerOf(x.System) == Player:
                yield return new Message(d, $"Disaster on {x.System}: {x.Destroyed.Items.Count()} facilities lost.", x.System, MsgKind.Bad);
                break;

            // ---- economy
            case AutoscrapWarning w when w.Side == Player:
                yield return new Message(d, "Maintenance is over the limit: units will be scrapped. Build refineries or scrap ships.", null, MsgKind.Warn);
                break;
            case ObjectScrapped s when s.Side == Player:
                // reasons: "Order" (the player), "Autoscrap" (upkeep over the limit), "DeliveryRefused" (told by its own DeliveryRefused message)
                switch (s.Reason)
                {
                    case "Order": yield return new Message(d, $"You scrapped a {s.Class}: {s.Refund} refined back.", null, MsgKind.Info); break;
                    case "Autoscrap": yield return new Message(d, $"Upkeep over the limit: a {s.Class} was scrapped ({s.Refund} refined back).", null, MsgKind.Warn); break;
                    case "DeliveryRefused": break;
                    default: yield return new Message(d, $"A {s.Class} was scrapped ({s.Refund} refined back).", null, MsgKind.Warn); break;
                }
                break;

            // ---- construction
            case ProjectStarted p when p.Side == Player:
                yield return new Message(d, $"Construction started at {p.System}: {GameScreen.Tally(new[] { (p.Class, p.Count) })}.", p.System, MsgKind.Info);   // no "1 x" (map declutter 2026-11-18)
                break;
            case ProjectCancelled p when p.Side == Player && p.Reason != "Replaced":
                yield return new Message(d, $"Construction at {p.System} was cancelled ({(p.Reason == "SystemDestroyed" ? "the system was destroyed" : p.Reason)}).", p.System, MsgKind.Warn);
                break;
            case UnitCompleted u when u.Side == Player:
                // where it goes when it was ordered for another world: Sibyl's garrison orders are built at the nearest training facility, so Tranches
                // "completed at Charter" left for other worlds with no word of it (QA's UI game, 2026-11-27, item 4)
                yield return new Message(d, u.Destination != null && u.Destination != u.Yard ? $"{u.Class} completed at {u.Yard}, on its way to {u.Destination}." : $"{u.Class} completed at {u.Yard}.", u.Yard, MsgKind.Good);
                break;
            case UnitKeptAtYard u when u.Side == Player: // rule: m6-supply-network §N-4
                yield return new Message(d, $"{u.Class} stays at {u.Yard}: {u.Destination} is outside your supply network now. Load it on a fleet to take it there.", u.Yard, MsgKind.Warn);
                break;
            case DeliveryArrived u when ObjectIsMine(u.Object):
                yield return new Message(d, $"{u.Class} delivered to {u.System}.", u.System, MsgKind.Good);
                break;
            case DeliveryRefused u when u.Side == Player:
                yield return new Message(d, $"{u.Class} could not be delivered to {u.System} (refunded {u.Refund}).", u.System, MsgKind.Bad);
                break;

            // ---- troops
            case RegimentsLoaded t when Mine(FleetSide(t.Fleet)):
                yield return new Message(d, $"{t.Regiments.Items.Count()} regiment(s) loaded onto {FleetName(t.Fleet)} at {t.System}.", t.System, MsgKind.Info);
                break;
            case RegimentsUnloaded t when Mine(FleetSide(t.Fleet)):
                yield return new Message(d, $"{t.Regiments.Items.Count()} regiment(s) unloaded from {FleetName(t.Fleet)} at {t.System}.", t.System, MsgKind.Info);
                break;

            // ---- bombardment
            case BombardmentStarted b:
                if (b.Side == Player || OwnerOf(b.System) == Player)
                    yield return new Message(d, $"{FleetCalled(b.Fleet, b.Side, true)} bombards {b.System}.", b.System, b.Side == Player ? MsgKind.Info : MsgKind.Bad);
                break;
            case BombardmentResolved b:
            {
                // only what was lost, short enough for one Log row ("and 0 facilit..." was cut off: QA's UI game, 2026-11-27, item 9)
                var lost = new List<string>();
                if (b.Regiments > 0) lost.Add(Ui.Count(b.Regiments, "regiment", "regiments"));
                if (b.Facilities > 0) lost.Add(Ui.Count(b.Facilities, "building", "buildings"));
                if (b.Energy > 0) lost.Add(Ui.Count(b.Energy, "energy slot", "energy slots"));
                if (b.Raw > 0) lost.Add(Ui.Count(b.Raw, "raw slot", "raw slots"));
                string text = b.Hits == 0 ? $"Bombardment of {b.System}: the shields held, no damage."
                    : lost.Count == 0 ? $"Bombardment of {b.System}: {Ui.Count(b.Hits, "hit", "hits")}, nothing destroyed."
                    : $"Bombardment of {b.System}: {string.Join(", ", lost)} destroyed.";
                yield return new Message(d, text, b.System, OwnerOf(b.System) == Player ? MsgKind.Bad : MsgKind.Info);
                break;
            }
            case BombardCancelled b when Mine(FleetSide(b.Fleet)):
                yield return new Message(d, $"Bombardment of {b.System} by {FleetName(b.Fleet)} was cancelled ({Why(b.Reason)}).", b.System, MsgKind.Warn);
                break;

            // ---- assault
            case AssaultStarted a:
            {
                bool youDefend = OwnerOf(a.System) == Player && a.Side != Player;
                var m = new Message(d, youDefend ? $"The {NameOf(a.Side)} is invading {a.System}! {a.A0} attackers against your {a.D0} defenders." :
                    $"Invasion of {a.System}: {a.A0} attackers against {a.D0} defenders.", a.System, youDefend ? MsgKind.Bad : MsgKind.Info);
                if (youDefend) o.PauseReason ??= "invaded";
                if (youDefend || a.Side == Player) o.PauseReason ??= "invasion";
                yield return m;
                break;
            }
            case AssaultResolved a:
            {
                bool won = a.Result == "Won";
                string text = $"Invasion of {a.System} by the {NameOf(a.Side)}: {(won ? "the attackers won" : "the defenders held")}. " +
                              $"Attackers {a.A0} -> {a.A} regiments, defenders {a.D0} -> {a.D}.";
                bool involved = a.Side == Player || OwnerOf(a.System) == Player || (won && false);
                var kind = (a.Side == Player) == won ? MsgKind.Good : MsgKind.Bad;
                var m = new Message(d, text, a.System, kind, "Invasion report", text);
                if (involved) o.Popup ??= m;
                yield return m;
                break;
            }
            case AssaultCancelled a when Mine(FleetSide(a.Fleet)):
                yield return new Message(d, $"Invasion of {a.System} by {FleetName(a.Fleet)} was cancelled ({Why(a.Reason)}).", a.System, MsgKind.Warn);
                break;

            // ---- the harvester (GameSession.Harvester.cs); the clock pauses on a destroyed system like on a capture
            case Praedra.Core.Harvester.SystemDestroyed:
                foreach (var m in DescribeHarvester(e))
                {
                    var (title, detail) = HarvestReport((Praedra.Core.Harvester.SystemDestroyed)e); // rule: m5-harvester §7 Harvest report
                    var report = m with { Title = title, Detail = detail };
                    // QA-98: the harvest report wins the day's popup over a battle or a capture the same day (those stay a click away in the log),
                    // and the log line carries the report too, so it can be opened again later
                    if (o.PauseReason != "destroyed") { o.PauseReason = "destroyed"; o.Popup = report; }
                    yield return report;
                }
                break;
            // ---- lane tolls (rule: m6-lane-tolls §T-7): the victim hears of the cut and its end, the raider of its own cut only
            case Praedra.Core.Economy.TollsCut t when Mine(t.Side):
                yield return new Message(d, $"A raider at {t.Stop} cut your tolls: {TollLinks(t.Links)} stopped paying.", t.Stop, MsgKind.Bad);
                break;
            case Praedra.Core.Economy.TollsRestored t when Mine(t.Side):
                yield return new Message(d, $"Tolls around {t.Stop} pay again: {TollLinks(t.Links)}.", t.Stop, MsgKind.Good);
                break;
            case Praedra.Core.Economy.TollsCutByYou t when Mine(t.Side):
                yield return new Message(d, $"Your fleet at {t.Stop} cut {t.Links.Items.Count} toll links of the {NameOf(t.Victim)}.", t.Stop, MsgKind.Good);
                break;
            case Praedra.Core.Harvester.IHarvesterEvent or Praedra.Core.Harvester.DestroySystemCancelled:
                foreach (var m in DescribeHarvester(e)) yield return m;
                break;

            // ---- missions (GameSession.Missions.cs)
            // ---- pursuit (rule: m7-pursuit)
            case PursuitStarted or PursuitEnded:
                foreach (var m in PursuitMessages(e, o)) yield return m;
                break;
            default:
                foreach (var m in DescribeMission(e)) yield return m;
                break;
        }
    }

    /// <summary>Toll link keys as "A to B" names (rule: m6-lane-tolls §T-7).</summary>
    string TollLinks(Praedra.Core.Clock.ValueList<string> keys) =>
        string.Join(", ", keys.Items.Select(k => Host.Tolls.LinkOf(k) is { } l ? $"{l.A} to {l.B}" : k));

    bool ObjectIsMine(int objectId) => Host.Economy.Find(objectId)?.Side == Player;

    static string ReasonWords(DestroyReason r) => r switch
    {
        DestroyReason.OverEnergy => "not enough energy slots",
        DestroyReason.OverRaw => "not enough raw slots",
        DestroyReason.Disaster => "disaster",
        DestroyReason.UprisingIncident => "uprising",
        DestroyReason.Bombardment => "bombardment",
        DestroyReason.Assault => "invasion",
        DestroyReason.Sabotage => "sabotage by enemy agents",
        DestroyReason.Harvester => "harvester",
        _ => r.ToString(),
    };

    /// <summary>Why a side could not retreat, in player words. rule: m4-retreat-damage-repair §1.</summary>
    static string RefusalWords(RetreatRefusal r) => r switch
    {
        RetreatRefusal.GravityWell => "an enemy interdictor ship blocks the jump",
        RetreatRefusal.NoHyperdrive => "no ship there has a working jump drive",
        RetreatRefusal.NoDestination => "there is no friendly system to jump to",
        RetreatRefusal.HotDrives => "the jump drives were still hot from the flight", // rule: m7-pursuit §5
        _ => r.ToString(),
    };

    Message BattleReport(BattleEnded e, StepOutcome o)
    {
        var r = e.Result;
        _battles.TryGetValue(r.System, out var draft);
        draft ??= new BattleDraft();
        _battles.Remove(r.System);

        string SideLine(Side s, List<int> units)
        {
            string fleets = FleetsOf(units);
            return $"{You(s)}: {(fleets.Length > 0 ? fleets + " - " : "")}{Group(units)}";
        }
        // what became of a side, in one line: how many it lost, which, and whether the others got away
        string Fate(Side s, BattleOutcome oc, int left)
        {
            var ids = draft.Lost.Where(l => l.Side == s).Select(l => l.Unit).ToList();
            int all = ids.Count + left;
            bool ran = oc == BattleOutcome.Retreated, hot = draft.Hot.Contains(s);
            string which = ids.Count == 0 ? "" : Group(ids), own = Mine(s) ? "your" : "their";
            // rule: m7-pursuit §5: hunted ships cannot jump at once, and what that cost them is the point of the chase
            if (hot) return $"{You(s)}: {own} jump drives were still hot. " + (ids.Count == 0 ? (ran ? "All got away in the end." : "No losses.")
                : left == 0 ? $"None got away: {which}." : ran ? $"{Ui.NumberWord(ids.Count, true)} of {Ui.NumberWord(all)} never got away: {which}." : $"Lost {ids.Count} of {all}: {which}.");
            if (ids.Count == 0) return $"{You(s)}: no losses{(ran ? all == 1 ? ", it got away" : ", all got away" : "")}.";
            if (left == 0) return $"{You(s)}: {(all == 1 ? "destroyed" : $"all {all} destroyed")}: {which}.";
            return $"{You(s)}: lost {ids.Count} of {all}{(ran ? left == 1 ? ", the last one got away" : ", the others got away" : "")}: {which}.";
        }
        string verdict = r.Collective == BattleOutcome.Victorious ? "The Collective won."
            : r.Hand == BattleOutcome.Victorious ? "The Hand won."
            : "Neither side won.";
        bool youWon = (Player == Side.Collective ? r.Collective : r.Hand) == BattleOutcome.Victorious;
        bool youLost = (Player == Side.Collective ? r.Hand : r.Collective) == BattleOutcome.Victorious;
        string detail =
            $"Battle of {r.System}, day {e.Day}\n\n" +
            SideLine(Side.Collective, draft.Collective) + "\n" +
            SideLine(Side.Hand, draft.Hand) + "\n\n" +
            $"{verdict}\n" +
            Fate(Side.Collective, r.Collective, r.CollectiveSurvivors) + "\n" +
            Fate(Side.Hand, r.Hand, r.HandSurvivors);
        if (draft.Retreats.Count > 0) detail += "\n\n" + string.Join("\n", draft.Retreats) + ".";
        string aboard = string.Join("\n", new[] { Side.Collective, Side.Hand }.Select(side => AboardWords(side, r.System)).Where(w => w != null));
        if (aboard.Length > 0) detail += "\n\n" + aboard;
        if (_keptBy.TryGetValue(r.System, out var kept)) detail += "\n\n" + kept;
        string line = $"Battle at {r.System}: {(youWon ? "you won" : youLost ? "you lost" : verdict.TrimEnd('.').ToLowerInvariant())}. " +
                      $"Collective losses {r.CollectiveLosses}, Hand losses {r.HandLosses}. (click for the report)";
        var m = new Message(e.Day, line, r.System, MsgKind.Battle, $"Battle at {r.System}", detail) { Watch = _records.GetValueOrDefault(r.System) };
        if (o.PauseReason != "destroyed" && (!_seen.Contains(r.System) || aboard.Length > 0)) { // who was aboard is news, even to him who led the battle himself
            o.Popup = m; o.PauseReason = "battle"; } // QA-98: a harvest the same day keeps the popup
        return m;
    }

    /// <summary>
    /// The leaders of a side who rode a fleet that was destroyed here, and what became of each; null when there were none (QA-257). Read from
    /// all of that day's events: they are set free before the battle's own event and taken after it. rule: m5-characters-and-talent §Riding (Aboard a destroyed fleet)
    /// </summary>
    string AboardWords(Side side, string system)
    {
        var aboard = Today.OfType<CharacterDetached>().Where(c => c.Side == side && c.System == system && c.Cause == CharacterCause.FleetDissolved).ToLookup(TakenAboard, c => CharName(c.Character));
        string Said(bool taken, string fate) => aboard[taken].ToList() is { Count: > 0 } n
            ? $"{(n.Count == 1 ? n[0] : string.Join(", ", n.Take(n.Count - 1)) + " and " + n[^1])} {(n.Count == 1 ? "was" : "were")} aboard and {fate}." : null;
        string held = Said(true, aboard[true].Count() > 1 ? "are now prisoners" : "is now a prisoner"), free = Said(false, $"got away, free at {system}");
        return held == null && free == null ? null : $"{You(side)}: {string.Join(" ", new[] { held, free }.Where(w => w != null))}";
    }

    /// <summary>What the player's side knows of the day being read. By place in the feed, not by date: some events of the evening carry the day before (a research level, slot 6.9; squadrons that leave a captured world).</summary>
    IEnumerable<GameEvent> Today => Fog.EventsFor(Player).Skip(_dayFrom);

    /// <summary>Was this leader, set free by his fleet's end, taken by the winner the same day?</summary>
    bool TakenAboard(CharacterDetached c) => Today.OfType<CharacterCaptured>().Any(x => x.Character == c.Character && x.Cause == CharacterCause.FleetLost);

    /// <summary>The log line for a capture, as the player reads it (the playtest matches hidden captures against it, m5-fog-and-hq §N8).</summary>
    public string CaptureText(SystemCaptured c)
    {
        // (B5a) a world can now go neutral (To = null) or join a side by support
        string who = c.To == Player ? "You captured" : (c.From == Player ? "You lost" : c.To is Side to ? $"The {NameOf(to)} captured" : "Neutral now:");
        return $"{who} {c.System}.";
    }
}
