using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Top middle: who is winning (70-the-battle-screen, B1). The clock between two rows of class icons, the player's left and the enemy's right, the biggest nearest the clock, and under each row what is left of that side's strength.
// A ship that is gone stays as a dim icon; one the player has never seen is not there. A click brings the camera, two fingers give the order they would give on the ship itself.
public partial class SpaceCommand
{
    const float Step1 = 38, From1 = 32; Rect2 _clockBox, _underClock; /* the lines under the clock, when there are any */ string _stopFor = ""; /* why the battle has stopped by itself */ // points: from icon to icon, from the middle to the first one
    /// <summary>For the checks: the line under it, how long a retreat of the dying ship takes.</summary>
    public string TakesSays => _takesSays; string _takesSays = "";

    readonly HashSet<int> _met = new(); /// <summary>The player has seen this ship, in this battle, and does not forget it.</summary>
    bool Saw(int ship) { if (!_met.Contains(ship) && (Yours(ship) && !StillWaits(ship) || _view.Ship(ship) != null || _view.Marks.Any(m => m.Id == ship) || _away.Contains(ship) || _log.Deaths.Any(d => d.Ship == ship))) _met.Add(ship); return _met.Contains(ship); }
    /// <summary>The player knows that this ship is here: he saw it, or it is one of those he hunts. rule: m7-pursuit §C2</summary>
    bool Met(int ship) => Saw(ship) || Chased;

    /// <summary>For the check: what the words under the clock take up, on the screen.</summary>
    public Rect2 ClockWords => _clockWide <= 0 || _underClock.Size.Y <= 0 ? default : new Rect2(Wide.X / 2 - _clockWide / 2, 44, _clockWide, _underClock.Size.Y - 6); /* they are written in points of the screen: a third too small, and a bar ran through "Space goes on" */ float _clockWide;
    /// <summary>The lines under the clock at this moment, from the top.</summary>
    string[] UnderClock()
    {
        bool stands = _host.Paused && !Over; if (!stands) _stopFor = ""; _waitsFor = !stands ? "" : _stopFor + (_begun ? AsksRest ? "" /* it stands at the button */ : "Space goes on" : CanPlace ? "Place your ships. Space starts" : "Space starts");
        return [.. (_takesSays = AsksHome() is { Length: > 0 } home ? home : RetreatTakes() is { Length: > 0 } takes ? takes : PlaceHelps() is { Length: > 0 } helps ? helps : BombHelps()) == "" ? (BreakerSaid = !stands ? "" : BreakerSays()) == "" ? (string[])[_waitsFor] : [_stopFor + BreakerSaid, _waitsFor[_stopFor.Length..]] : [_stopFor.Trim(), _takesSays, _waitsFor[_stopFor.Length..]], KeepsUs(), .. KeepsThem().Split('\n')];
    }
    /// <summary>What helps in this very fight, under "Place your ships" until the first Space: it could be read only while the battle loaded, and was gone where one could still do it (69-the-big-night board, order 245).</summary>
    (string What, string How) _ownTip; string[] TipLines => _begun || Over || _page != null || _ownTip.What == null ? [] : [.. Broken(_ownTip.What, TipWide), .. Broken(_ownTip.How, TipWide)]; const float TipWide = 620;
    /// <summary>For the check: the tip as it stands in the picture.</summary>
    public string TipSays { get; private set; } = "";
    float WriteTip(SpacePane p, float mid, float y) { var lines = TipLines; int first = lines.Length == 0 ? 0 : Broken(_ownTip.What, TipWide).Count(); for (int i = 0; i < lines.Length; i++) p.Words(mid, y + High1 * i, lines[i], i < first ? Look.Muted : Bright, middle: true); TipSays = string.Join(" ", lines); return High1 * lines.Length; }
    /// <summary>How far down those lines will reach, before they are written: a picture is chosen in the moment in which the battle stops, and the words come after it. No Way Out: the Homeward for which it had stopped lay with its name under these very words (the critic of 27 December).</summary>
    float ClockFoot() => 46 + High1 * (UnderClock().Count(l => l != "") + TipLines.Length) + (HotSays != "" || TaskSays != "" ? High1 : 0) + (CanFollow ? FollowHigh + 6 : 0) + LetGoHigh;
    void WriteBalance(SpacePane p)
    {
        float mid = MathF.Round(Wide.X / 2); bool stands = _host.Paused && !Over; int at = Math.Max(0, (int)_clock); p.Words(mid, 12, $"{at / 60}:{at % 60:00}", stands ? Amber : Bright, middle: true); float under = 46; under += WriteLetGo(p, mid, under); /* first, so that it never moves: "Space goes on" went, the button jumped to its place, and the second click there ended the battle (the critic, 28 December) */ under += WriteFollow(p, mid, under); /* and this one too: the battle stopped under the pointer, the button went down two lines, the click on its old place was one on the clock, and the question "Fight on, or bring the others home?" was answered with "Fight on" (its critic, 29 December) */ float words = under; foreach (string line in UnderClock()) if (line != "") { p.Words(mid, under, line, Amber, middle: true); under += High1; } under += WriteHot(p, mid, under); under += WriteTip(p, mid, under); _clockWide = p.Broad(44); float broad = Math.Max(260, _clockWide + 16); _underClock = under > 46 ? new Rect2(mid - broad / 2, 44, broad, under - 40) : default; /* as wide as its widest line: "The Tender lies there" stood in "97% of your fleet left" */ _clockBox = new Rect2(mid - 30, 6, 60, stands && !CanLetGo && !CanFollow ? 62 : 30); p.Spots.Add(new(_clockBox, "clock", 0)); if (stands && (CanLetGo || CanFollow)) p.Spots.Add(new(new Rect2(mid - 60, words, 120, High1), "clock", 0)); var ask = new Rect2(Wide.X - 34, 6, 30, 30); if (!Over) { p.Words(ask.GetCenter().X, 12, "?", ask.HasPoint(Pointer) ? Bright : Look.Muted, middle: true); p.Spots.Add(new(ask, "help", 0)); }
        float most = 0; foreach (bool own in new[] { true, false })
        {
            bool Fallen(int s) => _away.Contains(s) || _log.Deaths.Any(d => d.Ship == s); float Fell(int s) => _log.Deaths.Select(d => (d.At, d.Ship)).Concat(_log.Lefts).Where(d => d.Ship == s).Select(d => d.At).DefaultIfEmpty(9999).Max();
            var all = _log.Ships.Where(s => s.Hand == own && Met(s.Id)).ToArray(); var ships = all.OrderBy(s => Fallen(s.Id)).ThenByDescending(s => Fell(s.Id)).Take(Math.Max(Rules.SpaceFleet.MostShips, all.Count(s => !Fallen(s.Id)))).OrderByDescending(s => s.Length).ThenBy(s => s.Id).ToArray(); if (ships.Length == 0) continue; // whoever comes later takes the place of one that is gone
            float step = Math.Min(Step1, 330f / ships.Length), wide = step * ships.Length, whole = 0, left = 0; foreach (var k in _log.Ships.Where(s => s.Hand == own && (all.Contains(s) ? !ships.Contains(s) : own && StillWaits(s.Id)))) { var c = _view.Data[k.Class]; whole += c.HullMilli + c.ShieldMilli; if (StillWaits(k.Id)) left += c.HullMilli + c.ShieldMilli; } /* the strip counts those too that have no icon */ most = Math.Max(most, wide);
            for (int i = 0; i < ships.Length; i++)
            {
                var k = ships[i]; var c = _view.Data[k.Class]; var now = _view.Ship(k.Id); bool gone = Fallen(k.Id); whole += c.HullMilli + c.ShieldMilli; if (!gone) left += now != null ? now.Hull + now.Shield : LastHull(k.Id) * c.HullMilli + c.ShieldMilli;
                var box = new Rect2(own ? mid - From1 - (i + 1) * step : mid + From1 + i * step, 6, step, 38); var of = SpaceIcons.Class(k.Class, own ? "you" : "enemy"); bool hot = k.Id == _edgeOver || k.Id == _under; float dark = gone ? 0.28f : now == null ? 0.6f : now.Hull < c.HullMilli * Dying && _real % 0.8f > 0.5f ? 0.25f : 1;
                if (hot) p.Fill(box.Position.X + 2, 9, step - 4, 26, Look.Line); p.Picture(box.GetCenter().X - of.GetWidth() / 2f, 14, of, 1, dark, !own); p.Spots.Add(new(box, "ship", k.Id));
            }
            float full = MathF.Round(wide * left / Math.Max(1, whole)); p.Fill(own ? mid - From1 - wide : mid + From1, 38, wide, p.Half(3), Look.Line); if (full > 0) p.Fill(own ? mid - From1 - full : mid + From1, 38, full, p.Half(3), own ? Ui.You : Ui.Enemy);
        }
        p.Box = new Rect2(mid - From1 - most, 6, 2 * (From1 + most), 38); p.Dark = new Rect2(mid - From1 - most + 40, -10, 2 * (From1 + most) - 80, under > 46 ? under + 2 : 20); p.Fades = new Vector4(130, 0, 130, under > 46 ? 40 : 64); // dark to the foot of the last line (QA-203)
    }
}
