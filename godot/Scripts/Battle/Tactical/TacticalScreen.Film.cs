using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Praedra.Core.TacticalBattle;
using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer.Battle;

// Battle film strips (Admiral, after #598/#599: "I need to see a battle the way a player does"). `-- --battle-script film-open|film-edict|
// film-carriers DIR` plays a whole battle at 1x with the computer admiral on both sides, fog on through the Hand's eyes, at the opening play
// camera; the only camera move is following the Hand fleet's centre. One picture every 10 s of battle time, one at each death the Hand sees,
// one of the end report; then one contact sheet a minute (six 10-s pictures, each stamped with its battle time). Pictures only, no checks:
// the exit code is 0 unless the run throws. Drawing only, nothing here touches a rule.
public partial class TacticalScreen
{
    /// <summary>Battle seconds between two pictures of the strip.</summary>
    const int FilmEverySeconds = 10;
    /// <summary>Stop after this much battle time even if the battle runs on (the engine's own cap is 20 minutes).</summary>
    const int FilmMaxSeconds = 14 * 60;

    Label _filmStamp;

    public async Task ScriptFilm(TacticalScript sc)
    {
        await Frames(10);
        string strip = sc.Kind;
        Directory.CreateDirectory(ProjectSettings.GlobalizePath(sc.OutDir));
        // the stamp a player would not see: top centre, so every picture says which strip and which second it is
        var layer = new CanvasLayer { Layer = 100 };
        AddChild(layer);
        _filmStamp = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _filmStamp.AddThemeFontSizeOverride("font_size", 30);
        _filmStamp.AddThemeColorOverride("font_color", new Color(1, 0.92f, 0.55f));
        _filmStamp.AddThemeColorOverride("font_outline_color", Colors.Black);
        _filmStamp.AddThemeConstantOverride("outline_size", 8);
        if (Ui.Operator != null) _filmStamp.AddThemeFontOverride("font", Ui.Operator);
        // bottom centre: the top holds the clock, the fight bar and the banner
        _filmStamp.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom);
        _filmStamp.OffsetTop = -44; _filmStamp.OffsetBottom = -8; _filmStamp.OffsetLeft = -400; _filmStamp.OffsetRight = 400;
        layer.AddChild(_filmStamp);

        sc.Log($"film {strip}: Hand {string.Join(", ", Setup.Hand.Select(x => $"{x.Class} x{x.Count}"))}; Collective {string.Join(", ", Setup.Collective.Select(x => $"{x.Class} x{x.Count}"))}; " +
            $"owner {Setup.Owner}, debris {Setup.Debris}%, field {_b.D} tiles, fog {(Setup.Fog ? "on (Hand's eyes)" : "off")}, speed {_speed}x");
        float startDist = _distGoal;
        var startYaw = _yawGoal;
        var frames = new List<(int Second, Image Img)>();
        int nextMark = 0, kills = KillsSeen, killShots = 0;
        bool breakShot = false, coverShot = false;
        if (_b.Phase == Phase.Deployment) BeginBattle();
        _paused = false;

        while (!_ended && _b.Tick < FilmMaxSeconds * 10)
        {
            FollowHand(startDist, startYaw);
            await Frames(1);
            int sec = _b.Tick / 10;
            if (KillsSeen > kills)
            {
                kills = KillsSeen;
                var (name, side, squad) = LastKill;
                _filmStamp.Text = $"{strip}   {TacticalLook.Clock(_b.Tick)}   {(side == Side.Hand ? "Hand" : "Collective")} {(squad ? "squadron" : "ship")} lost: {name}";
                await Frames(1);
                string file = $"{strip}-kill-{++killShots:00}-{sec / 60}m{sec % 60:00}s.png";
                GetViewport().GetTexture().GetImage().SavePng(sc.Path(file));
                sc.Log($"picture {file}");
            }
            // the computer admiral breaking off, and the first rearguard: a picture of each notice (Admiral on #609)
            if (_breakOff is (Side bs, _) && !breakShot)
            {
                breakShot = true;
                await Frames(3);
                _filmStamp.Text = $"{strip}   {TacticalLook.Clock(_b.Tick)}   {TacticalLook.SideName(bs)} breaks off";
                await Frames(1);
                string file = $"{strip}-breakoff-{sec / 60}m{sec % 60:00}s.png";
                GetViewport().GetTexture().GetImage().SavePng(sc.Path(file));
                sc.Log($"picture {file}; feed: {string.Join(" | ", _said.TakeLast(3))}");
            }
            if (_covering.Count > 0 && !coverShot)
            {
                coverShot = true;
                await Frames(3);
                string file = $"{strip}-covering-{sec / 60}m{sec % 60:00}s.png";
                GetViewport().GetTexture().GetImage().SavePng(sc.Path(file));
                sc.Log($"picture {file}; feed: {string.Join(" | ", _said.TakeLast(3))}");
            }
            if (sec >= nextMark)
            {
                _filmStamp.Text = $"{strip}   {TacticalLook.Clock(nextMark * 10)}";
                await Frames(1);
                var img = GetViewport().GetTexture().GetImage();
                string file = $"{strip}-{nextMark / 60}m{nextMark % 60:00}s.png";
                img.SavePng(sc.Path(file));
                frames.Add((nextMark, img));
                sc.Log($"picture {file} (tick {_b.Tick}, own {_own.Count(u => u.Side == Side.Hand && !u.IsSquadron)} ships, seen enemies {_view.Enemies.Count})");
                nextMark += FilmEverySeconds;
            }
        }
        // the last moment and the report
        _filmStamp.Text = $"{strip}   {TacticalLook.Clock(_b.Tick)}   end";
        await Frames(20);
        var last = GetViewport().GetTexture().GetImage();
        last.SavePng(sc.Path($"{strip}-end.png"));
        frames.Add((_b.Tick / 10, last));
        sc.Log($"picture {strip}-end.png; battle {(_ended ? "ended" : "still running at the film's limit")} at {TacticalLook.Clock(_b.Tick)}");
        if (_b.Result is TacticalResult r)
            sc.Log($"result: Hand {r.Summary.HandOutcome}, Collective {r.Summary.CollectiveOutcome}, first sight {TacticalLook.Clock(r.FirstSightTick)}, first shot {TacticalLook.Clock(r.FirstShotTick)}, " +
                $"Hand lost {r.Units.Count(u => u.Side == Side.Hand && u.End != UnitEnd.OnField && u.End != UnitEnd.Retreated)}, Collective lost {r.Units.Count(u => u.Side == Side.Collective && u.End != UnitEnd.OnField && u.End != UnitEnd.Retreated)}");
        // the ending banner is up now (Admiral on #610); the report opens after it
        sc.Log($"ending banner: {EndBannerText}");
        double waitFrom = Time.GetTicksMsec() / 1000.0;
        while (_ended && !ReportOpen && Time.GetTicksMsec() / 1000.0 - waitFrom < EndBannerSeconds + 3) await Frames(1);
        await Frames(5);
        await Shot(sc, $"{strip}-report.png");
        sc.Log($"REPORT {string.Join(" || ", ReportWords())}");

        // one sheet a minute: six pictures in three columns and two rows at half size
        for (int m = 0; m * 6 < frames.Count; m++)
        {
            var part = frames.Skip(m * 6).Take(6).ToList();
            int w = part[0].Img.GetWidth() / 2, h = part[0].Img.GetHeight() / 2, gap = 6;
            var sheet = Image.CreateEmpty(3 * w + 4 * gap, 2 * h + 3 * gap, false, Image.Format.Rgb8);
            sheet.Fill(new Color(0.1f, 0.1f, 0.12f));
            for (int i = 0; i < part.Count; i++)
            {
                var im = (Image)part[i].Img.Duplicate();
                im.Convert(Image.Format.Rgb8);
                im.Resize(w, h, Image.Interpolation.Bilinear);
                sheet.BlitRect(im, new Rect2I(0, 0, w, h), new Vector2I(gap + (i % 3) * (w + gap), gap + (i / 3) * (h + gap)));
            }
            string file = $"{strip}-sheet-minute-{m + 1}.png";
            sheet.SavePng(sc.Path(file));
            sc.Log($"sheet {file}: {string.Join(" ", part.Select(p => $"{p.Second / 60}:{p.Second % 60:00}"))}");
        }
        sc.Finish(GetTree());
    }

    /// <summary>The end report's words, top to bottom (headline, verdict, the field line, the tables).</summary>
    IEnumerable<string> ReportWords()
    {
        if (_reportScroll?.GetParent() is not Node v) yield break;
        var stack = new Stack<Node>(); stack.Push(v);
        var found = new List<Label>();
        while (stack.Count > 0) { var n = stack.Pop(); if (n is Label l && l.Visible) found.Add(l); foreach (Node c in n.GetChildren()) stack.Push(c); }
        foreach (var l in found.OrderBy(l => l.GlobalPosition.Y)) yield return l.Text.Replace("\n", " // ");
    }

    /// <summary>The film's only camera move: the opening play view (distance, turn, framing ahead of the fleet) kept over the Hand's live ships.</summary>
    void FollowHand(float dist, float yaw)
    {
        var mine = _own.Where(u => u.Side == Side.Hand && !u.IsSquadron).ToList();
        if (mine.Count == 0) mine = _own.Where(u => u.Side == Side.Hand).ToList();
        if (mine.Count == 0) return;
        var centre = mine.Select(u => TacticalLook.World(u.Anchor)).Aggregate(Vector3.Zero, (a, b) => a + b) / mine.Count;
        bool north = _b.View(Side.Hand).North;
        _pivotGoal = centre + new Vector3(0, 0, north ? 1 : -1) * TacticalLook.T * 4;
        _distGoal = dist;
        _yawGoal = yaw;
    }
}
