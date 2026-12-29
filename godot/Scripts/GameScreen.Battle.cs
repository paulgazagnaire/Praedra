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

    PanelContainer _battleCard; CampaignFight _battle; CampaignBrief _brief; readonly List<int> _order = new(); /* his ships that wait, the next one first, as he has put them */ List<CampaignFight> _battlesLeft = new(); bool _ranBefore;
    (int Count, int Battles) _wrecks; Texture2D _wreckSign; // the old ones that lie where this battle is fought
    (SpaceRecord Of, bool Ours)? _left; Task<CampaignOutcome> _admiral; string _admiralDoes = "", _before = "", _kept = "";
    /// <summary>The day waits for an answer.</summary>
    internal bool BattleOpen => _battle != null;
    /// <summary>The world of the battle that he is asked about now, one of perhaps several of this day.</summary>
    internal string BattleAt => _battle?.Force.System;

    /// <summary>The day has stopped before its battles: the first card.</summary>
    void AskBattles()
    {
        _ranBefore = _playing; _before = ""; _battlesLeft = S.Battles.ToList(); Autosave(); /* the morning: whoever stops now finds this card again */ Pause(_battlesLeft.Count == 0 ? null : "Paused: a battle"); NextBattle();
    }

    void NextBattle()
    {
        _battle = _battlesLeft.FirstOrDefault(); _admiral = null; _admiralDoes = ""; Foretell(null); Battle.Space.SpaceCommand.Ahead(this, _battle, (int)Me);
        ShowHover(null); HideLaneHover();
        if (_battle != null) { _left = Battle.Space.SpaceRecords.Left(S.RecordOf(_battle), _battle.Data); _wrecks = S.WrecksOf(_battle); _brief = S.BriefOf(_battle); _order.Clear(); _order.AddRange(_brief.Waiting.Select(u => u.ObjectId)); if (_left == null) Foretell(_brief); FrameBattle(); BuildBattle(); return; }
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
        var force = _battle.Force; var brief = _brief;
        var v = Ui.VBox(10); v.CustomMinimumSize = new Vector2(ChaseWidth - 32, 0); _battleCard.AddChild(v);
        if (_before != "") v.AddChild(ChaseText(_before, Look.Muted));
        v.AddChild(Look.Words(_left == null ? $"Battle at {force.System}" : $"The battle at {force.System} goes on", 24, Look.Text));
        if (_left is { } left) v.AddChild(ChaseText(left.Ours ? $"You left it after {left.Of.Ticks / 600}:{left.Of.Ticks / 10 % 60:00}." : "This battle was fought with an older version. Your Admiral finishes it.", Look.Text));
        else
        {
            if (AtStake(force) is { } most) v.AddChild(ChaseText(most, Ui.Warn));
            Side1(false, brief.Theirs); Side1(true, brief.Own); if (brief.Waiting.Count > 0) v.AddChild(Waiting());
            v.AddChild(ChaseText(Odds(brief), Look.Text)); _likely = null; if (ByHunt(brief)) v.AddChild(_likely = ChaseText("", Look.Text));
            if (Snare(brief) is { } snare) v.AddChild(ChaseText($"Their {snare} lets no ship jump away until it is destroyed.", Ui.Warn));
            if (_wrecks.Count > 0)
            {
                var row = Ui.HBox(10); row.AddChild(new TextureRect { Texture = _wreckSign ??= Battle.Space.SpaceChart.Sign().Texture(), StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = MouseFilterEnum.Ignore });
                row.AddChild(Look.Words(Battle.Space.SpaceChart.Lying(_wrecks.Count, _wrecks.Battles), 16, Look.Text)); v.AddChild(row);
            }
            var (words, warns) = Led(force.Leadership[(int)Me], brief.EnemyHasAdmiral is null ? null : force.Leadership[(int)S.Enemy], _battle.Data.Params.AdmiralStep); if (words != "") v.AddChild(ChaseText(words, warns ? Ui.Warn : Look.Muted));
        }
        void Side1(bool mine, IReadOnlyList<BattleUnit> ships)
        {
            var aboard = ships.Select(u => u.ObjectId).ToHashSet(); int wings = mine ? force.Units.Count(u => u.Side == Me && !u.IsCapital) : brief.Blind ? 0 : force.Units.Count(u => u.Side == S.Enemy && !u.IsCapital && (u.Carrier == 0 || aboard.Contains(u.Carrier)));
            string seen = !mine && brief.SeenDay is { } then ? $", seen day {then}" : ""; int all = ships.Count + (mine ? brief.Waiting.Count : 0);
            v.AddChild(Look.Words(ships.Count == 0 && !mine ? "Enemy: unknown" : $"{(mine ? "You" : "Enemy")}: {Ui.Count(all, "ship", "ships")}{(wings > 0 ? $", {Ui.Count(wings, "squadron", "squadrons")}" : "")}{seen}", 16, mine ? Ui.You : Ui.Enemy)); if (ships.Count == 0) return;
            var tiles = Tiles(); foreach (var u in ships) tiles.AddChild(ShipTile(u.Class.Name, u.Side == Praedra.Core.Clock.Side.Hand, mine ? Ui.You : Ui.Enemy, (float)(u.Hull / u.HullMax))); v.AddChild(tiles);
        }
        var buttons = Ui.HBox(8); bool busy = _admiral != null;
        void Key(string words, Action act, string tip, bool first = false, bool says = false)
        {
            var b = FleetAction(words, words, act, tip, disabled: busy); if (first) b.AddThemeStyleboxOverride("normal", ButtonBox(Look.Text)); // the brighter line: Enter presses it
            b.SizeFlagsHorizontal = SizeFlags.ExpandFill; if (b.GetChild(0).GetChild(0) is BoxContainer inner) { inner.Alignment = BoxContainer.AlignmentMode.Center; if (says) Forecast(b, inner); } buttons.AddChild(b);
        }
        if (_left == null) Key("Fight", FightBattle, "You lead your ships yourself (Enter).", true); else if (_left.Value.Ours) Key("Go on", FightBattle, "You lead your ships on from where you left them (Enter).", true);
        Key("Your Admiral", () => LetAdmiral(false), "Your Admiral fights it, and you read what came of it.", says: _foretold != null && !ByHunt(brief) && !busy);
        if (_left == null && !force.Trapped[(int)Me]) Key("Leave", () => LetAdmiral(true), Snare(brief) is { } keeper ? $"Your ships run, but none can jump away until their {keeper} is destroyed. The enemy shoots until then." : "Your ships jump away as soon as they can. The enemy shoots until then.");
        v.AddChild(buttons);
        if (busy) v.AddChild(ChaseText(_admiralDoes, Look.Muted)); else if (_battlesLeft.Count > 1) v.AddChild(ChaseText($"{_battlesLeft.Count - 1} more today.", Look.Muted));
        _battleCard.Visible = true; Foretold1(); _battleCard.ResetSize(); PlaceBattle();
    }

    /// <summary>Why this one counts, the weightiest reason only; null: a battle like others.</summary>
    string AtStake(CampaignForce force)
    {
        if (force.System == S.MyHqSystem) return Me == Praedra.Core.Clock.Side.Hand ? "Your capital." : "The Hearth is here.";
        if (S.Home(force.System)) return "Your capital.";
        if (force.Hunted >= 0) return force.Hunted == (int)Me ? "They came after you, and your jump drives are still hot." : "They fled here. Their jump drives are still hot.";
        if (force.Units.Any(u => u.Side == Me && u.IsCapital && !_battle.Data.Has(u.Class.Name))) return "Your harvester is here. It is lost when its guard is.";
        return S.LeadersAt(force.System) is { Count: > 0 } led ? $"{S.CharName(led[0].Id)} is here." : null;
    }

    /// <summary>The strength of both sides in words, as far as he knows it: what the ships are worth, as hurt as they are. Who has nothing to hurt the other with comes out right beside them and can only run. rule: 78-the-campaign-fights 6, m7-campaign-battles §Alone among enemies</summary>
    string Odds(CampaignBrief b)
    {
        int mine = b.Own.Count + b.Waiting.Count; if (b.Theirs.Count == 0) return "You have not seen who is here.";
        if (b.Runs == (int)Me) return mine == 1 ? "Your ship has nothing to hurt them with. It comes out right beside them and can only run." : "Your ships have nothing to hurt them with. They come out right beside them and can only run.";
        if (b.Runs >= 0) return b.Theirs.Count == 1 ? "It has nothing to hurt you with, comes out right beside you and can only run." : "They have nothing to hurt you with, come out right beside you and can only run.";
        long Worth(IEnumerable<BattleUnit> ships) => ships.Sum(u => CampaignFight.Worth(u, _battle.Data)); double r = Worth(b.Own.Concat(b.Waiting)) / (double)Math.Max(1, Worth(b.Theirs));
        string holds = b.Holder is not { } h ? "" : _battle.Data[h.Class.Name].HasField || b.Theirs.Count == 1 ? $" Your {h.Class.Name} can hold {(b.Theirs.Count == 1 ? "it" : "them")}." : $" Your {h.Class.Name} can hold one of them.";
        if (b.TheyRun) return (b.Theirs.Count == 1 ? $"It is {(r >= 2.5 ? "far " : "")}weaker. It will probably run." : $"They are {(r >= 2.5 ? "far " : "")}weaker. They will probably run.") + holds; // a guess: no number, no promise. rule: m7-campaign-battles §Who runs
        return r >= 2.5 ? "You are far stronger." : r >= 1.25 ? "You are stronger." : r > 0.8 ? "An even fight." : r > 0.4 ? "They are stronger." : "They are far stronger.";
    }

    /// <summary>The enemy ship whose field lets nobody jump away, if he knows of one. rule: m7-space-battle §21</summary>
    string Snare(CampaignBrief b) => b.Theirs.FirstOrDefault(u => _battle.Data[u.Class.Name].HasField)?.Class.Name;

    /// <summary>Who has an Admiral, and what that does to the guns; -1 = none, null = nobody has seen. Nobody has one: nothing to say. rule: m7-space-battle §28.1</summary>
    static (string Words, bool Warns) Led(int ours, int? known, int step)
    {
        int us = ours / step; if (known is not { } theirs) return (ours < 0 ? "You have no Admiral aboard." : $"You have an Admiral aboard{(us > 0 ? $": your guns hit {us}% harder" : "")}.", false); int them = theirs / step;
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
        Foretell(null); FightRequested(_left is { } left ? fight.AsBegun((int)Me, left.Of) : fight.SeenBy((int)Me, _order), _left?.Of, (outcome, seen) => Answered(fight, outcome, seen));
    }

    /// <summary>The computer leads his ships too, on a thread of its own: a whole battle takes a few seconds.</summary>
    void LetAdmiral(bool leaves)
    {
        if (_battle is not { } fight || _admiral != null) return;
        var grade = S.Host.Battles.Params.SpaceGrade; int side = (int)Me; _admiralDoes = leaves ? "Your ships are leaving." : "Your Admiral fights."; _kept = "";
        Foretell(null); var left = _left is { Ours: true } l ? l.Of : null; var order = _order.ToList(); string file = S.RecordOf(fight); _admiral = Task.Run(() =>
        {
            var his = left == null ? fight.SeenBy(side, order) : fight.AsBegun(side, left); /* as he begins it himself: his ships are the first, and those that wait come as he has said */ var b = left == null ? his.Fight(grade, leaves ? side : -1) : his.Finish(left.Again(Battle.Space.SpaceRecords.Design, his.Data), grade);
            // he told them to leave, and they are lost: the report says why
            if (leaves && b.Ships.Any(s => s.Side == side && s.Fate == ShipFate.Destroyed) && b.Ships.FirstOrDefault(s => s.Side != side && s.Class.HasField) is { } snare) _kept = $"Your ships tried to leave. Their {snare.Class.Name} let none of them jump away while it lived.";
            Battle.Space.SpaceRecords.Write(b, null, file); return his.Outcome(b);
        });
        BuildBattle();
    }

    void Answered(CampaignFight fight, CampaignOutcome outcome, bool seen)
    {
        _before = Came(fight, outcome); _battlesLeft.Remove(fight); S.Decided(fight, outcome, seen, _battlesLeft.Count > 0, _kept); _kept = ""; if (_battlesLeft.Count > 0) Autosave(); _view.NamedSystem = -1; NextBattle();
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
        Foretold1(); PlaceBattle();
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
