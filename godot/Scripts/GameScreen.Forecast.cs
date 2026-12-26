using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Praedra.Core.Battle;
using Praedra.Core.SpaceBattle;

namespace PraedraViewer;

/// <summary>
/// The card before a battle, its two living parts: what his own Admiral is likely to do with it, counted behind the card while he reads, and the ships that wait, which he can drag into another order.
/// rule: m7-campaign-battles §What the card says, §More than eight
/// </summary>
public partial class GameScreen
{
    /// <summary>The battles of the forecast, played side by side on threads of their own; nobody waits for one that has begun when the card is answered, and no other one begins.</summary>
    sealed class Foretold(CampaignBrief of, AdmiralGrade grade)
    {
        readonly CampaignTrial[] _trials = new CampaignTrial[CampaignBrief.Plays]; int _next, _done; volatile bool _off;
        public int Done => Volatile.Read(ref _done);
        public CampaignForecast Says { get; private set; }
        public void Begin()
        {
            for (int k = Math.Clamp(System.Environment.ProcessorCount / 2, 1, 4); k > 0; k--) Task.Run(() =>
            {
                try { while (!_off && Interlocked.Increment(ref _next) - 1 is var n && n < _trials.Length) { _trials[n] = of.Play(n, grade); if (Interlocked.Increment(ref _done) == _trials.Length) Says = CampaignForecast.Of(_trials); } }
                catch (Exception e) { _off = true; GD.PushError($"The forecast: {e}"); } // the card is as good without it
            });
        }
        public void Stop() => _off = true;
    }
    Foretold _foretold; CampaignForecast _told; ThinBar _tells; Label _likely, _wins; Button _lets;

    /// <summary>Only for the Hand: the Collective's advisor speaks in words. Null: no more of it. rule: m7-campaign-battles §What the card says</summary>
    void Foretell(CampaignBrief of)
    {
        _foretold?.Stop(); _foretold = null; _told = null; _tells = null; _likely = _wins = null; _lets = null; if (of == null || Me != Praedra.Core.Clock.Side.Hand || of.Theirs.Count == 0 || of.Own.Count == 0) return;
        _foretold = new Foretold(of, S.Host.Battles.Params.SpaceGrade); _foretold.Begin();
    }
    /// <summary>One side only runs: then it is not about who wins but about how many get away.</summary>
    static bool ByHunt(CampaignBrief b) => b.Theirs.Count > 0 && (b.Hunted >= 0 || b.Runs >= 0);

    /// <summary>The second line on "Your Admiral": a thin bar while the battles are played, then what came of them.</summary>
    void Forecast(Button button, BoxContainer inner)
    {
        var words = inner.GetChild<Label>(0); inner.RemoveChild(words); words.HorizontalAlignment = HorizontalAlignment.Center; var two = Ui.VBox(2); two.MouseFilter = MouseFilterEnum.Ignore; two.AddChild(words);
        var under = new CenterContainer { CustomMinimumSize = new Vector2(0, 14), MouseFilter = MouseFilterEnum.Ignore }; under.AddChild(_tells = new ThinBar { Fill = Look.Muted, Track = Look.Divider, CustomMinimumSize = new Vector2(60, 2) }); under.AddChild(_wins = Look.Words("", 12, Look.Muted, true)); two.AddChild(under); inner.AddChild(two); _lets = button; _told = null;
    }
    /// <summary>Every frame: the forecast may have come further.</summary>
    void Foretold1()
    {
        if (_foretold is not { } f || _told != null) return; var says = f.Says;
        if (_tells is { } bar && GodotObject.IsInstanceValid(bar) && bar.Share != f.Done / (float)CampaignBrief.Plays) { bar.Share = f.Done / (float)CampaignBrief.Plays; bar.QueueRedraw(); }
        if (says == null) return; _told = says; int mine = _brief.Own.Count + _brief.Waiting.Count, theirs = _brief.Theirs.Count; bool runs = _brief.Hunted == (int)Me || _brief.Runs == (int)Me;
        if (_likely != null) _likely.Text = runs ? says.Lost == 0 ? "They are likely to get away." : mine == 1 ? "It is not likely to get away." : $"You are likely to lose {says.Lost} of {mine}." : theirs == 1 ? says.Killed == 0 ? "It is likely to get away." : "You are likely to catch it." : $"You are likely to catch {(says.Killed == 0 ? "none" : says.Killed.ToString())} of {theirs}.";
        if (_wins == null) return; _tells.Visible = false; _wins.Text = _brief.AdmiralRuns ? "would run" : $"wins {says.WinsOfTen} of 10";
        _lets.TooltipText = Ui.Wrap(_brief.AdmiralRuns ? $"Your Admiral sees that it cannot be won and runs at once. Tried ten times against the enemies you know of: it loses {says.Lost} of {mine}." : $"Your Admiral fights it, and you read what came of it. Tried ten times against the enemies you know of: it wins {says.WinsOfTen}, destroys {says.Killed} of {theirs} and loses {says.Lost} of {mine}.");
    }

    static GridContainer Tiles() { var tiles = new GridContainer { Columns = RunnersShown, MouseFilter = MouseFilterEnum.Ignore }; tiles.AddThemeConstantOverride("h_separation", 6); tiles.AddThemeConstantOverride("v_separation", 6); return tiles; }

    /// <summary>His ships that wait in the Deep: who comes next stands first, and dragging one past another changes that. rule: m7-campaign-battles §More than eight</summary>
    Control Waiting()
    {
        var v = Ui.VBox(6); var line = ChaseText("", Look.Muted); v.AddChild(line); var tiles = _waiting = Tiles(); v.AddChild(tiles); var ships = _brief.Waiting.ToDictionary(u => u.ObjectId); // lookup only
        void Say() => line.Text = _order.Count == 1 ? $"One more waits: the {ships[_order[0]].Class.Name}. It comes when a ship is gone." : $"{Ui.NumberWord(_order.Count, true)} more wait: {string.Join(", ", _order.Take(_order.Count > 4 ? 3 : 4).Select(i => ships[i].Class.Name))}{(_order.Count > 4 ? $" and {_order.Count - 3} others" : "")}. The first one comes when a ship is gone; drag them into another order.";
        foreach (int id in _order)
        {
            var u = ships[id]; var tile = ShipTile(u.Class.Name, Me == Praedra.Core.Clock.Side.Hand, Ui.You, (float)(u.Hull / u.HullMax)); tile.Modulate = new Color(1, 1, 1, 0.7f); tiles.AddChild(tile); if (_order.Count == 1) continue;
            tile.MouseFilter = MouseFilterEnum.Stop; tile.MouseDefaultCursorShape = CursorShape.Drag; tile.GuiInput += e =>
            {
                if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b) { tile.Modulate = new Color(1, 1, 1, b.Pressed ? 1 : 0.7f); tile.AcceptEvent(); return; }
                if (e is not InputEventMouseMotion m || !m.ButtonMask.HasFlag(MouseButtonMask.Left)) return; tile.AcceptEvent(); var at = _at ?? tiles.GetGlobalMousePosition();
                int to = tiles.GetChildren().OfType<Control>().ToList().FindIndex(c => c.GetGlobalRect().HasPoint(at)), from = tile.GetIndex(); if (to < 0 || to == from) return; tiles.MoveChild(tile, to); _order.Remove(id); _order.Insert(to, id); Say();
            };
        }
        Say(); return v;
    }

    // ---- played by the tests
    internal string PlayForecast() { for (int k = 0; k < 1800 && _foretold is { Says: null }; k++) System.Threading.Thread.Sleep(100); Foretold1(); return _wins?.Text ?? _likely?.Text; }
    internal IReadOnlyList<int> PlayOrder => _order;
    /// <summary>A hand that takes one of the waiting ships and drags it onto the place of another.</summary>
    internal void PlayDrag(int from, int to)
    {
        var tiles = _waiting.GetChildren().OfType<Control>().ToList(); var held = tiles[from]; var goal = tiles[to].GetGlobalRect().GetCenter(); _at = goal;
        held.EmitSignal(Control.SignalName.GuiInput, new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true }); held.EmitSignal(Control.SignalName.GuiInput, new InputEventMouseMotion { ButtonMask = MouseButtonMask.Left }); held.EmitSignal(Control.SignalName.GuiInput, new InputEventMouseButton { ButtonIndex = MouseButton.Left }); _at = null;
    }
    GridContainer _waiting; Vector2? _at;
}
