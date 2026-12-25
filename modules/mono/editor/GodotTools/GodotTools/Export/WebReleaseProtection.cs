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

    // Ignore compiler nullability annotations only. Preserve Godot, serialization, interop
    // and user-defined attributes, including ObfuscationAttribute exclusions.
    private static bool HasContract(ICustomAttributeProvider provider) =>
        provider.CustomAttributes.Any(a => a.AttributeType.FullName is not
            ("System.Runtime.CompilerServices.NullableAttribute" or
             "System.Runtime.CompilerServices.NullableContextAttribute"));

    private static bool Eligible(TypeDefinition type, bool expanded)
    {
        // Stop at any external base other than Object. This excludes GodotObject scripts
        // even through local intermediate base classes and nested script helpers.
        for (var owner = type; owner != null; owner = owner.DeclaringType)
        {
            for (var current = owner; ; )
            {
                if (current.Namespace is "GodotPlugins" or "Godot" ||
                    current.Namespace.StartsWith("GodotPlugins.", StringComparison.Ordinal) ||
                    current.Namespace.StartsWith("Godot.", StringComparison.Ordinal) ||
                    current.Name == "Program" || current.Name.StartsWith('<') ||
                    current.HasGenericParameters || current.HasInterfaces || current.IsSerializable ||
                    (expanded ? HasContract(current) : current.HasCustomAttributes))
                    return false;
                if (current.BaseType?.FullName == "System.Object")
                    break;
                if (!expanded || current.BaseType is not TypeDefinition parent)
                    return false;
                current = parent;
            }
        }
        return expanded || !type.IsNested;
    }

    private static bool Eligible(MethodDefinition method, bool expanded) =>
        (method.IsPrivate || (expanded && (method.IsAssembly || method.IsPublic))) &&
        method.HasBody && !method.IsSpecialName && !method.IsVirtual &&
        !(expanded ? HasContract(method) : method.HasCustomAttributes) &&
        !method.HasGenericParameters && !method.HasOverrides && !method.IsPInvokeImpl &&
        !method.Name.StartsWith('<') && !method.IsRuntimeSpecialName &&
        method != method.Module.EntryPoint;

    internal static byte[] Apply(string path, string maps, bool expanded)
    {
        using var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(Path.GetDirectoryName(path)!);
        using var module = ModuleDefinition.ReadModule(path, new ReaderParameters { AssemblyResolver = resolver });
        if (module.Assembly.Name.HasPublicKey || !module.Attributes.HasFlag(ModuleAttributes.ILOnly))
            throw new InvalidDataException("Web release protection requires an unsigned IL game assembly.");

        var types = module.GetTypes().ToArray();
        var methods = types.SelectMany(t => t.Methods).ToArray();
        var reserved = methods.Select(m => m.Name).Concat(types.Select(t => t.Name)).ToHashSet(StringComparer.Ordinal);
        var literals = methods.Where(m => m.HasBody).SelectMany(m => m.Body.Instructions)
            .Where(i => i.OpCode == OpCodes.Ldstr).Select(i => (string)i.Operand).ToHashSet(StringComparer.Ordinal);
        // Non-definition tokens (e.g. a call through a constructed generic type)
        // cannot safely be updated by renaming a MethodDef alone.
        var indirect = module.GetMemberReferences().Where(m => m.DeclaringType?.Scope == module)
            .Select(m => m.Name).ToHashSet(StringComparer.Ordinal);
        var mapping = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var typeMapping = new SortedDictionary<string, string>(StringComparer.Ordinal);
        int index = 0;
        string Alias(string prefix)
        {
            string alias;
            do
            {
                alias = $"__{prefix}{index++:x}";
            } while (!reserved.Add(alias) || literals.Contains(alias));
            return alias;
        }

        bool hasFriends = module.Assembly.CustomAttributes.Any(a =>
            a.AttributeType.FullName == "System.Runtime.CompilerServices.InternalsVisibleToAttribute");
        var eligible = types.Where(t => Eligible(t, expanded)).ToArray();
        foreach (var type in eligible)
        {
            foreach (var method in type.Methods)
            {
                if (!Eligible(method, expanded) || literals.Contains(method.Name) || indirect.Contains(method.Name) ||
                    (hasFriends && !method.IsPrivate))
                    continue;

                string alias = Alias("p");
                mapping.Add(alias, method.FullName);
                method.Name = alias;
            }
        }

        // Static helpers cannot be serialized as instances. Keep all DTO, script and public type names.
        if (expanded && !hasFriends)
        {
            foreach (var type in eligible)
            {
                if (type.IsPublic || type.IsNested || !type.IsAbstract || !type.IsSealed || type.HasNestedTypes ||
                    literals.Any(value => value.Contains(type.Name, StringComparison.Ordinal)))
                    continue;
                string alias = Alias("t");
                typeMapping.Add(alias, type.FullName);
                type.Name = alias;
            }
        }

        using var output = new MemoryStream();
        if (mapping.Count + typeMapping.Count > 0)
            module.Write(output, new WriterParameters { DeterministicMvid = true });
        else
            output.Write(File.ReadAllBytes(path));

        output.Position = 0;
        using var check = ModuleDefinition.ReadModule(output);
        var checkedTypes = check.GetTypes().ToArray();
        var typeNames = checkedTypes.Select(t => t.Name).ToHashSet(StringComparer.Ordinal);
        var verified = checkedTypes.SelectMany(t => t.Methods).ToArray();
        var names = verified.Select(m => m.Name).ToHashSet(StringComparer.Ordinal);
        var signatures = verified.Select(m => m.FullName).ToHashSet(StringComparer.Ordinal);
        if (checkedTypes.Length != types.Length || !typeNames.IsSupersetOf(typeMapping.Keys) ||
            checkedTypes.Any(t => typeMapping.ContainsValue(t.FullName)) ||
            verified.Length != methods.Length || !names.IsSupersetOf(mapping.Keys) ||
            signatures.Overlaps(mapping.Values) || check.GetDebugHeader().Entries.Any(e =>
                e.Directory.Type == ImageDebugType.EmbeddedPortablePdb))
            throw new InvalidDataException("Web release assembly verification failed.");

        byte[] bytes = output.ToArray();
        string hash = Convert.ToHexString(SHA256.HashData(bytes));
        Directory.CreateDirectory(maps);
        string map = Path.Combine(maps, hash + ".json");
        File.WriteAllText(map, JsonSerializer.Serialize(new { sha256 = hash, methods = mapping, types = typeMapping }));
        Godot.GD.Print($"Web release protection: {mapping.Count} methods, {typeMapping.Count} types renamed. Local map: {map}");
        return bytes;
    }
}
