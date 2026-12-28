// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// As RuntimeTypeTableBuilder describes the type in a full compile.
/// </summary>
internal sealed class AddedTypeEntryReader : IAddedTypeEntryReader
{
    public CutoffFinding<RuntimeTypeTableEntry> Read(AddedType type, RuntimeTypeTableFacts facts, ProgramNumbers numbers)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(numbers);
        var (assembly, declaring) = (numbers.Assemblies.IndexOf(type.Definition.Key.Assembly) + 1, 0);
        // A program that asks for no type's assembly has none, and then every type is of none.
        if (assembly == 0 && !numbers.Assemblies.IsEmpty) return Blocked($"the program has no type of {type.Definition.Key.Assembly.Name}");
        if (facts.DeclaringTypes && type.DeclaringType is { } outer)
        {
            if (!numbers.Types.TryGetValue(outer.CanonicalName, out var number)) return Blocked($"the program does not have {outer}, which {type.Identity} is nested in");
            declaring = number.TypeId;
        }
        return new RuntimeTypeTableEntry(type.Layout.TypeId.Value, facts.Types ? RuntimeTypeFactsEncoding.Word(type.Identity, type.Definition) : 0,
            type.Layout.Size, type.Layout.ReferenceOffsets, type.BaseTypeId, type.AssignableTypeIds)
        {
            Value = type.Value,
            RelatedTypeId = declaring,
            AssemblyIndex = assembly,
            ImplementedInterfaceTypeIds = type.ImplementedInterfaceTypeIds,
            TypeAttributes = facts.Attributes ? type.Definition.Attributes : 0,
        };
    }

    private static CutoffFinding<RuntimeTypeTableEntry> Blocked(string obstacle) => CutoffFinding<RuntimeTypeTableEntry>.Blocked(obstacle);
}
