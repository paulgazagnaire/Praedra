using Rules = Praedra.Core.SpaceBattle;

/// <summary>
/// Cold shields: whoever comes out of the Deep comes with shields that have to warm up first. What the page, the news and the ship's card say about it.
/// rule: m7-space-battle §12.12
/// </summary>
public static class SpaceCold
{
    /// <summary>"three minutes".</summary>
    static string Long(Rules.SpaceParams p) => p.ColdShieldTicks switch { 600 => "a minute", 1200 => "two minutes", 1800 => "three minutes", 2400 => "four minutes", var t => $"{t / 10} seconds" };

    /// <summary>On the page before the battle, for both sides. Empty: nobody comes out of the Deep right now.</summary>
    public static string Page(Rules.SpaceParams p, int side, int attacker, bool chase, bool watch)
    {
        if (p.ColdShieldPercent >= 100 || attacker < 0 && !chase) return "";
        string who = chase ? "Both come" : watch ? attacker == 0 ? "The Hand comes" : "The Collective comes" : attacker == side ? "You come" : "They come";
        return $"{who} out of the Deep with cold shields. Warm after {Long(p)}.";
    }

    /// <summary>Once in the news when the battle begins. Empty: all shields are warm.</summary>
    public static string News(Rules.SpaceView view, int side, bool watch)
    {
        var p = view.Data.Params; bool ours = view.Scene.WarmAt(side, p) > view.Tick, theirs = view.Scene.WarmAt(1 - side, p) > view.Tick;
        if (!ours && !theirs) return "";
        if (ours && theirs) return $"All shields are still cold. They need {Long(p)}.";
        return watch ? $"The shields of the {(ours == (side == 0) ? "Hand" : "Collective")} are still cold." : ours ? $"Our shields need {Long(p)}." : "Their shields are still cold.";
    }

    /// <summary>On the card of a ship whose shield is still warming up: how much there is, and for how long. Empty: it is warm, or it will never come.</summary>
    public static string Card(Rules.SpaceView view, Rules.ShipView s)
    {
        int left = view.Scene.WarmAt(s.Side, view.Data.Params) - view.Tick;
        return left <= 0 || s.Class.ShieldMilli == 0 || s.Shield == 0 && s.ShieldBackAt < 0 ? "" : $"Shield {s.Shield / 1000}/{s.Class.ShieldMilli / 1000}, warm in {(left + 9) / 10} s";
    }
}
