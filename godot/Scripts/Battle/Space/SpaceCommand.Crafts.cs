using System;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

// Far out a squadron is a few points long and gets lost between the stars: then a small arrow in the colour of its side lies over it, as the class icon stands over a ship (70-the-battle-screen, C1). A fighter's is slim and open behind, a bomber's broad and full.
public partial class SpaceCommand
{
    const float CraftFar1 = 19, CraftFar0 = 14, CraftDies = 0.9f; // points a fighter is long on the screen: from here on its mark fades in, there it is whole; and for how many seconds the place where one was shot down is marked
    static readonly Vector2[] Slim = [new(6, 0), new(-5, 3.6f), new(-2.4f, 0), new(-5, -3.6f)], Broad = [new(6, 0), new(0.5f, 5), new(-4.5f, 5), new(-3, 0), new(-4.5f, -5), new(0.5f, -5)];
    /// <summary>For the checks: how many marks stood in the last picture.</summary>
    public int CraftMarks { get; private set; }

    void DrawCrafts(Overlay on)
    {
        CraftMarks = 0; foreach (var q in _s.Wing.All)
        {
            float strong = Math.Clamp((CraftFar1 - q.Drawn / Pixel(q.Way(_clock))) / (CraftFar1 - CraftFar0), 0, 1); if (strong <= 0) continue; var ink = q.You ? Ui.You : Ui.Enemy;
            if (_clock >= q.Dead) // shot down: four short lines that run apart
            {
                float gone = (_clock - q.Dead) / CraftDies; if (gone >= 1 || !q.Seen(q.Dead - 0.1f)) continue; var there = Screen(q.Way(q.Dead)); for (int i = 0; i < 4; i++) { var way = Vector2.FromAngle(Mathf.Pi / 4 + i * Mathf.Pi / 2); on.DrawLine(there + way * (3 + 7 * gone), there + way * (6 + 10 * gone), new Color(ink.Lightened(0.35f), strong * (1 - gone)), 1.5f, true); }
                continue;
            }
            if (!q.Flies(_clock)) continue; var at = q.Way(_clock); var mid = Screen(at); if (!GetViewportRect().HasPoint(mid) || _panes.Any(p => p.Holds && p.On && p.Box.HasPoint(mid))) continue; if (_nameBoxes.Any(b => b.HasPoint(mid))) strong *= 0.35f; // a name under it can still be read
            var nose = (Screen(at + q.Nose(_clock) * 100) - mid).Normalized(); if (nose == Vector2.Zero) nose = Vector2.Up; var form = (Bombs(q) ? Broad : Slim).Select(p => mid + nose * p.X + nose.Orthogonal() * p.Y).ToArray();
            on.DrawPolyline([.. form, form[0]], new Color(Look.Bg, 0.75f * strong), 3, true); on.DrawColoredPolygon(form, new Color(ink, strong)); CraftMarks++;
        }
    }
    bool Bombs(SpaceSquadron q) => _view.Data[q.Kind.Name].Fighter is { Torpedoes: > 0 };
}
