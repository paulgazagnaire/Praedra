using System;
using System.Collections.Generic;
using System.Linq;
using Praedra.Core.AI;
using Praedra.Core.Battle;
using Praedra.Core.Characters;
using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;

namespace PraedraViewer;

/// <summary>
/// The day stops before a battle that the player wants to decide himself, and goes on with its outcome (78-the-campaign-fights, part F). Only in games whose battles are fought in free flight; in all others nothing here is
/// ever called. rule: m7-campaign-battles §How the day waits
/// </summary>
public sealed partial class GameSession
{
    (int Day, int FirstEvent, List<string> Switched, IReadOnlyList<SubmittedOrder> Advised)? _half; // the day that waits: what it had done when it stopped
    /// <summary>The game of this morning, all orders given. A day that waits cannot be saved itself, so this is what a save holds until it has gone on. rule: m7-campaign-battles §How the day waits</summary>
    string _morning; bool _planned;
    readonly HashSet<string> _seen = []; // the battles of this day that he led to their end himself: no report stops the day to tell him about them
    readonly Dictionary<string, string> _records = new(StringComparer.Ordinal); // the files of this day's battles, by system: looked up only
    readonly Dictionary<string, string> _keptBy = new(StringComparer.Ordinal); // what the report of a battle adds, by system: why ships that were told to leave are lost
    /// <summary>What the screen writes into a save.</summary>
    public Func<string> Notes;
    /// <summary>The line of a save that was made when the day had been planned already, the computer's orders included.</summary>
    internal string PlannedMark => _planned ? Planned : ""; string Planned => $"\nplanned\t{Game.Day}\t{_fights}"; string _fights; // what the battles of this morning are called: another morning, another try
    /// <summary>This game was saved with a battle's card open: that card comes again.</summary>
    public bool CardWasOpen => _planned;
    void WasPlanned()
    {
        foreach (string line in (Host.ScreenNotes ?? "").Split('\n')) if (line.TrimEnd('\r').Split('\t') is ["planned", var day, var fights] && day == Game.Day.ToString(System.Globalization.CultureInfo.InvariantCulture)) (_planned, _fights) = (true, fights);
    }
    /// <summary>The file this battle is written into while he fights it. It is there: he has begun it and left it. rule: 78-the-campaign-fights 4</summary>
    public string RecordOf(CampaignFight fight) => System.IO.Path.Combine(Battle.Space.SpaceRecords.Going, $"{_fights} {fight.Force.System}.txt");
    string Morning() { _fights ??= DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss-fff", System.Globalization.CultureInfo.InvariantCulture); Host.ScreenNotes = (Notes?.Invoke() ?? "") + Planned; return Host.SaveWithSettings(); }

    /// <summary>The battles the day waits for, those with the most at stake first.</summary>
    public IReadOnlyList<CampaignFight> Battles => Host.Game.Waits ? Host.Battles.Waiting.OrderByDescending(f => Home(f.Force.System)).ThenBy(f => BriefOf(f).Matters ?? BattleMatters.Unknown).ThenByDescending(f => f.Ships.Count).ThenBy(f => f.Force.System, StringComparer.Ordinal).ToList() : [];
    (int Day, HashSet<string> Systems) _comesTo = (-1, null); // membership test only
    /// <summary>The enemy fleets he sees now. Where his ships have just come upon somebody and the battle waits for his answer, the map tells no more than the card: he did not know them this morning. rule: m7-campaign-battles §What the card says</summary>
    public IReadOnlyList<(string System, Praedra.Core.Fog.FleetPicture Fleet)> VisibleFleets()
    {
        var all = Fog.VisibleFleets(Player); if (!Host.Game.Waits) return all;
        if (_comesTo.Day != Game.Day) _comesTo = (Game.Day, Host.Battles.Waiting.Where(f => BriefOf(f).Blind).Select(f => f.Force.System).ToHashSet());
        return all.Where(v => !_comesTo.Systems.Contains(v.System)).ToList();
    }
    /// <summary>All that he can know about it.</summary>
    public CampaignBrief BriefOf(CampaignFight fight) => Host.Battles.Brief(fight, Player);

    /// <summary>How many old wrecks lie where he will fight this battle, and how many battles left them there. rule: m7-campaign-battles §The field remembers</summary>
    public (int Count, int Battles) WrecksOf(CampaignFight fight)
    {
        if (fight.Force.Wrecks.IsEmpty || fight.SeenBy((int)Player).Scene.Ground?.Wrecks is not { IsEmpty: false } there) return (0, 0);
        var kept = Game.State.Battle.Wrecks?.GetValueOrDefault(fight.Force.System); return (there.Length, Math.Max(1, kept?.Where(l => there.Any(w => w.ToString() == l.Wreck)).Select(l => l.Day).Distinct().Count() ?? 1));
    }

    /// <summary>His leaders at this place, the Admiral of his ships first.</summary>
    public IReadOnlyList<CharacterRecord> LeadersAt(string system) => MyCharacters.Where(c => c.Status is not (CharacterStatus.Dead or CharacterStatus.Captured) && Host.Characters.LocationOf(c) == system).OrderByDescending(Host.Characters.EffectiveLeadership).ThenBy(c => c.Id).ToList();
    /// <summary>Who leads the two fleets that meet, by the name the player reads; empty: nobody. It is the Admiral whose skill the battle counts, also when more than one is there. rule: m7-space-battle §28.1, 79-the-admiral-has-a-face 1</summary>
    public (string Hand, string Collective) AdmiralsOf(CampaignFight fight)
    {
        string Of(Side side)
        {
            if (fight.Force.Leadership[(int)side] < 0) return ""; var here = fight.Force.Units.Where(u => u.IsCapital && u.Side == side).Select(u => u.ObjectId).ToHashSet(); // membership test only
            var fleet = Game.State.Fleets.Values.Where(f => f.Side == side && f.Ships.Any(here.Contains)).OrderByDescending(Host.Characters.AdmiralLeadership).ThenBy(f => f.Id).FirstOrDefault();
            return fleet != null && Host.Characters.AdmiralLeadership(fleet) > 0 && Host.Characters.HolderOf(fleet.Id, CharacterPost.Admiral) is { } who ? CharName(who.Id) : "";
        }
        return (Of(Side.Hand), Of(Side.Collective));
    }
    /// <summary>His capital or his headquarters.</summary>
    public bool Home(string system) => system == MyHqSystem || Player == Side.Hand && system == GameBoot.HandCapital;

    void AskForBattles() { WasPlanned(); if (Rules != BattleRuleset.Space) return; Host.Battles.Asks = Wants; var fights = Host.Battles.SpaceFighter; Host.Battles.SpaceFighter = fight => { var b = fights(fight); Keep(fight.Force.System, b); return b; }; }
    /// <summary>A battle that nobody led by hand: written down beside the others, so that he can look at it.</summary>
    void Keep(string system, SpaceBattle b) { string file = Battle.Space.SpaceRecords.New(system, campaign: true); Battle.Space.SpaceRecords.Write(b, null, file); _records[system] = file; }
    bool Wants(CampaignFight fight) => BriefOf(fight).Asked(UiSettings.AskBattles switch { BattleAsk.Always => AskBefore.Always, BattleAsk.Never => AskBefore.Never, _ => AskBefore.WhenItMatters });

    /// <summary>What came of a battle, whoever led the ships: the day takes it when it goes on. With more battles to come today it goes into the morning's save as well: whoever stops here has not fought for nothing.</summary>
    public void Decided(CampaignFight fight, CampaignOutcome outcome, bool seen, bool more, string why = "")
    {
        if (why != "") _keptBy[fight.Force.System] = why;
        if (seen) _seen.Add(fight.Force.System);
        long seq = Host.Battles.HandIn(fight, outcome, Player); string at = RecordOf(fight), kept = Battle.Space.SpaceRecords.New(fight.Force.System, campaign: true);
        if (System.IO.File.Exists(at)) try { System.IO.Directory.CreateDirectory(Battle.Space.SpaceRecords.Campaign); System.IO.File.Move(at, kept); _records[fight.Force.System] = kept; } catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { Godot.GD.PushWarning($"The record of the battle stays where it is: {e.Message}"); }
        if (!more || _morning == null) return;
        var order = Game.Queue.First(o => o.Sequence == seq); var morning = GameBoot.LoadGame(Data, _morning); morning.Game.Submit(n => order with { Sequence = n }); _morning = morning.SaveWithSettings();
    }
}
