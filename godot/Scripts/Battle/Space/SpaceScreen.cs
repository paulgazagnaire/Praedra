using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Praedra.Core.Data;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// What the player's screen of the space battle needs to know and no rule counts: data/design/space-screen.csv (key, value, tag, source). The rules' own numbers are in space-battle.csv.
/// Every row must be there exactly once, with its tag, as there.
/// </summary>
public sealed record SpaceScreen(bool StopAtFirstContact, int CiwsSlugsPerSecond)
{
    const string File = "space-screen.csv";

    // the camera during the fight and at the kill that decides it (68-camera-and-last-points, part A): metres, thousandths of a second, percent of the picture's width
    public int CameraNearest { get; private init; } public int CameraWidest { get; private init; } public int CameraWidestOwn { get; private init; } public int CameraWidestBig { get; private init; } public int CameraReach { get; private init; } public int CameraReachBig { get; private init; } public int CameraDriftMs { get; private init; } public int CameraFastestPercent { get; private init; } public int CameraLooksMs { get; private init; } public int CameraRestsMs { get; private init; } public int CameraHoldsMs { get; private init; } public int TouchPercent { get; private init; } public int WatcherRestsMs { get; private init; } public int ShotLeastMs { get; private init; } public int ShotMostMs { get; private init; }
    public int KillJustNowMs { get; private init; } public int HandRestsMs { get; private init; } public int KillWaitsMs { get; private init; } public int KillLastsMs { get; private init; } public int LastRestsMs { get; private init; } public int EmptyMs { get; private init; }
    // the stop for an enemy in sight
    public int SightApartMs { get; private init; } public int ReturnWorth { get; private init; } public int SightDearerPercent { get; private init; }
    // the stop for a dying ship (order 152)
    /// <summary>The torpedo warning (order 200): so many bombers, so near, and the shield so low; and what such a wave takes of a hull, as counted, 0: not counted.</summary>
    public int BombsLeast { get; private init; } public int BombsStops { get; private init; } public int BombsNearM { get; private init; } public int BombsShieldPercent { get; private init; } public int BombsTakePercent { get; private init; }
    public int DyingPercent { get; private init; } public int DyingSeconds { get; private init; } public int DyingBelowPercent { get; private init; } public int DyingStops { get; private init; } public int DyingApartMs { get; private init; } public int DyingLostMs { get; private init; } public int DyingLeavesLives { get; private init; } public int DyingStaysLives { get; private init; } public int DyingLeavesWon { get; private init; } public int DyingStaysWon { get; private init; } public int DyingFewLeavesWon { get; private init; } public int DyingFewStaysWon { get; private init; } public int DyingFieldLeavesLives { get; private init; } public int DyingFarSeconds { get; private init; } public int DyingFarLeavesLives { get; private init; } public int DyingFarStaysLives { get; private init; } public int DyingHopelessMs { get; private init; } public int DyingDoomedLeavesLives { get; private init; } public int DyingDoomedStaysLives { get; private init; } public int DyingDoomedLeavesWon { get; private init; } public int DyingDoomedStaysWon { get; private init; } /* and when the flagship is lost, of the others */ public int DyingFlagHomeLives { get; private init; } public int DyingFlagFightsLives { get; private init; } public int DyingFlagFightsWon { get; private init; } public int BackAwayM { get; private init; }
    /// <summary>So much more light, in percent, falls on the longest ships while the battle stands still, up to two and a half times as much on the smallest; 0: none (order 180).</summary>
    public int StandsLitPercent { get; private init; }

    /// <summary>One line for each class: what it is good at and where it is weak (70-the-battle-screen, B6), from data/design/space-class-words.csv.</summary>
    public IReadOnlyDictionary<string, string> ClassWords { get; private init; }
    /// <summary>The same for the player's own ship (order 223). Where the line speaks to the one who fights it, "stay out", the table has other words for the one who leads it.</summary>
    public IReadOnlyDictionary<string, string> OwnWords { get; private init; }
    static Dictionary<string, string> Lines(string designDir, bool own = false)
    {
        var t = CsvTable.Load(System.IO.Path.Combine(designDir, "space-class-words.csv")); t.Require("class", "words", "own", "source"); return Enumerable.Range(0, t.RowCount).ToDictionary(r => t.Get(r, "class").Trim(), r => own && t.Get(r, "own").Trim() is { Length: > 0 } his ? his : t.Get(r, "words").Trim(), StringComparer.Ordinal);
    }

    /// <summary>From where a place shows itself before a fight begins (order 188). Stones: the numbers of the stones it is counted from, none: from the player's side, x to his right, z towards him. Metres, degrees; the wide field has numbers of its own.</summary>
    public sealed record FirstLook(float Turn, float Slant, float Across, float AcrossWide, int[] Stones, float X, float Z, float ZWide);
    public IReadOnlyDictionary<string, FirstLook> FirstLooks { get; private init; }
    static Dictionary<string, FirstLook> Looks(string designDir)
    {
        var t = CsvTable.Load(System.IO.Path.Combine(designDir, "space-first-looks.csv")); t.Require("place", "seen_from", "turn_deg", "slant_deg", "across_m", "across_wide_m", "stones", "x_m", "z_m", "z_wide_m", "tag", "source");
        return Enumerable.Range(0, t.RowCount).ToDictionary(r => t.Get(r, "place").Trim(), r => { float N(string column) => t.GetInt(r, column); return new FirstLook(N("turn_deg"), N("slant_deg"), N("across_m"), N("across_wide_m"), t.Get(r, "seen_from").Trim() == "player" ? [] : t.Get(r, "stones").Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray(), N("x_m"), N("z_m"), N("z_wide_m")); }, StringComparer.Ordinal);
    }

    /// <summary>The place the tip of a named fight means, for whoever may place his ships there: the first picture holds it, clear of the panels. Metres: middle and reach.</summary>
    public IReadOnlyDictionary<string, (int X, int Y, int Reach)> FightPlaces { get; private init; }
    static Dictionary<string, (int, int, int)> TipPlaces(string designDir)
    {
        var t = CsvTable.Load(System.IO.Path.Combine(designDir, "space-fight-places.csv")); t.Require("fight", "x_m", "y_m", "reach_m", "tag", "source");
        return Enumerable.Range(0, t.RowCount).ToDictionary(r => t.Get(r, "fight").Trim(), r => (t.GetInt(r, "x_m"), t.GetInt(r, "y_m"), t.GetInt(r, "reach_m")), StringComparer.Ordinal);
    }

    public static SpaceScreen Load(string designDir)
    {
        var t = CsvTable.Load(System.IO.Path.Combine(designDir, File)); t.Require("key", "value", "tag", "source"); var rows = Enumerable.Range(0, t.RowCount).ToDictionary(r => t.Get(r, "key").Trim(), r => r);
        string Of(string key) => rows.Remove(key, out int r) ? t.Get(r, "tag").Trim() != "" ? t.Get(r, "value").Trim() : throw new DataLoadException($"{t.Where(r)}: '{key}' has no tag.") : throw new DataLoadException($"{File}: no row for '{key}'.");
        var s = new SpaceScreen(Of(nameof(StopAtFirstContact)) switch { "on" => true, "off" => false, _ => throw new DataLoadException($"{File}: '{nameof(StopAtFirstContact)}' must be on or off.") },
            Number(nameof(CiwsSlugsPerSecond)))
        {
            FirstLooks = Looks(designDir), FightPlaces = TipPlaces(designDir), ClassWords = Lines(designDir), OwnWords = Lines(designDir, true), CameraNearest = Number(nameof(CameraNearest)), CameraWidest = Number(nameof(CameraWidest)), CameraWidestOwn = Number(nameof(CameraWidestOwn)), CameraWidestBig = Number(nameof(CameraWidestBig)), CameraReach = Number(nameof(CameraReach)), CameraReachBig = Number(nameof(CameraReachBig)), CameraDriftMs = Number(nameof(CameraDriftMs)), CameraFastestPercent = Number(nameof(CameraFastestPercent)), CameraLooksMs = Number(nameof(CameraLooksMs)), CameraRestsMs = Number(nameof(CameraRestsMs)), CameraHoldsMs = Number(nameof(CameraHoldsMs)), TouchPercent = Number(nameof(TouchPercent)), WatcherRestsMs = Number(nameof(WatcherRestsMs)), ShotLeastMs = Number(nameof(ShotLeastMs)), ShotMostMs = Number(nameof(ShotMostMs)),
            KillJustNowMs = Number(nameof(KillJustNowMs)), HandRestsMs = Number(nameof(HandRestsMs)), KillWaitsMs = Number(nameof(KillWaitsMs)), KillLastsMs = Number(nameof(KillLastsMs)), LastRestsMs = Number(nameof(LastRestsMs)), EmptyMs = Number(nameof(EmptyMs)), SightApartMs = Number(nameof(SightApartMs)), ReturnWorth = Number(nameof(ReturnWorth)), SightDearerPercent = Number(nameof(SightDearerPercent), 0),
            BombsLeast = Number(nameof(BombsLeast)), BombsStops = Number(nameof(BombsStops), 0), BombsNearM = Number(nameof(BombsNearM)), BombsShieldPercent = Number(nameof(BombsShieldPercent)), BombsTakePercent = Number(nameof(BombsTakePercent), 0),
            DyingPercent = Number(nameof(DyingPercent)), DyingSeconds = Number(nameof(DyingSeconds)), DyingBelowPercent = Number(nameof(DyingBelowPercent)), DyingStops = Number(nameof(DyingStops)), DyingApartMs = Number(nameof(DyingApartMs)), DyingLostMs = Number(nameof(DyingLostMs)), DyingLeavesLives = Number(nameof(DyingLeavesLives)), DyingStaysLives = Number(nameof(DyingStaysLives)), DyingLeavesWon = Number(nameof(DyingLeavesWon)), DyingStaysWon = Number(nameof(DyingStaysWon)), DyingFewLeavesWon = Number(nameof(DyingFewLeavesWon)), DyingFewStaysWon = Number(nameof(DyingFewStaysWon)), DyingFieldLeavesLives = Number(nameof(DyingFieldLeavesLives)), DyingFarSeconds = Number(nameof(DyingFarSeconds)), DyingFarLeavesLives = Number(nameof(DyingFarLeavesLives)), DyingFarStaysLives = Number(nameof(DyingFarStaysLives)), DyingHopelessMs = Number(nameof(DyingHopelessMs)), DyingDoomedLeavesLives = Number(nameof(DyingDoomedLeavesLives)), DyingDoomedStaysLives = Number(nameof(DyingDoomedStaysLives)), DyingDoomedLeavesWon = Number(nameof(DyingDoomedLeavesWon), 0), DyingDoomedStaysWon = Number(nameof(DyingDoomedStaysWon), 0), DyingFlagHomeLives = Number(nameof(DyingFlagHomeLives), 0), DyingFlagFightsLives = Number(nameof(DyingFlagFightsLives), 0), DyingFlagFightsWon = Number(nameof(DyingFlagFightsWon), 0), BackAwayM = Number(nameof(BackAwayM)),
            StandsLitPercent = Number(nameof(StandsLitPercent), 0),
        };
        int Number(string key, int least = 1) => int.TryParse(Of(key), NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n >= least ? n : throw new DataLoadException($"{File}: '{key}' must be a whole number from {least} on.");
        if (s.CameraWidest < s.CameraNearest) throw new DataLoadException($"{File}: '{nameof(CameraWidest)}' is nearer than '{nameof(CameraNearest)}'.");
        return rows.Count == 0 ? s : throw new DataLoadException($"{File}: unknown key '{rows.Keys.Order(StringComparer.Ordinal).First()}'.");
    }
}
