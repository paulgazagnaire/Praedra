using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Two fingers down and held still for a third of a second, or the right button: a ring of what the chosen ships can do there (70-the-battle-screen, C4). He lets go on one of them; in the middle it is the plain click. Only what one of the ships can do is on it.
public partial class SpaceCommand
{
    const float MenuAfter = 0.33f, MenuFar = 74, MenuNear = 26, MenuSide = 40; // seconds; points from the middle to a choice, the plain click in the middle, and a choice's side
    /// <summary>A choice: what it orders the ships (shown while the pointer is on it), or what else it does.</summary>
    sealed record RingItem(string Name, string[] Icon, Rules.SpaceOrder[] Orders, Action Does = null, bool Loose = true /* the chosen squadrons without a ship go along */) { public Rect2 Box, Word; }
    RingItem[] _menu = []; int _menuOver = -1; Vector2 _menuAt; SpacePane _ringPane;
    bool MenuUp => _menu.Length > 0; /// <summary>For the checks: the choices of the ring and where they stand, in points of the picture; the one under the pointer.</summary>
    public IEnumerable<(string Name, Vector2 At)> MenuShows => _menu.Select(c => (c.Name, c.Box.GetCenter() * (GetViewportRect().Size / Wide))); /* how much of it lies over the clock, the lists, the panels: 0 to 1 */ public float MenuOver { get { var own = _menu.SelectMany(c => new[] { c.Box, c.Word }).ToArray(); return own.Length == 0 ? 0 : Taken().Sum(b => own.Sum(o => o.Intersection(b).Area)) / own.Sum(o => o.Area); } } public string MenuOn => _menuOver >= 0 ? _menu[_menuOver].Name : "";

    /// <summary>For the check: how many choices there were the last time; one alone is the plain click and brings up nothing.</summary>
    public int Offered { get; private set; }

    /// <summary>Every picture: it comes up once the button has been still for a third of a second, and the pointer picks from it.</summary>
    void Menus()
    {
        if (!_right || Over || Watching || _page != null || _chosen.Count == 0) { _menu = []; _menuOver = -1; return; }
        if (!MenuUp && !_drawn && _drop == null && !_strikes && !_holds && !_backing && !_turns && !Input.IsKeyPressed(Key.Shift) && _real - _heldSince >= MenuAfter) { _menu = Choices(); Offered = _menu.Length; _menuAt = _menuFrom = Pointer; _menuMoved = false; if (_menu.Length < (_chosen.All(Docked) ? 1 : 2)) _menu = []; /* a docked ship has no plain click */ else LayMenu(); }
        _menuOver = MenuUp ? OnMenu() : -1;
    }
    Vector2 _menuFrom; bool _menuMoved; // near the edge of the picture the ring comes up beside the pointer, and one of its choices may lie right under it: that one counts only once the pointer has moved
    bool _menuPushed; // it stands so far beside the pointer that a small movement means nothing yet: only a choice near the pointer counts
    int OnMenu() { _menuMoved |= Pointer.DistanceTo(_menuFrom) > 8; if (!_menuMoved || Pointer.DistanceTo(_menuAt) < MenuNear) return -1; int i = Enumerable.Range(0, _menu.Length).MinBy(i => _menu[i].Box.GetCenter().DistanceTo(Pointer)); return _menuPushed && !_menu[i].Box.Grow(16).HasPoint(Pointer) && !_menu[i].Word.HasPoint(Pointer) ? -1 : i; }
    /// <summary>The button comes up. True: it was on one of the choices, and that is done.</summary>
    bool TakeMenu()
    {
        if (!MenuUp) return false; Menus1(); var c = _menuOver >= 0 ? _menu[_menuOver] : null; _menu = []; _menuOver = -1; if (c == null) return false; Did("menu"); if (c.Loose) SendLoose(_pressed, false); if (c.Does != null) c.Does(); else Give(c.Orders); return true;
        void Menus1() => _menuOver = OnMenu();
    }

    RingItem[] Choices()
    {
        int on = _rightMark >= 0 ? _rightMark : Under(_pressed) is >= 0 and int hull ? hull : MarkAt(_pressed) is >= 0 and int mark ? mark : Aims(_pressed); if (_rightMark >= 0 && _view.Ship(on) == null) return []; if (on >= 0 && _chosen.Count == 1 && _chosen[0] == on) on = -1; var all = new List<RingItem>(); var wing = Wings(); bool flies = !_chosen.All(Docked), guns = flies && _chosen.Any(i => _view.Ship(i) is { } s && !s.Class.Batteries.IsDefaultOrEmpty);
        if (on >= 0 && _view.Ship(on) == null) // the mark of an enemy out of sight: after it, or only to the place (order 143)
        {
            void Hunt(string name, string[] icon, Rules.AttackManner how) { if (HuntOrders(on, how) is { } hunt) all.Add(new(name, icon, hunt, () => { foreach (int i in _chosen) _manner[i] = how; Give(hunt); })); }
            Hunt("Hunt", SpaceIcons.Close, Rules.AttackManner.Close); Hunt("Hunt from behind", SpaceIcons.Behind, Rules.AttackManner.FromBehind); on = -1;
        }
        if (on >= 0 && !Mine(on))
        {
            void Attack(string name, string[] icon, Rules.AttackManner how) => all.Add(new(name, icon, Attacks(on, _ => how), () => { foreach (int i in _chosen) _manner[i] = how; Give(Attacks(on, _ => how)); }));
            if (guns) { Attack("Attack", SpaceIcons.Close, Rules.AttackManner.Close); Attack("From behind", SpaceIcons.Behind, Rules.AttackManner.FromBehind); Attack("From afar", SpaceIcons.Afar, Rules.AttackManner.KeepAway); }
            if (_chosen.Any(i => _view.Ship(i) is { Class.HasBeam: true } s && !ShotOut(s))) all.Add(_chosen.All(i => HoldsBy(i) == on || _view.Ship(i) is not { Class.HasBeam: true }) ? new("Let it go", SpaceIcons.HoldBeam, _chosen.Where(i => HoldsBy(i) == on).Select(i => Rules.SpaceOrder.Attack(i, on, MannerOf(i))).ToArray(), Loose: false) : new("Hold", SpaceIcons.HoldBeam, HoldOrders(on))); if (wing.Length > 0) all.Add(new(wing.Any(f => f.Waits && f.Order?.Target == on) ? "Fighters go in now" : "Fighters strike", SpaceIcons.Strike, [], () => StrikeAt(on), false));
            return [.. all];
        }
        if (on >= 0)
        {
            if (flies) all.Add(new("Escort", SpaceIcons.Defensive, _chosen.Where(i => i != on).Select(i => Rules.SpaceOrder.Escort(i, on, Bearing(i, on))).ToArray())); if (wing.Length > 0) all.Add(new("Fighters guard it", SpaceIcons.Strike, [], () => TakeStrike(on, _pressed), false)); if (wing.Any(IsOut)) all.Add(new("Fighters land", SpaceIcons.Home, [], () => { foreach (int i in _chosen.Where(i => Wing(i).Any())) { _winged[i] = (false, _view.Tick); Send(Rules.SpaceOrder.Recall(i)); } CallLoose(); Sent(); }, false)); return [.. all];
        }
        if (!flies) { if (wing.Length > 0) all.Add(new("Fighters go there", SpaceIcons.Strike, [], () => TakeStrike(-1, _pressed), false)); return [.. all]; }
        _asPlace = true; var way = OrdersAt(_pressed, false, null); _asPlace = false; if (way.Length == 0) return []; all.Add(new("Move", SpaceIcons.Go, way)); all.Add(new("Move quietly", SpaceIcons.Quiet, [.. way, .. _chosen.Select(i => Rules.SpaceOrder.Behave(i, Rules.SpaceBehaviour.Passive))], () => { Give([.. way, .. _chosen.Select(i => Rules.SpaceOrder.Behave(i, Rules.SpaceBehaviour.Passive))]); _stealthy.UnionWith(_chosen); }));
        if (_chosen.Count > 1) { var to = SpaceLog.Mm(Ground(_pressed)); var form = _form ?? Rules.FormationKind.Wedge; all.Add(new("Move in formation", form switch { Rules.FormationKind.Column => SpaceIcons.Column, Rules.FormationKind.Line => SpaceIcons.Line, _ => SpaceIcons.Formation }, [.. Rules.Formation.Orders(_view, _chosen, form, to.X, to.Y, null)], () => { _form = form; Give([.. Rules.Formation.Orders(_view, _chosen, form, to.X, to.Y, null)]); })); }
        _backing = true; var back = OrdersAt(_pressed, false, null); _backing = false; all.Add(new("Back up", SpaceIcons.Back, back, Loose: false)); if (wing.Length > 0) all.Add(new("Fighters go there", SpaceIcons.Strike, [], () => TakeStrike(-1, _pressed), false)); return [.. all];
    }

    readonly HashSet<int> _stealthy = new(); // sent somewhere quietly: they hold their fire on this way only
    /// <summary>The next order after a quiet way: they defend themselves again, unless he has said otherwise.</summary>
    Rules.SpaceOrder[] Loud(Rules.SpaceOrder[] orders)
    {
        var again = orders.Select(o => o.Ship).Distinct().Where(_stealthy.Contains).ToArray(); if (again.Length == 0) return orders; _stealthy.ExceptWith(again); var said = orders.Where(o => o.Kind == Rules.SpaceOrderKind.Behaviour).Select(o => o.Ship).ToHashSet();
        return [.. again.Where(i => !said.Contains(i) && _view.Ship(i) is { } s && BehaviourOf(s) == Rules.SpaceBehaviour.Passive).Select(i => Rules.SpaceOrder.Behave(i, Rules.SpaceBehaviour.Defensive)), .. orders];
    }

    /// <summary>Round the pointer, the first above it; near the edge of the picture the whole ring moves in until every word is to be read.</summary>
    void LayMenu()
    {
        var all = new Rect2(_menuAt, Vector2.Zero); for (int i = 0; i < _menu.Length; i++)
        {
            float a = i * Mathf.Tau / _menu.Length; var way = new Vector2(MathF.Sin(a), -MathF.Cos(a)); var mid = _menuAt + way * new Vector2(MenuFar * 1.12f, MenuFar); float wide = SpacePane.Wide(_menu[i].Name) + 12; var box = new Rect2((mid - Vector2.One * MenuSide / 2).Round(), Vector2.One * MenuSide);
            var word = Math.Abs(way.X) > 0.2f ? new Vector2(way.X > 0 ? box.End.X + 4 : box.Position.X - 4 - wide, box.Position.Y + 9) : new Vector2(mid.X - wide / 2, way.Y < 0 ? box.Position.Y - 26 : box.End.Y + 4); _menu[i].Box = box; _menu[i].Word = new Rect2(word.Round(), new Vector2(wide, 22)); all = all.Merge(_menu[i].Box).Merge(_menu[i].Word);
        }
        // out of the edges, and away from the clock, the lists and the corners (order 83): each time out of the nearest thing it lies over, the shortest way that stays in the picture
        var frame = new Rect2(Vector2.Zero, Wide).Grow(-6); var start = all.Position; Vector2 In(Rect2 r) => new(Math.Max(frame.Position.X - r.Position.X, 0) + Math.Min(frame.End.X - r.End.X, 0), Math.Max(frame.Position.Y - r.Position.Y, 0) + Math.Min(frame.End.Y - r.End.Y, 0)); all.Position += In(all); var blocks = Taken().Select(b => b.Grow(4)).ToArray();
        for (int k = 0; k < 8 && blocks.Where(b => b.Intersects(all)).ToArray() is { Length: > 0 } over; k++)
        {
            var b = over.MaxBy(o => o.Intersection(all).Area); var ways = new[] { new Vector2(b.End.X - all.Position.X, 0), new Vector2(b.Position.X - all.End.X, 0), new Vector2(0, b.End.Y - all.Position.Y), new Vector2(0, b.Position.Y - all.End.Y) }.Where(w => frame.Encloses(new Rect2(all.Position + w, all.Size))).ToArray(); if (ways.Length == 0) break;
            all.Position += ways.MinBy(w => blocks.Sum(o => o.Intersection(new Rect2(all.Position + w, all.Size)).Area) * 0.05f + w.Length());
        }
        var move = (all.Position - start).Round(); _menuPushed = move.Length() > 30; _menuAt += move; foreach (var c in _menu) { c.Box = new Rect2(c.Box.Position + move, c.Box.Size); c.Word = new Rect2(c.Word.Position + move, c.Word.Size); }
    }

    void WriteMenu(SpacePane p)
    {
        for (int i = 0; i < _menu.Length; i++)
        {
            var c = _menu[i]; bool hot = i == _menuOver; p.Fill(c.Box.Position.X, c.Box.Position.Y, MenuSide, MenuSide, hot ? new Color(0.106f, 0.192f, 0.286f, 0.94f) : new Color(0.035f, 0.043f, 0.067f, 0.86f)); p.Frame(c.Box, hot ? Ui.You : Line1); p.Picture(c.Box.Position.X + 4, c.Box.Position.Y + 4, SpaceIcons.Of(c.Icon, hot ? "you" : "words"), 2);
            p.Fill(c.Word.Position.X, c.Word.Position.Y, c.Word.Size.X, c.Word.Size.Y, new Color(Look.Band, 0.84f)); p.Words(c.Word.Position.X + 6, c.Word.Position.Y + 1, c.Name, hot ? Bright : Look.Muted);
        }
        p.Arc(_menuAt, Vector2.One * MenuNear, 0, 360, 1, _menuOver < 0 ? Ui.You : Line1);
    }
}
