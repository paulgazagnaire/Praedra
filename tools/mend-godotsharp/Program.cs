using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

// The sudden death of the game (found by the Admiral on 2026-12-25; qa/crash-log.md). Every text we hand to the engine as a name makes a StringName, thousands a second in
// a battle. When .NET throws one away, GodotSharp 4.7.1 gives the engine the bare address of a field INSIDE that object (StringName.Dispose: NativeValue.DangerousSelfRef),
// and nothing holds the object in its place. The engine lets go of the name and then writes zero to that address. If .NET moves the object in that moment, the zero lands in
// somebody else's memory, and the game dies there or a little later: "Disposable not registered", signal 11, signal 6. NodePath, Array, Dictionary and Variant do the same.
//
// The game's project (godot/PraedraViewer.csproj) calls this by itself: after a build for the editor's own library, after a publish for the one that is packed. The check of the
// new battle (SpaceDoorCheck) throws names away under fire and dies when it was forgotten.
//
// Mended: the handle is copied to the stack, the field is cleared, and the engine gets the address of the copy.
//
//   dotnet run --project tools/mend-godotsharp -- GodotSharp.dll...            mends the files where they lie; a mended one stays as it is
//   dotnet run --project tools/mend-godotsharp -- --check GodotSharp.dll...    changes nothing, leaves with 1 when one is not mended
//
// A new version of Godot: look whether StringName.Dispose still does it. If the methods look different the tool stops with an error and changes nothing.

bool check = args.Contains("--check");
var files = args.Where(a => a != "--check").ToArray();
if (files.Length == 0) { Console.Error.WriteLine("which GodotSharp.dll?"); return 2; }
string[] types = ["Godot.StringName", "Godot.NodePath", "Godot.Collections.Array", "Godot.Collections.Dictionary", "Godot.Variant/Disposer"];
int wrong = 0;
foreach (string file in files)
{
    using var module = ModuleDefinition.ReadModule(new MemoryStream(File.ReadAllBytes(file)));
    var ill = types.Select(t => Dispose(module, t)).Where(m => !Mended(m)).ToArray();
    if (check) { Console.WriteLine($"{file}: {types.Length - ill.Length} of {types.Length} mended"); if (ill.Length > 0) wrong++; continue; }
    foreach (var m in ill) Mend(m);
    if (ill.Length > 0) { string fresh = $"{file}.{Environment.ProcessId}"; module.Write(fresh); File.Move(fresh, file, true); }
    Console.WriteLine($"{file}: {ill.Length} mended now, {types.Length - ill.Length} before");
}
return wrong > 0 ? 1 : 0;

static MethodDefinition Dispose(ModuleDefinition module, string name) =>
    (module.GetType(name) ?? throw new InvalidDataException("no " + name)).Methods.Single(m => m.Name == "Dispose" && m.Parameters.Count == 1);

// the untouched methods never clear a field
static bool Mended(MethodDefinition m) => m.Body.Instructions.Any(i => i.OpCode == OpCodes.Initobj);

static void Mend(MethodDefinition m)
{
    var code = m.Body.Instructions;
    int at = Enumerable.Range(0, Math.Max(0, code.Count - 2)).FirstOrDefault(i => code[i].OpCode == OpCodes.Ldarg_0 && code[i + 1].OpCode == OpCodes.Ldflda && code[i + 2].Operand is MethodReference { Name: "get_DangerousSelfRef" }, -1);
    if (at < 0) throw new InvalidDataException(m.FullName + " does not look as expected");
    var field = (FieldReference)code[at + 1].Operand; var self = code[at + 2]; var il = m.Body.GetILProcessor();
    var copy = new VariableDefinition(field.FieldType); m.Body.Variables.Add(copy); m.Body.InitLocals = true;
    // this.NativeValue.DangerousSelfRef...  ->  var copy = this.NativeValue; this.NativeValue = default; copy.DangerousSelfRef...
    il.Remove(code[at + 1]);
    foreach (var i in new[] { il.Create(OpCodes.Ldfld, field), il.Create(OpCodes.Stloc, copy), il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldflda, field), il.Create(OpCodes.Initobj, field.FieldType), il.Create(OpCodes.Ldloca, copy) }) il.InsertBefore(self, i);
}
