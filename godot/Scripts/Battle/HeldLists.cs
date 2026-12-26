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

    /// <summary>The same, and beside it simpler versions of the same triangles for far away: Godot takes the coarsest one whose fault is smaller than a point of the screen. The corners stay the same ones, so a version costs only its list.</summary>
    public static void FillWithFar(this ArrayMesh mesh, Godot.Collections.Array lists)
    {
        using var simple = new ImporterMesh(); using var bones = new Godot.Collections.Array(); simple.AddSurface(Mesh.PrimitiveType.Triangles, lists, NoShapes, NoLods); simple.GenerateLods(60, 25, bones);
        var far = new Godot.Collections.Dictionary(); for (int i = 0; i < simple.GetSurfaceLodCount(0); i++) far[simple.GetSurfaceLodSize(0, i)] = simple.GetSurfaceLodIndices(0, i);
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, lists, NoShapes, far); GC.KeepAlive(lists); GC.KeepAlive(NoShapes); GC.KeepAlive(NoLods); GC.KeepAlive(far); GC.KeepAlive(mesh);
    }
}
