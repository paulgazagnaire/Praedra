using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The names of what the shaders are told in every picture, each of them made once. A bare text there makes a new name for the engine in every call: rubbish that has to be swept away, and that sweep is what
/// killed the game now and then (69-the-big-night, board of 05:57).
/// </summary>
static class Par
{
    public static readonly StringName
        Colour = "colour",
        Fade = "fade",
        Fades = "fades",
        Full = "full",
        Lit = "lit",
        Many = "many",
        Near = "near",
        Picked = "picked",
        Place = "place",
        Points = "points",
        ScreenScale = "screen_scale",
        SpaceGrey = "space_grey",
        Word = "word";
}
