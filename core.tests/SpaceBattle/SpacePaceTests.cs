using System;
using System.Collections.Generic;
using PraedraViewer.Battle.Space;
using Xunit;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Order 151: a battle that gets slow is drawn a step simpler, and never swings to and fro. All times here are made up.</summary>
public class SpacePaceTests
{
    /// <summary>So many seconds of pictures; took: ms a picture takes, by the step it stands on and the time. Hands back when it changed its step, and to which.</summary>
    private static List<(double At, int Step)> Run(SpacePace pace, double seconds, Func<int, double, double> took, double beat = 1000 / 120.0, double from = 0)
    {
        var all = new List<(double, int)>(); double now = from; while (now < from + seconds) { now += took(pace.Step, now) / 1000; if (pace.Picture(now, beat)) all.Add((now, pace.Step)); } return all;
    }

    [Fact]
    public void ASmoothBattleIsLeftAlone() => Assert.Empty(Run(new SpacePace(), 300, (_, _) => 13.5));

    [Fact]
    public void ASlowOneGoesDownStepByStep()
    {
        var all = Run(new SpacePace { Steps = 5 }, 60, (_, _) => 20); Assert.Equal(new[] { 1, 2, 3, 4, 5 }, all.ConvertAll(a => a.Step)); Assert.InRange(all[0].At, 2, 2.1); Assert.InRange(all[4].At, 11.9, 12.5); // each looks at two seconds of its own, after the half second in which it goes over
    }

    [Fact]
    public void OnlySoFarAsItMust() => Assert.Equal(2, Run(new SpacePace(), 60, (step, _) => step < 2 ? 18 : 12)[^1].Step);

    [Fact]
    public void OneHiccupIsNoSlowBattle() => Assert.Empty(Run(new SpacePace(), 120, (_, now) => now % 5 < 0.008 ? 400 : 8));

    [Fact]
    public void ItComesBackWhenThereIsRoom()
    {
        var all = Run(new SpacePace(), 90, (_, now) => now < 3 ? 20 : 8); Assert.Equal(new[] { 1, 0 }, all.ConvertAll(a => a.Step)); Assert.InRange(all[1].At - all[0].At, 20, 24);
    }

    [Fact]
    public void ItNeverSwingsToAndFro() // one step down it is fast, with everything it is slow: the worst case. Down, up, down, up after twice the wait, down, and there it stays
    {
        var all = Run(new SpacePace(), 1200, (step, _) => step == 0 ? 20 : 8); Assert.Equal(new[] { 1, 0, 1, 0, 1 }, all.ConvertAll(a => a.Step)); Assert.True(all[3].At - all[2].At > 1.8 * (all[1].At - all[0].At));
    }

    [Fact]
    public void AScreenOfSixtyPicturesIsNoSlowBattle() // it shows one every 16.7 ms, however fast the battle is
    {
        Assert.Empty(Run(new SpacePace(), 120, (_, _) => 1000 / 60.0, 1000 / 60.0)); Assert.Equal(1, Run(new SpacePace { Steps = 1 }, 10, (_, _) => 25, 1000 / 60.0)[0].Step);
    }

    [Fact]
    public void WhatHappenedWhileTheWindowWasAwayDoesNotCount()
    {
        var pace = new SpacePace(); for (int i = 0; i < 40; i++) { Run(pace, 1.5, (_, _) => 40, from: i * 10); pace.Away(); } Assert.Equal(0, pace.Step); // never two seconds in one piece
        Run(pace, 1.2, (_, _) => 40, from: 500); Assert.False(pace.Picture(530, 8)); Run(pace, 1.2, (_, _) => 40, from: 530); Assert.Equal(0, pace.Step); // a computer that slept
    }
}
