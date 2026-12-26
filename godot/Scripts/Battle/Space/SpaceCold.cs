using Rules = Praedra.Core.SpaceBattle;

/// <summary>
/// Cold shields: whoever comes out of the Deep has shields that are cold until the ship fights. What the page, the news and the ship's card say about it.
/// rule: m7-space-battle §12.12
/// </summary>
public static class SpaceCold
{
    const string Fights = "A ship gets warm by fighting.";

    /// <summary>On the page before the battle, for both sides. Empty: nobody comes out of the Deep right now.</summary>
    public static string Page(Rules.SpaceParams p, int side, int attacker, bool chase, bool watch)
    {
        if (p.ColdShieldPercent >= 100 || attacker < 0 && !chase) return "";
        string who = chase ? "Both come" : watch ? attacker == 0 ? "The Hand comes" : "The Collective comes" : attacker == side ? "You come" : "They come";
        return $"{who} out of the Deep with cold shields. {Fights}";
    }

    /// <summary>Once in the news when the battle begins. Empty: all shields are warm.</summary>
    public static string News(Rules.SpaceView view, int side, bool watch)
    {
        bool ours = view.Scene.ComesCold(side, view.Data.Params), theirs = view.Scene.ComesCold(1 - side, view.Data.Params);
        if (!ours && !theirs) return "";
        return ours && theirs ? $"All shields are cold. {Fights}" : watch ? $"The shields of the {(ours == (side == 0) ? "Hand" : "Collective")} are cold. {Fights}" : ours ? $"Our shields are cold. {Fights}" : "Their shields are still cold.";
    }

    /// <summary>On the card of a ship whose shield is not warm yet: how much there is, and for how long. Empty: it is warm, or it will never come.</summary>
    public static string Card(Rules.SpaceView view, Rules.ShipView s)
    {
        if (s.WarmAt == 0 || s.Class.ShieldMilli == 0 || s.Systems[(int)Rules.SpaceSystem.ShieldGen] >= Rules.SpaceDamage.Broken) return "";
        return s.WarmAt < 0 ? "Shield cold until it fights" : $"Shield {s.Shield / 1000}/{s.Class.ShieldMilli / 1000}, warm in {(s.WarmAt - view.Tick + 9) / 10} s";
    }
}
