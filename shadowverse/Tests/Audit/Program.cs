// Offline build utility. This project and Cecil are never referenced by the mod.
using System.Security.Cryptography;
using System.Text.Json;
using Mono.Cecil;

const string Name = "SpireAdvisorForestcraft";
if (args is ["refs", var data, var destination])
{
    Directory.CreateDirectory(destination);
    using var resolver = new DefaultAssemblyResolver();
    resolver.AddSearchDirectory(data);
    resolver.AddSearchDirectory(System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory());
    using var assembly = AssemblyDefinition.ReadAssembly(Path.Combine(data, "sts2.dll"),
        new ReaderParameters { AssemblyResolver = resolver });
    foreach (var type in assembly.MainModule.GetTypes())
    {
        if (type.IsNested) type.IsNestedPublic = true;
        else type.IsPublic = true;
        foreach (var field in type.Fields)
            if (!type.Events.Any(e => e.Name == field.Name)) field.IsPublic = true;
        foreach (var method in type.Methods) method.IsPublic = true;
    }
    assembly.Write(Path.Combine(destination, "sts2.publicized.dll"));
    foreach (var file in new[] { "GodotSharp.dll", "0Harmony.dll" })
        File.Copy(Path.Combine(data, file), Path.Combine(destination, file), true);
    Console.WriteLine("Generated compile-only STS2 references.");
    return;
}
if (args is ["compare", var first, var second])
{
    // Release builds may differ in PE timestamps, symbols and module IDs. Compare
    // each method's actual IL and our embedded tables independently of those fields.
    static string[] Body(string file)
    {
        using var pe = new System.Reflection.PortableExecutable.PEReader(File.OpenRead(file));
        var md = System.Reflection.Metadata.PEReaderExtensions.GetMetadataReader(pe);
        return md.MethodDefinitions.Select(handle =>
        {
            var method = md.GetMethodDefinition(handle);
            string name = md.GetString(method.Name);
            if (method.RelativeVirtualAddress == 0) return name;
            var il = System.Reflection.Metadata.PEReaderExtensions.GetMethodBody(pe, method.RelativeVirtualAddress);
            return name + Convert.ToHexString(SHA256.HashData(il.GetILBytes()!));
        }).ToArray();
    }
    static string[] Resources(string file)
    {
        using var image = AssemblyDefinition.ReadAssembly(file);
        return image.MainModule.Resources.OfType<EmbeddedResource>().Select(r =>
            r.Name + Convert.ToHexString(SHA256.HashData(r.GetResourceData()))).ToArray();
    }
    var methods = Body(first);
    if (!methods.SequenceEqual(Body(second)) || !Resources(first).SequenceEqual(Resources(second)))
        throw new InvalidDataException("Different IL or embedded resources");
    Console.WriteLine($"Identical IL ({methods.Length} methods) and resources.");
    return;
}
if (args is not ["audit", var folder]) throw new ArgumentException("refs <game-data> <output> | audit <mod-folder> | compare <first> <second>");

string[] allowed = [Name + ".dll", Name + ".json", "forestcraft-r3.safetensors", "LICENSE.txt", "LICENSE.AlphaDefect.txt",
    "LICENSE.SpireNet.txt", "forestcraft-clear.safetensors", "models.json", "runecraft-v36.safetensors"];
if (!Directory.EnumerateFileSystemEntries(folder).Select(Path.GetFileName).Order().SequenceEqual(allowed.Order()))
    throw new InvalidDataException("Unexpected/missing files in distribution directory");
using var manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, Name + ".json")));
if (manifest.RootElement.GetProperty("id").GetString() != Name || !manifest.RootElement.GetProperty("has_dll").GetBoolean())
    throw new InvalidDataException("Bad manifest");
using var dll = AssemblyDefinition.ReadAssembly(Path.Combine(folder, Name + ".dll"));
var module = dll.MainModule;
if (dll.Name.Name != Name || !module.Attributes.HasFlag(ModuleAttributes.ILOnly) ||
    module.HasModuleReferences || module.GetTypes().SelectMany(t => t.Methods).Any(m => m.IsPInvokeImpl))
    throw new InvalidDataException("Native code or P/Invoke");
string[] dependencies = ["sts2", "GodotSharp", "0Harmony", "shadowversebydmod", "MinionLib",
    "STS2-RitsuLib.Runtime", "STS2-RitsuLib", "STS2-RitsuLib.Shared", "System.Runtime", "System.Collections",
    "System.Threading", "System.Diagnostics.StackTrace", "System.Linq", "System.Numerics.Vectors", "System.Text.Json",
    "System.Memory", "System.Security.Cryptography", "System.Runtime.InteropServices"];
foreach (var reference in module.AssemblyReferences)
    if (!dependencies.Contains(reference.Name)) throw new InvalidDataException($"Unexpected dependency {reference.Name}");
string[] forbidden = ["System.Net.", "System.Diagnostics.Process", "System.Reflection.Emit.",
    "System.Runtime.InteropServices.NativeLibrary", "System.Reflection.Assembly::Load", "AssemblyLoadContext",
    "System.IO.File", "System.IO.Directory", "System.IO.Path", "LoadResourcePack", "Godot.OS::Execute",
    "Godot.OS::CreateProcess", "Godot.OS::ShellOpen", "DynamicMethodDefinition", "DispatchProxy::Create"];
foreach (var member in module.GetMemberReferences())
    if (forbidden.Any(k => member.FullName.Contains(k, StringComparison.Ordinal)))
        throw new InvalidDataException($"Unexpected external or dynamic API {member.FullName}");
if (module.GetTypes().Any(t => t.Namespace.StartsWith("SpireAdvisor.Net", StringComparison.Ordinal)))
    throw new InvalidDataException("Legacy sidecar compiled into Forestcraft");
string catalog = File.ReadAllText(Path.Combine(folder, "models.json"));
foreach (var profile in new[] { SpireAdvisor.Forestcraft.Policy.ModelProfile.Forest, SpireAdvisor.Forestcraft.Policy.ModelProfile.Rune })
{
    string file = profile == SpireAdvisor.Forestcraft.Policy.ModelProfile.Forest
        ? "forestcraft-r3.safetensors" : "runecraft-v36.safetensors";
    var model = profile.Load(catalog, name => name == file || (profile == SpireAdvisor.Forestcraft.Policy.ModelProfile.Forest &&
        name == "forestcraft-clear.safetensors") ? File.ReadAllBytes(Path.Combine(folder, name)) : null);
    if (model is SpireAdvisor.Forestcraft.Policy.ForestPolicy forest)
        Console.WriteLine($"Run clear v{forest.Clear?.Version ?? throw new InvalidDataException("Missing clear model")} verified.");
    Console.WriteLine($"{profile.Title} v{model.Version}: verified tensors, metadata and SHA-256.");
}
Console.WriteLine($"Local assembly checks passed. IL only, {allowed.Length} files.");
