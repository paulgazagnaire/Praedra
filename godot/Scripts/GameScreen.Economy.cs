using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Construction;
using Praedra.Core.Economy;

namespace PraedraViewer;

/// <summary>
/// The Refined and Upkeep cards (Paul 2026-11-29, thread Economy management; his picks 2026-11-30, "All A"): hovering Refined or Upkeep in
/// the top bar opens a card with everything that helps run the economy: a chart of the last 90 days and the 90 ahead, where the refined comes
/// from and goes, what is not made and why, the upkeep room and what the next scrap takes. A click keeps the card open under the bar (pick 1 A),
/// a second click closes it. The numbers are the core's (<see cref="EconomyForecast"/>, <see cref="EconomyHistory"/>,
/// <see cref="EconomyModule.RefinedBreakdownPer30Days"/>): the screen only lays them out. The build card's preview line and the days left
/// read the same forecast. Screens only.
/// </summary>
public partial class GameScreen
{
    enum EcoCard { None, Refined, Upkeep }

    EcoCard _ecoPinned;
    PanelContainer _ecoPin;
    (EcoCard, Praedra.Core.Setup.GameHost, int, int, long, int) _ecoPinKey;

    const int EcoW = EconomyChart.W;

    /// <summary>The refined in stock that, with none of your yards building, is worth a Needs-you line (Paul's pick 8 A: "over 1,000").
    /// DEFAULT, screen only.</summary>
    internal const int IdleRefinedAlert = 1000;

    // ---- the forecast, worked out once per day, order queue and advisor switch (it reads the side's own state only)

    EconomyOutlook _outlook;
    (Praedra.Core.Setup.GameHost Host, int Day, int Queued, long Next, bool Sibyl) _outlookKey;

    internal EconomyOutlook Forecast()
    {
        var key = (S.Host, S.Game.Day, S.Game.Queue.Count, S.Game.NextSequence, SibylBuilds);
        if (_outlook != null && key == _outlookKey) return _outlook;
        _outlookKey = key;
        return _outlook = RunForecast(null);
    }

    EconomyOutlook RunForecast(BuildPreview extra) =>
        EconomyForecast.Run(S.Host, S.Player, advisorBuilds: SibylBuilds, keptBusy: KeptBusy(), extra: extra);

    /// <summary>The construction yard sets between Sibyl's builds today: the forecast takes them as busy, as the Refined mark does (pick 4 A).</summary>
    IReadOnlyCollection<(string, YardFamily)> KeptBusy() =>
        (RefinedTrendNow().Waiting ?? Array.Empty<string>()).Select(w => (w, YardFamily.Construction)).ToList();

    // ---- the cells in the top bar

    /// <summary>A stock cell whose hover card is built when it shows (the card reads the forecast). Its plain words stay as the fallback.</summary>
    public partial class TipBox : HBoxContainer
    {
        public Func<Control> Make;
        public override Control _MakeCustomTooltip(string forText) => Make?.Invoke();
    }

    void WireEcoCell(Control cell, EcoCard kind)
    {
        if (cell is TipBox t) t.Make = () => _ecoPinned == kind ? Look.Words("Click to close.", 16, Look.Soft) : EcoCardOf(kind, pinned: false);
        cell.MouseDefaultCursorShape = CursorShape.PointingHand;
        cell.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) ToggleEcoPin(kind);
        };
    }

    void ToggleEcoPin(EcoCard kind)
    {
        _ecoPinned = _ecoPinned == kind ? EcoCard.None : kind;
        RefreshEcoPin();
    }

    /// <summary>The card kept open under the bar, below its cell; rebuilt with the bar (each day).</summary>
    void RefreshEcoPin()
    {
        if (_ecoPinned == EcoCard.None)
        {
            if (_ecoPin != null) _ecoPin.Visible = false;
            return;
        }
        if (_ecoPin == null)
        {
            _ecoPin = new PanelContainer { Name = "EconomyCard", MouseFilter = MouseFilterEnum.Stop };
            _ecoPin.AddThemeStyleboxOverride("panel", Ui.WindowBox(10, 8));
            _ecoPin.SetMeta(UiTest.FullName, "Economy card");
            AddChild(_ecoPin);
            if (_noteLayer != null && _noteLayer.GetParent() == this) MoveChild(_ecoPin, _noteLayer.GetIndex());   // under the notes and dialogs
        }
        var key = (_ecoPinned, S.Host, S.Game.Day, S.Game.Queue.Count, S.Game.NextSequence, S.Host.Economy.Refined(S.Player));
        if (_ecoPin.Visible && key == _ecoPinKey) return;   // nothing it shows has changed
        _ecoPinKey = key;
        foreach (var c in _ecoPin.GetChildren()) c.QueueFree();
        _ecoPin.AddChild(EcoCardOf(_ecoPinned, pinned: true));
        var cell = _ecoPinned == EcoCard.Refined ? _refinedCell : _upkeepCell;
        float x = cell.GetGlobalRect().Position.X - 10;
        float w = EcoW + 22, right = GetViewportRect().Size.X - 8;
        float left = Math.Max(8, Math.Min(x, right - w)), top = BarBoxH + 4;
        // never over the Needs-you pill: below it when the two would meet
        if (_pill != null && _pill.IsVisibleInTree())
        {
            var pr = _pill.GetGlobalRect();
            if (pr.Position.X < left + w && pr.End.X > left) top = Math.Max(top, pr.End.Y + 6);
        }
        _ecoPin.Position = new Vector2(left, top);
        _ecoPin.Size = Vector2.Zero;   // fit the card
        _ecoPin.Visible = true;
    }

    /// <summary>For a screenshot: keep the Refined or Upkeep card open (--ecocard Refined).</summary>
    public void ShotEcoCard(string which)
    {
        PlayRefresh();
        _ecoPinned = string.Equals(which, "Upkeep", StringComparison.OrdinalIgnoreCase) ? EcoCard.Upkeep : EcoCard.Refined;
        RefreshEcoPin();
    }

    /// <summary>Playtest: the words of the Refined or Upkeep card as its hover would show them.</summary>
    internal string EcoCardText(string which)
    {
        var card = which == "Upkeep" ? UpkeepCard(false) : RefinedCard(false);
        string text = LabelsIn(card);
        card.Free();
        return text;
    }

    /// <summary>Playtest: a click on the Refined or Upkeep cell, and whether a card is kept open after it.</summary>
    internal bool ClickEcoCell(string which)
    {
        ToggleEcoPin(which == "Upkeep" ? EcoCard.Upkeep : EcoCard.Refined);
        return _ecoPin != null && _ecoPin.Visible;
    }

    /// <summary>For a screenshot: Sibyl's two switches on (--sibyl), so the days after build as she would.</summary>
    public void ShotSibylOn()
    {
        if (!S.HasAdvisor) return;
        foreach (var job in new[] { Praedra.Core.AI.SibylJob.ManageProduction, Praedra.Core.AI.SibylJob.ManageGarrisons })
            if (!S.Advisor.IsOn(job)) S.Advisor.Submit(job, true);
    }

    /// <summary>For a screenshot: a build order (--build Charter Shipyard Mandate 4), given now.</summary>
    public void ShotBuild(string system, string family, string cls, int count)
    {
        if (!Enum.TryParse(family, true, out YardFamily fam)) { GD.PrintErr("no yard family " + family); return; }
        S.Host.Construction.SubmitBuild(S.Player, system, fam, cls, count);
    }

    Control EcoCardOf(EcoCard kind, bool pinned) => kind == EcoCard.Upkeep ? UpkeepCard(pinned) : RefinedCard(pinned);

    // ---- the Refined card

    internal Control RefinedCard(bool pinned)
    {
        var eco = S.Host.Economy;
        var side = S.Player;
        var f = Forecast();
        var trend = RefinedTrendNow();
        var br = eco.RefinedBreakdownPer30Days(side);
        int refined = eco.Refined(side), today = S.Game.Day, use = trend.Mine + trend.Hers;
        var v = EcoBox("Refined card");

        var (wayWord, wayCol) = trend.Way switch
        {
            RefinedWay.Falling => ("Falling", Ui.Danger),
            RefinedWay.Rising => ("Rising", Ui.Good),
            _ => (use == 0 && trend.Made == 0 ? "Idle" : "Steady", Look.Muted),
        };
        v.AddChild(EcoHead("REFINED", refined.ToString(), wayWord, wayCol));

        // the one line that matters most: do the yards run short, and when
        int waitingNow = S.Host.Construction.RefinedLine(side).Count;
        string status; Color statusCol;
        if (waitingNow > 0) { status = $"{Ui.Count(waitingNow, "yard is", "yards are")} waiting for refined now."; statusCol = Ui.Danger; }
        else if (f.YardsWaitFrom is int w) { status = $"Your yards start to wait on day {w}, in {Ui.Count(w - today, "day", "days")}."; statusCol = Ui.Warn; }
        else if (f.Sets.Count > 0) { status = $"Enough refined for every build you have ordered, to day {today + EconomyForecast.Horizon}."; statusCol = Ui.Good; }
        else if (refined >= IdleRefinedAlert) { status = $"None of your yards is building: {refined} refined unused."; statusCol = Ui.Warn; }
        else { status = "None of your yards is building."; statusCol = Look.Muted; }
        v.AddChild(EcoWords(status, statusCol));

        var hist = S.Host.History.Of(side);
        var chart = new EconomyChart
        {
            Today = today,
            Past = hist.Where(d => d.D > today - EconomyForecast.Horizon && d.D <= today).Select(d => new EconomyChart.Day(d.D, d.R, d.M * 100, d.U * 100, d.C)).ToList(),
            Ahead = f.Days.Select(d => new EconomyChart.Day(d.Day, d.Refined, d.MadeHundredths, d.UsedHundredths, d.Capacity)).ToList(),
            WaitDay = waitingNow > 0 ? null : f.YardsWaitFrom,
            Pins = f.Arrivals.Where(a => a.Kind == FacilityKind.Refinery).Select(a => (a.Day, "refinery")).ToList(),
        };
        v.AddChild(chart);
        v.AddChild(EcoSmall("Line: stock, dashed ahead. Bars: made up, used down."));

        // MADE
        int w30 = RefinedFlow.WindowDays;
        var made = EcoSection(v, "MADE", $"+{trend.Made}", $"every {w30} days");
        EcoRow(made, $"{Ui.Count(br.Refineries, "refinery", "refineries")} now", $"+{trend.Made}", trend.RawShort ? "short of raw: build mines" : "");
        var refs = f.Arrivals.Where(a => a.Kind == FacilityKind.Refinery).ToList();
        var mines = f.Arrivals.Where(a => a.Kind == FacilityKind.Mine).ToList();
        if (refs.Count > 0 || mines.Count > 0)
        {
            int gain = f.MadeLaterPer30 - trend.Made;
            string name = refs.Count > 0 ? $"{Ui.Count(refs.Count, "refinery", "refineries")}" + (mines.Count > 0 ? $", {Ui.Count(mines.Count, "mine", "mines")}" : "") : Ui.Count(mines.Count, "mine", "mines");
            int last = f.Arrivals.Max(a => a.Day);
            EcoRow(made, name + " coming", gain >= 0 ? $"+{gain}" : gain.ToString(),
                gain <= 0 && refs.Count > 0 ? $"all by day {last}, but raw is short" : $"all standing by day {last}");
        }

        // USED, yard set by yard set
        var used = EcoSection(v, "USED", use > 0 ? $"-{use}" : "0", $"every {w30} days");
        string sibyl = AdvisorName ?? "your advisor";
        var sets = f.Sets.OrderByDescending(s => s.UsePer30).ThenBy(s => s.System, StringComparer.Ordinal).ToList();
        foreach (var s in sets.Take(6))
        {
            string note = s.KeptBusy ? $"{sibyl} keeps it busy"
                : s.DoneDay == 0 ? $"busy past day {today + EconomyForecast.Horizon}"
                : s.DoneDayIfPlenty > 0 && s.DoneDayIfPlenty < s.DoneDay ? $"done day {s.DoneDay}, not {s.DoneDayIfPlenty}"
                : $"done day {s.DoneDay}";
            EcoRow(used, $"{FamilyName(s.Family)} at {s.System}", $"-{s.UsePer30}", note,
                s.DoneDayIfPlenty > 0 && s.DoneDayIfPlenty < s.DoneDay ? Ui.Warn : (Color?)null);
        }
        if (sets.Count > 6) EcoRow(used, $"{sets.Count - 6} more", $"-{sets.Skip(6).Sum(s => s.UsePer30)}", "");
        if (sets.Count == 0) EcoRow(used, "No yard is building", "", "");

        // NOT MADE: what the refineries could make, and what each cause takes off it (pick 5 A)
        var lost = EcoSection(v, "NOT MADE", "", $"you could make {br.Ideal}");
        bool any = false;
        void Lost(int n, string what, string why) { if (n <= 0) return; any = true; EcoRow(lost, what, $"-{n}", why); }
        Lost(br.Load, "Upkeep load", "slower cycles");
        Lost(br.Support, "Low support", br.LowSupport.Count == 0 ? "" : br.LowSupport.Count == 1 ? br.LowSupport[0] : $"{br.LowSupport[0]} and {br.LowSupport.Count - 1} more");
        Lost(br.Smuggled, "Smuggled away", "");
        Lost(br.Suspended, "Blockade or uprising", "those refineries stopped");
        Lost(br.Raw, "Waiting for raw", "build mines");
        if (!any) EcoRow(lost, "Nothing lost", "", "");

        // what a short stock costs the builds already ordered (the plenty walk)
        int delay = f.Units.Count == 0 ? 0 : f.Units.Max(u => u.Day - u.DayIfPlenty);
        if (delay > 0) v.AddChild(EcoWords($"Short of refined, your builds finish up to {Ui.Count(delay, "day", "days")} late.", Ui.Warn));
        v.AddChild(EcoSmall(EcoFoot(pinned, "Refined")));
        return v;
    }

    // ---- the Upkeep card

    internal Control UpkeepCard(bool pinned)
    {
        var eco = S.Host.Economy;
        var side = S.Player;
        var f = Forecast();
        int load = eco.Load(side), cap = eco.Capacity(side), today = S.Game.Day, free = cap - load;
        var v = EcoBox("Upkeep card");
        bool over = load > cap, near = !over && cap > 0 && load * 10 >= cap * 9;
        bool tollsOnly = over && load <= eco.ScrapCapacity(side);   // red means units get scrapped; a toll-only overdraft never scraps (rule: m6-lane-tolls §T-6)
        int pct = cap <= 0 ? 100 : load * 100 / cap;
        v.AddChild(EcoHead("UPKEEP", $"{load} / {cap}", over ? "Over" : near ? "Near the limit" : "", over && !tollsOnly ? Ui.Danger : Ui.Warn));

        if (tollsOnly)
        {
            // over only because toll room fell (a raid or a lost stop): new builds wait, nothing is scrapped (rule: m6-lane-tolls §T-6)
            v.AddChild(EcoWords($"Over the limit by {load - cap}: your toll room fell. New builds wait until you are back under it; nothing is scrapped for lost tolls.", Ui.Warn));
        }
        else if (over)
        {
            string next = NextScrapWords();
            v.AddChild(EcoWords($"Over the limit by {load - cap}." + (next != null ? " " + next : ""), Ui.Danger));
        }
        else
        {
            string more = "";
            if (f.CapacityLater > f.CapacityNow)
            {
                var day = f.Days.FirstOrDefault(d => d.Capacity >= f.CapacityLater)?.Day;
                more = $" +{f.CapacityLater - f.CapacityNow} room" + (day is int dd ? $" by day {dd}" : " once paired");
            }
            v.AddChild(EcoWords($"{free} free, {pct}% full.{more}", near ? Ui.Warn : Look.Text));
        }

        var hist = S.Host.History.Of(side);
        v.AddChild(new EconomyChart
        {
            Upkeep = true,
            Today = today,
            Past = hist.Where(d => d.D > today - EconomyForecast.Horizon && d.D <= today).Select(d => new EconomyChart.Day(d.D, d.L, 0, 0, d.C)).ToList(),
            Ahead = f.Days.Select(d => new EconomyChart.Day(d.Day, d.Load, 0, 0, d.Capacity)).ToList(),
        });
        v.AddChild(EcoSmall("Line: used. Stepped: the limit. Green: room; red: over."));

        // USED by kind, as a stacked bar and rows
        var (troops, ships, buildings, ordered) = eco.LoadBreakdown(side);
        var usedBox = EcoSection(v, "USED", load.ToString(), $"of {cap}");
        var stack = EcoStack(new[] { (ships, Ui.You), (troops, Look.Text), (buildings, Look.Soft), (ordered, Look.Dim) }, Math.Max(cap, load));
        v.AddChild(stack);
        v.MoveChild(stack, usedBox.GetIndex());   // the bar under the title, over its rows
        EcoRow(usedBox, "Ships and squadrons", ships.ToString(), "", swatch: Ui.You);
        EcoRow(usedBox, "Regiments, special forces", troops.ToString(), "", swatch: Look.Text);
        EcoRow(usedBox, "Buildings", buildings.ToString(), "", swatch: Look.Soft);
        if (ordered > 0) EcoRow(usedBox, "Ordered, not built yet", ordered.ToString(), "counts from the order", swatch: Look.Dim);
        if (cap > load) EcoRow(usedBox, "Free", (cap - load).ToString(), "", swatch: Look.Line);

        // LIMIT: what gives it, and what is coming
        var (m, r) = eco.CapacityCounts(side);
        int per = eco.Params.CapacityPerFacility, pairs = Math.Min(m, r);
        var limit = EcoSection(v, "LIMIT", cap.ToString(), $"{per} per mine-and-refinery pair");
        EcoRow(limit, $"{Ui.Count(m, "mine", "mines")}, {Ui.Count(r, "refinery", "refineries")}", (pairs * per).ToString(),
            m != r ? $"{Ui.Count(pairs, "pair", "pairs")}; {Ui.Count(Math.Abs(m - r), m > r ? "mine" : "refinery", m > r ? "mines" : "refineries")} unpaired: +0"
                : Ui.Count(pairs, "pair", "pairs"));
        // lane tolls: the player's own toll room only; the enemy's is never shown (rule: m6-lane-tolls §T-7)
        if (S.Host.Tolls.LaneTolls)
        {
            int toll = eco.TollRoom(side), paying = S.Host.Tolls.PayingLinks(side).Count, cutLinks = S.Host.Tolls.CutLinks(side).Count;
            // the note column is narrow (about 24 letters): the cut count must fit, it is what you need during a raid
            EcoRow(limit, "Great-route tolls", toll.ToString(),
                cutLinks > 0 ? $"{paying} pay, {cutLinks} cut by raiders" : Ui.Count(paying, "link pays", "links pay"), cutLinks > 0 ? Ui.Warn : null);
        }
        int comingM = f.Arrivals.Count(a => a.Kind == FacilityKind.Mine), comingR = f.Arrivals.Count(a => a.Kind == FacilityKind.Refinery);
        if (comingM + comingR > 0)
            EcoRow(limit, "Coming: " + string.Join(", ", new[] { comingM > 0 ? Ui.Count(comingM, "mine", "mines") : null, comingR > 0 ? Ui.Count(comingR, "refinery", "refineries") : null }.Where(x => x != null)),
                $"+{f.CapacityLater - f.CapacityNow}", f.CapacityLater == f.CapacityNow ? $"needs {(comingM > comingR ? "refineries" : "mines")} to pair" : "");

        // the brake: what a full upkeep costs the mines and refineries (rule: m2-mines-refineries-pools §Cycle length)
        var p = eco.Params;
        int share = cap <= 0 ? p.CapacityPerFacility : Math.Min(p.CapacityPerFacility, load * p.CapacityPerFacility / cap);
        int freeCycle = EconomyModule.CycleDays(p, 100, 0), nowCycle = EconomyModule.CycleDays(p, 100, share);
        EcoSection(v, "WHAT IT COSTS YOU", "", "");
        v.AddChild(EcoWords(nowCycle > freeCycle
            ? $"At this upkeep a mine or refinery cycle takes {Ui.Count(nowCycle, "day", "days")}, not {freeCycle}: about {100 - freeCycle * 100 / nowCycle}% less refined."
            : $"A cycle takes {Ui.Count(nowCycle, "day", "days")}: your upkeep does not slow your mines and refineries yet.", Look.Text));
        if (!over && NextScrapWords(ifOver: false) is string pick)
            v.AddChild(EcoSmall("If you go over: " + pick));
        v.AddChild(EcoSmall(EcoFoot(pinned, "Upkeep")));
        return v;
    }

    /// <summary>What the game would scrap if it fired today, and when it next fires: the core's own pick (InfrastructureFirst, with the capital's
    /// defences last, or whichever order is on), never a guess; null under Classic's random pick. Worded as today's pick, since the victim can
    /// change before the day: what you build, scrap or move counts, and a unit in transit is scrapped only on arrival (Dev lead on #470).
    /// rule: m2-maintenance §Overdraft and autoscrap.</summary>
    internal string NextScrapWords(bool ifOver = true)
    {
        var eco = S.Host.Economy;
        var picks = eco.NextAutoscrapPicks(S.Player);
        if (picks.Count == 0) return null;
        static string One(EconObject o) => o.System != null ? $"{o.Class} at {o.System}" : o.Class;
        // SpareRegimentsAtOnce: one firing takes every spare regiment it needs, so name them all (Dev lead on #498)
        string what = picks.Count == 1 ? One(picks[0]) : $"{picks.Count} spare regiments ({string.Join(", ", picks.Select(One))})";
        if (!ifOver) return $"as things stand today, the game would scrap {what} first.";
        int? days = eco.DaysToNextAutoscrap(S.Player, S.Game.Day);
        string when = days is int d ? $"Next scrap in {Ui.Count(d, "day", "days")}" : "Next scrap";
        return $"{when}: if it fired today, it would take {what}.";
    }

    // ---- lane tolls on the map: the player's paying links, worked out once per day (rule: m6-lane-tolls §T-7)

    HashSet<Praedra.Core.Map.Lane> _payingLanes;
    (Praedra.Core.Setup.GameHost, int) _payingKey;

    bool IsPayingLane(Praedra.Core.Map.Lane lane)
    {
        if (S?.Host == null) return false;
        var key = (S.Host, S.Game.Day);
        if (_payingLanes == null || key != _payingKey)
        {
            _payingKey = key;
            _payingLanes = S.Host.Tolls.PayingLinks(S.Player).Select(l => G.FindLane(l.A, l.B)).Where(l => l != null).ToHashSet();
        }
        return _payingLanes.Contains(lane);
    }

    static string EcoFoot(bool pinned, string name) => pinned ? $"Click {name} again to close." : $"Click {name} to keep this open.";

    // ---- the build card's preview line (pick 7 A)

    /// <summary>What ordering <paramref name="count"/> of <paramref name="cls"/> here does to the economy: upkeep after, refined it adds
    /// (a mine or refinery), and whether the yards would start to wait sooner. Worked out when the card shows.</summary>
    internal string BuildPreviewWords(string system, YardFamily family, string cls, int count, string destination)
    {
        var eco = S.Host.Economy;
        if (!eco.Costs.TryGet(cls, out var row) || count <= 0) return null;
        var now = Forecast();
        var after = RunForecast(new BuildPreview(system, family, cls, count, destination));
        int load = eco.Load(S.Player), cap = eco.Capacity(S.Player), add = row.Maintenance * count;
        var parts = new List<string> { $"Upkeep {load + add} of {cap} after this order" + (add > 0 ? $" (+{add})." : ".") };
        int gain = after.MadeLaterPer30 - now.MadeLaterPer30, room = after.CapacityLater - now.CapacityLater;
        if (gain > 0) parts.Add($"Refined +{gain} every {RefinedFlow.WindowDays} days once it stands.");
        if (room > 0) parts.Add($"Upkeep limit +{room} once it stands.");
        else if (row.Category == ObjectCategory.Facility && FacilityKinds.TryParse(cls, out var k) && (k == FacilityKind.Mine || k == FacilityKind.Refinery))
            parts.Add($"No more upkeep room until it has a {(k == FacilityKind.Mine ? "refinery" : "mine")} to pair with.");
        if (after.YardsWaitFrom is int w && (now.YardsWaitFrom is not int w0 || w < w0))
            parts.Add($"Your yards would start to wait for refined on day {w}.");
        else if (now.YardsWaitFrom == null) parts.Add("Your refined covers it.");
        var mine = after.Units.Where(u => u.Id < 0 && !now.Units.Any(n => n.Id == u.Id)).ToList();
        if (mine.Count < count) parts.Add($"{(count == 1 ? "Done" : "The last one done")} after day {S.Game.Day + EconomyForecast.Horizon}.");
        else parts.Add($"{(count == 1 ? "Done" : "All done")} about day {mine.Max(u => u.Day)}" + (mine.Max(u => u.Day - u.DayIfPlenty) is int late and > 0 ? $", {Ui.Count(late, "day", "days")} late for refined." : "."));
        return string.Join(" ", parts);
    }

    /// <summary>The days the forecast adds to a unit's build for lack of refined (0 when the refined is there, or the unit is past the forecast).</summary>
    internal int RefinedDelayOf(int objectId, out bool pastForecast)
    {
        var f = Forecast();
        var u = f.Units.FirstOrDefault(x => x.Id == objectId);
        pastForecast = u == null;
        return u == null ? 0 : Math.Max(0, u.Day - u.DayIfPlenty);
    }

    // ---- the card's parts

    static VBoxContainer EcoBox(string name)
    {
        var v = new VBoxContainer { CustomMinimumSize = new Vector2(EcoW, 0), MouseFilter = MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", 6);
        v.SetMeta(UiTest.FullName, name);
        return v;
    }

    static Control EcoHead(string name, string value, string way, Color wayCol)
    {
        var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        h.AddThemeConstantOverride("separation", 10);
        var n = Look.Words(name, 16, Look.Muted);
        n.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        h.AddChild(n);
        var val = Look.Words(value, 24, Look.Text);
        h.AddChild(val);
        var gap = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        h.AddChild(gap);
        var w = Look.Words(way, 16, wayCol);
        w.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        h.AddChild(w);
        return h;
    }

    /// <summary>A section title with its total and a quiet note, then a grid for its rows (name, value, note).</summary>
    static GridContainer EcoSection(VBoxContainer v, string title, string total, string note)
    {
        var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        h.AddThemeConstantOverride("separation", 8);
        h.AddChild(Look.Words(title, 16, Look.Muted));
        if (total.Length > 0) h.AddChild(Look.Words(total, 16, Look.Text));
        if (note.Length > 0) h.AddChild(Look.Words(note, 16, Look.Soft));
        var top = new Control { CustomMinimumSize = new Vector2(0, 2), MouseFilter = MouseFilterEnum.Ignore };
        v.AddChild(top);
        v.AddChild(h);
        var g = new GridContainer { Columns = 3, MouseFilter = MouseFilterEnum.Ignore };
        g.AddThemeConstantOverride("h_separation", 10);
        g.AddThemeConstantOverride("v_separation", 0);
        v.AddChild(g);
        return g;
    }

    static void EcoRow(GridContainer g, string name, string value, string note, Color? noteCol = null, Color? swatch = null)
    {
        var n = Look.Words(name, 16, Look.Text);
        n.ClipText = true;
        n.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var cell = new HBoxContainer { CustomMinimumSize = new Vector2(196, 0), MouseFilter = MouseFilterEnum.Ignore };
        cell.AddThemeConstantOverride("separation", 6);
        if (swatch is Color sw)
        {
            var dot = new ColorRect { Color = sw, CustomMinimumSize = new Vector2(8, 8), MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            cell.AddChild(dot);
        }
        cell.AddChild(n);
        g.AddChild(cell);
        var val = Look.Words(value, 16, Look.Text);
        val.HorizontalAlignment = HorizontalAlignment.Right;
        val.CustomMinimumSize = new Vector2(44, 0);
        g.AddChild(val);
        var no = Look.Words(note, 16, noteCol ?? Look.Soft);
        no.CustomMinimumSize = new Vector2(EcoW - 196 - 44 - 20, 0);
        no.ClipText = true;
        g.AddChild(no);
    }

    /// <summary>A thin bar of the parts of the upkeep used, against the limit (or the load, when over).</summary>
    static Control EcoStack(IReadOnlyList<(int N, Color Col)> parts, int whole)
    {
        var bar = new HBoxContainer { CustomMinimumSize = new Vector2(EcoW, 6), MouseFilter = MouseFilterEnum.Ignore };
        bar.AddThemeConstantOverride("separation", 0);
        int used = 0;
        foreach (var (n, col) in parts)
        {
            if (n <= 0) continue;
            int px = Math.Max(1, n * EcoW / Math.Max(1, whole));
            used += px;
            bar.AddChild(new ColorRect { Color = col, CustomMinimumSize = new Vector2(px, 6), MouseFilter = MouseFilterEnum.Ignore });
        }
        if (used < EcoW) bar.AddChild(new ColorRect { Color = Look.Line, CustomMinimumSize = new Vector2(EcoW - used, 6), MouseFilter = MouseFilterEnum.Ignore });
        return bar;
    }

    static Label EcoWords(string text, Color col)
    {
        var l = Look.Words(text, 16, col);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.CustomMinimumSize = new Vector2(EcoW, 0);
        return l;
    }

    static Label EcoSmall(string text) => EcoWords(text, Look.Soft);
}
