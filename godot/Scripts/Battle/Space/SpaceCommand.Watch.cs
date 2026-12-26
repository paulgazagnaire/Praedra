using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Two computer Admirals fight and the player watches (69-the-big-night, "Watch a battle"): everything is seen, nobody takes orders from him, any ship can be chosen, and only here the battle also runs twice and four times as fast.
// The Hand is blue and stands in the list, the Collective is orange.
public partial class SpaceCommand
{
    /// <summary>Nobody's battle: the player leads no side.</summary>
    public bool Watching { get => Choice?.Watch ?? _watching; set => _watching = value; } bool _watching;
    /// <summary>Who leads the side a player would have: of the same grade as the other one, with dice of its own.</summary>
    Rules.ISpaceCommander Other(Rules.SpaceScene scene) => Rules.SpaceFight.Enemy(scene, Side, Choice?.Grade ?? Rules.AdmiralGrade.Normal, Seed + 1);

    static readonly int[] Paces = [1, 2, 4]; /// <summary>How many times as fast as a battle that is played.</summary>
    public int Pace { get; private set; } = 1;
    void SetPace(int to) { if (!Watching || Over) return; Pace = to; _host.Speed = to; }
    void Faster(bool up) { int at = Array.IndexOf(Paces, Pace) + (up ? 1 : -1); if (at >= 0 && at < Paces.Length) SetPace(Paces[at]); }

    /// <summary>In place of the orders: how fast it runs.</summary>
    void WritePaces(SpacePane p)
    {
        const float Side1 = 52, Step = 56; float high = Wide.Y, x0 = MathF.Round(Wide.X / 2 - (Paces.Length * Step - 4) / 2f), x = x0, y = high - 70; bool any = false; foreach (int n in Paces)
        {
            var box = new Rect2(x, y, Side1, Side1); bool hot = _overPanel && box.HasPoint(Pointer), on = Pace == n; any |= hot; p.Fill(x, y, Side1, Side1, on ? new Color(0.106f, 0.192f, 0.286f, 0.8f) : new Color(0.035f, 0.043f, 0.067f, 0.62f)); p.Frame(box, on ? Ui.You : hot ? Look.Muted : Line1);
            p.Words(box.GetCenter().X, y + 16, $"{n}x", on ? Pulse1 : Look.Text, middle: true); p.Spots.Add(new(box, "pace", n)); x += Step;
        }
        _barSays = any ? "Speed. Also with + and -." : ""; float wide = SpacePane.Wide(_barSays); if (any) p.Words(MathF.Round(Wide.X / 2), high - 100, _barSays, Look.Muted, middle: true);
        p.Box = new Rect2(x0 - 12, high - 78, x - 4 - x0 + 24, 78); p.Dark = new Rect2(Math.Min(x0, Wide.X / 2 - wide / 2) + 10, any ? high - 98 : high - 72, Math.Max(x - 4 - x0, wide) - 20, 120); p.Fades = new Vector4(110, 40, 110, 0);
    }

    /// <summary>A line of news as somebody reads it who belongs to neither side: the colour of the icon says whose ship it is.</summary>
    string Neutral(string text) => !Watching ? text : System.Text.RegularExpressions.Regex.Replace(text.StartsWith("Enemy ", StringComparison.Ordinal) ? text["Enemy ".Length..] : text, @"\b([Yy])our\b", m => m.Value[0] == 'Y' ? "The" : "the");
    /// <summary>What is news only for one of the two sides: that somebody came into sight, that a field keeps you here.</summary>
    static bool OneSided(Rules.SpaceEvent e) => e is Rules.SightChanged or Rules.SideHelpless or Rules.SideTrapped or Rules.ContactChanged;

    (string Title, Color Ink, string Why) Watched(Rules.SpaceResult r) => (r.Winner switch { 0 => "The Hand won", 1 => "The Collective won", _ => "Nobody won" }, r.Winner < 0 ? Look.Text : r.Winner == Side ? Ui.You : Orange, r.Reason switch
    {
        Rules.SpaceEndReason.Cap => "The time is up.", Rules.SpaceEndReason.Losses => "Nobody could hurt the other any more.", Rules.SpaceEndReason.Helpless => $"{(r.Winner == 0 ? "The Collective" : "The Hand")} had nothing left to fight with.", Rules.SpaceEndReason.Left => r.Winner < 0 ? "Everybody has left the field." : $"{(r.Winner == 0 ? "The Collective" : "The Hand")} left the field.",
        _ => r.Winner < 0 ? "No ship is left." : $"No ship of {(r.Winner == 0 ? "the Collective" : "the Hand")} is left.",
    });
}
