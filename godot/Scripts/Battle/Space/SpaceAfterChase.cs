using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The end of the battle and what comes after it (78-before-and-after-the-battle, D): the card, the chase after those who ran, and in the chase the clock of their hot drives. rule: m7-pursuit §C
public partial class SpaceCommand
{
    /// <summary>This battle is the chase after another one: its fleets, its place and its dice come from there. rule: m7-pursuit §C1</summary>
    public Rules.SpaceChase Chase;
    /// <summary>The player goes after them; he wants to put another battle together.</summary>
    public event Action<Rules.SpaceChase> Pursues; public event Action New;

    /// <summary>The enemy's head: his grade from the page; a hunted fleet leaves as soon as its drives are cold. rule: m7-pursuit §C4</summary>
    Rules.ISpaceCommander Leads(Rules.SpaceScene scene) { var head = Against ?? Choice?.Enemy(scene, Seed) ?? Rules.SpaceFight.Enemy(scene, 1 - Side, Rules.AdmiralGrade.Normal, Seed); return Chase == null ? head : new Rules.HuntedEnemy(1 - Side, head); }

    // ---------------------------------------------------------------- the card

    SpaceAfter _card; /// <summary>The upper edge of the card, also before it can be seen.</summary>
    float CardFrom => _card.Top; public SpaceAfter Card => _card;

    /// <summary>The card, laid out but not shown. The field stays behind it and goes on.</summary>
    void Lay()
    {
        var r = _view.Result; bool won = r.Winner == Side; _page?.QueueFree(); _page = null; var ended = _host.Ended; var (title, ink, left) = Ends(r);
        string why = left ?? r.Reason switch { Rules.SpaceEndReason.Cap => "The time is up.", Rules.SpaceEndReason.Losses => r.Winner < 0 ? "Nobody could hurt the other any more." : won ? "Nobody could hurt the other any more. You lost less." : "Nobody could hurt the other any more. You lost more.", Rules.SpaceEndReason.Helpless => GotAway(!won), Rules.SpaceEndReason.Left => "Everybody has left the field.", _ => won ? "No enemy ship is left." : r.Winner < 0 ? "No ship is left." : "None of your ships is left." };
        string took = $"It took {Long(r.Tick * SpaceLog.Tenth)}.", more = WhatDecided(r) ?? ""; if (Chase != null && r.Winner == Chase.Hunter)
        {
            // the chase and the battle before it are one story. rule: m7-pursuit §C5
            int hunted = ended.Ships.Count(s => s.Side != Side), caught = ended.Ships.Count(s => s.Side != Side && s.Fate == Rules.ShipFate.Destroyed); title = caught == hunted ? "You hunted them down" : caught > 0 ? $"You caught {Said(caught)} of {Said(hunted)}" : "They got away"; ink = caught > 0 ? Ui.You : Look.Text; more = $"{Chase.End(ended).Words()}.";
        }
        bool can = !Watching && Rules.SpaceChase.Can(ended, Side); int fled = Rules.SpaceChase.Hunted(ended, Side).Count(), ran = can ? fled : 0; string hot = Long(ended.Data.Params.HotDriveTicks * SpaceLog.Tenth).Replace(" 0 s", "");
        _card = new SpaceAfter { Title = title, Ink = ink, Why = $"{why} {took}", More = more, Lesson = Chase == null && more != "", Side = Side, Sides = Watching ? ("The Hand", "The Collective") : ("You", "Enemy"), Visible = false, Account = Chase == null ? new SpaceAccount(ended, Side, began: FirstShot) : new SpaceAccount(Chase.First, Side, Chase, ended), Runs = !can ? "" : $"{Capital(Said(ran))} ran. {(ran == 1 ? "Its" : "Their")} jump drives stay hot for {hot}: until then {(ran == 1 ? "it" : "they")} cannot run again.", Slow = can ? Slow(ended, ran) : Watching ? "" : WhyNot(ended, Capital(Said(fled)), fled == 1 ? "it" : "them") };
        _card.Does += what => { switch (what) { case "pursue": Pursue(); break; case "again": Again?.Invoke(); break; case "another": Another?.Invoke(); break; case "new": New?.Invoke(); break; case "leave": Leave?.Invoke(); break; } }; AddChild(_card);
        static string Said(int n) => n is > 0 and <= 8 ? new[] { "one", "two", "three", "four", "five", "six", "seven", "eight" }[n - 1] : n.ToString();
    }

    /// <summary>Somebody ran and there is no chase: without this line the player looks for the button. rule: m7-pursuit §C1</summary>
    string WhyNot(Rules.SpaceBattle ended, string ran, string them) => Rules.SpaceChase.WhyNot(ended, Side) is not { } stay ? "" : stay.Count == 0 ? $"{ran} ran, but nothing you have left can hurt {them}."
        : stay.Count == 1 ? $"{ran} ran. Your {stay[0].Class.Name} could go after {them}, but it cannot jump any more." : $"{ran} ran. Those of your ships that could hurt {them} cannot jump any more.";

    /// <summary>What the player has to know before he goes after somebody he cannot catch: a hunt nobody can win is three minutes of nothing.</summary>
    string Slow(Rules.SpaceBattle ended, int ran)
    {
        if (Rules.SpaceChase.TooSlow(ended, Side) is not { } slow) return ""; string them = ran == 1 ? "it" : "them";
        return $"Your {(slow.Count == 1 ? $"{slow[0].Class.Name} is" : "ships are")} too slow to reach {them} in that time. You catch {them} only if {(ran == 1 ? "it comes" : "they come")} to you.";
    }

    /// <summary>After them: to the place where they fled, with what is left. rule: m7-pursuit §C3</summary>
    void Pursue()
    {
        var ended = _host.Ended; if (ended == null || !Rules.SpaceChase.Can(ended, Side)) return; string design = System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data", "design"); ulong number = Seed % 999_999 + 1;
        Pursues?.Invoke(Rules.SpaceChase.Start(ended, Side, Rules.SpaceChase.Refuge(Rules.SpaceGround.All(design), ended, number), number));
    }

    // ---------------------------------------------------------------- the clock of the hot drives

    const float Soon = 60; // seconds: from here on it is amber
    /// <summary>What stands under the battle's clock in a chase: how long they still cannot jump. Empty in any other battle. rule: m7-pursuit §C4</summary>
    public string HotSays { get { if (Chase == null || Over) return ""; float left = HotLeft; return left > 0 ? $"Their drives are still hot: {(int)MathF.Ceiling(left) / 60}:{(int)MathF.Ceiling(left) % 60:00}" : left > -6 ? "Their drives are cold" : ""; } }
    float HotLeft => _view.Scene.HotUntil(1 - Side, _view.Data.Params) * SpaceLog.Tenth - _clock;
    /// <summary>Written under the clock of the battle; returns how much room it took.</summary>
    float WriteHot(SpacePane p, float mid, float y) { string says = HotSays; if (says == "") return WriteTask(p, mid, y); p.Words(mid, y, says, HotLeft > Soon ? Bright : HotLeft > 0 ? Amber : Ui.Enemy, middle: true); return 20; }

    /// <summary>For the checks, with ByHand: the battle goes on without pictures until this moment.</summary>
    public void Hurry(float until) { if (_clock >= until) return; float end = Math.Min(until, _clock + 20); while (_view.Tick * SpaceLog.Tenth < end && _view.Result == null) { Script(); _host.Work(true); Take(); } _clock = _s.Now = Math.Max(_clock, _view.Tick * SpaceLog.Tenth); }
}
