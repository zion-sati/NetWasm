// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>As RuntimeTypeTableBuilder describes an array type in a full compile.</summary>
internal sealed class AddedArrayEntryReader : IAddedTypeEntryReader
{
    public CutoffFinding<RuntimeTypeTableEntry> Read(AddedType type, RuntimeTypeTableFacts facts, ProgramNumbers numbers)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(numbers);
        // An array is of its element's assembly, and a primitive type of System.Array's.
        var innermost = type.Identity;
        while (innermost.ElementType is { } inner) innermost = inner;
        var home = innermost.Assembly ?? type.Definition.Key.Assembly;
        var assembly = numbers.Assemblies.IndexOf(home) + 1;
        if (assembly == 0 && !numbers.Assemblies.IsEmpty) return Blocked($"the program has no type of {home.Name}");
        var element = type.Identity.ElementType!;
        if (!numbers.Types.TryGetValue(element.CanonicalName, out var number)) return Blocked($"the program does not have {element}, the element of {type.Identity}");
        return new RuntimeTypeTableEntry(type.Layout.TypeId.Value, RuntimeTypeFactsEncoding.Word(type.Identity, type.Definition),
            type.Layout.Size, type.Layout.ReferenceOffsets, type.BaseTypeId, type.AssignableTypeIds)
        {
            RelatedTypeId = facts.Reads.ElementTypes ? number.TypeId : 0,
            AssemblyIndex = assembly,
            ImplementedInterfaceTypeIds = type.ImplementedInterfaceTypeIds,
            TypeAttributes = facts.Attributes ? RuntimeTypeFactsEncoding.ArrayAttributes : 0,
        };
    }

    private static CutoffFinding<RuntimeTypeTableEntry> Blocked(string obstacle) => CutoffFinding<RuntimeTypeTableEntry>.Blocked(obstacle);
}
