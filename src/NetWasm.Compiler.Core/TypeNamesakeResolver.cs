// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;

namespace NetWasm.Compiler.Core;

// The compiler looks up some types by name: CoreLib's own (System.Object, RuntimeHelpers) and a library's internal
// types (DataAnnotations' ValidatedPropertyTable). A program or another library may declare a type of the same name.
// Taking the owner's definition is right only where no compiler rule recognizes a type by that bare name: such a rule
// would take the program's namesake for the owner's type (a program's own System.String or System.Nullable<T>), and
// miscompile or crash. So a lookup takes the owner's definition among namesakes only for the names below, each of
// whose uses reads CoreLibFullName, is gated by CoreLibrary.Declares, or looks the type up here; for every other name,
// namesakes fail the build with NW1004.
public sealed class TypeNamesakeResolver : ITypeNamesakeResolver
{
    private static readonly FrozenSet<string> NamesakesAllowed = FrozenSet.Create(StringComparer.Ordinal,
        // Polyfill packages for older frameworks declare RuntimeHelpers.GetSubArray, which C# calls for an array range.
        "System.Runtime.CompilerServices.RuntimeHelpers",
        // CoreLib's enum formatting, looked up by its name only.
        "System.EnumAlgorithms",
        // DataAnnotations' table of validated properties, looked up by its name only.
        "System.ComponentModel.DataAnnotations.ValidatedPropertyTable",
        // The types whose methods loop rewrites call (VectorLoopMethodResolver): every rule that recognizes them reads
        // CoreLibFullName or is gated by CoreLibrary.Declares, so a program's own Unsafe or MemoryMarshal runs its code.
        "System.Runtime.CompilerServices.Unsafe",
        "System.Runtime.InteropServices.MemoryMarshal",
        "System.Runtime.CompilerServices.NonZeroAddress",
        "System.Runtime.CompilerServices.InBoundsIndex",
        // The vector types the loop rewrites call and construct (VectorLoopMethodResolver): CoreLib's own value type
        // takes the vector representation (TypeSystem's named types by CoreLib), and every rule that recognizes it
        // reads CoreLibFullName, so a program's own Vector128 is an ordinary struct and class.
        "System.Runtime.Intrinsics.Vector128",
        "System.Runtime.Intrinsics.Vector128`1");

    public TypeDefinitionModel? Resolve(ReadOnlySpan<TypeDefinitionModel> named, string owner)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        if (named.Length <= 1) return named.Length == 0 ? null : named[0];
        if (NamesakesAllowed.Contains(named[0].FullName))
        {
            foreach (var type in named)
            {
                if (type.Key.Assembly.Name == owner) return type;
            }
        }

        var assemblies = new string[named.Length];
        for (var index = 0; index < named.Length; index++) assemblies[index] = named[index].Key.Assembly.Name;
        throw new CompilerException(new CompilerDiagnostic(
            DiagnosticCode.AssemblyResolution,
            $"type '{named[0].FullName}' was not found uniquely: defined in {string.Join(", ", assemblies)}"));
    }
}
