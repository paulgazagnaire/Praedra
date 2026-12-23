using System;
using System.IO;
using System.Linq;
using Godot;
using Praedra.Core.Clock;
using Praedra.Core.Setup;
using Side = Praedra.Core.Clock.Side;
namespace PraedraViewer;

/// <summary>
/// `--tour LIST DIR [SAVE]`: photographs every screen of a list in one run, always at the same moment, so that two versions or two drawing modes of the game
/// can be compared dot by dot (tools/screen-compare/). A line of the list is `name|options`, with the same options as a single `--screenshot`, plus
/// `--menu`, `--battle-test`, `--newgame [--side Collective]` and `--frames N` (pictures drawn before the photo, 40 unless given).
/// Every other screen opens SAVE. Start it with `--fixed-fps 30`.
/// </summary>
public partial class Main
{
    static ulong _tourFrom; static bool _touring; // never set back: a tour ends by closing the game
    /// <summary>The clock moving marks and fires on the map run on, in milliseconds. During a tour it counts pictures, so a slow computer draws the same.</summary>
    public static ulong DrawMs => _touring ? 100000 + (Engine.GetProcessFrames() - _tourFrom) * 1000 / 30 : Time.GetTicksMsec();

    async void Tour(string list, string dir, string save)
    {
        int failed = 0;
        try
        {
            DirAccess.MakeDirRecursiveAbsolute(dir);
            GD.Print($"TOUR in {RenderingServer.GetCurrentRenderingMethod()} on {RenderingServer.GetVideoAdapterName()}, window {GetWindow().Size}");
            var lines = File.ReadAllLines(list).Where(l => l.Contains('|') && l[0] != '#').ToList();
            foreach (string line in lines)
            {
                int bar = line.IndexOf('|'); string name = line[..bar].Trim();
                _args = line[(bar + 1)..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                _tourFrom = Engine.GetProcessFrames(); _touring = true;
                GalaxyView.Look = SectorLook.Territory; // a screen before may have changed it
                try
                {
                    if (_args.Contains("--menu")) ShowMenu();
                    else if (_args.Contains("--battle-test")) ShowBattleSetup();
                    else if (_args.Contains("--newgame")) StartGame(GameSession.New(GameBoot.LoadData(), Arg("--side") == "Collective" ? Side.Collective : Side.Hand, Preset.Medium, Praedra.Core.Battle.BattleRuleset.New, 1), applyArgs: true);
                    else
                    {
                        var s = GameBoot.ReadSave(save) ?? throw new Exception("no save " + save);
                        StartGame(GameSession.Load(GameBoot.LoadData(), s.player, s.json, s.level), applyArgs: true);
                    }
                }
                catch (Exception e) { failed++; GD.PrintErr($"TOUR FAILED {name}: {e}"); continue; }
                for (int i = int.TryParse(Arg("--frames"), out int n) ? n : 40; i > 0; i--) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}.png");
                GD.Print("shot " + name);
            }
            GD.Print($"TOUR DONE: {lines.Count - failed} of {lines.Count} screens");
        }
        catch (Exception e) { failed++; GD.PrintErr("TOUR FAILED " + e); }
        GetTree().Quit(failed == 0 ? 0 : 1);
    }
}
