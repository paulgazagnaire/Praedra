using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Engines that burn beyond the player's sight (sheet m7-space-battle §24): a broken ring as wide as nobody knows better, a question mark, and how big it is. An order there goes after it, wherever it flies.
public partial class SpaceCommand
{
    static string Big(Rules.ContactSize s) => s switch { Rules.ContactSize.Large => "a big ship", Rules.ContactSize.Medium => "a medium ship", _ => "a small ship" };
    Vector3 At(Rules.Contact c) { float since = _clock - _view.Tick * SpaceLog.Tenth; return SpaceLog.Place(c.X, c.Y) + SpaceLog.Back(c.VX / 1e5f, c.VY / 1e5f) * Math.Clamp(since, -0.2f, 0.2f); }
    float Blur => _view.Data.Params.ContactBlurM;
    Rules.Contact Unknown(Vector2 p) => _view.Contacts.Select(c => (c, Off: Screen(At(c)).DistanceTo(p))).Where(q => q.Off < Math.Max(18, Blur / Pixel(At(q.c)))).OrderBy(q => q.Off).Select(q => q.c).FirstOrDefault();
    void DrawUnknown()
    {
        var on = _overPanel || _left || _right || _mouse.X < 0 || _under >= 0 ? null : Unknown(_mouse); foreach (var c in _view.Contacts)
        {
            if (_log.Arrivals.Any(a => !Yours(a.Ship) && _clock - a.At is >= 0 and < CameStays && a.Place.DistanceTo(At(c)) < Blur)) continue; // it has just come out of the Deep and the news has named it: "?" on its hull asked who that is (the critic of build 33)
            var at = At(c); float r = Math.Max(Blur, 14 * Pixel(at)), turn = _real * 0.25f, old = (_view.Tick - c.Heard) / (float)_view.Data.Params.ContactStaysTicks, strong = (c == on ? 1.3f : 0.8f) * (1 - 0.6f * Math.Clamp(old, 0, 1)); for (int i = 0; i < 6; i++) _over.Circle(at, r, Foe * strong, 1.6f, turn + i * Mathf.Tau / 6, turn + (i + 0.55f) * Mathf.Tau / 6); // it pales while its engines rest
            var there = Screen(at) + new Vector2(0, 6); if (c == on || !_lost.Any(l => l.Box.Grow(12).HasPoint(there))) Say(there, c == on ? "? " + Big(c.Size) : "?", Orange); // where it says already who was there it needs no question mark
        }
    }
    /// <summary>A ship the player has seen and lost that may be the one that burns there: as big, and it could have got there since. The nearest one. "Nobody sees it yet" was said of a Hauler that had been in plain sight six seconds before (the critic of 27 December).</summary>
    Rules.MarkView Perhaps(Rules.Contact c) => _view.Marks.Where(m => Rules.SpaceBattle.SizeOf(m.Class) == c.Size).Select(m => (m, Off: Place(m.Motion).DistanceTo(At(c)))).Where(q => q.Off < Blur + (_view.Tick - q.m.Tick) * (q.m.Class.TopSpeed / 1e6f)).OrderBy(q => q.Off).Select(q => q.m).FirstOrDefault();
    void TellUnknown(Rules.ContactChanged q)
    {
        if (!q.On || _view.Contacts.FirstOrDefault(c => c.Number == q.Number) is not { } c) return; if (_said.TryGetValue((-2, "unknown"), out float before) && _clock - before < NewsAgain) return; _said[(-2, "unknown")] = _clock; Put(-1, Perhaps(c) is { } m ? $"Engines at the \"?\": perhaps the {m.Class.Name}, out of sight for {Math.Max(1, (_view.Tick - m.Tick) / 10)} s." : $"Engines out there, at the \"?\": {Big(c.Size)}. Nobody sees it yet.", false);
    }
}
