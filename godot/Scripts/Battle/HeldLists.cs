using System;
using Godot;

namespace PraedraViewer.Battle;

/// <summary>Hands lists of points to a mesh and holds them until the engine has read them. Godot's own call (AddSurfaceFromArrays) does not: .NET may throw a list away while the
/// engine still reads it ("p_arrays.size() != ARRAY_MAX", 2026-12-25), and then the surface is missing or the game dies. Never call AddSurfaceFromArrays anywhere else.</summary>
public static class HeldLists
{
    // for null the library makes new ones inside the call, and nobody holds those either
    static readonly Godot.Collections.Array<Godot.Collections.Array> NoShapes = new();
    static readonly Godot.Collections.Dictionary NoLods = new();

    /// <summary>An empty set of lists, one place for each kind.</summary>
    public static Godot.Collections.Array New() { var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); return a; }

    public static void Fill(this ArrayMesh mesh, Mesh.PrimitiveType kind, Godot.Collections.Array lists, Mesh.ArrayFormat flags = 0)
    {
        mesh.AddSurfaceFromArrays(kind, lists, NoShapes, NoLods, flags);
        GC.KeepAlive(lists); GC.KeepAlive(NoShapes); GC.KeepAlive(NoLods); GC.KeepAlive(mesh);
    }
}
