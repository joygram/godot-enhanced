using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace GodotTools.Export;

// Only rewrite the bytes going into the Web pack. The SDK may reuse the original publish output.
internal static class WebReleaseProtection
{
    internal static bool IsDevelopmentFile(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".cs" or ".pdb" or ".mdb" or ".map" or ".symbols";

    private static bool Eligible(TypeDefinition type) =>
        type.BaseType?.FullName == "System.Object" && !type.IsNested && !type.HasGenericParameters &&
        !type.HasInterfaces && !type.HasCustomAttributes && !type.IsSerializable && type.Name != "Program";

    private static bool Eligible(MethodDefinition method) =>
        method.IsPrivate && method.HasBody && !method.IsSpecialName && !method.IsVirtual &&
        !method.HasCustomAttributes && !method.HasGenericParameters && !method.HasOverrides &&
        !method.IsPInvokeImpl && !method.Name.StartsWith('<');

    internal static byte[] Apply(string path, string maps)
    {
        using var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(Path.GetDirectoryName(path)!);
        using var module = ModuleDefinition.ReadModule(path, new ReaderParameters { AssemblyResolver = resolver });
        if (module.Assembly.Name.HasPublicKey || !module.Attributes.HasFlag(ModuleAttributes.ILOnly))
            throw new InvalidDataException("Web release protection requires an unsigned IL game assembly.");

        var methods = module.GetTypes().SelectMany(t => t.Methods).ToArray();
        var reserved = methods.Select(m => m.Name).ToHashSet(StringComparer.Ordinal);
        // Preserve literal reflection targets, even when the caller belongs to another class.
        var literals = methods.Where(m => m.HasBody).SelectMany(m => m.Body.Instructions)
            .Where(i => i.OpCode == OpCodes.Ldstr).Select(i => (string)i.Operand).ToHashSet(StringComparer.Ordinal);
        var mapping = new SortedDictionary<string, string>(StringComparer.Ordinal);
        int index = 0;
        foreach (var method in methods)
        {
            if (!Eligible(method.DeclaringType) || !Eligible(method) || literals.Contains(method.Name))
                continue;

            string alias;
            do
            {
                alias = $"__p{index++:x}";
            } while (!reserved.Add(alias) || literals.Contains(alias));

            mapping.Add(alias, method.FullName);
            method.Name = alias;
        }

        using var output = new MemoryStream();
        if (mapping.Count > 0)
            module.Write(output, new WriterParameters { DeterministicMvid = true });
        else
            output.Write(File.ReadAllBytes(path));

        output.Position = 0;
        using var check = ModuleDefinition.ReadModule(output);
        var verified = check.GetTypes().SelectMany(t => t.Methods).ToArray();
        var names = verified.Select(m => m.Name).ToHashSet(StringComparer.Ordinal);
        var signatures = verified.Select(m => m.FullName).ToHashSet(StringComparer.Ordinal);
        if (verified.Length != methods.Length || !names.IsSupersetOf(mapping.Keys) ||
            signatures.Overlaps(mapping.Values) || check.GetDebugHeader().Entries.Any(e =>
                e.Directory.Type == ImageDebugType.EmbeddedPortablePdb))
            throw new InvalidDataException("Web release assembly verification failed.");

        byte[] bytes = output.ToArray();
        string hash = Convert.ToHexString(SHA256.HashData(bytes));
        Directory.CreateDirectory(maps);
        string map = Path.Combine(maps, hash + ".json");
        File.WriteAllText(map, JsonSerializer.Serialize(new { sha256 = hash, methods = mapping }));
        Godot.GD.Print($"Web release protection: {mapping.Count} private methods renamed. Local map: {map}");
        return bytes;
    }
}
