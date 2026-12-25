using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// What the battle says by itself (order 38, part 3): at most three lines in the upper left corner, where no ship lies under them for long, each gone after six seconds, and one card when it is over. No numbers fly over the field.
public partial class SpaceCommand
{
    const float NewsStays = 6, LostStays = 12, NewsAgain = 20, EndWaits = 4; const int NewsMost = 3; // seconds, seconds for a ship that is gone, seconds until the same line about the same ship may come again, seconds, lines
    readonly List<(int Ship, string Text, float At, bool Lost)> _news = new(); readonly Dictionary<(int, string), float> _said = new(); Rect2 _newsBox; readonly List<(int Ship, Rect2 Box)> _newsRows = new(); Control _card; bool _told, _aim;
    /// <summary>One side has nothing left (or the rules engine has ended the battle otherwise): the picture goes on, orders are over.</summary>
    bool Over => _view.Result != null;
    /// <summary>For the checks: the lines that stand at the top now, and whether the card is there.</summary>
    public string[] News => _news.Select(n => n.Text).ToArray(); public bool Ended => _card is { Visible: true };

    /// <summary>Called for every event of a tick: which of them is news.</summary>
    void Tell(Rules.SpaceEvent e)
    {
        switch (e)
        {
            case Rules.ShieldChanged { Up: false } s when _view.Ship(s.Ship) is { } hurt && hurt.Systems[(int)Rules.SpaceSystem.ShieldGen] >= Rules.SpaceDamage.Broken: Say(s.Ship, "shield gone for good"); break;
            case Rules.ShieldChanged { Up: false } s when !_told: _told = true; Put(s.Ship, $"The {_log.Ships[s.Ship].Class}'s shield is down. {(Pause == 50 ? "Five" : Pause / 10)} seconds without a hit bring it back.", false); _said[(s.Ship, "shield down")] = _clock; break; // the first one of a battle says in full what it means (review 56)
            case Rules.ShieldChanged { Up: false } s: Say(s.Ship, "shield down"); break;
            case Rules.SystemHit { What: Rules.SpaceSystem.Engines } s: Lame(s.Ship, s.Hits); break;
            case Rules.SystemHit { What: Rules.SpaceSystem.Weapons } s: Say(s.Ship, _view.Ship(s.Ship) is { Guns.IsDefaultOrEmpty: false } g && g.Guns.All(q => q.ShellsLeft == 0) ? "all guns out" : "guns hit"); break;
            case Rules.SightChanged s when s.Side == Side && !Yours(s.Ship): Sighted(s.Ship, s.Seen); break;
            case Rules.ShipDestroyed d: if (_ready && !InPicture(d.Ship)) _fell[d.Ship] = _clock; Say(d.Ship, Yours(d.Ship) ? "lost" : "destroyed", true); if (Own().Count == 0) _news.RemoveAll(n => n.Text == _helpless); break;
            case Rules.OrderTaken { OwnWill: true, Order: { Kind: Rules.SpaceOrderKind.Attack } o } when Mine(o.Ship): GoesOn(o.Ship, o.Target); break;
            case Rules.SideHelpless h: // rule: m7-space-battle §15.3
                _news.RemoveAll(n => n.Text == _helpless); if (h.Side != Side) { if (h.On) Decided(); else { _decides = (-1, 0); Restores(true); } } if (h.On && Own().Count > 0) Put(-1, _helpless = h.Side == Side ? "You have nothing left that can hurt them." : $"Nothing they have left can hurt you. {Runs()}", false); break;
            case Rules.ShipGotAway gone: _away.Add(gone.Ship); break;
            case Rules.ShipLeft l: HasLeft(l.Ship); break;
            case Rules.SideTrapped q when q.Side == Side: Trapped(q); break;
            case Rules.ContactChanged q when q.Side == Side: TellUnknown(q); break;
            case Rules.BeamChanged q: Beamed(q); break;
        }
        void Say(int ship, string what, bool lost = false)
        {
            if (_said.TryGetValue((ship, what), out float before) && _clock - before < NewsAgain) return; _said[(ship, what)] = _clock; if (lost && Reads < 0) _news.RemoveAll(n => n.Ship == ship);
            Put(ship, $"{(Yours(ship) ? "Your" : "Enemy")} {_log.Ships[ship].Class}: {what}", lost);
        }
    }
    string _helpless; string Runs() { var left = _log.Ships.Where(s => !s.Hand && !_away.Contains(s.Id) && !_log.Deaths.Any(d => d.Ship == s.Id)).OrderByDescending(s => s.Length).ToArray(); return left.Length == 0 ? "" : $"The {string.Join(" and the ", left.GroupBy(s => s.Class).Select(g => g.Key + (g.Count() > 1 ? "s" : "")))} {(left.Length == 1 ? "runs" : "run")}."; }
    readonly HashSet<int> _away = new(); readonly List<(int Ship, int Target)> _goOn = new(); (int Ship, string Text, float At) _kill = (-1, "", -99);
    /// <summary>A ship of the player's whose enemy is gone takes the next one by itself: the line about the kill says so (64-played-a-third-time, point 9). rule: m7-space-battle §9</summary>
    void GoesOn(int ship, int target)
    {
        int at = _news.FindLastIndex(n => n.Lost && !Yours(n.Ship) && _clock - n.At < 3); if (at < 0) return; if (_kill.Ship != _news[at].Ship || _kill.At != _news[at].At) { _kill = (_news[at].Ship, _news[at].Text, _news[at].At); _goOn.Clear(); } _goOn.RemoveAll(g => g.Ship == ship); _goOn.Add((ship, target));
        _news[at] = _news[at] with { Text = $"{_kill.Text}. {string.Join(" ", _goOn.GroupBy(g => g.Target).Select(g => $"{Listed(g.Select(q => q.Ship))} {(g.Count() == 1 ? "goes" : "go")} on to the {_log.Ships[g.Key].Class}."))}" };
    }
    /// <summary>"The Mandate and the Writ", "The Rake and 2 Wasps".</summary>
    string Listed(IEnumerable<int> ships) { var all = ships.Select(s => _log.Ships[s]).OrderByDescending(s => s.Length).GroupBy(s => s.Class).Select((g, i) => g.Count() > 1 ? $"{g.Count()} {g.Key}s" : $"{(i == 0 ? "The" : "the")} {g.Key}").ToArray(); return all.Length < 2 ? string.Concat(all) : string.Join(", ", all[..^1]) + " and " + all[^1]; }
    /// <summary>What the card says of a side that had nothing left to fight with: the costliest ship it lost, then who got away (65-first-fight-without-fighters, C9). rule: m7-space-battle §15.3</summary>
    string GotAway(bool hand)
    {
        var dead = _log.Deaths.Where(d => Yours(d.Ship) == hand).Select(d => d.Ship).OrderByDescending(d => _view.Data[_log.Ships[d].Class].Cost).ThenBy(d => d).Take(1).ToArray(); var away = _away.Where(s => Yours(s) == hand).Order().ToArray(); return (dead.Length == 0 ? "" : $"{Listed(dead)} is {(hand ? "lost" : "destroyed")}. ") + $"{Listed(away)} got away.";
    }
    void Put(int ship, string text, bool lost)
    {
        _news.Add((ship, text, _clock, lost)); if (_news.Count <= NewsMost) return; int from = Reads + 1, k = _news.FindIndex(from, n => !n.Lost && n.Text != _helpless); if (k < 0) k = from; if (from == 0 || k < _news.Count - 1) _news.RemoveAt(k); // the oldest goes; a lost ship last, and the word that one side can hurt nobody any more; but none from there up to where the pointer is
    }
    /// <summary>The line of news under the pointer, or -1. While there is one the lines stand still: none goes, none moves up (64-played-a-third-time, point 3).</summary>
    int Reads => _overPanel ? -1 : _newsRows.FindIndex(r => r.Box.HasPoint(_mouse)); readonly List<(Rect2 Box, float At)> _wentAway = new();
    /// <summary>A line that stood here has gone within the last second, or another one took its place a moment ago: a click was meant for that one.</summary>
    bool JustGone(Vector2 p) { float ago = _wentAway.Where(g => g.Box.HasPoint(p)).Select(g => _real - g.At).DefaultIfEmpty(9).Min(); return ago < (_newsRows.Any(r => r.Box.HasPoint(p)) ? 0.35f : 1); }

    /// <summary>In every picture, before anything is put beside the lines: which of them stand, and where.</summary>
    void LayNews()
    {
        if (!_aim && !Opening) { _aim = true; if (_view.Tick == 0) _news.Add((-1, _comes.Length > 0 ? "Find them and destroy them." : "Find the enemy ships and destroy them.", _clock, false)); } if (Reads >= 0) for (int i = 0; i < _news.Count; i++) _news[i] = _news[i] with { At = Math.Max(_news[i].At, _clock - Stays(_news[i]) + 1) }; _news.RemoveAll(n => _clock - n.At > Stays(n)); var before = _newsRows.ToArray(); _newsRows.Clear(); float y = 12, most = 0;
        foreach (var n in _news) { var lines = Broken(n.Text, NewsWide).ToArray(); float wide = lines.Max(l => SpacePane.Wide(l)) + 48, high = 4 + lines.Length * 20; _newsRows.Add((n.Ship, new Rect2(12, y, wide, high))); y += high; most = Math.Max(most, wide); }
        _wentAway.RemoveAll(g => _real - g.At > 1); _wentAway.AddRange(before.Where(r => !_newsRows.Any(n => n.Ship == r.Ship && n.Box.Position == r.Box.Position)).Select(r => (r.Box, _real))); _newsBox = _news.Count == 0 ? default : new Rect2(12, 12, most, y - 12);
    }
    static float Stays((int, string, float, bool Lost) n) => n.Lost ? LostStays : NewsStays;

    const float NewsWide = 296; // points a line of news may be wide before it breaks: the icons of the fleets begin beside it
    /// <summary>The icon of the ship it is about, and what happened to it: the newest and the gravest bright, the others quiet.</summary>
    void WriteNews(SpacePane p)
    {
        foreach (var (n, (_, row)) in _news.Zip(_newsRows))
        {
            float left = Math.Clamp((Stays(n) - (_clock - n.At)) / 0.4f, 0, 1); bool over = n.Ship >= 0 && n.Ship == _edgeOver, own = n.Ship >= 0 && Yours(n.Ship); var ink = over || _clock - n.At < 2.5f || n.Lost ? Bright : Look.Muted; if (n.Ship >= 0) Icon(p, 16, row.Position.Y + 4, _log.Ships[n.Ship].Class, own ? "you" : "enemy", left);
            float y = row.Position.Y + 2; foreach (string line in Broken(n.Text, NewsWide)) { p.Words(n.Ship >= 0 ? 56 : 16, y, line, new Color(ink, left)); y += 20; } if (over) p.Fill(row.Position.X, row.Position.Y, 2, row.Size.Y, own ? Ui.You : Ui.Enemy);
        }
        p.Box = _newsBox; p.Dark = new Rect2(-10, -10, Math.Max(280, _newsBox.End.X + 4), _newsBox.End.Y + 8); p.Fades = new Vector4(0, 0, 130, 46);
    }

    // ---------------------------------------------------------------- the end

    /// <summary>When a side has nothing left the camera goes to its last ship; four seconds after that one has broken up the card comes, at the lower edge.</summary>
    void End() { if (!Over) return; if (_host.Paused) _host.Paused = false; /* stopped in the very picture in which it ended: nobody could start it any more */ if (_card == null) Finale(); else if (!_card.Visible && _clock >= _cardAt) _card.Visible = true; }

    PanelContainer _cardFrame; /// <summary>The upper edge of the card, also before it can be seen.</summary>
    float CardFrom => GetViewportRect().Size.Y - 16 - _cardFrame.GetCombinedMinimumSize().Y * Tall;
    /// <summary>The card, laid out but not shown: who won, how long it took, what it cost. The field stays behind it and goes on.</summary>
    void Lay()
    {
        var r = _view.Result; bool won = r.Winner == Side; _page?.QueueFree(); _page = null;
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(CardWide, 0) }; box.AddThemeConstantOverride("separation", 0);
        var (title, ink1, left) = Ends(r); box.AddChild(Room(Look.Words(title, 48, ink1), 12, 0));
        string why = left ?? r.Reason switch { Rules.SpaceEndReason.Cap => "The time is up.", Rules.SpaceEndReason.Losses => r.Winner < 0 ? "Nobody could hurt the other any more." : won ? "Nobody could hurt the other any more. You lost less." : "Nobody could hurt the other any more. You lost more.", Rules.SpaceEndReason.Helpless => GotAway(!won), Rules.SpaceEndReason.Left => "Everybody has left the field.", _ => won ? "No enemy ship is left." : r.Winner < 0 ? "No ship is left." : "None of your ships is left." };
        box.AddChild(Room(Look.Words($"{why} It took {Long(r.Tick * SpaceLog.Tenth)}.", Letters, Look.Muted), 0, WhyLost(r) == null ? 12 : 0));
        if (WhyLost(r) is { } lost) { var l = Look.Words(lost, Letters, Look.Text); l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.HorizontalAlignment = HorizontalAlignment.Center; l.CustomMinimumSize = new Vector2(CardWide - 40, 0); box.AddChild(Room(l, 6, 12)); }
        box.AddChild(Line(null, "", Look.Muted, "", Look.Muted, "Damage done", Look.Muted));
        foreach (var s in _log.Ships.OrderByDescending(s => s.Hand).ThenByDescending(s => s.Length))
        {
            var now = _view.Ship(s.Id); var dead = _log.Deaths.Where(d => d.Ship == s.Id).Select(d => (float?)d.At).FirstOrDefault(); string hull = now == null && !_log.Rows[s.Id].Any(q => q.There) ? null : $"hull {Math.Max(1, (int)(LastHull(s.Id) * 100))}%", how = dead is float at ? $"{(s.Hand ? "Lost" : "Destroyed")} after {Long(at)}" : _away.Contains(s.Id) ? "Got away" + (hull == null ? "" : ", " + hull) : now == null ? "Out of sight" : (now.State & 4) != 0 ? "Engines dead, " + hull : Capital(hull);
            var row = Line(s.Hand ? Ui.You : Orange, s.Class, Look.Text, how, dead != null ? s.Hand ? Orange : Look.Muted : Look.Text, Done(s.Id), Look.Text);
            box.AddChild(new ColorRect { Color = Look.Line, CustomMinimumSize = new Vector2(0, 1) }); box.AddChild(row);
        }
        var keys = new HBoxContainer(); keys.AddThemeConstantOverride("separation", 0); box.AddChild(keys); foreach (var (text, does) in new (string, Action)[] { ("Again", () => Again?.Invoke()), ("Another start", () => Another?.Invoke()), ("Leave", () => Leave?.Invoke()) }) { var b = SpaceHelp.Square(text, does); b.SizeFlagsHorizontal = SizeFlags.ExpandFill; keys.AddChild(b); }
        _card = SpaceHelp.Middle(box, () => Tall, true); _cardFrame = _card.GetChild<PanelContainer>(0); _card.Visible = false; AddChild(_card);
        static HBoxContainer Line(Color? side, string name, Color ink, string how, Color howInk, string done, Color doneInk)
        {
            var row = new HBoxContainer { CustomMinimumSize = new Vector2(0, 38) }; row.AddThemeConstantOverride("separation", 12); row.AddChild(new ColorRect { Color = side ?? Colors.Transparent, CustomMinimumSize = new Vector2(4, 0) });
            void Put(string text, Color c, float wide) { var l = Look.Words(text, Letters, c); if (wide > 0) { l.CustomMinimumSize = new Vector2(wide, 0); l.HorizontalAlignment = HorizontalAlignment.Right; } else l.SizeFlagsHorizontal = SizeFlags.ExpandFill; row.AddChild(l); }
            Put(name, ink, 0); Put(how, howInk, 300); Put(done, doneInk, 240); row.AddChild(new Control { CustomMinimumSize = new Vector2(4, 0) }); return row;
        }
        static MarginContainer Room(Control c, int above, int below) { var m = new MarginContainer(); m.AddThemeConstantOverride("margin_left", 16); m.AddThemeConstantOverride("margin_right", 16); m.AddThemeConstantOverride("margin_top", above); m.AddThemeConstantOverride("margin_bottom", below); m.AddChild(c); return m; }
    }
    const int CardWide = 740; // of the card at the end, in the letters' own pixels
    /// <summary>What a ship has done, for the card. Small ships that shoot the engines out of a big one do no damage to its hull, and are anything but harmless (68-camera-and-last-points, C1).</summary>
    string Done(int ship)
    {
        long damage = _dealt.GetValueOrDefault(ship) / 1000; int engines = _lamed.GetValueOrDefault(ship); string hits = engines == 0 ? "" : $"{engines} engine {(engines == 1 ? "hit" : "hits")}", much = damage.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
        return engines == 0 ? much : damage == 0 ? hits : $"{much}, {hits}";
    }
    /// <summary>The one thing that cost the battle, when the rules engine has counted one that lasted (68-camera-and-last-points, C2): a big enemy stood where the player's ship has few guns. Only on the card of a lost battle. rule: m7-space-battle §15.6</summary>
    string WhyLost(Rules.SpaceResult r)
    {
        if (r.Winner != 1 - Side || _host.Weak is not { } w || w.Ticks * 100 < _screen.WeakSideTellsMs) return null; string guns = w.Guns * 2 == w.Of ? "half its guns" : $"{w.Guns} of its {w.Of} guns";
        return $"The {_log.Ships[w.Enemy].Class} stood {(w.Behind ? "behind" : "beside")} your {_log.Ships[w.Ship].Class} for {Long(w.Ticks * SpaceLog.Tenth)}. {(w.Behind ? "Astern" : "To the side")} it has {guns}.";
    }
    static string Long(float seconds) { int s = (int)seconds; return s < 60 ? $"{s} s" : $"{s / 60} min {s % 60} s"; }

    // ---------------------------------------------------------------- the question mark

    bool _ranOn; Control _page; public bool Reading => _page != null; public Vector2 Question => _balance.Named("help")?.Box.GetCenter() ?? new Vector2(-1, -1);
    /// <summary>The controls, mouse and trackpad side by side. The battle waits while the player reads.</summary>
    public void ToggleControls()
    {
        if (Over) return; if (_page != null) { _page.QueueFree(); _page = null; GrabFocus(); _host.Paused = !_ranOn; Where(); return; } // it goes on if it was running when he opened the page
        _ranOn = !_host.Paused; _host.Paused = true; var keys = new HBoxContainer(); keys.AddThemeConstantOverride("separation", 0); foreach (var (text, does) in new (string, Action)[] { ("Back to the battle", ToggleControls), ("Again", () => Again?.Invoke()), ("Leave the battle", () => Leave?.Invoke()) }) { var b = SpaceHelp.Square(text, does); b.SizeFlagsHorizontal = SizeFlags.ExpandFill; keys.AddChild(b); }
        AddChild(_page = SpaceHelp.Middle(SpaceHelp.Controls(keys), () => Tall));
    }
}
