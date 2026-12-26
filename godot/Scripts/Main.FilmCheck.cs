using System;
using System.Linq;
using Praedra.Core.Battle;
using Praedra.Core.Setup;
using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer;

public partial class Main
{
    /// <summary>For the check of "Watch it again" (SpaceDoorCheck, only=film:campaign): a campaign whose day has just stopped before one small battle.</summary>
    internal GameScreen FilmCampaign()
    {
        StartGame(GameSession.New(GameBoot.LoadData(), Side.Hand, Preset.Medium, BattleRuleset.Space, 7)); Gs.S.OpponentIdle = true; UiSettings.AskBattles = BattleAsk.Always;
        string at = Gs.G.Systems.Select(x => x.Name).Where(n => Gs.S.OwnerOf(n) == Side.Hand && n != Gs.S.MyHqSystem && n != GameBoot.HandCapital && Gs.S.LeadersAt(n).Count == 0 && !Gs.S.Game.State.Fleets.Values.Any(f => f.At == n)).Order(StringComparer.Ordinal).First();
        Gs.S.Host.Fleets.AddFleet(Side.Hand, "Watch", ["Mandate", "Writ"], at); Gs.S.Host.Fleets.AddFleet(Side.Collective, "Raid", ["Rake", "Wasp"], at); Gs.PlayDay(); return Gs;
    }
}
