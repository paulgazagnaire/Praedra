using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Praedra.Core.Battle;
using Praedra.Core.SpaceBattle;

namespace PraedraViewer;

/// <summary>
/// Two fleets have met and the day waits: the card at the system where it happened, with Fight, Your Admiral and Leave (78-the-campaign-fights, part F, rules 5 and 6). Nothing on the map moves until it is answered;
/// Space or Enter fights. Only in games whose battles are fought in free flight. rule: m7-campaign-battles §How the day waits
/// </summary>
public partial class GameScreen
{
    /// <summary>He wants to fight it himself: whoever shows the battle hands its outcome back, and whether he saw it to its end. With the record of it when he left it in the middle.</summary>
    public event Action<CampaignFight, SpaceRecord, Action<CampaignOutcome, bool>> FightRequested;

    PanelContainer _battleCard; CampaignFight _battle; List<CampaignFight> _battlesLeft = new(); bool _ranBefore;
    (int Count, int Battles) _wrecks; Texture2D _wreckSign; // the old ones that lie where this battle is fought
    (SpaceRecord Of, bool Ours)? _left; Task<CampaignOutcome> _admiral; string _admiralDoes = "", _before = "";
    /// <summary>The day waits for an answer.</summary>
    internal bool BattleOpen => _battle != null;

    /// <summary>The day has stopped before its battles: the first card.</summary>
    void AskBattles()
    {
        _ranBefore = _playing; _before = ""; _battlesLeft = S.Battles.ToList(); Autosave(); /* the morning: whoever stops now finds this card again */ Pause(_battlesLeft.Count == 0 ? null : "Paused: a battle"); NextBattle();
    }

    void NextBattle()
    {
        _battle = _battlesLeft.FirstOrDefault(); _admiral = null; _admiralDoes = "";
        ShowHover(null); HideLaneHover();
        if (_battle != null) { _left = Battle.Space.SpaceRecords.Left(S.RecordOf(_battle), _battle.Data); _wrecks = S.WrecksOf(_battle); FrameBattle(); BuildBattle(); return; }
        if (_battleCard != null) _battleCard.Visible = false;
        _playing = _ranBefore; RunDay(); Autosave(); /* whoever stops now does not get these battles a second time */ RefreshTop(); // the same day goes on, and may stop for what came of it
    }

    void FrameBattle()
    {
        if (!G.TryFindSystem(_battle.Force.System, out int at)) return;
        if (InMoveMode) CancelMove();
        var free = new Rect2(ChaseWidth / 2, TopClear + 40, Math.Max(100, _view.Size.X - ChaseWidth - (_drawer.Visible ? DrawerWidth : 0)), Math.Max(100, _view.Size.Y - TopClear - 200));
        if (!free.HasPoint(_view.SystemScreen(at))) { _view.FocusOn(at, 2.4f); OnViewChanged(); }
        _view.NamedSystem = at; _view.QueueRedraw();
    }

    void BuildBattle()
    {
        if (_battleCard == null)
        {
            _battleCard = new PanelContainer { MouseFilter = MouseFilterEnum.Stop, Name = "BattleCard" };
            _battleCard.AddThemeStyleboxOverride("panel", Ui.WindowBox(16, 14)); _mapHolder.AddChild(_battleCard);
        }
        Ui.Clear(_battleCard);
        using var look = Ui.Window();
        var force = _battle.Force; var stakes = S.StakesOf(_battle);
        var v = Ui.VBox(10); v.CustomMinimumSize = new Vector2(ChaseWidth - 32, 0); _battleCard.AddChild(v);
        if (_before != "") v.AddChild(ChaseText(_before, Look.Muted));
        v.AddChild(Look.Words(_left == null ? $"Battle at {force.System}" : $"The battle at {force.System} goes on", 24, Look.Text));
        if (_left is { } left) v.AddChild(ChaseText(left.Ours ? $"You left it after {left.Of.Ticks / 600}:{left.Of.Ticks / 10 % 60:00}." : "This battle was fought with an older version. Your Admiral finishes it.", Look.Text));
        if (_left == null && AtStake(force, stakes) is { } most) v.AddChild(ChaseText(most, Ui.Warn));
        if (_left == null) foreach (var side in new[] { S.Enemy, Me })
        {
            bool mine = side == Me; var ships = force.Units.Where(u => u.Side == side && u.IsCapital).OrderByDescending(u => SizeOfClass(u.Class.Name)).ThenByDescending(u => u.HullMax).ThenBy(u => u.ObjectId).ToList(); int wings = force.Units.Count(u => u.Side == side && !u.IsCapital);
            v.AddChild(Look.Words($"{(mine ? "You" : "Enemy")}: {Ui.Count(ships.Count, "ship", "ships")}{(wings > 0 ? $", {Ui.Count(wings, "squadron", "squadrons")}" : "")}", 16, mine ? Ui.You : Ui.Enemy));
            var tiles = new GridContainer { Columns = RunnersShown, MouseFilter = MouseFilterEnum.Ignore }; tiles.AddThemeConstantOverride("h_separation", 6); tiles.AddThemeConstantOverride("v_separation", 6);
            foreach (var u in ships.Take(SpaceFleet.MostShips)) tiles.AddChild(ShipTile(u.Class.Name, side == Praedra.Core.Clock.Side.Hand, mine ? Ui.You : Ui.Enemy, (float)(u.Hull / u.HullMax)));
            v.AddChild(tiles);
            if (ships.Count > SpaceFleet.MostShips) v.AddChild(ChaseText($"The strongest {Ui.NumberWord(SpaceFleet.MostShips)} start. {(ships.Count == SpaceFleet.MostShips + 1 ? "One waits in the Deep and comes" : $"{ships.Count - SpaceFleet.MostShips} wait in the Deep and come")} when a ship is gone.", Look.Muted));
        }
        if (_left == null)
        {
            v.AddChild(ChaseText(Odds(stakes), Look.Text));
            if (_wrecks.Count > 0)
            {
                var row = Ui.HBox(10); row.AddChild(new TextureRect { Texture = _wreckSign ??= Battle.Space.SpaceChart.Sign().Texture(), StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = MouseFilterEnum.Ignore });
                row.AddChild(Look.Words(Battle.Space.SpaceChart.Lying(_wrecks.Count, _wrecks.Battles), 16, Look.Text)); v.AddChild(row);
            }
            var (words, warns) = Led(force.Leadership[(int)Me], force.Leadership[(int)S.Enemy], _battle.Data.Params.AdmiralStep); if (words != "") v.AddChild(ChaseText(words, warns ? Ui.Warn : Look.Muted));
        }
        var buttons = Ui.HBox(8); bool busy = _admiral != null;
        void Key(string words, Action act, string tip, bool first = false)
        {
            var b = FleetAction(words, words, act, tip, disabled: busy); if (first) b.AddThemeStyleboxOverride("normal", ButtonBox(Look.Text)); // the brighter line: Enter presses it
            b.SizeFlagsHorizontal = SizeFlags.ExpandFill; if (b.GetChild(0).GetChild(0) is BoxContainer inner) inner.Alignment = BoxContainer.AlignmentMode.Center; buttons.AddChild(b);
        }
        if (_left == null) Key("Fight", FightBattle, "You lead your ships yourself (Enter).", true); else if (_left.Value.Ours) Key("Go on", FightBattle, "You lead your ships on from where you left them (Enter).", true);
        Key("Your Admiral", () => LetAdmiral(false), "Your Admiral fights it, and you read what came of it.");
        if (_left == null && !force.Trapped[(int)Me]) Key("Leave", () => LetAdmiral(true), "Your ships jump away as soon as they can. The enemy shoots until then.");
        v.AddChild(buttons);
        if (busy) v.AddChild(ChaseText(_admiralDoes, Look.Muted)); else if (_battlesLeft.Count > 1) v.AddChild(ChaseText($"{_battlesLeft.Count - 1} more today.", Look.Muted));
        _battleCard.Visible = true; _battleCard.ResetSize(); PlaceBattle();
    }

    /// <summary>Why this one counts, the weightiest reason only; null: a battle like others.</summary>
    string AtStake(CampaignForce force, CampaignStakes stakes)
    {
        if (force.System == S.MyHqSystem) return Me == Praedra.Core.Clock.Side.Hand ? "Your capital." : "The Hearth is here.";
        if (S.Home(force.System)) return "Your capital.";
        if (force.Hunted >= 0) return force.Hunted == (int)Me ? "They came after you, and your jump drives are still hot." : "They fled here. Their jump drives are still hot.";
        if (stakes.Harvester) return "Your harvester is here. It is lost when its guard is.";
        return S.LeadersAt(force.System) is { Count: > 0 } led ? $"{S.CharName(led[0].Id)} is here." : null;
    }

    /// <summary>The strength of both sides in words: what the ships that can fight are worth, as hurt as they are. rule: 78-the-campaign-fights 6</summary>
    static string Odds(CampaignStakes s)
    {
        if (s.OnlyTroops) return s.OurShips == 1 ? "Your ship cannot fight. It can only run." : "Your ships cannot fight. They can only run.";
        double r = s.Ours / (double)Math.Max(1, s.Theirs);
        return r >= 2.5 ? "You are far stronger." : r >= 1.25 ? "You are stronger." : r > 0.8 ? "An even fight." : r > 0.4 ? "They are stronger." : "They are far stronger.";
    }

    /// <summary>Who has an Admiral, and what that does to the guns; -1 = none. Nobody has one: nothing to say. rule: m7-space-battle §28.1</summary>
    static (string Words, bool Warns) Led(int ours, int theirs, int step)
    {
        int us = ours / step, them = theirs / step;
        if (ours < 0 && theirs < 0) return ("", false);
        // "aboard": the button beside it says "Your Admiral", whoever that is
        if (ours < 0) return ($"They have an Admiral aboard{(them > 0 ? $": their guns hit {them}% harder" : "")}. You have none aboard.", true);
        if (theirs < 0) return ($"You have an Admiral aboard{(us > 0 ? $": your guns hit {us}% harder" : "")}. They have none.", false);
        return ($"Both sides have an Admiral aboard{(us > 0 || them > 0 ? $": your guns hit {us}% harder, theirs {them}%" : "")}.", false);
    }

    /// <summary>What came of the battle before this one, in one line on the next card: its report opens when the day is over.</summary>
    string Came(CampaignFight fight, CampaignOutcome outcome)
    {
        var after = outcome.Units.Items.ToDictionary(a => a.Unit); // lookup only
        bool Holds(Praedra.Core.Clock.Side s) => fight.Force.Units.Any(u => u.Side == s && u.IsCapital && after[u.ObjectId] is { Loss: null, Left: false });
        int had = fight.Force.Units.Count(u => u.Side == Me && u.IsCapital), lost = fight.Force.Units.Count(u => u.Side == Me && u.IsCapital && after[u.ObjectId].Loss != null); bool held = Holds(Me), theirs = Holds(S.Enemy);
        return $"{fight.Force.System}: {(held == theirs ? "neither side won" : held ? "you won" : "they won")}. {(lost == 0 ? "You lost no ship." : lost == had ? had == 1 ? "Your ship is lost." : "All your ships are lost." : $"You lost {lost} of {had} ships.")}";
    }

    void FightBattle()
    {
        if (_battle is not { } fight || _admiral != null || FightRequested == null) return; if (_left is { Ours: false }) { LetAdmiral(false); return; }
        FightRequested(fight, _left?.Of, (outcome, seen) => Answered(fight, outcome, seen));
    }

    /// <summary>The computer leads his ships too, on a thread of its own: a whole battle takes a few seconds.</summary>
    void LetAdmiral(bool leaves)
    {
        if (_battle is not { } fight || _admiral != null) return;
        var grade = S.Host.Battles.Params.SpaceGrade; int side = (int)Me; _admiralDoes = leaves ? "Your ships are leaving." : "Your Admiral fights.";
        var left = _left is { Ours: true } l ? l.Of : null; string file = S.RecordOf(fight); _admiral = Task.Run(() =>
        {
            var his = fight.SeenBy(side); /* as he begins it himself: his ships are the first */ var b = left == null ? his.Fight(grade, leaves ? side : -1) : his.Finish(left.Again(Battle.Space.SpaceRecords.Design, his.Data), grade);
            Battle.Space.SpaceRecords.Write(b, null, file); return his.Outcome(b);
        });
        BuildBattle();
    }

    void Answered(CampaignFight fight, CampaignOutcome outcome, bool seen)
    {
        _before = Came(fight, outcome); _battlesLeft.Remove(fight); S.Decided(fight, outcome, seen, _battlesLeft.Count > 0); if (_battlesLeft.Count > 0) Autosave(); _view.NamedSystem = -1; NextBattle();
    }

    /// <summary>He wants to look at a battle that is over: the file of it, and where it was.</summary>
    public event Action<SpaceRecord, string> WatchRequested;
    /// <summary>The battle that a report tells about can be fought again before his eyes: its file is there and of this game.</summary>
    bool CanWatch(Message m) => WatchRequested != null && m?.Watch != null && Battle.Space.SpaceRecords.Left(m.Watch, S.Host.Battles.SpaceRules) is { Ours: true };
    void Watch(Message m) { if (CanWatch(m) && Battle.Space.SpaceRecords.Left(m.Watch, S.Host.Battles.SpaceRules) is { } r) WatchRequested(r.Of, m.System); }

    /// <summary>Every frame: the card stays beside its system, and the Admiral may be done.</summary>
    void TickBattle()
    {
        if (_battle == null) return;
        PlaceBattle();
        if (_admiral is not { IsCompleted: true } done) return;
        if (done.IsFaulted) { GD.PushError($"The battle at {_battle.Force.System}: {done.Exception?.InnerException}"); _battlesLeft.Remove(_battle); NextBattle(); return; } // the day works it out by itself
        Answered(_battle, done.Result, false);
    }

    void PlaceBattle()
    {
        if (_battleCard is not { Visible: true } || _battle == null || !G.TryFindSystem(_battle.Force.System, out int at)) return;
        var size = _battleCard.Size.Max(_battleCard.GetCombinedMinimumSize()); var a = _view.SystemScreen(at); float right = _mapHolder.Size.X - 8 - (_drawer.Visible ? DrawerWidth : 0);
        float x = a.X + ChaseGap + size.X <= right ? a.X + ChaseGap : a.X - ChaseGap - size.X;
        _battleCard.Position = new Vector2(Mathf.Clamp(x, 8, Math.Max(8, right - size.X)), Mathf.Clamp(a.Y - size.Y / 2, TopClear + 8, Math.Max(TopClear + 8, _mapHolder.Size.Y - 8 - size.Y))).Round();
    }

    /// <summary>The clock waits for the answer: Space shows the card once more.</summary>
    bool BattleHoldsClock()
    {
        if (_battle == null) return false;
        FrameBattle(); PlaceBattle(); Toast($"A battle at {_battle.Force.System}: fight it, or let your Admiral do it?", MsgKind.Info); return true;
    }

    // ---- played by the tests
    internal string PlayBattleText() => _battleCard is { Visible: true } ? LabelsIn(_battleCard) : null;
    /// <summary>The next frames, until the Admiral is done.</summary>
    internal void PlayAdmiral() { _admiral?.Wait(); TickBattle(); }
}
