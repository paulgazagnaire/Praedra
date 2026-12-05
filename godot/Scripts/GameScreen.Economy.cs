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
/// read the same forecast. Laid out as a ledger (Paul 2026-12-05: "Revamp the upkeep and refined cards using the unslop skill. It feels very
/// vibe designed"): the answer under the head, then sections whose signed numbers stand in one column at the right and add up (could make,
/// not made, made, used, the head's net); a note follows its name and wraps, never cut; colour only for trouble. Screens only.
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
        int refined = eco.Refined(side), today = S.Game.Day, w30 = RefinedFlow.WindowDays;
        var v = EcoBox("Refined card");
        // the yard sets as the forecast walks them, so USED is the sum of its own rows (an order given today counts at once, as its row does)
        var sets = f.Sets.OrderByDescending(s => s.UsePer30).ThenBy(s => s.System, StringComparer.Ordinal).ToList();
        int use = sets.Sum(s => s.UsePer30);

        // the head: the stock, and the net of the ledger below (made minus used), so the head and the sections add up
        v.AddChild(EcoHead("REFINED", refined.ToString(), "", trend.Made == 0 && use == 0 ? "" : $"{Signed(trend.Made - use)} every {w30} days"));

        // the answer: do the yards run short, and when; what it costs the builds. Colour only when there is something to do.
        // The line holds yards; the card counts the builds (a world's yards of one family) that wait, as its USED rows show them.
        var line = S.Host.Construction.RefinedLine(side);
        int waitingNow = line.Count;
        var waitingSets = new HashSet<(string, YardFamily)>();
        foreach (int id in line)
            if (eco.Find(id) is { } yard && yard.System != null && FacilityKinds.TryParse(yard.Class, out var yk) && FacilityKinds.IsYard(yk))
                waitingSets.Add((yard.System, Yards.FamilyOf(yk)));
        int delay = f.Units.Count == 0 ? 0 : f.Units.Max(u => u.Day - u.DayIfPlenty);
        string late = delay > 0 ? $" Builds finish up to {Ui.Count(delay, "day", "days")} late." : "";
        string answer; Color answerCol;
        if (waitingNow > 0)
        {
            answer = (waitingSets.Count > 0 ? $"{Ui.Count(waitingSets.Count, "build is", "builds are")} waiting for refined now." : "Your yards are waiting for refined now.") + late;
            answerCol = Ui.Danger;
        }
        else if (f.YardsWaitFrom is int w) { answer = $"Your yards start to wait on day {w}, in {Ui.Count(w - today, "day", "days")}." + late; answerCol = Ui.Warn; }
        // with no wait in the forecast every set gets all it asks for, so delay is 0 here today (EconomyForecast's walk); the late words stay
        // in case the walk changes, so the sentence never hides a delay (Ponytail on #521)
        else if (f.Sets.Count > 0) { answer = $"Your yards won't wait for refined in the next {EconomyForecast.Horizon} days." + late; answerCol = delay > 0 ? Ui.Warn : Look.Text; }
        else if (refined >= IdleRefinedAlert) { answer = $"None of your yards is building: {refined} refined unused."; answerCol = Ui.Warn; }
        else { answer = "None of your yards is building."; answerCol = Look.Text; }
        v.AddChild(EcoWords(answer, answerCol));

        EcoGap(v, 10);
        var hist = S.Host.History.Of(side);
        v.AddChild(new EconomyChart
        {
            Today = today,
            Past = hist.Where(d => d.D > today - EconomyForecast.Horizon && d.D <= today).Select(d => new EconomyChart.Day(d.D, d.R, d.M * 100, d.U * 100, d.C)).ToList(),
            Ahead = f.Days.Select(d => new EconomyChart.Day(d.Day, d.Refined, d.MadeHundredths, d.UsedHundredths, d.Capacity)).ToList(),
            WaitDay = waitingNow > 0 ? null : f.YardsWaitFrom,
            Pins = f.Arrivals.Where(a => a.Kind == FacilityKind.Refinery).Select(a => (a.Day, "refinery")).ToList(),
        });

        // MADE as a ledger: what the refineries could make at full pace, less what each cause takes off it (the NOT MADE rows, pick 5 A), so
        // the rows add up to the title's number and the titles to the head's net (neighbour test 2026-12-05: a NOT MADE total in the same
        // column read as a third flow). The core's rows add up exactly (EconomyModule.RefinedBreakdownPer30Days).
        var lost = new List<(int N, string What, string Why)>
        {
            (br.Load, "Upkeep load", "slower cycles"),
            (br.Support, "Low support", br.LowSupport.Count == 0 ? "" : br.LowSupport.Count == 1 ? br.LowSupport[0] : $"{br.LowSupport[0]} and {br.LowSupport.Count - 1} more"),
            (br.Smuggled, "Smuggled away", ""),
            (br.Suspended, "Blockade or uprising", "those refineries stopped"),
            (br.Raw, "Waiting for raw", "build mines"),
        };
        lost.RemoveAll(x => x.N <= 0);
        EcoTitle(v, "MADE", "", Signed(trend.Made));
        string refineries = Ui.Count(br.Refineries, "refinery", "refineries") + " at full pace";
        string rawNote = trend.RawShort && br.Raw <= 0 ? "short of raw: build mines" : "";
        if (lost.Count == 0) EcoLine(v, refineries, rawNote, "");
        else
        {
            EcoLine(v, refineries, rawNote, br.Ideal.ToString());
            foreach (var (n, what, why) in lost) EcoLine(v, what, why, Signed(-n));
        }
        // the refineries and mines being built: a sentence, not a line of the column, since they are not made yet
        var refs = f.Arrivals.Where(a => a.Kind == FacilityKind.Refinery).ToList();
        var mines = f.Arrivals.Where(a => a.Kind == FacilityKind.Mine).ToList();
        if (refs.Count > 0 || mines.Count > 0)
        {
            int gain = f.MadeLaterPer30 - trend.Made;
            string name = refs.Count > 0 ? Ui.Count(refs.Count, "refinery", "refineries") + (mines.Count > 0 ? $" and {Ui.Count(mines.Count, "mine", "mines")}" : "") : Ui.Count(mines.Count, "mine", "mines");
            int last = f.Arrivals.Max(a => a.Day);
            EcoGap(v, 4);
            v.AddChild(EcoWords(gain > 0 ? $"{name} coming: {Signed(gain)} every {w30} days once all stand, by day {last}."
                : refs.Count > 0 ? $"{name} coming by day {last}, but raw is short: they add nothing until you build mines."
                : $"{name} coming by day {last}.", Look.Muted));
        }

        // USED, yard set by yard set; a set waiting in the refined line says so, in the answer's red
        EcoTitle(v, "USED", "", Signed(-use));
        string sibyl = AdvisorName ?? "your advisor";
        foreach (var s in sets.Take(6))
        {
            bool waiting = waitingSets.Contains((s.System, s.Family));
            // amber only on the words that say the delay: a set Sibyl keeps busy has no end day to be late on
            bool slowed = !s.KeptBusy && s.DoneDay != 0 && s.DoneDayIfPlenty > 0 && s.DoneDayIfPlenty < s.DoneDay;
            string note = waiting ? "waiting for refined"
                : s.KeptBusy ? $"{sibyl} keeps it busy"
                : s.DoneDay == 0 ? $"busy past day {today + EconomyForecast.Horizon}"
                : slowed ? $"done day {s.DoneDay}, not {s.DoneDayIfPlenty}"
                : $"done day {s.DoneDay}";
            EcoLine(v, $"{FamilyName(s.Family)} at {s.System}", note, Signed(-s.UsePer30), waiting ? Ui.Danger : slowed ? Ui.Warn : null);
        }
        if (sets.Count > 6) EcoLine(v, $"{sets.Count - 6} more", "", Signed(-sets.Skip(6).Sum(s => s.UsePer30)));
        if (sets.Count == 0) EcoLine(v, "No yard is building", "", "");

        if (!pinned) EcoHint(v);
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
        v.AddChild(EcoHead("UPKEEP", load.ToString(), $"/ {cap}", over ? "Over" : near ? "Near the limit" : "", over && !tollsOnly ? Ui.Danger : Ui.Warn));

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
                more = $" +{f.CapacityLater - f.CapacityNow} room" + (day is int dd ? $" by day {dd}." : " once paired.");
            }
            v.AddChild(EcoWords($"{free} free, {pct}% full.{more}", near ? Ui.Warn : Look.Text));
        }

        EcoGap(v, 10);
        var hist = S.Host.History.Of(side);
        v.AddChild(new EconomyChart
        {
            Upkeep = true,
            Today = today,
            Past = hist.Where(d => d.D > today - EconomyForecast.Horizon && d.D <= today).Select(d => new EconomyChart.Day(d.D, d.L, 0, 0, d.C)).ToList(),
            Ahead = f.Days.Select(d => new EconomyChart.Day(d.Day, d.Load, 0, 0, d.Capacity)).ToList(),
        });

        // USED by kind; the rows add up to the head's first number
        var (troops, ships, buildings, ordered) = eco.LoadBreakdown(side);
        EcoTitle(v, "USED", "", load.ToString());
        EcoLine(v, "Ships and squadrons", "", ships.ToString());
        EcoLine(v, "Regiments, special forces", "", troops.ToString());
        EcoLine(v, "Buildings", "", buildings.ToString());
        if (ordered > 0) EcoLine(v, "Ordered, not built yet", "", ordered.ToString());

        // LIMIT: what gives it, and what is coming; the rows add up to the head's second number
        var (m, r) = eco.CapacityCounts(side);
        int per = eco.Params.CapacityPerFacility, pairs = Math.Min(m, r);
        EcoTitle(v, "LIMIT", "", cap.ToString());
        EcoLine(v, $"{Ui.Count(m, "mine", "mines")}, {Ui.Count(r, "refinery", "refineries")}",
            $"{Ui.Count(pairs, "pair", "pairs")}, {per} each" + (m != r ? $"; {Ui.Count(Math.Abs(m - r), m > r ? "mine" : "refinery", m > r ? "mines" : "refineries")} unpaired" : ""),
            (pairs * per).ToString());
        // lane tolls: the player's own toll room only; the enemy's is never shown (rule: m6-lane-tolls §T-7)
        if (S.Host.Tolls.LaneTolls)
        {
            int toll = eco.TollRoom(side), paying = S.Host.Tolls.PayingLinks(side).Count, cutLinks = S.Host.Tolls.CutLinks(side).Count;
            EcoLine(v, "Great-route tolls", cutLinks > 0 ? $"{paying} pay, {cutLinks} cut by raiders" : Ui.Count(paying, "link pays", "links pay"),
                toll.ToString(), cutLinks > 0 ? Ui.Warn : null);
        }
        // the mines and refineries being built: a sentence, not a line of the column, since their room is not there yet (Ponytail on #521)
        int comingM = f.Arrivals.Count(a => a.Kind == FacilityKind.Mine), comingR = f.Arrivals.Count(a => a.Kind == FacilityKind.Refinery);
        if (comingM + comingR > 0)
        {
            string coming = string.Join(" and ", new[] { comingM > 0 ? Ui.Count(comingM, "mine", "mines") : null, comingR > 0 ? Ui.Count(comingR, "refinery", "refineries") : null }.Where(x => x != null));
            int last = f.Arrivals.Max(a => a.Day);
            EcoGap(v, 4);
            v.AddChild(EcoWords(f.CapacityLater > f.CapacityNow ? $"{coming} coming: {Signed(f.CapacityLater - f.CapacityNow)} room once all stand, by day {last}."
                : comingM + comingR == 1 ? $"{coming} coming by day {last}: no room until it has a {(comingM > 0 ? "refinery" : "mine")} to pair with."
                : $"{coming} coming by day {last}: no room until they have {(comingM > comingR ? "refineries" : "mines")} to pair with.", Look.Muted));
        }

        // the brake: what this load costs the mines and refineries, as the same number the Refined card takes off for it
        // (rule: m2-mines-refineries-pools §Cycle length)
        var p = eco.Params;
        int share = cap <= 0 ? p.CapacityPerFacility : Math.Min(p.CapacityPerFacility, load * p.CapacityPerFacility / cap);
        int freeCycle = EconomyModule.CycleDays(p, 100, 0), nowCycle = EconomyModule.CycleDays(p, 100, share);
        int brake = eco.RefinedBreakdownPer30Days(side).Load;
        EcoGap(v, 12);
        v.AddChild(EcoWords(nowCycle <= freeCycle ? $"This load does not slow your mines and refineries yet: a cycle takes {Ui.Count(nowCycle, "day", "days")}."
            : brake > 0 ? $"This load costs you {brake} refined every {RefinedFlow.WindowDays} days: mine and refinery cycles take {Ui.Count(nowCycle, "day", "days")}, not {freeCycle}."
            : $"This load slows mine and refinery cycles to {Ui.Count(nowCycle, "day", "days")}, not {freeCycle}.", Look.Text));
        if (!over && NextScrapWords(ifOver: false) is string pick)
            v.AddChild(EcoWords(pick, Look.Muted));
        if (!pinned) EcoHint(v);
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
        if (!ifOver) return $"If you went over today, you would lose {what} first.";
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

    // ---- the card's parts: one column of numbers at the right edge; names and notes on the left, wrapped, never cut

    /// <summary>The width of the numbers' column at the card's right edge (room for "-1234").</summary>
    const int EcoNumW = 52;
    const int EcoNumGap = 8;

    static string Signed(int n) => n > 0 ? $"+{n}" : n < 0 ? $"-{-n}" : "0";

    static VBoxContainer EcoBox(string name)
    {
        var v = new VBoxContainer { CustomMinimumSize = new Vector2(EcoW, 0), MouseFilter = MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", 0);
        v.SetMeta(UiTest.FullName, name);
        return v;
    }

    static void EcoGap(VBoxContainer v, int px) =>
        v.AddChild(new Control { CustomMinimumSize = new Vector2(0, px), MouseFilter = MouseFilterEnum.Ignore });

    /// <summary>The head: the name, the number (and a quieter part after it, "/ 2125"), and at the right a word or the net.</summary>
    static Control EcoHead(string name, string value, string valueAfter, string right, Color? rightCol = null)
    {
        var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        h.AddThemeConstantOverride("separation", 10);
        var n = Look.Words(name, 16, Look.Muted);
        n.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        h.AddChild(n);
        h.AddChild(Look.Words(value, 24, Look.Text));
        if (valueAfter.Length > 0) h.AddChild(Look.Words(valueAfter, 24, Look.Muted));
        h.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        var w = Look.Words(right, 16, rightCol ?? Look.Muted);
        w.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        h.AddChild(w);
        return h;
    }

    /// <summary>A section's title, a quiet word after it, and the section's total in the numbers' column.</summary>
    static void EcoTitle(VBoxContainer v, string title, string note, string total)
    {
        EcoGap(v, 12);
        var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        h.AddThemeConstantOverride("separation", EcoNumGap);
        h.AddChild(Look.Words(title, 16, Look.Muted));
        var no = Look.Words(note, 16, Look.Muted);
        no.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        h.AddChild(no);
        h.AddChild(EcoNum(total));
        v.AddChild(h);
        EcoGap(v, 2);
    }

    /// <summary>A ledger line: the name, its note after it in a quieter colour, and the signed number at the right. A note too long for the
    /// line goes on its own line under the name; nothing is ever cut.</summary>
    static void EcoLine(VBoxContainer v, string name, string note, string value, Color? noteCol = null)
    {
        int left = EcoW - EcoNumW - EcoNumGap;
        var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        h.AddThemeConstantOverride("separation", EcoNumGap);
        float nameW = Look.Width(name, 16), noteW = note.Length == 0 ? 0 : Look.Width(note, 16);
        Control words;
        if (note.Length == 0) words = EcoWrap(name, Look.Text, left);
        else if (nameW + EcoNumGap + noteW <= left)
        {
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", EcoNumGap);
            row.AddChild(Look.Words(name, 16, Look.Text));
            row.AddChild(Look.Words(note, 16, noteCol ?? Look.Muted));
            words = row;
        }
        else
        {
            var col = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            col.AddThemeConstantOverride("separation", 0);
            col.AddChild(EcoWrap(name, Look.Text, left));
            var under = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
            under.AddThemeConstantOverride("margin_left", 12);
            under.AddChild(EcoWrap(note, noteCol ?? Look.Muted, left - 12));
            col.AddChild(under);
            words = col;
        }
        words.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        h.AddChild(words);
        var num = EcoNum(value);
        num.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        h.AddChild(num);
        v.AddChild(h);
    }

    static Label EcoNum(string value)
    {
        var l = Look.Words(value, 16, Look.Text);
        l.HorizontalAlignment = HorizontalAlignment.Right;
        l.CustomMinimumSize = new Vector2(EcoNumW, 0);
        return l;
    }

    static Label EcoWrap(string text, Color col, int width)
    {
        var l = Look.Words(text, 16, col);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.AddThemeConstantOverride("line_spacing", 0);   // a wrapped sentence keeps the ledger rows' 22 px step
        l.CustomMinimumSize = new Vector2(width, 0);
        return l;
    }

    static Label EcoWords(string text, Color col) => EcoWrap(text, col, EcoW);

    /// <summary>On the hover only: how to keep the card (the cell's own hover says how to close it once kept).</summary>
    static void EcoHint(VBoxContainer v)
    {
        EcoGap(v, 12);
        v.AddChild(EcoWords("Click to keep this open.", Look.Muted));
    }
}
