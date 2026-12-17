using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Battle;
using Praedra.Core.TacticalBattle;

namespace PraedraViewer.Battle;

// A ship of yours hit for 6 s that has not fired back (Admiral, after the First battle seed films: three Mandates on Defensive were picked
// apart by a Grudge out of their reach and never told). Built only from the Salvo events this side is told of: a hit on your ship, a shot by
// your ship. One feed line per stretch (click it to select the ship and centre on it), and "cannot reply" over the ship while it lasts.
public partial class TacticalScreen
{
    /// <summary>Hit this long (ticks) without firing: warn (Admiral: 6 s).</summary>
    const int CannotReplyTicks = 60;
    /// <summary>A stretch of fire ends when no hit lands for this long (ticks): longer than a heavy battery's reload (20 s), so a ship hit by
    /// one Grudge stays "under fire" between its volleys.</summary>
    const int UnderFireGapTicks = 250;

    sealed class FireStretch { public int From = -1, LastHit = -1; public bool Told; }
    readonly Dictionary<int, FireStretch> _fire = new();

    /// <summary>Your ships shown as "cannot reply" this frame (the scripts read them).</summary>
    public readonly List<string> CannotReplyShown = new();

    void UnderFireSalvo(Salvo s)
    {
        // your ship fired: whatever hit it before is answered
        if (s.Shooter >= 0 && IsYours(s.Shooter) && _fire.TryGetValue(s.Shooter, out var mine)) { mine.From = -1; mine.Told = false; }
        if (s.Hits <= 0 || s.Target < 0 || !IsYours(s.Target) || SquadronOf(s.Target)) return;
        if (!_fire.TryGetValue(s.Target, out var f)) _fire[s.Target] = f = new FireStretch();
        if (f.From < 0 || s.Tick - f.LastHit > UnderFireGapTicks) { f.From = s.Tick; f.Told = false; }
        f.LastHit = s.Tick;
    }

    bool SquadronOf(int id) => Unit(id) is UnitView u && u.IsSquadron;

    bool CannotReply(int id, FireStretch f) =>
        f.From >= 0 && _view.Tick - f.LastHit <= UnderFireGapTicks && _view.Tick - f.From >= CannotReplyTicks && Unit(id) != null;

    /// <summary>After each tick's events: tell once per stretch.</summary>
    void UnderFireTick()
    {
        if (_ended) return;
        foreach (var (id, f) in _fire.OrderBy(x => x.Key))
        {
            if (Unit(id) == null) { f.From = -1; continue; }
            if (!f.Told && CannotReply(id, f))
            {
                f.Told = true;
                Feed($"{NameOf(id)} is under fire and cannot reply: move it closer or pull it back.", TacticalLook.Warn, FeedRank.Normal, focus: id);
            }
        }
    }

    void PaintUnderFire(CanvasItem ci, Font font)
    {
        CannotReplyShown.Clear();
        foreach (var (id, f) in _fire.OrderBy(x => x.Key))
        {
            if (!CannotReply(id, f) || !_draw.TryGetValue(id, out var d) || d.Gone || MarkerAt(d) is not Vector2 p) continue;
            CannotReplyShown.Add(NameOf(id));
            // at play zoom "CANNOT REPLY" lies on the plane under the ship (TacticalScreen.Rings.cs); the words over it only when far
            if (GroundLabelsShown.TryGetValue(id, out var g) && g.Contains("CANNOT REPLY")) continue;
            float r = TacticalLook.MarkerSize(d.C?.Size ?? SizeClass.Medium) + 9;
            Text(ci, font, p + new Vector2(-40, r + 38), "cannot reply", TacticalLook.Danger);
        }
    }

    /// <summary>A feed line that names one of your ships: a click selects it and centres the camera on it.</summary>
    void FeedFocus(Label l, int id)
    {
        l.MouseFilter = MouseFilterEnum.Stop;
        l.MouseDefaultCursorShape = CursorShape.PointingHand;
        l.TooltipText = "Click: select it and centre on it";
        l.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
            if (Unit(id) is not UnitView u || !Mine(u)) return;
            _inspect = -1;
            _sel.Clear(); _sel.Add(id);
            HudSelectionChanged();
            FocusOn(new[] { id });
            PlayUi("ui-select", -14);
            l.AcceptEvent();
        };
    }
}
