// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

// The type switch fold answers `t == typeof(X)` false when the program cannot make X's Type object
// (TypeObjectProducibilityAnalyzer). CoreLib makes a Type object from a type id or handle only at these calls, and emitted
// code only at these emitters, each covered by one of its rules; a new one must be classified there before it builds.
public sealed partial class TypeObjectProducerSiteTests
{
    private static readonly Dictionary<string, int> s_typeIdSites = new(StringComparer.Ordinal)
    {
        // The table scan rule (RuntimeAssembly.Types).
        ["Reflection/RuntimeAssembly.cs"] = 1,
        // Member descriptors' declaring, return, field, property and parameter types: run-time types.
        ["Reflection/UnsupportedReflectionContracts.cs"] = 8,
        // Structure marshalling's array fields: the elements of the program's array types.
        ["Runtime/InteropServices/Marshal.Structures.cs"] = 2,
        // A shared array's GetType: an array type, never a candidate.
        ["SharedArrays.cs"] = 1,
        // GetElementType (element type reads), FindByName and FindConstructedType (table scans), TypesOf (the scans' and
        // GetInterfaces' result), WithElement (arrays, pointers and by-references only).
        ["Type.Helpers.cs"] = 5,
        // DeclaringType and GetGenericTypeDefinition (their reads), GetNestedTypes (a table scan).
        ["Type.Reflection.cs"] = 3,
        // The intrinsic's own declaration, whose body names itself, GetGenericArguments (its read) and BaseType (any read).
        ["Type.cs"] = 4,
    };

    private static readonly Dictionary<string, int> s_handleSites = new(StringComparer.Ordinal)
    {
        // A ResourceManager's type source: a handle a ldtoken loaded, a run-time type.
        ["Resources/ResourceManager.cs"] = 1,
        // IDynamicInterfaceCastable's implementation and interface handles: handles ldtoken loaded.
        ["Runtime/InteropServices/DynamicInterfaceCastableHelpers.NetWasm.cs"] = 2,
        // The intrinsic's own declaration, whose body names itself.
        ["Type.cs"] = 2,
        // A TypedReference's target type: typeof(T) when it was made.
        ["TypedReference.cs"] = 1,
    };

    private static readonly Dictionary<string, int> s_emitters = new(StringComparer.Ordinal)
    {
        // The import itself and its collection.
        ["Emission/CollectingRuntimeImports.cs"] = 1,
        ["Emission/WasmRuntimeImports.cs"] = 1,
        // typeof, an exact or constrained GetType (run-time types) and GetType of an object (allocated types).
        ["Emission/Instructions/Objects/TypeMaterializationEmitter.cs"] = 1,
        // Array.InternalElementType: the element of an array the program has, made from the array's element type id.
        ["Emission/Instructions/Runtime/ArrayElementTypeIntrinsicEmitter.cs"] = 1,
        // An enum's underlying type: a primitive, never a candidate.
        ["Emission/Instructions/Runtime/EnumGetUnderlyingTypeEmitter.cs"] = 1,
        // Nullable.GetUnderlyingType: Nullable<T>'s T, which the type facts closure plans for its read.
        ["Emission/Instructions/Runtime/NullableGetUnderlyingTypeIntrinsicEmitter.cs"] = 1,
    };

    [Fact]
    public void EveryEmittedTypeObjectProducerIsClassified()
    {
        var root = Path.Combine(TestAssets.FindRepositoryRoot(), "src", "NetWasm.Compiler.Wasm");

        Assert.Equal(new SortedDictionary<string, int>(s_emitters, StringComparer.Ordinal), Sites(root, TypeObjectImport()));
    }

    [Fact]
    public void EveryCoreLibTypeObjectProducerIsClassified()
    {
        var root = Path.Combine(TestAssets.FindRepositoryRoot(), "src", "NetWasm.CoreLib");

        Assert.Equal(new SortedDictionary<string, int>(s_typeIdSites, StringComparer.Ordinal), Sites(root, TypeIdCall()));
        Assert.Equal(new SortedDictionary<string, int>(s_handleSites, StringComparer.Ordinal), Sites(root, HandleCall()));
    }

    // The number of calls in each CoreLib source file that has any, by its path under CoreLib.
    private static SortedDictionary<string, int> Sites(string root, Regex call)
    {
        var sites = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var path in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(root, path).Replace('\\', '/');
            if (relative.StartsWith("obj/", StringComparison.Ordinal) || relative.StartsWith("bin/", StringComparison.Ordinal)) continue;
            var count = call.Count(File.ReadAllText(path));
            if (count > 0) sites.Add(relative, count);
        }
        return sites;
    }

    [GeneratedRegex(@"\bGetTypeFromSemanticId\(")]
    private static partial Regex TypeIdCall();

    [GeneratedRegex(@"\bGetTypeFromHandle\(")]
    private static partial Regex HandleCall();

    [GeneratedRegex(@"\bRuntimeImportSymbol\.GetTypeObject\b")]
    private static partial Regex TypeObjectImport();
}
