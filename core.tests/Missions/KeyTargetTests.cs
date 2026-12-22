using Praedra.Core.Characters;
using Praedra.Core.Clock;
using Praedra.Core.Economy;
using Praedra.Core.Fog;
using Praedra.Core.Missions;
using Praedra.Core.Setup;
using Praedra.Core.Victory;
using static Praedra.Core.Tests.Missions.MissionWorld;

namespace Praedra.Core.Tests.Missions;

// m5-missions §6a (key targets of Assassination, and Abduction of the four key characters), tests KT1 to KT14.
public class KeyTargetTests
{
    private const string Protected = MissionReject.TargetProtected;

    // Ravilla qualified for a kill or kidnap: combat 100 and espionage 60. Nobody or Mon stands at T (Collective), HQ placed at T when asked.
    private static MissionWorld Assassin(int target, int ravillaCombat = 100, int ravillaEsp = 60, int regiments = -1, bool hq = false)
    {
        var w = new MissionWorld(characters: Praedra.Core.Tests.Characters.CharWorld.ClassicTalent()); // the Classic Talent (100 / 100 / 50): m5-characters-and-talent §Talent CH37
        w.Hold(T, Side.Collective, 30); // N = ceil(30 / 10) = 3 regiments
        for (int i = 0; i < Math.Max(regiments, 0); i++) w.Unit(Side.Collective, RebArmy, T);
        w.Agent(Ravilla, T, esp: ravillaEsp, com: ravillaCombat);
        w.Agent(target, T);
        if (hq) w.Host.Fog.PlaceHq(T);
        return w;
    }

    private static string? StartReason(MissionWorld w, MissionKind kind, int agent, int target, Side side = Side.Hand)
    {
        long s = w.Start(side, kind, new[] { agent }, null, targetChar: target);
        w.Game.Step();
        return w.Reason(s);
    }

    private static void RideFleet(MissionWorld w, int character, Side side)
    {
        int f = w.Host.Fleets.AddFleet(side, "Escort", new[] { "Mandate" }, T);
        w.Ch.Get(character)!.AttachedFleet = f;
    }

    // m5-missions KT1: the exposure gate refuses a key target riding a fleet (Assassination and Abduction)
    [Theory]
    [InlineData(Nobody)]
    [InlineData(MaeAbara)]
    public void KT1_GateRefusesAKeyTargetInAFleet(int target)
    {
        var w = Assassin(target);
        RideFleet(w, target, Side.Collective);
        Assert.Equal(Protected, StartReason(w, MissionKind.Assassination, Ravilla, target));
    }

    // m5-missions KT2: at the Hearth the gate refuses only while the Collective garrison covers the required N (3 here)
    [Fact]
    public void KT2_GateAtTheHqNeedsAFullGarrison()
    {
        var full = Assassin(Nobody, regiments: 3, hq: true);
        Assert.Equal(Protected, StartReason(full, MissionKind.Assassination, Ravilla, Nobody));
        var short2 = Assassin(Nobody, regiments: 2, hq: true);
        Assert.Null(StartReason(short2, MissionKind.Assassination, Ravilla, Nobody));
    }

    // m5-missions KT3: a fully garrisoned system that is not the HQ, and a free-standing target with no HQ there, are not protected
    [Fact]
    public void KT3_GateAllowsOtherwise()
    {
        var notHq = Assassin(Nobody, regiments: 5, hq: false);
        Assert.Null(StartReason(notHq, MissionKind.Assassination, Ravilla, Nobody));
        var hqElsewhere = Assassin(MaeAbara, regiments: 5, hq: false);
        hqElsewhere.Host.Fog.PlaceHq(H);
        hqElsewhere.Hold(H, Side.Collective, 100);
        Assert.Null(StartReason(hqElsewhere, MissionKind.Assassination, Ravilla, MaeAbara));
    }

    // m5-missions KT4: the gate is judged again at each iteration start: a garrison completed after the order ends the mission TargetInvalid, no roll
    [Fact]
    public void KT4_GateIsJudgedAtEachIteration()
    {
        var w = Assassin(Nobody, regiments: 2, hq: true);
        Assert.Null(StartReason(w, MissionKind.Assassination, Ravilla, Nobody));
        int id = w.LastMission;
        for (int i = 0; i < 4; i++) w.Unit(Side.Collective, RebArmy, T); // reinforcements (the short garrison started an uprising: N is doubled to 6)
        w.RunIteration(id);
        Assert.Empty(w.Events<MissionMemberRoll>());
        Assert.Equal(MissionOutcome.TargetInvalid, w.Events<MissionEnded>().Single().Outcome);
        Assert.False(w.Ch.IsDead(Nobody));
    }

    // m5-missions KT5: the cap applies: a perfect team (table 55) gets 4 percent against Nobody, 2 against Mae Abara (draws 3 / 4 and 1 / 2)
    [Theory]
    [InlineData(Nobody, 3, true, 4)]
    [InlineData(Nobody, 4, false, 4)]
    [InlineData(MaeAbara, 1, true, 2)]
    [InlineData(MaeAbara, 2, false, 2)]
    public void KT5_CapApplies(int target, int roll, bool success, int cap)
    {
        var w = Assassin(target);
        w.Stub!.Expect(0, 99, Bt(1, roll, 50)); // B2b: the betrayal draws come first
        Assert.Null(StartReason(w, MissionKind.Assassination, Ravilla, target));
        w.RunIteration(w.LastMission);
        var r = w.Events<MissionMemberRoll>().Single();
        Assert.Equal((cap, roll, success), (r.Chance, r.Roll, r.Success));
        Assert.Equal(success, w.Ch.IsDead(target));
    }

    // m5-missions KT6: one success roll per iteration even with three members; the best member's input is used
    [Fact]
    public void KT6_OneRollPerIterationWithThreeMembers()
    {
        var w = Assassin(Nobody);
        w.Agent(Varo, T, com: 20);
        w.Agent(EightyEight, T, com: 40, esp: 10);
        w.Stub!.Expect(0, 99, Bt(3, 50)); // B2b: the betrayal draws come first
        long s = w.Start(Side.Hand, MissionKind.Assassination, new[] { Ravilla, Varo, EightyEight }, null, targetChar: Nobody);
        w.Game.Step();
        Assert.Null(w.Reason(s));
        w.RunIteration(w.LastMission);
        var r = w.Events<MissionMemberRoll>().Single();
        Assert.Equal((Ravilla, 220), (r.Member, r.Input)); // B2e moved: Ravilla's effective combat 100 + 100 * 120 / 100
        Assert.Equal(4, w.Stub.Count(0, 99)); // three betrayal draws (B2b) and the one roll
    }

    // m5-missions KT7: a qualified team draws k: k < 3 kidnaps (Capture by the Hand, cause Kidnap), else kills (Dead although MajorsCanDie is off)
    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void KT7_KidnapVersusKill(int k, bool kidnap)
    {
        var w = Assassin(Nobody);
        Assert.False(w.Ch.Params.MajorsCanDie);
        w.Stub!.Expect(0, 99, Bt(1, 0, k)); // B2b: the betrayal draws come first
        Assert.Null(StartReason(w, MissionKind.Assassination, Ravilla, Nobody));
        w.RunIteration(w.LastMission);
        var nobody = w.Ch.Get(Nobody)!;
        if (kidnap)
        {
            Assert.Equal((CharacterStatus.Captured, Side.Hand), (nobody.Status, nobody.Captor!.Value));
            Assert.Equal(MissionModule.CauseKidnap, w.Events<CharacterCaptured>().Single().Cause);
            Assert.Empty(w.Events<CharacterKilled>());
        }
        else
        {
            Assert.Equal(CharacterStatus.Dead, nobody.Status);
            Assert.Equal(MissionModule.CauseAssassination, w.Events<CharacterKilled>().Single().Cause);
            Assert.Empty(w.Events<CharacterCaptured>());
        }
        Assert.Equal(3, w.Stub.Count(0, 99)); // betrayal (B2b), roll, k
    }

    // m5-missions KT8: no member with combat >= 60 and espionage >= 60 (the same character): the target is injured and no k is drawn
    [Theory]
    [InlineData(59, 100)]
    [InlineData(100, 59)]
    public void KT8_UnqualifiedTeamInjures(int combat, int esp)
    {
        var w = Assassin(Nobody, ravillaCombat: combat, ravillaEsp: esp);
        w.Ch.Get(Ravilla)!.TalentExperience = 0; // B2e: without his Talent so the skills given are the effective ones
        w.Stub!.Expect(0, 99, Bt(1, 0, 0)); // B2b: the betrayal draws come first
        Assert.Null(StartReason(w, MissionKind.Assassination, Ravilla, Nobody));
        w.RunIteration(w.LastMission);
        Assert.Single(w.Events<CharacterInjured>());
        // B2e moved: the injury is the Hurt roll on Nobody's own combat (0, so p = 100: the third draw 0 hits); betrayal (B2b), roll, Hurt; no k
        Assert.Equal(3, w.Stub.Count(0, 99));
        Assert.Empty(w.Events<CharacterKilled>());
    }

    // m5-missions MI97: an Assassination success whose injury's Hurt roll misses (the target's own combat 100, p = the floor) harms no one:
    // no CharacterInjured, no CharacterKilled, one AssassinationNoHarm naming the target for the team's side (QA-165); a hit raises none
    [Fact]
    public void MI97_AnAssassinationThatHarmsNoOneSaysSo()
    {
        var w = Assassin(Nobody, ravillaCombat: 59, ravillaEsp: 100);
        w.Ch.Get(Ravilla)!.TalentExperience = 0;
        w.Ch.Get(Nobody)!.Skills[(int)Skill.Combat] = 100; w.Ch.Get(Nobody)!.TalentExperience = 0;
        w.Stub!.Expect(0, 99, Bt(1, 0, 99)); // betrayal (B2b), the success roll, then the Hurt roll: 99 misses
        Assert.Null(StartReason(w, MissionKind.Assassination, Ravilla, Nobody));
        w.RunIteration(w.LastMission);
        Assert.Single(w.Events<MissionSucceeded>());
        Assert.Empty(w.Events<CharacterInjured>());
        Assert.Empty(w.Events<CharacterKilled>());
        var h = Assert.Single(w.Events<AssassinationNoHarm>());
        Assert.Equal((Side.Hand, T, Nobody), (h.Side, h.Target, h.Character));

        var hit = Assassin(Nobody, ravillaCombat: 59, ravillaEsp: 100);
        hit.Ch.Get(Ravilla)!.TalentExperience = 0;
        hit.Stub!.Expect(0, 99, Bt(1, 0, 0)); // KT8: Nobody's combat 0, the Hurt roll hits
        Assert.Null(StartReason(hit, MissionKind.Assassination, Ravilla, Nobody));
        hit.RunIteration(hit.LastMission);
        Assert.Single(hit.Events<CharacterInjured>());
        Assert.Empty(hit.Events<AssassinationNoHarm>());
    }

    // m5-missions KT9: two members, one holding combat and the other espionage, do not qualify (one character needs both)
    [Fact]
    public void KT9_QualificationIsOneCharacter()
    {
        var w = Assassin(Nobody, ravillaCombat: 100, ravillaEsp: 0);
        w.Agent(Varo, T, esp: 100, com: 1);
        w.Stub!.Expect(0, 99, Bt(2, 0)); // B2b: the betrayal draws come first
        long s = w.Start(Side.Hand, MissionKind.Assassination, new[] { Ravilla, Varo }, null, targetChar: Nobody);
        w.Game.Step();
        Assert.Null(w.Reason(s));
        w.RunIteration(w.LastMission);
        Assert.Single(w.Events<CharacterInjured>());
        Assert.Equal(4, w.Stub.Count(0, 99)); // two betrayal draws (B2b), roll, and (B2e moved) the Hurt roll of the injury
    }

    // m5-missions KT10: a key kill waives the Hand's Nobody term (KeyDeathFallback default WaiveCondition); the Hand wins when Mae Abara is
    // captured and the HQ is gone, and not before
    [Fact]
    public void KT10_KillOfNobodySatisfiesTheHandTermAndTheHandWins()
    {
        var w = Assassin(Nobody);
        w.Hold("X", Side.Collective, 80); // the Collective keeps a system, so "holds no system" does not end the game
        w.Hold(T, Side.Hand, 20);     // T fell: the HQ at rest on a system the Collective no longer holds
        w.Host.Fog.PlaceHq(T);
        w.Game.State.Scenario.Active = true;
        w.Stub!.Expect(0, 99, Bt(1, 0, 50)); // B2b: the betrayal draws come first
        // the team is Hand, Nobody is a Collective character on a system now held by the Hand: still a legal target (free, there, no fleet, HQ not Collective-held)
        Assert.Null(StartReason(w, MissionKind.Assassination, Ravilla, Nobody));
        w.Game.Step();
        Assert.True(w.Host.Victory.Rules.StandardVictory); // standard victory is the default
        Assert.Equal(KeyDeathFallback.WaiveCondition, w.Host.Victory.Rules.KeyDeathFallback);
        Assert.Null(w.Host.Victory.Winner); // Nobody's term waived, Mae Abara still free
        w.RunIteration(w.LastMission);
        Assert.True(w.Ch.IsDead(Nobody));
        Assert.Null(w.Host.Victory.Winner);
        w.Ch.Capture(null, w.Ch.Get(MaeAbara) ?? w.Agent(MaeAbara, T), Side.Hand, T, CharacterCause.Debug);
        w.Game.Step();
        Assert.Equal(Side.Hand, w.Host.Victory.Winner);
    }

    // m5-missions KT11: non-key targets are unchanged: one roll per member, the table value uncapped, Kill as before
    [Fact]
    public void KT11_NonKeyTargetsUnchanged()
    {
        var w = new MissionWorld();
        w.Agent(Ravilla, T, com: 100);
        w.Agent(Varo, T, com: 100);
        w.Agent(FortyOne, T);
        w.Stub!.Expect(0, 99, Bt(2, 54, 99)); // B2b: the betrayal draws come first
        long s = w.Start(Side.Hand, MissionKind.Assassination, new[] { Ravilla, Varo }, null, targetChar: FortyOne);
        w.Game.Step();
        Assert.Null(w.Reason(s));
        w.RunIteration(w.LastMission);
        var rolls = w.Events<MissionMemberRoll>();
        Assert.Equal(2, rolls.Count);
        Assert.All(rolls, r => Assert.Equal(55, r.Chance));
        Assert.True(w.Ch.IsDead(FortyOne));
    }

    // m5-missions KT12: Ravilla and The Chair cannot be assassinated: the Collective has no Assassination mission
    [Theory]
    [InlineData(Ravilla)]
    [InlineData(Chair)]
    public void KT12_CollectiveCannotAssassinateTheEmperorsSide(int target)
    {
        var w = new MissionWorld();
        w.Agent(Midwife, T, com: 100);
        w.Agent(target, T);
        Assert.Equal(MissionReject.WrongSide, StartReason(w, MissionKind.Assassination, Midwife, target, Side.Collective));
    }

    // m5-missions KT13: Abduction of the four: the cap applies (Ravilla 4, The Chair 2), a success is the normal capture (cause Abduction, no k draw)
    [Theory]
    [InlineData(Ravilla, 3, true)]
    [InlineData(Ravilla, 4, false)]
    [InlineData(Chair, 1, true)]
    [InlineData(Chair, 2, false)]
    public void KT13_AbductionOfTheFourIsCapped(int target, int roll, bool success)
    {
        var w = new MissionWorld();
        w.Hold(T, Side.Hand, 20);
        w.Agent(Midwife, T, com: 100);
        w.Agent(target, T);
        w.Stub!.Expect(0, 99, Bt(1, roll, 50)); // B2b: the betrayal draws come first (Midwife has no Talent: no sensing draw)
        Assert.Null(StartReason(w, MissionKind.Abduction, Midwife, target, Side.Collective));
        w.RunIteration(w.LastMission);
        var r = w.Events<MissionMemberRoll>().Single();
        Assert.Equal((target == Ravilla ? 4 : 2, success), (r.Chance, r.Success));
        Assert.Equal(success, w.Ch.IsCaptured(target));
        Assert.Equal(2, w.Stub.Count(0, 99)); // betrayal (B2b), roll
        if (success) Assert.Equal(MissionModule.CauseAbduction, w.Events<CharacterCaptured>().Single().Cause);
    }

    // m5-missions KT14: Abduction of the four: one roll per iteration with three members; Nobody and Mae Abara are gated too (Hand team, fleet)
    [Fact]
    public void KT14_AbductionOneRollAndGateInFleet()
    {
        var w = new MissionWorld();
        w.Hold(T, Side.Hand, 20);
        w.Agent(Midwife, H, com: 100); // B2d: the team flies in from H (a team leaving T would meet Ravilla's sensing at the leaving check too)
        w.Agent(Ledger, H, com: 50);
        w.Agent(FortyOne, H, com: 50);
        w.Agent(Ravilla, T);
        // B2e moved: Ledger and Forty-One are talented characters who are not aware, so their Talent is 0 and Ravilla senses nobody (was two sense rolls); three
        // betrayal draws, then the roll
        w.Stub!.Expect(0, 99, 99, 99, 99, 50);
        w.Start(Side.Collective, MissionKind.Abduction, new[] { Midwife, Ledger, FortyOne }, null, targetChar: Ravilla);
        w.Game.Step();
        w.RunIteration(w.LastMission);
        Assert.Single(w.Events<MissionMemberRoll>());
        Assert.Empty(w.Events<MissionTalentSenseRoll>());

        var g = Assassin(Nobody);
        RideFleet(g, Nobody, Side.Collective);
        Assert.Equal(Protected, StartReason(g, MissionKind.Abduction, Ravilla, Nobody));
        var f = new MissionWorld();
        f.Agent(Midwife, T, com: 100); f.Agent(Chair, T);
        RideFleet(f, Chair, Side.Hand);
        Assert.Equal(Protected, StartReason(f, MissionKind.Abduction, Midwife, Chair, Side.Collective));
    }

    // m5-missions KT15: a Hand key target at Charter is protected while the Hand's garrison there covers N, and not otherwise (real galaxy)
    [Fact]
    public void KT15_CharterIsTheHandsProtectedCapital()
    {
        var h = NewGame.Create(GameData.Default, new NewGameOptions { Seed = 1 });
        const string Cor = "Charter";
        h.Ch().Place(Chair, Cor);
        h.Ch().Place(Midwife, Cor);
        h.Economy.SetCollectiveSupport(Cor, 100); // Hand support 0: N is large
        foreach (var o in h.Economy.Objects.Where(o => o.Category == ObjectCategory.Regiment && o.System == Cor).ToList()) o.System = "The Shoal"; // clear the setup garrison
        var order = new StartMissionOrder(0, Side.Collective, MissionKind.Abduction, new List<int> { Midwife }, new List<int>(), new List<int>(), null, Chair, null, null);
        Assert.True(h.Support.Garrison10(Cor) < 10 * h.Support.RequiredGarrison(Cor), "setup leaves Charter short of N");
        Assert.Null(h.Missions.CheckStart(order).Reason);
        while (h.Support.Garrison10(Cor) < 10 * h.Support.RequiredGarrison(Cor)) h.Economy.AddObject(Side.Hand, "Tranches", Cor, true);
        Assert.Equal(Protected, h.Missions.CheckStart(order).Reason);
    }

    // m5-missions KT16: with KeyTargetRules off the key targets are ordinary targets (switch)
    [Fact]
    public void KT16_SwitchOffRestoresOrdinaryTargets()
    {
        var w = new MissionWorld(new MissionParams { KeyTargetRules = false });
        w.Hold(T, Side.Collective, 30);
        w.Agent(Ravilla, T, com: 100);
        w.Agent(Nobody, T);
        RideFleet(w, Nobody, Side.Collective);
        // a fleet rider is still a legal target in the old rules only if the ordinary checks pass; the gate must not be the reason
        Assert.NotEqual(Protected, StartReason(w, MissionKind.Assassination, Ravilla, Nobody));
    }

    // m5-missions §6a data: the file ships Nobody 4, Mae Abara 2, Ravilla 4, The Chair 2
    [Fact]
    public void KT17_ShippedCaps()
    {
        var k = GameData.Default.Missions.KeyTargets;
        Assert.Equal(new[] { (MaeAbara, 2), (Nobody, 4), (Chair, 2), (Ravilla, 4) }, k.OrderBy(x => x.Key).Select(x => (x.Key, x.Value)).ToArray());
    }

    // m5-missions KT18 (Decided Paul 2026-11-28, card "Kill, but hard"): Ledger and Midwife are key targets of Assassination only, at most 4%
    // a try. The exposure gate guards them against Assassination; their Abduction stays an ordinary one (not gated, no cap).
    [Fact]
    public void KT18_LedgerAndMidwifeAreKeysOfAssassinationOnly()
    {
        var a = GameData.Default.Missions.AssassinationKeyTargets;
        Assert.Equal(new[] { (Ledger, 4), (Midwife, 4) }, a.OrderBy(x => x.Key).Select(x => (x.Key, x.Value)).ToArray());
        var w = Assassin(Ledger);
        Assert.True(w.Host.Missions.IsKeyTarget(MissionKind.Assassination, Ledger, out int cap));
        Assert.Equal(4, cap);
        Assert.False(w.Host.Missions.IsKeyTarget(MissionKind.Abduction, Ledger, out _));
        Assert.True(w.Host.Missions.IsKeyTarget(MissionKind.Assassination, Midwife, out _));
        RideFleet(w, Ledger, Side.Collective);
        Assert.Equal(Protected, StartReason(w, MissionKind.Assassination, Ravilla, Ledger));
        var ab = Assassin(Ledger);
        RideFleet(ab, Ledger, Side.Collective);
        Assert.NotEqual(Protected, StartReason(ab, MissionKind.Abduction, Ravilla, Ledger));
    }

    // m5-missions KT19 (Decided Paul 2026-11-28, card "Kill, but hard"): a qualified team that wins its 4% roll kills Ledger or Midwife
    // (Dead although MajorsCanDie is off), the same k draw as KT7; before #452 they were only injured.
    [Theory]
    [InlineData(Ledger)]
    [InlineData(Midwife)]
    public void KT19_QualifiedTeamKillsLedgerOrMidwife(int target)
    {
        var w = Assassin(target);
        Assert.False(w.Ch.Params.MajorsCanDie);
        w.Stub!.Expect(0, 99, Bt(1, 0, 3)); // B2b betrayal, the roll 0 < 4, k = 3 kills
        Assert.Null(StartReason(w, MissionKind.Assassination, Ravilla, target));
        w.RunIteration(w.LastMission);
        Assert.Equal(CharacterStatus.Dead, w.Ch.Get(target)!.Status);
        Assert.Equal(MissionModule.CauseAssassination, w.Events<CharacterKilled>().Single().Cause);
        Assert.Empty(w.Events<CharacterInjured>());
    }

    // m5-missions §6a data: a kinds value other than both or assassination is refused at load
    [Fact]
    public void KT18_BadKindsIsRefused()
    {
        const string csv = "character,name,cap_percent,source,kinds\n577,Ledger,4,test,abduction\n";
        Assert.Throws<Praedra.Core.Data.DataLoadException>(() => MissionData.ParseKeyTargetFile(csv));
    }
}

internal static class KeyTestExt
{
    public static CharacterModule Ch(this GameHost h) => h.Characters;
}
