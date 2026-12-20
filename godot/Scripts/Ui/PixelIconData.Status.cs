// Paul 2026-12-19: a leader's status as an icon, drawn as code like every icon (no image files, Paul 2026-11-18). Not made by
// pixelicon.py: the source is Paul's icon sheet in Paper ("All game icons - calm colours - 2026-11-28" > Leaders > Injured), package
// praedra/specs/ui/paper/injured-icon-2026-12-19/injured.py. Flat, one tone, drawn at 2x in the calm Good green.
using System.Collections.Generic;
using Godot;

namespace PraedraViewer;

public static partial class PixelIconData
{
    /// <summary>Set "status": '2' = the ink, '.' = empty, row 0 at the top.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Status = new Dictionary<string, string[]>
    {
        // a heartbeat line (Paul's reference, 2026-12-19 "make it green so it's visible")
        ["injured"] = new[]
        {
            "................",
            "................",
            ".........2......",
            ".........2......",
            ".........2......",
            "........2.2.....",
            ".....2..2.2.....",
            "....22..2.2.....",
            "....2.2.2.2.....",
            ".222..22..2.222.",
            ".......2..2.2...",
            ".......2...22...",
            "...........2....",
            "...........2....",
            "...........2....",
            "................",
        },
    };

    /// <summary>The injured icon's ink: the calm Good ramp's mid tone (Ramps["good"][1]), #6DBA8D on Paul's frame.</summary>
    public static readonly Color InjuredInk = new("6dba8d");
}
