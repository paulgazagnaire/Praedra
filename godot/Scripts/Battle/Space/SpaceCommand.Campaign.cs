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
    /// <summary>What he knows of the enemy he comes to; null: he sees who comes. For the page while the battle is made ready.</summary>
    public Rules.SpaceFleet Scouted;
    /// <summary>How many battles left the old wrecks that lie there: for the line that says so.</summary>
    public int OldBattles = 1;
    /// <summary>The file it is written into as it goes, null: one with the others; and the record of the same battle when he left it in the middle: it goes on from there. rule: 78-the-campaign-fights 4</summary>
    public string Written; public Rules.SpaceRecord Resumes;
    /// <summary>Who met in the campaign, and where; null: a battle of the test mode.</summary>
    Rules.SpaceScene Arena => Campaign?.Scene ?? _arena ?? _from?.Arena; Rules.SpaceScene _arena; // the last one: a battle that is watched from its report
    /// <summary>Which way he looks at first: from behind his own ships. They stand at the near edge, but not where nobody asked him and his Admiral fought from the far one.</summary>
    float Faces => SpaceLog.Lies + (_arena is { } s && s.FirstSide != Side && !Chased ? 180 : 0);
    /// <summary>To the main menu, in the middle of it: the battle waits there where it is.</summary>
    public event Action Menu;
    /// <summary>It is over, and he goes back to the map: what the day takes from it, and whether he led it to its end.</summary>
    public event Action<Rules.CampaignOutcome, bool> Settled;

    /// <summary>The page before it, as if he had put this battle together himself: the place, both fleets, who came to whom.</summary>
    public static SpaceChoice Page(Rules.CampaignFight fight, int side, Rules.AdmiralGrade grade, (string Hand, string Collective) led) => Page(fight.Scene, fight.Force.System, fight.Data, side, grade, false) with { Admirals = led };
    static SpaceChoice Page(Rules.SpaceScene scene, string system, Rules.SpaceData data, int side, Rules.AdmiralGrade grade, bool watch) => new()
    {
        Place = scene.Name, Over = system, Side = side, Grade = grade, Watch = watch, Fleets = [scene.Fleet(0, data), scene.Fleet(1, data)],
        Comes = scene.Attacker < 0 ? SpaceChoice.Role.Both : scene.Attacker == side ? SpaceChoice.Role.Attack : SpaceChoice.Role.Defend, Admirals = ("", ""),
    };
    /// <summary>A battle that is over, from its report: the same film as "Watch it again" on a card (SpaceCommand.Again.cs), only that nothing stands behind it, so it ends on a card of its own. rule: 78-the-campaign-fights 2</summary>
    public static SpaceCommand Watch(Rules.SpaceRecord of, string system, Rules.SpaceData data, int side)
    {
        var scene = of.Begin(SpaceRecords.Design, data).Scene; return new SpaceCommand { Setup = "watch " + system, Filmed = of, FoughtWith = data, _arena = scene, Choice = Page(scene, system, data, side, Rules.AdmiralGrade.Normal, true), Opens = false, StopsAtContact = false };
    }

    static int _ahead; static readonly object OneAhead = new();
    /// <summary>
    /// The place of this battle begins to build itself while the card on the map is still open: whoever presses "Fight" waits only for what is left of it, for the work is kept as that of the last battle is (SpaceScene).
    /// The next card, none (null) or a battle that begins calls off what has not begun. rule: 78-the-campaign-fights 6
    /// </summary>
    public static async void Ahead(Node map, Rules.CampaignFight fight, int side)
    {
        int mine = ++_ahead; if (fight == null || DisplayServer.GetName() == "headless") return; string design = SpaceRecords.Design;
        foreach (var (name, without) in SpaceScene.Shaders.Take(2)) { await map.ToSignal(map.GetTree(), SceneTree.SignalName.ProcessFrame); if (mine != _ahead) return; SpaceLook.Shader(name, without); } // what the other thread needs of the graphics chip, one a picture
        _ = Task.Run(() =>
        {
            try { lock (OneAhead) { if (mine != System.Threading.Volatile.Read(ref _ahead)) return; var log = SpaceLog.Start(fight.Scene, fight.Data, fight.Battle().View(side), SpaceScreen.Load(design), side); log.Home = fight.Force.System; SpaceScene.BakeAway(log).Wait(); } }
            catch (Exception e) { GD.PushError($"The place of the battle, ahead of it: {e}"); } // the battle builds it itself, and says it when that fails
        });
    }

    Task<Rules.CampaignOutcome> _settles; bool _led;
    /// <summary>Back to the map. A battle that is not over is fought to its end by his Admiral, from this moment on; that takes a few seconds, and the picture stands still meanwhile.</summary>
    void Settle()
    {
        if (_settles != null) return; _led = Over; _host.Paused = true; int side = Side; var fight = Campaign; var host = _host; var grade = Choice.Grade;
        _settles = Task.Run(() => { var b = host.Stop(); if (b.Result == null) { fight.Finish(b, grade); if (Written != null) SpaceRecords.Write(b, null, Written); } return fight.Outcome(b); });
        if (!Over) AddChild(SpaceHelp.Middle(SpaceHelp.Square("Your Admiral fights on.", () => { }), () => Tall));
    }
    /// <summary>In every picture: is it settled?</summary>
    void SettleUp() { if (_settles is not { IsCompleted: true } done) return; _settles = null; if (done.IsFaulted) { Fail("The battle could not be brought to its end", done.Exception?.InnerException); return; } Settled?.Invoke(done.Result, _led); }
}
