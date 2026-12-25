using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;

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
// The second fault, its cousin (found by the Development lead the same morning, "p_arrays.size() != ARRAY_MAX" once in ten battles): not one of the library's calls into the engine
// holds on to what it hands over. A list, name or value nobody needs after the call may be thrown away WHILE the engine still reads it, and the engine reads freed memory.
// Mended: every method that hands something to the engine keeps its own object, its arguments and the lists it makes for missing ones alive until the engine is back (GC.KeepAlive,
// which costs nothing: it only tells .NET how long a thing is in use).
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
    var disposer = module.GetType("Godot.Variant").Fields.Single(f => f.Name == "_disposer");
    var calls = module.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody && HandsOver(m) && Kept(m, disposer).Any()).ToArray(); var loose = calls.Where(m => !Holds(m)).ToArray();
    if (calls.Length < 10_000) throw new InvalidDataException($"{file}: only {calls.Length} methods call the engine, this library does not look as expected");
    if (check) { Console.WriteLine($"{file}: {types.Length - ill.Length} of {types.Length} mended, {calls.Length - loose.Length} of {calls.Length} calls hold what they hand over"); if (ill.Length + loose.Length > 0) wrong++; continue; }
    foreach (var m in ill) Mend(m);
    if (loose.Length > 0) disposer.IsAssembly = true; // was private to Variant
    foreach (var m in loose) Hold(m, disposer);
    if (ill.Length + loose.Length > 0) { string fresh = $"{file}.{Environment.ProcessId}"; module.Write(fresh); File.Move(fresh, file, true); }
    Console.WriteLine($"{file}: {ill.Length} mended now, {types.Length - ill.Length} before; {loose.Length} calls hold now, {calls.Length - loose.Length} before");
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

// a method that calls the engine, or takes the bare handle out of an object to pass it on
static bool HandsOver(MethodDefinition m) => m.DeclaringType.Name is not ("NativeCalls" or "NativeFuncs") && m.Body.Instructions.Any(i =>
    i.Operand is MethodReference { DeclaringType.Name: "NativeCalls" or "NativeFuncs" } or MethodReference { Name: "GetPtr" or "get_NativeValue" } or FieldReference { Name: "NativeValue" or "NativeVar" or "NativePtr" });

static bool Holds(MethodDefinition m) => m.Body.Instructions.Any(i => i.Operand is MethodReference { Name: "KeepAlive", DeclaringType.Name: "GC" });

// what has to live until the engine is back: the object itself and every argument .NET could throw away (of a Variant the part that owns its memory)
static System.Collections.Generic.IEnumerable<ParameterDefinition> Kept(MethodDefinition m, FieldDefinition disposer)
{
    if (m.HasThis && (!m.DeclaringType.IsValueType || m.DeclaringType == disposer.DeclaringType)) yield return m.Body.ThisParameter;
    foreach (var p in m.Parameters) if (IsVariant(p, disposer) || !(p.ParameterType.IsValueType || p.ParameterType.IsByReference || p.ParameterType.IsPointer || p.ParameterType.IsFunctionPointer || p.ParameterType.IsGenericParameter || p.ParameterType.IsRequiredModifier || p.ParameterType.MetadataType == MetadataType.String)) yield return p;
}

static bool IsVariant(ParameterDefinition p, FieldDefinition disposer) => (p.ParameterType is ByReferenceType r ? r.ElementType : p.ParameterType) == disposer.DeclaringType;

static void Hold(MethodDefinition m, FieldDefinition disposer)
{
    var module = m.Module; var keep = new MethodReference("KeepAlive", module.TypeSystem.Void, new TypeReference("System", "GC", module, module.TypeSystem.CoreLibrary)); keep.Parameters.Add(new ParameterDefinition(module.TypeSystem.Object));
    m.Body.SimplifyMacros(); var il = m.Body.GetILProcessor(); var code = m.Body.Instructions; var kept = Kept(m, disposer).ToArray();
    // argument ?? new(): the new one goes into the argument, or nobody could hold it
    for (int i = 4; i < code.Count; i++)
        if (code[i].OpCode == OpCodes.Newobj && code[i - 1].OpCode == OpCodes.Pop && code[i - 2].OpCode == OpCodes.Brtrue && code[i - 3].OpCode == OpCodes.Dup && code[i - 4].OpCode == OpCodes.Ldarg)
        { var p = (ParameterDefinition)code[i - 4].Operand; var at = code[i]; il.InsertAfter(at, il.Create(OpCodes.Starg, p)); il.InsertAfter(at, il.Create(OpCodes.Dup)); }
    foreach (var end in code.Where(i => i.OpCode == OpCodes.Ret).ToArray())
    {
        var line = new System.Collections.Generic.List<Instruction>();
        foreach (var p in kept)
        {
            bool variant = IsVariant(p, disposer); line.Add(il.Create(variant && !p.ParameterType.IsByReference ? OpCodes.Ldarga : OpCodes.Ldarg, p));
            if (variant) line.Add(il.Create(OpCodes.Ldfld, disposer)); line.Add(il.Create(OpCodes.Call, keep));
        }
        line.Add(il.Create(OpCodes.Ret));
        // the old end becomes the first of the new lines, so that whoever jumps there still arrives
        end.OpCode = line[0].OpCode; end.Operand = line[0].Operand; var last = end; foreach (var i in line.Skip(1)) { il.InsertAfter(last, i); last = i; }
    }
    m.Body.OptimizeMacros();
}
