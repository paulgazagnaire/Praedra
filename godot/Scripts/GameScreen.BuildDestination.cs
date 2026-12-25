using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Construction;
using Praedra.Core.Economy;
using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer;

/// <summary>
/// Where a planet's yards send what they build (Paul 2026-12-20: "Add a Destination button on Construction yards tab, shipyards tab, and
/// training facilities tab in the infrastructure window... The new destination button will behave the same as designing a target system for
/// a mission"). The player had no clear way to build for another system while Sibyl did. The button waits for a click on the map, as a
/// mission's target does: the hovered system shows the trip or why it can't, a click on one of your systems picks it, a click on the
/// yard's own planet or Esc keeps the builds here. Each order then goes out with that destination. rule: m2-construction §Build order
/// (destination), §Completion and delivery; m6-supply-network §N-2 (3).
/// </summary>
public partial class GameScreen
{
    /// <summary>The destination picked for a planet's yards of one family; none = here.</summary>
    readonly Dictionary<(string Yard, YardFamily Family), string> _buildDest = new();
    /// <summary>The yards whose destination the map click picks, while it waits.</summary>
    (string Yard, YardFamily Family)? _pickDest;

    /// <summary>The yards' destination, or null (here). One that is no longer yours, or was harvested, is forgotten.</summary>
    string BuildDestOf(string yard, YardFamily fam)
    {
        if (!_buildDest.TryGetValue((yard, fam), out var d)) return null;
        if (d == yard || S.OwnerOf(d) != Me || S.Host.Economy.IsDestroyed(d)) { _buildDest.Remove((yard, fam)); return null; }
        return d;
    }

    /// <summary>A class of the family, to judge a destination by on the map (a facility, a ship, a regiment travel at their own speeds).</summary>
    string SampleClass(YardFamily fam) =>
        S.Host.Economy.Costs.Rows.Where(r => (Me == Side.Hand ? r.Hand : r.Collective) && r.Cost > 0 && Yards.BuiltBy(r.Category) == fam)
            .OrderBy(r => r.Category == ObjectCategory.CapitalShip || r.Category == ObjectCategory.Facility || r.Category == ObjectCategory.Regiment ? 0 : 1)
            .ThenBy(r => r.Name, StringComparer.Ordinal).Select(r => r.Name).FirstOrDefault();

    /// <summary>Why the yards cannot send to <paramref name="to"/> (plain words), or null with the days on the way.</summary>
    string DestWhy(string yard, YardFamily fam, string to, out int days)
    {
        days = 0;
        if (SampleClass(fam) is not string cls) return "these yards have nothing to build";
        var why = S.Host.Construction.CheckBuildDestination(Me, yard, cls, to, out days);
        return why == null ? null : GameSession.Why(why);
    }

    /// <summary>The Destination row under a yard cell's Build heading: the button, then where the builds go.</summary>
    Control DestinationRow(string yard, YardFamily fam)
    {
        var row = Boxed(new HBoxContainer(), 8);
        bool picking = _pickDest is { } p && p.Yard == yard && p.Family == fam;
        string dest = BuildDestOf(yard, fam);
        var btn = StepButton(picking ? "Cancel" : "Destination", picking ? "Stop picking: the builds stay as they are."
            : "Pick on the map the system of yours these yards build for, as a mission's target. Click this planet to keep them here.",
            () => { if (picking) CancelMove(); else StartDestPick(yard, fam); });
        Padded(btn);
        btn.SetMeta(UiTest.FullName, $"Destination {yard} {fam}");
        row.AddChild(btn);
        string words = picking ? "Click a system of yours on the map (Esc cancels)."
            : dest == null ? $"Built here, kept at {yard}."
            : DestWhy(yard, fam, dest, out int days) is string why ? $"Sent to {dest}: {why}."
            : $"Sent to {dest}, about {days} days on the way.";
        var l = Look.Words(words, 12, dest != null || picking ? Look.Text : Look.Muted);
        l.SizeFlagsVertical = SizeFlags.ShrinkCenter; l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        l.ClipText = true; l.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        l.TooltipText = words; l.MouseFilter = MouseFilterEnum.Stop;
        l.SetMeta(UiTest.FullName, $"Destination words {yard} {fam}");
        row.AddChild(l);
        if (dest != null && !picking)
        {
            var here = StepButton("Here", $"Keep what these yards build at {yard}.", () => { _buildDest.Remove((yard, fam)); MgRefreshSoon(); });
            Padded(here);
            here.SetMeta(UiTest.FullName, $"Destination here {yard} {fam}");
            row.AddChild(here);
        }
        return row;
    }

    /// <summary>A word button: 8 px either side of its word, as the frames' text buttons.</summary>
    static void Padded(Button b)
    {
        b.CustomMinimumSize = new Vector2(0, 24);
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
            if (b.GetThemeStylebox(state) is StyleBox box) { var c = (StyleBox)box.Duplicate(); c.ContentMarginLeft = 8; c.ContentMarginRight = 8; b.AddThemeStyleboxOverride(state, c); }
    }

    /// <summary>The game's save, with the screen's own notes in it (the yards' destinations; Paul 2026-12-20: inside the save, not beside it).</summary>
    internal string SaveText()
    {
        S.Host.ScreenNotes = ScreenSaveText();
        return S.SaveText();
    }

    /// <summary>The yards' destinations as the save keeps them (GameHost.ScreenNotes): one "yard, family, destination" per line, by yard.</summary>
    internal string ScreenSaveText() => string.Join("\n", _buildDest.OrderBy(kv => kv.Key.Yard, StringComparer.Ordinal).ThenBy(kv => kv.Key.Family)
        .Select(kv => $"dest\t{kv.Key.Yard}\t{kv.Key.Family}\t{kv.Value}")) + S.PlannedMark;

    /// <summary>The yards' destinations from a save (<see cref="ScreenSaveText"/>); a line it can't read, or a place no longer yours, is dropped.</summary>
    internal void RestoreScreen(string text)
    {
        _buildDest.Clear();
        foreach (var line in (text ?? "").Split('\n'))
        {
            var p = line.TrimEnd('\r').Split('\t');
            if (p.Length != 4 || p[0] != "dest" || !Enum.TryParse(p[2], out YardFamily fam)) continue;
            _buildDest[(p[1], fam)] = p[3];
            BuildDestOf(p[1], fam);   // forgets it if the place is gone or no longer yours
        }
        if (IsInsideTree()) MgRefreshSoon();
    }

    void StartDestPick(string yard, YardFamily fam)
    {
        CancelMove();
        _pickDest = (yard, fam);
        _view.PickMode = true;
        _mgLayer.Visible = true;   // as a mission's target: the windows stay
        _moveBanner = $"Destination for the {FamilyName(fam).ToLowerInvariant()} at {yard}: click a system of yours (Esc cancels)";
        MgRefreshSoon();
        RefreshTop();
    }

    void UpdateDestPreview()
    {
        if (_pickDest is not { } p) return;
        string head = $"Destination for the {FamilyName(p.Family).ToLowerInvariant()} at {p.Yard}";
        int h = _view.Hovered;
        if (h < 0) { _view.PathPreview = null; _moveBanner = $"{head}: click a system of yours (Esc cancels)"; RefreshTop(); return; }
        string to = G.Systems[h].Name;
        if (to == p.Yard) { _view.PathPreview = null; _moveBanner = $"{head}: {to}, here. Click to keep the builds here."; RefreshTop(); return; }
        if (DestWhy(p.Yard, p.Family, to, out int days) is string why) { _view.PathPreview = null; _moveBanner = $"{head}: {to}: {why}."; }
        else
        {
            var path = S.Host.Fleets.FindPath(p.Yard, to, S.Host.Construction.Params.UnratedDeliverySpeed);
            _view.PathPreview = path.Ok ? path.Names(G).Select(n => G.TryFindSystem(n, out int i) ? i : -1).Where(i => i >= 0).ToList() : null;
            _view.PathColor = Ui.You;
            _moveBanner = $"{head}: {to}, about {days} days on the way. Click to choose.";
        }
        RefreshTop();
    }

    void OnDestPicked(int idx)
    {
        if (_pickDest is not { } p) { CancelMove(); return; }
        string to = G.Systems[idx].Name;
        if (to == p.Yard) { _buildDest.Remove((p.Yard, p.Family)); CancelMove(); MgRefreshSoon(); return; }
        if (DestWhy(p.Yard, p.Family, to, out _) is string why) { Toast($"{to}: {why}."); return; }
        _buildDest[(p.Yard, p.Family)] = to;
        CancelMove();
        MgRefreshSoon();
    }

    /// <summary>The playtest's map click while a destination is picked.</summary>
    internal void PlayPickDestination(string system) { if (G.TryFindSystem(system, out int i)) OnDestPicked(i); }
    internal bool PickingDestination => _pickDest != null;
}
