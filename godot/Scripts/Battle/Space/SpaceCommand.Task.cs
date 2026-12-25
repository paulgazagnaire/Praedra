using System;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>A fight with a task: what it is about stands in the corner at the start, how long it still takes under the clock, and what became of it on the card. rule: m7-space-battle §31.7</summary>
public sealed partial class SpaceCommand
{
    Rules.SpaceTask Duty => _view.Scene.Task; bool MyConvoy => Duty.Side == Side;
    static string Clocked(float seconds) { int s = (int)MathF.Ceiling(seconds); return $"{s / 60}:{s % 60:00}"; }

    /// <summary>"Keep the Bond and the Bond II alive until they can jump."</summary>
    string TaskAim()
    {
        string all = Listed(Duty.Ships), them = char.ToLowerInvariant(all[0]) + all[1..], they = Duty.Ships.Length == 1 ? "it" : "they"; if (Watching) return $"{all}: one Admiral guards {(they == "it" ? "it" : "them")}, one hunts.";
        return MyConvoy ? $"Keep {them} alive until {they} can jump." : $"Stop {them} before {they} {(they == "it" ? "jumps" : "jump")}.";
    }

    /// <summary>What stands under the clock: when the convoy can jump, and then that it can. Empty when there is nothing to say any more.</summary>
    public string TaskSays
    {
        get
        {
            if (Duty == null || Over) return ""; float left = Duty.Ready * SpaceLog.Tenth - _clock; string whose = MyConvoy || Watching ? "The" : "Their"; if (left > 0) return $"{whose} convoy can jump in {Clocked(left)}";
            if (!MyConvoy || Watching) return left > -6 ? $"{whose} convoy can jump now" : ""; return Duty.Ships.Any(i => _view.Ship(i) != null && !Retreats(i)) ? "The convoy can jump now: send it off" : "";
        }
    }
    float WriteTask(SpacePane p, float mid, float y) { string says = TaskSays; if (says == "") return 0; bool ready = Duty.Ready * SpaceLog.Tenth <= _clock; p.Words(mid, y, says, !ready ? Bright : MyConvoy || Watching ? Amber : Ui.Enemy, middle: true); return 20; }

    /// <summary>The title of a battle that ended with its task, and who of the convoy got away and who did not.</summary>
    (string Title, Color Ink, string Why) TaskEnds(Rules.SpaceResult r)
    {
        var dead = Duty.Ships.Where(i => _log.Deaths.Any(d => d.Ship == i)).ToArray(); var away = Duty.Ships.Except(dead).ToArray(); bool through = r.Winner == Duty.Side, all = dead.Length == 0; string part = all ? "The convoy" : "Part of the convoy";
        string why = $"{(away.Length == 0 ? "" : $"{Listed(away)} got away. ")}{(all ? "" : $"{Listed(dead)} {(dead.Length == 1 ? "is" : "are")} {(MyConvoy && !Watching ? "lost" : "destroyed")}.")}".Trim();
        if (Watching) return (through ? $"{part} got through" : "The convoy was stopped", r.Winner == 0 ? Ui.You : Orange, why); if (MyConvoy) return through ? ($"{part} got through", Ui.You, why) : ("The convoy is lost", Orange, why); return through ? ($"{part} got away", Orange, why) : ("You stopped the convoy", Ui.You, why);
    }
    /// <summary>The enemy was beaten before the convoy could jump: that is what the player was here for.</summary>
    string TaskTitle(Rules.SpaceResult r, string title) => Duty == null || Watching || !MyConvoy || r.Winner != Side ? title : Duty.Ships.All(i => _log.Deaths.All(d => d.Ship != i)) ? "The convoy is safe" : "Part of the convoy is safe";
    /// <summary>The second in which the first shot was fired: from then on somebody held them.</summary>
    float FirstShot => _log.Shots.Count == 0 ? 0 : _log.Shots.Min(s => s.Fired);
}
