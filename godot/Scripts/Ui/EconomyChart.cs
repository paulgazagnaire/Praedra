using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PraedraViewer;

/// <summary>
/// The chart on the Refined and Upkeep cards (Paul 2026-11-30, "All A"): the days behind as a solid line, the forecast ahead as a dashed one,
/// a thin line at today. Refined: the stock, with refined made (up, blue) and used by the yards (down) as bars of six days under it, the
/// ones ahead fainter, and an amber mark on the day the yards start to wait. Upkeep: the load and the limit as two lines, the room between them
/// faintly filled, red where the load is over. Lines and marks are vector, over the window's flat colours (rule A1). Screens only: it draws
/// what it is given and reads nothing.
/// </summary>
public partial class EconomyChart : Control
{
    /// <summary>One day: the line's value (refined in stock, or upkeep load), what was made and used that day (whole refined, Refined only)
    /// and the upkeep limit (Upkeep only).</summary>
    public readonly record struct Day(int D, int Value, int Up, int Down, int Limit);

    public IReadOnlyList<Day> Past = Array.Empty<Day>(), Ahead = Array.Empty<Day>();
    public int Today, Back = 90, Forward = 90;
    public bool Upkeep;
    /// <summary>Refined: the day the yards start to wait (amber mark), or null.</summary>
    public int? WaitDay;
    /// <summary>Small pins on the axis: a day and its word (a refinery standing, room added).</summary>
    public IReadOnlyList<(int Day, string Text)> Pins = Array.Empty<(int, string)>();

    public const int W = 416, H = 150;
    const int LineTop = 14, LineBottom = 96, BarsTop = 102, BarsBottom = 130, AxisY = 146;
    const int BarDays = 6;

    public EconomyChart()
    {
        CustomMinimumSize = new Vector2(W, H);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    float X(int day) => (day - (Today - Back)) * (W - 1f) / Math.Max(1, Back + Forward);

    public override void _Draw()
    {
        var font = Ui.WinFace;
        const int fs = 16;
        int bottom = Upkeep ? BarsBottom : LineBottom;
        int max = 1;
        foreach (var d in Past.Concat(Ahead)) max = Math.Max(max, Math.Max(d.Value, Upkeep ? d.Limit : 0));
        max = Nice(max * 11 / 10);
        float Y(int v) => bottom - (bottom - LineTop) * Math.Clamp(v, 0, max) / (float)max;

        // the frame: the base line and the top value, today's line
        DrawLine(new Vector2(0, bottom + 0.5f), new Vector2(W, bottom + 0.5f), Look.Line, 1);
        DrawString(font, new Vector2(0, LineTop - 2), max.ToString(), HorizontalAlignment.Left, -1, fs, Look.Soft);
        float tx = Mathf.Round(X(Today)) + 0.5f;
        DrawLine(new Vector2(tx, LineTop - 12), new Vector2(tx, Upkeep ? bottom : BarsBottom), Look.Soft, 1);

        if (Upkeep)
        {
            // the room between load and limit, faintly; red where the load is over the limit
            foreach (var d in Past.Concat(Ahead))
            {
                float x0 = X(d.D - 1), x1 = X(d.D);
                if (d.Limit > d.Value) DrawRect(new Rect2(x0, Y(d.Limit), x1 - x0, Y(d.Value) - Y(d.Limit)), new Color(Ui.Good, 0.10f));
                else if (d.Value > d.Limit) DrawRect(new Rect2(x0, Y(d.Value), x1 - x0, Y(d.Limit) - Y(d.Value)), new Color(Ui.Danger, 0.25f));
            }
            Series(Past, d => d.Limit, Look.Accent, false, Y, steps: true);
            Series(Ahead, d => d.Limit, Look.Accent, true, Y, steps: true);
        }
        else
        {
            // made up, used down, six days to a bar, the ones ahead fainter
            int mid = (BarsTop + BarsBottom) / 2, half = (BarsBottom - BarsTop) / 2;
            var groups = Groups(Past, false).Concat(Groups(Ahead, true)).ToList();
            int top = Math.Max(1, groups.Count == 0 ? 1 : groups.Max(g => Math.Max(g.Up, g.Down)));
            DrawLine(new Vector2(0, mid + 0.5f), new Vector2(W, mid + 0.5f), Look.Line, 1);
            foreach (var g in groups)
            {
                float x0 = Mathf.Round(X(g.From - 1)) + 1, x1 = Mathf.Round(X(g.To)) - 1;
                if (x1 <= x0) x1 = x0 + 1;
                float a = g.Ahead ? 0.45f : 1f;
                int up = g.Up * half / top, down = g.Down * half / top;
                if (up > 0) DrawRect(new Rect2(x0, mid - up, x1 - x0, up), new Color(Ui.You, a));
                if (down > 0) DrawRect(new Rect2(x0, mid + 1, x1 - x0, down), new Color(Look.Accent, a * 0.8f));
            }
        }

        Series(Past, d => d.Value, Look.Text, false, Y);
        Series(Ahead, d => d.Value, Look.Muted, true, Y, join: Past.Count > 0 ? Past[^1] : null);

        // the day the yards start to wait
        if (WaitDay is int w && w > Today && w <= Today + Forward)
        {
            float wx = Mathf.Round(X(w)) + 0.5f;
            DrawDashedLine(new Vector2(wx, LineTop - 12), new Vector2(wx, bottom), Ui.Warn, 1, 3);
            string t = $"yards wait, day {w}";
            float tw = font.GetStringSize(t, HorizontalAlignment.Left, -1, fs).X;
            float lx = wx + 4 + tw > W ? wx - 4 - tw : wx + 4;
            DrawString(font, new Vector2(lx, LineTop - 2), t, HorizontalAlignment.Left, -1, fs, Ui.Warn);
        }
        // pins: a small tick on the base line and its word under the axis is too busy; the tick alone, the words are on the card
        foreach (var (day, _) in Pins)
        {
            if (day <= Today || day > Today + Forward) continue;
            float px = Mathf.Round(X(day)) + 0.5f;
            DrawLine(new Vector2(px, bottom - 4), new Vector2(px, bottom + 4), Ui.You, 1);
        }

        // the axis words: the first day kept, today, the last day ahead
        int first = Past.Count > 0 ? Past[0].D : Today;
        string today = "today", firstWords = $"day {first}";
        float tdw = font.GetStringSize(today, HorizontalAlignment.Left, -1, fs).X;
        float fx = Math.Max(0, X(first)), fw = font.GetStringSize(firstWords, HorizontalAlignment.Left, -1, fs).X;
        // early in a game the first day sits next to today: its words would print over "today", so only "today" is written
        if (fx + fw + 6 <= tx - tdw / 2)
            DrawString(font, new Vector2(fx, AxisY), firstWords, HorizontalAlignment.Left, -1, fs, Look.Soft);
        DrawString(font, new Vector2(tx - tdw / 2, AxisY), today, HorizontalAlignment.Left, -1, fs, Look.Soft);
        string last = $"day {Today + Forward}";
        float lw = font.GetStringSize(last, HorizontalAlignment.Left, -1, fs).X;
        DrawString(font, new Vector2(W - lw, AxisY), last, HorizontalAlignment.Left, -1, fs, Look.Soft);
    }

    void Series(IReadOnlyList<Day> days, Func<Day, int> v, Color col, bool dashed, Func<int, float> y, Day? join = null, bool steps = false)
    {
        var pts = new List<Vector2>();
        if (join is Day j) pts.Add(new Vector2(X(j.D), y(v(j))));
        foreach (var d in days)
        {
            var p = new Vector2(X(d.D), y(v(d)));
            if (steps && pts.Count > 0 && pts[^1].Y != p.Y) pts.Add(new Vector2(p.X, pts[^1].Y));
            pts.Add(p);
        }
        for (int i = 1; i < pts.Count; i++)
        {
            if (dashed) DrawDashedLine(pts[i - 1], pts[i], col, 1.5f, 4);
            else DrawLine(pts[i - 1], pts[i], col, 1.5f, true);
        }
    }

    static IEnumerable<(int From, int To, int Up, int Down, bool Ahead)> Groups(IReadOnlyList<Day> days, bool ahead)
    {
        for (int i = 0; i < days.Count; i += BarDays)
        {
            var g = days.Skip(i).Take(BarDays).ToList();
            yield return (g[0].D, g[^1].D, g.Sum(d => d.Up), g.Sum(d => d.Down), ahead);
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
