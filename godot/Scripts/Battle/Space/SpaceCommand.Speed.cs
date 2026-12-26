using System;
using Godot;

namespace PraedraViewer.Battle.Space;

// How light this battle runs on this computer (order 151): noted in every picture of the running game, said in one line on the "?" page, and kept in one line of a small file. Films and checks that step the battle by hand are not measured.
public partial class SpaceCommand
{
    /// <summary>For the check of the page: seconds that were made up.</summary>
    internal SpaceMeter Meter = new(); Rid? _weighed;

    void Weigh()
    {
        if (ByHand > 0 || Filmed != null) return; if (Over) { WriteSpeed(); return; } /* it is over: the line is kept now, whatever becomes of the game behind the end card */ if (_weighed == null) { _weighed = GetViewport().GetViewportRid(); RenderingServer.ViewportSetMeasureRenderTime(_weighed.Value, true); }
        Meter.Picture(Time.GetTicksUsec() / 1e6, Engine.GetFramesDrawn(), RenderingServer.ViewportGetMeasuredRenderTimeGpu(_weighed.Value), LastPicture + RenderingServer.ViewportGetMeasuredRenderTimeCpu(_weighed.Value) + RenderingServer.GetFrameSetupTimeCpu(), _page == null && (GetWindow().HasFocus() || Unseen));
    }
    static readonly bool Unseen = RenderingServer.GetVideoAdapterType() == RenderingDevice.DeviceType.Cpu; // a machine without a graphics chip has no desktop either: its window never has the keyboard

    void WriteSpeed()
    {
        if (_weighed is not { } view) return; _weighed = null; RenderingServer.ViewportSetMeasureRenderTime(view, false); if (!Meter.Enough) return;
        SpaceMeter.Keep(Meter.Line($"{DateTime.Now:yyyy-MM-dd HH-mm-ss}", SpaceRecords.Version, Setup + (Watching ? " watched" : ""), _s.Map.Title, _log.Ships.Length, GetWindow().Size, _s.Parts.Sharp, DisplayServer.ScreenGetRefreshRate(), _s.Paces, RenderingServer.GetVideoAdapterName()), SpaceMeter.Path);
    }
}
