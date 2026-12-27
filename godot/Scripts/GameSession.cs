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

/// <summary>What a message means to you, which sets its colour (Ui.KindColor). Good is news in your favour, not a confirmation of your own
/// order: an order taken, a fleet joined, a leader posted or a save is Info (ui-inspo review 2026-11-14: green only where it means something).</summary>
public enum MsgKind { Info, Good, Bad, Warn, Battle }

/// <summary>One line of the message log. <see cref="System"/> is the place the click centres the map on; <see cref="Detail"/> is a longer report.</summary>
public sealed record Message(int Day, string Text, string System, MsgKind Kind, string Title = null, string Detail = null, bool Combat = false)
{
    /// <summary>What the message is about, for the log's kinds (user story G4). Set from the event's type, never from its words.</summary>
    public MsgCat Cat { get; init; } = MsgCat.Orders;
    /// <summary>The file of the battle this tells about: it can be looked at again. Null: there is none. rule: 78-the-campaign-fights 2</summary>
    public string Watch { get; init; }
    /// <summary>The core event's type name ("FleetArrived"), or null for the screen's own notes: lets the player choose what stops the clock.</summary>
    public string Tag { get; init; }
}

/// <summary>The kinds of message in the log.</summary>
public enum MsgCat { Orders, Battles, Fleets, Systems, Build, Leaders, Intel }

/// <summary>What one day did, for the game loop.</summary>
public sealed class StepOutcome
{
    public List<Message> New { get; } = new();
    /// <summary>Why the loop should pause now (null = keep going).</summary>
    public string PauseReason { get; set; }
    /// <summary>A report to show at once (battle, capture), or null.</summary>
    public Message Popup { get; set; }
    public Side? Winner { get; set; }
    /// <summary>The day stands still before its battles and waits for the player (<see cref="GameSession.Battles"/>); the next call goes on with it.</summary>
    public bool Waits { get; init; }
}

/// <summary>
/// The running game as the UI sees it: the core's host, which side the player is, the opponent, the message log and the player's queued orders.
/// It never decides a rule: it submits orders, calls opponent.PlanDay() and Game.Step(), and turns the core's events into plain text.
/// </summary>
public sealed partial class GameSession
{
    public GameHost Host { get; }
    public GameData Data => Host.Data;
    public Game Game => Host.Game;
    public Side Player { get; }
    /// <summary>How well the computer opponent plays (kept in the save's first line).</summary>
    public AiLevel Level { get; }
    public Side Enemy => Player == Side.Hand ? Side.Collective : Side.Hand;
    public SimpleAi Opponent { get; }
    /// <summary>Sibyl, the Hand player's advisor: her two switches are game state; she plans before the opponent each day. rule: m6-advisor-sibyl.</summary>
    public Sibyl Advisor { get; }
    /// <summary>Does the player's side have an advisor in the game screen (the Collective's is still to be designed, Paul 2026-11-16).</summary>
    public bool HasAdvisor => Player == Side.Hand;
    // Switches the player set today: sent as one order each when the day runs (a marker can change once per day), so a box clicked on and
    // off again in one day sends nothing.
    readonly Dictionary<SibylJob, bool> _sibylWanted = new();
    /// <summary>The day Sibyl last said she has no upkeep room for a world's uprising (screen state only: she says it again after 30 days).</summary>
    readonly Dictionary<string, int> _sibylUnpaidSaid = new(StringComparer.Ordinal);
    const int SibylRepeatDays = 30;
    /// <summary>Is the job on, counting a switch the player set today (it takes effect when the day runs).</summary>
    public bool SibylOn(SibylJob job) => _sibylWanted.TryGetValue(job, out var v) ? v : Advisor.IsOn(job);
    public void SetSibyl(SibylJob job, bool on) => _sibylWanted[job] = on;
    /// <summary>Test only (the headless playtest): the computer side plans nothing, so a test fleet it would scrap or move stays put.</summary>
    public bool OpponentIdle { get; set; }
    public List<Message> Messages { get; } = new();
    public Side? Winner { get; private set; }

    // What each order the player queued was, by sequence number, so a refusal can be explained in words.
    readonly Dictionary<long, string> _pending = new();
    readonly Dictionary<long, int> _pendingFleet = new();
    // the fleet a queued ship transfer goes into: its window shows the order too (Paul 2026-11-24: the fleet that remains)
    readonly Dictionary<long, int> _pendingInto = new();
    readonly Dictionary<int, PlannedMove> _plannedMoves = new();
    // Character orders: which character each queued order is about, and the sequences that are character orders (their refusals use WhyCharacter).
    readonly Dictionary<long, int> _pendingChar = new();
    readonly HashSet<long> _charOrders = new();
    readonly Dictionary<int, PlannedMove> _plannedCharMoves = new();
    long _hqSeq = -1;
    int _printed; // index into the fog's event feed for the player's side (EventsFor), not the unfiltered list
    // Names as they were before the day ran (a destroyed ship or a dissolved fleet is gone afterwards).
    readonly Dictionary<int, string> _classOf = new();
    readonly Dictionary<int, (string Name, Side Side)> _fleetOf = new();
    readonly Dictionary<int, int> _fleetOfUnit = new();
    readonly Dictionary<int, Side> _sideOfUnit = new();   // whose each unit was: a unit aboard is not in a battle's lists
    readonly Dictionary<int, int> _sfAboard = new();      // your special forces aboard a fleet: id -> fleet (m5-missions §Spying from orbit 1)
    // Battles being collected while the events of one day are read.
    readonly Dictionary<string, BattleDraft> _battles = new(StringComparer.Ordinal);
    string _lastContact;

    sealed class BattleDraft
    {
        public List<int> Collective = new(), Hand = new();
        public List<(int Unit, Side Side)> Lost = new();
        public List<string> Retreats = new();
        public HashSet<Side> Hot = new(); // sides whose jump drives were still hot: told with their losses. rule: m7-pursuit §5
        public HashSet<int> Held = new(); // ships already told as held by a Hold beam in this battle (QA-119: one line per ship)
        public List<int> MineHeld = new(); // the player's ships held, told as one news line when the battle ends (QA round 204)
    }

    public GameSession(GameHost host, Side player, AiLevel level = AiLevel.Medium)
    {
        Host = host; Player = player; Level = level;
        Opponent = GameBoot.CreateOpponent(host, player == Side.Hand ? Side.Collective : Side.Hand, level);
        Advisor = new Sibyl(host, player);
        _printed = host.Fog.EventsFor(player).Count; AskForBattles();
        Snapshot();
    }

    /// <summary>
    /// A new game. <paramref name="seed"/> null = a fresh seed from the wall clock, so every game deals a different map (the core must not read the clock;
    /// the viewer may). A fixed seed (tests, smoke, playtest, `--seed N`) reproduces a game. rule: m5-setup-and-victory §Mode Anchored (the deal is seeded)
    /// </summary>
    public static GameSession New(GameData data, Side player, Preset preset, Praedra.Core.Battle.BattleRuleset rules = Praedra.Core.Battle.BattleRuleset.New, int? seed = null) =>
        new(GameBoot.NewGame(data, player, preset, seed ?? FreshSeed(), rules), player, GameBoot.AiLevelFor(preset));

    /// <summary>A seed for a new game from the wall clock (viewer only).</summary>
    public static int FreshSeed() => (int)(Godot.Time.GetUnixTimeFromSystem() % int.MaxValue);

    public static GameSession Load(GameData data, Side player, string json, AiLevel level = AiLevel.Medium) =>
        new(GameBoot.LoadGame(data, json), player, level);

    /// <summary>The core's save plus the battle ruleset header, so Load fights by the same rules.</summary>
    public string SaveText() => Game.Waits ? _morning : Host.SaveWithSettings();

    /// <summary>The space battle rules of this game.</summary>
    public Praedra.Core.Battle.BattleRuleset Rules => Host.Battles.Params.Ruleset;

    // ------------------------------------------------------------------ queries the panels use

    public Side? OwnerOf(string system) => Host.Fleets.OwnerOf(system);
    /// <summary>How many worlds the player holds.</summary>
    public int WorldsHeld => Host.Fleets.Galaxy.Systems.Count(s => OwnerOf(s.Name) == Player);
    public string NameOf(Side s) => s == Side.Hand ? "Hand" : "Collective";
    public string You(Side s) => s == Player ? $"{NameOf(s)} (you)" : NameOf(s);

    // a rename is not counted: it shows done at once, has no Cancel, and a second one the same day replaces it (UI review 16)
    public int QueuedOrders => Game.Queue.Count(o => o.Side == Player && o is not RenameFleetOrder);

    // ------------------------------------------------------------------ fog of war: what the player's side knows (rule: m5-fog-and-hq §N8)

    public FogModule Fog => Host.Fog;

    /// <summary>Is the system explored in the player's picture? Unexplored systems show nothing but their name and lanes.</summary>
    public bool Explored(string system) => Fog.IsExplored(Player, system);

    /// <summary>Does the player's side see the system live today (holds it, or has a fleet there)?</summary>
    public bool Sees(string system) => Fog.Sees(Player, system);

    /// <summary>The player's picture of a system (null when unexplored).</summary>
    public SystemPicture Picture(string system) => Fog.Picture(Player, system);

    /// <summary>
    /// The holder as the player's side knows it: the player's own systems always (own state is truth), otherwise the holder in the side's
    /// picture (possibly out of date). <c>known</c> is false when the picture has no owner group yet (unexplored).
    /// </summary>
    public (bool Known, Side? Owner) KnownOwnerOf(string system)
    {
        if (OwnerOf(system) == Player) return (true, Player);
        var o = Picture(system)?.Owner;
        if (o == null) return (false, null);
        // The loser is told at once (LossNotice), so a picture can only say "yours" for a system that is yours; guard anyway.
        return (true, o.Value.Owner == Player ? null : o.Value.Owner);
    }

    /// <summary>The day the player's side last looked at the system (live look or a report), or null.</summary>
    public int? LastSeenDay(string system)
    {
        var p = Picture(system);
        if (p == null) return null;
        int? best = p.LastLookDay;
        foreach (int? st in new[] { p.Owner?.Stamp, p.Status?.Stamp, p.Facilities?.Stamp, p.Fleets?.Stamp })
            if (st is int v && (best == null || v > best)) best = v;
        return best;
    }

    /// <summary>The enemy fleets the player's side sees now at a system (class counts only, no names or ids).</summary>
    public IReadOnlyList<FleetPicture> VisibleEnemyFleetsAt(string system) =>
        VisibleFleets().Where(v => v.System == system).Select(v => v.Fleet).ToList();

    /// <summary>The Hearth as the Collective's own object (status, where, route). Read only for a Collective player: it is that side's own.</summary>
    public HqState OwnHq => Player == Side.Collective ? Game.State.Scenario.Hq : null;

    /// <summary>The day the HQ arrives, while it is moving.</summary>
    public static int HqArrivalDay(HqState h)
    {
        int day = h.DueDay;
        for (int i = h.HopIndex + 1; i < h.HopTicks.Count; i++) day += h.HopTicks[i];
        return day;
    }

    /// <summary>
    /// The player's own headquarters system (Hand: Charter; Collective: where the HQ stands), or null (the HQ is moving or destroyed).
    /// </summary>
    public string MyHqSystem => Player == Side.Hand ? GameBoot.HandCapital
        : (OwnHq.Status == HqStatus.AtRest ? OwnHq.System : null);

    /// <summary>
    /// The enemy's headquarters as the player's side knows it: the Collective always knows Charter; the Hand only the system its own
    /// picture shows the Hearth at (KnownHq, rule: m5-fog-and-hq §N5), else null = unknown.
    /// </summary>
    public string EnemyHqSystem => Player == Side.Collective ? GameBoot.HandCapital : Fog.KnownHq(Side.Hand)?.System;

    /// <summary>A MoveHq order queued and not yet judged (destination), or null.</summary>
    public string PendingHqMove { get; private set; }

    /// <summary>The MoveHq order queued now (to cancel it), or -1.</summary>
    public long PendingHqSeq => PendingHqMove == null ? -1 : _hqSeq;

    /// <summary>Queue the MoveHq order (Collective). The core judges it as soon as the clock moves. rule: m5-fog-and-hq §F6.</summary>
    public long SubmitMoveHq(string destination)
    {
        if (PendingHqMove != null) Withdraw(_hqSeq); // the last HQ move given wins (QA-99)
        PendingHqMove = destination;
        return _hqSeq = Track(Fog.SubmitMoveHq(Player, destination), $"Move the HQ to {destination}");
    }

    // ------------------------------------------------------------------ orders

    /// <summary>Remember what a queued player order was, for the refusal message. Returns the sequence number for chaining.</summary>
    public long Track(long sequence, string what)
    {
        _pending[sequence] = what;
        return sequence;
    }

    /// <summary>Like <see cref="Track"/>, and remember which fleet the order belongs to (shown as "Ordered: ..." on the fleet, with Cancel).
    /// A ship transfer names the fleet it goes <paramref name="into"/> too, whose window shows it as well: when every ship leaves, the fleet
    /// that gave the order is gone and only that one remains (Paul 2026-11-24).</summary>
    public long TrackFleet(int fleet, long sequence, string what, int into = 0)
    {
        _pendingFleet[sequence] = fleet;
        if (into > 0) _pendingInto[sequence] = into;
        return Track(sequence, what);
    }

    /// <summary>
    /// Withdraw a queued order (as if it was never given) and forget everything the screens drew for it: the planned route, the HQ move,
    /// the waiting mission. False when the core has judged it already. rule: m1-clock-and-orders §Orders in (withdrawing a queued order).
    /// </summary>
    public bool Withdraw(long sequence)
    {
        if (!Game.Withdraw(sequence)) return false;
        _pending.Remove(sequence); _pendingFleet.Remove(sequence); _pendingInto.Remove(sequence);
        _pendingChar.Remove(sequence); _charOrders.Remove(sequence);
        _missionOrders.Remove(sequence); _pendingMissions.Remove(sequence);
        foreach (var k in _plannedMoves.Where(kv => kv.Value.Seq == sequence).Select(kv => kv.Key).ToList()) _plannedMoves.Remove(k);
        foreach (var k in _plannedCharMoves.Where(kv => kv.Value.Seq == sequence).Select(kv => kv.Key).ToList()) _plannedCharMoves.Remove(k);
        if (sequence == _hqSeq) { PendingHqMove = null; _hqSeq = -1; }
        return true;
    }

    /// <summary>The plain words of a queued player order, or null.</summary>
    public string WhatOf(long sequence) => _pending.TryGetValue(sequence, out var w) ? w : null;

    /// <summary>The player's orders queued after <paramref name="after"/> (sequence numbers only grow), oldest first.</summary>
    public List<long> TrackedAfter(long after) => _pending.Keys.Where(k => k > after).OrderBy(k => k).ToList();

    /// <summary>The newest queued player order's sequence, or -1.</summary>
    public long LastTracked => _pending.Count == 0 ? -1 : _pending.Keys.Max();

    /// <summary>Orders given to this fleet that the core carries out as soon as the clock moves.</summary>
    public IEnumerable<string> PendingOf(int fleet) => PendingOrdersOf(fleet).Select(o => o.What);

    /// <summary>The same, with each order's sequence (for its Cancel button). With <paramref name="incoming"/>, also the ship transfers
    /// into it that other fleets were given (a fleet's window shows them, Paul 2026-11-24).</summary>
    public IEnumerable<(long Seq, string What)> PendingOrdersOf(int fleet, bool incoming = false) =>
        _pendingFleet.Where(kv => (kv.Value == fleet || incoming && _pendingInto.TryGetValue(kv.Key, out int to) && to == fleet) && _pending.ContainsKey(kv.Key))
            .OrderBy(kv => kv.Key).Select(kv => (kv.Key, _pending[kv.Key]));

    /// <summary>A move order that was given but not yet started (the fleet leaves as soon as the clock moves).</summary>
    public readonly record struct PlannedMove(string To, IReadOnlyList<string> Path, int Days, int ArrivalDay, long Seq);

    public void PlanMove(int fleet, PlannedMove m) => _plannedMoves[fleet] = m;
    public PlannedMove? PlannedMoveOf(int fleet) => _plannedMoves.TryGetValue(fleet, out var m) ? m : null;
    public IEnumerable<KeyValuePair<int, PlannedMove>> PlannedMoves => _plannedMoves;

    public void Say(string text, MsgKind kind = MsgKind.Info, string system = null) =>
        Messages.Add(new Message(Game.Day, text, system, kind));

    // ------------------------------------------------------------------ the day

    /// <summary>One day: the opponent plans, the core steps, the events become messages. The only thing that advances the game.</summary>
    public StepOutcome StepDay()
    {
        if (_half is { } half) { Game.Step(); return Evening(half.Day, half.FirstEvent, half.Switched, half.Advised); }
        Snapshot();
        int day = Game.Day;
        var switched = new List<string>();
        foreach (var (job, on) in _sibylWanted.OrderBy(kv => kv.Key))
            if (on != Advisor.IsOn(job)) { Advisor.Submit(job, on); switched.Add(on ? $"Sibyl will {SibylJobWords(job)} from tomorrow." : $"Sibyl stops {SibylJobWords(job, ing: true)}."); }
        _sibylWanted.Clear();
        bool planned = _planned; _planned = false; // a morning that was saved with everybody's orders in it: they are not given twice
        var advised = HasAdvisor && !planned ? Advisor.PlanDay() : Array.Empty<SubmittedOrder>(); // after the player's orders, before the opponent's
        foreach (var x in advised) _pending[x.Sequence] = "Sibyl's order (" + SibylWords(x.Detail).Text + ")";
        if (!OpponentIdle && !planned) Opponent.PlanDay();
        int firstEvent = Game.Events.Count; // this Step's events start here (the list only grows)
        _morning = Host.Battles.MayWaitToday() ? Morning() : null;
        Game.Step();
        if (Game.Waits) { _half = (day, firstEvent, switched, advised); return new StepOutcome { Waits = true }; }
        return Evening(day, firstEvent, switched, advised);
    }

    /// <summary>The day is over: what happened in it becomes messages.</summary>
    StepOutcome Evening(int day, int firstEvent, List<string> switched, IReadOnlyList<SubmittedOrder> advised)
    {
        _half = null; _morning = _fights = null;
        var outcome = new StepOutcome();
        foreach (var t in switched)
        {
            var m = new Message(day, t, null, MsgKind.Info) { Cat = MsgCat.Orders, Tag = "Sibyl" };
            Messages.Add(m); outcome.New.Add(m);
        }
        // only this Step's events: the whole history was rescanned every day, a cost that grew with the game (QA senior QS-2)
        var accepted = new HashSet<long>();
        for (int i = firstEvent; i < Game.Events.Count; i++) if (Game.Events[i] is OrderAccepted a) accepted.Add(a.Sequence);
        foreach (var x in advised.Where(x => accepted.Contains(x.Sequence))) // a refused one shows as "Order refused" only (ReadEvents)
        {
            var (text, place) = SibylWords(x.Detail);
            var m = new Message(day, "Sibyl: " + text + ".", place, MsgKind.Info) { Cat = MsgCat.Orders, Tag = "Sibyl" };
            Messages.Add(m); outcome.New.Add(m);
        }
        // rule: m6-advisor-sibyl §Messages: an uprising she leaves unpaid because she keeps her upkeep margin, once a month per world
        foreach (var rising in HasAdvisor ? Advisor.UnpaidUprisings : Array.Empty<string>())
        {
            if (_sibylUnpaidSaid.TryGetValue(rising, out int said) && day - said < SibylRepeatDays) continue;
            _sibylUnpaidSaid[rising] = day;
            var m = new Message(day, $"Sibyl: no upkeep room to send regiments to {rising} (uprising). Free some upkeep, or order them yourself.", rising, MsgKind.Warn) { Cat = MsgCat.Orders, Tag = "Sibyl" };
            Messages.Add(m); outcome.New.Add(m);
        }
        ReadEvents(outcome); _seen.Clear(); _records.Clear(); _keptBy.Clear();
        // Every order given before this day was judged in this Step: nothing is "waiting" any more.
        _pending.Clear(); _pendingFleet.Clear(); _pendingInto.Clear(); _plannedMoves.Clear(); PendingHqMove = null; _hqSeq = -1;
        _pendingChar.Clear(); _charOrders.Clear(); _plannedCharMoves.Clear();
        _pendingMissions.Clear(); _missionOrders.Clear();
        Winner = GameBoot.WinnerOf(Host);
        if (Winner is Side w)
        {
            outcome.Winner = w;
            outcome.PauseReason = outcome.PauseReason ?? "victory";
        }
        return outcome;
    }

    /// <summary>
    /// Sibyl's order in plain words and the world it is for: "3 x Tranches at Charter for Remedium" becomes "3 Tranches ordered at Charter for
    /// Remedium"; "Mine at Tamarisk from Charter" becomes "a Mine ordered at Charter for Tamarisk"; a redirect names the uprising world. rule: m6-advisor-sibyl §Messages.
    /// </summary>
    static string SibylJobWords(SibylJob job, bool ing = false) => job == SibylJob.ManageGarrisons
        ? (ing ? "managing your garrisons" : "manage your garrisons")
        : (ing ? "managing your production" : "manage your production");

    static (string Text, string Place) SibylWords(string detail)
    {
        var moved = System.Text.RegularExpressions.Regex.Match(detail, @"^(\d+) x (.+) in training at (.+) redirected from (.+) to (.+)$");
        if (moved.Success)
            return ($"{moved.Groups[1].Value} {moved.Groups[2].Value} in training at {moved.Groups[3].Value} now go to {moved.Groups[5].Value} (uprising) instead of {moved.Groups[4].Value}", moved.Groups[5].Value);
        // m6-advisor-sibyl §Manage Garrisons 7: a spare regiment standing elsewhere sent alone to a world short of its garrison
        var sent = System.Text.RegularExpressions.Regex.Match(detail, @"^(\d+) x (.+) moved from (.+) to (.+)$");
        if (sent.Success)
            return ($"{sent.Groups[1].Value} {sent.Groups[2].Value} sent from {sent.Groups[3].Value} to {sent.Groups[4].Value} (short of its garrison)", sent.Groups[4].Value);
        var troops = System.Text.RegularExpressions.Regex.Match(detail, @"^(\d+) x (.+) at (.+) for (.+)$");
        if (troops.Success)
            return ($"{troops.Groups[1].Value} {troops.Groups[2].Value} ordered at {troops.Groups[3].Value} for {troops.Groups[4].Value}", troops.Groups[4].Value);
        // m6-advisor-sibyl §Manage Production 0a: a construction yard founded on a world with none (m2-construction §Founding)
        var founded = System.Text.RegularExpressions.Regex.Match(detail, @"^(.+) founded at (.+)$");
        if (founded.Success)
            return ($"a {founded.Groups[1].Value} founded at {founded.Groups[2].Value} (you had none left; it builds itself)", founded.Groups[2].Value);
        var build = System.Text.RegularExpressions.Regex.Match(detail, @"^(.+) at (.+) from (.+)$");
        if (build.Success)
            return ($"a {build.Groups[1].Value} ordered at {build.Groups[3].Value} for {build.Groups[2].Value}", build.Groups[2].Value);
        return (detail, null);
    }

    void Snapshot()
    {
        _classOf.Clear(); _fleetOf.Clear(); _fleetOfUnit.Clear(); _sideOfUnit.Clear(); _sfAboard.Clear();
        foreach (var o in Host.Economy.Objects)
            if (o.Category is ObjectCategory.CapitalShip or ObjectCategory.Fighter or ObjectCategory.Regiment or ObjectCategory.SpecialForce or ObjectCategory.Facility)
            {
                _classOf[o.Id] = o.Class;
                if (o.Side is Side us) _sideOfUnit[o.Id] = us;
            }
        SnapshotMissions();
        foreach (var f in Game.State.Fleets.Values)
        {
            _fleetOf[f.Id] = (f.Name, f.Side);
            foreach (int id in f.Ships) _fleetOfUnit[id] = f.Id;
            foreach (int id in f.Squadrons) _fleetOfUnit[id] = f.Id;
        }
        foreach (var o in Host.Economy.Objects)
            if (o.Category == ObjectCategory.SpecialForce && o.Side == Player && o.AboardShip != 0 && _fleetOfUnit.TryGetValue(o.AboardShip, out int sff))
                _sfAboard[o.Id] = sff;
    }

    /// <summary>A fleet in a message: yours by its name; the enemy's as "a Collective fleet", since "Fleet 1 (Collective)" reads as your own
    /// Fleet 1 (QA playthrough 2026-11-27, item 13). Start: the words open the sentence.</summary>
    string FleetCalled(int id, Side? side, bool start) =>
        side == Player || side == null ? FleetName(id) : $"{(start ? "A" : "a")} {NameOf(side.Value)} fleet";

    string FleetName(int id) => _fleetOf.TryGetValue(id, out var f) ? f.Name : (Game.State.Fleets.TryGetValue(id, out var g) ? g.Name : $"Fleet {id}");

    /// <summary>
    /// A fleet's name as the screens show it: the name of your RenameFleet order waiting for the day (the core applies it first thing next
    /// day), else its own. Read from the order queue, so it also holds after a save and load the same day (UI review 16).
    /// </summary>
    public string NameOf(Fleet f) => RenamesOf(f).LastOrDefault()?.Name ?? f.Name;

    /// <summary>Your RenameFleet orders waiting for the day for this fleet, oldest first (at most one: a new one replaces it).</summary>
    IEnumerable<RenameFleetOrder> RenamesOf(Fleet f) =>
        Game.Queue.OfType<RenameFleetOrder>().Where(o => o.Side == Player && o.Fleet == f.Id).OrderBy(o => o.Sequence);

    /// <summary>
    /// Sends a RenameFleet order for a fleet of yours and shows the new name at once (Paul 2026-11-23: double-click the name to rename).
    /// The typed name is cleaned as the core cleans it (trimmed, accents folded); nothing happens when that leaves it empty or unchanged,
    /// so an empty name keeps the old one. The last name typed today wins (as the HQ move, QA-99): a rename already waiting is taken back,
    /// and a name back to the fleet's own leaves nothing to send. Returns the name shown now, or null. rule: m3-fleets §Orders (RenameFleet).
    /// </summary>
    public string RenameFleet(Fleet f, string typed)
    {
        string name = FleetModule.CleanFleetName(typed);
        if (name.Length == 0 || name == NameOf(f)) return null;
        foreach (long seq in RenamesOf(f).Select(o => o.Sequence).ToList()) Withdraw(seq);
        if (name != f.Name) Track(Host.Fleets.SubmitRenameFleet(Player, f.Id, name), $"Rename {f.Name} to {name}");
        return name;
    }
    Side? FleetSide(int id) => _fleetOf.TryGetValue(id, out var f) ? f.Side : (Game.State.Fleets.TryGetValue(id, out var g) ? g.Side : null);
    string ClassName(int id) => _classOf.TryGetValue(id, out var c) ? c : $"unit {id}";

    string Group(IEnumerable<int> units)
    {
        string s = GameScreen.Tally(units.Select(ClassName).OrderBy(c => c, StringComparer.Ordinal).Select(c => (c, 1)));
        return s.Length == 0 ? "nothing" : s;
    }

    string FleetsOf(IEnumerable<int> units) =>
        string.Join(", ", units.Where(_fleetOfUnit.ContainsKey).Select(u => FleetName(_fleetOfUnit[u])).Distinct().OrderBy(x => x, StringComparer.Ordinal));

    /// <summary>The words for a core refusal reason.</summary>
    public static string Why(string reason) => reason switch
    {
        RejectReason.UnknownFleet => "that fleet no longer exists",
        RejectReason.NotYours => "it is not yours",
        RejectReason.InTransit => "the fleet is travelling (wait until it arrives)",
        RejectReason.Immobile => "it cannot move (no working jump drive)",
        RejectReason.DrivesHot => "its jump drives are still hot: the enemy is after it",
        RejectReason.AlreadyThere => "it is already there",
        RejectReason.UnknownSystem => "unknown system",
        RejectReason.Unreachable => "there is no route there",
        RejectReason.NeedsShip => "needs a ship: it is outside your supply network", // rule: m6-supply-network §N-2
        RejectReason.NoYard => "this system has no suitable yard",
        RejectReason.WrongFamily => "this yard cannot build that",
        RejectReason.NotAvailable => "your side cannot build that",
        RejectReason.NotResearched => "not researched yet",
        RejectReason.BadCount => "bad amount",
        RejectReason.BadDestination => "bad destination (it must be one of your systems)",
        RejectReason.NoSlot => "no free slot on the planet for it",
        RejectReason.OnePerPlanet => "a planet can hold only one Sensor Station",
        RejectReason.UnknownItem => "unknown item",
        RejectReason.NoProject => "nothing is being built there",
        RejectReason.UnknownObject => "unknown object",
        RejectReason.NotCompleted => "not finished yet",
        RejectReason.UnknownShip => "unknown ship",
        RejectReason.UnknownSquadron => "unknown squadron",
        RejectReason.NotSameSystem => "they are not at the same system",
        RejectReason.TooFewShips => "the fleet would be left without ships",
        RejectReason.NoChange => "nothing would change",
        RejectReason.EmptySelection => "nothing selected",
        RejectReason.WholeFleet => "that is the whole fleet (select fewer ships)",
        RejectReason.SameFleet => "that is the same fleet",
        RejectReason.NoCapacity => "no room aboard",
        RejectReason.NotAboard => "not aboard",
        RejectReason.NotYourSystem => "it must be one of your systems",
        RejectReason.UnknownRegiment => "unknown regiment",
        RejectReason.AlreadyAboard => "already aboard",
        RejectReason.BadValue => "bad value",
        RejectReason.EmptyName => "the name is empty (the fleet keeps its old name)",
        RejectReason.NameTooLong => $"the name is longer than {FleetModule.MaxFleetNameLength} letters",
        BattleReject.AiSide => "the computer side cannot set that",
        BombardReject.NotAtSystem => "the fleet is not at that system",
        BombardReject.OwnSystem => "you cannot attack your own system",
        BombardReject.EnemyFleetPresent => "an enemy fleet is in the way (win the battle first)",
        BombardReject.NoBombardPower => "this fleet cannot bombard",
        BombardReject.OrderPending => "that fleet already has an attack order",
        HqRejectReason.NotCollective => "only the Collective has a headquarters to move",
        HqRejectReason.NoHq => "there is no headquarters any more",
        HqRejectReason.NotHeld => "the headquarters can only move to a system you hold",
        HqRejectReason.Pinned => "a large enemy blockade pins the headquarters where it is (break the blockade first)",
        HqRejectReason.NoFunds => "not enough refined material to move the headquarters",
        AssaultReject.NoTroops => "no regiments aboard",
        AssaultReject.FullyShielded => "the planet's shields are too strong (bombard the shield generators first)",
        Praedra.Core.Harvester.HarvesterReject.NoHarvester => "the fleet holds no finished harvester",
        Praedra.Core.Harvester.HarvesterReject.AlreadyDestroyed => "that system is already destroyed",
        Praedra.Core.Harvester.HarvesterReject.Recharging => "it is too soon after the last harvest (one harvest a year)",
        Praedra.Core.Harvester.HarvesterReject.HarvesterLimit => "only one harvester per system: this system already has one (build it at another shipyard)",
        "SystemDestroyed" => "that system was destroyed by the harvester",
        RejectReason.NoUpkeep => "not enough free upkeep for that many (build fewer, or add mines and refineries)",
        RejectReason.NotOnRoute => "a Sensor Station can only stand on a system on a lane",
        RejectReason.CannotScrap => "special forces cannot be scrapped",
        RejectReason.GameOver => "the game is over",
        RejectReason.ShipNotInFleet => "that ship is not in the fleet any more",
        RejectReason.SquadronFleet => "a fleet of fighters alone (with no ships) cannot take part in that",
        RejectReason.SquadronAboard => "a squadron aboard a ship cannot fly on its own (land it first)",
        RejectReason.SquadronNotBased => "the squadron must be on the planet first",
        RejectReason.NotAtFleetSystem => "it is not at the fleet's system",
        _ => Plain(reason),
    };

    /// <summary>A refusal code with no words of its own, as plain lower-case words ("NoUpkeep" -> "no upkeep"), so no code shows raw.</summary>
    static string Plain(string reason) =>
        string.IsNullOrEmpty(reason) ? reason : System.Text.RegularExpressions.Regex.Replace(reason, "(?<=[a-z])(?=[A-Z])", " ").ToLowerInvariant();

    /// <summary>The words for a refused character order (the shared reasons read differently for a character). rule: m5-characters-and-talent §Posts (Orders), §Moving a character alone.</summary>
    public static string WhyCharacter(string reason) => reason switch
    {
        CharacterReject.UnknownCharacter => "that character is not in the game",
        CharacterReject.NotFree => "the character is not free (injured, captured or dead)",
        CharacterReject.NotAtSystem => "the character is not at that system (wait until it gets there)",
        CharacterReject.FleetInTransit => "the fleet is travelling (wait until it arrives)",
        CharacterReject.AlreadyAttached => "the character is already aboard a fleet (detach it first)",
        CharacterReject.OnMission => "the character is on a mission",
        CharacterReject.HoldsSystemPost => "the character is a system General (release that post first)",
        CharacterReject.NoCapability => "the character cannot hold that post",
        CharacterReject.PostTaken => "that post is already taken",
        CharacterReject.NotAttached => "the character is not aboard a fleet",
        CharacterReject.AlreadyHoldsSystemPost => "the character is already the General of another system",
        CharacterReject.NoSystemGeneral => "that system has no General",
        CharacterReject.Attached => "the character is aboard a fleet (detach it first, or move the fleet)",
        CharacterReject.NoPath => "there is no route there",
        RejectReason.InTransit => "the character is already travelling",
        RejectReason.AlreadyThere => "the character is already there",
        RejectReason.NotYourSystem => "the system must be one of yours",
        _ => Why(reason),
    };

    // ------------------------------------------------------------------ characters (the player's own side only: rule m5-fog-and-hq §N8 OwnState)

    public CharacterModule Chars => Host.Characters;

    /// <summary>A leader's name as shown everywhere: without their rank ("Lucan Mordant", Paul 2026-11-22). The rank is in <see cref="CharTitle"/>.</summary>
    public string CharName(int id) => Chars.Data.TryGet(id, out var c) ? c.ShownName : $"character {id}";
    /// <summary>Rank and name ("Admiral Lucan Mordant") for a leader's hover; just the name when they have no rank.</summary>
    public string CharTitle(int id) => Chars.Data.TryGet(id, out var c) ? c.Name : $"character {id}";   // the data name is rank + shown name (CharacterData.ApplyRanks)
    /// <summary>A leader's name for a card: first name on top, last name under it (Paul 2026-11-22); a one-word name stays on one line.</summary>
    public static string CardName(string name) { int i = name.LastIndexOf(' '); return i > 0 ? name[..i] + "\n" + name[(i + 1)..] : name; }

    /// <summary>The player's characters in play, by name. Characters of the other side are never listed: the fog API does not say where they are.</summary>
    public IReadOnlyList<CharacterRecord> MyCharacters =>
        Chars.InPlay.Where(c => c.Side == Player).OrderBy(c => CharName(c.Id), StringComparer.Ordinal).ThenBy(c => c.Id).ToList();

    /// <summary>The system the character is General of, or null.</summary>
    public string SystemPostOf(CharacterRecord c) =>
        Game.State.Characters.SystemGenerals.Where(kv => kv.Value == c.Id).Select(kv => kv.Key).FirstOrDefault();

    /// <summary>Remember a queued character order (and the fleet it concerns, or -1) for the panels and the refusal message.</summary>
    public long TrackCharacter(int character, int fleet, long sequence, string what)
    {
        _pendingChar[sequence] = character;
        _charOrders.Add(sequence);
        if (fleet >= 0) _pendingFleet[sequence] = fleet;
        return Track(sequence, what);
    }

    public IEnumerable<string> PendingOfCharacter(int character) => PendingOrdersOfCharacter(character).Select(o => o.What);

    public IEnumerable<(long Seq, string What)> PendingOrdersOfCharacter(int character) =>
        _pendingChar.Where(kv => kv.Value == character && _pending.ContainsKey(kv.Key)).OrderBy(kv => kv.Key).Select(kv => (kv.Key, _pending[kv.Key]));

    public void PlanCharacterMove(int character, PlannedMove m) => _plannedCharMoves[character] = m;
    public PlannedMove? PlannedCharacterMoveOf(int character) => _plannedCharMoves.TryGetValue(character, out var m) ? m : null;

    /// <summary>The last day of a trip (the next stop plus the remaining hops).</summary>
    public static int ArrivalDay(FleetTransit t)
    {
        int day = t.DueDay;
        for (int h = t.HopIndex + 1; h < t.HopTicks.Count; h++) day += t.HopTicks[h];
        return day;
    }

    public static string StatusWords(CharacterRecord c) => c.Status switch
    {
        CharacterStatus.Injured => c.Injury > 0 ? $"injured ({c.Injury} injury points)" : "injured",
        CharacterStatus.Captured => "captured",
        CharacterStatus.Dead => "dead",
        _ => "free",
    };

    /// <summary>
    /// Where a prisoner is held, to follow "is a prisoner": on a world, or aboard a fleet, and then where that fleet stands; empty when nobody can say
    /// (with an enemy team). The place is the one a Rescue goes to. rule: m5-missions §Targets (Rescue, prisoner aboard a fleet, QA-7)
    /// </summary>
    public string HeldWords(CharacterRecord c)
    {
        string aboard = c.HeldAboard == 0 ? "" : c.Captor == Player ? " aboard your fleet" : " aboard an enemy fleet";
        return Chars.LocationOf(c) is string at ? $"{aboard} at {at}" : aboard == "" ? "" : aboard + " on its way";
    }

    /// <summary>What to do about one of the player's leaders in prison: no team can reach one whose prison is under way.</summary>
    public string RescueWords(CharacterRecord c) => Chars.LocationOf(c) != null ? "Send a team on a Rescue mission to get this leader back."
        : "No team can reach this leader until they are brought to a world; then a Rescue mission can.";

    /// <summary>Where one of the player's characters is, in words (system, fleet, or travelling with the arrival day).</summary>
    public string WhereIsCharacter(CharacterRecord c)
    {
        if (c.Status == CharacterStatus.Dead) return c.System != null ? $"fell at {c.System}" : "dead";
        if (c.Status == CharacterStatus.Captured) return $"held prisoner{(HeldWords(c) is { Length: > 0 } held ? held : " at an unknown place")} by the {(c.Captor is Side cap ? NameOf(cap) : "enemy")}";
        if (MissionOf(c.Id) is { } mg) return MissionWhere(mg);
        if (c.AttachedFleet != 0 && Game.State.Fleets.TryGetValue(c.AttachedFleet, out var f))
        {
            if (f.Transit is { } ft && f.At == null) return $"aboard fleet {NameOf(f)}, travelling to {ft.Path[^1]}, arrives day {ArrivalDay(ft)}";
            return $"aboard fleet {NameOf(f)} at {f.At}";
        }
        if (c.Transit is { } t && c.System == null) return $"travelling alone to {t.Path[^1]}, arrives day {ArrivalDay(t)}";
        if (PlannedCharacterMoveOf(c.Id) is { } pm) return $"at {c.System}; leaving for {pm.To}, arrives day {pm.ArrivalDay}";
        if (c.Transit is { } t2) return $"at {c.System}; leaving for {t2.Path[^1]}, arrives day {ArrivalDay(t2)}";
        return $"at {c.System}";
    }

    /// <summary>The system to centre the map on for a character (where it is, or the next stop of its trip), or null.</summary>
    public string MapPlaceOf(CharacterRecord c)
    {
        var at = Chars.LocationOf(c);
        if (at != null) return at;
        if (MissionOf(c.Id) is { } mg) return MissionMapPlace(mg);
        if (c.AttachedFleet != 0 && Game.State.Fleets.TryGetValue(c.AttachedFleet, out var f) && f.Transit is { } ft) return ft.Path[ft.HopIndex + 1];
        return c.Transit is { } t ? t.Path[Math.Min(t.HopIndex + 1, t.Path.Count - 1)] : c.System;
    }

    /// <summary>The character's post in words. rule: m5-characters-and-talent §Posts.</summary>
    public string RoleOf(CharacterRecord c)
    {
        if (SystemPostOf(c) is string sys) return $"system General of {sys}";
        if (c.AttachedFleet != 0)
        {
            string fn = FleetName(c.AttachedFleet);
            return c.Post == CharacterPost.None ? $"passenger on {fn}" : $"fleet {PostWords(c.Post)} of {fn}";
        }
        return "no post";
    }

    /// <summary>The skills the sheet uses (leadership feeds the posts), and Talent rank only when the side knows the character is a talented character. rule: m5-characters-and-talent §Posts, §Talent (Rank).</summary>
    public string SkillsOf(CharacterRecord c, bool talent = true)
    {
        string s = $"Leadership {Chars.EffectiveSkill(c, Skill.Leadership)}, combat {Chars.EffectiveSkill(c, Skill.Combat)}, diplomacy {Chars.EffectiveSkill(c, Skill.Diplomacy)}, espionage {Chars.EffectiveSkill(c, Skill.Espionage)}";
        if (talent && c.TalentHolder && c.TalentDiscovered && Chars.RankOf(c) is TalentRank r) s += $"; Talent: {RankWords(r)} ({c.EffectiveTalent})";
        return s;
    }

    /// <summary>Which posts the character's record allows. rule: m5-characters-and-talent §Posts (Capability).</summary>
    public string CapabilityOf(CharacterRecord c)
    {
        var can = FleetPosts.Where(p => Chars.CanHold(c, p)).Select(PostWords).ToList();
        return can.Count == 0 ? "Cannot hold a post (may ride a fleet as a passenger)." : "Can be " + string.Join(", ", can) + ".";
    }

    /// <summary>
    /// The fleet posts in the order the Fleet window shows them: Admiral, General, and Commander only with the Classic switch (Paul 2026-11-27, "Merge
    /// into Admiral"). rule: m5-characters-and-talent §Posts (Commander merged into Admiral).
    /// </summary>
    public CharacterPost[] FleetPosts => Chars.Params.CommanderIntoAdmiral
        ? new[] { CharacterPost.Admiral, CharacterPost.General }
        : new[] { CharacterPost.Admiral, CharacterPost.General, CharacterPost.Commander };

    public static string PostWords(CharacterPost p) => p switch
    {
        CharacterPost.Admiral => "Admiral",
        CharacterPost.Commander => "Commander",
        CharacterPost.General => "General",
        _ => "passenger",
    };

    static string PostKindWords(PostKind p) => p switch
    {
        PostKind.Admiral => "a fleet Admiral",
        PostKind.Commander => "a fleet Commander",
        PostKind.General => "a fleet General",
        _ => "a system General",
    };

    /// <summary>Classic text names of the ranks. rule: m5-characters-and-talent §Talent (Rank).</summary>
    public static string RankWords(TalentRank r) => r switch
    {
        TalentRank.Deviation => "Deviation",
        TalentRank.Anomaly => "Anomaly",
        TalentRank.Unforecastable => "Unforecastable",
        _ => "Latent",
    };

    static string SensorSizeWords(SensorSize s) => s switch
    {
        SensorSize.Few => "a small",
        SensorSize.Squadron => "a squadron-sized",
        _ => "a large",
    };

    static string At(string system) => system == null ? "" : $" at {system}";

    static string CauseWords(string cause) => cause switch
    {
        CharacterCause.Battle => " in battle",
        CharacterCause.Harvester => " by the harvester",
        CharacterCause.Uprising => " in an uprising",
        CharacterCause.Assault => " in an invasion",
        CharacterCause.Mission => " on a mission",
        CharacterCause.Intercept => " (caught by an enemy fleet)",
        CharacterCause.FleetDissolved => " (the fleet is gone)",
        CharacterCause.FleetMoved => " (the fleet moved off)",
        CharacterCause.Merged => " (the fleets merged)",
        CharacterCause.HolderChanged => " (the system changed hands)",
        CharacterCause.SystemDestroyed => " (the system was destroyed)",
        CharacterCause.Injured => " (injured)",
        CharacterCause.Captured => " (captured)",
        CharacterCause.Killed => " (killed)",
        _ => "",
    };

    string FleetSystem(int fleet) => Game.State.Fleets.TryGetValue(fleet, out var f) ? f.At : null;

    const string HqOrderPrefix = "Move the HQ";
    static bool IsHqOrder(string what) => what.StartsWith(HqOrderPrefix, StringComparison.Ordinal);

    /// <summary>The words for a refused MoveHq order (the shared reasons read differently for the HQ).</summary>
    public static string WhyHq(string reason) => reason switch
    {
        RejectReason.InTransit => "the headquarters is already moving",
        RejectReason.AlreadyThere => "the headquarters is already there",
        RejectReason.Unreachable => "there is no route there",
        _ => Why(reason),
    };

    static string HqCauseWords(string cause) => cause switch
    {
        FogModule.CauseCaptured => "the system was captured",
        FogModule.CauseDestinationLost => "its destination was lost while it travelled",
        FogModule.CauseSystemDestroyed => "the system was destroyed",
        _ => cause,
    };
}
