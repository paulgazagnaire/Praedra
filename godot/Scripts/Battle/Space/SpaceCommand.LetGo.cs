using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// "Let them go" (order 219): when all that is left of theirs runs, one key or one click under the clock ends the battle there and then, with the ships he has left. It stays there as long as it is so: no stop, no window. And the news says once which of his ships can still catch one. rule: m7-space-battle §19.11
public partial class SpaceCommand
{
    float _runsAll = -1, _lookedAt; bool _toldCatch; const float LetGoWide = 132, StaysSo = 2; // seconds that they all run before it stands there, so that it does not flash
    /// <summary>He may let them go, and it stands under the clock.</summary>
    public bool CanLetGo => _runsAll >= 0 && _clock - _runsAll >= StaysSo && !Watching && !Over && !Opening;
    /// <summary>In every picture: since when they all run.</summary>
    void MindRunners()
    {
        if (!_view.MayLetGo || Watching || Over) { _runsAll = -1; return; } if (_runsAll < 0) _runsAll = _clock; if (_toldCatch || !CanLetGo || _clock - _lookedAt is >= 0 and < 0.5f) return; _lookedAt = _clock;
        if (Catches() is not { } it) return; _toldCatch = true; Put(it.Ship, $"Your {Which(it.Ship)} can still catch the {_log.Ships[it.Foe].Class}.", false);
    }
    /// <summary>
    /// The one of his ships with real guns that has an enemy who runs in reach soonest before that one has jumped: with time to spare, and none that has one in reach already, for that one fires and everybody sees it.
    /// </summary>
    (int Ship, int Foe)? Catches()
    {
        (int, int)? best = null; float most = ToSpare; foreach (var foe in _view.Ships.Where(s => s.Side != Side && s.Leaving)) if (Goes(foe.Id) is { } going && !float.IsNaN(going.Seconds)) foreach (var s in Own().Where(s => !Retreats(s.Id) && s.Guns.Any(g => g.Gun != Rules.GunKind.Ciws)))
            if (InReach(s, foe) is { } takes && !float.IsNaN(takes) && takes > 0 && going.Seconds - takes > most) (best, most) = ((s.Id, foe.Id), going.Seconds - takes); return best;
    }
    const float ToSpare = 20; // seconds that it must have him in reach before he is gone

    int Runners => _log.Ships.Count(s => s.Hand != (Side == 0) && !_away.Contains(s.Id) && !StillWaits(s.Id) && _log.Deaths.All(d => d.Ship != s.Id));
    /// <summary>For the check: where it stands.</summary>
    public Rect2 LetGoBox => _balance.Named("letgo")?.Box ?? default;
    string LetGoWords => Runners == 1 ? "Let it go" : "Let them go";
    void LetThemGo() { if (!CanLetGo || Own().FirstOrDefault() is not { } any) return; _host.Give(Rules.SpaceOrder.LetGo(any.Id)); if (_host.Paused) TogglePause(); }
    /// <summary>Under the clock; returns how much room it took.</summary>
    float WriteLetGo(SpacePane p, float mid, float y)
    {
        if (!CanLetGo) return 0; var box = new Rect2(mid - LetGoWide / 2, y + 2, LetGoWide, FollowHigh); bool on = box.HasPoint(Pointer); if (on) p.Fill(box.Position.X, box.Position.Y, box.Size.X, box.Size.Y, new Color(Ui.You, 0.25f)); p.Frame(box, on ? Ui.You : Look.Line); string key = TacticalLook.KeyLabel(Key.Y);
        float wide = SpacePane.Wide(LetGoWords), all = wide + 10 + SpacePane.Wide(key), x = MathF.Round(mid - all / 2); p.Words(x, box.Position.Y + 2, LetGoWords, on ? Bright : Look.Text); p.Words(x + wide + 10, box.Position.Y + 2, key, Look.Muted); p.Spots.Add(new(box, "letgo", 0)); return FollowHigh + 6;
    }
}
