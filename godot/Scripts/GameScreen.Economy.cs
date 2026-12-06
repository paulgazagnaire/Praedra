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
/// vibe designed"): sections whose signed numbers stand at the right and add up (could make, not made, made, used, the head's net); colour
/// only for trouble. In Paul's look since 2026-12-06 (his Paper frame "Refined card - test paul", and the cards built on it there:
/// specs/ui/paper/refined-on-paul-2026-12-06/, upkeep-on-paul-2026-12-06/): 400 wide, a 32 px head with the trend arrow, the chart between
/// two lines, a plain note as an info mark, the thing to do in Watch yellow, and the answer only when it is amber or red. Screens only.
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
        float w = EcoCardW, right = GetViewportRect().Size.X - 8;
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
        var (card, v) = EcoBox("Refined card");
        // the yard sets as the forecast walks them, so USED is the sum of its own rows (an order given today counts at once, as its row does)
        var sets = f.Sets.OrderByDescending(s => s.UsePer30).ThenBy(s => s.System, StringComparer.Ordinal).ToList();
        int use = sets.Sum(s => s.UsePer30), net = trend.Made - use;

        // the head: the stock, and at the right the net of the ledger below (made minus used) with its trend arrow, so head and sections add up
        bool still = trend.Made == 0 && use == 0;
        v.AddChild(EcoHead("REFINED", refined.ToString(), still ? "" : $"{Signed(net)} every {w30} days", still ? null : Math.Sign(net)));

        // the answer: do the yards run short, and when; what it costs the builds. Shown only when there is something to do (Paul's frame,
        // 2026-12-06, drops the calm sentence). The line holds yards; the card counts the builds (a world's yards of one family) that wait.
        var line = S.Host.Construction.RefinedLine(side);
        int waitingNow = line.Count;
        var waitingSets = new HashSet<(string, YardFamily)>();
        foreach (int id in line)
            if (eco.Find(id) is { } yard && yard.System != null && FacilityKinds.TryParse(yard.Class, out var yk) && FacilityKinds.IsYard(yk))
                waitingSets.Add((yard.System, Yards.FamilyOf(yk)));
        int delay = f.Units.Count == 0 ? 0 : f.Units.Max(u => u.Day - u.DayIfPlenty);
        string late = delay > 0 ? $" Builds finish up to {Ui.Count(delay, "day", "days")} late." : "";
        string answer = null; Color answerCol = Ui.Warn;
        if (waitingNow > 0)
        {
            answer = (waitingSets.Count > 0 ? $"{Ui.Count(waitingSets.Count, "build is", "builds are")} waiting for refined now." : "Your yards are waiting for refined now.") + late;
            answerCol = Ui.Danger;
        }
        else if (f.YardsWaitFrom is int w) answer = $"Your yards start to wait on day {w}, in {Ui.Count(w - today, "day", "days")}." + late;
        // with no wait in the forecast every set gets all it asks for, so delay is 0 here today (EconomyForecast's walk); the late words stay
        // in case the walk changes, so the card never hides a delay (Ponytail on #521)
        else if (f.Sets.Count > 0 && delay > 0) answer = $"Your yards won't wait for refined in the next {EconomyForecast.Horizon} days." + late;
        else if (f.Sets.Count == 0 && refined >= IdleRefinedAlert) answer = $"None of your yards is building: {refined} refined unused.";
        if (answer != null) v.AddChild(EcoWords(answer, answerCol));

        var hist = S.Host.History.Of(side);
        v.AddChild(EcoDivider());
        v.AddChild(new EconomyChart
        {
            Today = today,
            Past = hist.Where(d => d.D > today - EconomyForecast.Horizon && d.D <= today).Select(d => new EconomyChart.Day(d.D, d.R, d.M * 100, d.U * 100, d.C)).ToList(),
            Ahead = f.Days.Select(d => new EconomyChart.Day(d.Day, d.Refined, d.MadeHundredths, d.UsedHundredths, d.Capacity)).ToList(),
        });
        v.AddChild(EcoDivider());
        var ledger = EcoLedger(v);

        // MADE as a ledger: what the refineries could make at full pace, less what each cause takes off it (the NOT MADE rows, pick 5 A), so
        // the rows add up to the title's number and the titles to the head's net. The core's rows add up exactly
        // (EconomyModule.RefinedBreakdownPer30Days). A plain note is an info mark whose hover says it; the thing to do is in Watch yellow.
        var low = br.LowSupport;
        string lowSupport = low.Count == 0 ? "" : "Low support at " + (low.Count == 1 ? low[0]
            : low.Count <= 8 ? string.Join(", ", low.Take(low.Count - 1)) + " and " + low[^1]
            : string.Join(", ", low.Take(8)) + $" and {low.Count - 8} more") + ".";
        var lost = new List<(int N, string What, EcoNote Note)>
        {
            (br.Load, "Upkeep load", EcoNote.Info("Slower cycles: your upkeep load slows your mines and refineries.")),
            (br.Support, "Low support", EcoNote.Info(lowSupport)),
            (br.Smuggled, "Smuggled away", default),
            (br.Suspended, "Blockade or uprising", EcoNote.Info("Those refineries stopped.")),
            (br.Raw, "Waiting for raw", EcoNote.Act("build more mines")),
        };
        lost.RemoveAll(x => x.N <= 0);
        var made = EcoSection(ledger, "MADE", Signed(trend.Made));
        string refineries = Ui.Count(br.Refineries, "refinery", "refineries") + " at full pace";
        var rawNotes = trend.RawShort && br.Raw <= 0 ? new[] { EcoNote.Act("build more mines"), EcoNote.Info("Short of raw.") } : Array.Empty<EcoNote>();
        if (lost.Count == 0) EcoLine(made, refineries, "", rawNotes);
        else
        {
            EcoLine(made, refineries, br.Ideal.ToString(), rawNotes);
            foreach (var (n, what, note) in lost) EcoLine(made, what, Signed(-n), note);
        }
        // the refineries and mines being built: a sentence, not a line of the column, since they are not made yet
        var refs = f.Arrivals.Where(a => a.Kind == FacilityKind.Refinery).ToList();
        var mines = f.Arrivals.Where(a => a.Kind == FacilityKind.Mine).ToList();
        if (refs.Count > 0 || mines.Count > 0)
        {
            int gain = f.MadeLaterPer30 - trend.Made;
            string name = refs.Count > 0 ? Ui.Count(refs.Count, "refinery", "refineries") + (mines.Count > 0 ? $" and {Ui.Count(mines.Count, "mine", "mines")}" : "") : Ui.Count(mines.Count, "mine", "mines");
            int last = f.Arrivals.Max(a => a.Day);
            made.Box.AddChild(EcoWords(gain > 0 ? $"{name} coming: {Signed(gain)} every {w30} days once all stand, by day {last}."
                : refs.Count > 0 ? $"{name} coming by day {last}, but raw is short: they add nothing until you build mines."
                : $"{name} coming by day {last}.", Look.Muted));
        }

        // USED, yard set by yard set; a set waiting in the refined line says so in red, a late one in amber, the rest behind an info mark
        var used = EcoSection(ledger, "USED", Signed(-use));
        string sibyl = AdvisorName ?? "Your advisor";
        foreach (var s in sets.Take(6))
        {
            bool waiting = waitingSets.Contains((s.System, s.Family));
            // amber only on the words that say the delay: a set Sibyl keeps busy has no end day to be late on
            bool slowed = !s.KeptBusy && s.DoneDay != 0 && s.DoneDayIfPlenty > 0 && s.DoneDayIfPlenty < s.DoneDay;
            var note = waiting ? EcoNote.Say("waiting for refined", Ui.Danger)
                : s.KeptBusy ? EcoNote.Info($"{sibyl} keeps it busy.")
                : s.DoneDay == 0 ? EcoNote.Info($"Busy past day {today + EconomyForecast.Horizon}.")
                : slowed ? EcoNote.Say($"done day {s.DoneDay}, not {s.DoneDayIfPlenty}", Ui.Warn)
                : EcoNote.Info($"Done day {s.DoneDay}.");
            EcoLine(used, $"{FamilyName(s.Family)} at {s.System}", Signed(-s.UsePer30), note);
        }
        if (sets.Count > 6) EcoLine(used, $"{sets.Count - 6} more", Signed(-sets.Skip(6).Sum(s => s.UsePer30)));
        if (sets.Count == 0) EcoLine(used, "No yard is building", "");

        if (!pinned) EcoHint(v);
        return card;
    }

    // ---- the Upkeep card

    internal Control UpkeepCard(bool pinned)
    {
        var eco = S.Host.Economy;
        var side = S.Player;
        var f = Forecast();
        int load = eco.Load(side), cap = eco.Capacity(side), today = S.Game.Day, free = cap - load;
        var (card, v) = EcoBox("Upkeep card");
        bool over = load > cap, near = !over && cap > 0 && load * 10 >= cap * 9;
        bool tollsOnly = over && load <= eco.ScrapCapacity(side);   // red means units get scrapped; a toll-only overdraft never scraps (rule: m6-lane-tolls §T-6)
        int pct = cap <= 0 ? 100 : load * 100 / cap;
        v.AddChild(EcoHead("UPKEEP", load.ToString(), over ? $"{load - cap} over {cap}" : $"{free} free of {cap}", null));

        // the answer, only when there is something to do (as the Refined card)
        if (tollsOnly)
            // over only because toll room fell (a raid or a lost stop): new builds wait, nothing is scrapped (rule: m6-lane-tolls §T-6)
            v.AddChild(EcoWords($"Over the limit by {load - cap}: your toll room fell. New builds wait until you are back under it; nothing is scrapped for lost tolls.", Ui.Warn));
        else if (over)
        {
            string next = NextScrapWords();
            v.AddChild(EcoWords($"Over the limit by {load - cap}." + (next != null ? " " + next : ""), Ui.Danger));
        }
        else if (near) v.AddChild(EcoWords($"Near the limit: {pct}% full.", Ui.Warn));

        var hist = S.Host.History.Of(side);
        v.AddChild(EcoDivider());
        v.AddChild(new EconomyChart
        {
            Upkeep = true,
            Today = today,
            Past = hist.Where(d => d.D > today - EconomyForecast.Horizon && d.D <= today).Select(d => new EconomyChart.Day(d.D, d.L, 0, 0, d.C)).ToList(),
            Ahead = f.Days.Select(d => new EconomyChart.Day(d.Day, d.Load, 0, 0, d.Capacity)).ToList(),
        });
        v.AddChild(EcoDivider());
        var ledger = EcoLedger(v);

        // USED by kind; the rows add up to the head's number
        var (troops, ships, buildings, ordered) = eco.LoadBreakdown(side);
        var used = EcoSection(ledger, "USED", load.ToString());
        EcoLine(used, "Ships and squadrons", ships.ToString());
        EcoLine(used, "Regiments, special forces", troops.ToString());
        EcoLine(used, "Buildings", buildings.ToString());
        if (ordered > 0) EcoLine(used, "Ordered, not built yet", ordered.ToString());

        // LIMIT: what gives it, and what is coming; the rows add up to the limit
        var (m, r) = eco.CapacityCounts(side);
        int per = eco.Params.CapacityPerFacility, pairs = Math.Min(m, r);
        var limit = EcoSection(ledger, "LIMIT", cap.ToString());
        EcoLine(limit, $"{Ui.Count(m, "mine", "mines")}, {Ui.Count(r, "refinery", "refineries")}", (pairs * per).ToString(),
            EcoNote.Info($"{Ui.Count(pairs, "pair", "pairs")}, {per} each" + (m != r ? $"; {Ui.Count(Math.Abs(m - r), m > r ? "mine" : "refinery", m > r ? "mines" : "refineries")} unpaired." : ".")));
        // lane tolls: the player's own toll room only; the enemy's is never shown (rule: m6-lane-tolls §T-7)
        if (S.Host.Tolls.LaneTolls)
        {
            int toll = eco.TollRoom(side), paying = S.Host.Tolls.PayingLinks(side).Count, cutLinks = S.Host.Tolls.CutLinks(side).Count;
            EcoLine(limit, "Great-route tolls", toll.ToString(), cutLinks > 0 ? EcoNote.Say($"{paying} pay, {cutLinks} cut by raiders", Ui.Warn)
                : EcoNote.Info(Ui.Count(paying, "link pays", "links pay") + "."));
        }
        // the mines and refineries being built: a sentence, not a line of the column, since their room is not there yet (Ponytail on #521)
        int comingM = f.Arrivals.Count(a => a.Kind == FacilityKind.Mine), comingR = f.Arrivals.Count(a => a.Kind == FacilityKind.Refinery);
        if (comingM + comingR > 0)
        {
            string coming = string.Join(" and ", new[] { comingM > 0 ? Ui.Count(comingM, "mine", "mines") : null, comingR > 0 ? Ui.Count(comingR, "refinery", "refineries") : null }.Where(x => x != null));
            int last = f.Arrivals.Max(a => a.Day);
            limit.Box.AddChild(EcoWords(f.CapacityLater > f.CapacityNow ? $"{coming} coming: {Signed(f.CapacityLater - f.CapacityNow)} room once all stand, by day {last}."
                : comingM + comingR == 1 ? $"{coming} coming by day {last}: no room until it has a {(comingM > 0 ? "refinery" : "mine")} to pair with."
                : $"{coming} coming by day {last}: no room until they have {(comingM > comingR ? "refineries" : "mines")} to pair with.", Look.Muted));
        }

        // the brake: what this load costs the mines and refineries, as the same number the Refined card takes off for it
        // (rule: m2-mines-refineries-pools §Cycle length)
        var p = eco.Params;
        int share = cap <= 0 ? p.CapacityPerFacility : Math.Min(p.CapacityPerFacility, load * p.CapacityPerFacility / cap);
        int freeCycle = EconomyModule.CycleDays(p, 100, 0), nowCycle = EconomyModule.CycleDays(p, 100, share);
        int brake = eco.RefinedBreakdownPer30Days(side).Load;
        limit.Box.AddChild(EcoWords(nowCycle <= freeCycle ? $"This load does not slow your mines and refineries yet: a cycle takes {Ui.Count(nowCycle, "day", "days")}."
            : brake > 0 ? $"This load costs you {brake} refined every {RefinedFlow.WindowDays} days: mine and refinery cycles take {Ui.Count(nowCycle, "day", "days")}, not {freeCycle}."
            : $"This load slows mine and refinery cycles to {Ui.Count(nowCycle, "day", "days")}, not {freeCycle}.", Look.Muted));
        if (!over && NextScrapWords(ifOver: false) is string pick)
            limit.Box.AddChild(EcoWords(pick, Look.Muted));
        if (!pinned) EcoHint(v);
        return card;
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

    // ---- the card's parts, in Paul's look (Paper "Refined card - test paul", 2026-12-06): 400 wide, 24 px at the sides, 16 between parts;
    // a 32 px head, the chart between two lines, sections whose numbers stand at the right and add up; a plain note is an info mark

    /// <summary>The card's inner width, and its padding inside the window edge: 16 at the top, 24 at the sides and the bottom (the hover
    /// panel and the kept card both give 10 and 8 of it, <see cref="Ui.WindowBox"/>).</summary>
    const int EcoPadX = 24, EcoPadTop = 16, EcoPadBottom = 24, EcoBoxPadX = 10, EcoBoxPadY = 8;
    const int EcoCardW = EcoW + 2 * EcoPadX;   // the window edge lies inside the padding

    static string Signed(int n) => n > 0 ? $"+{n}" : n < 0 ? $"-{-n}" : "0";

    /// <summary>What follows a ledger line's name: an info mark whose hover says it (a plain note), the thing to do in the Watch yellow, or
    /// trouble in its own amber or red words.</summary>
    readonly record struct EcoNote(string Text, Color? Words)
    {
        public static EcoNote Info(string text) => new(text, null);
        public static EcoNote Act(string text) => new(text, SibylLook.Watch);
        public static EcoNote Say(string text, Color col) => new(text, col);
    }

    sealed class EcoSec
    {
        public VBoxContainer Box, Rows;
    }

    static (Control Card, VBoxContainer V) EcoBox(string name)
    {
        var m = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        m.AddThemeConstantOverride("margin_left", EcoPadX - EcoBoxPadX);
        m.AddThemeConstantOverride("margin_right", EcoPadX - EcoBoxPadX);
        m.AddThemeConstantOverride("margin_top", EcoPadTop - EcoBoxPadY);
        m.AddThemeConstantOverride("margin_bottom", EcoPadBottom - EcoBoxPadY);
        m.SetMeta(UiTest.FullName, name);
        var v = new VBoxContainer { CustomMinimumSize = new Vector2(EcoW, 0), MouseFilter = MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", 16);
        m.AddChild(v);
        return (m, v);
    }

    /// <summary>The head: the name and the number at 32 px; at the right the room or the net, after its trend arrow when it has one.</summary>
    static Control EcoHead(string name, string value, string right, int? trend)
    {
        var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        h.AddThemeConstantOverride("separation", 8);
        var left = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        left.AddThemeConstantOverride("separation", 8);
        foreach (var t in new[] { name, value })
        {
            var l = Look.Words(t, 32, Look.Text);
            l.CustomMinimumSize = new Vector2(0, 40);   // Paul's frame: 32 px on a 40 px line
            l.VerticalAlignment = VerticalAlignment.Center;
            left.AddChild(l);
        }
        h.AddChild(left);
        if (right.Length > 0)
        {
            var r = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            r.AddThemeConstantOverride("separation", 8);
            if (trend is int t)
            {
                var hold = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
                hold.AddChild(IconPic.Of(PixelIconData.Bar[t < 0 ? "trend-down8" : t > 0 ? "trend-up8" : "trend-flat8"], 2, Ui.WinActive));
                r.AddChild(hold);
            }
            r.AddChild(Look.Words(right, 16, Look.Text));
            h.AddChild(r);
        }
        return h;
    }

    static Control EcoDivider() => new ColorRect { Color = Look.Line, CustomMinimumSize = new Vector2(0, 1), MouseFilter = MouseFilterEnum.Ignore };

    static VBoxContainer EcoLedger(VBoxContainer v)
    {
        var l = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        l.AddThemeConstantOverride("separation", 16);
        v.AddChild(l);
        return l;
    }

    /// <summary>A section: its title and total, its lines (no gap between them), and room for its sentences under them.</summary>
    static EcoSec EcoSection(VBoxContainer ledger, string title, string total)
    {
        var box = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("separation", 8);
        var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        h.AddThemeConstantOverride("separation", 8);
        var t = Look.Words(title, 16, Look.Text);
        t.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        h.AddChild(t);
        h.AddChild(Look.Words(total, 16, Look.Text));
        box.AddChild(h);
        var rows = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        rows.AddThemeConstantOverride("separation", 0);
        box.AddChild(rows);
        ledger.AddChild(box);
        return new EcoSec { Box = box, Rows = rows };
    }

    /// <summary>A ledger line: the name, its notes after it (they wrap under it when the line is full) and the number at the right.</summary>
    static void EcoLine(EcoSec sec, string name, string value, params EcoNote[] notes)
    {
        var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        h.AddThemeConstantOverride("separation", 8);
        var words = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        words.AddThemeConstantOverride("h_separation", 6);
        words.AddThemeConstantOverride("v_separation", 0);
        words.AddChild(Look.Words(name, 16, Look.Text));
        foreach (var n in notes)
        {
            if (string.IsNullOrEmpty(n.Text)) continue;
            words.AddChild(n.Words is Color c ? Look.Words(n.Text, 16, c) : EcoInfo(n.Text));
        }
        h.AddChild(words);
        if (value.Length > 0)
        {
            var num = Look.Words(value, 16, Look.Text);
            num.HorizontalAlignment = HorizontalAlignment.Right;
            num.SizeFlagsVertical = SizeFlags.ShrinkBegin;
            h.AddChild(num);
        }
        sec.Rows.AddChild(h);
    }

    /// <summary>Paul's 8 px info mark on the line's 20 px height; its hover says the note (on the kept card).</summary>
    static Control EcoInfo(string tip)
    {
        var hold = new CenterContainer { MouseFilter = MouseFilterEnum.Pass, TooltipText = Ui.Wrap(tip), CustomMinimumSize = new Vector2(8, 20) };
        var icon = IconPic.Of(PixelIconData.Bar["info8"], 1, Look.Soft, flat: true);
        hold.AddChild(icon);
        hold.MouseEntered += () => icon.Recolor(Look.Muted);
        hold.MouseExited += () => icon.Recolor(Look.Soft);
        return hold;
    }

    static Label EcoWords(string text, Color col)
    {
        var l = Look.Words(text, 16, col);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.AddThemeConstantOverride("line_spacing", 0);   // a wrapped sentence keeps the 20 px line
        l.CustomMinimumSize = new Vector2(EcoW, 0);
        return l;
    }

    /// <summary>On the hover only: how to keep the card (the cell's own hover says how to close it once kept).</summary>
    static void EcoHint(VBoxContainer v) => v.AddChild(EcoWords("Click to keep this open.", Look.Muted));
}
