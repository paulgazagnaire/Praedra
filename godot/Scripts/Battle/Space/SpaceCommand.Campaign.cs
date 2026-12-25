using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// A battle of the campaign (78-the-campaign-fights, part F): its ships, its place and its dice come from the day that waits, and what became of them goes back to it. rule: m7-campaign-battles
public partial class SpaceCommand
{
    /// <summary>The battle of the day that waits; null: a battle of the test mode.</summary>
    public Rules.CampaignFight Campaign;
    /// <summary>It is over, and he goes back to the map: what the day takes from it.</summary>
    public event Action<Rules.CampaignOutcome> Settled;

    /// <summary>The page before it, as if he had put this battle together himself: the place, both fleets, who came to whom.</summary>
    public static SpaceChoice Page(Rules.CampaignFight fight, int side, Rules.AdmiralGrade grade) => new()
    {
        Place = fight.Scene.Name, Over = fight.Force.System, Side = side, Grade = grade, Fleets = [fight.Scene.Fleet(0, fight.Data), fight.Scene.Fleet(1, fight.Data)],
        Comes = fight.Force.Defender < 0 ? SpaceChoice.Role.Both : fight.Force.Defender == side ? SpaceChoice.Role.Defend : SpaceChoice.Role.Attack, Admirals = ("", ""),
    };

    Task<Rules.CampaignOutcome> _settles;
    /// <summary>Back to the map. A battle that is not over is fought to its end by his Admiral, from this moment on; that takes a few seconds, and the picture stands still meanwhile.</summary>
    void Settle()
    {
        if (_settles != null) return; _host.Paused = true; int side = Side; var fight = Campaign; var host = _host; var grade = Choice.Grade;
        _settles = Task.Run(() => { var b = host.Stop(); return fight.Outcome(b.Result != null ? b : fight.Finish(b, grade)); });
        if (!Over) AddChild(SpaceHelp.Middle(SpaceHelp.Square("Your Admiral fights on.", () => { }), () => Tall));
    }
    /// <summary>In every picture: is it settled?</summary>
    void SettleUp() { if (_settles is not { IsCompleted: true } done) return; _settles = null; if (done.IsFaulted) { Fail("The battle could not be brought to its end", done.Exception?.InnerException); return; } Settled?.Invoke(done.Result); }
}
