using System;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// A picture that is worked out beside the window: only bytes, nothing of the engine. The engine's own pictures are made of it by the window's own thread. A worker that still holds one of those while the player leaves the game
/// takes the whole process down with it (seen on 2026-12-25 at 05:24).
/// </summary>
public sealed record Sheet(int Wide, int High)
{
    /// <summary>Four bytes a point, row by row; empty at first.</summary>
    public readonly byte[] Rgba = new byte[Wide * High * 4];
    public void Set(int x, int y, Color c) { int i = (y * Wide + x) * 4; Rgba[i] = B(c.R); Rgba[i + 1] = B(c.G); Rgba[i + 2] = B(c.B); Rgba[i + 3] = B(c.A); static byte B(float v) => (byte)(Math.Clamp(v, 0, 1) * 255); }
    /// <summary>Only on the window's own thread.</summary>
    public ImageTexture Texture() => ImageTexture.CreateFromImage(Image.CreateFromData(Wide, High, false, Image.Format.Rgba8, Rgba));
}
