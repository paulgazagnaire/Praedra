using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PraedraViewer;

/// <summary>
/// The chart on the Refined and Upkeep cards, in Paul's look (Paper "Refined card - test paul", 2026-12-06, and the cards built on it:
/// specs/ui/paper/refined-on-paul-2026-12-06/ and upkeep-on-paul-2026-12-06/). Pixel bars of four days, 8 px wide and 1 px apart, 40 px
/// tall: 22 behind (the last one ends today, marked by a small triangle) and the forecast ahead in a dim tone. Refined: the stock, an amber
/// floor where it is empty, and under it what was made (up) and used (down) on their own scale, the days behind only. Upkeep: the load and
/// the room left, stacked up to the limit (Paul's merged bar, which fits here: both are levels), red above the limit. The top of the scale,
/// the days under the bars and a legend. Colour only for trouble (amber, red); the rest in the window's blue-greys. Screens only: it draws
/// what it is given.
/// </summary>
public partial class EconomyChart : VBoxContainer
{
    /// <summary>One day: the bar's value (refined in stock, or upkeep load), what was made and used that day (hundredths of refined,
    /// Refined only) and the upkeep limit (Upkeep only).</summary>
    public readonly record struct Day(int D, int Value, int Up, int Down, int Limit);

    public IReadOnlyList<Day> Past = Array.Empty<Day>(), Ahead = Array.Empty<Day>();
    public int Today;
    public bool Upkeep;

    /// <summary>The card's inner width (Paul's frame: 400 wide, 24 px each side).</summary>
    public const int W = 352;
    public const int BarDays = 4, BarW = 8, Gap = 1, BarH = 40, FlowH = 12, PastBars = 22, Slots = 39;
    const int Pitch = BarW + Gap;

    /// <summary>The forecast bars (Paul's frame), and the room ahead one step under them.</summary>
    public static readonly Color Forecast = new("2a303e"), ForecastFree = new("1d2231");

    /// <summary>A bar: the days it covers, its value and limit on its last day, and what was made and used over it (whole refined).</summary>
    internal readonly record struct Bar(int From, int To, int Value, int Limit, double Made, double Used, bool Ahead);

    internal List<Bar> PastBarsOf() => Bars(Past, fromEnd: true, ahead: false).TakeLast(PastBars).ToList();
    internal List<Bar> AheadBarsOf(int pastCount) => Bars(Ahead, fromEnd: false, ahead: true).Take(Math.Max(0, Slots - pastCount)).ToList();

    public EconomyChart()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 4);
    }

    public override void _Ready() => Build();

    void Build()
    {
        var past = PastBarsOf();
        var ahead = AheadBarsOf(past.Count);
        var all = past.Concat(ahead).ToList();
        int top = Nice(Math.Max(1, all.Count == 0 ? 1 : all.Max(b => Upkeep ? Math.Max(b.Value, b.Limit) : b.Value)) * 11 / 10);
        double flowTop = Math.Max(1, all.Count == 0 ? 1 : all.Max(b => Math.Max(b.Made, b.Used)));

        // the top of the scale, the bars on a 1 px line
        var stock = Column(2);
        stock.AddChild(Look.Words(top.ToString(), 16, Look.Muted));
        stock.AddChild(new BarBand { Chart = this, List = all, PastCount = past.Count, Top = top, CustomMinimumSize = new Vector2(W, BarH + 1) });
        if (Upkeep) AddChild(stock);
        else
        {
            var both = Column(6);
            both.AddChild(stock);
            both.AddChild(new FlowBand { List = past, Top = flowTop, CustomMinimumSize = new Vector2(W, 2 * FlowH + 1) });
            AddChild(both);
        }

        // the days: the first one kept, today under its bar, the last one ahead (dim, as the forecast); on the Upkeep card the last day sits
        // at the end of the bars, as in Paper
        int width = Upkeep ? all.Count * Pitch - Gap : W;
        var axis = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(width, 0), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        axis.AddThemeConstantOverride("separation", 0);
        if (past.Count > 0)
        {
            int centre = (past.Count - 1) * Pitch + BarW / 2;
            var behind = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(centre + 20, 0) };
            behind.AddThemeConstantOverride("separation", 0);
            var first = Look.Words($"day {past[0].From}", 16, Look.Text);
            first.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            behind.AddChild(first);
            var today = Look.Words("today", 16, Look.Text);
            today.CustomMinimumSize = new Vector2(40, 0);
            today.HorizontalAlignment = HorizontalAlignment.Center;
            behind.AddChild(today);
            axis.AddChild(behind);
        }
        if (ahead.Count > 0)
        {
            var last = Look.Words($"day {ahead[^1].To}", 16, Look.Soft);
            last.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            last.HorizontalAlignment = HorizontalAlignment.Right;
            axis.AddChild(last);
        }
        AddChild(axis);

        // the legend: what each tone is; amber and red only when the chart shows them
        var legend = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore };
        legend.AddThemeConstantOverride("h_separation", 14);
        legend.AddThemeConstantOverride("v_separation", 4);
        if (Upkeep)
        {
            Key(legend, Look.Accent, "used");
            Key(legend, Look.AccentDeep, "free");
            Key(legend, Forecast, "forecast");
            if (all.Any(b => b.Value > b.Limit)) Key(legend, Ui.Danger, "over");
        }
        else
        {
            Key(legend, Look.Accent, "stock");
            Key(legend, Look.Muted, "made");
            Key(legend, Look.AccentDeep, "used");
            Key(legend, Forecast, "forecast");
            if (all.Any(b => b.Value <= 0)) Key(legend, Ui.Warn, "empty", 2);
        }
        AddChild(legend);
    }

    static VBoxContainer Column(int gap)
    {
        var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", gap);
        return v;
    }

    static void Key(Container legend, Color col, string words, int h = 8)
    {
        var k = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        k.AddThemeConstantOverride("separation", 6);
        var hold = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        hold.AddChild(new ColorRect { Color = col, CustomMinimumSize = new Vector2(8, h), MouseFilter = MouseFilterEnum.Ignore });
        k.AddChild(hold);
        k.AddChild(Look.Words(words, 16, Look.Muted));
        legend.AddChild(k);
    }

    /// <summary>The bars of a list of days: from the end (the days behind, so the last bar ends today) or from the start (the forecast).</summary>
    static IEnumerable<Bar> Bars(IReadOnlyList<Day> days, bool fromEnd, bool ahead)
    {
        int n = days.Count / BarDays;
        int start = fromEnd ? days.Count - n * BarDays : 0;
        for (int i = 0; i < n; i++)
        {
            int a = start + i * BarDays;
            var last = days[a + BarDays - 1];
            double made = 0, used = 0;
            for (int k = a; k < a + BarDays; k++) { made += days[k].Up / 100.0; used += days[k].Down / 100.0; }
            yield return new Bar(days[a].D, last.D, last.Value, last.Limit, made, used, ahead);
        }
    }

    static int Px(double v, double top, int h) => (int)Math.Round(v * h / top);   // to even, as the Paper builders round

    /// <summary>The bars, bottom-aligned on a 41 px band under a 1 px line, the today mark over the last bar behind.</summary>
    partial class BarBand : Control
    {
        public EconomyChart Chart;
        public List<Bar> List;
        public int PastCount, Top;

        public BarBand() => MouseFilter = MouseFilterEnum.Ignore;

        public override void _Draw()
        {
            DrawRect(new Rect2(0, 0, W, 1), Look.Line);
            const float bottom = BarH + 1;
            for (int i = 0; i < List.Count; i++)
            {
                var b = List[i];
                float x = i * Pitch, y = bottom;
                if (Chart.Upkeep)
                {
                    int used = Px(b.Value, Top, BarH), limit = Px(b.Limit, Top, BarH);
                    Color u = b.Ahead ? Forecast : Look.Accent, f = b.Ahead ? ForecastFree : Look.AccentDeep;
                    if (b.Value > b.Limit)
                    {
                        y = Piece(x, y, limit, u);
                        y = Piece(x, y, Math.Max(1, used - limit), Ui.Danger);
                    }
                    else
                    {
                        y = Piece(x, y, used, u);
                        y = Piece(x, y, limit - used, f);
                    }
                }
                else if (b.Value <= 0) y = Piece(x, y, 2, Ui.Warn);
                else y = Piece(x, y, Math.Max(2, Px(b.Value, Top, BarH)), b.Ahead ? Forecast : Look.Accent);
                if (!b.Ahead && i == PastCount - 1) Mark(x + (BarW - 5) / 2f, y - 2 - 3);
            }
        }

        float Piece(float x, float bottom, int h, Color c)
        {
            if (h > 0) DrawRect(new Rect2(x, bottom - h, BarW, h), c);
            return bottom - h;
        }

        /// <summary>Today: Paul's 5x3 triangle, pointing down.</summary>
        void Mark(float x, float y)
        {
            DrawRect(new Rect2(x, y, 5, 1), Look.Accent);
            DrawRect(new Rect2(x + 1, y + 1, 3, 1), Look.Accent);
            DrawRect(new Rect2(x + 2, y + 2, 1, 1), Look.Accent);
        }
    }

    /// <summary>Refined only: made (up) and used (down) per bar behind, on their own scale, either side of a 1 px base line.</summary>
    partial class FlowBand : Control
    {
        public List<Bar> List;
        public double Top;

        public FlowBand() => MouseFilter = MouseFilterEnum.Ignore;

        public override void _Draw()
        {
            if (List.Count == 0) return;
            DrawRect(new Rect2(0, FlowH, List.Count * Pitch - Gap, 1), Look.Line);
            for (int i = 0; i < List.Count; i++)
            {
                float x = i * Pitch;
                int up = Px(List[i].Made, Top, FlowH), down = Px(List[i].Used, Top, FlowH);
                if (up > 0) DrawRect(new Rect2(x, FlowH - up, BarW, up), Look.Muted);
                if (down > 0) DrawRect(new Rect2(x, FlowH + 1, BarW, down), Look.AccentDeep);
            }
        }
    }

    /// <summary>A round top for the scale, at least <paramref name="n"/>: 10, 12, 15, 20, 25, 30, 40, 50, 60, 80 times a power of ten.</summary>
    internal static int Nice(int n)
    {
        if (n <= 10) return 10;
        long p = 1;
        while (true)
        {
            foreach (int m in new[] { 10, 12, 15, 20, 25, 30, 40, 50, 60, 80 }) if (m * p >= n) return (int)Math.Min(int.MaxValue, m * p);
            if (p > int.MaxValue / 100) return n;
            p *= 10;
        }
    }
}
