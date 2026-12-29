using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The ring round a ship is found over any ground, also when its shield is gone (order 240). It reads the picture, so it needs a screen. --space-trial circle [place=yard] [fleet=Rake*4] [across=15500] [shots=DIR]
public partial class SpaceFilm
{
    IEnumerable<int> Circles()
    {
        foreach (int i in Stage(Opt("fleet", "Rake*4"), Rules.SpaceFleet.Parse(Opt("foe", "Warrant")))) yield return i; if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(2)) yield return i; if (F("across", 0) is > 0 and var across) { Over(Middle(), across, 0); yield return 0; } var said = new List<string>(); float least = 1;
        foreach (float full in new[] { 1f, 0.5f, 0f })
        {
            _c.Scene.Rings(_ => full); Draws(true); for (int i = 0; i < 3; i++) yield return 0; var shot = GetViewport().GetTexture().GetImage(); if (Opt("shots", "") is { Length: > 0 } dir) shot.SavePng($"{dir}/{Opt("place", "yard")}-{full * 100:000}.png"); var bounds = new Rect2I(Vector2I.Zero, shot.GetSize()); float per = shot.GetWidth() / Size.X;
            foreach (var s in View.Ships.Where(s => s.Side == _c.Side))
            {
                float r = SpaceScene.SideRing(_c.Scene.Ships[s.Id]); var at = _c.Scene.Ships[s.Id].Node.Position; int seen = 0, clear = 0;
                for (int i = 0; i < 360; i++)
                {
                    var p = _c.Scene.Cam.UnprojectPosition(at + new Vector3(Mathf.Sin(Mathf.DegToRad(i)), 0, -Mathf.Cos(Mathf.DegToRad(i))) * r); if (!new Rect2(Vector2.Zero, Size).Grow(-6).HasPoint(p) || _c.UnderPanel(p)) continue; seen++; bool blue = false;
                    for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) if (bounds.HasPoint((Vector2I)(p * per) + new Vector2I(x, y))) { var c = shot.GetPixelv((Vector2I)(p * per) + new Vector2I(x, y)); blue |= c.B > 0.42f && c.B - c.R > 0.22f; }
                    if (blue) clear++;
                }
                if (seen < 180) continue; float share = clear / (float)seen; said.Add($"{full * 100:0}: {s.Class.Name} {share * 100:0}"); if (full == 0) least = Math.Min(least, share);
            }
            Draws(false);
        }
        GD.Print($"     {Opt("place", "yard")}, parts of 100 that are clearly blue: {string.Join(", ", said)}"); Check("a ring without a shield is found over this ground", said.Any(w => w.StartsWith("0:")) && least >= 0.4f, $"the faintest has {least * 100:0} of 100 parts clearly blue");
    }
}
