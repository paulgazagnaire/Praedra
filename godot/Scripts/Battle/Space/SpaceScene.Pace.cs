using System;
using System.Collections.Generic;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// Keeps a big battle smooth (order 151). When the pictures come too slowly (<see cref="SpacePace"/>), first the thick clouds are drawn smaller and in fewer steps, then the sky, the haze and the dust, then there are fewer puffs of smoke, and only at
/// the very end the whole space picture gets smaller (not the words, not the panels), because that makes ships softer too. Each goes over in half a second.
/// </summary>
public partial class SpaceScene
{
    enum Less { Clouds, Haze, Smoke, Size85, Size75 }
    /// <summary>"Keep it smooth" on the "?" page.</summary>
    public static bool Smoothly = true;
    static readonly bool Asked = Array.IndexOf(OS.GetCmdlineUserArgs(), "--space-pace") >= 0; bool? _keeps; SpacePace _pace; List<Less> _ladder; readonly float[] _less = new float[3]; double _paced; float _full;

    /// <summary>Once for every picture of the running game (films, stills and checks draw as well as they can, however long it takes). counts: whether how long it takes says anything about the battle; a page that lies over it is slow for itself.</summary>
    public void KeepPace(bool counts)
    {
        _keeps ??= RenderingServer.GetVideoAdapterType() != RenderingDevice.DeviceType.Cpu || Asked; if (_keeps == false) return; // a cloud machine without a graphics chip is always slow; --space-pace: there too, to look at it
        if (_pace == null) { _ladder = new(); if (_clouds.Mats.Count > 0) _ladder.Add(Less.Clouds); if (_clouds.Mats.Count > 0 || _seen.Skies.Count > 0) _ladder.Add(Less.Haze); _ladder.AddRange([Less.Smoke, Less.Size85, Less.Size75]); _pace = new SpacePace { Steps = _ladder.Count }; _full = Parts.Sharp; }
        double now = Time.GetTicksUsec() / 1e6; float hertz = DisplayServer.ScreenGetRefreshRate(), dt = (float)Math.Clamp(now - _paced, 0, 0.1); _paced = now;
        if (!Smoothly || !counts || !Asked && !GetWindow().HasFocus()) _pace.Away(); else if (_pace.Picture(now, hertz > 20 ? 1000 / hertz : 1000 / 60.0)) GD.Print($"battle drawn at step {_pace.Step} of {_pace.Steps} ({(_pace.Step == 0 ? "everything" : _ladder[_pace.Step - 1])}), {_pace.Took:0.0} ms a picture before");
        _lowest = Math.Max(_lowest, _pace.Step);
        bool On(Less what) => Smoothly && _ladder.IndexOf(what) is >= 0 and var at && at < _pace.Step;
        for (int i = 0; i < _less.Length; i++) { float to = On((Less)i) ? 1 : 0; if (_less[i] == to) continue; _less[i] = Mathf.MoveToward(_less[i], to, dt / (float)SpacePace.Eases); Simpler((Less)i, _less[i]); }
        float sharp = _full * (On(Less.Size75) ? 0.75f : On(Less.Size85) ? 0.85f : 1); if (Parts.Sharp != sharp) { Parts = Parts with { Sharp = sharp }; GetViewport().Scaling3DScale = sharp; }
    }

    /// <summary>For the battle's line in battle-speed.csv: the step it is at, the lowest it has been at, and how many there are.</summary>
    public (int Now, int Most, int Of) Paces => (_pace?.Step ?? 0, _lowest, _pace?.Steps ?? 0); int _lowest;

    /// <summary>For stills: the first so many steps down, at once.</summary>
    public void Simpler(int steps) { for (int i = 0; i < Math.Min(steps, _less.Length); i++) Simpler((Less)i, _less[i] = 1); }
    void Simpler(Less what, float much) { much = Mathf.SmoothStep(0, 1, much); if (what == Less.Clouds) _clouds.Simpler(much); else if (what == Less.Smoke) Bursts.Fewer = much; else { _clouds.Thinner(much); _dustMat.Put("fewer", much); foreach (var s in _seen.Skies) s.Share = 1 - much / 3; } }
}
